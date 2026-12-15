using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace MorePaints
{
    /// <summary>One texture from textures.xml.</summary>
    internal sealed class PaintTexture
    {
        // Texture id that painting.xml's TextureId points at.
        public int Id;

        // File stem: Textures/<Name>_d, _n and _s (.png or .jpg).
        public string Name;

        // materials.xml name, for the sounds and particles of a painted face.
        public string Material;

        // The image covers Blocks x Blocks block faces before it repeats.
        public int Blocks;

        // Average colour, which the game uses where it doesn't draw the texture (distant meshes).
        public Color Color;

        public int SliceCount => Blocks * Blocks;
    }

    /// <summary>
    /// Adds the mod's textures to the opaque block texture arrays and their UV table.
    ///
    /// The game keeps every block texture in three Texture2DArrays (colour, normal, and a
    /// metallic/AO/roughness map), one 512, 256 or 128 px slice per block face depending on the
    /// texture quality setting. A texture that spans 2x2 faces takes four slices. The arrays are
    /// loaded from a bundle and made non-readable, so the mod makes bigger arrays, copies the
    /// game's slices into them on the GPU, appends its own slices (compressed to the same formats
    /// at load), and frees the originals.
    /// </summary>
    internal static class PaintTextures
    {
        private enum Map
        {
            Diffuse,
            Normal,
            Specular,
        }

        private static readonly List<PaintTexture> textures = new List<PaintTexture>();
        private static string folder;

        // The expanded arrays currently in use, so the mod knows its own and frees them.
        private static Texture2DArray diffuse, normal, specular;

        // First slice of the mod's textures in the client's arrays; -1 until they are built.
        private static int clientFirstSlice = -1;

        internal static void Load(string texturesFolder)
        {
            folder = texturesFolder;
            textures.Clear();
            string path = Path.Combine(texturesFolder, "textures.xml");
            if (!File.Exists(path))
            {
                Debug.LogError("[MorePaints] Missing " + path);
                return;
            }
            try
            {
                foreach (XElement el in XDocument.Load(path).Root.Elements("texture"))
                {
                    var t = new PaintTexture
                    {
                        Id = int.Parse((string)el.Attribute("id"), CultureInfo.InvariantCulture),
                        Name = (string)el.Attribute("name"),
                        Material = (string)el.Attribute("material") ?? "wood",
                        Blocks = el.Attribute("blocks") != null
                            ? int.Parse((string)el.Attribute("blocks"), CultureInfo.InvariantCulture)
                            : 2,
                        Color = ParseColor((string)el.Attribute("color")),
                    };
                    if (t.Blocks < 1 || t.Blocks > 4)
                    {
                        Debug.LogError($"[MorePaints] {t.Name}: blocks must be 1 to 4");
                        continue;
                    }
                    textures.Add(t);
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[MorePaints] Could not read " + path + ": " + e.Message);
                textures.Clear();
            }
            // Slices are handed out in id order, which the game's slice-to-texture lookups need.
            textures.Sort((a, b) => a.Id.CompareTo(b.Id));
            Debug.Log($"[MorePaints] {textures.Count} textures listed");
        }

        private static Color ParseColor(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return Color.gray;
            }
            string[] p = s.Split(',');
            return new Color(
                float.Parse(p[0], CultureInfo.InvariantCulture),
                float.Parse(p[1], CultureInfo.InvariantCulture),
                float.Parse(p[2], CultureInfo.InvariantCulture));
        }

        /// <summary>Swaps the mesh's arrays for copies that also hold the mod's textures.</summary>
        internal static void Expand(MeshDescription md)
        {
            if (textures.Count == 0 || md.TexDiffuse == null)
            {
                return;
            }
            if (diffuse != null && md.TexDiffuse == diffuse)
            {
                return;
            }

            var d = md.TexDiffuse as Texture2DArray;
            var n = md.TexNormal as Texture2DArray;
            var s = md.TexSpecular as Texture2DArray;
            if (d == null || n == null || s == null)
            {
                Debug.LogError("[MorePaints] The block textures aren't texture arrays; no paints added");
                return;
            }

            var watch = Stopwatch.StartNew();
            int first = d.depth;
            int size = d.width;
            int extra = textures.Sum(t => t.SliceCount);
            Texture2DArray nd = null, nn = null, ns = null;
            try
            {
                nd = Grow(d, extra);
                nn = Grow(n, extra);
                ns = Grow(s, extra);
                int slice = first;
                foreach (PaintTexture t in textures)
                {
                    Fill(nd, t, Map.Diffuse, slice);
                    Fill(nn, t, Map.Normal, slice);
                    Fill(ns, t, Map.Specular, slice);
                    slice += t.SliceCount;
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[MorePaints] Could not add the paint textures: " + e);
                Destroy(ref nd);
                Destroy(ref nn);
                Destroy(ref ns);
                return;
            }

            ReleaseOriginal(d);
            ReleaseOriginal(n);
            ReleaseOriginal(s);
            md.TexDiffuse = diffuse = nd;
            md.TexNormal = normal = nn;
            md.TexSpecular = specular = ns;
            clientFirstSlice = first;
            Debug.Log($"[MorePaints] Added {textures.Count} textures ({extra} slices from {first}) to the {size} px block textures in {watch.ElapsedMilliseconds} ms");
        }

        /// <summary>Frees the expanded arrays when the game unloads its block textures.</summary>
        internal static void Unload(MeshDescription md)
        {
            if (diffuse != null && md.TexDiffuse == diffuse)
            {
                md.TexDiffuse = null;
                Destroy(ref diffuse);
            }
            if (normal != null && md.TexNormal == normal)
            {
                md.TexNormal = null;
                Destroy(ref normal);
            }
            if (specular != null && md.TexSpecular == specular)
            {
                md.TexSpecular = null;
                Destroy(ref specular);
            }
        }

        /// <summary>Adds a UV table entry for each texture.</summary>
        internal static void AddUvs(TextureAtlas atlas)
        {
            if (textures.Count == 0)
            {
                return;
            }
            UVRectTiling[] map = atlas.uvMapping ?? new UVRectTiling[0];

            // A client uses the slices it built. A dedicated server has no arrays; it numbers the
            // slices the same way, after the last one the game's table uses.
            int slice = clientFirstSlice >= 0 ? clientFirstSlice : NextFreeSlice(map);
            int maxId = textures[textures.Count - 1].Id;
            if (map.Length <= maxId)
            {
                Array.Resize(ref map, maxId + 1);
            }
            foreach (PaintTexture t in textures)
            {
                if (map[t.Id].blockW != 0)
                {
                    Debug.LogWarning($"[MorePaints] Texture id {t.Id} is already {map[t.Id].textureName}; {t.Name} not added");
                }
                else
                {
                    map[t.Id] = new UVRectTiling
                    {
                        uv = new Rect(0f, 0f, t.Blocks, t.Blocks),
                        blockW = t.Blocks,
                        blockH = t.Blocks,
                        bGlobalUV = true,
                        color = t.Color,
                        index = slice,
                        material = MaterialBlock.fromString(t.Material),
                        textureName = "morepaints_" + t.Name,
                    };
                }
                slice += t.SliceCount;
            }
            atlas.uvMapping = map;
            Debug.Log($"[MorePaints] Texture ids {textures[0].Id}-{maxId} mapped to slices from {slice - textures.Sum(t => t.SliceCount)}");
        }

        private static int NextFreeSlice(UVRectTiling[] map)
        {
            int next = 0;
            foreach (UVRectTiling uv in map)
            {
                if (uv.blockW != 0)
                {
                    next = Math.Max(next, uv.index + Mathf.Max(1, (int)(uv.uv.width * uv.uv.height)));
                }
            }
            return next;
        }

        private static Texture2DArray Grow(Texture2DArray src, int extra)
        {
            var dst = new Texture2DArray(src.width, src.height, src.depth + extra, src.graphicsFormat,
                TextureCreationFlags.MipChain, src.mipmapCount)
            {
                name = src.name + "_morepaints",
                filterMode = src.filterMode,
                wrapModeU = src.wrapModeU,
                wrapModeV = src.wrapModeV,
                anisoLevel = src.anisoLevel,
            };
            // Upload once and drop the CPU copy, so the GPU copies below aren't overwritten.
            dst.Apply(false, true);
            for (int slice = 0; slice < src.depth; slice++)
            {
                for (int mip = 0; mip < src.mipmapCount; mip++)
                {
                    Graphics.CopyTexture(src, slice, mip, dst, slice, mip);
                }
            }
            return dst;
        }

        // Builds the slices of one map of one texture and copies them into the array.
        private static void Fill(Texture2DArray dst, PaintTexture t, Map map, int firstSlice)
        {
            int size = dst.width;
            int full = size * t.Blocks;
            Color32[] px = ReadImage(t, map, full);
            bool linear = map == Map.Normal;
            TextureFormat format = map == Map.Diffuse ? TextureFormat.RGB24 : TextureFormat.RGBA32;
            var slicePx = new Color32[size * size];
            for (int qy = 0; qy < t.Blocks; qy++)
            {
                for (int qx = 0; qx < t.Blocks; qx++)
                {
                    for (int y = 0; y < size; y++)
                    {
                        int src = (qy * size + y) * full + qx * size;
                        for (int x = 0; x < size; x++)
                        {
                            slicePx[y * size + x] = Encode(px[src + x], map);
                        }
                    }
                    var tex = new Texture2D(size, size, format, true, linear);
                    try
                    {
                        tex.SetPixels32(slicePx);
                        tex.Apply(true, false);
                        tex.Compress(map == Map.Diffuse);
                        if (tex.graphicsFormat != dst.graphicsFormat)
                        {
                            throw new Exception($"{t.Name} {map} compressed to {tex.graphicsFormat}, the game's array is {dst.graphicsFormat}");
                        }
                        int mips = Math.Min(tex.mipmapCount, dst.mipmapCount);
                        int slice = firstSlice + qy * t.Blocks + qx;
                        for (int mip = 0; mip < mips; mip++)
                        {
                            Graphics.CopyTexture(tex, 0, mip, dst, slice, mip);
                        }
                    }
                    finally
                    {
                        Object.Destroy(tex);
                    }
                }
            }
        }

        // The arrays store normals the Unity way (x in alpha, y in green) and the surface map as
        // metallic, occlusion, unused, roughness. The image files hold plain RGB versions.
        private static Color32 Encode(Color32 c, Map map)
        {
            switch (map)
            {
                case Map.Normal:
                    return new Color32(255, c.g, c.g, c.r);
                case Map.Specular:
                    return new Color32(c.r, c.g, 0, c.b);
                default:
                    return c;
            }
        }

        // Reads Textures/<name>_<map> and scales it down to `full` px square. Rows run bottom-up,
        // as in a Unity texture.
        private static Color32[] ReadImage(PaintTexture t, Map map, int full)
        {
            string suffix = map == Map.Diffuse ? "_d" : map == Map.Normal ? "_n" : "_s";
            string path = new[] { ".png", ".jpg" }
                .Select(ext => Path.Combine(folder, t.Name + suffix + ext))
                .FirstOrDefault(File.Exists);
            if (path == null)
            {
                throw new FileNotFoundException($"No {t.Name}{suffix}.png or .jpg in {folder}");
            }
            var img = new Texture2D(2, 2, TextureFormat.RGBA32, false, map == Map.Normal);
            try
            {
                if (!img.LoadImage(File.ReadAllBytes(path)))
                {
                    throw new Exception("Could not decode " + path);
                }
                int w = img.width;
                if (img.height != w || w < full || w % full != 0)
                {
                    throw new Exception($"{path} is {w}x{img.height}; it must be square and a multiple of {full} px");
                }
                return Shrink(img.GetPixels32(), w, w / full);
            }
            finally
            {
                Object.Destroy(img);
            }
        }

        private static Color32[] Shrink(Color32[] px, int w, int factor)
        {
            if (factor == 1)
            {
                return px;
            }
            int o = w / factor;
            int area = factor * factor;
            var outPx = new Color32[o * o];
            for (int y = 0; y < o; y++)
            {
                for (int x = 0; x < o; x++)
                {
                    int r = 0, g = 0, b = 0, a = 0;
                    for (int dy = 0; dy < factor; dy++)
                    {
                        int row = (y * factor + dy) * w + x * factor;
                        for (int dx = 0; dx < factor; dx++)
                        {
                            Color32 c = px[row + dx];
                            r += c.r;
                            g += c.g;
                            b += c.b;
                            a += c.a;
                        }
                    }
                    outPx[y * o + x] = new Color32((byte)(r / area), (byte)(g / area), (byte)(b / area), (byte)(a / area));
                }
            }
            return outPx;
        }

        // The game's arrays come from its addressable bundle; unload them the way the game does.
        private static void ReleaseOriginal(Texture tex)
        {
            try
            {
                Resources.UnloadAsset(tex);
                LoadManager.ReleaseAddressable(tex);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MorePaints] Could not free the game's copy of " + tex.name + ": " + e.Message);
            }
        }

        private static void Destroy(ref Texture2DArray tex)
        {
            if (tex != null)
            {
                Object.Destroy(tex);
                tex = null;
            }
        }
    }
}
