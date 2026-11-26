using System;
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
        ExpressionKey? selectedExpression;
        float normalizedTime;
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
                ShowClips();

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
            var labels = new[] { "Model Default" }.Concat(keys.Select(key => key.Preset == ExpressionPreset.custom
                ? key.Name : ObjectNames.NicifyVariableName(key.Name))).ToArray();
            int current = selectedExpression.HasValue ? Array.IndexOf(keys.ToArray(), selectedExpression.Value) + 1 : 0;
            int choice = EditorGUILayout.Popup("Expression", current, labels);
            if (choice != current)
                Run(() => ChangeExpression(choice == 0 ? null : keys[choice - 1]));
            if (GUILayout.Button("Restore Default Expression"))
                Run(() => ChangeExpression(null));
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
            BuildSubject(candidate, idle, null, candidate.transform.position, candidate.transform.rotation);
            target = next;
            source = candidate;
        }

        void ChangeClip(AnimationClip next)
        {
            if (next != null)
                PromoPhotoSubject.ValidateClip(next);
            BuildSubject(source, next, selectedExpression, subject.Placement.position, subject.Placement.rotation);
        }

        void BuildSubject(Vrm10Instance model, AnimationClip nextClip, ExpressionKey? expression,
            Vector3 position, Quaternion rotation, float sampleTime = 0f)
        {
            var next = new PromoPhotoSubject(capture.Stage, model);
            try
            {
                next.Placement.SetPositionAndRotation(position, rotation);
                next.SetExpression(expression);
                if (nextClip != null)
                {
                    next.SetClip(nextClip);
                    next.Sample(sampleTime);
                }
            }
            catch
            {
                next.Dispose();
                throw;
            }
            subject?.Dispose();
            subject = next;
            clip = nextClip;
            selectedExpression = expression;
            normalizedTime = sampleTime;
            playing = false;
            RequestPreview();
        }

        void ShowClips()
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
                menu.AddItem(new GUIContent($"{group}/{animation.name}"), animation == clip,
                    () => Run(() => ChangeClip(animation)));
            }
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("No Humanoid clips found"));
            menu.ShowAsContext();
        }

        void ChangeExpression(ExpressionKey? next)
        {
            if (!next.HasValue)
            {
                if (selectedExpression.HasValue)
                    BuildSubject(source, clip, null, subject.Placement.position, subject.Placement.rotation, normalizedTime);
                return;
            }
            subject.SetExpression(next);
            selectedExpression = next;
            if (clip != null)
                subject.Sample(normalizedTime);
            RequestPreview();
        }

        void Sample(float time)
        {
            subject.Sample(time);
            normalizedTime = time;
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
                selectedExpression = null;
                normalizedTime = 0f;
                playing = false;
            }
        }
    }
}
