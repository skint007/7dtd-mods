namespace ContestedGround
{
    /// <summary>
    /// The guns NPCs carry and how they handle them. Each item (cgNpc[Name] in items.xml) is the
    /// vanilla gun with its own magazine, fire rate and damage. NPCs never run out of spare
    /// ammo, but they empty the magazine and reload. Picked from the entity id like the NPC's
    /// looks, so every machine shows the same gun.
    /// </summary>
    internal sealed class NpcGun
    {
        internal static readonly NpcGun PipePistol = new NpcGun("cgNpcPipePistol", 1, 1, 0.8f, 2.5f, 30f);
        internal static readonly NpcGun Pistol = new NpcGun("cgNpcPistol", 1, 1, 0.5f, 2f, 35f);
        internal static readonly NpcGun Smg = new NpcGun("cgNpcSmg", 3, 6, 0.8f, 3.5f, 30f);
        internal static readonly NpcGun PipeShotgun = new NpcGun("cgNpcPipeShotgun", 1, 1, 1.2f, 2.6f, 18f);
        internal static readonly NpcGun DoubleBarrel = new NpcGun("cgNpcDoubleBarrel", 1, 1, 0.8f, 2.6f, 18f);
        internal static readonly NpcGun PumpShotgun = new NpcGun("cgNpcPumpShotgun", 1, 1, 1f, 3f, 20f);
        internal static readonly NpcGun PipeRifle = new NpcGun("cgNpcPipeRifle", 1, 1, 1.5f, 2.7f, 50f);
        internal static readonly NpcGun HuntingRifle = new NpcGun("cgNpcRifle", 1, 1, 1.5f, 2.7f, 60f);
        internal static readonly NpcGun PipeMachineGun = new NpcGun("cgNpcPipeMachineGun", 3, 6, 1f, 3f, 35f);
        internal static readonly NpcGun Ak = new NpcGun("cgNpcAk", 3, 5, 1f, 3f, 40f);

        internal static readonly NpcGun[] All = { PipePistol, Pistol, Smg, PipeShotgun, DoubleBarrel, PumpShotgun, PipeRifle, HuntingRifle, PipeMachineGun, Ak };

        internal readonly string Item;

        /// <summary>Rounds per trigger pull. Above 1, the NPC holds the trigger for a burst.</summary>
        internal readonly int BurstMin, BurstMax;

        /// <summary>Seconds between trigger pulls for a regular; skill scales it.</summary>
        internal readonly float Pause;

        internal readonly float ReloadSeconds;

        /// <summary>How far away the NPC starts shooting.</summary>
        internal readonly float Range;

        private NpcGun(string item, int burstMin, int burstMax, float pause, float reloadSeconds, float range)
        {
            Item = item;
            BurstMin = burstMin;
            BurstMax = burstMax;
            Pause = pause;
            ReloadSeconds = reloadSeconds;
            Range = range;
        }

        /// <summary>The NPC's gun, or null for those who fight with a club or not at all.</summary>
        internal static NpcGun For(int entityId, Faction faction, NpcRole role)
        {
            bool bandit = faction?.Id == "bandits";
            uint roll = (unchecked((uint)entityId * 2246822519u) >> 16) % 100;
            switch (role)
            {
                case NpcRole.Sentry:
                    return bandit ? PipeRifle : HuntingRifle;
                case NpcRole.Officer:
                    return bandit ? PipeMachineGun : Ak;
                case NpcRole.Quartermaster:
                    return bandit ? PipePistol : Pistol;
                case NpcRole.Ranged:
                    if (faction == null)
                    {
                        // Neutral wanderers carry what they found.
                        return roll < 50 ? PipePistol : roll < 80 ? DoubleBarrel : PipeRifle;
                    }

                    if (bandit)
                    {
                        return roll < 35 ? PipePistol : roll < 60 ? PipeShotgun : roll < 80 ? PipeRifle : PipeMachineGun;
                    }

                    return roll < 40 ? Pistol : roll < 60 ? Smg : roll < 80 ? PumpShotgun : Ak;
                default:
                    return null;
            }
        }
    }
}
