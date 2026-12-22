using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// The pantry block (Config/blocks.xml cgPantry): only members of the base's faction may open it.
    /// </summary>
    [Preserve]
    public class BlockCgPantry : BlockCgBaseChest
    {
        internal override string Refusal(EntityPlayer player, Vector3i pos) => Kitchen.Refusal(player, pos);
    }

    /// <summary>
    /// What members told a base's cook, and how far the cook has got, saved with the base. It
    /// belongs to the faction that held the base when it was set: a new owner brings a new cook.
    /// </summary>
    internal sealed class KitchenState
    {
        // The faction this was set for (a Faction id), or null before the base had an owner.
        internal string For;
        // World time the cook has cooked up to.
        internal ulong Clock;
        // How many of each dish the cook keeps in the pantry before moving on to another.
        internal int Keep = Kitchen.DefaultKeep;
        // Item names: dishes made first, and dishes never made.
        internal readonly List<string> Liked = new List<string>();
        internal readonly List<string> Never = new List<string>();

        internal void Reset(string owner, ulong now)
        {
            For = owner;
            Clock = now;
            Keep = Kitchen.DefaultKeep;
            Liked.Clear();
            Never.Clear();
        }
    }

    /// <summary>
    /// Base cooks (#115). Every owned base has a cook (NpcRole.Cook, posted by NpcSpawner) in the
    /// fort's kitchen, and a server-placed pantry beside them. Members of the base's faction stock the
    /// pantry with ingredients; the cook makes any of the game's food and drink recipes from them (no
    /// campfire, fuel or tools needed) and puts the dish back in it, one a minute of the game's
    /// running time. Time while nobody is near counts too: the cook catches up once a player comes
    /// back. The food is nobody's: any member can take it. Members can tell the cook how many of
    /// each dish to keep, which dishes they like and which never to make (in the cook's talk).
    /// Server only, apart from the block and the dialog bits.
    /// </summary>
    internal static class Kitchen
    {
        internal const string BlockName = "cgPantry";
        internal const int DefaultKeep = 10;
        internal static readonly int[] KeepChoices = { 5, 10, 20, 40 };
        // The talk topic (NpcTalk.Statements) for the kitchen report.
        internal const string Topic = "kitchen";
        // A request's operation (RequestType.Cook): 1-4 pick a KeepChoices entry.
        internal const int Like = 10, Never = 11, Forget = 12;
        private const int MaxListed = 10;

        private const float PassSeconds = 5f;
        // One dish per real minute of the world clock, at the world's day length.
        private const float DishSeconds = 60f;
        // At most this many dishes at once when catching up on time nobody was near.
        private const int MaxCatchUp = 60;
        // How far from the desk a fort without a kitchen puts its cook.
        private const int FallbackReach = 6;

        private static readonly FastTags<TagGroup.Global> FoodTags = FastTags<TagGroup.Global>.Parse("food,drinks");
        private static List<Recipe> dishes;
        // Base id -> item type -> when the cook last made it, for rotating dishes.
        private static readonly Dictionary<int, Dictionary<int, int>> lastMade = new Dictionary<int, Dictionary<int, int>>();
        private static int made;
        // Base id -> the cook's spot in a fort without a kitchen, once worked out.
        private static readonly Dictionary<int, Vector3> fallbackSpots = new Dictionary<int, Vector3>();
        private static float nextPass;

        private static readonly BaseChestKind Kind = new BaseChestKind
        {
            BlockName = BlockName,
            Label = "pantry",
            Get = b => b.Pantry,
            Set = (b, pos) => b.Pantry = pos,
            Anchor = CookSpot,
            Preferred = PantryCell,
            OutOfTheWay = true,
        };

        internal static void Clear()
        {
            lastMade.Clear();
            fallbackSpots.Clear();
            dishes = null;
        }

        /// <summary>
        /// Every recipe the game has whose output is food or drink (tagged food or drinks, as the
        /// items say), with ingredients. The cook needs no workstation or tool for any of them.
        /// </summary>
        internal static List<Recipe> Dishes => dishes ??= CraftingManager.GetAllRecipes().Where(IsDish).ToList();

        private static bool IsDish(Recipe recipe) =>
            recipe.ingredients.Count > 0 && !recipe.IsScrap && !recipe.materialBasedRecipe && !recipe.wildcardForgeCategory && !recipe.wildcardCampfireCategory
            && !recipe.isQuest && !recipe.isChallenge && recipe.count > 0
            && ItemClass.GetForId(recipe.itemValueType) is ItemClass item && item.ItemTags.Test_AnySet(FoodTags)
            && recipe.ingredients.All(i => i.itemValue.ItemClass != null && i.count > 0);

        internal static bool IsDishItem(int type) => Dishes.Any(r => r.itemValueType == type);

        /// <summary>Why a player can't use the pantry at a spot, or null when they can: only the base's own members may.</summary>
        internal static string Refusal(EntityPlayer player, Vector3i pos)
        {
            if (!BaseRules.InBase(pos.ToVector3CenterXZ(), 0f, out Faction owner))
            {
                return null;
            }

            if (owner == null)
            {
                return "Nobody can use a fallen base's pantry until a faction claims it.";
            }

            return player != null && Standing.MemberOf(player) == owner ? null : $"Only {owner.Name} members can use this pantry.";
        }

        /// <summary>
        /// Where a base's cook stands: the fort's kitchen when it names one (every fort does; the
        /// watch post, which has none, names a spot behind its shop counter), else a spot near the
        /// quartermaster's desk on the same floor, along a wall or a counter so they're in nobody's
        /// way. The same one every time. False until it's loaded.
        /// </summary>
        internal static bool CookSpot(FactionBase b, out Vector3 spot)
        {
            World world = GameManager.Instance.World;
            if (BasePrefab.Find(b.Prefab)?.Cook is Vector3 cook)
            {
                spot = BasePrefab.ToWorld(cook, b.Position, b.Size, b.Rotation);
                return world.IsChunkAreaLoaded(Mathf.FloorToInt(spot.x), 0, Mathf.FloorToInt(spot.z));
            }

            if (fallbackSpots.TryGetValue(b.Id, out spot))
            {
                return true;
            }

            if (!NpcSpawner.QuartermasterSpot(b, out Vector3 desk))
            {
                return false;
            }

            // Not where the scientist would stand. Base chests count as floor, so placing them
            // doesn't move the cook.
            bool scientist = NpcSpawner.ScientistSpot(b, out Vector3 lab);
            Vector3i at = new Vector3i(Mathf.FloorToInt(desk.x), Mathf.FloorToInt(desk.y), Mathf.FloorToInt(desk.z));
            // Three cells out at least: nearer, they crowd the counter players talk to the quartermaster across.
            for (int r = 3; r <= FallbackReach; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r)
                        {
                            continue;
                        }

                        Vector3i cell = at + new Vector3i(dx, 0, dz);
                        if (!world.IsChunkAreaLoaded(cell.x, 0, cell.z))
                        {
                            return false;
                        }

                        Vector3 feet = new Vector3(cell.x + 0.5f, cell.y, cell.z + 0.5f);
                        if (BaseChests.Standable(world, cell, true) && b.InCompound(feet) && BaseChests.OutOfTheWay(world, cell, true)
                            && (!scientist || (new Vector2(feet.x - lab.x, feet.z - lab.z)).sqrMagnitude >= 4f))
                        {
                            fallbackSpots[b.Id] = spot = feet;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        // The fort's own pantry cell beside its kitchen, or null.
        private static Vector3i? PantryCell(FactionBase b)
        {
            if (!(BasePrefab.Find(b.Prefab)?.Pantry is Vector3 local))
            {
                return null;
            }

            Vector3 p = BasePrefab.ToWorld(local, b.Position, b.Size, b.Rotation);
            return new Vector3i(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
        }

        /// <summary>The base's pantry, if it has one and it's loaded. With place, one is put beside the cook if it's missing.</summary>
        internal static bool Pantry(FactionBase b, bool place, out Vector3i pos, out TEFeatureStorage storage) => BaseChests.Find(Kind, b, place, out pos, out storage);

        // Real seconds of the world clock make this many ticks: a day of 24000 takes the day length setting in minutes.
        private static ulong TicksPerDish => (ulong)Mathf.Max(1, Mathf.RoundToInt(24000f * DishSeconds / (Mathf.Max(1, GamePrefs.GetInt(EnumGamePrefs.DayNightLength)) * 60f)));

        internal static void Update()
        {
            if (Time.time < nextPass)
            {
                return;
            }

            nextPass = Time.time + PassSeconds;
            ulong now = GameManager.Instance.World.worldTime;
            foreach (FactionBase b in FactionServer.Territory.Bases)
            {
                if (b.Owner == null)
                {
                    continue;
                }

                // A new owner: a new cook, who knows nothing of what the last one was told.
                if (b.Kitchen.For != b.Owner.Id)
                {
                    b.Kitchen.Reset(b.Owner.Id, now);
                    FactionServer.SaveLater();
                }

                if (b.Live)
                {
                    Cook(b, now);
                }
            }
        }

        // The cook makes what's due since the clock last moved. Time with nothing to make isn't banked.
        private static void Cook(FactionBase b, ulong now)
        {
            EntityCgNpc cook = NpcSpawner.StaffOf(b, NpcRole.Cook);
            // The pantry goes in once the cook is there: their spot is loaded, and they're not standing on its cell.
            if (!Pantry(b, cook != null, out Vector3i pos, out TEFeatureStorage storage) || cook == null || Downed.IsDowned(cook) || BaseChests.Busy(storage))
            {
                return;
            }

            KitchenState k = b.Kitchen;
            ulong per = TicksPerDish;
            if (now < k.Clock)
            {
                // The world's time went back (an admin set it): start from here.
                k.Clock = now;
            }

            ulong owed = (now - k.Clock) / per;
            if (owed == 0)
            {
                return;
            }

            int due = (int)System.Math.Min(owed, (ulong)MaxCatchUp);
            int count = 0;
            while (count < due && CookOne(b, storage, cook))
            {
                count++;
            }

            k.Clock = (ulong)count < owed ? now : k.Clock + (ulong)count * per;
            FactionServer.SaveLater();
        }

        /// <summary>Makes one dish from the pantry, if anything can be made. Returns whether it did.</summary>
        internal static bool CookOne(FactionBase b, TEFeatureStorage storage, EntityCgNpc cook)
        {
            Dictionary<int, int> counts = Count(storage);
            Recipe recipe = Pick(b, counts, storage, out _);
            if (recipe == null)
            {
                return false;
            }

            foreach (KeyValuePair<int, int> need in Needs(recipe))
            {
                storage.RemoveItems(new ItemValue(need.Key), need.Value);
            }

            ItemClass dish = ItemClass.GetForId(recipe.itemValueType);
            BaseChests.Add(storage, dish, recipe.count);
            // RemoveItems changes the stacks in place, which doesn't mark the chest for saving.
            storage.SetModified();
            if (!lastMade.TryGetValue(b.Id, out Dictionary<int, int> last))
            {
                lastMade[b.Id] = last = new Dictionary<int, int>();
            }

            last[recipe.itemValueType] = ++made;
            int now = counts.TryGetValue(recipe.itemValueType, out int had) ? had + recipe.count : recipe.count;
            Debug.Log($"[ContestedGround] Base #{b.Id}'s cook made {recipe.count} {dish.Name} ({now} in the pantry).");
            if (cook != null)
            {
                NpcDebug.Log(cook, $"cooked {recipe.count} {dish.Name} for base #{b.Id}, {now} in the pantry");
            }

            return true;
        }

        /// <summary>
        /// The next dish: one the pantry has the ingredients and room for, that members didn't
        /// rule out, and of which it holds fewer than the cook keeps. A liked dish first; among the
        /// rest, the one the pantry holds fewest of, then the one made longest ago, so one dish
        /// doesn't use up every ingredient. Null, with why, when there's none.
        /// </summary>
        internal static Recipe Pick(FactionBase b, Dictionary<int, int> counts, TEFeatureStorage storage, out string why)
        {
            KitchenState k = b.Kitchen;
            List<Recipe> makeable = Dishes.Where(r => Needs(r).All(n => counts.TryGetValue(n.Key, out int have) && have >= n.Value)).ToList();
            List<Recipe> wanted = makeable.Where(r => !k.Never.Contains(ItemClass.GetForId(r.itemValueType).Name)
                && (counts.TryGetValue(r.itemValueType, out int held) ? held : 0) < k.Keep).ToList();
            List<Recipe> room = wanted.Where(r => HasRoom(storage, r)).ToList();
            if (room.Count == 0)
            {
                why = makeable.Count == 0 ? "nothing can be made from what's in it"
                    : wanted.Count == 0 ? $"it holds {k.Keep} of everything it can make (or what's left is on the never list)"
                    : "it's full";
                return null;
            }

            List<Recipe> liked = room.Where(r => k.Liked.Contains(ItemClass.GetForId(r.itemValueType).Name)).ToList();
            lastMade.TryGetValue(b.Id, out Dictionary<int, int> last);
            why = null;
            return (liked.Count > 0 ? liked : room)
                .OrderBy(r => counts.TryGetValue(r.itemValueType, out int held) ? held : 0)
                .ThenBy(r => last != null && last.TryGetValue(r.itemValueType, out int when) ? when : 0)
                .First();
        }

        // What a recipe takes, by item type, as the recipe lists it (no perks: the cook has none).
        private static Dictionary<int, int> Needs(Recipe recipe)
        {
            Dictionary<int, int> needs = new Dictionary<int, int>();
            foreach (ItemStack ingredient in recipe.ingredients)
            {
                needs[ingredient.itemValue.type] = (needs.TryGetValue(ingredient.itemValue.type, out int n) ? n : 0) + ingredient.count;
            }

            return needs;
        }

        // An empty slot, or a stack of the dish with room for it.
        private static bool HasRoom(TEFeatureStorage storage, Recipe recipe)
        {
            ItemClass dish = ItemClass.GetForId(recipe.itemValueType);
            for (int i = 0; i < storage.ItemGrid.Length; i++)
            {
                ItemStack stack = storage.ItemGrid[i];
                if (stack.IsEmpty() || (stack.itemValue.type == recipe.itemValueType && stack.count + recipe.count <= dish.MaxCount))
                {
                    return true;
                }
            }

            return false;
        }

        private static Dictionary<int, int> Count(TEFeatureStorage storage)
        {
            Dictionary<int, int> counts = new Dictionary<int, int>();
            for (int i = 0; i < storage.ItemGrid.Length; i++)
            {
                ItemStack stack = storage.ItemGrid[i];
                if (!stack.IsEmpty())
                {
                    counts[stack.itemValue.type] = (counts.TryGetValue(stack.itemValue.type, out int n) ? n : 0) + stack.count;
                }
            }

            return counts;
        }

        private static string Name(int type) => ItemClass.GetForId(type)?.GetLocalizedItemName() ?? "?";

        private static string Name(string item) => ItemClass.GetItemClass(item, true)?.GetLocalizedItemName() ?? item;

        private static string List(IEnumerable<string> names)
        {
            List<string> all = names.ToList();
            return all.Count <= 1 ? all.FirstOrDefault() ?? "" : string.Join(", ", all.Take(all.Count - 1)) + " and " + all.Last();
        }

        /// <summary>What the cook says about their kitchen when asked "What's cooking?" (talk topic kitchen).</summary>
        internal static string Report(EntityCgNpc npc, EntityPlayer player)
        {
            if (npc.Role != NpcRole.Cook)
            {
                return "I don't do the cooking around here.";
            }

            FactionBase b = NpcSpawner.GuardedBy(npc.entityId);
            if (b == null || b.Owner != npc.Faction || NpcSpawner.IsLeaving(npc.entityId))
            {
                return "This isn't my kitchen any more. I'm packing up my knives.";
            }

            if (!Pantry(b, false, out _, out TEFeatureStorage storage))
            {
                return "I'm still setting up the pantry. Give me a minute.";
            }

            Dictionary<int, int> counts = Count(storage);
            HashSet<int> dishTypes = new HashSet<int>(Dishes.Select(r => r.itemValueType));
            List<string> cooked = counts.Where(kv => dishTypes.Contains(kv.Key)).OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Value} {Name(kv.Key)}").ToList();
            string stock = cooked.Count == 0 ? "There's nothing cooked in the pantry right now." : $"In the pantry: {List(cooked.Take(8))}{(cooked.Count > 8 ? " and more" : "")}.";
            if (Standing.MemberOf(player) != b.Owner)
            {
                return $"I cook for {b.Owner.Name}. The pantry's for members: they bring the makings, and whoever's hungry eats. {stock}";
            }

            Recipe next = Pick(b, counts, storage, out string why);
            string plan = next != null
                ? $"Next I'm making {Name(next.itemValueType)}. One dish a minute, as long as there's the makings."
                : why.StartsWith("nothing") ? "I can't make anything from what's in the pantry. Put the makings in it: meat, eggs, crops, water, cans, whatever you've got."
                : why.StartsWith("it's full") ? "The pantry's full. Take some of it off my hands."
                : $"I've made all I can: I keep {b.Kitchen.Keep} of each.";
            KitchenState k = b.Kitchen;
            string asked = $"I keep up to {k.Keep} of each dish.";
            if (k.Liked.Count > 0)
            {
                asked += $" You like {List(k.Liked.Select(Name))}, so that comes first.";
            }

            if (k.Never.Count > 0)
            {
                asked += $" I don't make {List(k.Never.Select(Name))}.";
            }

            return $"{stock} {plan} {asked}";
        }

        /// <summary>
        /// Server: a member told the cook what they'd like (RequestType.Cook): a keep choice,
        /// like or never for the dish in their hand, or forget. Answers in the talk's kitchen
        /// statement. Returns why not when the talk is over, for a tooltip.
        /// </summary>
        internal static string Prefer(EntityPlayer player, int npcId, int op, int itemType)
        {
            if (!(GameManager.Instance.World.GetEntity(npcId) is EntityCgNpc npc) || npc.Role != NpcRole.Cook || !NpcTalk.TalkingTo(player, npcId))
            {
                return null;
            }

            string refusal = NpcTalk.ServerRefusal(npc, player, false);
            FactionBase b = NpcSpawner.GuardedBy(npc.entityId);
            if (refusal == null && (b == null || b.Owner != npc.Faction || Standing.MemberOf(player) != b.Owner))
            {
                refusal = b?.Owner != null ? $"Only {b.Owner.Name} members get a say in my kitchen." : "This isn't my kitchen any more.";
            }

            if (refusal != null)
            {
                NpcTalk.Answer(player, npcId, Topic, refusal);
                return null;
            }

            KitchenState k = b.Kitchen;
            string item = ItemClass.GetForId(itemType)?.Name;
            string said;
            if (op >= 1 && op <= KeepChoices.Length)
            {
                k.Keep = KeepChoices[op - 1];
                said = $"{k.Keep} of each it is.";
            }
            else if (op == Like || op == Never)
            {
                if (item == null || !IsDishItem(itemType))
                {
                    NpcTalk.Answer(player, npcId, Topic, "Hold the dish you mean in your hand when you tell me, and I'll know which.");
                    return null;
                }

                List<string> into = op == Like ? k.Liked : k.Never;
                (op == Like ? k.Never : k.Liked).Remove(item);
                if (!into.Contains(item))
                {
                    into.Add(item);
                    if (into.Count > MaxListed)
                    {
                        into.RemoveAt(0);
                    }
                }

                said = op == Like ? $"{Name(item)}, coming up whenever I can." : $"No more {Name(item)} from me.";
            }
            else if (op == Forget)
            {
                k.Reset(k.For, k.Clock);
                said = "Back to cooking whatever's there, then.";
            }
            else
            {
                return null;
            }

            FactionServer.SaveLater();
            NpcTalk.Answer(player, npcId, Topic, said + " " + Report(npc, player));
            return null;
        }

        /// <summary>"cg cook": a base's cook, pantry and what they were told; for testing, stock the pantry, cook now, or set what they're told.</summary>
        internal static void Command(FactionBase b, string sub, string arg1, string arg2)
        {
            World world = GameManager.Instance.World;
            bool found = Pantry(b, false, out Vector3i pos, out TEFeatureStorage storage);
            KitchenState k = b.Kitchen;
            switch (sub)
            {
                case "add":
                {
                    ItemClass item = arg1 != null ? ItemClass.GetItemClass(arg1, true) : null;
                    if (!found || item == null || !int.TryParse(arg2, out int count) || count <= 0)
                    {
                        CommandUtil.Out(found ? "Usage: cg cook <base> add <item> <count>" : "The base has no pantry yet.");
                        return;
                    }

                    if (BaseChests.Busy(storage))
                    {
                        CommandUtil.Out("Someone has the pantry open, or just closed it.");
                        return;
                    }

                    CommandUtil.Out($"Added {BaseChests.Add(storage, item, count)} {item.Name} to the pantry of base #{b.Id}.");
                    return;
                }
                case "empty":
                    if (found && !BaseChests.Busy(storage))
                    {
                        for (int i = 0; i < storage.ItemGrid.Length; i++)
                        {
                            storage.UpdateSlot(i, ItemStack.Empty.Clone());
                        }

                        storage.SetModified();
                        CommandUtil.Out($"Emptied the pantry of base #{b.Id}.");
                    }
                    else
                    {
                        CommandUtil.Out("No pantry, or someone has it open.");
                    }

                    return;
                case "now":
                {
                    int count = int.TryParse(arg1, out int n) ? n : 1;
                    int done = 0;
                    while (found && done < count && !BaseChests.Busy(storage) && CookOne(b, storage, NpcSpawner.StaffOf(b, NpcRole.Cook)))
                    {
                        done++;
                    }

                    CommandUtil.Out($"Cooked {done} of {count}.");
                    return;
                }
                case "keep":
                    k.Keep = int.TryParse(arg1, out int keep) && keep > 0 ? keep : DefaultKeep;
                    CommandUtil.Out($"Keeping {k.Keep} of each.");
                    return;
                case "like":
                case "never":
                {
                    ItemClass item = arg1 != null ? ItemClass.GetItemClass(arg1, true) : null;
                    if (item == null || !IsDishItem(item.Id))
                    {
                        CommandUtil.Out("Usage: cg cook <base> like|never <dish item>");
                        return;
                    }

                    (sub == "like" ? k.Never : k.Liked).Remove(item.Name);
                    List<string> into = sub == "like" ? k.Liked : k.Never;
                    if (!into.Contains(item.Name))
                    {
                        into.Add(item.Name);
                    }

                    CommandUtil.Out($"Liked: {string.Join(", ", k.Liked)}. Never: {string.Join(", ", k.Never)}.");
                    return;
                }
                case "forget":
                    k.Reset(k.For, k.Clock);
                    CommandUtil.Out("Forgot what the cook was told.");
                    return;
                case "dishes":
                    CommandUtil.Out($"{Dishes.Count} dish recipes: {string.Join(", ", Dishes.Select(r => ItemClass.GetForId(r.itemValueType).Name).Distinct())}.");
                    return;
            }

            CommandUtil.Out($"Base #{b.Id}: {b.Label}, {b.Prefab} turned {b.Rotation}, corner {b.Position}.");
            CommandUtil.Out(CookSpot(b, out Vector3 spot)
                ? $"  Cook's spot {spot.x:0.0} {spot.y:0} {spot.z:0.0}{(BasePrefab.Find(b.Prefab)?.Cook == null ? " (no kitchen: near the desk)" : " (the kitchen)")}: {Describe(world, spot, -1)} / {Describe(world, spot, 0)} / {Describe(world, spot, 1)}."
                : "  No cook's spot yet (not loaded?).");
            EntityCgNpc cook = NpcSpawner.StaffOf(b, NpcRole.Cook);
            CommandUtil.Out(cook != null ? $"  Cook: {cook.entityId} at {cook.position.x:0.0} {cook.position.y:0.0} {cook.position.z:0.0}, health {cook.Health}." : "  No cook right now.");
            if (!found)
            {
                CommandUtil.Out("  No pantry yet: it's placed while the base is owned and live, once the cook is there.");
            }
            else
            {
                Vector3i[] sides = { Vector3i.forward, Vector3i.back, Vector3i.left, Vector3i.right };
                CommandUtil.Out($"  Pantry at {pos}, beside {string.Join(", ", sides.Select(s => world.GetBlock(pos + s).Block.GetBlockName()))}; door beside it: {BaseChests.BesideDoor(world, pos)}.");
                Dictionary<int, int> counts = Count(storage);
                CommandUtil.Out($"  Holds: {(counts.Count == 0 ? "nothing" : string.Join(", ", counts.Select(kv => $"{kv.Value} {ItemClass.GetForId(kv.Key).Name}")))}.");
                Recipe next = Pick(b, counts, storage, out string why);
                CommandUtil.Out($"  Next: {(next != null ? ItemClass.GetForId(next.itemValueType).Name : "nothing, " + why)}.");
            }

            ulong now = world.worldTime;
            CommandUtil.Out($"  Told: keep {k.Keep}, liked [{string.Join(", ", k.Liked)}], never [{string.Join(", ", k.Never)}] (for {k.For ?? "nobody"}). "
                + $"Clock {k.Clock}, world time {now}, a dish every {TicksPerDish} ticks, {(now > k.Clock ? (now - k.Clock) / TicksPerDish : 0)} due.");
        }

        private static string Describe(World world, Vector3 p, int dy)
        {
            Vector3i pos = new Vector3i(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y) + dy, Mathf.FloorToInt(p.z));
            BlockValue block = world.GetBlock(pos);
            return block.Block.GetBlockName() + (block.Block.IsMovementBlocked(world, pos, block, BlockFace.None) ? "*" : "");
        }
    }

    /// <summary>
    /// The cook's options in the talk dialog (Config/dialogs.xml): type="ContestedGround.CgCook,
    /// ContestedGround" with id keep5, keep10, keep20, keep40, like, never or forget. Asks the server,
    /// whose answer fills the kitchen statement. Like and never are about the dish in the player's hand.
    /// </summary>
    [Preserve]
    public class DialogActionCgCook : BaseDialogAction
    {
        public override ActionTypes ActionType => ActionTypes.AddBuff;

        public override void PerformAction(EntityPlayer player)
        {
            if (!((player as EntityPlayerLocal)?.PlayerUI?.xui?.Dialog?.Respondent is EntityCgNpc npc))
            {
                return;
            }

            int op = ID switch
            {
                "like" => Kitchen.Like,
                "never" => Kitchen.Never,
                "forget" => Kitchen.Forget,
                _ when ID.StartsWith("keep") && int.TryParse(ID.Substring(4), out int keep) => System.Array.IndexOf(Kitchen.KeepChoices, keep) + 1,
                _ => 0,
            };
            if (op <= 0)
            {
                return;
            }

            NpcTalk.Pend(Kitchen.Topic);
            Requests.Send(RequestType.Cook, npc.entityId, op | (player.inventory.holdingItemItemValue.type << 8));
        }

        public override BaseDialogAction Clone()
        {
            DialogActionCgCook copy = new DialogActionCgCook();
            CopyValues(copy);
            return copy;
        }
    }

    /// <summary>
    /// Shows the kitchen options only to the right people: id "cook" while talking to a cook, "member"
    /// while talking to the cook of the player's own faction.
    /// </summary>
    [Preserve]
    public class DialogRequirementCgCook : BaseDialogRequirement
    {
        public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
        {
            if (!(talkingTo is EntityCgNpc npc) || npc.Role != NpcRole.Cook)
            {
                return false;
            }

            return ID != "member" || (npc.Faction != null && Standing.MemberOf(player) == npc.Faction);
        }

        public override BaseDialogRequirement Clone()
        {
            DialogRequirementCgCook copy = new DialogRequirementCgCook { ID = ID, Value = Value, Tag = Tag, Owner = Owner, RequirementVisibilityType = RequirementVisibilityType };
            return copy;
        }
    }
}
