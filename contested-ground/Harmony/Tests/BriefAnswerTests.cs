using Xunit;

namespace ContestedGround.Tests
{
    public class BriefAnswerTests
    {
        [Fact]
        public void Good_for_a_moment_about_the_same_one_only()
        {
            BriefAnswer<string> answer = new BriefAnswer<string>(0.2f);
            Assert.False(answer.Known(5, 0f, out _));
            Assert.Equal("clear", answer.Keep(5, 10f, "clear"));
            Assert.True(answer.Known(5, 10.19f, out string known) && known == "clear");
            Assert.False(answer.Known(5, 10.21f, out _));
            Assert.False(answer.Known(6, 10.05f, out _));
            // A new world's clock starts over.
            Assert.False(answer.Known(5, 1f, out _));
        }
    }
}
