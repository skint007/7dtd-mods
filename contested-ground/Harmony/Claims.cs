using System.Collections.Generic;
using System.Linq;

namespace ContestedGround
{
    /// <summary>
    /// A faction member who stays inside a fallen base long enough claims it for their faction.
    /// Server only, updated every couple of seconds by <see cref="FactionServer"/>.
    /// </summary>
    internal static class Claims
    {
        internal const float ClaimSeconds = 30f;
        internal const int ClaimStanding = 15;

        // Player entity id -> (base id, seconds held so far).
        private static readonly Dictionary<int, (int baseId, float held)> progress = new Dictionary<int, (int, float)>();

        internal static void Clear() => progress.Clear();

        internal static void Update(float elapsed)
        {
            Territory territory = FactionServer.Territory;
            List<EntityPlayer> players = GameManager.Instance.World.Players.list;
            foreach (int id in progress.Keys.ToList())
            {
                if (!players.Any(p => p.entityId == id))
                {
                    progress.Remove(id);
                }
            }

            foreach (EntityPlayer player in players)
            {
                Faction faction = Standing.MemberOf(player);
                FactionBase b = faction != null && player.IsAlive() ? territory.Bases.Find(x => x.InCompound(player.position)) : null;
                if (b == null || b.Owner != null)
                {
                    progress.Remove(player.entityId);
                    continue;
                }

                float held = progress.TryGetValue(player.entityId, out var current) && current.baseId == b.Id ? current.held + elapsed : elapsed;
                if (held < ClaimSeconds)
                {
                    if (held == elapsed)
                    {
                        Standing.Notify(player, $"Hold this fallen base for {ClaimSeconds:0} seconds to claim it for {faction.Name}.");
                    }

                    progress[player.entityId] = (b.Id, held);
                    continue;
                }

                progress.Remove(player.entityId);
                FactionServer.Capture(b, faction);
                Standing.Change(player, faction, ClaimStanding, $"You claimed {b.Label}.");
            }
        }
    }
}
