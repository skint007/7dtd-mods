using System;
using System.Globalization;
using System.Xml;

namespace ContestedGround
{
    /// <summary>The bases in the save, with their cooks' state.</summary>
    internal static class BaseSave
    {
        internal static void Read(XmlElement root, Territory territory)
        {
            territory.Bases.Clear();
            territory.NextId = root.HasAttribute("nextId") ? Int(root, "nextId") : 1;
            foreach (XmlElement e in root.SelectNodes("Base"))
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
        }

        internal static void Write(XmlElement root, Territory territory)
        {
            root.SetAttribute("nextId", territory.NextId.ToString(CultureInfo.InvariantCulture));
            foreach (FactionBase b in territory.Bases)
            {
                XmlElement e = root.OwnerDocument.CreateElement("Base");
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

        private static int Int(XmlElement e, string name) => int.Parse(e.GetAttribute(name), CultureInfo.InvariantCulture);
    }
}
