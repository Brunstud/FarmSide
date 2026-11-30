using System;
using System.Collections.Generic;
using System.Linq;
using UniVRM10;
using UnityEditor;
using UnityEngine;

namespace FarmSide.EditorTools
{
    internal enum ExpressionChannelKind
    {
        None,
        VrmExpression,
        BlendShapeOverlay
    }

    internal readonly struct ExpressionChannelOption
    {
        internal string Id { get; }
        internal string Label { get; }
        internal ExpressionChannelKind Kind { get; }
        internal ExpressionKey Key { get; }
        internal string BlendShapeName { get; }

        internal ExpressionChannelOption(string id, string label, ExpressionKey key)
        {
            Id = id;
            Label = label;
            Kind = ExpressionChannelKind.VrmExpression;
            Key = key;
            BlendShapeName = null;
        }

        internal ExpressionChannelOption(string id, string label, string blendShapeName)
        {
            Id = id;
            Label = label;
            Kind = ExpressionChannelKind.BlendShapeOverlay;
            Key = default;
            BlendShapeName = blendShapeName;
        }

        internal static ExpressionChannelOption None { get; } = new ExpressionChannelOption();
    }

    [Serializable]
    internal struct PromoExpressionMix : IEquatable<PromoExpressionMix>
    {
        public string emotionId;
        public float emotionWeight;
        public string mouthId;
        public float mouthWeight;
        public string leftEyeId;
        public float leftEyeWeight;
        public string rightEyeId;
        public float rightEyeWeight;

        internal bool IsEmpty =>
            (string.IsNullOrEmpty(emotionId) || emotionWeight <= 0f) &&
            (string.IsNullOrEmpty(mouthId) || mouthWeight <= 0f) &&
            (string.IsNullOrEmpty(leftEyeId) || leftEyeWeight <= 0f) &&
            (string.IsNullOrEmpty(rightEyeId) || rightEyeWeight <= 0f);

        internal static PromoExpressionMix Empty => default;

        internal PromoExpressionMix Clamped() => new PromoExpressionMix
        {
            emotionId = emotionId ?? string.Empty,
            emotionWeight = Mathf.Clamp01(emotionWeight),
            mouthId = mouthId ?? string.Empty,
            mouthWeight = Mathf.Clamp01(mouthWeight),
            leftEyeId = leftEyeId ?? string.Empty,
            leftEyeWeight = Mathf.Clamp01(leftEyeWeight),
            rightEyeId = rightEyeId ?? string.Empty,
            rightEyeWeight = Mathf.Clamp01(rightEyeWeight)
        };

        public bool Equals(PromoExpressionMix other) =>
            string.Equals(emotionId ?? string.Empty, other.emotionId ?? string.Empty, StringComparison.Ordinal) &&
            Mathf.Approximately(emotionWeight, other.emotionWeight) &&
            string.Equals(mouthId ?? string.Empty, other.mouthId ?? string.Empty, StringComparison.Ordinal) &&
            Mathf.Approximately(mouthWeight, other.mouthWeight) &&
            string.Equals(leftEyeId ?? string.Empty, other.leftEyeId ?? string.Empty, StringComparison.Ordinal) &&
            Mathf.Approximately(leftEyeWeight, other.leftEyeWeight) &&
            string.Equals(rightEyeId ?? string.Empty, other.rightEyeId ?? string.Empty, StringComparison.Ordinal) &&
            Mathf.Approximately(rightEyeWeight, other.rightEyeWeight);

        public override bool Equals(object obj) => obj is PromoExpressionMix other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(
            emotionId ?? string.Empty, emotionWeight,
            mouthId ?? string.Empty, mouthWeight,
            leftEyeId ?? string.Empty, leftEyeWeight,
            rightEyeId ?? string.Empty, rightEyeWeight);
    }

    [Serializable]
    internal sealed class PromoExpressionPreset
    {
        public string name;
        public PromoExpressionMix mix;
    }

    internal static class PromoExpressionMixer
    {
        internal const string VrmPrefix = "vrm:";
        internal const string BlendShapePrefix = "bs:";

        // Mouth-only smile BlendShapes common on VRoid Studio VRM 1.0 models (do not deform eyes).
        static readonly (string BlendShape, string Label)[] MouthOnlySmileCandidates =
        {
            ("Fcl_MTH_Joy", "Smile (Mouth Only · Joy)"),
            ("Fcl_MTH_Fun", "Gentle Smile (Mouth Only · Fun)"),
            ("Fcl_MTH_Up", "Smile Corners (Mouth Only · Up)")
        };

        static readonly (string BlendShape, string Label)[] LeftEyeOverlayCandidates =
        {
            ("Fcl_EYE_Joy_L", "Smile Wink Left (Joy_L)")
        };

