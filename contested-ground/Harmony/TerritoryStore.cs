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
                        Pantry = e.HasAttribute("pantry") ? Vector3i.Parse(e.GetAttribute("pantry")) : (Vector3i?)null,
                        Kitchen = ReadKitchen(e),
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

        // The cook's state (Kitchen.cs), on the base's element: who it's for, its clock, and what members told it.
        private static KitchenState ReadKitchen(XmlElement e)
        {
            KitchenState k = new KitchenState();
            if (!e.HasAttribute("cookFor"))
            {
                return k;
            }

            k.For = e.GetAttribute("cookFor");
            k.Clock = e.HasAttribute("cookClock") ? ulong.Parse(e.GetAttribute("cookClock"), CultureInfo.InvariantCulture) : 0;
            k.Keep = e.HasAttribute("cookKeep") ? Int(e, "cookKeep") : Kitchen.DefaultKeep;
            k.Liked.AddRange(e.GetAttribute("cookLiked").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            k.Never.AddRange(e.GetAttribute("cookNever").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            return k;
        }

        private static void WriteKitchen(XmlElement e, KitchenState k)
        {
            if (k.For == null)
            {
                return;
            }

            e.SetAttribute("cookFor", k.For);
            e.SetAttribute("cookClock", k.Clock.ToString(CultureInfo.InvariantCulture));
            e.SetAttribute("cookKeep", k.Keep.ToString(CultureInfo.InvariantCulture));
            if (k.Liked.Count > 0)
            {
                e.SetAttribute("cookLiked", string.Join(",", k.Liked));
            }

            if (k.Never.Count > 0)
            {
                e.SetAttribute("cookNever", string.Join(",", k.Never));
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

                    if (b.Pantry is Vector3i pantry)
                    {
                        e.SetAttribute("pantry", $"{pantry.x},{pantry.y},{pantry.z}");
                    }

                    WriteKitchen(e, b.Kitchen);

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
