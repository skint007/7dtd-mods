using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace ContestedGround.Tests
{
    /// <summary>
    /// Finds the game's assemblies in the game folder as they're needed, rather than copying a
    /// few hundred of them beside the tests.
    /// </summary>
    internal static class GameAssemblies
    {
        [ModuleInitializer]
        internal static void Init() => Init(Path.Combine(Path.GetDirectoryName(Here()), "..", ".."));

        private static string Here([CallerFilePath] string file = null) => file;

        private static void Init(string mod)
        {
            string game = Environment.GetEnvironmentVariable("SEVEN_DAYS_TO_DIE")
                ?? throw new InvalidOperationException("Set SEVEN_DAYS_TO_DIE to the game's folder.");
            string[] folders =
            {
                Path.Combine(game, "7DaysToDie_Data", "Managed"),
                Path.Combine(game, "7DaysToDieServer_Data", "Managed"),
                Path.Combine(game, "Mods", "0_TFP_Harmony"),
                // GearsAPI.dll.
                mod,
            };
            AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
            {
                foreach (string folder in folders)
                {
                    string file = Path.Combine(folder, new AssemblyName(e.Name).Name + ".dll");
                    if (File.Exists(file))
                    {
                        return Assembly.LoadFrom(file);
                    }
                }

                return null;
            };
        }
    }
}
