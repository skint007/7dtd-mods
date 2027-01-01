using System.Collections.Generic;

namespace ContestedGround
{
    /// <summary>
    /// Standing and base strength from kills. Runs on the server, where zombies and NPCs die.
    ///
    /// - Killing a faction's NPC costs standing with it, gains a little with its rivals up to a
    ///   daily cap, and weakens the base it guarded.
    /// - Killing zombies at a base during a blood moon earns standing with its owner, capped
    ///   per player per night.
    /// - Killing a special zombie anywhere near a base earns more.
    ///
    /// Someone downed (Downed.cs) only counts once they die, finished off or bled out, and the
    /// kill is whoever downed them, so picking someone up and downing them again pays nothing.
    /// </summary>
    internal static class KillRewards
    {
        internal const int NpcKillPenalty = 8;
        // What each rival of the victim's faction gives for a kill, and at most in a game day.
        internal const int RivalKillStanding = 1;
        internal const int RivalKillDayCap = 10;
        internal const float GuardStrengthLoss = 6f;
        internal const int BloodMoonKillStanding = 1;
        internal const int SpecialKillStanding = 5;
        internal const int BloodMoonNightCap = 25;

        // How far from a base a kill still counts as defending it.
        private const float DefenseMargin = 40f;

        private static readonly Dictionary<int, int> earnedTonight = new Dictionary<int, int>();

        internal static void Clear() => earnedTonight.Clear();

        internal static void OnKilled(EntityAlive killed, EntityAlive killer)
        {
            if (killed == null || !FactionServer.Running)
            {
                return;
            }

            killer = Downed.CreditFor(killed, killer);

            Territory territory = FactionServer.Territory;
            FactionBase near = territory.At(killed.position, DefenseMargin);

            Faction npcFaction = Npcs.FactionOf(killed);
            // A disbanded player faction's stragglers cost no standing and no base strength.
            if (npcFaction != null && !npcFaction.Active)
            {
                Contracts.OnNpcKilled(killed, killer as EntityPlayer);
                return;
            }

            if (npcFaction != null)
            {
                // A guard dying weakens its own faction's base, whoever killed it and wherever it
                // was lured to. A player who brings it to 0 takes it for their faction; without
                // one, it falls. On a raid contract they take it for whoever gave it. Only the base's own guards count: not its quartermaster, scientist or cook,
                // nor a hunter passing by.
                FactionBase guarded = killed is EntityCgNpc guard && guard.Role.IsGuard() ? NpcSpawner.BaseOf(killed.entityId) : null;
                if (guarded != null && guarded.Owner == npcFaction && guarded.Live)
                {
                    Faction attacker = killer is EntityPlayer p ? Contracts.RaidGiver(p, guarded) ?? Standing.MemberOf(p) : Npcs.FactionOf(killer);
                    FactionServer.AddStrength(guarded, -GuardStrengthLoss, attacker);
                }

                if (killer is EntityPlayer player)
                {
                    Standing.Killed(player, npcFaction, NpcKillPenalty);
                }

                Contracts.OnNpcKilled(killed, killer as EntityPlayer);

                return;
            }

            if (!(killer is EntityPlayer defender) || !(killed is EntityZombie) || near?.Owner == null)
            {
                return;
            }

            if (SpecialZombies.IsSpecial(killed))
            {
                Standing.Change(defender, near.Owner, SpecialKillStanding, $"You killed a {SpecialZombies.NameOf(killed)} at a {near.Owner.Name} base.");
            }
            else if (BloodMoon.Active)
            {
                earnedTonight.TryGetValue(defender.entityId, out int earned);
                if (earned < BloodMoonNightCap)
                {
                    earnedTonight[defender.entityId] = earned + BloodMoonKillStanding;
                    // Too small for a message each time; it adds up over the night.
                    Standing.Set(defender, near.Owner, Standing.Get(defender, near.Owner) + BloodMoonKillStanding);
                }
            }
        }

        /// <summary>Tells each defender what the night earned them and resets the caps.</summary>
        internal static void BloodMoonEnded()
        {
            World world = GameManager.Instance.World;
            foreach (KeyValuePair<int, int> entry in earnedTonight)
            {
                if (world.GetEntity(entry.Key) is EntityPlayer player)
                {
                    Standing.Notify(player, $"Holding the line tonight earned you {entry.Value} standing.");
                }
            }

            earnedTonight.Clear();
        }
    }
}
