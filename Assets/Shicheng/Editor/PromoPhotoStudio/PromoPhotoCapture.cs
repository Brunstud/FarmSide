using System;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[assembly: InternalsVisibleTo("FarmSide.PromoPhotoStudio.Tests.Editor")]

namespace FarmSide.EditorTools
{
    internal sealed class PromoPhotoCapture : IDisposable
    {
        internal enum Framing { Screenshot, Cover }

        internal static readonly Vector2Int MasterSize = new Vector2Int(3840, 2160);
        internal const string DefaultFolder = "PromoExports";
        internal const int DefaultJpegLimit = 2_500_000;

        Scene stage;
        bool needsWarmup = true;

        internal Scene Stage => stage;
        internal Camera Camera { get; private set; }

        internal static Vector2Int ItchSize(Framing framing) => framing == Framing.Cover
            ? new Vector2Int(1260, 1000) : new Vector2Int(1920, 1080);

        internal static Vector2Int PreviewSize(Framing framing) => framing == Framing.Cover
            ? new Vector2Int(630, 500) : new Vector2Int(640, 360);

        internal void CreateCamera()
        {
            if (Camera != null)
                return;

            if (!stage.IsValid())
                stage = EditorSceneManager.NewPreviewScene();

            var root = EditorUtility.CreateGameObjectWithHideFlags(
                "Promo Camera", HideFlags.DontSave, typeof(Camera));
            SceneManager.MoveGameObjectToScene(root, stage);
            Camera = root.GetComponent<Camera>();
            InvalidateRender();
            Camera.enabled = false;
            Camera.clearFlags = CameraClearFlags.Skybox;
            Camera.allowHDR = true;
            Camera.nearClipPlane = 0.05f;
            Camera.farClipPlane = 500f;
            var urp = Camera.GetUniversalAdditionalCameraData();
            urp.allowXRRendering = false;
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urp.antialiasingQuality = AntialiasingQuality.High;
        }

        internal void AlignTo(Camera view)
        {
            Camera.transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
            Camera.orthographic = view.orthographic;
            Camera.orthographicSize = view.orthographicSize;
            Camera.fieldOfView = view.fieldOfView;
        }

        internal bool SyncSceneCamera(Camera source)
        {
            if (Camera.transform.position == source.transform.position &&
                Camera.transform.rotation == source.transform.rotation &&
                Camera.orthographic == source.orthographic &&
                Camera.orthographicSize == source.orthographicSize &&
                Camera.fieldOfView == source.fieldOfView &&
                Camera.nearClipPlane == source.nearClipPlane &&
                Camera.farClipPlane == source.farClipPlane)
                return false;

            AlignTo(source);
            Camera.nearClipPlane = source.nearClipPlane;
            Camera.farClipPlane = source.farClipPlane;
            return true;
        }

        internal static RenderTexture Allocate(Vector2Int size)
        {
            // URP resolves its HDR working buffer to this display-referred target.
            var target = RenderTexture.GetTemporary(size.x, size.y, 24,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.filterMode = FilterMode.Bilinear;
            return target;
        }

        internal void InvalidateRender() => needsWarmup = true;

        internal void Render(RenderTexture destination, Renderer[] replacedRenderers)
        {
            if (Camera == null || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset)
                throw new InvalidOperationException("Create a Promo Camera and use a URP quality level.");
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Rendering requires Unity to have an active graphics device.");

            // Run URP's full frame setup, including the volume stack, for the standalone Base camera.
            var request = new RenderPipeline.StandardRequest { destination = destination };
            if (!RenderPipeline.SupportsRenderRequest(Camera, request))
                throw new InvalidOperationException("The active URP renderer does not support camera render requests.");

            var savedTarget = Camera.targetTexture;
            var savedActive = RenderTexture.active;
            var savedMask = Camera.overrideSceneCullingMask;
            var savedAspect = Camera.aspect;
            bool savedAsyncCompilation = ShaderUtil.allowAsyncCompilation;
            var rendererStates = new bool[replacedRenderers.Length];
            int replacedCount = 0;
            try
            {
                // Normal scenes keep their shared masks. Only this camera sees the preview scene.
                ulong mask = EditorSceneManager.GetSceneCullingMask(stage);
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var scene = SceneManager.GetSceneAt(i);
                    if (scene.isLoaded && !EditorSceneManager.IsPreviewScene(scene))
                        mask |= EditorSceneManager.GetSceneCullingMask(scene);
                }
                Camera.overrideSceneCullingMask = mask;
                Camera.aspect = (float)destination.width / destination.height;
                for (; replacedCount < replacedRenderers.Length; replacedCount++)
                {
                    var renderer = replacedRenderers[replacedCount];
                    if (renderer == null)
                        continue;
                    rendererStates[replacedCount] = renderer.forceRenderingOff;
                    renderer.forceRenderingOff = true;
                }
                ShaderUtil.allowAsyncCompilation = false;
                if (needsWarmup)
                {
                    // The first offscreen frame after loading the farm can contain fallback textures.
                    // Complete that frame before reusing the destination for the visible result.
                    var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
                    try
                    {
                        RenderPipeline.SubmitRenderRequest(Camera, request);
                        RenderTexture.active = destination;
                        pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                    }
                    finally
                    {
                        RenderTexture.active = savedActive;
                        Object.DestroyImmediate(pixel);
                    }
                }
                RenderPipeline.SubmitRenderRequest(Camera, request);
                needsWarmup = false;
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = savedAsyncCompilation;
                for (int i = 0; i < replacedCount; i++)
                {
                    if (replacedRenderers[i] != null)
                        replacedRenderers[i].forceRenderingOff = rendererStates[i];
                }
                Camera.targetTexture = savedTarget;
                Camera.overrideSceneCullingMask = savedMask;
                Camera.aspect = savedAspect;
                RenderTexture.active = savedActive;
            }
        }

