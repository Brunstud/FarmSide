using System;
using System.IO;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>P3b: the save file (Application.persistentDataPath/farmside_story.json). JSON text is made by StorySave (Core).</summary>
    public static class StorySaveFile
    {
        public const string FileName = "farmside_story.json";

        public static string Path => System.IO.Path.Combine(Application.persistentDataPath, FileName);

        public static bool Exists => File.Exists(Path);

        /// <summary>The file text, or null when there is no save / it cannot be read.</summary>
        public static string Read()
        {
            try
            {
                return File.Exists(Path) ? File.ReadAllText(Path) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Story] cannot read the save file: " + e.Message);
                return null;
            }
        }

        /// <summary>Write through a temp file so a crash never leaves a half-written save.</summary>
        public static bool Write(string json)
        {
            try
            {
                string tmp = Path + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(Path)) File.Delete(Path);
                File.Move(tmp, Path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Story] cannot write the save file: " + e.Message);
                return false;
            }
        }

        public static bool Delete()
        {
            try
            {
                if (!File.Exists(Path)) return false;
                File.Delete(Path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Story] cannot delete the save file: " + e.Message);
                return false;
            }
        }
    }
}
