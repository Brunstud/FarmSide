using System;
using System.Collections.Generic;
using System.Linq;
using UniGLTF;
using UniVRM10;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FarmSide.EditorTools
{
    internal sealed class PromoPhotoSubject : IDisposable
    {
        readonly struct BlendShapeTarget
        {
            internal SkinnedMeshRenderer Renderer { get; }
            internal int Index { get; }
            internal float BaselineWeight { get; }

            internal BlendShapeTarget(SkinnedMeshRenderer renderer, int index, float baselineWeight)
            {
                Renderer = renderer;
                Index = index;
                BaselineWeight = baselineWeight;
            }
        }

        readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();
        readonly Dictionary<ExpressionKey, float> vrmWeights = new Dictionary<ExpressionKey, float>(ExpressionKey.Comparer);
        readonly Dictionary<string, List<BlendShapeTarget>> unboundBlendShapes =
            new Dictionary<string, List<BlendShapeTarget>>(StringComparer.Ordinal);
        readonly Dictionary<string, float> overlayWeights = new Dictionary<string, float>(StringComparer.Ordinal);
        readonly HashSet<string> touchedOverlays = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<ExpressionKey, string[]> eyeAffectingBlendShapes =
            new Dictionary<ExpressionKey, string[]>(ExpressionKey.Comparer);

        GameObject holder;
        Vrm10Instance model;
        Vrm10Runtime expressionRuntime;
        PlayableGraph graph;
        AnimationLayerMixerPlayable layerMixer;
        AnimationClipPlayable playable;
        AnimationClip clip;
        AnimationClipPlayable upperBodyPlayable;
        AnimationClip upperBodyClip;
        AvatarMask upperBodyMask;
        float upperBodyWeight = 1f;
        bool upperBodyIncludeTorso = true;
        float lastBaseTime;
        float lastUpperBodyTime;
        PromoExpressionMix currentMix;

        internal Animator Animator { get; private set; }
        internal Renderer[] ReplacedRenderers { get; }
        internal IReadOnlyList<ExpressionKey> ExpressionKeys { get; }
        internal IReadOnlyList<ExpressionChannelOption> EmotionOptions { get; }
        internal IReadOnlyList<ExpressionChannelOption> MouthOptions { get; }
        internal IReadOnlyList<ExpressionChannelOption> LeftEyeOptions { get; }
        internal IReadOnlyList<ExpressionChannelOption> RightEyeOptions { get; }
        internal bool HasMouthOnlySmile => MouthOptions.Any(o => o.Kind == ExpressionChannelKind.BlendShapeOverlay);
        internal PromoExpressionMix CurrentMix => currentMix;
        internal Transform Placement => holder.transform;

        internal static Vrm10Instance FindModel(GameObject target)
        {
            if (target == null)
                return null;
            return target.GetComponentsInChildren<Vrm10Instance>()
                       .FirstOrDefault(x => FindAnimator(x) != null)
                   ?? target.GetComponentInParent<Vrm10Instance>();
        }

        internal static Animator FindAnimator(Vrm10Instance source)
        {
            if (source == null)
                return null;
            var animator = source.GetComponentInChildren<Animator>();
            return animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman
                ? animator : null;
        }

        internal PromoPhotoSubject(Scene stage, Vrm10Instance source)
        {
            if (FindAnimator(source) == null)
                throw new InvalidOperationException("Select an active VRM model with a valid Humanoid Avatar.");
            ReplacedRenderers = source.GetComponentsInChildren<Renderer>(true);
            ExpressionKeys = source.Vrm == null
                ? Array.Empty<ExpressionKey>()
                : source.Vrm.Expression.Clips.Select(item => source.Vrm.Expression.CreateKey(item.Clip))
                    .Where(key => !key.IsLookAt).Distinct().ToArray();

            try
            {
                holder = EditorUtility.CreateGameObjectWithHideFlags("Promo NPC", HideFlags.DontSave);
                SceneManager.MoveGameObjectToScene(holder, stage);
                holder.SetActive(false);
                holder.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                holder.transform.localScale = source.transform.lossyScale;

                // Clone the model alone, under an inactive parent, before enabling animation.
                var clone = Object.Instantiate(source.gameObject, holder.transform, false);
                clone.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                clone.transform.localScale = Vector3.one;
                model = clone.GetComponent<Vrm10Instance>();
                Animator = clone.GetComponentInChildren<Animator>(true);
                foreach (var behaviour in clone.GetComponentsInChildren<Behaviour>(true))
                    if (behaviour != Animator)
                        behaviour.enabled = false;
                model.UpdateType = Vrm10Instance.UpdateTypes.None;
                model.LookAtTarget = null;
                Animator.runtimeAnimatorController = null;
                Animator.applyRootMotion = false;
                Animator.fireEvents = false;
                Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Animator.enabled = true;
                foreach (var renderer in clone.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    renderer.updateWhenOffscreen = true;
                IndexBlendShapes();
                EmotionOptions = PromoExpressionMixer.BuildEmotionOptions(ExpressionKeys);
                MouthOptions = PromoExpressionMixer.BuildMouthOptions(ExpressionKeys, unboundBlendShapes.Keys.ToHashSet());
                LeftEyeOptions = PromoExpressionMixer.BuildLeftEyeOptions(ExpressionKeys, unboundBlendShapes.Keys.ToHashSet());
                RightEyeOptions = PromoExpressionMixer.BuildRightEyeOptions(ExpressionKeys, unboundBlendShapes.Keys.ToHashSet());
                holder.SetActive(true);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        void IndexBlendShapes()
        {
            var boundTargets = new HashSet<(SkinnedMeshRenderer, int)>();
            var blinkTargets = new HashSet<(SkinnedMeshRenderer, int)>();
            if (model.Vrm != null)
            {
                foreach (var item in model.Vrm.Expression.Clips)
                {
                    if (item.Clip == null)
                        continue;
                    var key = model.Vrm.Expression.CreateKey(item.Clip);
                    foreach (var binding in item.Clip.MorphTargetBindings)
                    {
                        var targetTransform = model.transform.Find(binding.RelativePath);
                        var renderer = targetTransform != null ? targetTransform.GetComponent<SkinnedMeshRenderer>() : null;
                        if (renderer == null || renderer.sharedMesh == null ||
                            binding.Index < 0 || binding.Index >= renderer.sharedMesh.blendShapeCount)
                            continue;
                        boundTargets.Add((renderer, binding.Index));
                        if (key.IsBlink)
                            blinkTargets.Add((renderer, binding.Index));
                    }
                }

                foreach (var item in model.Vrm.Expression.Clips)
                {
                    if (item.Clip == null)
                        continue;
                    var key = model.Vrm.Expression.CreateKey(item.Clip);
                    if (!PromoExpressionMixer.IsEmotionKey(key))
                        continue;
                    var affecting = new List<string>();
                    foreach (var binding in item.Clip.MorphTargetBindings)
                    {
                        var targetTransform = model.transform.Find(binding.RelativePath);
                        var renderer = targetTransform != null ? targetTransform.GetComponent<SkinnedMeshRenderer>() : null;
                        if (renderer == null || renderer.sharedMesh == null ||
                            binding.Index < 0 || binding.Index >= renderer.sharedMesh.blendShapeCount)
                            continue;
                        string shapeName = renderer.sharedMesh.GetBlendShapeName(binding.Index);
                        bool touchesEyes = blinkTargets.Contains((renderer, binding.Index)) ||
                                           shapeName.StartsWith("Fcl_ALL_", StringComparison.OrdinalIgnoreCase) ||
                                           shapeName.IndexOf("EYE", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (touchesEyes && !affecting.Contains(shapeName))
                            affecting.Add(shapeName);
                    }
                    if (affecting.Count > 0)
                        eyeAffectingBlendShapes[key] = affecting.ToArray();
                }
            }

            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = renderer.sharedMesh;
                if (mesh == null)
                    continue;
                int count = mesh.blendShapeCount;
                for (int i = 0; i < count; i++)
                {
                    if (boundTargets.Contains((renderer, i)))
                        continue;
                    string shapeName = mesh.GetBlendShapeName(i);
                    if (!unboundBlendShapes.TryGetValue(shapeName, out var list))
                    {
                        list = new List<BlendShapeTarget>();
                        unboundBlendShapes.Add(shapeName, list);
                    }
                    list.Add(new BlendShapeTarget(renderer, i, renderer.GetBlendShapeWeight(i)));
                }
            }
        }

        internal static void ValidateClip(AnimationClip animation)
        {
            if (animation == null || animation.legacy || !animation.humanMotion || animation.length <= 0)
                throw new ArgumentException("Choose an imported Humanoid AnimationClip with a nonzero duration.");
            if (AnimationUtility.GetObjectReferenceCurveBindings(animation).Length != 0)
                throw new ArgumentException("This clip changes object references. Choose a Humanoid pose clip.");
            if (AnimationUtility.GetCurveBindings(animation).Any(binding =>
                    binding.type != typeof(Animator) && binding.type != typeof(Transform) &&
                    (binding.type != typeof(SkinnedMeshRenderer) ||
                     !binding.propertyName.StartsWith("blendShape.", StringComparison.Ordinal))))
                throw new ArgumentException("This clip animates properties outside the Humanoid pose or blend shapes.");
        }

        internal void SetClip(AnimationClip animation)
        {
            if (animation != null)
                ValidateClip(animation);
            clip = animation;
            RebuildGraph();
        }

        internal void SetUpperBodyClip(AnimationClip animation, float weight = 1f, bool includeTorso = true)
        {
            if (animation != null)
                ValidateClip(animation);
            upperBodyClip = animation;
            upperBodyWeight = Mathf.Clamp01(weight);
            upperBodyIncludeTorso = includeTorso;
            RebuildGraph();
        }

        internal void SetUpperBodySettings(float weight, bool includeTorso)
        {
            upperBodyWeight = Mathf.Clamp01(weight);
            upperBodyIncludeTorso = includeTorso;
            if (upperBodyMask != null)
                ConfigureUpperBodyMask(upperBodyMask, upperBodyIncludeTorso);
            if (layerMixer.IsValid() && upperBodyPlayable.IsValid())
            {
                if (upperBodyMask != null)
                    layerMixer.SetLayerMaskFromAvatarMask(1, upperBodyMask);
                layerMixer.SetInputWeight(1, upperBodyWeight);
            }
            Sample(lastBaseTime, lastUpperBodyTime);
        }

        internal void Sample(float normalizedTime) => Sample(normalizedTime, lastUpperBodyTime);

        internal void Sample(float baseNormalizedTime, float upperBodyNormalizedTime)
        {
            lastBaseTime = Mathf.Clamp01(baseNormalizedTime);
            lastUpperBodyTime = Mathf.Clamp01(upperBodyNormalizedTime);
            if (graph.IsValid())
            {
                if (clip != null && playable.IsValid())
                    playable.SetTime(ComputeLoopSafeTime(clip, lastBaseTime));
                if (upperBodyClip != null && upperBodyPlayable.IsValid())
                    upperBodyPlayable.SetTime(ComputeLoopSafeTime(upperBodyClip, lastUpperBodyTime));
                graph.Evaluate(0f);
            }
            ApplyExpressions();
        }

        void RebuildGraph()
        {
            if (graph.IsValid())
                graph.Destroy();
            layerMixer = default;
            playable = default;
            upperBodyPlayable = default;

            if (clip == null && upperBodyClip == null)
            {
                ApplyExpressions();
                return;
            }

            graph = PlayableGraph.Create("Promo Photo Studio Pose");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            layerMixer = AnimationLayerMixerPlayable.Create(graph, 2);

            if (clip != null)
            {
                playable = CreatePosePlayable(graph, clip);
                graph.Connect(playable, 0, layerMixer, 0);
                layerMixer.SetInputWeight(0, 1f);
            }
            else
            {
                layerMixer.SetInputWeight(0, 0f);
            }

            if (upperBodyClip != null)
            {
                if (upperBodyMask == null)
                    upperBodyMask = new AvatarMask { hideFlags = HideFlags.HideAndDontSave };
                ConfigureUpperBodyMask(upperBodyMask, upperBodyIncludeTorso);
                upperBodyPlayable = CreatePosePlayable(graph, upperBodyClip);
                graph.Connect(upperBodyPlayable, 0, layerMixer, 1);
                layerMixer.SetLayerMaskFromAvatarMask(1, upperBodyMask);
                layerMixer.SetLayerAdditive(1, false);
                layerMixer.SetInputWeight(1, upperBodyWeight);
            }
            else
            {
                layerMixer.SetInputWeight(1, 0f);
            }

            var output = AnimationPlayableOutput.Create(graph, "Preview Avatar", Animator);
            output.SetSourcePlayable(layerMixer);
            graph.Play();
        }

        static AnimationClipPlayable CreatePosePlayable(PlayableGraph targetGraph, AnimationClip animation)
        {
            var clipPlayable = AnimationClipPlayable.Create(targetGraph, animation);
            clipPlayable.SetApplyFootIK(false);
            clipPlayable.SetApplyPlayableIK(false);
            clipPlayable.SetSpeed(0);
            return clipPlayable;
        }

        static double ComputeLoopSafeTime(AnimationClip animation, float normalizedTime)
        {
            double time = Mathf.Clamp01(normalizedTime) * (double)animation.length;
            if (animation.isLooping && time == animation.length)
                time -= Math.Min(animation.length * 0.5, Math.Max(0.00001, animation.length * 0.0000002));
            return time;
        }

        static void ConfigureUpperBodyMask(AvatarMask mask, bool includeTorso)
        {
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, includeTorso);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, true);
        }

        internal void SetExpression(ExpressionKey? key)
        {
            if (key.HasValue && !ExpressionKeys.Contains(key.Value))
                throw new ArgumentException("This model does not contain the selected VRM expression.");
            if (!key.HasValue)
            {
                SetExpressionMix(PromoExpressionMix.Empty);
                return;
            }
            vrmWeights.Clear();
            overlayWeights.Clear();
            vrmWeights[key.Value] = 1f;
            currentMix = PromoExpressionMixer.CreateSingleExpressionMix(key.Value, LeftEyeOptions, RightEyeOptions);
            ApplyExpressions();
        }

        internal void SetExpressionWeights(IEnumerable<KeyValuePair<ExpressionKey, float>> weights)
        {
            vrmWeights.Clear();
            overlayWeights.Clear();
            currentMix = PromoExpressionMix.Empty;
            if (weights != null)
            {
                foreach (var pair in weights)
                {
                    if (!ExpressionKeys.Contains(pair.Key))
                        throw new ArgumentException($"This model does not contain VRM expression '{pair.Key.Name}'.");
                    float clamped = Mathf.Clamp01(pair.Value);
                    if (clamped > 0f)
                        vrmWeights[pair.Key] = clamped;
                }
            }
            ApplyExpressions();
        }

        internal void SetExpressionMix(PromoExpressionMix mix)
        {
            mix = mix.Clamped();
            currentMix = mix;
            vrmWeights.Clear();
            overlayWeights.Clear();

            AccumulateOption(EmotionOptions, mix.emotionId, mix.emotionWeight);
            AccumulateOption(MouthOptions, mix.mouthId, mix.mouthWeight);
            AccumulateOption(LeftEyeOptions, mix.leftEyeId, mix.leftEyeWeight);
            AccumulateOption(RightEyeOptions, mix.rightEyeId, mix.rightEyeWeight);

            ApplyExpressions();
        }

        internal string GetMixDiagnostic()
        {
            var messages = new List<string>();
            bool hasEyeWeight = currentMix.leftEyeWeight > 0f || currentMix.rightEyeWeight > 0f;
            bool hasMouthVrmWeight = currentMix.mouthWeight > 0f &&
                                     !string.IsNullOrEmpty(currentMix.mouthId) &&
                                     currentMix.mouthId.StartsWith(PromoExpressionMixer.VrmPrefix, StringComparison.Ordinal);

            if (expressionRuntime != null)
            {
                float blinkOverride = expressionRuntime.Expression.BlinkOverrideRate;
                if (hasEyeWeight && blinkOverride > 0.001f)
                    messages.Add($"Active VRM expression overrides Blink by {blinkOverride:P0} (UniVRM overrideBlink rule).");

                float mouthOverride = expressionRuntime.Expression.MouthOverrideRate;
                if (hasMouthVrmWeight && mouthOverride > 0.001f)
                    messages.Add($"Active VRM expression overrides Mouth by {mouthOverride:P0} (UniVRM overrideMouth rule).");
            }

            if (hasEyeWeight && currentMix.emotionWeight > 0f &&
                TryFindOption(EmotionOptions, currentMix.emotionId, out var emotionOption) &&
                emotionOption.Kind == ExpressionChannelKind.VrmExpression &&
                eyeAffectingBlendShapes.TryGetValue(emotionOption.Key, out var shapes))
            {
                string joined = string.Join(", ", shapes);
                string advice = HasMouthOnlySmile
                    ? "For a clean single-eye wink + smile, set Emotion to None and pick a Mouth-Only Smile in Mouth (or click Wink + Smile)."
                    : "This model has no separate mouth-only smile BlendShape; full-face Emotion will also deform the eyes.";
                messages.Add($"Emotion '{emotionOption.Label}' binds full-face BlendShape ({joined}), which also moves both eyes. {advice}");
            }

            return messages.Count == 0 ? null : string.Join("\n", messages);
        }

        internal float GetActualVrmWeight(ExpressionKey key)
        {
            if (expressionRuntime == null)
                return 0f;
            return expressionRuntime.Expression.ActualWeights.TryGetValue(key, out float weight) ? weight : 0f;
        }

        internal float GetBlendShapeWeight(string blendShapeName)
        {
            if (unboundBlendShapes.TryGetValue(blendShapeName, out var targets) && targets.Count > 0 && targets[0].Renderer != null)
                return targets[0].Renderer.GetBlendShapeWeight(targets[0].Index);
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = renderer.sharedMesh;
                if (mesh == null)
                    continue;
                int index = mesh.GetBlendShapeIndex(blendShapeName);
                if (index >= 0)
                    return renderer.GetBlendShapeWeight(index);
            }
            return -1f;
        }

        void AccumulateOption(IReadOnlyList<ExpressionChannelOption> options, string optionId, float weight)
        {
            if (weight <= 0f || string.IsNullOrEmpty(optionId))
                return;
            if (!TryFindOption(options, optionId, out var option))
                return;

            if (option.Kind == ExpressionChannelKind.VrmExpression)
            {
                vrmWeights.TryGetValue(option.Key, out float existing);
                vrmWeights[option.Key] = Mathf.Clamp01(Mathf.Max(existing, weight));
            }
            else if (option.Kind == ExpressionChannelKind.BlendShapeOverlay && !string.IsNullOrEmpty(option.BlendShapeName))
            {
                overlayWeights.TryGetValue(option.BlendShapeName, out float existing);
                overlayWeights[option.BlendShapeName] = Mathf.Clamp01(Mathf.Max(existing, weight));
            }
        }

        static bool TryFindOption(
            IReadOnlyList<ExpressionChannelOption> options, string optionId, out ExpressionChannelOption found)
        {
            for (int i = 0; i < options.Count; i++)
            {
                if (string.Equals(options[i].Id, optionId, StringComparison.Ordinal))
                {
                    found = options[i];
                    return true;
                }
            }
            found = default;
            return false;
        }

        void ApplyExpressions()
        {
            if (vrmWeights.Count > 0 || expressionRuntime != null)
            {
                expressionRuntime ??= CreateExpressionRuntime();
                foreach (var key in ExpressionKeys)
                {
                    vrmWeights.TryGetValue(key, out float weight);
                    expressionRuntime.Expression.SetWeight(key, weight);
                }
                expressionRuntime.Process();
            }

            // Reset previously touched unbound BlendShape overlays back to their baseline weight,
            // then apply active overlays on the preview clone only.
            foreach (var shapeName in touchedOverlays)
            {
                if (!overlayWeights.ContainsKey(shapeName) && unboundBlendShapes.TryGetValue(shapeName, out var targets))
                {
                    foreach (var target in targets)
                    {
                        if (target.Renderer != null)
                            target.Renderer.SetBlendShapeWeight(target.Index, target.BaselineWeight);
                    }
                }
            }
            touchedOverlays.Clear();

            foreach (var pair in overlayWeights)
            {
                if (!unboundBlendShapes.TryGetValue(pair.Key, out var targets))
                    continue;
                touchedOverlays.Add(pair.Key);
                foreach (var target in targets)
                {
                    if (target.Renderer != null)
                        target.Renderer.SetBlendShapeWeight(target.Index, Mathf.Clamp(target.BaselineWeight + pair.Value * 100f, 0f, 100f));
                }
            }
        }

        Vrm10Runtime CreateExpressionRuntime()
        {
            if (model.GetComponent<RuntimeGltfInstance>() != null)
                throw new InvalidOperationException("Expression preview requires an Editor-imported VRM asset.");
            var initialPose = RuntimeGltfInstance.SafeGetInitialPose(model.transform);
            foreach (var constraint in model.GetComponentsInChildren<IVrm10Constraint>())
            {
                if (constraint.ConstraintSource != null &&
                    (!initialPose.ContainsKey(constraint.ConstraintSource) || constraint.ConstraintTarget == null ||
                     !initialPose.ContainsKey(constraint.ConstraintTarget)))
                    throw new InvalidOperationException("This model has a VRM constraint outside the preview model.");
            }
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var original = slots[i];
                    if (original == null)
                        continue;
                    if (!materials.TryGetValue(original, out var copy))
                    {
                        copy = new Material(original) { name = original.name, hideFlags = HideFlags.HideAndDontSave };
                        materials.Add(original, copy);
                    }
                    slots[i] = copy;
                }
                renderer.sharedMaterials = slots;
            }
            // Use UniVRM's merger and a no-op spring backend. The renderer materials are owned by this preview.
            return new Vrm10Runtime(model, false, new Vrm10NopSpringboneRuntime(), initialPose, false);
        }

        public void Dispose()
        {
            try
            {
                if (graph.IsValid())
                    graph.Destroy();
                expressionRuntime?.Dispose();
            }
            finally
            {
                expressionRuntime = null;
                if (holder != null)
                    Object.DestroyImmediate(holder);
                holder = null;
                if (upperBodyMask != null)
                    Object.DestroyImmediate(upperBodyMask);
                upperBodyMask = null;
                foreach (var material in materials.Values)
                    Object.DestroyImmediate(material);
                materials.Clear();
            }
        }
    }
}
