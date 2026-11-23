using System.Collections.Generic;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// V0.2 L1: menus that write numbers / references into NpcStatsConfig assets. Changing a C# default never changes an
    /// asset that is already serialized, so these are the way to get the new values into the project.
    ///   FarmSide/Tools/Build/NPC/Apply Chase Tuning Defaults — writes the <see cref="ChaseTuning"/> field list into every
    ///     NpcStatsConfig asset (settings.chase.*). Idempotent (a second run changes nothing), Undo-able, touches no other field,
    ///     logs old -> new per field. To add a value: append one line to <see cref="ChaseTuning"/>.
    ///   FarmSide/Tools/Build/NPC/Fill Alarm Clip — NpcStatsConfig.alarmClip = Audio/alarm/seamless-loop-alarm.mp3, only when empty.
    /// Main, scenes and prefabs are never touched.
    /// </summary>
    public static class NpcTuningMenus
    {
        const string ChaseCommand = "FarmSide/Tools/Build/NPC/Apply Chase Tuning Defaults";
        const string AlarmCommand = "FarmSide/Tools/Build/NPC/Fill Alarm Clip";
        public const string AlarmClipPath = "Assets/Shicheng/Audio/alarm/seamless-loop-alarm.mp3";

        /// <summary>One field to write: serialized property path under the NpcStatsConfig plus the new value(s) (one value = scalar, several = array).</summary>
        public readonly struct Field
        {
            public readonly string Path;
            public readonly float[] Values;
            public readonly string Why;

            public Field(string path, string why, params float[] values)
            {
                Path = path;
                Why = why;
                Values = values;
            }
        }

        /// <summary>The list. Session 1 (B09): speeds. Session 2 appends the capture numbers here.</summary>
        public static readonly Field[] ChaseTuning =
        {
            new Field("settings.chase.playerRefSpeed", "Main's XR Origin (Starter Assets DynamicMoveProvider) moves at 2.5 m/s", 2.5f),
            new Field("settings.chase.tierSpeedRatio", "B09: share of the player's speed per Anxiety tier (jog tiers 1-3, run tier 4)", 0.85f, 0.92f, 1.00f, 1.10f),
            // Session 2 (B06): a crisp capture (old asset values 0.4 / 1.2; catchMaxHeight is new)
            new Field("settings.chase.catchHoldSeconds", "B06: within 1 m with a clear line for this long = caught (was 0.4)", 0.15f),
            new Field("settings.chase.caughtDelay", "B06: stab -> death transition about when the knife lands (was 1.2; Stabbing is ~2.7 s)", 0.6f),
            new Field("settings.chase.catchMaxHeight", "B06: no capture through a floor (|height difference| above this)", 1.2f),
        };

        [MenuItem(ChaseCommand, false, 1030)]
        static void ApplyChase()
        {
            int changed = 0, seen = 0;
            foreach (var config in AllConfigs())
            {
                seen++;
                changed += ApplyFields(config, ChaseTuning, "[Story] Apply Chase Tuning Defaults");
            }
            if (seen == 0) Debug.LogWarning("[Story] Apply Chase Tuning Defaults: no NpcStatsConfig asset found.");
            else AssetDatabase.SaveAssets();
            Debug.Log($"[Story] Apply Chase Tuning Defaults: {changed} field(s) changed in {seen} NpcStatsConfig asset(s) (0 = already applied).");
        }

        [MenuItem(AlarmCommand, false, 1031)]
        static void FillAlarm()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AlarmClipPath);
            if (clip == null)
            {
                Debug.LogWarning($"[Story] Fill Alarm Clip: '{AlarmClipPath}' is not imported yet (focus Unity once so it imports, then run again).");
                return;
            }
            int filled = 0, seen = 0;
            foreach (var config in AllConfigs())
            {
                seen++;
                if (config.alarmClip != null) continue;
                Undo.RecordObject(config, "Fill Alarm Clip");
                config.alarmClip = clip;
                EditorUtility.SetDirty(config);
                filled++;
            }
            if (filled > 0) AssetDatabase.SaveAssets();
            Debug.Log($"[Story] Fill Alarm Clip: {filled} of {seen} NpcStatsConfig asset(s) filled with '{clip.name}' (already-set ones are kept).");
        }

        static IEnumerable<NpcStatsConfig> AllConfigs()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:NpcStatsConfig"))
            {
                var config = AssetDatabase.LoadAssetAtPath<NpcStatsConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (config != null) yield return config;
            }
        }

        /// <summary>Writes the fields into one config (Undo-able). Returns how many values actually changed.</summary>
        public static int ApplyFields(NpcStatsConfig config, Field[] fields, string logPrefix)
        {
            var so = new SerializedObject(config);
            int changed = 0;
            foreach (var field in fields)
            {
                var prop = so.FindProperty(field.Path);
                if (prop == null) { Debug.LogWarning($"{logPrefix}: property '{field.Path}' not found on {config.name}."); continue; }
                string before = Describe(prop), after = null;
                bool differs;
                if (prop.isArray)
                {
                    differs = prop.arraySize != field.Values.Length;
                    for (int i = 0; !differs && i < field.Values.Length; i++)
                        differs = !Mathf.Approximately(prop.GetArrayElementAtIndex(i).floatValue, field.Values[i]);
                    if (differs)
                    {
                        Undo.RecordObject(config, logPrefix);
                        prop.arraySize = field.Values.Length;
                        for (int i = 0; i < field.Values.Length; i++) prop.GetArrayElementAtIndex(i).floatValue = field.Values[i];
                    }
                }
                else
                {
                    differs = !Mathf.Approximately(prop.floatValue, field.Values[0]);
                    if (differs)
                    {
                        Undo.RecordObject(config, logPrefix);
                        prop.floatValue = field.Values[0];
                    }
                }
                if (!differs) continue;
                so.ApplyModifiedProperties();
                after = Describe(prop);
                EditorUtility.SetDirty(config);
                changed++;
                Debug.Log($"{logPrefix}: {config.name}.{field.Path}: {before} -> {after}  ({field.Why})");
            }
            return changed;
        }

        static string Describe(SerializedProperty prop)
        {
            if (!prop.isArray) return prop.floatValue.ToString("0.###");
            var parts = new List<string>();
            for (int i = 0; i < prop.arraySize; i++) parts.Add(prop.GetArrayElementAtIndex(i).floatValue.ToString("0.###"));
            return "[" + string.Join(", ", parts) + "]";
        }
    }
}
