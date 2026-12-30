using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace ContestedGround
{
    /// <summary>
    /// "cg perf": how much time the mod's systems and its costly checks take. Off, a measured
    /// call costs one flag check. A section's time includes the sections it calls, so they don't
    /// add up. Main thread only.
    /// </summary>
    internal static class Perf
    {
        /// <summary>One thing measured. Kept in a static field by whoever measures it.</summary>
        internal sealed class Section
        {
            internal readonly string Name;
            internal long Calls;
            internal long Ticks;
            internal long Longest;

            internal Section(string name)
            {
                Name = name;
                sections.Add(this);
            }

            /// <summary>Measures until the result is disposed: <c>using (section.Measure())</c>.</summary>
            internal Scope Measure() => new Scope(this);
        }

        internal readonly struct Scope : IDisposable
        {
            private readonly Section section;
            private readonly long started;

            internal Scope(Section section)
            {
                this.section = On ? section : null;
                started = On ? Stopwatch.GetTimestamp() : 0;
            }

            public void Dispose()
            {
                if (section == null)
                {
                    return;
                }

                long took = Stopwatch.GetTimestamp() - started;
                section.Calls++;
                section.Ticks += took;
                section.Longest = Math.Max(section.Longest, took);
            }
        }

        private static readonly List<Section> sections = new List<Section>();
        private static readonly Dictionary<string, Section> systems = new Dictionary<string, Section>();
        private static long startedAt;
        private static long stoppedAt;

        internal static bool On { get; private set; }

        /// <summary>Forgets what was measured and starts again.</summary>
        internal static void Start()
        {
            foreach (Section section in sections)
            {
                section.Calls = section.Ticks = section.Longest = 0;
            }

            startedAt = Stopwatch.GetTimestamp();
            On = true;
        }

        internal static void Stop()
        {
            if (On)
            {
                On = false;
                stoppedAt = Stopwatch.GetTimestamp();
            }
        }

        /// <summary>Runs one system's update, measured under its name.</summary>
        internal static void Run(string system, Action update)
        {
            if (!On)
            {
                update();
                return;
            }

            if (!systems.TryGetValue(system, out Section section))
            {
                section = systems[system] = new Section(system);
            }

            using (section.Measure())
            {
                update();
            }
        }

        /// <summary>What was measured since <see cref="Start"/>, the most expensive first.</summary>
        internal static List<string> Report()
        {
            if (startedAt == 0)
            {
                return new List<string> { "Nothing measured yet. \"cg perf start\" starts." };
            }

            double perMs = Stopwatch.Frequency / 1000.0;
            double seconds = ((On ? Stopwatch.GetTimestamp() : stoppedAt) - startedAt) / (double)Stopwatch.Frequency;
            List<string> lines = new List<string> { $"Measured for {seconds:0.0} s{(On ? ", still running" : "")}. Times include what a section calls." };
            lines.AddRange(sections.Where(s => s.Calls > 0).OrderByDescending(s => s.Ticks).Select(s =>
                $"{s.Name}: {s.Ticks / perMs / Math.Max(seconds, 0.001):0.000} ms/s, {s.Calls} calls, average {s.Ticks / perMs / s.Calls:0.0000} ms, longest {s.Longest / perMs:0.000} ms"));
            return lines;
        }
    }
}
