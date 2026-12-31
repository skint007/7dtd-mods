using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Xunit;

namespace ContestedGround.Tests
{
    /// <summary>
    /// Reads and writes real saves. Set CG_SAVES to a folder of ContestedGround.xml files (each under
    /// a name of its own); without it there's nothing to check.
    /// </summary>
    [Collection("Factions")]
    public class RealSaveTests
    {
        [Fact]
        public void Real_saves_read_and_write_the_same()
        {
            string folder = Environment.GetEnvironmentVariable("CG_SAVES");
            foreach (string file in string.IsNullOrEmpty(folder) ? Array.Empty<string>() : Directory.GetFiles(folder, "*.xml"))
            {
                XmlDocument doc = new XmlDocument();
                doc.Load(file);
                Territory territory = new Territory(1);
                CureRace race = new CureRace(new FakeRaceWorld { Territory = territory, Time = ulong.MaxValue / 2 });
                Factions.ResetSlots();
                try
                {
                    BaseSave.Read(doc.DocumentElement, territory);
                    PlayerFactions.Read(doc.DocumentElement);
                    PlayerStore.Read(doc.DocumentElement);
                    race.Read(doc.DocumentElement);

                    XmlDocument again = new XmlDocument();
                    XmlElement root = again.CreateElement("ContestedGround");
                    again.AppendChild(root);
                    BaseSave.Write(root, territory);
                    PlayerFactions.Write(root);
                    PlayerStore.Write(root);
                    race.Write(root);
                    foreach (string part in new[] { "Base", "Faction", "Players", "Research", "CureMoon", "Cure", "Ending" })
                    {
                        // Saves from before a part existed get it, empty, and bases once had no prefab.
                        if (doc.DocumentElement[part] is XmlElement first && (part != "Base" || first.HasAttribute("ground")))
                        {
                            Assert.Equal($"{Path.GetFileName(file)} {Part(doc.DocumentElement, part)}", $"{Path.GetFileName(file)} {Part(root, part)}");
                        }
                    }
                }
                finally
                {
                    PlayerStore.Stop();
                    Factions.ResetSlots();
                }
            }
        }

        // Standings are written in the order they were first earned, so the order of attributes means nothing.
        private static XElement Sorted(XElement e) => new XElement(e.Name, e.Attributes().OrderBy(a => a.Name.LocalName, StringComparer.Ordinal), e.Elements().Select(Sorted));

        // The game's runtime writes more digits of the same number.
        private static string Part(XmlElement root, string name) => Regex.Replace(string.Concat(root.SelectNodes(name).Cast<XmlElement>().Select(e => Sorted(XElement.Parse(e.OuterXml)).ToString())),
            "value=\"([^\"]*)\"", m => $"value=\"{float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)}\"");
    }
}
