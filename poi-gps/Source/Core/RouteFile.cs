using System;
using System.Collections.Generic;

namespace PoiGps
{
    /// <summary>
    /// A route a POI's maker wrote down: PoiRoutes/&lt;prefab name&gt;.txt in any mod. One x,y,z per line, the
    /// cells a player's feet pass through in the prefab before rotation, from the entrance to the loot room.
    /// Lines that start with # are comments.
    /// </summary>
    internal static class RouteFile
    {
        /// <param name="sizeX">The size of the prefab before rotation. A route that leaves it was made for something else.</param>
        /// <exception cref="FormatException">The route can't be used. The message says which line is to blame.</exception>
        internal static List<int[]> Parse(IEnumerable<string> lines, int sizeX, int sizeY, int sizeZ)
        {
            var route = new List<int[]>();
            int number = 0;
            foreach (string line in lines)
            {
                number++;
                string text = line.Trim();
                if (text.Length == 0 || text[0] == '#')
                {
                    continue;
                }

                if (!PrefabFile.Three(text, out int[] cell))
                {
                    throw new FormatException($"line {number} isn't x,y,z: {text}");
                }

                if (cell[0] < 0 || cell[1] < 0 || cell[2] < 0 || cell[0] >= sizeX || cell[1] >= sizeY || cell[2] >= sizeZ)
                {
                    throw new FormatException($"line {number} is outside the prefab ({sizeX},{sizeY},{sizeZ}): {text}");
                }

                route.Add(cell);
            }

            if (route.Count < 2)
            {
                throw new FormatException("it needs at least two points");
            }

            return route;
        }
    }
}
