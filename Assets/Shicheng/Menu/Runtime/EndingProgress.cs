using System;
using System.IO;
using UnityEngine;

namespace FarmSide.Menu
{
    [Serializable]
    internal sealed class EndingProgress
    {
        const int CurrentVersion = 1;
        public int version;
        public bool endingACompleted, endingBCompleted, farmLifeUnlocked, revealedMenuUnlocked;
        /// <summary>V0.3 P2: Kuri has announced the Farm Life sign once (old files read false; same json, same version).</summary>
        public bool farmLifeHinted;
        [NonSerialized] bool readOnly;

        /// <summary>Reset Progress: an all-default record that can be saved again (also replaces a read-only newer-version record).</summary>
        internal static EndingProgress Fresh() => new EndingProgress { version = CurrentVersion };

        /// <summary>Reset Progress: deletes the record, its .tmp and its .bak. True when every file is gone afterwards.</summary>
        internal static bool DeleteFiles()
        {
            bool clean = true;
            foreach (var path in new[] { FilePath, FilePath + ".tmp", FilePath + ".bak" })
            {
                try { if (File.Exists(path)) File.Delete(path); }
                catch (Exception error)
                {
                    clean = false;
                    Debug.LogWarning($"[FarmSide] Could not delete {path}. {error.Message}");
                }
            }
            return clean;
        }

        public static string FilePath => Path.Combine(Application.persistentDataPath, "farm_side_ending_progress.json");

        public static EndingProgress Read()
        {
            try
            {
                string path = File.Exists(FilePath) ? FilePath : FilePath + ".bak";
                if (!File.Exists(path)) return new EndingProgress { version = CurrentVersion };
                var data = JsonUtility.FromJson<EndingProgress>(File.ReadAllText(path));
                if (data == null || data.version <= 0) throw new InvalidDataException("Invalid ending progress document.");
                if (data.version > CurrentVersion)
                {
                    Debug.LogWarning("[FarmSide] Ending progress is from a newer version. The file will be preserved.");
                    return new EndingProgress { version = CurrentVersion, readOnly = true };
                }
                data.farmLifeUnlocked = data.revealedMenuUnlocked = data.endingACompleted;
                return data;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[FarmSide] Could not read ending progress at {FilePath}. Using defaults. {error.Message}");
                return new EndingProgress { version = CurrentVersion };
            }
        }

        /// <summary>V0.3 P2: remembers that the Farm Life hint was started (saved at once, so a quit mid-line never repeats it).</summary>
        public void RecordFarmLifeHint()
        {
            if (farmLifeHinted) return;
            farmLifeHinted = true;
            Save();
        }

        public void RecordCompletion(bool returned)
        {
            if (returned ? endingBCompleted : endingACompleted) return;
            if (returned) endingBCompleted = true;
            else endingACompleted = farmLifeUnlocked = revealedMenuUnlocked = true;
            Save();
        }

        void Save()
        {
            if (readOnly) return;

            var temp = FilePath + ".tmp";
            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(this, true));
                    output.Write(bytes, 0, bytes.Length);
                    output.Flush(true);
                }
                // Unity's .NET profile provides the two-argument Move. Keep the previous record
                // readable if the app exits between the two same-directory renames.
                if (File.Exists(FilePath))
                {
                    string backup = FilePath + ".bak";
                    File.Delete(backup);
                    File.Move(FilePath, backup);
                }
                File.Move(temp, FilePath);
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[FarmSide] Could not write ending progress at {FilePath}. The unlock is available in this session. {error.Message}");
            }
        }
    }
}
