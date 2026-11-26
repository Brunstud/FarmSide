using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>Story voice paths and category lookup.</summary>
    public static class StoryAudioPaths
    {
        /// <summary>Resources.Load path prefix.</summary>
        public const string ResourcesFolder = "StoryAudio";
        /// <summary>Project folder (AssetPostprocessor, export, validation).</summary>
        public const string AssetFolder = "Assets/Shicheng/Story/Resources/StoryAudio";
        public const string ExportFolder = "Assets/Shicheng/Story/Data/Export";
        public const string CategoryIndex = "StoryAudioFolders";
        public const string ManualPrefix = "@";
        public static readonly string[] Extensions = { ".wav", ".mp3", ".ogg" };

        public static string ResourcePathFor(string lineId) => ResourcesFolder + "/" + lineId;

        public static bool IsManualStem(string stem) =>
            !string.IsNullOrEmpty(stem) && stem.Length > ManualPrefix.Length &&
            stem.StartsWith(ManualPrefix, StringComparison.OrdinalIgnoreCase);

        public static string LineIdFromStem(string stem) => IsManualStem(stem) ? stem.Substring(ManualPrefix.Length) : stem;

        static readonly Dictionary<string, string> resolvedPaths = new Dictionary<string, string>(StringComparer.Ordinal);
#if !UNITY_EDITOR
        static readonly HashSet<string> missingManualIds = new HashSet<string>(StringComparer.Ordinal);
#endif
        static string folderIndex;
        static string[] folders = Array.Empty<string>();

        public static AudioClip LoadResource(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (path.StartsWith(ResourcesFolder + "/", StringComparison.Ordinal) &&
                path.IndexOf('/', ResourcesFolder.Length + 1) < 0)
                return LoadById(path.Substring(ResourcesFolder.Length + 1));
            bool storyAudio = path.StartsWith(ResourcesFolder + "/", StringComparison.Ordinal);
            string id = storyAudio ? path.Substring(path.LastIndexOf('/') + 1) : null;
            if (storyAudio)
            {
                var manual = LoadManualById(id);
                if (manual != null) return manual;
            }
            var clip = Resources.Load<AudioClip>(path);
            return clip != null || !storyAudio ? clip : LoadStem(LineIdFromStem(id));
        }

        public static AudioClip LoadById(string id) => LoadManualById(id) ?? LoadStem(LineIdFromStem(id));

        public static AudioClip LoadManualById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            id = LineIdFromStem(id);
#if !UNITY_EDITOR
            if (missingManualIds.Contains(id)) return null;
#endif
            var clip = LoadStem(ManualPrefix + id);
#if !UNITY_EDITOR
            if (clip == null) missingManualIds.Add(id);
#endif
            return clip;
        }

        static AudioClip LoadStem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (resolvedPaths.TryGetValue(id, out var saved))
            {
                var clip = Resources.Load<AudioClip>(saved);
                if (clip != null) return clip;
                resolvedPaths.Remove(id);
            }
            var rootClip = Resources.Load<AudioClip>(ResourcePathFor(id));
            if (rootClip != null) return rootClip;

            string index = Resources.Load<TextAsset>(CategoryIndex)?.text;
            if (index != folderIndex)
            {
                folderIndex = index;
                folders = index == null ? Array.Empty<string>() :
                    index.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            }
            foreach (string folder in folders)
            {
                string path = ResourcesFolder + "/" + folder + "/" + id;
                var clip = Resources.Load<AudioClip>(path);
                if (clip == null) continue;
                resolvedPaths[id] = path;
                return clip;
            }
            return null;
        }
    }

    /// <summary>One row of tts_export.csv.</summary>
    public sealed class TtsRow
    {
        public string Id;
        public string Speaker;
        /// <summary>
        /// Text sent to TTS (Fish Audio S2): "[tone] " + text without tags when the line has a tone (P0);
        /// otherwise the emotion prefix (if any) + text without tags.
        /// </summary>
        public string Text;
        public string CleanText;
        public string Emotion;
        /// <summary>P0: the line's tone ("" = none).</summary>
        public string Tone = "";
        public string Hash;
        /// <summary>"no voice", "changed" or "all".</summary>
        public string Reason;
    }

    [Serializable]
    public sealed class TtsManifestEntry
    {
        public string id;
        public string hash;
        public string text;
        public string exported;
    }

    /// <summary>tts_manifest.json: the text hash of every line at its last export.</summary>
    [Serializable]
    public sealed class TtsManifest
    {
        public int version = 1;
        public List<TtsManifestEntry> lines = new List<TtsManifestEntry>();

        public TtsManifestEntry Find(string id)
        {
            foreach (var e in lines) if (e.id == id) return e;
            return null;
        }

        public void Set(string id, string hash, string text, string exported)
        {
            var e = Find(id);
            if (e == null) lines.Add(e = new TtsManifestEntry { id = id });
            e.hash = hash;
            e.text = text;
            e.exported = exported;
        }

        public string ToJson() => JsonUtility.ToJson(this, true);

        public static TtsManifest FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new TtsManifest();
            try
            {
                var m = JsonUtility.FromJson<TtsManifest>(json) ?? new TtsManifest();
                if (m.lines == null) m.lines = new List<TtsManifestEntry>();
                return m;
            }
            catch (Exception e)
            {
                StoryLog.Warn("[Story] tts_manifest.json could not be read, starting a new one: " + e.Message);
                return new TtsManifest();
            }
        }
    }

    /// <summary>
    /// P3a: TTS export for batch voice generation (Fish Audio etc.). Text loses every [tag] and extra spaces;
    /// emotion = the first emotion tag of the line (neutral when none). Lines are exported when they have no voice yet
    /// or their text changed since the last export (manifest hash), or always with "all". Drafts are never exported.
    /// P0: a line with a tone is exported in the Fish Audio S2 format "[tone] text" (internal [joy][wave] tags removed
    /// first, so the bracket prompt never collides with them); the S1 "(emotion)" prefix is then not added.
    /// </summary>
    public static class TtsScript
    {
        /// <summary>Emotion tags understood by ExpressionController (other tags are actions such as [wave]).</summary>
        public static readonly string[] Emotions = { "neutral", "joy", "fun", "sad", "angry", "surprised", "shy", "think" };
        public const string DefaultEmotion = "neutral";

        static readonly Regex TagRegex = new Regex(@"\[([^\]]*)\]");
        static readonly Regex SpaceRegex = new Regex(@"\s+");

        public static string CleanText(string tagged)
        {
            string s = TagRegex.Replace(tagged ?? "", "");
            return SpaceRegex.Replace(s, " ").Trim();
        }

        /// <summary>True when the text has Chinese / Japanese / Korean characters or CJK / full-width punctuation (H Part 0).</summary>
        public static bool HasCjk(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s)
                if ((c >= '一' && c <= '鿿') || (c >= '　' && c <= '〿') || (c >= '＀' && c <= '￯') ||
                    (c >= '぀' && c <= 'ヿ') || (c >= '가' && c <= '힯')) return true;
            return false;
        }

        public static string FirstEmotion(string tagged)
        {
            foreach (Match m in TagRegex.Matches(tagged ?? ""))
            {
                string tag = m.Groups[1].Value.Trim().ToLowerInvariant();
                if (Array.IndexOf(Emotions, tag) >= 0) return tag;
            }
            return DefaultEmotion;
        }

        /// <summary>P0: Fish Audio S2 text: "[tone] clean text", or the clean text when there is no tone.</summary>
        public static string S2Text(string tagged, string tone)
        {
            string clean = CleanText(tagged);
            tone = (tone ?? "").Trim();
            return tone.Length == 0 ? clean : "[" + tone + "] " + clean;
        }

        /// <summary>Stable hash (FNV-1a 64, hex) of what the voice depends on: emotion + clean text.</summary>
        public static string Hash(string tagged) => Hash(tagged, null);

        /// <summary>P0: hash including the tone. An empty tone gives the same hash as <see cref="Hash(string)"/>.</summary>
        public static string Hash(string tagged, string tone)
        {
            string key = FirstEmotion(tagged) + "|" + CleanText(tagged);
            tone = (tone ?? "").Trim();
            if (tone.Length > 0) key += "|tone:" + tone;
            ulong h = 14695981039346656037UL;
            foreach (byte b in Encoding.UTF8.GetBytes(key))
            {
                h ^= b;
                h *= 1099511628211UL;
            }
            return h.ToString("x16", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// S7: cache key of a generated clip = text + fishTone + model version + voice (FNV-1a 64, hex). The text is the clean text
        /// (no [tags]); the tone is trimmed. A different model or voice gives a different key, so old clips are never mistaken for new ones.
        /// </summary>
        public static string CacheKey(string tagged, string fishTone, string modelVersion, string voice)
        {
            string key = CleanText(tagged) + "|tone:" + (fishTone ?? "").Trim() + "|model:" + (modelVersion ?? "").Trim() + "|voice:" + (voice ?? "").Trim();
            ulong h = 14695981039346656037UL;
            foreach (byte b in Encoding.UTF8.GetBytes(key))
            {
                h ^= b;
                h *= 1099511628211UL;
            }
            return h.ToString("x16", CultureInfo.InvariantCulture);
        }

        /// <summary>True when the line has a voice but its text changed since it was exported.</summary>
        public static bool ChangedSinceExport(LineEntry line, TtsManifest manifest)
        {
            var e = manifest?.Find(line.Id);
            return e != null && e.hash != Hash(line.Text, line.Tone);
        }

        /// <param name="hasVoice">Whether the line already has a clip.</param>
        /// <param name="prefixFor">Emotion -&gt; TTS prefix such as "(happy)"; null or "" = none.</param>
        public static List<TtsRow> BuildExport(IEnumerable<LineEntry> lines, Func<LineEntry, bool> hasVoice, TtsManifest manifest,
            bool all, Func<string, string> prefixFor = null)
        {
            var rows = new List<TtsRow>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var line in lines)
            {
                if (line == null || line.Draft || string.IsNullOrEmpty(line.Id) || !LineTable.IsVoiced(line) || !seen.Add(line.Id)) continue;
                string clean = CleanText(line.Text);
                if (clean.Length == 0) continue;

                string reason;
                bool voiced = hasVoice != null && hasVoice(line);
                if (all) reason = "all";
                else if (!voiced) reason = "no voice";
                else if (ChangedSinceExport(line, manifest)) reason = "changed";
                else continue;

                string emotion = FirstEmotion(line.Text);
                string tone = (line.Tone ?? "").Trim();
                string prefix = tone.Length == 0 && prefixFor != null ? prefixFor(emotion) : null;
                rows.Add(new TtsRow
                {
                    Id = line.Id,
                    Speaker = string.IsNullOrEmpty(line.Speaker) ? LineTable.DefaultSpeaker : line.Speaker,
                    CleanText = clean,
                    Text = tone.Length > 0 ? S2Text(line.Text, tone) : string.IsNullOrEmpty(prefix) ? clean : prefix + clean,
                    Emotion = emotion,
                    Tone = tone,
                    Hash = Hash(line.Text, tone),
                    Reason = reason,
                });
            }
            return rows;
        }

        /// <summary>tts_export.csv: id,speaker,text,emotion (P0: text already carries the "[tone] " prompt).</summary>
        public static string ToCsv(IEnumerable<TtsRow> rows)
        {
            var sb = new StringBuilder();
            sb.Append(Csv.Join("id", "speaker", "text", "emotion")).Append('\n');
            foreach (var r in rows) sb.Append(Csv.Join(r.Id, r.Speaker, r.Text, r.Emotion)).Append('\n');
            return sb.ToString();
        }

        /// <summary>tts_export.txt: "id|text" per line.</summary>
        public static string ToTxt(IEnumerable<TtsRow> rows)
        {
            var sb = new StringBuilder();
            foreach (var r in rows) sb.Append(r.Id).Append('|').Append(r.Text.Replace('\n', ' ').Replace('|', '/')).Append('\n');
            return sb.ToString();
        }
    }

    /// <summary>
    /// P3a validation of voice clips: lines without a voice (one summary warning, first 20 ids), voiced lines whose text
    /// changed after the TTS export ("needs regenerating"), and files in StoryAudio that match no line (orphans).
    /// </summary>
    public static class VoiceCheck
    {
        public const int ListedMissing = 20;

        /// <param name="hasVoice">Whether a line has a clip (audio column path or StoryAudio/&lt;id&gt;).</param>
        /// <param name="voiceFiles">File names (without extension) found in StoryAudio.</param>
        public static List<StoryError> Validate(LineTable lines, Func<LineEntry, bool> hasVoice, IEnumerable<string> voiceFiles, TtsManifest manifest)
        {
            var issues = new List<StoryError>();
            var missing = new List<string>();
            foreach (var line in lines.All)
            {
                if (line.Draft || !LineTable.IsVoiced(line)) continue;
                if (!string.IsNullOrEmpty(line.Tone) && (line.Tone.IndexOf('[') >= 0 || line.Tone.IndexOf(']') >= 0))
                    issues.Add(new StoryError(line.File, line.Line,
                        $"line '{line.Id}': tone \"{line.Tone}\" must not contain '[' or ']' (it is exported as the [tone] prompt)", StorySeverity.Warning));
                bool voiced = hasVoice(line);
                if (!voiced) { missing.Add(line.Id); continue; }
                if (TtsScript.ChangedSinceExport(line, manifest))
                    issues.Add(new StoryError(line.File, line.Line,
                        $"line '{line.Id}' changed after the TTS export: the voice needs regenerating (需要重新生成)", StorySeverity.Warning));
            }
            if (missing.Count > 0)
            {
                var shown = missing.GetRange(0, Math.Min(ListedMissing, missing.Count));
                issues.Add(new StoryError("StoryAudio", 0,
                    $"{missing.Count} line(s) have no voice yet (subtitles only): {string.Join(", ", shown)}{(missing.Count > shown.Count ? ", …" : "")}",
                    StorySeverity.Warning));
            }
            if (voiceFiles != null)
                foreach (var f in voiceFiles)
                    if (!lines.Contains(f))
                        issues.Add(new StoryError("StoryAudio", 0, $"orphan voice file '{f}': no line with this id", StorySeverity.Warning));
            return issues;
        }
    }

    /// <summary>P3a: encoding check for data files.</summary>
    public static class TextEncodingCheck
    {
        public const string Utf8Hint = "file is not valid UTF-8 (用 VS Code 或 Google Sheets 导出 UTF-8)";

        /// <summary>Strict UTF-8 (with or without BOM).</summary>
        public static bool IsValidUtf8(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return true;
            try
            {
                new UTF8Encoding(false, true).GetString(bytes);
                return true;
            }
            catch (DecoderFallbackException)
            {
                return false;
            }
        }

        /// <summary>Decode UTF-8 and drop a BOM.</summary>
        public static string DecodeUtf8(byte[] bytes)
        {
            if (bytes == null) return "";
            string s = new UTF8Encoding(false, false).GetString(bytes);
            return s.Length > 0 && s[0] == '﻿' ? s.Substring(1) : s;
        }

        public static bool HasBom(byte[] bytes) => bytes != null && bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
    }
}
