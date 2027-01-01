using Xunit;

namespace ContestedGround.Tests
{
    public class KillGainTests
    {
        [Fact]
        public void Kills_give_a_rival_a_little_up_to_the_days_cap_and_start_over_the_next_day()
        {
            PlayerRecord record = new PlayerRecord();
            int earned = 0;
            for (int i = 0; i < 25; i++)
            {
                earned += record.KillGain("whiteriver", 3);
            }

            Assert.Equal(KillRewards.RivalKillDayCap, earned);
            // Each faction has its own cap.
            Assert.Equal(KillRewards.RivalKillStanding, record.KillGain("traders", 3));
            Assert.Equal(0, record.KillGain("whiteriver", 3));
            Assert.Equal(KillRewards.RivalKillStanding, record.KillGain("whiteriver", 4));
        }
    }
}
