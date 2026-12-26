using System;
using System.Collections.Generic;

namespace PoiGps
{
    /// <summary>A corner of the drawn line, in blocks from the grid's corner.</summary>
    internal struct WayPoint
    {
        internal float X, Y, Z;
        /// <summary>Blocks that have to go before you get here, as cells of the grid, or null.</summary>
        internal int[] Smash;
        /// <summary>The key racks, switches and buttons to use here, as cells of the grid, or null.</summary>
        internal int[] Use;
        /// <summary>The stretch that ends here is up or down a ladder, a drop, or a jump, so it isn't on the floor.</summary>
        internal bool OffFloor;
    }

    /// <summary>Turns the steps of a way into the line to draw: straight across open floor, and over stairs, edges and drops at their real height.</summary>
    internal static class WayLine
    {
        private const int LongestStraight = 14;

        internal static List<WayPoint> Draw(Planner planner, List<Step> way)
        {
            PoiGrid grid = planner.Grid;
            var line = new List<WayPoint>();
            if (way.Count == 0)
            {
                return line;
            }

            line.Add(At(grid, way[0]));
            for (int i = 0; i < way.Count - 1;)
            {
                int next = i + 1;
                for (int far = Math.Min(way.Count - 1, i + LongestStraight); far > i + 1; far--)
                {
                    if (Level(grid, way, i, far) && planner.Straight(way[i].Cell, way[far].Cell))
                    {
                        next = far;
                        break;
                    }
                }

                if (next == i + 1)
                {
                    Between(planner, way[i], way[next], line);
                }

                WayPoint point = At(grid, way[next]);
                point.Smash = way[next].Smash;
                point.OffFloor = way[next].Kind != StepKind.Walk;
                line.Add(point);
                i = next;
            }

            return line;
        }

        private static WayPoint At(PoiGrid grid, Step step) =>
            new WayPoint { X = grid.X(step.Cell) + 0.5f, Y = grid.Y(step.Cell) + (step.Feet / 8f), Z = grid.Z(step.Cell) + 0.5f, Use = step.Use };

        private static bool Level(PoiGrid grid, List<Step> way, int from, int to)
        {
            for (int i = from + 1; i <= to; i++)
            {
                if (way[i].Kind != StepKind.Walk || way[i].Smash != null || (i < to && way[i].Use != null) || grid.Y(way[i].Cell) != grid.Y(way[from].Cell))
                {
                    return false;
                }
            }

            return true;
        }

        private static void Between(Planner planner, Step from, Step to, List<WayPoint> line)
        {
            PoiGrid grid = planner.Grid;
            WayPoint a = At(grid, from), b = At(grid, to);
            float dx = b.X - a.X, dz = b.Z - a.Z;
            switch (to.Kind)
            {
                case StepKind.Leap:
                    line.Add(new WayPoint { X = a.X + (dx * 0.5f), Y = Math.Max(a.Y, b.Y) + 0.6f, Z = a.Z + (dz * 0.5f), OffFloor = true });
                    break;
                case StepKind.Drop when dx != 0f || dz != 0f:
                    line.Add(new WayPoint { X = a.X + (dx * 0.8f), Y = a.Y, Z = a.Z + (dz * 0.8f) });
                    line.Add(new WayPoint { X = b.X, Y = a.Y - 0.3f, Z = b.Z, OffFloor = true });
                    break;
                case StepKind.Walk when dx != 0f || dz != 0f:
                    int rise = 8 * (grid.Y(to.Cell) - grid.Y(from.Cell));
                    planner.Threshold(from.Cell, to.Cell, from.Feet, rise + to.Feet, out int near, out int far);
                    line.Add(new WayPoint { X = a.X + (dx * 0.4f), Y = grid.Y(from.Cell) + (near / 8f), Z = a.Z + (dz * 0.4f) });
                    line.Add(new WayPoint { X = a.X + (dx * 0.55f), Y = grid.Y(from.Cell) + (far / 8f), Z = a.Z + (dz * 0.55f) });
                    break;
            }
        }
    }
}
