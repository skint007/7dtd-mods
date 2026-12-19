using System.Collections.Generic;
using UnityEngine;

namespace HealthBars
{
    /// <summary>
    /// Draws a health bar over the head of every hurt zombie, NPC, animal or other player within
    /// <see cref="Range"/> that the local player can see. Who gets one is worked out a few times a
    /// second, since the sight checks are the costly part; the bars follow their entities and
    /// show their health every frame. Hidden while a window with the mouse cursor is open.
    /// </summary>
    internal sealed class HealthBarOverlay : MonoBehaviour
    {
        private const float Range = 15f;
        private const float RefreshSeconds = 0.2f;
        // Pixels at 1080p for an entity 6 m away or closer; farther ones shrink to 60% of that.
        private const float Width = 100f;
        private const float Height = 10f;
        // How far above the head position the bar sits, in meters.
        private const float Above = 0.45f;

        private static readonly Color Back = new Color(0f, 0f, 0f, 0.6f);
        private static readonly Color Full = new Color(0.25f, 0.85f, 0.25f, 0.9f);
        private static readonly Color Half = new Color(0.95f, 0.8f, 0.2f, 0.9f);
        private static readonly Color Low = new Color(0.9f, 0.2f, 0.15f, 0.9f);

        private readonly List<EntityAlive> shown = new List<EntityAlive>();
        private float nextRefresh;

        private void Update()
        {
            if (Time.time < nextRefresh)
            {
                return;
            }

            nextRefresh = Time.time + RefreshSeconds;
            shown.Clear();
            EntityPlayerLocal player = Viewer();
            if (player == null)
            {
                return;
            }

            // Range from the player, sight from the camera: what's in range doesn't change with a
            // third-person camera, and what's hidden is what the screen shows hidden.
            Vector3 self = player.getHeadPosition();
            Vector3 eye = player.cameraTransform.position + Origin.position;
            void Consider(EntityAlive entity)
            {
                if (entity != player && Hurt(entity) && IsCreature(entity)
                    && (entity.getHeadPosition() - self).sqrMagnitude <= Range * Range && InSight(player.world, eye, entity.getHeadPosition()))
                {
                    shown.Add(entity);
                }
            }

            // The game keeps players out of EntityAlives, in a list of their own.
            foreach (EntityAlive entity in player.world.EntityAlives)
            {
                Consider(entity);
            }

            foreach (EntityPlayer other in player.world.Players.list)
            {
                Consider(other);
            }
        }

        private void OnGUI()
        {
            if (shown.Count == 0 || Event.current.type != EventType.Repaint)
            {
                return;
            }

            Camera camera = Viewer()?.playerCamera;
            if (camera == null)
            {
                return;
            }

            Color before = GUI.color;
            float pixels = Screen.height / 1080f;
            foreach (EntityAlive entity in shown)
            {
                // Between refreshes an entity can die, heal up or unload.
                if (entity == null || !Hurt(entity))
                {
                    continue;
                }

                // Viewport, not screen, coordinates: the game may render the world at a lower
                // resolution than the screen and upscale it.
                Vector3 at = camera.WorldToViewportPoint(entity.getHeadPosition() + Vector3.up * Above - Origin.position);
                if (at.z <= 0f)
                {
                    continue;
                }

                float size = Mathf.Clamp(6f / at.z, 0.6f, 1f) * pixels;
                float width = Width * size;
                float height = Mathf.Max(3f, Height * size);
                float x = at.x * Screen.width - width / 2f;
                float y = (1f - at.y) * Screen.height - height;
                float health = Mathf.Clamp01((float)entity.Health / entity.GetMaxHealth());
                Fill(new Rect(x - 1f, y - 1f, width + 2f, height + 2f), Back);
                Fill(new Rect(x, y, width * health, height), health > 0.5f
                    ? Color.Lerp(Half, Full, (health - 0.5f) * 2f)
                    : Color.Lerp(Low, Half, health * 2f));
            }

            GUI.color = before;
        }

        /// <summary>The local player, or null when no bars should show (no world, dead, a cursor window open, the HUD hidden with F7).</summary>
        private static EntityPlayerLocal Viewer()
        {
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            GUIWindowManager windows = player?.PlayerUI?.windowManager;
            if (player == null || player.IsDead() || windows == null || windows.IsCursorWindowOpen() || windows.bHUDEnabled == GUIWindowManager.HudEnabledStates.FullHide)
            {
                return null;
            }

            return player;
        }

