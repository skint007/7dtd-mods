using System.Linq;
using Xunit;

namespace ContestedGround.Tests
{
    public class PerfTests
    {
        [Fact]
        public void Measures_only_while_on_and_starts_afresh()
        {
            int ran = 0;
            Perf.Run("test system", () => ran++);
            Perf.Start();
            Perf.Run("test system", () => ran++);
            Perf.Run("test system", () => ran++);
            Perf.Stop();
            Perf.Run("test system", () => ran++);
            Assert.Equal(4, ran);
            Assert.Contains(", 2 calls", Perf.Report().Single(l => l.StartsWith("test system")));
            Perf.Start();
            Perf.Stop();
            Assert.DoesNotContain(Perf.Report(), l => l.StartsWith("test system"));
        }

        [Fact]
        public void Debug_text_builds_nothing_while_off()
        {
            int built = 0;
            string Costly()
            {
                built++;
                return "x";
            }

            NpcDebug.On = false;
            NpcDebug.Log(null, $"costly {Costly()}");
            Assert.Equal(0, built);
        }
    }
}
