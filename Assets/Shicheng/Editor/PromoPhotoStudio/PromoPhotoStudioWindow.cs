using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FarmSide.EditorTools
{
    internal sealed partial class PromoPhotoStudioWindow : EditorWindow
    {
        const string MenuPath = "FarmSide/Promo Photo Studio";

        [SerializeField] SceneAsset sceneAsset;
        [SerializeField] Camera sceneCamera;
        [SerializeField] PromoPhotoCapture.Framing framing;
        [SerializeField] string exportFolder = PromoPhotoCapture.DefaultFolder;
        [SerializeField] string shotName = "Farm_Day_01";
        [SerializeField] int jpegLimit = PromoPhotoCapture.DefaultJpegLimit;
        [SerializeField] int startQuality = 95;
        [SerializeField] int minimumQuality = 55;

        PromoPhotoCapture capture;
        RenderTexture preview;
        bool previewRequested;
        bool captureRequested;
        bool previewValid;
        Vector2 scroll;
        string error;
        string masterPath;
        string itchPath;
        string exportResult;

        Camera PromoCamera => capture?.Camera;

        [MenuItem(MenuPath, false, 990)]
        static void Open() => GetWindow<PromoPhotoStudioWindow>("Promo Photo Studio");

        void OnEnable()
        {
            minSize = new Vector2(370, 460);
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += ResetPreview;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorSceneManager.sceneClosed += OnSceneClosed;
            EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChanged;
            Undo.undoRedoPerformed += RequestPreview;
        }

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= ResetPreview;
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneClosed -= OnSceneClosed;
            EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChanged;
            Undo.undoRedoPerformed -= RequestPreview;
            ResetPreview();
        }

        void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
                ResetPreview();
            Repaint();
        }

        void OnSceneOpened(Scene scene, OpenSceneMode mode) => OnSceneSetupChanged();
        void OnSceneClosed(Scene scene) => OnSceneSetupChanged();
        void OnActiveSceneChanged(Scene previous, Scene next) => OnSceneSetupChanged();

        void OnSceneSetupChanged()
        {
            capture?.InvalidateRender();
            RequestPreview();
        }

        void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Promo Photo Studio is available in Edit Mode.", MessageType.Info);
                return;
            }
            if (EditorSceneManager.IsPreviewScene(SceneManager.GetActiveScene()) ||
                PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                EditorGUILayout.HelpBox("Return to a game scene to use Promo Photo Studio.", MessageType.Info);
                return;
            }

            if (PromoCamera != null && position.width >= 780)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUILayout.VerticalScope(GUILayout.Width(Mathf.Clamp(position.width * 0.45f, 390, 470))))
                        DrawControls();
                    using (new EditorGUILayout.VerticalScope())
                        DrawCameraPreview(Mathf.Max(180, position.height - 125));
                }
            }
            else
            {
                if (PromoCamera != null)
                    DrawCameraPreview(Mathf.Clamp(position.height * 0.34f, 100, 240));
                DrawControls();
            }
            if (!string.IsNullOrEmpty(error))
                EditorGUILayout.HelpBox(error, MessageType.Error);
        }

        void DrawControls()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawScene();
            DrawTarget();
            DrawPose();
            DrawCamera();
            DrawExport();
            EditorGUILayout.EndScrollView();
        }

        void DrawScene()
        {
            EditorGUILayout.LabelField("Scene & Target", EditorStyles.boldLabel);
            var active = SceneManager.GetActiveScene();
            EditorGUILayout.LabelField("Active Scene", string.IsNullOrEmpty(active.name) ? "Untitled" : active.name);
            var loaded = new System.Collections.Generic.List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && !EditorSceneManager.IsPreviewScene(scene))
                    loaded.Add(string.IsNullOrEmpty(scene.name) ? "Untitled" : scene.name);
            }
            EditorGUILayout.LabelField("Loaded Scenes", EditorStyles.miniLabel);
            EditorGUILayout.LabelField(string.Join(", ", loaded), EditorStyles.wordWrappedMiniLabel);
            sceneAsset = (SceneAsset)EditorGUILayout.ObjectField("Game Scene", sceneAsset, typeof(SceneAsset), false);
            string scenePath = sceneAsset == null ? null : AssetDatabase.GetAssetPath(sceneAsset);
            var selectedScene = scenePath == null ? default : SceneManager.GetSceneByPath(scenePath);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(sceneAsset == null))
                    if (GUILayout.Button("Open Scene Additively"))
                        Run(() => OpenAdditively(scenePath));
                using (new EditorGUI.DisabledScope(!selectedScene.isLoaded || selectedScene == active))
                    if (GUILayout.Button("Make Active"))
                        Run(() => SceneManager.SetActiveScene(selectedScene));
                if (GUILayout.Button("Load Farm Scenes"))
                    Run(LoadFarmScenes);
            }
            if (GUILayout.Button("Reset / Restore Preview"))
            {
                error = null;
                ResetPreview();
            }
        }

        static Scene OpenAdditively(string path)
        {
            var scene = SceneManager.GetSceneByPath(path);
            return scene.isLoaded ? scene : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        static void LoadFarmScenes()
        {
            var main = OpenAdditively("Assets/Scenes/Main.unity");
            OpenAdditively("Assets/Yunfan/Scenes/Yunfan_Indoor.unity");
            OpenAdditively("Assets/Zijian/Scenes/Zijian_Outdoor.unity");
            OpenAdditively("Assets/Shicheng/Scenes/Shicheng_NPC.unity");
            SceneManager.SetActiveScene(main);
        }

        void DrawCamera()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Camera", EditorStyles.boldLabel);
            var source = (Camera)EditorGUILayout.ObjectField("Scene Camera", sceneCamera, typeof(Camera), true);
            if (source != sceneCamera)
                Run(() => SetSceneCamera(source));
            if (sceneCamera != null)
                EditorGUILayout.LabelField("Following Scene Camera. Clear the field for manual framing.",
                    EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Render Camera", PromoCamera, typeof(Camera), true);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(PromoCamera != null))
                    if (GUILayout.Button("Create Promo Camera"))
                        Run(EnsureCamera);
                using (new EditorGUI.DisabledScope(PromoCamera == null))
                    if (GUILayout.Button("Select Promo Camera"))
                        Selection.activeGameObject = PromoCamera.gameObject;
            }
            using (new EditorGUI.DisabledScope(sceneCamera != null))
            {
                if (GUILayout.Button("Align Promo Camera to Scene View"))
                {
                    Run(() =>
                    {
                        var view = SceneView.lastActiveSceneView;
                        if (view == null || view.camera == null)
                            throw new InvalidOperationException("Open a Scene View and frame the scene first.");
                        EnsureCamera();
                        capture.AlignTo(view.camera);
                        RequestPreview();
                    });
                }
            }

            if (PromoCamera != null)
            {
                var camera = PromoCamera;
                var data = camera.GetUniversalAdditionalCameraData();
                using (new EditorGUI.DisabledScope(sceneCamera != null))
                {
                    if (DrawCameraFraming(camera))
                        RequestPreview();
                }
                bool post = EditorGUILayout.Toggle("URP Post-processing", data.renderPostProcessing);
                if (post != data.renderPostProcessing)
                {
                    data.renderPostProcessing = post;
                    RequestPreview();
                }
            }

            var preset = (PromoPhotoCapture.Framing)GUILayout.Toolbar((int)framing,
                new[] { "16:9 Screenshot", "315:250 Cover" });
            if (preset != framing)
            {
                framing = preset;
                RequestPreview();
            }
        }

        static bool DrawCameraFraming(Camera camera)
        {
            EditorGUI.BeginChangeCheck();
            var position = EditorGUILayout.Vector3Field("World Position", camera.transform.position);
            var rotation = EditorGUILayout.Vector3Field("World Rotation", camera.transform.eulerAngles);
            bool orthographic = EditorGUILayout.Toggle("Orthographic", camera.orthographic);
            float lens = orthographic
                ? Mathf.Max(0.01f, EditorGUILayout.FloatField("Orthographic Size", camera.orthographicSize))
                : EditorGUILayout.Slider("Vertical FOV", camera.fieldOfView, 1f, 179f);
            float near = Mathf.Max(0.01f, EditorGUILayout.FloatField("Near Clip", camera.nearClipPlane));
            float far = Mathf.Max(near + 0.01f, EditorGUILayout.FloatField("Far Clip", camera.farClipPlane));
            if (!EditorGUI.EndChangeCheck())
                return false;
            if (position != camera.transform.position || rotation != camera.transform.eulerAngles)
                camera.transform.SetPositionAndRotation(position, Quaternion.Euler(rotation));
            camera.orthographic = orthographic;
            if (orthographic)
                camera.orthographicSize = lens;
            else
                camera.fieldOfView = lens;
            camera.nearClipPlane = near;
            camera.farClipPlane = far;
            return true;
        }

        void SetSceneCamera(Camera source)
        {
            if (source != null && (!source.gameObject.scene.isLoaded ||
                EditorSceneManager.IsPreviewScene(source.gameObject.scene)))
                throw new ArgumentException("Choose a Camera from a loaded scene in the Hierarchy.");

            sceneCamera = source;
            if (source == null)
                return;
            EnsureCamera();
            capture.SyncSceneCamera(source);
            RequestPreview();
        }

        void DrawCameraPreview(float maxHeight)
        {
            var size = PromoPhotoCapture.ItchSize(framing);
            EditorGUILayout.LabelField(framing == PromoPhotoCapture.Framing.Cover
                ? "Cover crop preview · 1260 × 1000 JPG · Master stays 16:9"
                : $"Camera Preview · {size.x} × {size.y} JPG", EditorStyles.wordWrappedMiniLabel);
            var rect = GUILayoutUtility.GetRect(0, maxHeight, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, new Color(0.14f, 0.14f, 0.14f));
                if (preview != null && previewValid)
                    GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit, false);
            }
            if (GUILayout.Button("Refresh Camera Preview"))
                RequestPreview();
            EditorGUILayout.LabelField("Uses the lighting and effects available in Edit Mode.", EditorStyles.wordWrappedMiniLabel);
        }

        void DrawExport()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Export", EditorStyles.boldLabel);
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.renderScale < 0.99f)
                EditorGUILayout.HelpBox($"Active URP render scale is {urp.renderScale:0.##}. URP upscales to the export dimensions.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                exportFolder = EditorGUILayout.TextField("Export Folder", exportFolder);
                if (GUILayout.Button("Browse…", GUILayout.Width(75)))
                    Run(() =>
                    {
                        var folder = EditorUtility.OpenFolderPanel("Promo export folder",
                            Path.GetDirectoryName(Application.dataPath), "");
                        if (!string.IsNullOrEmpty(folder))
                            exportFolder = PromoPhotoCapture.ResolveFolder(folder);
                    });
            }
            shotName = EditorGUILayout.TextField("Shot Name", shotName);
            jpegLimit = EditorGUILayout.IntField("JPG Limit (bytes)", jpegLimit);
            startQuality = EditorGUILayout.IntSlider("Starting JPG Quality", startQuality, 1, 100);
            minimumQuality = EditorGUILayout.IntSlider("Minimum JPG Quality", minimumQuality, 1, startQuality);

            using (new EditorGUI.DisabledScope(PromoCamera == null || captureRequested))
            {
                if (GUILayout.Button("Capture Both Versions"))
                {
                    masterPath = itchPath = exportResult = null;
                    captureRequested = true;
                }
            }
            if (GUILayout.Button("Open Export Folder"))
                Run(() =>
                {
                    var folder = PromoPhotoCapture.ResolveFolder(exportFolder);
                    Directory.CreateDirectory(folder);
                    EditorUtility.RevealInFinder(folder);
                });
            if (!string.IsNullOrEmpty(exportResult))
            {
                EditorGUILayout.HelpBox(exportResult, MessageType.Info);
                EditorGUILayout.SelectableLabel(masterPath, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                EditorGUILayout.SelectableLabel(itchPath, GUILayout.Height(EditorGUIUtility.singleLineHeight));
            }
        }

        void EnsureCamera()
        {
            if (PromoCamera != null)
                return;
            capture ??= new PromoPhotoCapture();
            capture.CreateCamera();
            if (sceneCamera != null)
                capture.SyncSceneCamera(sceneCamera);
            else
            {
                var view = SceneView.lastActiveSceneView;
                if (view != null && view.camera != null)
                    capture.AlignTo(view.camera);
            }
            RequestPreview();
        }

        void RequestPreview()
        {
            previewRequested = PromoCamera != null;
            previewValid = false;
            Repaint();
        }

        void Tick()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                PrefabStageUtility.GetCurrentPrefabStage() != null)
                return;

            UpdatePose();
            if (PromoCamera == null)
                return;
            bool sourceChanged = sceneCamera != null && capture.SyncSceneCamera(sceneCamera);
            if (sourceChanged || PromoCamera.transform.hasChanged)
            {
                PromoCamera.transform.hasChanged = false;
                RequestPreview();
            }
            if (captureRequested)
            {
                captureRequested = false;
                Run(() =>
                {
                    var result = capture.CaptureBoth(exportFolder, shotName, framing, jpegLimit,
                        startQuality, minimumQuality, ReplacedRenderers);
                    masterPath = result.Master;
                    itchPath = result.Itch;
                    exportResult = $"Saved both images. JPG quality {result.Quality}, {result.Bytes:N0} bytes.";
                });
                Repaint();
                return;
            }
            if (!previewRequested)
                return;
            previewRequested = false;
            Run(() =>
            {
                var size = PromoPhotoCapture.PreviewSize(framing);
                if (preview == null || preview.width != size.x || preview.height != size.y)
                {
                    ReleasePreviewTexture();
                    preview = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32,
                        RenderTextureReadWrite.sRGB) { hideFlags = HideFlags.HideAndDontSave };
                    if (!preview.Create())
                    {
                        ReleasePreviewTexture();
                        throw new InvalidOperationException("Unity could not allocate the preview texture.");
                    }
                }
                capture.Render(preview, ReplacedRenderers);
                previewValid = true;
            }, false);
            Repaint();
        }

        void Run(Action action, bool clearError = true)
        {
            if (clearError)
                error = null;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
        }

        void ReleasePreviewTexture()
        {
            if (preview != null)
            {
                preview.Release();
                DestroyImmediate(preview);
            }
            preview = null;
        }

        void ResetPreview()
        {
            captureRequested = previewRequested = previewValid = false;
            if (PromoCamera != null && Selection.activeGameObject == PromoCamera.gameObject)
                Selection.activeObject = null;
            ReleasePreviewTexture();
            try
            {
                ResetTarget();
            }
            finally
            {
                capture?.Dispose();
                capture = null;
            }
        }
    }
}
