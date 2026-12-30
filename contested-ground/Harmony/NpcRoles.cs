namespace ContestedGround
{
    /// <summary>
    /// NPC roles. Each faction has one entity class per role (Config/entityclasses.xml). What a
    /// role does and doesn't do is in <see cref="NpcRoles"/>.
    /// </summary>
    internal enum NpcRole
    {
        Melee,
        Ranged,
        // A tougher target for assassination contracts.
        Officer,
        // A prisoner for rescue contracts. Doesn't fight.
        Captive,
        // A rifleman on a base's watch tower. Shoots from there and never walks off.
        Sentry,
        // Stands near the middle of a base and talks to players (Quartermaster.cs).
        Quartermaster,
        // Works on the faction's cure research at its best base, beside the quartermaster, and
        // talks to players about it (Story.cs). Doesn't fight.
        Scientist,
        // Cooks in the base's kitchen from what members put in the pantry beside them (Kitchen.cs).
        // Doesn't fight.
        Cook,
    }

    /// <summary>
    /// What each role is, in one table. Code that treats some roles differently asks for a trait
    /// here (<c>npc.Role.IsStaff()</c>) instead of listing them, so a new role is one new row.
    /// </summary>
    internal static class NpcRoles
    {
        private sealed class Traits
        {
            // The name players see, after the faction's.
            internal string Title;
            // Works at a base and keeps to one spot on one floor: no strolls, small talk or
            // sidestepping, and they walk out when their base changes hands.
            internal bool Staff;
            // Defends a base: stands between a player and a prisoner, and dying costs the base strength.
            internal bool Guard;
            // Never leaves its spot, not even to sidestep in a fight.
            internal bool StandsStill;
            // Goes and picks up its own when they're down.
            internal bool Medic;
            // Bandages itself out of a fight.
            internal bool Bandages;
        }

        // In the enum's order.
        private static readonly Traits[] table =
        {
            new Traits { Title = "Fighter", Guard = true, Medic = true, Bandages = true },
            new Traits { Title = "Gunner", Guard = true, Medic = true, Bandages = true },
            new Traits { Title = "Officer", Guard = true, Medic = true, Bandages = true },
            new Traits { Title = "Prisoner" },
            new Traits { Title = "Sentry", Guard = true, StandsStill = true, Bandages = true },
            new Traits { Title = "Quartermaster", Staff = true, StandsStill = true },
            // They can bandage: a scientist who heals matters on the cure night.
            new Traits { Title = "Scientist", Staff = true, StandsStill = true, Bandages = true },
            new Traits { Title = "Cook", Staff = true, StandsStill = true, Bandages = true },
        };

        internal static string Title(this NpcRole role) => table[(int)role].Title;

        internal static bool IsStaff(this NpcRole role) => table[(int)role].Staff;

        internal static bool IsGuard(this NpcRole role) => table[(int)role].Guard;

        internal static bool StandsStill(this NpcRole role) => table[(int)role].StandsStill;

        internal static bool PicksUpOthers(this NpcRole role) => table[(int)role].Medic;

        internal static bool Bandages(this NpcRole role) => table[(int)role].Bandages;
    }
}
