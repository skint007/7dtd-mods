using System.Collections.Generic;

namespace ContestedGround
{
    /// <summary>
    /// Map and compass markers for the bases, one nav object class per faction plus one for
    /// fallen bases (Config/nav_objects.xml). Nav objects are local, so each client makes its
    /// own from <see cref="ClientTerritory"/>. The contract's own markers are
    /// <see cref="ContractMarkers"/>.
    /// </summary>
    internal static class BaseMarkers
    {
        private static readonly List<NavObject> markers = new List<NavObject>();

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
        /// Keeps the player's contract in the quest journal and its markers up to date, from
        /// what the server last sent (<see cref="ContractJournal"/>). Every frame.
        /// </summary>
        internal static void UpdateContract()
        {
            ContractJournal.Update();
        }

        internal static void Clear()
        {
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
