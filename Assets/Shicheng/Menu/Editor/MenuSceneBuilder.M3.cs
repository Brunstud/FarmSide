using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Yunfan;

namespace FarmSide.Menu
{
    static partial class MenuSceneBuilder
    {
        const string HouseMixerPath = "Assets/Yunfan/Audio/HouseMixer.mixer";
        const string SettingsFontPath = "Assets/Yunfan/Fonts/PatrickHand SDF.asset";
        const string CreditsPath = MenuFolder + "/CreditsConfig.asset";
        const float UiUnitsPerMetre = 1000f;

        static void EnsureM3Assets(MenuConfig config)
        {
            bool changed = false;
            if (config.houseMixer == null)
            {
                config.houseMixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(HouseMixerPath);
                changed = config.houseMixer != null;
            }
            if (config.settingsHandFont == null)
            {
                config.settingsHandFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SettingsFontPath);
                changed |= config.settingsHandFont != null;
            }
            if (config.credits == null)
            {
                var credits = AssetDatabase.LoadAssetAtPath<CreditsConfig>(CreditsPath);
                if (credits == null)
                {
                    RequireUnusedPath(CreditsPath);
                    credits = ScriptableObject.CreateInstance<CreditsConfig>();
                    AssetDatabase.CreateAsset(credits, CreditsPath);
                }
                config.credits = credits;
                changed = true;
            }
            if (changed)
            {
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssetIfDirty(config);
            }
        }

        static MenuLocalSky BuildLocalSky(Light sun, MenuConfig config)
        {
            var environment = sun.transform.parent;
            var profileObject = Child(environment, "Shared Sky Profile (Inactive)").gameObject;
            profileObject.SetActive(false);
            var profile = profileObject.AddComponent<SkyController>();
            profile.enabled = false;
            profile.sunYaw = config.sunAngles.y;
            profile.EnsureDefaults();

            var moon = Child(environment, "Moon").gameObject.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.shadows = LightShadows.None;
            moon.enabled = false;
            var moonMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Shared/Art/Sky/Moon_Disc.mat");
            MeshRenderer disc = null;
            if (moonMaterial != null)
            {
                var moonObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
                moonObject.name = "Moon Disc";
                moonObject.transform.SetParent(environment, false);
                UnityEngine.Object.DestroyImmediate(moonObject.GetComponent<Collider>());
                disc = moonObject.GetComponent<MeshRenderer>();
                disc.sharedMaterial = moonMaterial;
                disc.shadowCastingMode = ShadowCastingMode.Off;
                disc.receiveShadows = false;
                disc.enabled = false;
            }
            else Debug.LogWarning("[Menu] Shared Moon_Disc material was not found.");

            var sky = environment.gameObject.AddComponent<MenuLocalSky>();
            sky.Configure(config, profile, sun, moon, disc);
            return sky;
        }

        static void BuildAudioSettings(Transform page, MenuConfig config, float width, float top, float backY)
        {
            var mixer = config.houseMixer;
            var sfxGroup = mixer != null ? mixer.FindMatchingGroups("SFX").FirstOrDefault() : null;
            if (sfxGroup == null)
            {
                Debug.LogWarning($"[Menu] Settings requires {HouseMixerPath} and its SFX group.", config);
                Text(page, "Unavailable", config, "Audio settings unavailable.",
                    new Vector3(0f, 0f, FrontOfBoard(config)), width, 0.07f, 0.29f);
                return;
            }

            var canvas = BoardCanvas(page, "Audio Controls", config, width * 0.91f, top, backY);
            canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rect = (RectTransform)canvas.transform;

            var voice = Child(rect, "Audio Feedback").gameObject;
            var source = voice.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = sfxGroup;
            var feedback = voice.AddComponent<FeedbackPlayer>();
            feedback.source = source;
            feedback.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Yunfan/Audio/sfx_click.wav");

            rect.gameObject.AddComponent<MenuAudioSettings>().Configure(mixer, canvas, feedback);
        }

        static CreditsPlayer BuildCredits(Transform page, MenuConfig config, float width, float top, float backY)
        {
            var canvas = BoardCanvas(page, "Credits Display", config, width * 0.90f, top, backY);
            var viewport = (RectTransform)canvas.transform;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = UiText(viewport, "Scrolling Credits", config, "", Vector2.zero,
                new Vector2(viewport.sizeDelta.x - 16f, viewport.sizeDelta.y), 33f, TextAlignmentOptions.Top);
            var rect = content.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            var player = viewport.gameObject.AddComponent<CreditsPlayer>();
            player.Configure(config.credits, viewport, content);
            return player;
        }

        static Canvas BoardCanvas(Transform page, string name, MenuConfig config, float width, float top, float backY)
        {
            var rect = UiRect(page, name, Vector2.zero, Vector2.zero);
            float upper = top - 0.095f;
            float lower = backY + config.buttonSize.y * 0.5f + 0.022f;
            rect.localPosition = new Vector3(0f, (upper + lower) * 0.5f, FrontOfBoard(config));
            rect.localScale = Vector3.one / UiUnitsPerMetre;
            rect.sizeDelta = new Vector2(width, upper - lower) * UiUnitsPerMetre;
            var canvas = rect.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            return canvas;
        }

        static float FrontOfBoard(MenuConfig config) => -config.boardDepth * 0.5f - 0.007f;

        static RectTransform UiRect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        static TextMeshProUGUI UiText(Transform parent, string name, MenuConfig config, string value,
            Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions alignment)
        {
            var label = UiRect(parent, name, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = config.font;
            label.fontSize = fontSize;
            label.alignment = alignment;
            label.color = config.chalk;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }
    }
}
