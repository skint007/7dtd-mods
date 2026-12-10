using System.Collections.Generic;

namespace ContestedGround
{
    /// <summary>
    /// Map and compass markers for the bases, one nav object class per faction plus one for
    /// fallen bases (Config/nav_objects.xml). Nav objects are local, so each client makes its
    /// own from <see cref="ClientTerritory"/>.
    /// </summary>
    internal static class BaseMarkers
    {
        private static readonly List<NavObject> markers = new List<NavObject>();
        private static NavObject contractMarker;
        private static int contractBase;
        // The Bandit job target the marker points at, or null for the base's middle.
        private static Vector3i? contractTarget;
        private static float nextContractCheck;

        internal static void Refresh()
        {
            Clear();
            NavObjectManager manager = NavObjectManager.Instance;
            if (manager == null)
            {
                return;
            }

            foreach (BaseView b in ClientTerritory.Bases)
            {
                string navClass = "cg_base_" + (b.Owner?.Id ?? "fallen");
                NavObject nav = manager.RegisterNavObject(navClass, b.Center);
                if (nav != null)
                {
                    nav.name = b.Label;
                    markers.Add(nav);
                }
            }
        }

        /// <summary>
        /// Marks the local player's contract target on the map: the base, or the block a Bandit
        /// job points at once the server has found it. The contract is in the player's cvars,
        /// which the server keeps up to date, so this just watches them.
        /// </summary>
        internal static void UpdateContract()
        {
            float now = UnityEngine.Time.time;
            if (now < nextContractCheck)
            {
                return;
            }

            nextContractCheck = now + 1f;
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            NavObjectManager manager = NavObjectManager.Instance;
            if (player == null || manager == null)
            {
                return;
            }

            int baseId = Contracts.TypeOf(player) != ContractType.None ? Contracts.BaseOf(player) : 0;
            Vector3i? spot = baseId != 0 ? Contracts.TargetOf(player) : null;
            if (baseId == contractBase && spot == contractTarget && (baseId == 0 || contractMarker != null))
            {
                return;
            }

            ClearContract();
            BaseView? target = ClientTerritory.Bases.Find(b => b.Id == baseId);
            if (baseId != 0 && target?.Id == baseId)
            {
                contractMarker = manager.RegisterNavObject("cg_contract", spot.HasValue ? spot.Value.ToVector3CenterXZ() + UnityEngine.Vector3.up * 0.5f : target.Value.Center);
                if (contractMarker != null)
                {
                    contractMarker.name = "Contract: " + target.Value.Label;
                }
            }

            contractBase = baseId;
            contractTarget = spot;
        }

        private static void ClearContract()
        {
            if (contractMarker != null)
            {
                NavObjectManager.Instance?.UnRegisterNavObject(contractMarker);
                contractMarker = null;
            }

            contractBase = 0;
            contractTarget = null;
        }

        internal static void Clear()
        {
            ClearContract();
            NavObjectManager manager = NavObjectManager.Instance;
            if (manager != null)
            {
                foreach (NavObject nav in markers)
                {
                    manager.UnRegisterNavObject(nav);
                }
            }

            markers.Clear();
        }
    }
}
