using System.Linq;
using Xunit;

namespace ContestedGround.Tests
{
    public class TurnedBodyTests
    {
        [Fact]
        public void Every_walk_turns_up_and_a_body_keeps_its_own()
        {
            int[] picked = Enumerable.Range(1, 600).Select(id => TurnedBody.GaitFor(id).Type).ToArray();
            Assert.Equal(picked, Enumerable.Range(1, 600).Select(id => TurnedBody.GaitFor(id).Type));
            Assert.All(TurnedBody.Gaits, g => Assert.InRange(picked.Count(t => t == g.Type), 50, 150));
        }

        [Theory]
        [InlineData(0f, 0f, 0.6f)]
        [InlineData(0.8f, 0.02f, 1f)]
        [InlineData(4f, 0.34f, 1f)]
        [InlineData(2.4f, 0.18f, 1f)]
        // Past the run it plays faster, but never in fast forward.
        [InlineData(4.8f, 0.34f, 1.2f)]
        [InlineData(40f, 0.34f, 1.5f)]
        public void Feet_keep_up_with_the_body(float speed, float forward, float rate)
        {
            TurnedBody.Mix(speed, 0.8f, 4f, out float f, out float r);
            Assert.Equal(forward, f, 3);
            Assert.Equal(rate, r, 3);
        }
    }
}
