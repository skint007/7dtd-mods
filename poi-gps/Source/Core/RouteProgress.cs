using System;
using System.Collections.Generic;

namespace PoiGps
{
    /// <summary>
    /// Remembers how far along a maker's route the player has got. Routes cross themselves, so being near a
    /// point only counts when it is a little ahead of the last one, not when it is three rooms on.
    /// </summary>
    internal sealed class RouteProgress
    {
        private const float LookAhead = 30f;

        internal int Furthest { get; private set; } = -1;

        /// <summary>Takes note of where the player stands, in the same cells as the route.</summary>
        internal void Pass(List<int[]> route, int x, int y, int z)
        {
            // Back at the entrance: a new run, after a quest has reset the place for instance.
            if (Near(route[0], x, y, z))
            {
                Furthest = 0;
            }

            float ahead = 0f;
            for (int i = Math.Max(0, Furthest); i < route.Count && ahead <= LookAhead; i++)
            {
                int[] point = route[i];
                if (Near(point, x, y, z))
                {
                    Furthest = Math.Max(Furthest, i);
                }

                if (i + 1 < route.Count)
                {
                    ahead += Math.Abs(point[0] - route[i + 1][0]) + Math.Abs(point[1] - route[i + 1][1]) + Math.Abs(point[2] - route[i + 1][2]);
                }
            }
        }

        private static bool Near(int[] point, int x, int y, int z) => Math.Abs(point[0] - x) + Math.Abs(point[2] - z) <= 3 && Math.Abs(point[1] - y) <= 1;

        /// <summary>The player was sent to join here, so they are at least on the way to it.</summary>
        internal void Joined(int point)
        {
            if (point > Furthest + 1)
            {
                Furthest = point - 1;
            }
        }
    }
}
