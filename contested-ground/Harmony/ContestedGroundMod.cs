using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Entry point. Applies the Harmony patches. Settings start at their defaults, and when
    /// Gears is installed <see cref="ContestedGroundGears"/> replaces them with the world's.
    /// </summary>
    public sealed class ContestedGroundMod : IModApi
    {
        public void InitMod(Mod mod)
        {
            Debug.Log("[ContestedGround] Loading 0.1.0");
            new Harmony("com.skint007.contestedground").PatchAll(Assembly.GetExecutingAssembly());
        }
    }
}