        internal (string Master, string Itch, int Quality, int Bytes) CaptureBoth(
            string folder, string shotName, Framing framing, int jpegLimit, int startQuality,
            int minimumQuality, Renderer[] replacedRenderers)
        {
            shotName = ValidateShotName(shotName);
            folder = ResolveFolder(folder);
            InvalidateRender();
            var itch = ReadFrame(ItchSize(framing), replacedRenderers,
                texture => FitJpeg(texture.EncodeToJPG, jpegLimit, startQuality, minimumQuality));
            var master = ReadFrame(MasterSize, replacedRenderers, texture => texture.EncodeToPNG());
            string suffix = framing == Framing.Cover ? "_itch_1260x1000.jpg" : "_itch_1080p.jpg";
            var paths = WritePair(folder, shotName, suffix, master, itch.Data);
            return (paths.Master, paths.Itch, itch.Quality, itch.Data.Length);
        }

        T ReadFrame<T>(Vector2Int size, Renderer[] replacedRenderers, Func<Texture2D, T> encode)
        {
            var savedActive = RenderTexture.active;
            RenderTexture target = null;
            Texture2D pixels = null;
            try
            {
                target = Allocate(size);
                Render(target, replacedRenderers);
                RenderTexture.active = target;
                pixels = new Texture2D(size.x, size.y, TextureFormat.RGB24, false, false);
                pixels.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0, false);
                return encode(pixels);
            }
            finally
            {
                RenderTexture.active = savedActive;
                if (pixels != null)
                    Object.DestroyImmediate(pixels);
                if (target != null)
                    RenderTexture.ReleaseTemporary(target);
            }
        }

        internal static (byte[] Data, int Quality) FitJpeg(
            Func<int, byte[]> encode, int limit, int startQuality, int minimumQuality)
        {
            if (limit <= 0 || minimumQuality < 1 || startQuality > 100 || minimumQuality > startQuality)
                throw new ArgumentException("Set a positive JPG size limit and a quality range within 1–100.");

            for (int quality = startQuality; ; quality = Mathf.Max(minimumQuality, quality - 5))
            {
                var data = encode(quality);
                if (data == null || data.Length == 0)
                    throw new InvalidOperationException("Unity could not encode the JPG.");
                if (data.Length <= limit)
                    return (data, quality);
                if (quality == minimumQuality)
                    throw new InvalidOperationException(
                        $"At minimum JPG quality {quality} the image is {data.Length:N0} bytes. " +
                        $"The limit is {limit:N0} bytes. Raise the limit or lower the minimum quality.");
            }
        }

        internal static string ResolveFolder(string folder)
        {
            var project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            folder = string.IsNullOrWhiteSpace(folder) ? DefaultFolder : folder.Trim();
            var fullPath = Path.GetFullPath(Path.Combine(project, folder));
            var comparison = Application.platform == RuntimePlatform.LinuxEditor
                ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            foreach (string importedFolder in new[] { "Assets", "Packages" })
            {
                string importedPath = Path.Combine(project, importedFolder);
                if (fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Equals(importedPath, comparison) ||
                    fullPath.StartsWith(importedPath + Path.DirectorySeparatorChar, comparison))
                    throw new ArgumentException("Choose an export folder outside Assets and Packages.");
            }
            return fullPath;
        }

        internal static string ValidateShotName(string shotName)
        {
            shotName = shotName?.Trim();
            if (string.IsNullOrEmpty(shotName) || shotName.EndsWith(".", StringComparison.Ordinal) ||
                shotName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                shotName.IndexOfAny(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }) >= 0)
                throw new ArgumentException("Enter a shot name without slashes or invalid filename characters.");
            return shotName;
        }

        internal static (string Master, string Itch) WritePair(
            string folder, string shotName, string itchSuffix, byte[] png, byte[] jpg)
        {
            if (png == null || png.Length == 0 || jpg == null || jpg.Length == 0)
                throw new InvalidOperationException("Unity could not encode both images.");
            Directory.CreateDirectory(folder);
            for (int sequence = 1; ; sequence++)
            {
                string name = sequence == 1 ? shotName : $"{shotName}_{sequence:D2}";
                string master = Path.Combine(folder, name + "_Master_4K.png");
                string itch = Path.Combine(folder, name + itchSuffix);
                if (File.Exists(master) || File.Exists(itch))
                    continue;

                bool ownsMaster = false;
                bool ownsItch = false;
                bool complete = false;
                try
                {
                    using (var file = new FileStream(master, FileMode.CreateNew, FileAccess.Write))
                    {
                        ownsMaster = true;
                        file.Write(png, 0, png.Length);
                    }
                    using (var file = new FileStream(itch, FileMode.CreateNew, FileAccess.Write))
                    {
                        ownsItch = true;
                        file.Write(jpg, 0, jpg.Length);
                    }
                    complete = true;
                    return (master, itch);
                }
                catch (IOException) when ((!ownsMaster && File.Exists(master)) || (!ownsItch && File.Exists(itch)))
                {
                    // Another writer took this name between the existence check and CreateNew.
                }
                finally
                {
                    if (!complete)
                    {
                        try
                        {
                            if (ownsItch)
                                File.Delete(itch);
                        }
                        finally
                        {
                            if (ownsMaster)
                                File.Delete(master);
                        }
                    }
                }
            }
        }

        public void Dispose()
        {
            if (stage.IsValid())
                EditorSceneManager.ClosePreviewScene(stage);
            stage = default;
            Camera = null;
        }
    }
}
