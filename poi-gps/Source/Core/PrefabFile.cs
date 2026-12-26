using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace PoiGps
{
    /// <summary>
    /// What a POI holds as it was built, read from its files (.tts, .blocks.nim, .xml): which block stands
    /// where, before rotation. The world can't tell where the stash was once someone has emptied it.
    /// </summary>
    internal sealed class PrefabFile
    {
        internal struct Volume
        {
            internal int X, Y, Z, SizeX, SizeY, SizeZ;
            internal bool Loot;

            internal bool Contains(int x, int y, int z) => x >= X && x < X + SizeX && y >= Y && y < Y + SizeY && z >= Z && z < Z + SizeZ;
        }

        /// <summary>What a block fires or listens to: the channels a key rack and its door share.</summary>
        internal struct Trigger
        {
            internal int[] Cell;
            internal byte[] Fires, FiredBy;
            /// <summary>Set off by any one of its channels, where the rest need them all.</summary>
            internal bool AnyWillDo;
        }

        internal int SizeX, SizeY, SizeZ, YOffset, Tier;
        /// <summary>Raw block values with the file's own block numbers, x fastest, then y, then z.</summary>
        internal uint[] Blocks;
        internal Dictionary<int, string> Names;
        internal readonly List<Volume> Volumes = new List<Volume>();
        internal readonly List<Trigger> Triggers = new List<Trigger>();

        /// <summary>Damage the blocks come with.</summary>
        internal ushort[] Damage;
        internal ushort[] Water;

        internal static PrefabFile Load(string pathNoExtension)
        {
            var prefab = new PrefabFile { Names = ReadNames(pathNoExtension + ".blocks.nim") };
            prefab.ReadBlocks(File.ReadAllBytes(pathNoExtension + ".tts"));
            string xml = pathNoExtension + ".xml";
            if (File.Exists(xml))
            {
                prefab.ReadProperties(File.ReadAllText(xml));
            }

            return prefab;
        }

        internal string Name(uint raw) => Names.TryGetValue((int)(raw & 0xFFFF), out string name) ? name : string.Empty;

        internal static bool IsChild(uint raw) => (raw & 0x40000000) != 0;

        private static Dictionary<int, string> ReadNames(string path)
        {
            var names = new Dictionary<int, string>();
            using (var reader = new BinaryReader(File.OpenRead(path), Encoding.UTF8))
            {
                reader.ReadInt32();
                int count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    int id = reader.ReadInt32();
                    names[id] = reader.ReadString();
                }
            }

            return names;
        }

        private void ReadBlocks(byte[] data)
        {
            if (data.Length < 14 || data[0] != 't' || data[1] != 't' || data[2] != 's')
            {
                throw new InvalidDataException("not a prefab file");
            }

            uint version = BitConverter.ToUInt32(data, 4);
            if (version < 12)
            {
                throw new InvalidDataException($"prefab file version {version} is too old");
            }

            SizeX = BitConverter.ToInt16(data, 8);
            SizeY = BitConverter.ToInt16(data, 10);
            SizeZ = BitConverter.ToInt16(data, 12);
            int n = SizeX * SizeY * SizeZ;
            Blocks = new uint[n];
            Buffer.BlockCopy(data, 14, Blocks, 0, n * 4);
            if (version < 18)
            {
                // The older layout had 15 bits of block number, so everything above it sat lower.
                for (int i = 0; i < n; i++)
                {
                    uint old = Blocks[i];
                    Blocks[i] = (old & 0xC0007FFF) | (((old >> 15) & 0x1F) << 16) | (((old >> 20) & 0xFF) << 22);
                }
            }

            // A byte of density each, then damage, then paints as a bit set and a long for each bit.
            Damage = new ushort[n];
            Buffer.BlockCopy(data, 14 + (n * 5), Damage, 0, n * 2);
            int at = 14 + (n * 7);
            at = SkipSet(data, at, 8, null);
            Water = new ushort[n];
            if (version >= 17)
            {
                at = SkipSet(data, at, 2, Water);
            }

            if (version > 15)
            {
                try
                {
                    ReadTriggers(data, at);
                }
                catch (Exception e) when (e is ArgumentException || e is IndexOutOfRangeException)
                {
                    // A file cut short loses its last key racks, nothing else.
                }
            }
        }

        // Tile entities, each with its length in front, then the trigger records (Prefab.readTriggerData, BlockTrigger.Read).
        private void ReadTriggers(byte[] data, int at)
        {
            int count = BitConverter.ToInt16(data, at);
            at += 2;
            for (int i = 0; i < count; i++)
            {
                at += 3 + BitConverter.ToInt16(data, at);
            }

            count = BitConverter.ToInt16(data, at);
            at += 2;
            for (int i = 0; i < count; i++)
            {
                int length = BitConverter.ToInt16(data, at);
                int[] cell = { BitConverter.ToInt32(data, at + 2), BitConverter.ToInt32(data, at + 6), BitConverter.ToInt32(data, at + 10) };
                at += 14;
                int version = BitConverter.ToUInt16(data, at), next = at + (version >= 2 ? 3 : 2);
                byte[] Channels()
                {
                    var channels = new byte[data[next]];
                    Buffer.BlockCopy(data, next + 1, channels, 0, channels.Length);
                    next += 1 + channels.Length;
                    return channels;
                }

                byte[] fires = Channels(), firedBy = Channels();
                Channels();
                bool any = version >= 4 && data[next + 1] != 0;
                at += length;
                if (cell[0] >= 0 && cell[1] >= 0 && cell[2] >= 0 && cell[0] < SizeX && cell[1] < SizeY && cell[2] < SizeZ)
                {
                    Triggers.Add(new Trigger { Cell = cell, Fires = fires, FiredBy = firedBy, AnyWillDo = any });
                }
            }
        }

        private static int SkipSet(byte[] data, int at, int size, ushort[] into)
        {
            int length = BitConverter.ToInt32(data, at), bits = at + 4, value = bits + length;
            for (int i = 0; i < length * 8; i++)
            {
                if ((data[bits + (i >> 3)] & (1 << (i & 7))) != 0)
                {
                    if (into != null && i < into.Length)
                    {
                        into[i] = BitConverter.ToUInt16(data, value);
                    }

                    value += size;
                }
            }

            return value;
        }

        private void ReadProperties(string xml)
        {
            string Property(string name)
            {
                Match match = Regex.Match(xml, "name=\"" + name + "\"\\s+value=\"([^\"]*)\"");
                return match.Success ? match.Groups[1].Value : string.Empty;
            }

            int.TryParse(Property("YOffset"), out YOffset);
            int.TryParse(Property("DifficultyTier"), out Tier);
            string[] starts = Property("SleeperVolumeStart").Split('#'), sizes = Property("SleeperVolumeSize").Split('#');
            string[] loot = Property("SleeperIsLootVolume").Split(',');
            for (int i = 0; i < Math.Min(starts.Length, sizes.Length); i++)
            {
                if (Three(starts[i], out int[] a) && Three(sizes[i], out int[] b))
                {
                    Volumes.Add(new Volume
                    {
                        X = a[0], Y = a[1], Z = a[2], SizeX = b[0], SizeY = b[1], SizeZ = b[2],
                        Loot = i < loot.Length && loot[i].Trim().Equals("true", StringComparison.OrdinalIgnoreCase),
                    });
                }
            }
        }

        internal static bool Three(string text, out int[] numbers)
        {
            string[] parts = text.Split(',');
            numbers = new int[3];
            return parts.Length == 3 && int.TryParse(parts[0].Trim(), out numbers[0]) && int.TryParse(parts[1].Trim(), out numbers[1]) && int.TryParse(parts[2].Trim(), out numbers[2]);
        }
    }
}
