using System;
using System.Collections.Generic;
using System.Linq;
using UniVRM10;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.EditorTools
{
    internal sealed partial class PromoPhotoStudioWindow
    {
        GameObject target;
        Vrm10Instance source;
        PromoPhotoSubject subject;
        AnimationClip clip;
        AnimationClip upperBodyClip;
        ExpressionKey? selectedExpression;
        PromoExpressionMix expressionMix;
        List<PromoExpressionPreset> savedPresets;
        string presetName = "Kuri Wink Cover";
        int selectedPresetIndex;
        float normalizedTime;
        float upperBodyTime;
        float upperBodyWeight = 1f;
        bool upperBodyIncludeTorso = true;
        bool playing;
        double lastSampleTime;

        Renderer[] ReplacedRenderers => subject?.ReplacedRenderers ?? Array.Empty<Renderer>();

        void DrawTarget()
        {
            var next = (GameObject)EditorGUILayout.ObjectField("NPC GameObject", target, typeof(GameObject), true);
            if (next != target)
                Run(() => SetTarget(next));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Find Farm Kuri"))
                    Run(() =>
                    {
                        var scene = SceneManager.GetSceneByPath("Assets/Shicheng/Scenes/Shicheng_NPC.unity");
                        var npc = scene.isLoaded ? scene.GetRootGameObjects().FirstOrDefault(root =>
                            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) ==
                            "Assets/Shicheng/Prefabs/NPC.prefab") : null;
                        if (npc == null)
                            throw new InvalidOperationException("Load Farm Scenes, or drag Kuri's NPC from the Hierarchy.");
                        SetTarget(npc);
                    });
                if (GUILayout.Button("Use Scene Selection"))
                    Run(() => SetTarget(Selection.activeGameObject));
            }
            if (source == null)
                return;
            var animator = PromoPhotoSubject.FindAnimator(source);
            if (animator != null)
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField("Source Animator", animator, typeof(Animator), true);
                EditorGUILayout.LabelField("Humanoid Avatar", animator.avatar.name);
            }
        }

        void DrawPose()
        {
            if (subject == null)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Animation Pose", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "The posed NPC is visible in Camera Preview. Edit Mode uses the clip and Avatar with fixed placement. " +
                "Game IK, gaze, physics, story and Play Mode-only scene effects are not evaluated.",
                MessageType.Info);
            var next = (AnimationClip)EditorGUILayout.ObjectField("Humanoid Clip", clip, typeof(AnimationClip), false);
            if (next != clip)
                Run(() => ChangeClip(next));
            if (GUILayout.Button("Browse Farm Humanoid Clips"))
                ShowClips(clip, ChangeClip);

            using (new EditorGUI.DisabledScope(clip == null))
            {
                EditorGUI.BeginChangeCheck();
                float time = EditorGUILayout.Slider("Normalized Time", normalizedTime, 0f, 1f);
                if (EditorGUI.EndChangeCheck())
                    Run(() =>
                    {
                        playing = false;
                        Sample(time);
                    });
                if (clip != null)
                    EditorGUILayout.LabelField($"{normalizedTime * clip.length:0.000} / {clip.length:0.000} s",
                        EditorStyles.miniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(playing ? "Pause Preview" : "Play Preview"))
                    {
                        Run(() =>
                        {
                            if (!playing && normalizedTime >= 1f)
                                Sample(0f);
                            playing = !playing;
                            lastSampleTime = EditorApplication.timeSinceStartup;
                        });
                    }
                    if (GUILayout.Button("Freeze Pose"))
                    {
                        playing = false;
                        RequestPreview();
                    }
                    if (GUILayout.Button("Reset Pose"))
                        Run(() => ChangeClip(null));
                }
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Upper Body Override", EditorStyles.miniBoldLabel);
            var nextUpper = (AnimationClip)EditorGUILayout.ObjectField(
                "Upper Body Clip", upperBodyClip, typeof(AnimationClip), false);
            if (nextUpper != upperBodyClip)
                Run(() => ChangeUpperBodyClip(nextUpper));
            if (GUILayout.Button("Browse Upper Body Clips"))
                ShowClips(upperBodyClip, ChangeUpperBodyClip);

            using (new EditorGUI.DisabledScope(upperBodyClip == null))
            {
                EditorGUI.BeginChangeCheck();
                float nextUpperTime = EditorGUILayout.Slider("Upper Body Time", upperBodyTime, 0f, 1f);
                if (EditorGUI.EndChangeCheck())
                    Run(() =>
                    {
                        playing = false;
                        SampleUpperBody(nextUpperTime);
                    });
                if (upperBodyClip != null)
                    EditorGUILayout.LabelField(
                        $"{upperBodyTime * upperBodyClip.length:0.000} / {upperBodyClip.length:0.000} s",
                        EditorStyles.miniLabel);

                EditorGUI.BeginChangeCheck();
                float nextWeight = EditorGUILayout.Slider("Upper Body Weight", upperBodyWeight, 0f, 1f);
                bool nextTorso = EditorGUILayout.Toggle("Include Torso (Spine/Chest)", upperBodyIncludeTorso);
                if (EditorGUI.EndChangeCheck())
                    Run(() => ChangeUpperBodySettings(nextWeight, nextTorso));

                if (GUILayout.Button("Clear Upper Body"))
                    Run(() => ChangeUpperBodyClip(null));
            }

            EditorGUI.BeginChangeCheck();
            var position = EditorGUILayout.Vector3Field("Preview NPC Position", subject.Placement.position);
            var rotation = EditorGUILayout.Vector3Field("Preview NPC Rotation", subject.Placement.eulerAngles);
            if (EditorGUI.EndChangeCheck())
            {
                subject.Placement.SetPositionAndRotation(position, Quaternion.Euler(rotation));
                RequestPreview();
            }
            if (GUILayout.Button("Reset NPC Placement"))
            {
                subject.Placement.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                RequestPreview();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("VRM Expression", EditorStyles.boldLabel);
            var keys = subject.ExpressionKeys;
            if (keys.Count == 0)
            {
                EditorGUILayout.HelpBox("The selected model has no supported VRM expression keys.", MessageType.Info);
                return;
            }
            var labels = new[] { "Model Default" }.Concat(keys.Select(PromoExpressionMixer.FormatKeyLabel)).ToArray();
            int current = selectedExpression.HasValue ? Array.IndexOf(keys.ToArray(), selectedExpression.Value) + 1 : 0;
            int choice = EditorGUILayout.Popup("Expression", current, labels);
            if (choice != current)
                Run(() => ChangeExpression(choice == 0 ? null : keys[choice - 1]));
            if (GUILayout.Button("Restore Default Expression"))
                Run(ResetAllExpressions);

            DrawExpressionMixer();
        }

        void DrawExpressionMixer()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Facial Expression Mixer", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Wink + Smile"))
                    Run(() => ApplyExpressionMix(PromoExpressionMixer.CreateWinkSmilePreset(
                        subject.EmotionOptions, subject.MouthOptions, subject.LeftEyeOptions, subject.RightEyeOptions)));
                if (GUILayout.Button("Reset All"))
                    Run(ResetAllExpressions);
            }

            var nextMix = expressionMix;
            bool changed = false;

            changed |= DrawChannelControl("Emotion", subject.EmotionOptions, ref nextMix.emotionId, ref nextMix.emotionWeight, 1f);
            changed |= DrawChannelControl("Mouth", subject.MouthOptions, ref nextMix.mouthId, ref nextMix.mouthWeight, 0.85f);
            changed |= DrawEyeControl("Left Eye", subject.LeftEyeOptions, ref nextMix.leftEyeId, ref nextMix.leftEyeWeight);
            changed |= DrawEyeControl("Right Eye", subject.RightEyeOptions, ref nextMix.rightEyeId, ref nextMix.rightEyeWeight);

            if (changed)
                Run(() => ApplyExpressionMix(nextMix));

            string diagnostic = subject.GetMixDiagnostic();
            if (!string.IsNullOrEmpty(diagnostic))
                EditorGUILayout.HelpBox(diagnostic, MessageType.Warning);

            DrawExpressionPresets();
        }

        static bool DrawChannelControl(
            string channelLabel,
            IReadOnlyList<ExpressionChannelOption> options,
            ref string selectedId,
            ref float weight,
            float defaultWeightOnSelect)
        {
            if (options.Count <= 1)
                return false;

            int currentIndex = 0;
            var labels = new string[options.Count];
            for (int i = 0; i < options.Count; i++)
            {
                labels[i] = i == 0 && options[i].Kind == ExpressionChannelKind.None ? "None" : options[i].Label;
                if (!string.IsNullOrEmpty(selectedId) &&
                    string.Equals(options[i].Id, selectedId, StringComparison.Ordinal))
                    currentIndex = i;
            }

            bool changed = false;
            int nextIndex = EditorGUILayout.Popup(channelLabel, currentIndex, labels);
            if (nextIndex != currentIndex)
            {
                selectedId = options[nextIndex].Id ?? string.Empty;
                weight = nextIndex == 0 ? 0f : (weight <= 0f ? defaultWeightOnSelect : weight);
                changed = true;
            }

            using (new EditorGUI.DisabledScope(nextIndex == 0))
            {
                float nextWeight = EditorGUILayout.Slider($"  {channelLabel} Weight", nextIndex == 0 ? 0f : weight, 0f, 1f);
                if (!Mathf.Approximately(nextWeight, weight))
                {
                    weight = nextWeight;
                    changed = true;
                }
            }
            return changed;
        }

        static bool DrawEyeControl(
            string channelLabel,
            IReadOnlyList<ExpressionChannelOption> options,
            ref string selectedId,
            ref float weight)
        {
            if (options.Count == 0)
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.Slider(channelLabel, 0f, 0f, 1f);
                return false;
            }

            int currentIndex = 0;
            var labels = new string[options.Count];
            for (int i = 0; i < options.Count; i++)
            {
                labels[i] = options[i].Label;
                if (!string.IsNullOrEmpty(selectedId) &&
                    string.Equals(options[i].Id, selectedId, StringComparison.Ordinal))
                    currentIndex = i;
            }

            bool changed = false;
            if (string.IsNullOrEmpty(selectedId) || !string.Equals(selectedId, options[currentIndex].Id, StringComparison.Ordinal))
                selectedId = options[currentIndex].Id;

            if (options.Count > 1)
            {
                int nextIndex = EditorGUILayout.Popup(channelLabel, currentIndex, labels);
                if (nextIndex != currentIndex)
                {
                    selectedId = options[nextIndex].Id;
                    changed = true;
                }
                float nextWeight = EditorGUILayout.Slider($"  {channelLabel} Weight", weight, 0f, 1f);
                if (!Mathf.Approximately(nextWeight, weight))
                {
                    weight = nextWeight;
                    changed = true;
                }
            }
            else
            {
                float nextWeight = EditorGUILayout.Slider($"{channelLabel} ({options[0].Label})", weight, 0f, 1f);
                if (!Mathf.Approximately(nextWeight, weight))
                {
                    weight = nextWeight;
                    changed = true;
                }
            }
            return changed;
        }

        void DrawExpressionPresets()
        {
            savedPresets ??= PromoExpressionMixer.LoadPresets();
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Expression Presets", EditorStyles.miniBoldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                presetName = EditorGUILayout.TextField(presetName);
                if (GUILayout.Button("Save Preset", GUILayout.Width(90)))
                {
                    Run(() =>
                    {
                        PromoExpressionMixer.SavePreset(presetName, expressionMix);
                        savedPresets = PromoExpressionMixer.LoadPresets();
                        selectedPresetIndex = Math.Max(0, savedPresets.FindIndex(p =>
                            string.Equals(p.name, presetName.Trim(), StringComparison.OrdinalIgnoreCase)));
                    });
                }
            }

            if (savedPresets.Count == 0)
                return;

            selectedPresetIndex = Mathf.Clamp(selectedPresetIndex, 0, savedPresets.Count - 1);
            var names = savedPresets.Select(p => p.name).ToArray();
            using (new EditorGUILayout.HorizontalScope())
            {
                selectedPresetIndex = EditorGUILayout.Popup(selectedPresetIndex, names);
                if (GUILayout.Button("Load", GUILayout.Width(54)))
                {
                    var preset = savedPresets[selectedPresetIndex];
                    presetName = preset.name;
                    Run(() => ApplyExpressionMix(preset.mix));
                }
                if (GUILayout.Button("Delete", GUILayout.Width(54)))
                {
                    var preset = savedPresets[selectedPresetIndex];
                    Run(() =>
                    {
                        PromoExpressionMixer.DeletePreset(preset.name);
                        savedPresets = PromoExpressionMixer.LoadPresets();
                        selectedPresetIndex = Mathf.Clamp(selectedPresetIndex, 0, Math.Max(0, savedPresets.Count - 1));
                    });
                }
            }
        }

        void SetTarget(GameObject next)
        {
            if (next == target)
                return;
            if (next == null)
            {
                ResetTarget();
                RequestPreview();
                return;
            }
            if (!next.scene.isLoaded || EditorSceneManager.IsPreviewScene(next.scene))
                throw new ArgumentException("Choose an NPC GameObject in a loaded game scene.");
            var candidate = PromoPhotoSubject.FindModel(next);
            var animator = PromoPhotoSubject.FindAnimator(candidate);
            if (animator == null)
                throw new ArgumentException("This NPC has no active VRM model with a valid Humanoid Avatar.");

            EnsureCamera();
            var controller = animator.runtimeAnimatorController;
            var idle = controller == null ? null : controller.animationClips.FirstOrDefault(animation =>
                animation != null && animation.name == "Idle" && animation.humanMotion);
            capture.InvalidateRender();
            BuildSubject(candidate, idle, null, null, PromoExpressionMix.Empty,
                candidate.transform.position, candidate.transform.rotation);
            target = next;
            source = candidate;
        }

        void ChangeClip(AnimationClip next)
        {
            if (next != null)
                PromoPhotoSubject.ValidateClip(next);
            BuildSubject(source, next, upperBodyClip, selectedExpression, expressionMix,
                subject.Placement.position, subject.Placement.rotation, 0f, upperBodyTime, upperBodyWeight,
                upperBodyIncludeTorso);
        }

        void ChangeUpperBodyClip(AnimationClip next)
        {
            if (next != null)
                PromoPhotoSubject.ValidateClip(next);
            if (next == null)
                upperBodyTime = 0f;
            subject.SetUpperBodyClip(next, upperBodyWeight, upperBodyIncludeTorso);
            upperBodyClip = next;
            subject.Sample(normalizedTime, upperBodyTime);
            RequestPreview();
        }

        void ChangeUpperBodySettings(float weight, bool includeTorso)
        {
            upperBodyWeight = Mathf.Clamp01(weight);
            upperBodyIncludeTorso = includeTorso;
            subject.SetUpperBodySettings(upperBodyWeight, upperBodyIncludeTorso);
            RequestPreview();
        }

        void BuildSubject(Vrm10Instance model, AnimationClip nextClip, AnimationClip nextUpperBodyClip,
            ExpressionKey? expression, PromoExpressionMix mix, Vector3 position, Quaternion rotation,
            float sampleTime = 0f, float nextUpperBodyTime = 0f, float nextUpperBodyWeight = 1f,
            bool nextIncludeTorso = true)
        {
            var next = new PromoPhotoSubject(capture.Stage, model);
            try
            {
                next.Placement.SetPositionAndRotation(position, rotation);
                if (expression.HasValue)
                    next.SetExpression(expression);
                else if (!mix.IsEmpty)
                    next.SetExpressionMix(mix);
                if (nextClip != null)
                    next.SetClip(nextClip);
                if (nextUpperBodyClip != null)
                    next.SetUpperBodyClip(nextUpperBodyClip, nextUpperBodyWeight, nextIncludeTorso);
                if (nextClip != null || nextUpperBodyClip != null)
                    next.Sample(sampleTime, nextUpperBodyTime);
            }
            catch
            {
                next.Dispose();
                throw;
            }
            subject?.Dispose();
            subject = next;
            clip = nextClip;
            upperBodyClip = nextUpperBodyClip;
            selectedExpression = expression;
            expressionMix = next.CurrentMix;
            normalizedTime = sampleTime;
            upperBodyTime = nextUpperBodyTime;
            upperBodyWeight = Mathf.Clamp01(nextUpperBodyWeight);
            upperBodyIncludeTorso = nextIncludeTorso;
            playing = false;
            RequestPreview();
        }

        void ShowClips(AnimationClip currentClip, Action<AnimationClip> onSelect)
        {
            var animator = PromoPhotoSubject.FindAnimator(source);
            var controller = animator != null ? animator.runtimeAnimatorController : null;
            var controllerClips = controller != null ? controller.animationClips : Array.Empty<AnimationClip>();
            string[] folders = { "Assets/Shicheng/Animations" };
            var assets = AssetDatabase.FindAssets("t:Model", folders)
                .Concat(AssetDatabase.FindAssets("t:AnimationClip", folders)).Distinct()
                .Select(AssetDatabase.GUIDToAssetPath)
                .SelectMany(path => AssetDatabase.LoadAllAssetRepresentationsAtPath(path)
                    .Append(AssetDatabase.LoadMainAssetAtPath(path))).OfType<AnimationClip>();
            var menu = new GenericMenu();
            foreach (var animation in controllerClips.Concat(assets)
                         .Where(x => x != null && x.humanMotion && !x.legacy && x.length > 0)
                         .Distinct().OrderBy(x => x.name))
            {
                string group = controllerClips.Contains(animation) ? "NPC Controller" : "Farm Animation Assets";
                menu.AddItem(new GUIContent($"{group}/{animation.name}"), animation == currentClip,
                    () => Run(() => onSelect(animation)));
            }
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("No Humanoid clips found"));
            menu.ShowAsContext();
        }

        void ChangeExpression(ExpressionKey? next)
        {
            if (!next.HasValue)
            {
                ResetAllExpressions();
                return;
            }
            subject.SetExpression(next);
            selectedExpression = next;
            expressionMix = subject.CurrentMix;
            if (clip != null || upperBodyClip != null)
                subject.Sample(normalizedTime, upperBodyTime);
            RequestPreview();
        }

        void ApplyExpressionMix(PromoExpressionMix next)
        {
            subject.SetExpressionMix(next);
            selectedExpression = null;
            expressionMix = subject.CurrentMix;
            if (clip != null || upperBodyClip != null)
                subject.Sample(normalizedTime, upperBodyTime);
            RequestPreview();
        }

        void ResetAllExpressions()
        {
            if (subject == null)
                return;
            if (selectedExpression.HasValue || !expressionMix.IsEmpty)
            {
                subject.SetExpressionMix(PromoExpressionMix.Empty);
                selectedExpression = null;
                expressionMix = PromoExpressionMix.Empty;
                if (clip != null || upperBodyClip != null)
                    subject.Sample(normalizedTime, upperBodyTime);
                RequestPreview();
            }
        }

        void Sample(float time)
        {
            subject.Sample(time, upperBodyTime);
            normalizedTime = time;
            RequestPreview();
        }

        void SampleUpperBody(float time)
        {
            subject.Sample(normalizedTime, time);
            upperBodyTime = time;
            RequestPreview();
        }

        void UpdatePose()
        {
            if (subject != null && (source == null || !source.gameObject.activeInHierarchy))
            {
                ResetTarget();
                RequestPreview();
                return;
            }
            if (!playing || clip == null)
                return;
            double now = EditorApplication.timeSinceStartup;
            double elapsed = now - lastSampleTime;
            if (elapsed < 1.0 / 15.0)
                return;
            lastSampleTime = now;
            float time = normalizedTime + (float)(elapsed / clip.length);
            if (time >= 1f)
            {
                time = clip.isLooping ? Mathf.Repeat(time, 1f) : 1f;
                playing = clip.isLooping;
            }
            Run(() => Sample(time), false);
        }

        void ResetTarget()
        {
            try
            {
                subject?.Dispose();
            }
            finally
            {
                subject = null;
                target = null;
                source = null;
                clip = null;
                upperBodyClip = null;
                selectedExpression = null;
                expressionMix = PromoExpressionMix.Empty;
                normalizedTime = 0f;
                upperBodyTime = 0f;
                upperBodyWeight = 1f;
                upperBodyIncludeTorso = true;
                playing = false;
            }
        }
    }
}
