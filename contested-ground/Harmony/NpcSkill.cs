namespace ContestedGround
{
    /// <summary>
    /// How good an NPC is with a gun. Rookies miss often and shoot slowly; veterans rarely
    /// miss. Rolled from the entity id, 40% rookies, 40% regulars, 20% veterans. Officers
    /// are always veterans.
    /// </summary>
    internal sealed class NpcSkill
    {
        internal static readonly NpcSkill Rookie = new NpcSkill("rookie", 6f, 2f, 1.5f);
        internal static readonly NpcSkill Regular = new NpcSkill("regular", 3.5f, 1.5f, 1f);
        internal static readonly NpcSkill Veteran = new NpcSkill("veteran", 1.5f, 1f, 0.5f);

        internal readonly string Name;

        /// <summary>Widest miss in degrees. Shots spread up to this, mostly near the middle.</summary>
        internal readonly float AimError;

        /// <summary>Multiplier on the gun's time between shots.</summary>
        internal readonly float FireDelay;

        /// <summary>Seconds from spotting a target to the first shot.</summary>
        internal readonly float Reaction;

        private NpcSkill(string name, float aimError, float fireDelay, float reaction)
        {
            Name = name;
            AimError = aimError;
            FireDelay = fireDelay;
            Reaction = reaction;
        }

        internal static NpcSkill For(int entityId, NpcRole role)
        {
            if (role == NpcRole.Officer)
            {
                return Veteran;
            }

            uint roll = (unchecked((uint)entityId * 2654435761u) >> 16) % 100;
            return roll < 40 ? Rookie : roll < 80 ? Regular : Veteran;
        }
    }
}
