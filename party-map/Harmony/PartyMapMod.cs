using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace PartyMap
{
    public sealed class PartyMapMod : IModApi
    {
        public void InitMod(Mod mod)
        {
            Debug.Log("[Party Map] Loading 0.1.0");
            new Harmony("com.skint007.partymap").PatchAll(Assembly.GetExecutingAssembly());
        }
    }

    // Vanilla reveals the map around a player in EntityPlayer.Update each time they enter a new chunk,
    // and moves lastChunkPos when it does. The server runs this for every connected player.
    [HarmonyPatch(typeof(EntityPlayer), nameof(EntityPlayer.Update))]
    internal static class ExplorePatch
    {
        [HarmonyPrefix]
        private static void RememberChunk(EntityPlayer __instance, out Vector3i __state)
        {
            __state = __instance.lastChunkPos;
        }

        [HarmonyPostfix]
        private static void ShareNewChunk(EntityPlayer __instance, Vector3i __state)
        {
            if (__instance.lastChunkPos != __state)
            {
                MapSharing.Share(__instance);
            }
        }
    }

    // Copies what one party member just revealed into the maps of the party members online right now.
    // Nothing is stored for offline members, so you only get what your party explored while you were on.
    internal static class MapSharing
    {
        // Matches the reveal radius of IMapChunkDatabase.Add(Vector3i, World) outside the editor.
        private const int RevealRadius = 4;

        private static readonly List<long> areaChunkKeys = new List<long>();
        private static readonly List<ushort[]> areaColors = new List<ushort[]>();
        private static readonly List<int> sendKeys = new List<int>();
        private static readonly List<ushort[]> sendColors = new List<ushort[]>();

        public static void Share(EntityPlayer explorer)
        {
            ConnectionManager connection = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (connection == null || !connection.IsServer)
            {
                return;
            }

            List<EntityPlayer> members = explorer.Party?.MemberList;
            World world = explorer.world;
            if (members == null || members.Count < 2 || world == null)
            {
                return;
            }

            CollectRevealedArea(world, explorer.lastChunkPos);
            if (areaChunkKeys.Count == 0)
            {
                return;
            }

            foreach (EntityPlayer member in members)
            {
                if (member != null && member.entityId != explorer.entityId && world.GetEntity(member.entityId) == member)
                {
                    ShareWith(connection, member);
                }
            }
        }

        private static void CollectRevealedArea(World world, Vector3i center)
        {
            areaChunkKeys.Clear();
            areaColors.Clear();
            for (int dx = -RevealRadius; dx <= RevealRadius; dx++)
            {
                for (int dz = -RevealRadius; dz <= RevealRadius; dz++)
                {
                    // Same filter vanilla uses: skip chunks that are not loaded or not finished generating.
                    if (world.GetChunkSync(center.x + dx, center.z + dz) is Chunk chunk && !chunk.NeedsDecoration)
                    {
                        areaChunkKeys.Add(WorldChunkCache.MakeChunkKey(center.x + dx, center.z + dz));
                        areaColors.Add(chunk.GetMapColors());
                    }
                }
            }
        }

        private static void ShareWith(ConnectionManager connection, EntityPlayer member)
        {
            IMapChunkDatabase map = member.ChunkObserver?.mapDatabase;
            if (map == null)
            {
                return;
            }

            sendKeys.Clear();
            sendColors.Clear();
            for (int i = 0; i < areaChunkKeys.Count; i++)
            {
                if (!map.Contains(areaChunkKeys[i]))
                {
                    sendKeys.Add(IMapChunkDatabase.ToChunkDBKey(areaChunkKeys[i]));
                    // The map keeps the array it is given, and the chunk reuses its own.
                    sendColors.Add((ushort[])areaColors[i].Clone());
                }
            }

            if (sendKeys.Count == 0)
            {
                return;
            }

            // The server's copy of this member's map, which is saved with their player data.
            // For the host on a listen server this is their own map, and the map window redraws from it.
            map.Add(sendKeys, sendColors);
            if (member is EntityPlayerLocal)
            {
                return;
            }

            // Stops vanilla sending these chunks again when the member opens their map nearby.
            MarkSent(map, sendKeys);
            connection.SendPackage(
                NetPackageManager.GetPackage<NetPackageMapChunks>().Setup(member.entityId, sendKeys, sendColors),
                _onlyClientsAttachedToAnEntity: false,
                _attachedToEntityId: member.entityId);
        }

        private static void MarkSent(IMapChunkDatabase map, List<int> keys)
        {
            switch (map)
            {
                case MapChunkDatabaseByRegion regionMap:
                    lock (regionMap.m_regionsLock)
                    {
                        regionMap.m_chunksSent.UnionWith(keys);
                    }
                    break;
                case MapChunkDatabase fixedMap:
                    fixedMap.chunksSent.UnionWith(keys);
                    break;
            }
        }
    }
}
