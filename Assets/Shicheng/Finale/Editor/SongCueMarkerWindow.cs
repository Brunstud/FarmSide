using System;
using System.Reflection;
using FarmSide.Menu;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Finale
{
    /// <summary>
    /// S2: FarmSide/Tools/Debug/Song Cue Marker. Find the first sung syllable of the Ending B song by ear and store it as
    /// CreditsConfig.firstVocalSample (a sample index; nothing in the game uses a hard-coded second). The preview uses the
    /// Editor's internal AudioUtil by reflection; when that is missing, the fields and the write-back still work.
    /// </summary>
    public sealed class SongCueMarkerWindow : EditorWindow
    {
        CreditsConfig config;
        AudioClip clip;
        double seconds = 21.0;   // only a place to start listening from; never written unless the button is pressed

        static readonly Type AudioUtil = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        static readonly MethodInfo PlayMethod = Find("PlayPreviewClip", typeof(AudioClip), typeof(int), typeof(bool));
        static readonly MethodInfo StopMethod = Find("StopAllPreviewClips");
        static readonly MethodInfo PositionMethod = Find("GetPreviewClipSamplePosition");
        static readonly MethodInfo PlayingMethod = Find("IsPreviewClipPlaying");

        static MethodInfo Find(string name, params Type[] types) =>
            AudioUtil?.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, types, null);

        [MenuItem("FarmSide/Tools/Debug/Song Cue Marker", false, 1040)]
        static void Open() => GetWindow<SongCueMarkerWindow>("Song Cue Marker").minSize = new Vector2(380f, 300f);

        void OnEnable()
        {
            if (config == null)
                foreach (var guid in AssetDatabase.FindAssets("t:CreditsConfig"))
                {
                    config = AssetDatabase.LoadAssetAtPath<CreditsConfig>(AssetDatabase.GUIDToAssetPath(guid));
                    if (config != null) break;
                }
            if (config == null) return;
            if (clip == null) clip = config.endingBSong;
            if (clip != null && config.firstVocalSample > 0) seconds = (double)config.firstVocalSample / clip.frequency;
        }

        void OnDisable() => Stop();

        void OnInspectorUpdate()
        {
            if (Playing()) Repaint();
        }

        void OnGUI()
        {
            config = (CreditsConfig)EditorGUILayout.ObjectField("Credits Config", config, typeof(CreditsConfig), false);
            clip = (AudioClip)EditorGUILayout.ObjectField("Song", clip, typeof(AudioClip), false);
            if (clip == null)
            {
                EditorGUILayout.HelpBox("Pick the song (the imported clip).", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("Clip", $"{clip.length:0.000} s, {clip.frequency} Hz, {clip.samples} samples");
            EditorGUILayout.HelpBox("Find the first SUNG syllable by ear. The waveform candidate is roughly 0:21-0:29: only a place to start listening.", MessageType.None);
            seconds = EditorGUILayout.DoubleField("Cue (seconds)", seconds);
            using (new EditorGUILayout.HorizontalScope())
                foreach (double step in new[] { -0.05, -0.01, 0.01, 0.05 })
                    if (GUILayout.Button(step.ToString("+0.00;-0.00"))) { seconds += step; GUI.FocusControl(null); }
            seconds = Math.Max(0.0, Math.Min(seconds, clip.length));
            int sample = (int)Math.Round(seconds * clip.frequency);
            EditorGUILayout.LabelField("Cue (sample)", sample.ToString());

            if (PlayMethod == null || StopMethod == null)
                EditorGUILayout.HelpBox("This Unity version has no preview hook: listen in the clip's Inspector and type the second here.", MessageType.Warning);
            else
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Play from cue")) Play(sample);
                    if (GUILayout.Button("Play 2 s before")) Play(Mathf.Max(0, sample - 2 * clip.frequency));
                    if (GUILayout.Button("Stop")) Stop();
                }
            if (Playing() && PositionMethod != null)
                EditorGUILayout.LabelField("Playing at", $"{(double)(int)PositionMethod.Invoke(null, null) / clip.frequency:0.00} s");

            EditorGUILayout.Space();
            if (config == null)
            {
                EditorGUILayout.HelpBox("Pick the CreditsConfig to write to.", MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField("Stored", config.firstVocalSample > 0
                ? $"sample {config.firstVocalSample} ({(double)config.firstVocalSample / clip.frequency:0.000} s)" : "not marked");
            if (config.endingBSong != null && config.endingBSong != clip)
                EditorGUILayout.HelpBox($"CreditsConfig.endingBSong is '{config.endingBSong.name}', not this clip.", MessageType.Warning);
            if (GUILayout.Button("Set as firstVocalSample")) Write(sample);
        }

        void Write(int sample)
        {
            Undo.RecordObject(config, "Set First Vocal Sample");
            config.firstVocalSample = sample;
            if (config.endingBSong == null) config.endingBSong = clip;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
            Debug.Log($"[Finale] firstVocalSample = {sample} ({(double)sample / clip.frequency:0.000} s of '{clip.name}').", config);
        }

        void Play(int sample)
        {
            Stop();
            PlayMethod.Invoke(null, new object[] { clip, sample, false });
        }

        static void Stop() => StopMethod?.Invoke(null, null);
        static bool Playing() => PlayingMethod != null && (bool)PlayingMethod.Invoke(null, null);
    }
}
