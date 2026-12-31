using System;
using System.Collections.Generic;

namespace PoiGps
{
    /// <summary>How a key rack, switch or button stands in the world right now. One that is gone has no state.</summary>
    internal enum ControlState : byte
    {
        Ready,
        /// <summary>Used already: what it sets off has had its signal.</summary>
        On,
        /// <summary>Does nothing until something else has switched it on.</summary>
        Unpowered,
    }

    /// <summary>
    /// Works out what still has to be used to open each door: which block signals on which channel comes from the
    /// prefab file, whether it is still there and unused from the world. The rules are the game's
    /// (BlockTrigger.CheckIsTriggered): a door needs every channel it listens to, or any one when it says so, and
    /// a second signal on a channel takes the first one back.
    /// </summary>
    internal sealed class Wiring
    {
        private readonly List<(int Cell, PrefabFile.Trigger Trigger)> controls = new List<(int, PrefabFile.Trigger)>();
        private readonly Dictionary<int, ControlState> states;
        private readonly PoiGrid grid;

        /// <param name="states">Every control in the world, by its cell in the grid.</param>
        /// <param name="cellOf">Turns a cell of the prefab into one of the grid, or -1.</param>
        internal static void Connect(PoiGrid grid, List<PrefabFile.Trigger> triggers, Dictionary<int, ControlState> states, Func<int[], int> cellOf)
        {
            var wiring = new Wiring(grid, states);
            var doors = new List<(int, PrefabFile.Trigger)>();
            foreach (PrefabFile.Trigger trigger in triggers)
            {
                int cell = cellOf(trigger.Cell);
                if (cell >= 0 && states.ContainsKey(cell) && trigger.Fires.Length > 0)
                {
                    wiring.controls.Add((cell, trigger));
                }

                // Other things listen too: lights, traps, zombies.
                if (cell >= 0 && trigger.FiredBy.Length > 0 && grid.Info(cell).Has(BlockTraits.Door))
                {
                    doors.Add((cell, trigger));
                }
            }

            foreach ((int cell, PrefabFile.Trigger trigger) in doors)
            {
                List<int[]> needs = wiring.Needs(trigger, 0);
                if (needs != null && needs.Count > 0)
                {
                    grid.OpenedBy[cell] = needs;
                }
            }
        }

        private Wiring(PoiGrid grid, Dictionary<int, ControlState> states)
        {
            this.grid = grid;
            this.states = states;
        }

        // For each signal still missing, the controls that can give it. Null when one can't be given any more, or not by hand.
        private List<int[]> Needs(PrefabFile.Trigger listener, int depth)
        {
            var needs = new List<int[]>();
            var any = new List<int>();
            foreach (byte channel in listener.FiredBy)
            {
                bool signalled = false;
                var ways = new List<int>();
                foreach ((int cell, PrefabFile.Trigger control) in controls)
                {
                    if (Array.IndexOf(control.Fires, channel) < 0)
                    {
                        continue;
                    }

                    if (states[cell] == ControlState.On)
                    {
                        signalled = !signalled;
                    }
                    else if (Usable(cell, control, depth))
                    {
                        ways.Add(cell);
                    }
                }

                if (listener.AnyWillDo)
                {
                    if (signalled)
                    {
                        return needs;
                    }

                    any.AddRange(ways);
                }
                else if (!signalled)
                {
                    if (ways.Count == 0)
                    {
                        return null;
                    }

                    needs.Add(ways.ToArray());
                }
            }

            if (listener.AnyWillDo)
            {
                if (any.Count == 0)
                {
                    return null;
                }

                needs.Add(any.ToArray());
            }

            return needs;
        }

        private bool Usable(int cell, PrefabFile.Trigger control, int depth)
        {
            if (states[cell] == ControlState.Ready)
            {
                return true;
            }

            // Switches can wait for switches. Four deep is more than anyone builds, and ends a ring of them.
            List<int[]> needs = depth < 4 ? Needs(control, depth + 1) : null;
            if (needs == null || needs.Count == 0)
            {
                return false;
            }

            grid.PoweredBy[cell] = needs;
            return true;
        }
    }
}
