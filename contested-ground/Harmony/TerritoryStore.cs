using System;
using System.Globalization;
using System.IO;
using System.Xml;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// The world's ContestedGround.xml in the save folder: finds it, swaps in a new one safely, and
    /// keeps one that can't be read. What's in it is up to the systems that wrote it
    /// (<see cref="WorldParts"/>). Only the server (or host) reads and writes it.
    /// </summary>
    internal static class TerritoryStore
    {
        private const string FileName = "ContestedGround.xml";

        internal static string Path => System.IO.Path.Combine(GameIO.GetSaveGameDir(), FileName);

        // The save exists but couldn't be read. The next save moves it aside instead of writing
        // over it, so nothing that might still be recovered is lost.
        private static bool unreadable;

        /// <summary>Reads the save into the mod's systems (<see cref="WorldParts"/>), if the world has one.</summary>
        internal static void Load()
        {
            unreadable = false;
            string path = Path;
            if (!File.Exists(path))
            {
                return;
            }

            try
            {
                XmlDocument doc = new XmlDocument();
                doc.Load(path);
                WorldParts.Session.Read(doc.DocumentElement);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ContestedGround] Couldn't read {path}, rebuilding the bases: {ex.Message}");
                FactionServer.Territory.Bases.Clear();
                unreadable = true;
            }
        }

        /// <summary>Writes the save. Returns false if that failed. Ask <see cref="WorldSave"/> for one instead.</summary>
        internal static bool Save()
        {
            string path = Path;
            try
            {
                XmlDocument doc = new XmlDocument();
                XmlElement root = doc.CreateElement("ContestedGround");
                doc.AppendChild(root);
                WorldParts.Session.Write(root);

                // Write next to the old file, then swap it in one step, so a crash at any point
                // leaves a whole save behind.
                string temp = path + ".tmp";
                doc.Save(temp);
                if (unreadable && File.Exists(path))
                {
                    string aside = path + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                    File.Move(path, aside);
                    Debug.LogWarning($"[ContestedGround] Kept the unreadable save as {aside}.");
                }

                unreadable = false;
                if (File.Exists(path))
                {
                    File.Replace(temp, path, null);
                }
                else
                {
                    File.Move(temp, path);
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ContestedGround] Couldn't save {path}: {ex.Message}");
                return false;
            }
        }

    }
}
