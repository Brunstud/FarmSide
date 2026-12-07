using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    public static class CheckpointLibrary
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public readonly struct Entry
        {
            public readonly string taskId;
            public readonly int day;
            public readonly bool hasSnapshot, expired;
            internal Entry(string id, bool found, bool invalid, int storyDay) { taskId = id; hasSnapshot = found; expired = invalid; day = storyDay; }
        }

        public static string Status
        {
            get
            {
                var director = ProgressService.Director;
                return $"Checkpoint {director?.ActiveCheckpoint ?? "—"} · v{StorySave.CurrentVersion} / stats {NpcStatsConfig.NpcStatsModelVersion}";
            }
        }

        [Serializable]
        sealed class Stars
        {
            public List<string> ids = new List<string>();
        }

        static string StarsPath => Path.Combine(Root, "_favorites.json");

        static Stars ReadStars()
        {
            try
            {
                string path = File.Exists(StarsPath) ? StarsPath : StarsPath + ".bak";
                return File.Exists(path) ? JsonUtility.FromJson<Stars>(File.ReadAllText(path)) ?? new Stars() : new Stars();
            }
            catch (Exception e) { Debug.LogWarning("[Story] Could not read checkpoint stars: " + e.Message); return new Stars(); }
        }

        public static HashSet<string> FavoriteTasks() => new HashSet<string>(ReadStars().ids ?? new List<string>());
        public static bool ToggleFavorite(string taskId)
        {
            var stars = ReadStars();
            stars.ids ??= new List<string>();
            if (!stars.ids.Remove(taskId)) stars.ids.Add(taskId);
            try { ProgressStore.AtomicWrite(StarsPath, JsonUtility.ToJson(stars)); return true; }
            catch (Exception e) { Debug.LogWarning("[Story] Could not write checkpoint stars: " + e.Message); return false; }
        }

        public static bool SaveCurrent() => ProgressService.Director != null && ProgressService.Director.SaveDebugCheckpoint();

        public static string OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(Root);
#if UNITY_EDITOR
                UnityEditor.EditorUtility.RevealInFinder(Root);
#elif UNITY_STANDALONE
                Application.OpenURL(new Uri(Root + Path.DirectorySeparatorChar).AbsoluteUri);
#endif
            }
            catch (Exception e) { Debug.LogWarning("[Story] Could not open checkpoint folder: " + e.Message); }
            return Root;
        }

        public static string EntryLabel(Entry entry, bool favorite) =>
            $"{(favorite ? "★ " : "")}{(entry.hasSnapshot && !entry.expired ? "✓" : "○")} {entry.taskId}";

#endif
        static string Root => Path.Combine(ProgressService.Store.Root, "debug_checkpoints");
        static string FileFor(string root, string id)
        {
            if (string.IsNullOrEmpty(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                id.Contains("/") || id.Contains("\\") || id == "." || id == "..") return null;
            return Path.Combine(root, id + ".json");
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal static bool Record(StorySaveData data)
        {
            if (data == null || data.approximateStage) return false;
            string path = FileFor(Root, data.currentStory);
            if (path == null) return false;
            try { ProgressStore.AtomicWrite(path, StorySave.ToJson(data)); return true; }
            catch (Exception e) { Debug.LogWarning("[Story] Could not record checkpoint: " + e.Message); return false; }
        }

#endif
        internal static StorySaveData Read(string root, string id, out bool found)
        {
            found = false;
            string path = FileFor(root, id);
            if (path == null) return null;
            if (!File.Exists(path)) path += ".bak";
            if (!File.Exists(path)) return null;
            found = true;
            try
            {
                var data = StorySave.FromJson(File.ReadAllText(path));
                return data != null && !data.approximateStage && data.currentStory == id && data.version == StorySave.CurrentVersion &&
                    data.statsModelVersion == NpcStatsConfig.NpcStatsModelVersion ? data : null;
            }
            catch (Exception e) { Debug.LogWarning("[Story] Could not load checkpoint: " + e.Message); return null; }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal static List<Entry> List(string root, StoryLibrary library)
        {
            var result = new List<Entry>();
            if (library != null)
                foreach (var task in library.Tasks)
                {
                    if (task.Priority != TaskPriority.Story) continue;
                    var snapshot = Read(root, task.Id, out bool found);
                    result.Add(new Entry(task.Id, found, found && snapshot == null, StoryNodeTime.Resolve(library, task).Day));
                }
            return result;
        }

        public static bool Valid(string id) => !string.IsNullOrEmpty(id) && Read(Root, id, out _) != null;
        public static List<Entry> List() => List(Root, ProgressService.Director?.Library);
#endif
        internal static bool Load(string root, string taskId, Func<StorySaveData, bool> apply)
        {
            var data = Read(root, taskId, out _);
            return data != null && apply(data);
        }

        public static bool Load(string taskId)
        {
            var director = ProgressService.Director;
            if (director == null || director.Library?.Find(taskId)?.Priority != TaskPriority.Story) return false;
            return Load(Root, taskId, director.LoadDebugSnapshot);
        }
    }
}
