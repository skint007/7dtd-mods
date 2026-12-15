using System;
using System.Globalization;
using System.IO;
using System.Xml;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Saves and loads the bases, and the players' faction state (<see cref="PlayerStore"/>), to
    /// ContestedGround.xml in the save folder. Only the server (or host) reads and writes it.
    /// </summary>
    internal static class TerritoryStore
    {
        private const string FileName = "ContestedGround.xml";

        internal static string Path => System.IO.Path.Combine(GameIO.GetSaveGameDir(), FileName);

        // The save exists but couldn't be read. The next save moves it aside instead of writing
        // over it, so nothing that might still be recovered is lost.
        private static bool unreadable;

        /// <summary>Loads saved bases into the territory. Returns false when there's no save yet.</summary>
        internal static bool Load(Territory territory)
        {
            string path = Path;
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                XmlDocument doc = new XmlDocument();
                doc.Load(path);
                // The founded player factions first: players' memberships only count for those.
                PlayerFactions.Read(doc.DocumentElement);
                Turning.Read(doc.DocumentElement);
                // Saves from before the server kept player state have no players section, so
                // everyone keeps the import PlayerStore.Start set up.
                if (doc.DocumentElement["Players"] is XmlElement players)
                {
                    PlayerStore.Read(players);
                }

                Research.Read(doc.DocumentElement);
                Cure.Read(doc.DocumentElement);
                Ending.Read(doc.DocumentElement);

                territory.Bases.Clear();
                territory.NextId = doc.DocumentElement.HasAttribute("nextId") ? Int(doc.DocumentElement, "nextId") : 1;
                foreach (XmlElement e in doc.DocumentElement.SelectNodes("Base"))
                {
                    territory.Bases.Add(new FactionBase
                    {
                        Id = Int(e, "id"),
                        Position = new Vector3i(Int(e, "x"), Int(e, "y"), Int(e, "z")),
                        Size = new Vector3i(Int(e, "sx"), Int(e, "sy"), Int(e, "sz")),
                        Owner = Factions.ById(e.GetAttribute("owner")),
                        Strength = float.Parse(e.GetAttribute("strength"), CultureInfo.InvariantCulture),
                        Prefab = e.GetAttribute("prefab"),
                        Rotation = e.HasAttribute("rotation") ? Int(e, "rotation") : 0,
                        GroundY = e.HasAttribute("ground") ? Int(e, "ground") : Int(e, "y"),
                        DefendedTonight = e.GetAttribute("defended") == "true",
                        Chest = e.HasAttribute("chest") ? Vector3i.Parse(e.GetAttribute("chest")) : (Vector3i?)null,
                    });
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ContestedGround] Couldn't read {path}, rebuilding the bases: {ex.Message}");
                territory.Bases.Clear();
                unreadable = true;
                return false;
            }
        }

        /// <summary>Writes the bases. Returns false if the save failed.</summary>
        internal static bool Save(Territory territory)
        {
            string path = Path;
            try
            {
                XmlDocument doc = new XmlDocument();
                XmlElement root = doc.CreateElement("ContestedGround");
                root.SetAttribute("nextId", territory.NextId.ToString(CultureInfo.InvariantCulture));
                doc.AppendChild(root);
                foreach (FactionBase b in territory.Bases)
                {
                    XmlElement e = doc.CreateElement("Base");
                    e.SetAttribute("id", b.Id.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("x", b.Position.x.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("y", b.Position.y.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("z", b.Position.z.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("sx", b.Size.x.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("sy", b.Size.y.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("sz", b.Size.z.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("owner", b.Owner?.Id ?? "");
                    e.SetAttribute("strength", b.Strength.ToString("0.###", CultureInfo.InvariantCulture));
                    e.SetAttribute("prefab", b.Prefab ?? "");
                    e.SetAttribute("rotation", b.Rotation.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("ground", b.GroundY.ToString(CultureInfo.InvariantCulture));

                    if (b.Chest is Vector3i chest)
                    {
                        e.SetAttribute("chest", $"{chest.x},{chest.y},{chest.z}");
                    }

                    // A restart mid blood moon shouldn't forget who held a base tonight.
                    if (b.DefendedTonight)
                    {
                        e.SetAttribute("defended", "true");
                    }

                    root.AppendChild(e);
                }

                PlayerFactions.Write(doc, root);
                PlayerStore.Write(doc, root);
                Turning.Write(doc, root);
                Research.Write(doc, root);
                Cure.Write(doc, root);
                Ending.Write(doc, root);

                // Write next to the old file, then swap it in one step, so a crash at any point
                // leaves a whole save behind.
                string temp = path + ".tmp";
                doc.Save(temp);
                if (unreadable && File.Exists(path))
                {
                    string aside = path + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                    File.Move(path, aside);
                    Debug.LogWarning($"[ContestedGround] Kept the unreadable save as {aside}.");
                }

                unreadable = false;
                if (File.Exists(path))
                {
                    File.Replace(temp, path, null);
                }
                else
                {
                    File.Move(temp, path);
                }

                PlayerStore.Dirty = false;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ContestedGround] Couldn't save {path}: {ex.Message}");
                return false;
            }
        }

        private static int Int(XmlElement e, string name) => int.Parse(e.GetAttribute(name), CultureInfo.InvariantCulture);
    }
}
