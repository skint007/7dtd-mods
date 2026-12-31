using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml;
using Xunit;

namespace ContestedGround.Tests
{
    public class WorldSessionTests
    {
        private readonly List<string> log = new List<string>();

        private WorldPart Part(string name, string failsAt = null)
        {
            Action On(string what) => () =>
            {
                log.Add($"{name} {what}");
                if (what == failsAt)
                {
                    throw new InvalidOperationException(what);
                }
            };
            return new WorldPart(name)
            {
                Starting = On("starting"), Read = _ => On("read")(), Write = _ => On("write")(), Started = On("started"), Update = On("update"),
                ClientUpdate = On("client update"), Closing = On("closing"), Stop = On("stop"),
            };
        }

        private WorldSession Session(params WorldPart[] parts) => new WorldSession(parts, (part, e) => log.Add($"{part.Name} FAILED {e.Message}"));

        private string Log()
        {
            string text = string.Join(", ", log);
            log.Clear();
            return text;
        }

        private static XmlElement Root() => new XmlDocument().CreateElement("ContestedGround");

        [Fact]
        public void A_worlds_life_in_order()
        {
            WorldSession session = Session(Part("a"), Part("b"));
            session.Update();
            Assert.Equal("", Log());
            session.Start(() => session.Read(Root()));
            Assert.Equal("a starting, b starting, a read, b read, a started, b started", Log());
            session.Update();
            Assert.Equal("a update, b update", Log());
            session.Stop(() => session.Write(Root()));
            Assert.Equal("a closing, b closing, a write, b write, a stop, b stop", Log());
            session.Update();
            Assert.Equal("", Log());
        }

        [Fact]
        public void One_that_fails_keeps_nobody_from_their_turn()
        {
            WorldSession session = Session(Part("a", "update"), Part("b", "closing"), Part("c", "stop"), Part("d"));
            session.Start(() => { });
            Log();
            session.Update();
            Assert.Equal("a update, a FAILED update, b update, c update, d update", Log());
            session.Stop(() => log.Add("save"));
            Assert.Equal("a closing, b closing, b FAILED closing, c closing, d closing, save, a stop, b stop, c stop, c FAILED stop, d stop", Log());
        }

        [Fact]
        public void Half_a_save_is_no_save()
        {
            WorldSession session = Session(Part("a", "write"), Part("b"));
            Assert.Throws<InvalidOperationException>(() => session.Write(Root()));
            Assert.Equal("a write", Log());
        }

        [Fact]
        public void A_client_only_clears_up()
        {
            WorldSession session = Session(Part("a"));
            session.ClientUpdate();
            session.Stop(() => log.Add("save"));
            Assert.Equal("a client update, a stop", Log());
        }

        // A system with a Start, Update, Clear or Stop of its own that nobody lists here and nobody
        // else calls stays in the last world, or never runs. Those another system calls are named.
        [Fact]
        public void Every_system_is_a_part_or_belongs_to_one()
        {
            Dictionary<string, string> calledBy = new Dictionary<string, string>
            {
                ["AudioLogs.Stop"] = "the player's own command",
                ["Perf.Start"] = "cg perf", ["Perf.Stop"] = "cg perf",
                ["BanditJobs.Clear"] = "Contracts", ["DeadDrops.Clear"] = "Contracts", ["ContractSync.Clear"] = "Contracts", ["Escorts.Clear"] = "Contracts",
                ["BaseLayout.Clear"] = "SupplyChest",
                ["BaseMarkers.Clear"] = "ClientTerritory", ["ContractJournal.Update"] = "its views", ["ContractJournal.Reset"] = "ClientTerritory",
                ["ClientResearch.Clear"] = "ClientStory",
                ["GroundZeroSpawner.Clear"] = "StoryPois", ["GroundZeroSpawner.Update"] = "StoryPois",
                ["PlayerHands.Clear"] = "Downed",
                ["TalkLines.Clear"] = "NpcNews", ["NpcNews.Clear"] = "NpcNews",
            };
            HashSet<string> listed = new HashSet<string>(WorldParts.All
                .SelectMany(p => new Delegate[] { p.Starting, p.Started, p.Update, p.ClientUpdate, p.Closing, p.Stop })
                .Where(d => d != null).Select(d => $"{d.Method.DeclaringType.Name}.{d.Method.Name}"));
            string[] names = { "Start", "Update", "ClientUpdate", "Clear", "Reset", "Stop", "Tick" };
            IEnumerable<string> found = typeof(WorldParts).Assembly.GetTypes().Where(t => t.IsAbstract && t.IsSealed && t.DeclaringType == null)
                .SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                .Where(m => names.Contains(m.Name) && m.GetParameters().Length == 0 && m.IsAssembly)
                .Select(m => $"{m.DeclaringType.Name}.{m.Name}");
            Assert.Equal("", string.Join(", ", found.Where(m => !listed.Contains(m) && !calledBy.ContainsKey(m))));
        }
    }
}