        static readonly (string BlendShape, string Label)[] RightEyeOverlayCandidates =
        {
            ("Fcl_EYE_Joy_R", "Smile Wink Right (Joy_R)")
        };

        [Serializable]
        sealed class PresetCollection
        {
            public List<PromoExpressionPreset> presets = new List<PromoExpressionPreset>();
        }

        internal static string VrmOptionId(ExpressionKey key) =>
            key.Preset == ExpressionPreset.custom
                ? $"{VrmPrefix}custom:{key.Name}"
                : $"{VrmPrefix}{key.Preset}";

        internal static string BlendShapeOptionId(string blendShapeName) => $"{BlendShapePrefix}{blendShapeName}";

        internal static string FormatKeyLabel(ExpressionKey key) =>
            key.Preset == ExpressionPreset.custom
                ? key.Name
                : ObjectNames.NicifyVariableName(key.Name);

        internal static bool IsEmotionKey(ExpressionKey key) => !key.IsBlink && !key.IsMouth && !key.IsLookAt;

        internal static ExpressionChannelOption[] BuildEmotionOptions(IReadOnlyList<ExpressionKey> keys)
        {
            var list = new List<ExpressionChannelOption> { ExpressionChannelOption.None };
            foreach (var key in keys)
            {
                if (IsEmotionKey(key))
                    list.Add(new ExpressionChannelOption(VrmOptionId(key), FormatKeyLabel(key), key));
            }
            return list.ToArray();
        }

        internal static ExpressionChannelOption[] BuildMouthOptions(
            IReadOnlyList<ExpressionKey> keys, ISet<string> availableUnboundBlendShapes)
        {
            var list = new List<ExpressionChannelOption> { ExpressionChannelOption.None };
            foreach (var (blendShape, label) in MouthOnlySmileCandidates)
            {
                if (availableUnboundBlendShapes.Contains(blendShape))
                    list.Add(new ExpressionChannelOption(BlendShapeOptionId(blendShape), label, blendShape));
            }
            foreach (var key in keys)
            {
                if (key.IsMouth)
                    list.Add(new ExpressionChannelOption(VrmOptionId(key), FormatKeyLabel(key), key));
            }
            return list.ToArray();
        }

        internal static ExpressionChannelOption[] BuildLeftEyeOptions(
            IReadOnlyList<ExpressionKey> keys, ISet<string> availableUnboundBlendShapes)
        {
            var list = new List<ExpressionChannelOption>();
            if (keys.Contains(ExpressionKey.BlinkLeft))
                list.Add(new ExpressionChannelOption(VrmOptionId(ExpressionKey.BlinkLeft), "Blink Left", ExpressionKey.BlinkLeft));
            foreach (var (blendShape, label) in LeftEyeOverlayCandidates)
            {
                if (availableUnboundBlendShapes.Contains(blendShape))
                    list.Add(new ExpressionChannelOption(BlendShapeOptionId(blendShape), label, blendShape));
            }
            if (list.Count == 0 && keys.Contains(ExpressionKey.Blink))
                list.Add(new ExpressionChannelOption(VrmOptionId(ExpressionKey.Blink), "Blink (Both)", ExpressionKey.Blink));
            return list.ToArray();
        }

        internal static ExpressionChannelOption[] BuildRightEyeOptions(
            IReadOnlyList<ExpressionKey> keys, ISet<string> availableUnboundBlendShapes)
        {
            var list = new List<ExpressionChannelOption>();
            if (keys.Contains(ExpressionKey.BlinkRight))
                list.Add(new ExpressionChannelOption(VrmOptionId(ExpressionKey.BlinkRight), "Blink Right", ExpressionKey.BlinkRight));
            foreach (var (blendShape, label) in RightEyeOverlayCandidates)
            {
                if (availableUnboundBlendShapes.Contains(blendShape))
                    list.Add(new ExpressionChannelOption(BlendShapeOptionId(blendShape), label, blendShape));
            }
            if (list.Count == 0 && keys.Contains(ExpressionKey.Blink))
                list.Add(new ExpressionChannelOption(VrmOptionId(ExpressionKey.Blink), "Blink (Both)", ExpressionKey.Blink));
            return list.ToArray();
        }

