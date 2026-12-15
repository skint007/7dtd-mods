using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>What a client knows about one base.</summary>
    internal struct BaseView
    {
        internal int Id;
        internal Vector3 Center;
        internal float Radius;
        // The compound's width (x) and depth (z).
        internal Vector2 Size;
        internal Faction Owner;
        internal float Strength;
        internal int Tier;
        // The faction raiding it right now, or null.
        internal Faction Raider;

        internal bool Contains(Vector3 pos, float margin = 0f)
        {
            float dx = Center.x - pos.x;
            float dz = Center.z - pos.z;
            return dx * dx + dz * dz <= (Radius + margin) * (Radius + margin);
        }

        /// <summary>Inside the compound itself, corners included, allowing a margin.</summary>
        internal bool InCompound(Vector3 pos, float margin = 0f) =>
            Mathf.Abs(pos.x - Center.x) <= Size.x / 2f + margin && Mathf.Abs(pos.z - Center.z) <= Size.y / 2f + margin;

        /// <summary>What a client is told about a base. Server only.</summary>
        internal static BaseView Of(FactionBase b) => new BaseView
        {
            Id = b.Id,
            Center = b.Center,
            Radius = b.Radius,
            Size = new Vector2(b.Size.x, b.Size.z),
            Owner = b.Owner,
            Strength = b.Strength,
            Raider = b.RaidingFaction,
            Tier = b.Tier,
        };

        internal string Label => Owner != null ? $"{Owner.Name} tier {Tier} base ({Mathf.RoundToInt(Strength)}%)" : $"Fallen tier {Tier} base, open to claim";
    }

    /// <summary>
    /// The client's copy of the bases, sent by the server whenever they change and when the
    /// player spawns. Used for map markers, the HUD and the quartermaster dialog. On a host or single player game
    /// the server fills it directly.
    /// </summary>
    internal static class ClientTerritory
    {
        internal static readonly List<BaseView> Bases = new List<BaseView>();

        internal static void Set(List<BaseView> bases)
        {
            Bases.Clear();
            Bases.AddRange(bases);
            if (!GameManager.IsDedicatedServer)
            {
                BaseMarkers.Refresh();
            }
        }

        /// <summary>The base containing a position, allowing a margin.</summary>
        internal static BaseView? At(Vector3 pos, float margin = 0f)
        {
            foreach (BaseView b in Bases)
            {
                if (b.Contains(pos, margin))
                {
                    return b;
                }
            }

            return null;
        }

        internal static void Clear()
        {
            Bases.Clear();
            if (!GameManager.IsDedicatedServer)
            {
                BaseMarkers.Clear();
                // The world is going away: so is the contract's journal entry.
                ContractJournal.Reset();
            }
        }
    }

    /// <summary>Server to client: the full list of bases.</summary>
    [Preserve]
    public class NetPackageCgBases : NetPackage
    {
        private readonly List<BaseView> bases = new List<BaseView>();

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgBases Setup(List<BaseView> _bases)
        {
            bases.Clear();
            bases.AddRange(_bases);
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            bases.Clear();
            int count = _reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                bases.Add(new BaseView
                {
                    Id = _reader.ReadInt32(),
                    Center = new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle()),
                    Radius = _reader.ReadSingle(),
                    Size = new Vector2(_reader.ReadSingle(), _reader.ReadSingle()),
                    Owner = Factions.ByIndex(_reader.ReadByte()),
                    Strength = _reader.ReadSingle(),
                    Raider = Factions.ByIndex(_reader.ReadByte()),
                    Tier = _reader.ReadByte(),
                });
            }
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write(bases.Count);
            foreach (BaseView b in bases)
            {
                writer.Write(b.Id);
                writer.Write(b.Center.x);
                writer.Write(b.Center.y);
                writer.Write(b.Center.z);
                writer.Write(b.Radius);
                writer.Write(b.Size.x);
                writer.Write(b.Size.y);
                writer.Write((byte)(b.Owner?.Index ?? 0));
                writer.Write(b.Strength);
                writer.Write((byte)(b.Raider?.Index ?? 0));
                writer.Write((byte)b.Tier);
            }
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world != null && !SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
            {
                ClientTerritory.Set(bases);
            }
        }
    }
}
