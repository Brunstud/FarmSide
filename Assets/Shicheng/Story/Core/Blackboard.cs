using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>
    /// Shared key/value store for story progress (intro_done, day, trust, ...).
    /// Keys: lowercase letters, digits, '_' and '.', starting with a letter or '_' (e.g. "npc.mood").
    /// Values: bool / int / float / string. <see cref="Changed"/> fires only when a value really changes.
    /// <see cref="ToDictionary"/> / <see cref="LoadFromDictionary"/> are the hooks for saving (P3).
    /// </summary>
    public sealed class Blackboard
    {
        readonly Dictionary<string, StoryValue> values = new Dictionary<string, StoryValue>(StringComparer.Ordinal);
        readonly HashSet<string> warnedKeys = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Raised with the key after a value is added, changed or removed.</summary>
        public event Action<string> Changed;

        public int Count => values.Count;
        public IEnumerable<string> Keys => values.Keys;

        /// <summary>All keys and values, sorted by key (for the debug overlay).</summary>
        public List<KeyValuePair<string, StoryValue>> Snapshot()
        {
            var list = new List<KeyValuePair<string, StoryValue>>(values);
            list.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            return list;
        }

        readonly HashSet<string> stageAssumptions = new HashSet<string>();
        internal void ClearStageAssumptions() => stageAssumptions.Clear();
        internal void AssumeForStage(string key) => stageAssumptions.Add(key);

        public bool Has(string key) => key != null && values.ContainsKey(key);

        public bool TryGet(string key, out StoryValue value)
        {
            if (key != null && stageAssumptions.Contains(key)) { value = StoryValue.From(true); return true; }
            if (key != null && values.TryGetValue(key, out value)) return true;
            value = StoryValue.None;
            return false;
        }

        /// <summary>The value, or <see cref="StoryValue.None"/> when undefined.</summary>
        public StoryValue Get(string key) => TryGet(key, out var v) ? v : StoryValue.None;

        public bool GetBool(string key, bool fallback = false) => TryGet(key, out var v) ? v.AsBool : fallback;
        public int GetInt(string key, int fallback = 0) => TryGet(key, out var v) ? v.AsInt : fallback;
        public float GetFloat(string key, float fallback = 0f) => TryGet(key, out var v) ? v.AsFloat : fallback;
        public string GetString(string key, string fallback = "") => TryGet(key, out var v) ? v.AsString : fallback;

        /// <summary>
        /// Optional hook for keys owned by code (NPC stats / flags mirrored from the state model). Called for every
        /// <see cref="Set"/> (and therefore <see cref="Add"/>); return true to consume the write (the owner applies it
        /// to its own model and mirrors the result back with <see cref="SetSystem"/>).
        /// </summary>
        public Func<string, StoryValue, bool> WriteInterceptor;

        public void Set(string key, StoryValue value)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Blackboard key is empty.", nameof(key));
            // P0: seen.* / held.* are written by the system (SignalMemory) only.
            if (SignalMemory.IsSystemKey(key))
            {
                if (warnedKeys.Add("readonly:" + key))
                    StoryLog.Warn($"[Story] '{key}' is read-only (recorded from signals by the system); write ignored.");
                return;
            }
            if (WriteInterceptor != null && WriteInterceptor(key, value)) return;
            SetSystem(key, value);
        }

        /// <summary>Write without the <see cref="WriteInterceptor"/> (used by the owner of mirrored keys).</summary>
        public void SetSystem(string key, StoryValue value)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Blackboard key is empty.", nameof(key));
            stageAssumptions.Remove(key);
            if (value.IsNone) { Remove(key); return; }
            if (!IsValidKey(key) && warnedKeys.Add(key))
                StoryLog.Warn($"[Story] Blackboard key '{key}' does not follow the naming rule (lowercase, digits, '_' or '.').");
            if (values.TryGetValue(key, out var old) && old.Equals(value)) return;
            values[key] = value;
            Changed?.Invoke(key);
        }

        public void Set(string key, bool value) => Set(key, StoryValue.From(value));
        public void Set(string key, int value) => Set(key, StoryValue.From(value));
        public void Set(string key, float value) => Set(key, StoryValue.From(value));
        public void Set(string key, string value) => Set(key, StoryValue.From(value));

        /// <summary>
        /// Add a number. Undefined keys start at 0. The result stays an int when the old value is an int (or undefined)
        /// and the amount is whole; otherwise it becomes a float. Returns the new value.
        /// </summary>
        public StoryValue Add(string key, double amount)
        {
            var old = Get(key);
            if (old.Kind == StoryValueKind.String)
                StoryLog.Warn($"[Story] Blackboard: adding to string key '{key}' (\"{old.AsString}\"); treating it as a number.");
            double sum = old.AsNumber + amount;
            bool keepInt = (old.Kind == StoryValueKind.Int || old.Kind == StoryValueKind.None || old.Kind == StoryValueKind.Bool)
                           && Math.Abs(amount - Math.Round(amount)) < 1e-9;
            var result = keepInt ? StoryValue.From((int)Math.Round(sum)) : StoryValue.From(sum);
            Set(key, result);
            return result;
        }

        public bool Remove(string key)
        {
            if (key == null || !values.Remove(key)) return false;
            Changed?.Invoke(key);
            return true;
        }

        public void Clear()
        {
            var keys = new List<string>(values.Keys);
            values.Clear();
            foreach (var k in keys) Changed?.Invoke(k);
        }

        /// <summary>Plain dictionary (bool / int / float / string values) for save files.</summary>
        public Dictionary<string, object> ToDictionary()
        {
            var d = new Dictionary<string, object>(values.Count, StringComparer.Ordinal);
            foreach (var kv in values) d[kv.Key] = kv.Value.ToObject();
            return d;
        }

        /// <summary>Load values written by <see cref="ToDictionary"/>. With clear = true the old content is dropped first.</summary>
        public void LoadFromDictionary(IDictionary<string, object> data, bool clear = true)
        {
            if (clear) Clear();
            if (data == null) return;
            foreach (var kv in data)
            {
                if (SignalMemory.IsSystemKey(kv.Key)) SetSystem(kv.Key, StoryValue.FromObject(kv.Value));
                else Set(kv.Key, StoryValue.FromObject(kv.Value));
            }
        }

        /// <summary>Naming rule: [a-z_][a-z0-9_.]*</summary>
        public static bool IsValidKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            char c0 = key[0];
            if (!((c0 >= 'a' && c0 <= 'z') || c0 == '_')) return false;
            foreach (char c in key)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '.';
                if (!ok) return false;
            }
            return true;
        }
    }
}
