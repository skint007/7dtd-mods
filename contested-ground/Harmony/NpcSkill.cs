namespace ContestedGround
{
    /// <summary>
    /// How good an NPC is with a gun. Rookies miss often, shoot slowly and fumble reloads;
    /// veterans are steadier. Rolled from the entity id, 40% rookies, 40% regulars, 20% veterans.
    /// Officers are always veterans.
    /// </summary>
    internal sealed class NpcSkill
    {
        internal static readonly NpcSkill Rookie = new NpcSkill("rookie", 0.8f, 1.6f, 1.5f);
        internal static readonly NpcSkill Regular = new NpcSkill("regular", 0.65f, 1.2f, 1f);
        internal static readonly NpcSkill Veteran = new NpcSkill("veteran", 0.55f, 1f, 0.6f);

        internal readonly string Name;

        /// <summary>
        /// How far shots stray from the chest, in meters, out to 12 m; it grows with distance
        /// beyond that. About half a body width for a veteran, so even they miss up close.
        /// </summary>
        internal readonly float Spread;

        /// <summary>Multiplier on the pause between trigger pulls and on reload time.</summary>
        internal readonly float Slowness;

        /// <summary>Seconds from spotting a target to the first shot.</summary>
        internal readonly float Reaction;

        private NpcSkill(string name, float spread, float slowness, float reaction)
        {
            Name = name;
            Spread = spread;
            Slowness = slowness;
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
