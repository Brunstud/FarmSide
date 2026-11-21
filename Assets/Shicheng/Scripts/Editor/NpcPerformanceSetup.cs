using DeskSide.Avatar;
using DeskSide.Voice;
using KuriSubtitle;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu: FarmSide/Tools/Build/NPC/Add Speech And Subtitles
/// Adds the DeskSide performance stack to Assets/Shicheng/Prefabs/NPC.prefab and wires it:
///   root:   AvatarLoader, ExpressionController, BlinkController, NpcLinePlayer
///   Voice:  AudioSource (3D) + SpeechPlayer + uLipSync (female sample profile) + LipSyncDriver, at her head
///   SubtitleCanvas: World Space canvas + NpcSubtitleAnchor, child "Subtitle" with SubtitlePlayer (EN / ZH styles + font set)
/// Safe to run again (idempotent). Run "FarmSide/Tools/Build/NPC/Build NPC Prefab" first if the prefab does not exist.
/// </summary>
public static class NpcPerformanceSetup
{
    const string PrefabPath = "Assets/Shicheng/Prefabs/NPC.prefab";
    const string StylesDir = "Assets/Shicheng/KuriSubtitle/Styles/";
    const string LipSyncProfile = "Packages/com.hecomi.ulipsync/Assets/Profiles/uLipSync-Profile-Sample-Female.asset";

    [MenuItem("FarmSide/Tools/Build/NPC/Add Speech And Subtitles", false, 1020)]
    public static void Run()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            EditorUtility.DisplayDialog("NPC", "NPC prefab not found. Run 'FarmSide/Tools/Build/NPC/Build NPC Prefab' first.", "OK");
            return;
        }

        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var animator = root.GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) { Debug.LogError("[NpcPerformanceSetup] NPC has no Humanoid Animator."); return; }

            // --- Face: expressions, blinking ---
            var avatar = GetOrAdd<AvatarLoader>(root);
            var expressions = GetOrAdd<ExpressionController>(root);
            var blink = GetOrAdd<BlinkController>(root);
            Set(expressions, "avatarLoader", avatar);
            Set(blink, "avatarLoader", avatar);
            Set(blink, "expressionController", expressions);

            // --- Voice + lip sync, at her head ---
            var voice = Child(root.transform, "Voice");
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (head != null) voice.position = head.position;
            var source = GetOrAdd<AudioSource>(voice.gameObject);
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1f;
            source.maxDistance = 15f;
            var speech = GetOrAdd<SpeechPlayer>(voice.gameObject);
            var lip = GetOrAdd<uLipSync.uLipSync>(voice.gameObject);
            var profile = AssetDatabase.LoadAssetAtPath<uLipSync.Profile>(LipSyncProfile);
            if (profile != null) lip.profile = profile;
            else Debug.LogWarning("[NpcPerformanceSetup] uLipSync sample profile not found; lip sync falls back to volume mode.");
            var lipDriver = GetOrAdd<LipSyncDriver>(voice.gameObject);
            Set(lipDriver, "avatarLoader", avatar);
            Set(lipDriver, "expressionController", expressions);
            Set(lipDriver, "speechPlayer", speech);
            Set(lipDriver, "lipSync", lip);

            // --- Two world-space subtitle canvases at her chest, used in turn (see NpcSubtitleAnchor) ---
            var subtitles = SubtitleRig(root.transform, "SubtitleCanvas");
            var subtitlesAlt = SubtitleRig(root.transform, "SubtitleCanvasB");

            // --- The line player that drives all of the above ---
            var line = GetOrAdd<NpcLinePlayer>(root);
            line.speech = speech;
            line.expressions = expressions;
            line.subtitles = subtitles;
            line.subtitlesAlt = subtitlesAlt;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("[NpcPerformanceSetup] Speech, lip sync, expressions, blinking and subtitles added to " + PrefabPath +
                      ". Test: Play, select the NPC, right-click NpcLinePlayer -> Play Test Line.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // One world-space canvas + SubtitlePlayer. The text's bottom edge sits at the canvas centre and grows upward.
    static SubtitlePlayer SubtitleRig(Transform root, string name)
    {
        var canvasTf = Child(root, name);
        var canvas = GetOrAdd<Canvas>(canvasTf.gameObject);
        canvas.renderMode = RenderMode.WorldSpace;
        var canvasRect = (RectTransform)canvasTf;
        canvasRect.sizeDelta = new Vector2(800f, 400f);
        canvasRect.localScale = Vector3.one * 0.0015f;   // 800 px ≈ 1.2 m wide
        canvasRect.localPosition = new Vector3(0f, 1.05f, 0.45f);
        canvasRect.localRotation = Quaternion.identity;

        var subTf = Child(canvasTf, "Subtitle");
        var subRect = (RectTransform)subTf;
        subRect.anchorMin = subRect.anchorMax = new Vector2(0.5f, 0.5f);
        subRect.pivot = new Vector2(0.5f, 0f);              // bottom-centre at the canvas centre: text stacks upward
        subRect.anchoredPosition = Vector2.zero;
        subRect.sizeDelta = new Vector2(800f, 400f);
        subRect.localScale = Vector3.one;
        var subtitles = GetOrAdd<SubtitlePlayer>(subTf.gameObject);
        Set(subtitles, "styleEn", AssetDatabase.LoadAssetAtPath<SubtitleStyle>(StylesDir + "Style_En.asset"));
        Set(subtitles, "styleZh", AssetDatabase.LoadAssetAtPath<SubtitleStyle>(StylesDir + "Style_Zh.asset"));
        Set(subtitles, "fontSet", AssetDatabase.LoadAssetAtPath<SubtitleFontSet>(StylesDir + "SubtitleFontSet.asset"));

        var anchor = GetOrAdd<NpcSubtitleAnchor>(canvasTf.gameObject);
        anchor.owner = root;
        anchor.player = subtitles;
        return subtitles;
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    static Transform Child(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t != null) return t;
        var go = name == "Voice" ? new GameObject(name) : new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    // Wire a private [SerializeField] by name (the DeskSide scripts keep their fields private).
    static void Set(Object component, string field, Object value)
    {
        var so = new SerializedObject(component);
        var prop = so.FindProperty(field);
        if (prop == null) { Debug.LogWarning($"[NpcPerformanceSetup] {component.GetType().Name} has no field '{field}'."); return; }
        prop.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