        private static bool Hurt(EntityAlive entity) => !entity.IsDead() && entity.Health > 0 && entity.Health < entity.GetMaxHealth();

        // Zombies and other enemies, animals, NPCs (Contested Ground's included) and players, not
        // drones, turrets, vehicles or supply crates. Spectating players aren't seen.
        private static bool IsCreature(EntityAlive entity) => entity switch
        {
            EntityDrone _ => false,
            EntityPlayer p => !p.IsSpectator,
            EntityEnemy _ or EntityAnimal _ or EntityNPC _ => true,
            _ => false,
        };

        /// <summary>
        /// Whether no block that blocks sight stands between the eye and a head. Walks the block
        /// grid along the line, cell by cell, so entities never count: only blocks do, by their
        /// own "sight" collision flag, the one the game's AI goes by (glass and ladders don't have
        /// it). Every cell on the line is checked, the eye's and the head's included. A cell is a
        /// whole block here, so a half block or a ramp hides as much as a full one, and an open
        /// door's cells hide nothing (a lowered drawbridge's deck included).
        /// </summary>
        private static bool InSight(World world, Vector3 eye, Vector3 head)
        {
            Vector3 line = head - eye;
            // Mathf's floor, not the game's Utils.Fastfloor, which puts an exact -2 in cell -3.
            Vector3i cell = new Vector3i(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.y), Mathf.FloorToInt(eye.z));
            Vector3i end = new Vector3i(Mathf.FloorToInt(head.x), Mathf.FloorToInt(head.y), Mathf.FloorToInt(head.z));
            // Per axis: which way the line steps, how far along it (0 to 1) the next cell border
            // is, and how far along it one whole cell is.
            int stepX = line.x > 0f ? 1 : -1, stepY = line.y > 0f ? 1 : -1, stepZ = line.z > 0f ? 1 : -1;
            float nextX = Border(eye.x, cell.x, line.x), nextY = Border(eye.y, cell.y, line.y), nextZ = Border(eye.z, cell.z, line.z);
            float acrossX = Across(line.x), acrossY = Across(line.y), acrossZ = Across(line.z);
            if (BlocksSight(world, cell))
            {
                return false;
            }

            while (cell != end)
            {
                // How far along the line this step's border is.
                float at;
                if (nextX <= nextY && nextX <= nextZ)
                {
                    at = nextX;
                    cell.x += stepX;
                    nextX += acrossX;
                }
                else if (nextY <= nextZ)
                {
                    at = nextY;
                    cell.y += stepY;
                    nextY += acrossY;
                }
                else
                {
                    at = nextZ;
                    cell.z += stepZ;
                    nextZ += acrossZ;
                }

                if (at >= 1f)
                {
                    // At or past the head (two borders met there, or rounding missed its cell):
                    // the line is over.
                    return true;
                }

                if (BlocksSight(world, cell))
                {
                    return false;
                }
            }

            return true;
        }

        // How far along a line (0 to 1) it first crosses a cell border on one axis.
        private static float Border(float from, int cell, float length) =>
            length > 0f ? (cell + 1 - from) / length : length < 0f ? (from - cell) / -length : float.PositiveInfinity;

        private static float Across(float length) => length != 0f ? 1f / Mathf.Abs(length) : float.PositiveInfinity;

        /// <summary>
        /// Whether the block in a cell blocks sight. A door's block stays the same open or shut, so
        /// an open one is looked up on the door's own cell: a powered door keeps it in its
        /// metadata, any other door (drawbridges too) in its tile entity's door feature.
        /// </summary>
        private static bool BlocksSight(World world, Vector3i cell)
        {
            BlockValue value = world.GetBlock(cell);
            Block block = value.Block;
            if (value.isair || block == null || !block.IsCollideSight)
            {
                return false;
            }

            bool powered = block is BlockPoweredDoor;
            if (!powered && !(block is BlockCompositeTileEntity))
            {
                return true;
            }

            Vector3i door = value.ischild ? block.multiBlockPos.GetParentPos(cell, value) : cell;
            if (powered)
            {
                return !BlockPoweredDoor.IsDoorOpen(world.GetBlock(door).meta);
            }

            // Any other tile entity block (a cupboard, a sign) blocks sight like a plain block.
            return !(world.GetTileEntity(door) is TileEntityComposite te && te.TryGetSelfOrFeature(out TEFeatureDoor feature) && feature.IsOpen());
        }

        private static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }
    }
}
