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
        readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();
        GameObject holder;
        Vrm10Instance model;
        Vrm10Runtime expressionRuntime;
        PlayableGraph graph;
        AnimationClipPlayable playable;
        AnimationClip clip;
        ExpressionKey? expression;

        internal Animator Animator { get; private set; }
        internal Renderer[] ReplacedRenderers { get; }
        internal IReadOnlyList<ExpressionKey> ExpressionKeys { get; }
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
                holder.SetActive(true);
            }
            catch
            {
                Dispose();
                throw;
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
            ValidateClip(animation);
            if (graph.IsValid())
                graph.Destroy();
            graph = PlayableGraph.Create("Promo Photo Studio Pose");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            playable = AnimationClipPlayable.Create(graph, animation);
            playable.SetApplyFootIK(false);
            playable.SetApplyPlayableIK(false);
            playable.SetSpeed(0);
            var output = AnimationPlayableOutput.Create(graph, "Preview Avatar", Animator);
            output.SetSourcePlayable(playable);
            graph.Play();
            clip = animation;
        }

        internal void Sample(float normalizedTime)
        {
            double time = Mathf.Clamp01(normalizedTime) * (double)clip.length;
            if (clip.isLooping && time == clip.length)
                time -= Math.Min(clip.length * 0.5, Math.Max(0.00001, clip.length * 0.0000002));
            playable.SetTime(time);
            graph.Evaluate(0f);
            expressionRuntime?.Process();
        }

        internal void SetExpression(ExpressionKey? key)
        {
            if (key.HasValue && !ExpressionKeys.Contains(key.Value))
                throw new ArgumentException("This model does not contain the selected VRM expression.");
            if (expressionRuntime == null && !key.HasValue)
                return;
            expressionRuntime ??= CreateExpressionRuntime();

            if (expression.HasValue)
                expressionRuntime.Expression.SetWeight(expression.Value, 0f);
            expression = key;
            if (expression.HasValue)
                expressionRuntime.Expression.SetWeight(expression.Value, 1f);
            expressionRuntime.Process();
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
                foreach (var material in materials.Values)
                    Object.DestroyImmediate(material);
                materials.Clear();
            }
        }
    }
}
