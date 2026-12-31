using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// A car you got going by the road (<see cref="TEFeatureCgCar"/>). It drives like the
    /// game's 4x4 and is serviced the same way (repair kits, gas cans, a lock), but it was never
    /// a kit you built, so it can't be picked up into your pack. Its look (<see cref="CarLook"/>)
    /// rides in the item value's metadata, which the game already saves and sends with the car.
    /// </summary>
    [Preserve]
    public class EntityCgCar : EntityVJeep
    {
        /// <summary>The item value's metadata key that holds the car's look seed.</summary>
        internal const string LookKey = "cgLook";

        private int paintedSeed = -1;
        private bool paintedLights;

        public override bool AllowActivationCommand(ReadOnlySpan<char> _commandName, EntityPlayerLocal _playerFocusing)
        {
            if (CommandIs(_commandName, "take"))
            {
                return false;
            }

            return base.AllowActivationCommand(_commandName, _playerFocusing);
        }

        public override void Update()
        {
            base.Update();
            if (GameManager.IsDedicatedServer)
            {
                return;
            }

            ItemValue value = vehicle?.itemValue;
            if (value == null || ModelTransform == null)
            {
                return;
            }

            int seed = LookOf(value);
            if (seed == paintedSeed && IsHeadlightOn == paintedLights)
            {
                return;
            }

            paintedSeed = seed;
            paintedLights = IsHeadlightOn;
            CarPaint.Apply(ModelTransform, seed, IsHeadlightOn);
        }

        // The nine paints a 0.14 roadside car came in. A car salvaged then has no look in its
        // metadata: its item seed is one of these as RGB565.
        private static readonly string[] OldPaints = { "E6E6E3", "A9ACAF", "62666B", "222326", "8C1C17", "1E3B66", "2E4733", "B8A88A", "4E1C20" };

        private static System.Collections.Generic.Dictionary<int, int> oldPaintOf;

        // the palette paint of a 0.14 car's item seed, or -1 when the seed isn't one of those
        private static int OldPaint(int seed)
        {
            if (oldPaintOf == null)
            {
                oldPaintOf = new System.Collections.Generic.Dictionary<int, int>();
                foreach (string hex in OldPaints)
                {
                    ColorUtility.TryParseHtmlString("#" + hex, out Color c);
                    int r = Mathf.Clamp(Mathf.RoundToInt(c.r * 31f), 0, 31);
                    int g = Mathf.Clamp(Mathf.RoundToInt(c.g * 63f), 0, 63);
                    int b = Mathf.Clamp(Mathf.RoundToInt(c.b * 31f), 0, 31);
                    int packed = (r << 11) | (g << 5) | b;
                    oldPaintOf[packed == 0 ? 1 : packed] = CarLook.NearestPaint(c);
                }
            }

            return oldPaintOf.TryGetValue(seed, out int paint) ? paint : -1;
        }

        /// <summary>
        /// The look seed a driven car carries. One with none in its metadata rolls a look from its
        /// item seed, which the game saves and sends with the car (the entity id is no use: a
        /// car unloaded and loaded again gets a new one). If that seed is one of 0.14's nine
        /// paints, the car was salvaged then and keeps that paint, as a chosen one; otherwise it
        /// was never a roadside car (placed from the creative menu) and rolls everything.
        /// </summary>
        internal static int LookOf(ItemValue value)
        {
            if (value.TryGetMetadata(LookKey, out int look))
            {
                return look;
            }

            int rolled = (int)((((uint)value.Seed + 1u) * 2654435761u) >> 1) & CarLook.Rolled;
            int paint = OldPaint(value.Seed);
            if (paint >= 0)
            {
                return CarLook.PaintChosen | (rolled & ~31) | paint;
            }

            return rolled == 0 ? 32 : rolled;
        }

        /// <summary>
        /// On the server: replaces a roadside car that is ready to go with a car to drive, the
        /// same place, way round and look, its gas in the tank, its engine as its health and
        /// whatever was in the glovebox in the trunk.
        /// </summary>
        internal static bool FromBlock(World world, Vector3i pos, BlockValue block, TileEntityComposite te, TEFeatureCgCar car, EntityPlayer player)
        {
            int classId = EntityClass.FromString(car.Vehicle);
            ItemClass itemClass = ItemClass.GetItemClass(car.Vehicle + "Placeable", true);
            if (!EntityClass.list.ContainsKey(classId) || itemClass == null)
            {
                Debug.LogError($"[ContestedGround] salvage car at {pos} names vehicle '{car.Vehicle}', which has no entity class or Placeable item");
                return false;
            }

            Block b = block.Block;
            Quaternion rot = b.shape.GetRotation(block);
            Vector3 offset = Vector3.zero;
            if (b.Properties.Values.ContainsKey("ModelOffset"))
            {
                offset = StringParsers.ParseVector3(b.Properties.Values["ModelOffset"]);
            }

            Vector3 at = pos.ToVector3() + new Vector3(0.5f, 0f, 0.5f) + rot * offset + Vector3.up * 0.35f;

            var value = new ItemValue(itemClass.Id, 1, 3);
            value.UseTimes = Mathf.Clamp(value.MaxUseTimes * (1f - car.Engine / 100f), 0f, value.MaxUseTimes - 1f);
            TEFeatureCgFuel fuel = te.GetFeature<TEFeatureCgFuel>();
            // Meta is the fuel level × 50 (Vehicle.SetItemValue), and a level is 25 gas cans
            // (EntityVehicle.cFuelItemScale): the tank holds what siphoning would have given
            int gas = Mathf.Max(0, fuel?.Fuel ?? 0);
            value.Meta = Mathf.RoundToInt(gas / EntityVehicle.cFuelItemScale * 50f);
            value.SetMetadata(LookKey, car.LookSeed());

            // the car to drive first: if it can't be made, the roadside car and its glovebox stay
            Entity entity = null;
            try
            {
                entity = EntityFactory.CreateEntity(classId, at, new Vector3(0f, rot.eulerAngles.y, 0f));
            }
            catch (Exception e)
            {
                Debug.LogError($"[ContestedGround] couldn't make the {car.Vehicle} for the car at {pos}: {e}");
            }

            if (!(entity is EntityVehicle vehicle) || vehicle.GetVehicle() == null)
            {
                Debug.LogError($"[ContestedGround] the {car.Vehicle} for the car at {pos} isn't a working vehicle");
                if (entity != null)
                {
                    UnityEngine.Object.Destroy(entity.gameObject);
                }

                return false;
            }

            entity.SetSpawnerSource(EnumSpawnerSource.StaticSpawner);
            vehicle.GetVehicle().SetItemValue(value);
            PlatformUserIdentifierAbs owner = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId)?.PrimaryId;
            if (owner != null)
            {
                vehicle.SetOwner(owner);
            }

            TEFeatureStorage storage = te.GetFeature<TEFeatureStorage>();
            if (storage?.itemGrid?.items != null)
            {
                // a glovebox nobody searched has no loot yet: the game rolls it on first opening
                if (!storage.itemGrid.PlayerOwned && !storage.itemGrid.Touched)
                {
                    GameManager.Instance.lootManager.LootContainerOpened(storage, player.entityId, b.Tags);
                    storage.itemGrid.Touch();
                }

                // copies: clearing the grid empties its own stacks in place
                ItemStack[] glovebox = Array.ConvertAll(storage.itemGrid.items, s => s?.Clone());
                // one change, not a sync per slot that reaches clients after the block is gone
                storage.itemGrid.suppressChanged = true;
                storage.itemGrid.Clear();
                storage.itemGrid.suppressChanged = false;
                var left = new System.Collections.Generic.List<ItemStack>();
                foreach (ItemStack stack in glovebox)
                {
                    if (stack != null && !stack.IsEmpty() && (vehicle.bag == null || !vehicle.bag.AddItem(stack)) && !stack.IsEmpty())
                    {
                        left.Add(stack);
                    }
                }

                // what the trunk can't hold goes in a loot bag beside the car, which lasts like
                // any dropped backpack, not a loose item that despawns in a minute
                if (left.Count > 0)
                {
                    GameManager.Instance.DropContentInLootContainerServer(-1, "DroppedLootContainer", at + Vector3.up, left.ToArray(), _skipIfEmpty: true);
                }
            }

            world.SetBlockRPC(pos, BlockValue.Air);
            world.SpawnEntityInWorld(entity);
            SingletonMonoBehaviour<ConnectionManager>.Instance.SendPackage(NetPackageManager.GetPackage<NetPackageVehicleCount>().Setup());
            Debug.Log($"[ContestedGround] {player.EntityName} got the car at {pos} going ({car.Vehicle}, engine {car.Engine}%, gas {gas})");
            return true;
        }
    }
}
