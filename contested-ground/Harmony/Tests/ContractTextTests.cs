using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using Xunit;

namespace ContestedGround.Tests
{
    /// <summary>
    /// What the contract window says for every contract type, compared with Golden/contract-offers.txt.
    /// After changing a text on purpose, run once with UPDATE_GOLDEN=1 and read the diff.
    /// </summary>
    [Collection("Factions")]
    public class ContractTextTests
    {
        private static string GoldenFile([CallerFilePath] string here = null) => Path.Combine(Path.GetDirectoryName(here), "Golden", "contract-offers.txt");

        [Fact]
        public void Offers_read_as_recorded()
        {
            Faction founded = Factions.ById("player1");
            founded.Active = true;
            founded.Name = "Rust Saints";
            StringBuilder text = new StringBuilder();
            try
            {
                foreach (ContractType type in ((ContractType[])Enum.GetValues(typeof(ContractType))).Where(t => t != ContractType.None))
                {
                    foreach (Faction giver in new[] { Factions.ById("whiteriver"), Factions.ById("bandits"), founded })
                    {
                        BaseView target = new BaseView { Id = 7, Center = new Vector3(300f, 60f, 400f), Radius = 21f, Size = new Vector2(42f, 42f), Owner = Factions.ById(giver.Id == "bandits" ? "duke" : "bandits"), Strength = 80f, Tier = 3 };
                        Assert.True(Contracts.OfferText(type, giver, target, Vector3.zero, out string title, out string job, out string reward));
                        text.Append($"{type} for {giver.Id}, pays {Contracts.Pay(type)}, {Contracts.SlotOf(type)}\n  {title}\n  {job}\n  {reward}\n");
                    }
                }
            }
            finally
            {
                Factions.ResetSlots();
            }

            string file = GoldenFile();
            if (Environment.GetEnvironmentVariable("UPDATE_GOLDEN") == "1")
            {
                File.WriteAllText(file, text.ToString());
            }

            Assert.Equal(File.ReadAllText(file), text.ToString());
        }
    }

    /// <summary>The faction table is shared, so tests that found or change a faction don't run side by side.</summary>
    [CollectionDefinition("Factions", DisableParallelization = true)]
    public class FactionsCollection
    {
    }
}
