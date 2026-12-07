using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text;
using FarmSide.Menu;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    [Serializable]
    internal sealed class ProgressUi
    {
        public List<string> hintsShown = new List<string>();
    }

    [Serializable]
    internal sealed class ProgressDocument
    {
        public int version = 1;
        public int statsModelVersion = NpcStatsConfig.NpcStatsModelVersion;
        public EndingProgress ending = new EndingProgress { version = 1 };
        public StorySaveData story;
        public ProgressUi ui = new ProgressUi();

        // JsonUtility can inline an empty object for a null serializable class.
        public string Encode() => "{\"version\":" + version + ",\"statsModelVersion\":" + statsModelVersion +
            ",\"ending\":" + JsonUtility.ToJson(ending) + ",\"story\":" + (story == null ? "null" : StorySave.ToJson(story)) +
            ",\"ui\":" + JsonUtility.ToJson(ui) + "}";
    }

    internal sealed class ProgressStore
    {
        internal const string FileName = "farmside_progress.json";
        internal readonly string Root;
        internal string PathName => Path.Combine(Root, FileName);
        readonly Action<string> warn;
        readonly HashSet<string> warnings = new HashSet<string>();
        internal ProgressStore(string root, Action<string> warning) { Root = root; warn = warning; }
        void Warn(string message) { if (warnings.Add(message)) warn?.Invoke("[Progress] " + message); }

        internal static void AtomicWrite(string path, string json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var bytes = Encoding.UTF8.GetBytes(json);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(path))
            {
                File.Delete(path + ".bak");
                File.Move(path, path + ".bak");
            }
            File.Move(tmp, path);
        }

        static int Version(JsonElement root) => root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("version", out var value) && value.TryGetInt32(out int n) ? n : 0;
        static EndingProgress ReadEnding(JsonElement ending)
        {
            if (Version(ending) != 1) throw new InvalidDataException("Unsupported ending version.");
            foreach (var key in new[] { "endingACompleted", "endingBCompleted", "farmLifeUnlocked", "revealedMenuUnlocked", "farmLifeHinted" })
                if (ending.TryGetProperty(key, out var value) && value.ValueKind != JsonValueKind.True && value.ValueKind != JsonValueKind.False)
                    throw new InvalidDataException("Invalid ending flag: " + key);
            var result = JsonUtility.FromJson<EndingProgress>(ending.GetRawText());
            result.Normalize();
            return result;
        }

        static string Existing(string path) => File.Exists(path) ? path : File.Exists(path + ".bak") ? path + ".bak" : null;

        readonly object gate = new object();

        internal bool TryRead(out ProgressDocument data)
        {
            lock (gate) return ReadLocked(out data);
        }

        bool ReadLocked(out ProgressDocument data)
        {
            data = new ProgressDocument();
            try
            {
                string path = Existing(PathName);
                if (path == null) return Migrate(data);
                string json = File.ReadAllText(path);
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;
                if (Version(root) != 1 ||
                    root.GetProperty("ui").ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException("Unsupported or damaged progress document.");
                int model = root.GetProperty("statsModelVersion").GetInt32();
                var parsed = new ProgressDocument
                {
                    ending = ReadEnding(root.GetProperty("ending")),
                    ui = JsonUtility.FromJson<ProgressUi>(root.GetProperty("ui").GetRawText()),
                };
                var story = root.GetProperty("story");
                if (story.ValueKind != JsonValueKind.Null)
                {
                    if (model != NpcStatsConfig.NpcStatsModelVersion ||
                        (story.TryGetProperty("statsModelVersion", out var tag) && tag.GetInt32() != model))
                        Warn("NPC stats model changed. Story checkpoint expired.");
                    else
                    {
                        if (Version(story) < 1 || Version(story) > StorySave.CurrentVersion)
                            throw new InvalidDataException("Unsupported story version.");
                        parsed.story = StorySave.FromJson(story.GetRawText()) ?? throw new InvalidDataException("Invalid story.");
                        UpgradeLegacy(parsed.story);
                    }
                }
                parsed.ui.hintsShown ??= new List<string>();
                data = parsed;
                return true;
            }
            catch (Exception e) { Warn(e.Message); data = new ProgressDocument(); return false; }
        }

        bool Migrate(ProgressDocument data)
        {
            string ending = Path.Combine(Root, "farm_side_ending_progress.json");
            string story = Path.Combine(Root, "farmside_story.json");
            string e = Existing(ending), s = Existing(story);
            if (e == null && s == null) return true;
            if (e != null)
            {
                string json = File.ReadAllText(e);
                using var document = JsonDocument.Parse(json);
                data.ending = ReadEnding(document.RootElement);
            }
            if (s != null)
            {
                string json = File.ReadAllText(s);
                using var document = JsonDocument.Parse(json);
                int v = Version(document.RootElement);
                if (v < 1 || v > StorySave.CurrentVersion) throw new InvalidDataException("Unsupported legacy story.");
                data.story = StorySave.FromJson(json) ?? throw new InvalidDataException("Invalid legacy story.");
                UpgradeLegacy(data.story);
            }
            if (data.story != null && data.story.statsModelVersion != NpcStatsConfig.NpcStatsModelVersion)
            {
                Warn("NPC stats model changed. Story checkpoint expired.");
                data.story = null;
            }
            AtomicWrite(PathName, data.Encode());
            Archive(ending);
            Archive(story);
            return true;
        }

        internal static void UpgradeLegacy(StorySaveData story)
        {
            if (story.day <= 0)
            {
                var day = story.blackboard?.Find(x => x != null && x.key == "day");
                story.day = day != null && int.TryParse(day.value, out int n) ? Math.Max(1, n) : 1;
            }
            if (string.IsNullOrEmpty(story.checkpointLabel)) StorySave.SetLabel(story);
            if (story.statsModelVersion == 0) story.statsModelVersion = NpcStatsConfig.NpcStatsModelVersion;
            story.version = StorySave.CurrentVersion;
        }

        static void Archive(string path)
        {
            foreach (string source in new[] { path, path + ".bak", path + ".tmp" })
            {
                if (!File.Exists(source)) continue;
                string dest = source + ".old";
                for (int i = 1; File.Exists(dest); i++) dest = source + "." + i + ".old";
                File.Move(source, dest);
            }
        }

        internal bool Change(Action<ProgressDocument> change)
        {
            lock (gate) return ChangeLocked(change);
        }

        bool ChangeLocked(Action<ProgressDocument> change)
        {
            if (!ReadLocked(out var data)) return false;
            change(data);
            data.statsModelVersion = NpcStatsConfig.NpcStatsModelVersion;
            try { AtomicWrite(PathName, data.Encode()); return true; }
            catch (Exception e) { Warn(e.Message); return false; }
        }

        internal bool Reset()
        {
            lock (gate) return ResetLocked();
        }

        bool ResetLocked()
        {
            try
            {
                Archive(Path.Combine(Root, "farm_side_ending_progress.json"));
                Archive(Path.Combine(Root, "farmside_story.json"));
                foreach (string suffix in new[] { ".tmp", ".bak", "" })
                    if (File.Exists(PathName + suffix)) File.Delete(PathName + suffix);
                warnings.Clear();
                return true;
            }
            catch (Exception e) { Warn(e.Message); return false; }
        }
    }
}
