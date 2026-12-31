using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace MorePaints
{
    /// <summary>
    /// Entry point. Reads the texture list from Textures/textures.xml and applies the patches that
    /// add those textures to the block atlas. The paints that use them are plain painting.xml
    /// entries in Config.
    /// </summary>
    public sealed class MorePaintsMod : IModApi
    {
        public void InitMod(Mod mod)
        {
            Debug.Log("[MorePaints] Loading 1.0.0");
            PaintTextures.Load(Path.Combine(mod.Path, "Textures"));
            new Harmony("com.skint007.morepaints").PatchAll(typeof(MorePaintsMod).Assembly);
        }
    }

    [HarmonyPatch(typeof(TextureAtlasBlocks), nameof(TextureAtlasBlocks.LoadTextureAtlas))]
    internal static class LoadTextureAtlasPatch
    {
        // Before the atlas copies the mesh's texture arrays: swap them for bigger ones that also
        // hold the mod's textures. Only the opaque block layer gets them.
        private static void Prefix(int _idx, MeshDescriptionCollection _tac, bool _bLoadTextures)
        {
            try
            {
                MeshDescription md = Opaque(_idx, _tac);
                if (md != null && _bLoadTextures)
                {
                    PaintTextures.Expand(md);
                }
            }
            catch (Exception e)
            {
                // Never let a paint problem stop the game loading its blocks.
                Debug.LogError("[MorePaints] Could not add the paint textures: " + e);
            }
        }

        // After the atlas read its UV table from the game's metadata: add an entry for each new
        // texture. Runs on dedicated servers too, which use the table for block materials.
        private static void Postfix(TextureAtlasBlocks __instance, int _idx, MeshDescriptionCollection _tac)
        {
            try
            {
                if (Opaque(_idx, _tac) != null)
                {
                    PaintTextures.AddUvs(__instance);
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[MorePaints] Could not add the paint texture ids: " + e);
            }
        }

        private static MeshDescription Opaque(int idx, MeshDescriptionCollection tac)
        {
            if (idx != MeshDescription.MESH_OPAQUE || tac == null)
            {
                return null;
            }
            MeshDescription[] meshes = tac.Meshes;
            if (meshes == null || idx >= meshes.Length)
            {
                return null;
            }
            MeshDescription md = meshes[idx];
            return md != null && md.bTextureArray ? md : null;
        }
    }

    [HarmonyPatch(typeof(MeshDescription), nameof(MeshDescription.UnloadTextureArrays))]
    internal static class UnloadTextureArraysPatch
    {
        // The game unloads arrays it loaded from its bundle. The expanded copies are the mod's
        // own, so free them here and leave the game nothing to unload.
        private static void Prefix(MeshDescription __instance)
        {
            try
            {
                PaintTextures.Unload(__instance);
            }
            catch (Exception e)
            {
                Debug.LogError("[MorePaints] Could not free the paint textures: " + e);
            }
        }
    }
}
