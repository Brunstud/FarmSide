#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Finale.EditorTools
{
    internal static class FinaleHiddenClues
    {
        const string ShaderName = "FarmSide/Finale/Hidden Writing";
        const string ShaderPath = FinaleMenus.FinaleFolder + "/Shaders/FinaleHiddenWriting.shader";
        const string PrefabFolder = FinaleMenus.FinaleFolder + "/Prefabs";
        const string PrefabPath = PrefabFolder + "/UVNote.prefab";
        public const string GroupName = "HiddenClues";
        public const string FloorName = "InvisibleWriting";

        public static bool BuildAssets(FinaleConfig cfg, out GameObject notePrefab, out Material floorMaterial)
        {
            notePrefab = null;
            floorMaterial = null;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null || shader.name != ShaderName || !shader.isSupported)
            {
                Debug.LogError("[Finale] Hidden Writing shader is missing or unsupported. Check its import errors.");
                return false;
            }
            var font = FinaleText.Font(cfg);
            if (font == null || font.atlasTexture == null || font.material == null || !font.material.HasProperty("_GradientScale"))
            {
                Debug.LogError("[Finale] Hidden clues need a TMP SDF font. Assign one in FinaleConfig.textFont.");
                return false;
            }

            var missing = new HashSet<char>();
            foreach (string line in cfg.uvNotes.Select(n => n.text).Concat(cfg.characterNames)
                         .Concat(new[] { cfg.messageFormat, cfg.floorWritingText }))
                foreach (char character in line ?? "")
                    if (!char.IsControl(character) && !font.HasCharacter(character)) missing.Add(character);
            if (missing.Count > 0)
            {
                Debug.LogError($"[Finale] TMP font '{font.name}' needs these glyphs in its own SDF atlas: {string.Join(", ", missing)}.");
                return false;
            }

            var uvMaterial = FinaleMenus.GetMaterial("Finale_UVInk", ShaderName, m =>
            {
                SetupAtlas(m, font);
                m.SetFloat("_ClueMode", 0f);
                m.SetColor("_InkColor", cfg.uvInkColor);
            });
            floorMaterial = FinaleMenus.GetMaterial("Finale_FloorWriting", ShaderName, m =>
            {
                SetupAtlas(m, font);
                m.SetFloat("_ClueMode", 1f);
                m.SetColor("_GrooveColor", cfg.floorWritingGroove);
                m.SetColor("_LipColor", cfg.floorWritingLip);
                m.SetFloat("_FloorOpacity", cfg.floorWritingOpacity);
                m.SetFloat("_LipTexels", cfg.floorWritingLipTexels);
                var direction = Quaternion.Inverse(Quaternion.Euler(cfg.floorWritingEuler)) * cfg.floorWritingViewDirection.normalized;
                m.SetVector("_FloorDirectionOS", direction);
                float outer = Mathf.Max(cfg.floorWritingFadeStartDegrees + 0.1f, cfg.floorWritingFadeEndDegrees);
                m.SetVector("_FloorAngle", new Vector4(Mathf.Cos(outer * Mathf.Deg2Rad),
                    Mathf.Cos(cfg.floorWritingFadeStartDegrees * Mathf.Deg2Rad), 0f, 0f));
            });

            FinaleMenus.EnsureFolder(PrefabFolder);
            var root = new GameObject("UVNote");
            try
            {
                var note = root.AddComponent<UVNote>();
                var first = cfg.uvNotes[0];
                note.text = first.text;
                note.signerIndex = first.signerIndex;
                note.label = FinaleText.Create(root.transform, "Ink", cfg, note.text, cfg.uvNoteFontSize, Color.white,
                    false, TextAlignmentOptions.Center, new Vector2(first.width, cfg.uvNoteTextHeight));
                note.label.extraPadding = true;
                note.label.richText = false;
                note.label.textWrappingMode = TextWrappingModes.Normal;
                note.label.fontSharedMaterial = uvMaterial;
                notePrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            if (notePrefab == null) Debug.LogError("[Finale] Could not save the UVNote prefab.");
            return notePrefab != null;
        }

        static void SetupAtlas(Material material, TMP_FontAsset font)
        {
            material.SetTexture("_MainTex", font.atlasTexture);
            foreach (string property in new[] { "_GradientScale", "_TextureWidth", "_TextureHeight", "_WeightNormal", "_WeightBold" })
                if (font.material.HasProperty(property)) material.SetFloat(property, font.material.GetFloat(property));
            material.renderQueue = -1;
        }

        public static UVNote[] Place(Transform parent, FinaleConfig cfg, GameObject prefab, Material floorMaterial)
        {
            var group = new GameObject(GroupName).transform;
            group.SetParent(parent, false);
            var notes = new UVNote[cfg.uvNotes.Count];
            for (int i = 0; i < notes.Length; i++)
            {
                var placement = cfg.uvNotes[i];
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                instance.name = "UVNote_" + i;
                instance.transform.SetLocalPositionAndRotation(placement.position, Quaternion.Euler(placement.euler));
                var note = instance.GetComponent<UVNote>();
                note.signerIndex = placement.signerIndex;
                note.text = placement.text;
                note.label.text = placement.text;
                note.label.rectTransform.sizeDelta = new Vector2(placement.width, cfg.uvNoteTextHeight);
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(note);
                PrefabUtility.RecordPrefabInstancePropertyModifications(note.label);
                PrefabUtility.RecordPrefabInstancePropertyModifications(note.label.rectTransform);
                notes[i] = note;
            }

            var floor = FinaleText.Create(group, FloorName, cfg, cfg.floorWritingText, cfg.floorWritingFontSize,
                Color.white, false, TextAlignmentOptions.Center, cfg.floorWritingRect);
            floor.extraPadding = true;
            floor.richText = false;
            floor.fontSharedMaterial = floorMaterial;
            floor.transform.SetLocalPositionAndRotation(cfg.floorWritingPosition, Quaternion.Euler(cfg.floorWritingEuler));
            return notes;
        }

        public static bool ValidPlacements(FinaleConfig cfg)
        {
            return cfg.uvNotes.Count == FinaleConfig.UVNoteCount && cfg.uvNotes.All(n => !string.IsNullOrWhiteSpace(n.text)
                   && n.width > 0f && n.signerIndex >= 0 && n.signerIndex < FinaleConfig.UVSignerCount)
                && cfg.uvNotes.Select(n => n.signerIndex).Distinct().Count() == FinaleConfig.UVSignerCount
                && !string.IsNullOrWhiteSpace(cfg.floorWritingText)
                && cfg.floorWritingViewDirection.sqrMagnitude > 0f;
        }

        public static bool ValidateScene(Transform layout, FinaleController controller, FinaleConfig cfg)
        {
            var group = layout.Find("Details/" + GroupName);
            if (!ValidPlacements(cfg) || group == null || controller == null) return false;
            var notes = group.GetComponentsInChildren<UVNote>(true);
            if (notes.Length != cfg.uvNotes.Count || !notes.SequenceEqual(controller.uvNotes) ||
                group.GetComponentInChildren<Collider>(true) != null)
                return false;
            for (int i = 0; i < notes.Length; i++)
            {
                var p = cfg.uvNotes[i];
                if (notes[i].label == null || !UsesMode(notes[i].label, 0f) ||
                    notes[i].text != p.text || notes[i].signerIndex != p.signerIndex ||
                    (notes[i].transform.localPosition - p.position).sqrMagnitude > 1e-6f ||
                    Quaternion.Angle(notes[i].transform.localRotation, Quaternion.Euler(p.euler)) > 0.1f)
                    return false;
            }
            var floor = group.Find(FloorName)?.GetComponent<TextMeshPro>();
            return floor != null && UsesMode(floor, 1f) && floor.text == cfg.floorWritingText &&
                Vector3.Dot(-floor.transform.forward, layout.up) > 0.99f &&
                floor.transform.localPosition.y > 0f && floor.transform.localPosition.z > cfg.safeZoneDepth;
        }

        static bool UsesMode(TextMeshPro label, float mode)
        {
            var material = label.fontSharedMaterial;
            return label.font != null && material != null && material.shader != null && material.shader.name == ShaderName
                && material.mainTexture == label.font.atlasTexture && Mathf.Approximately(material.GetFloat("_ClueMode"), mode);
        }
    }
}
#endif
