using System;
using System.Collections.Generic;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// What one car model can vary, read from the names of its CgLook object's children (the
    /// bundle script writes them, CarGen/unity/Assets/Editor/CarBundle.cs): "panels=14",
    /// "odd=4094" (the panels that bolt on, a bit each), "windows=8", "wheels=2",
    /// "livery=0.5|3:E8E8E8,4:F2C200" (how often, then atlas cell : the paint that goes with it).
    /// </summary>
    internal sealed class CarModelInfo
    {
        internal int Panels;
        internal int OddOk;
        internal int Windows;
        internal int Wheels = 1;
        internal float LiveryChance;
        internal string Palette = "";
        internal readonly List<KeyValuePair<int, Color>> Liveries = new List<KeyValuePair<int, Color>>();

        internal static CarModelInfo Read(Transform model)
        {
            var info = new CarModelInfo();
            Transform look = CarPaint.FindDeep(model, "CgLook");
            if (look == null)
            {
                return info;
            }

            foreach (Transform child in look)
            {
                string[] kv = child.name.Split(new[] { '=' }, 2);
                if (kv.Length != 2)
                {
                    continue;
                }

                switch (kv[0])
                {
                    case "panels":
                        int.TryParse(kv[1], out info.Panels);
                        break;
                    case "odd":
                        int.TryParse(kv[1], out info.OddOk);
                        break;
                    case "windows":
                        int.TryParse(kv[1], out info.Windows);
                        break;
                    case "wheels":
                        int.TryParse(kv[1], out info.Wheels);
                        break;
                    case "palette":
                        info.Palette = kv[1];
                        break;
                    case "livery":
                        string[] parts = kv[1].Split('|');
                        if (parts.Length == 2 && StringParsers.TryParseFloat(parts[0], out info.LiveryChance))
                        {
                            foreach (string cell in parts[1].Split(','))
                            {
                                string[] cp = cell.Split(':');
                                if (cp.Length == 2 && int.TryParse(cp[0], out int index) && ColorUtility.TryParseHtmlString("#" + cp[1], out Color paint))
                                {
                                    info.Liveries.Add(new KeyValuePair<int, Color>(index, paint));
                                }
                            }
                        }

                        break;
                }
            }

            return info;
        }
    }

    /// <summary>
    /// How one car looks: its paint, how worn, dirty and faded it is, an odd panel from another
    /// car, a company's livery, which windows are broken, which wheels it wears. All of it comes
    /// from one seed, the same on every client: a roadside car's is rolled from where it
    /// stands (TEFeatureCgCar.LookSeed), and the car you drive carries it in its item value
    /// (EntityCgCar.LookKey), which the game saves and sends. The low five bits are the paint;
    /// bit 30 says the paint was chosen (a block of that colour), so no livery replaces it.
    /// </summary>
    internal struct CarLook
    {
        internal Color Paint;
        internal Color Paint2;
        internal int OddPanels;
        internal float Rust;
        internal float Dirt;
        internal float Dust;
        internal float Gloss;
        internal float Gloss2;
        internal float Fade;
        internal float Metal;
        internal int Livery;
        internal int Broken;
        internal int Wheel;

        // The paints cars come in, the common ones more than once so they turn up more often.
        private static readonly string[] PaintHex =
        {
            "E6E6E3", "EDEDEA", "F2F1EC", "B4B7BA", "A9ACAF", "A3A7AA", "62666B", "55595D",
            "3A3D40", "141517", "1B1C1F", "222326", "8C1C17", "A32219", "4E1C20", "1E3B66",
            "27518A", "16233F", "7D9DB8", "2E4733", "1F3327", "B8A88A", "9A8A6C", "4A3527",
            "6E5B45", "A89460", "D4A914", "B5501B", "1F5A5E", "8FA58A", "5E1420", "D9D0B8",
        };

        /// <summary>Set in a seed whose paint was chosen, not rolled.</summary>
        internal const int PaintChosen = 1 << 30;

        /// <summary>The bits of a seed that are rolled: everything under <see cref="PaintChosen"/>.</summary>
        internal const int Rolled = PaintChosen - 1;

        private static Color[] palette;

        internal static Color[] Palette
        {
            get
            {
                if (palette == null)
                {
                    palette = new Color[PaintHex.Length];
                    for (int i = 0; i < PaintHex.Length; i++)
                    {
                        ColorUtility.TryParseHtmlString("#" + PaintHex[i], out palette[i]);
                    }
                }

                return palette;
            }
        }

        /// <summary>The palette paint nearest a colour (a painted block's tint).</summary>
        internal static int NearestPaint(Color c)
        {
            int best = 0;
            float bestD = float.MaxValue;
            Color[] p = Palette;
            for (int i = 0; i < p.Length; i++)
            {
                float d = (p[i].r - c.r) * (p[i].r - c.r) + (p[i].g - c.g) * (p[i].g - c.g) + (p[i].b - c.b) * (p[i].b - c.b);
                if (d < bestD - 1e-6f)
                {
                    bestD = d;
                    best = i;
                }
            }

            return best;
        }

        // What a player would call each paint in PaintHex, in the same order.
        private static readonly string[] PaintNames =
        {
            "white", "white", "white", "silver", "silver", "silver", "grey", "grey",
            "charcoal", "black", "black", "black", "red", "red", "maroon", "blue",
            "blue", "navy", "light blue", "green", "dark green", "beige", "tan", "brown",
            "brown", "gold", "yellow", "orange", "teal", "sage green", "maroon", "cream",
        };

        /// <summary>The name of the palette paint nearest a colour.</summary>
        internal static string PaintName(Color c) => PaintNames[NearestPaint(c)];

        /// <summary>
        /// How the car looks, in words, for the report window: its paint and how it has been
        /// kept, then anything odd about it (another car's panel, a livery, broken windows).
        /// </summary>
        internal string Words()
        {
            string kept = Rust < 0.12f ? "looked after" : Rust < 0.38f ? "used" : Rust < 0.65f ? "neglected" : "rusting away";
            string paint = PaintName(Paint);
            string text = char.ToUpperInvariant(paint[0]) + paint.Substring(1) + (Metal > 0.2f ? " metallic" : "") + ", " + kept + ".";
            if (Livery >= 0)
            {
                text += " In a company's livery.";
            }
            else if (OddPanels != 0)
            {
                text += Gloss2 < 0.2f ? " One panel is still in primer." : $" One panel is {PaintName(Paint2)}, off another car.";
            }

            int broken = 0;
            for (int b = Broken; b != 0; b &= b - 1)
            {
                broken++;
            }

            if (broken > 0)
            {
                text += broken == 1 ? " A window is broken." : $" {broken} windows are broken.";
            }

            return text;
        }

        private struct Rng
        {
            private uint s;

            internal Rng(uint seed)
            {
                s = seed * 2654435761u + 0x9E3779B9u;
                Next();
                Next();
            }

            private uint Next()
            {
                s ^= s << 13;
                s ^= s >> 17;
                s ^= s << 5;
                return s;
            }

            internal float Unit() => (Next() & 0xFFFFFF) / (float)0x1000000;

            internal float Range(float a, float b) => a + (b - a) * Unit();

            internal int Int(int n) => n <= 0 ? 0 : (int)(Unit() * n) % n;
        }

        // The paints a train car comes in when it wears no railroad's livery (a model says which
        // list with "palette=<name>"; TrainGen/trains/kit.py: describe). Railroad paints are flat
        // and dull next to a car's.
        private static readonly System.Collections.Generic.Dictionary<string, string[]> TrainHex =
            new System.Collections.Generic.Dictionary<string, string[]>
            {
                ["boxcar"] = new[] { "6B2F1F", "7A2E1F", "5C2A1E", "8B3A22", "6E2A22", "3F4A3C", "2B3E5C", "B98A2E", "8D8F8C", "5E4636" },
                ["hopper"] = new[] { "C9C8C2", "B8B9B6", "D6D2C4", "9FA4A6", "6F7C86", "B4A68A", "7A2E1F", "D9D6CC" },
                ["tank"] = new[] { "1A1A1C", "1A1A1C", "222326", "2A2B2E", "D9D8D2", "9FA2A4", "4A4C4F", "1F2A3A" },
                ["gondola"] = new[] { "1D1D1F", "2A2726", "5C2A1E", "6B2F1F", "2E4733", "2B3E5C", "4A4C4F", "7A2E1F" },
                ["flatcar"] = new[] { "1D1D1F", "2A2726", "6B2F1F", "B98A2E", "4A4C4F", "2E4733" },
                ["caboose"] = new[] { "8C2A1E", "A33A22", "C89B2A", "2F4A36", "B5541F", "6B2F1F" },
                ["switcher"] = new[] { "1D1D1F", "C9A227", "24406A", "B5541F", "2F4A36", "8C2A1E", "5E6266" },
            };

        private static readonly System.Collections.Generic.Dictionary<string, Color[]> TrainPaints =
            new System.Collections.Generic.Dictionary<string, Color[]>();

        private static Color[] PaletteFor(string name)
        {
            if (string.IsNullOrEmpty(name) || !TrainHex.TryGetValue(name, out string[] hex))
            {
                return null;
            }

            if (!TrainPaints.TryGetValue(name, out Color[] paints))
            {
                paints = new Color[hex.Length];
                for (int i = 0; i < hex.Length; i++)
                {
                    ColorUtility.TryParseHtmlString("#" + hex[i], out paints[i]);
                }

                TrainPaints[name] = paints;
            }

            return paints;
        }

        internal static CarLook For(int seed, CarModelInfo info)
        {
            var rng = new Rng((uint)seed);
            Color[] train = PaletteFor(info.Palette);
            var look = new CarLook { Paint = train != null ? train[(seed & 31) % train.Length] : Palette[seed & 31], Paint2 = Color.grey, Livery = -1 };

            // how it has been kept: garaged, used, neglected, a wreck
            float kept = rng.Unit();
            if (kept < 0.12f)
            {
                look.Rust = rng.Range(0f, 0.12f);
                look.Dirt = rng.Range(0.05f, 0.25f);
                look.Dust = rng.Range(0.05f, 0.25f);
                look.Gloss = rng.Range(0.84f, 0.93f);
            }
            else if (kept < 0.55f)
            {
                look.Rust = rng.Range(0.12f, 0.38f);
                look.Dirt = rng.Range(0.25f, 0.55f);
                look.Dust = rng.Range(0.2f, 0.5f);
                look.Gloss = rng.Range(0.7f, 0.85f);
                look.Fade = rng.Range(0f, 0.3f);
            }
            else if (kept < 0.88f)
            {
                look.Rust = rng.Range(0.38f, 0.65f);
                look.Dirt = rng.Range(0.4f, 0.75f);
                look.Dust = rng.Range(0.35f, 0.7f);
                look.Gloss = rng.Range(0.45f, 0.7f);
                look.Fade = rng.Range(0.2f, 0.7f);
            }
            else
            {
                look.Rust = rng.Range(0.65f, 0.95f);
                look.Dirt = rng.Range(0.5f, 0.9f);
                look.Dust = rng.Range(0.4f, 0.8f);
                look.Gloss = rng.Range(0.25f, 0.45f);
                look.Fade = rng.Range(0.4f, 0.9f);
            }

            if (train != null)
            {
                // a railroad car is never garaged: weathered at best, paint flat, little sheen left
                look.Rust = Mathf.Max(look.Rust, rng.Range(0.2f, 0.4f));
                look.Dirt = Mathf.Max(look.Dirt, 0.35f);
                look.Gloss *= 0.5f;
                look.Fade = Mathf.Max(look.Fade, 0.25f);
            }

            // metallic flake in the greys, silvers and dark colours; solid whites, reds and yellows
            float value = Mathf.Max(look.Paint.r, Mathf.Max(look.Paint.g, look.Paint.b));
            float spread = value - Mathf.Min(look.Paint.r, Mathf.Min(look.Paint.g, look.Paint.b));
            look.Metal = train != null ? 0.05f : value < 0.75f && spread < 0.35f ? 0.4f : 0.1f;
            look.Gloss2 = look.Gloss;

            // a door, hood or bumper from another car, or still in primer
            float oddRoll = rng.Unit();
            float primerRoll = rng.Unit();
            int oddPick = rng.Int(32);
            int oddPaint = rng.Int(32);
            if (info.OddOk != 0 && oddRoll < 0.08f + look.Rust * 0.22f)
            {
                var ok = new List<int>();
                for (int k = 0; k < 24; k++)
                {
                    if ((info.OddOk & (1 << k)) != 0)
                    {
                        ok.Add(k);
                    }
                }

                look.OddPanels = 1 << ok[oddPick % ok.Count];
                if (primerRoll < 0.35f)
                {
                    look.Paint2 = new Color(0.33f, 0.33f, 0.32f);
                    look.Gloss2 = 0.15f;
                }
                else
                {
                    look.Paint2 = train != null ? train[oddPaint % train.Length] : Palette[oddPaint];
                }
            }

            // a company's van or truck: its livery and the paint that goes with it
            float liveryRoll = rng.Unit();
            int liveryPick = rng.Int(1024);
            if (info.Liveries.Count > 0 && liveryRoll < info.LiveryChance && (seed & PaintChosen) == 0)
            {
                KeyValuePair<int, Color> livery = info.Liveries[liveryPick % info.Liveries.Count];
                look.Livery = livery.Key;
                look.Paint = livery.Value;
                look.OddPanels = 0;
                look.Metal = train != null ? 0.05f : 0.1f;
            }

            // broken windows, more of them the worse the car has been kept
            for (int w = 1; w <= Mathf.Min(info.Windows, 23); w++)
            {
                float chance = (w == 1 ? 0.04f : 0.1f) * (0.3f + look.Rust * 1.8f);
                if (rng.Unit() < chance)
                {
                    look.Broken |= 1 << (w - 1);
                }
            }

            float wheelRoll = rng.Unit();
            look.Wheel = info.Wheels > 1 && wheelRoll > 0.6f ? 1 + rng.Int(info.Wheels - 1) : 0;
            return look;
        }
    }

    /// <summary>Puts a look on a car's model: the shader's values, and which wheels show.</summary>
    internal static class CarPaint
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int Color2Id = Shader.PropertyToID("_Color2");
        private static readonly int OddId = Shader.PropertyToID("_OddPanels");
        private static readonly int RustId = Shader.PropertyToID("_Rust");
        private static readonly int DirtId = Shader.PropertyToID("_Dirt");
        private static readonly int DustId = Shader.PropertyToID("_Dust");
        private static readonly int GlossId = Shader.PropertyToID("_Gloss");
        private static readonly int Gloss2Id = Shader.PropertyToID("_Gloss2");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int MetalId = Shader.PropertyToID("_PaintMetal");
        private static readonly int LiveryId = Shader.PropertyToID("_LiveryCell");
        private static readonly int BrokenId = Shader.PropertyToID("_Broken");
        private static readonly int LightsId = Shader.PropertyToID("_LightsOn");
        private static readonly List<Renderer> Renderers = new List<Renderer>();
        private static MaterialPropertyBlock block;

        internal static Transform FindDeep(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == name)
            {
                return root;
            }

            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        internal static string Describe(Transform model, int seed)
        {
            CarModelInfo info = CarModelInfo.Read(model);
            CarLook look = CarLook.For(seed, info);
            return $"Look {seed}: paint #{ColorUtility.ToHtmlStringRGB(look.Paint)}, paint gone {look.Rust:0.00}, grime {look.Dirt:0.00}, dust {look.Dust:0.00}, " +
                   $"gloss {look.Gloss:0.00}, fade {look.Fade:0.00}, odd panels {look.OddPanels}, livery {look.Livery}, broken windows {look.Broken}, wheels {look.Wheel} " +
                   $"(model: {info.Panels} panels, {info.Windows} windows, {info.Wheels} wheel styles, {info.Liveries.Count} liveries)";
        }

        /// <summary>
        /// Every renderer gets the same block: the game's own lighting copies the first
        /// renderer's block onto the rest (UpdateLight.ApplyLit), so they must not differ.
        /// </summary>
        internal static void Apply(Transform model, int seed, bool lights)
        {
            if (model == null)
            {
                return;
            }

            CarLook look = CarLook.For(seed, CarModelInfo.Read(model));
            if (block == null)
            {
                block = new MaterialPropertyBlock();
            }

            model.GetComponentsInChildren(true, Renderers);
            foreach (Renderer renderer in Renderers)
            {
                renderer.GetPropertyBlock(block);
                block.SetColor(ColorId, look.Paint);
                block.SetColor(Color2Id, look.Paint2);
                block.SetFloat(OddId, look.OddPanels);
                block.SetFloat(RustId, look.Rust);
                block.SetFloat(DirtId, look.Dirt);
                block.SetFloat(DustId, look.Dust);
                block.SetFloat(GlossId, look.Gloss);
                block.SetFloat(Gloss2Id, look.Gloss2);
                block.SetFloat(FadeId, look.Fade);
                block.SetFloat(MetalId, look.Metal);
                block.SetFloat(LiveryId, look.Livery);
                block.SetFloat(BrokenId, look.Broken);
                block.SetFloat(LightsId, lights ? 1f : 0f);
                renderer.SetPropertyBlock(block);
            }

            Renderers.Clear();
            for (int i = 0; i < 4; i++)
            {
                ShowWheel(FindDeep(model, "Wheel" + i), look.Wheel);
                ShowWheel(FindDeep(model, "Wheel" + i + "Flat"), look.Wheel);
            }
        }

        // a wheel position holds one child per style ("s0", "s1"...): show the look's
        private static void ShowWheel(Transform holder, int style)
        {
            if (holder == null || holder.childCount < 2)
            {
                return;
            }

            style = Mathf.Clamp(style, 0, holder.childCount - 1);
            for (int k = 0; k < holder.childCount; k++)
            {
                holder.GetChild(k).gameObject.SetActive(k == style);
            }
        }
    }
}
