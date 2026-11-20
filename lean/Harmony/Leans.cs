using System.Collections.Generic;
using UnityEngine;

namespace Lean
{
    /// <summary>
    /// How far each other player is leaning, as the latest value from the network and the value
    /// their model shows, which eases toward it between the network's updates.
    /// </summary>
    internal static class Leans
    {
        // Seconds to go from upright to a full lean.
        internal const float LeanSeconds = 0.2f;

        // Network values run from -100 (full left) to 100 (full right).
        internal const int NetScale = 100;

        private static readonly Dictionary<int, float> targets = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> shown = new Dictionary<int, float>();

        internal static void Set(int entityId, sbyte value)
        {
            targets[entityId] = Mathf.Clamp(value, -NetScale, NetScale) / (float)NetScale;
        }

        /// <summary>Eases the player's shown lean toward the latest network value and returns it.</summary>
        internal static float Step(int entityId, float deltaTime)
        {
            targets.TryGetValue(entityId, out float target);
            shown.TryGetValue(entityId, out float value);
            if (value == target)
            {
                return value;
            }

            value = Mathf.MoveTowards(value, target, deltaTime / LeanSeconds);
            shown[entityId] = value;
            return value;
        }

        internal static void Remove(int entityId)
        {
            targets.Remove(entityId);
            shown.Remove(entityId);
        }

        internal static void Clear()
        {
            targets.Clear();
            shown.Clear();
        }
    }
}
