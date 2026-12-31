using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    internal static class CommandUtil
    {
        /// <summary>The player who ran a command, or null from telnet or the server console.</summary>
        internal static EntityPlayer Caller(CommandSenderInfo sender)
        {
            World world = GameManager.Instance.World;
            if (sender.RemoteClientInfo != null)
            {
                return world.GetEntity(sender.RemoteClientInfo.entityId) as EntityPlayer;
            }

            return sender.IsLocalGame ? world.GetPrimaryPlayer() : null;
        }

        /// <summary>A player by entity id or name prefix, or the caller when <paramref name="text"/> is null.</summary>
        internal static EntityPlayer Player(string text, CommandSenderInfo sender)
        {
            if (text == null)
            {
                return Caller(sender);
            }

            List<EntityPlayer> players = GameManager.Instance.World.Players.list;
            return int.TryParse(text, out int id)
                ? players.FirstOrDefault(p => p.entityId == id)
                : players.FirstOrDefault(p => p.EntityName.ToLowerInvariant().StartsWith(text.ToLowerInvariant()));
        }

        internal static void Out(string text) => SingletonMonoBehaviour<SdtdConsole>.Instance.Output(text);
    }

    /// <summary>Player command: faction standing, joining, leaving, and contracts.</summary>
    [Preserve]
    public class ConsoleCmdFaction : ConsoleCmdAbstract
    {
        public override int DefaultPermissionLevel => 1000;

        public override string[] getCommands() => new[] { "faction" };

        public override string getDescription() => "Contested Ground: your faction standing, membership, and contracts.";

        public override string getHelp() =>
            "faction                 - your standing with every faction\n" +
            "faction join            - join the faction whose base you're at (needs Friendly)\n" +
            "faction leave           - leave your faction (costs standing, unless it has no bases left)\n" +
            "faction contract        - show your contract, or open the list of contracts at the base or Bandit dead drop you're at\n" +
            "faction contract list   - open the list of contracts here even with a contract\n" +
            "faction contract abandon [story] - drop your contract (costs a little standing), or your story contract (free)";

        public override void Execute(List<string> args, CommandSenderInfo sender)
        {
            EntityPlayer player = CommandUtil.Caller(sender);
            if (player == null || !FactionServer.Running)
            {
                CommandUtil.Out("Run this as a player in a game.");
                return;
            }

            string sub = args.Count > 0 ? args[0].ToLowerInvariant() : "";
            string reply = sub switch
            {
                "join" => Requests.Handle(player, RequestType.Join, 0, default),
                "leave" => Requests.Handle(player, RequestType.Leave, 0, default),
                "contract" when args.Count > 1 && args[1].ToLowerInvariant() == "abandon" =>
                    Requests.Handle(player, RequestType.AbandonContract, args.Count > 2 && args[2].ToLowerInvariant() == "story" ? (int)ContractSlot.Story : 0, default),
                "contract" when args.Count > 1 && args[1].ToLowerInvariant() == "list" => Requests.Handle(player, RequestType.Contract, 0, default),
                "contract" => Contracts.TypeOf(player) != ContractType.None || Contracts.TypeOf(player, ContractSlot.Story) != ContractType.None
                    ? Contracts.Describe(player) : Requests.Handle(player, RequestType.Contract, 0, default),
                _ => Requests.StandingReport(player),
            };
            CommandUtil.Out(reply ?? (sub == "contract" ? "Pick a contract in the window." : "Done."));
        }
    }

    /// <summary>Admin and testing command for the faction war.</summary>
    [Preserve]
    public class ConsoleCmdContestedGround : ConsoleCmdAbstract
    {
        public override string[] getCommands() => new[] { "cg" };

        public override string getDescription() => "Contested Ground admin and testing commands.";

        public override string getHelp() =>
            "cg status                          - bases, NPCs, blood moon\n" +
            "cg tick                            - run one round of the distant war\n" +
            "cg bloodmoon                       - apply end-of-blood-moon losses to undefended bases\n" +
            "cg capture <base> <faction|none>   - give a base to a faction, or make it fall\n" +
            "cg strength <base> <0-100>         - set a base's strength\n" +
            "cg standing <faction> <value> [player] - set standing\n" +
            "cg member <faction|none> [player]  - set membership\n" +
            "cg found <player1|player2|player3> <name> [player=<id>] - found a player faction for yourself (or a player), free and anywhere (testing)\n" +
            "cg disband <id or whole name>      - disband a player faction: its bases fall and its slot is free\n" +
            "cg npc <faction|neutral> <melee|ranged|officer|captive> [base] - spawn an NPC near you, or guarding a base\n" +
            "cg npcs                            - list NPCs with health, target and AI tasks\n" +
            "cg say <npc id> <pool>             - make an NPC say a line: idle, war_<faction>, friend, search, found, fight, fight_reload, fight_got, special_<kind>\n" +
            "cg debug                           - turn the NPC diagnostics in the game log on or off\n" +
            "cg perf [start|stop]               - what the mod's systems cost: start measuring, stop, or show it so far\n" +
            "cg special <tank|jogger|spitter|snatcher> [base] - spawn a special near you, or heading for a base\n" +
            "cg raid [base] [faction]           - send a squad at a base a player is near (default: nearest base, a rival)\n" +
            "cg hunt [faction] [player]         - send a hunt squad after a player (default: you, a faction hostile to you)\n" +
            "cg rebuild                         - rebuild bases from the base POIs\n" +
            "cg observe <base>                  - keep a base loaded and live without a player (testing); again to stop\n" +
            "cg posts <base>                    - check the base's sentry posts, sentry round, and quartermaster spot (needs it loaded)\n" +
            "cg chest <base> [add <item> <count>|wreck [count]|repair] - the supply chest and what the base needs; testing: stock it, break blocks, repair now\n" +
            "cg cook <base> [add <item> <count>|empty|now [n]|keep <n>|like <dish>|never <dish>|forget|dishes] - the cook, the pantry and what's next; testing: stock or empty it, cook now, set what members asked\n" +
            "cg deaddrops                       - every trader compound and its Bandit dead drop; places missing ones in loaded compounds\n" +
            "cg storypois [restock]             - the story POIs (clinics, air stations, evacuation sites, ground zero), their objectives, and ground zero's specials; restock puts each loaded objective's item back\n" +
            "cg selftest                        - check the mod's XML loaded";

        public override void Execute(List<string> args, CommandSenderInfo sender)
        {
            if (!FactionServer.Running)
            {
                CommandUtil.Out("The faction server isn't running.");
                return;
            }

            Territory territory = FactionServer.Territory;
            string sub = args.Count > 0 ? args[0].ToLowerInvariant() : "status";
            FactionBase Base(int i) => args.Count > i && int.TryParse(args[i], out int id) ? territory.Find(id) : null;
            // Free player faction slots aren't factions yet.
            Faction FactionArg(int i) => args.Count > i && Factions.Find(args[i]) is Faction f && f.Active ? f : null;
            string Arg(int i) => args.Count > i ? args[i] : null;

            switch (sub)
            {
                case "status":
                    Status(sender);
                    break;
                case "tick":
                    List<BaseEvent> events = FactionServer.ForceWarTick();
                    CommandUtil.Out($"War tick: {events.Count(e => e.Captured)} captures, {events.Count(e => e.LiveRaid)} live raids.");
                    Status(sender);
                    break;
                case "bloodmoon":
                    FactionServer.BloodMoonEnded();
                    Status(sender);
                    break;
                case "capture":
                {
                    FactionBase b = Base(1);
                    if (b == null)
                    {
                        CommandUtil.Out("Unknown base.");
                    }
                    else if (Arg(2)?.ToLowerInvariant() == "none")
                    {
                        b.Owner = null;
                        b.Strength = 0f;
                        FactionServer.Changed();
                        CommandUtil.Out($"Base #{b.Id} has fallen.");
                    }
                    else if (FactionArg(2) is Faction f)
                    {
                        FactionServer.Capture(b, f);
                        CommandUtil.Out($"Base #{b.Id} now belongs to {f.Name}.");
                    }
                    else
                    {
                        CommandUtil.Out("Unknown faction.");
                    }

                    break;
                }
                case "strength":
                {
                    FactionBase b = Base(1);
                    if (b == null || !float.TryParse(Arg(2), out float value))
                    {
                        CommandUtil.Out("Usage: cg strength <base> <0-100>");
                        break;
                    }

                    FactionServer.AddStrength(b, Mathf.Clamp(value, 0f, Territory.MaxStrength) - b.Strength);
                    CommandUtil.Out($"Base #{b.Id}: {b.Label}, strength {b.Strength:0}.");
                    break;
                }
                case "standing":
                {
                    Faction f = FactionArg(1);
                    EntityPlayer player = CommandUtil.Player(Arg(3), sender);
                    if (f == null || player == null || !int.TryParse(Arg(2), out int value))
                    {
                        CommandUtil.Out("Usage: cg standing <faction> <value> [player]");
                        break;
                    }

                    Standing.Set(player, f, value);
                    CommandUtil.Out(Requests.StandingReport(player));
                    break;
                }
                case "member":
                {
                    Faction f = FactionArg(1);
                    EntityPlayer player = CommandUtil.Player(Arg(2), sender);
                    if (player == null || (f == null && Arg(1)?.ToLowerInvariant() != "none"))
                    {
                        CommandUtil.Out("Usage: cg member <faction|none> [player]");
                        break;
                    }

                    Standing.SetMember(player, f);
                    CommandUtil.Out(Requests.StandingReport(player));
                    break;
                }
                case "found":
                {
                    Faction slot = Factions.ById(Arg(1));
                    // A trailing player=<id or name> founds it for someone else, such as a stand-in (testing).
                    string other = args.Count > 3 && args[args.Count - 1].StartsWith("player=") ? args[args.Count - 1].Substring(7) : null;
                    string name = PlayerFactions.Clean(string.Join(" ", args.Skip(2).Take(args.Count - 2 - (other != null ? 1 : 0))));
                    EntityPlayer player = other != null ? CommandUtil.Player(other, sender) : CommandUtil.Caller(sender);
                    string why = player == null ? "Run this as a player." : slot == null || !slot.PlayerMade ? "Usage: cg found <player1|player2|player3> <name>"
                        : slot.Active ? $"{slot.Name} has that slot." : Standing.MemberOf(player) != null ? $"Leave {Standing.MemberOf(player).Name} first."
                        : PlayerFactions.StillOut(slot) ? "That slot's last faction still has NPCs out." : PlayerFactions.NameProblem(name);
                    if (why != null)
                    {
                        CommandUtil.Out(why);
                        break;
                    }

                    PlayerFactions.Start(player, slot, name);
                    CommandUtil.Out(Requests.StandingReport(player));
                    break;
                }
                case "disband":
                {
                    // Can't be undone, so only an exact id or whole name, never a prefix.
                    string which = string.Join(" ", args.Skip(1));
                    Faction f = Factions.Active.FirstOrDefault(x => x.PlayerMade && (x.Id == which || string.Equals(x.Name, which, System.StringComparison.OrdinalIgnoreCase)));
                    if (f == null)
                    {
                        CommandUtil.Out("Usage: cg disband <id or whole name of a player faction>");
                        break;
                    }

                    PlayerFactions.Disband(f);
                    CommandUtil.Out($"Disbanded. {f.SlotName} is free.");
                    break;
                }
                case "npc":
                {
                    EntityPlayer player = CommandUtil.Caller(sender);
                    Faction f = FactionArg(1);
                    FactionBase b = Base(3);
                    if ((player == null && b == null) || (f == null && Arg(1)?.ToLowerInvariant() != Npcs.NeutralId) || !System.Enum.TryParse(Arg(2) ?? "ranged", true, out NpcRole role))
                    {
                        CommandUtil.Out("Usage: cg npc <faction|neutral> <melee|ranged|officer|captive> [base]");
                        break;
                    }

                    // At a base it guards the base; next to a player it stays where it is.
                    Vector3 pos = player != null ? player.position + player.GetLookVector().normalized * 4f + Vector3.up : b.Center;
                    if (b != null && !Npcs.FindFloor(b, 2f, Mathf.Max(4f, b.Radius * 0.6f), out pos))
                    {
                        CommandUtil.Out("No loaded ground at that base.");
                        break;
                    }

                    EntityCgNpc npc = Npcs.Spawn(f, role, pos);
                    if (npc != null && b != null)
                    {
                        npc.SetPost(b.Center, Mathf.Max(6f, b.Radius * 0.7f), false);
                    }

                    CommandUtil.Out(npc != null ? $"Spawned {Npcs.ClassName(f, role)} ({npc.entityId}) at {pos}." : "Spawn failed.");
                    break;
                }
                case "npcs":
                    ListNpcs();
                    break;
                case "say":
                {
                    if (!(int.TryParse(Arg(1), out int id) && GameManager.Instance.World.GetEntity(id) is EntityCgNpc npc) || Arg(2) == null)
                    {
                        CommandUtil.Out("Usage: cg say <npc id> <pool>");
                        break;
                    }

                    CommandUtil.Out(NpcVoices.Say(npc, Arg(2).ToLowerInvariant()) ? $"NPC {id} ({NpcVoices.VoiceOf(npc)}) said a line." : $"NPC {id} has nothing to say from {Arg(2)}, or it or someone near it is talking.");
                    break;
                }
                case "debug":
                    NpcDebug.On = !NpcDebug.On;
                    CommandUtil.Out($"NPC diagnostics in the game log ([CG-NPC] lines): {(NpcDebug.On ? "on" : "off")}.");
                    break;
                case "perf":
                    if (Arg(1) == "start")
                    {
                        Perf.Start();
                        CommandUtil.Out("Measuring. \"cg perf\" shows it so far, \"cg perf stop\" ends it.");
                        break;
                    }

                    if (Arg(1) == "stop")
                    {
                        Perf.Stop();
                    }

                    Perf.Report().ForEach(CommandUtil.Out);
                    break;
                case "hunt":
                {
                    EntityPlayer player = CommandUtil.Player(Arg(2), sender);
                    if (player == null)
                    {
                        CommandUtil.Out("Usage: cg hunt [faction] [player]");
                        break;
                    }

                    Faction f = FactionArg(1) ?? Factions.Active.FirstOrDefault(x => Standing.RankWith(player, x) == Rank.Hostile) ?? Factions.ById("bandits");
                    FactionBase from = territory.Bases.Where(x => x.Owner == f).OrderBy(x => x.DistanceTo(player.position)).FirstOrDefault()
                        ?? territory.Nearest(player.position);
                    CommandUtil.Out(from == null ? "There are no bases." : NpcSpawner.StartHunt(player, f, from) ?? $"{f.Name} hunters are after {player.EntityName}.");
                    break;
                }
                case "special":
                {
                    int kind = Arg(1) != null ? SpecialZombies.KindIndex(Arg(1)) : -1;
                    FactionBase b = Base(2);
                    EntityPlayer player = CommandUtil.Caller(sender);
                    if (kind < 0 || (b == null && player == null))
                    {
                        CommandUtil.Out("Usage: cg special <tank|jogger|spitter|snatcher> [base]");
                        break;
                    }

                    EntityAlive zombie = b != null
                        ? SpecialZombies.Spawn(kind, b)
                        : EntityFactory.CreateEntity(EntityClass.FromString(new[] { "cgZombieTank", "cgZombieJogger", "cgZombieSpitter", "cgZombieSnatcher" }[kind]), player.position + player.GetLookVector().normalized * 8f + Vector3.up) as EntityAlive;
                    if (zombie != null && b == null)
                    {
                        GameManager.Instance.World.SpawnEntityInWorld(zombie);
                    }

                    CommandUtil.Out(zombie != null ? $"Spawned a special ({zombie.entityId})." : "Spawn failed.");
                    break;
                }
                case "raid":
                {
                    // Defaults: the faction base nearest the caller, attacked by one of its owner's rivals.
                    EntityPlayer caller = CommandUtil.Caller(sender);
                    FactionBase b = Base(1) ?? (caller != null ? territory.Bases.Where(x => x.Owner != null).OrderBy(x => x.DistanceTo(caller.position)).FirstOrDefault() : null);
                    Faction f = FactionArg(2) ?? Factions.All.Where(x => x.IsRivalOf(b?.Owner)).OrderBy(_ => Random.value).FirstOrDefault()
                        ?? Factions.Active.FirstOrDefault(x => x != b?.Owner);
                    if (b == null || f == null)
                    {
                        CommandUtil.Out("Usage: cg raid [base] [faction]");
                        break;
                    }

                    CommandUtil.Out(NpcSpawner.StartRaid(b, f) ?? $"{f.Name} raid on base #{b.Id} started.");
                    break;
                }
                case "observe":
                {
                    FactionBase b = Base(1);
                    CommandUtil.Out(b == null ? "Unknown base." : FactionServer.ToggleObserver(b) ? $"Keeping base #{b.Id} loaded and live." : $"Stopped observing base #{b.Id}.");
                    break;
                }
                case "posts":
                {
                    FactionBase b = Base(1);
                    if (b == null)
                    {
                        CommandUtil.Out("Unknown base.");
                        break;
                    }

                    World world = GameManager.Instance.World;
                    string Name(Vector3 p, int dy)
                    {
                        Vector3i pos = new Vector3i(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y) + dy, Mathf.FloorToInt(p.z));
                        BlockValue block = world.GetBlock(pos);
                        return block.Block.GetBlockName() + (block.Block.IsMovementBlocked(world, pos, block, BlockFace.None) ? "*" : "");
                    }

                    CommandUtil.Out($"Base #{b.Id} {b.Prefab} turned {b.Rotation}, corner {b.Position}, size {b.Size}. Blocks: under / feet / head (* blocks movement).");
                    foreach (Vector3 p in b.Posts)
                    {
                        CommandUtil.Out($"  post {p.x:0.0} {p.y:0} {p.z:0.0}: {Name(p, -1)} / {Name(p, 0)} / {Name(p, 1)}");
                    }

                    // The sentries' round: every point should have a floor under it and room to stand.
                    CommandUtil.Out($"  round of {b.Route.Length} points (T = tower stop):");
                    for (int i = 0; i < b.Route.Length; i++)
                    {
                        Vector3 p = b.Route[i].At;
                        CommandUtil.Out($"    {i}{(b.Route[i].Tower ? " T" : "")} {p.x:0.0} {p.y:0} {p.z:0.0}: {Name(p, -1)} / {Name(p, 0)} / {Name(p, 1)}");
                    }

                    CommandUtil.Out(NpcSpawner.QuartermasterSpot(b, out Vector3 desk) ? $"  quartermaster {desk.x:0.0} {desk.y:0} {desk.z:0.0}: {Name(desk, -1)} / {Name(desk, 0)} / {Name(desk, 1)}" : "  no quartermaster spot (not loaded?)");
                    break;
                }
                case "chest":
                {
                    FactionBase b = Base(1);
                    if (b == null)
                    {
                        CommandUtil.Out("Usage: cg chest <base> [add <item> <count>|wreck [count]|repair]");
                        break;
                    }

                    SupplyChest.Command(b, Arg(2)?.ToLowerInvariant(), Arg(3), Arg(4));
                    break;
                }
                case "cook":
                {
                    FactionBase b = Base(1);
                    if (b == null)
                    {
                        CommandUtil.Out("Usage: cg cook <base> [add <item> <count>|empty|now [n]|keep <n>|like <dish>|never <dish>|forget|dishes]");
                        break;
                    }

                    Kitchen.Command(b, Arg(2)?.ToLowerInvariant(), Arg(3), Arg(4));
                    break;
                }
                case "deaddrops":
                    DeadDrops.Command(CommandUtil.Caller(sender));
                    break;
                case "storypois":
                    StoryPois.Command(CommandUtil.Caller(sender), Arg(1)?.ToLowerInvariant());
                    break;
                case "rebuild":
                    FactionServer.Rebuild();
                    Status(sender);
                    break;
                case "selftest":
                    SelfTest.Run();
                    break;
                default:
                    CommandUtil.Out(getHelp());
                    break;
            }
        }

        // For testing NPC behavior: every NPC with where it is, its health, what it's fighting,
        // and the AI tasks it's running.
        private static void ListNpcs()
        {
            List<EntityCgNpc> npcs = GameManager.Instance.World.Entities.list.OfType<EntityCgNpc>().ToList();
            CommandUtil.Out($"{npcs.Count} NPCs.");
            foreach (EntityCgNpc npc in npcs)
            {
                EntityAlive target = npc.GetAttackTarget();
                string tasks = npc.aiManager == null ? "" : string.Join(",", npc.aiManager.tasks.GetExecutingTasks().Select(t => t.action.GetType().Name.Replace("EAI", "")));
                string targets = npc.aiManager == null ? "" : string.Join(",", npc.aiManager.targetTasks.GetExecutingTasks().Select(t => t.action.GetType().Name.Replace("EAI", "")));
                CommandUtil.Out($"  {npc.entityId} {EntityClass.list[npc.entityClass].entityClassName} at {npc.position.x:0} {npc.position.y:0} {npc.position.z:0}, "
                    + $"health {npc.Health}/{npc.GetMaxHealth()}, holding {npc.inventory.holdingItem.Name}, "
                    + $"target {(target != null ? $"{target.EntityName} {target.entityId} ({Mathf.Sqrt(npc.GetDistanceSq(target)):0} m)" : "none")}, "
                    + $"body {npc.Look.Body} in {npc.Look.Set} ({npc.equipment.GetArmor().Count} armor pieces, head bone {(npc.emodel?.GetHeadTransform() != null ? "yes" : "no")}, hit colliders {(npc.emodel?.physicsBody != null ? "yes" : "no")}), "
                    + $"tasks [{tasks}] targeting [{targets}] (of {npc.aiManager?.tasks.Tasks.Count ?? 0}, AI rate {npc.aiActiveScale:0.#}, updating {npc.CanUpdateEntity()}), post {(npc.PostRadius > 0f ? $"{npc.Post.x:0} {npc.Post.z:0} r{npc.PostRadius:0}{(npc.Rush ? " rush" : "")}" : "none")}");
            }
        }

        private static void Status(CommandSenderInfo sender)
        {
            EntityPlayer caller = CommandUtil.Caller(sender);
            Territory territory = FactionServer.Territory;
            CommandUtil.Out($"{territory.Bases.Count} bases. Blood moon: {(BloodMoon.Active ? "yes" : "no")}. NPCs: {NpcSpawner.Summary()}.");
            foreach (Faction f in Factions.Active)
            {
                string slot = f.PlayerMade ? $" (player faction, {f.Id}, {PlayerStore.All.Count(r => r.Member == f)} members)" : "";
                CommandUtil.Out($"  {f.Name}{slot}: {territory.Bases.Count(b => b.Owner == f)} bases");
            }

            foreach (FactionBase b in territory.Bases)
            {
                string distance = caller != null ? $", {b.DistanceTo(caller.position):0} m away" : "";
                string flags = (b.Live ? ", live" : "") + (b.RaidingFaction != null ? $", raided by {b.RaidingFaction.Name}" : "");
                CommandUtil.Out($"  #{b.Id} {b.Owner?.Name ?? "fallen"} {b.Prefab} tier {b.Tier} (turned {b.Rotation}), strength {b.Strength:0}, at {b.Center.x:0} {b.Center.z:0}{distance}{flags}");
            }
        }
    }
}