        internal static PromoExpressionMix CreateWinkSmilePreset(
            IReadOnlyList<ExpressionChannelOption> emotionOptions,
            IReadOnlyList<ExpressionChannelOption> mouthOptions,
            IReadOnlyList<ExpressionChannelOption> leftEyeOptions,
            IReadOnlyList<ExpressionChannelOption> rightEyeOptions)
        {
            var mix = new PromoExpressionMix
            {
                leftEyeId = leftEyeOptions.Count > 0 ? leftEyeOptions[0].Id : string.Empty,
                leftEyeWeight = leftEyeOptions.Count > 0 ? 1f : 0f,
                rightEyeId = rightEyeOptions.Count > 0 ? rightEyeOptions[0].Id : string.Empty,
                rightEyeWeight = 0f
            };

            // Prefer a dedicated Mouth-Only Smile BlendShape so eyes are never closed by a full-face Happy morph.
            var mouthOnlySmile = mouthOptions.FirstOrDefault(o => o.Kind == ExpressionChannelKind.BlendShapeOverlay);
            if (!string.IsNullOrEmpty(mouthOnlySmile.Id))
            {
                mix.mouthId = mouthOnlySmile.Id;
                mix.mouthWeight = 0.85f;
            }
            else
            {
                var happy = emotionOptions.FirstOrDefault(o =>
                    o.Kind == ExpressionChannelKind.VrmExpression && o.Key.Equals(ExpressionKey.Happy));
                if (!string.IsNullOrEmpty(happy.Id))
                {
                    mix.emotionId = happy.Id;
                    mix.emotionWeight = 0.8f;
                }
            }
            return mix;
        }

        internal static PromoExpressionMix CreateSingleExpressionMix(
            ExpressionKey key,
            IReadOnlyList<ExpressionChannelOption> leftEyeOptions,
            IReadOnlyList<ExpressionChannelOption> rightEyeOptions)
        {
            string id = VrmOptionId(key);
            var mix = new PromoExpressionMix
            {
                leftEyeId = leftEyeOptions.Count > 0 ? leftEyeOptions[0].Id : string.Empty,
                rightEyeId = rightEyeOptions.Count > 0 ? rightEyeOptions[0].Id : string.Empty
            };

            if (key.Equals(ExpressionKey.BlinkLeft))
            {
                mix.leftEyeId = id;
                mix.leftEyeWeight = 1f;
            }
            else if (key.Equals(ExpressionKey.BlinkRight))
            {
                mix.rightEyeId = id;
                mix.rightEyeWeight = 1f;
            }
            else if (key.Equals(ExpressionKey.Blink))
            {
                if (leftEyeOptions.Any(o => o.Key.Equals(ExpressionKey.BlinkLeft)) &&
                    rightEyeOptions.Any(o => o.Key.Equals(ExpressionKey.BlinkRight)))
                {
                    mix.leftEyeId = VrmOptionId(ExpressionKey.BlinkLeft);
                    mix.leftEyeWeight = 1f;
                    mix.rightEyeId = VrmOptionId(ExpressionKey.BlinkRight);
                    mix.rightEyeWeight = 1f;
                }
                else
                {
                    mix.leftEyeId = id;
                    mix.leftEyeWeight = 1f;
                }
            }
            else if (key.IsMouth)
            {
                mix.mouthId = id;
                mix.mouthWeight = 1f;
            }
            else
            {
                mix.emotionId = id;
                mix.emotionWeight = 1f;
            }

            return mix;
        }

        internal static string DefaultPrefsKey => $"FarmSide.PromoPhotoStudio.ExpressionPresets.{Application.dataPath}";

        internal static List<PromoExpressionPreset> LoadPresets(string prefsKey = null)
        {
            string json = EditorPrefs.GetString(prefsKey ?? DefaultPrefsKey, string.Empty);
            if (string.IsNullOrEmpty(json))
                return new List<PromoExpressionPreset>();
            try
            {
                var parsed = JsonUtility.FromJson<PresetCollection>(json);
                return parsed?.presets ?? new List<PromoExpressionPreset>();
            }
            catch
            {
                return new List<PromoExpressionPreset>();
            }
        }

        internal static void SavePreset(string name, PromoExpressionMix mix, string prefsKey = null)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("Enter a name for the expression preset.");
            var list = LoadPresets(prefsKey);
            var clamped = mix.Clamped();
            int existing = list.FindIndex(p => string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
                list[existing].mix = clamped;
            else
                list.Add(new PromoExpressionPreset { name = name, mix = clamped });
            WritePresets(list, prefsKey);
        }

        internal static bool DeletePreset(string name, string prefsKey = null)
        {
            var list = LoadPresets(prefsKey);
            int removed = list.RemoveAll(p => string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase));
            if (removed > 0)
                WritePresets(list, prefsKey);
            return removed > 0;
        }

        static void WritePresets(List<PromoExpressionPreset> presets, string prefsKey)
        {
            string json = JsonUtility.ToJson(new PresetCollection { presets = presets });
            EditorPrefs.SetString(prefsKey ?? DefaultPrefsKey, json);
        }
    }
}
