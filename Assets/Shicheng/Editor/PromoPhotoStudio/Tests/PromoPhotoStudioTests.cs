using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UniVRM10;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FarmSide.EditorTools
{
    public sealed class PromoPhotoStudioTests
    {
        [Test]
        public void JpegQualityStopsAtTheFirstAttemptWithinTheLimit()
        {
            var result = PromoPhotoCapture.FitJpeg(quality => new byte[quality * 10], 872, 99, 70);
            Assert.That(result.Quality, Is.EqualTo(84));
            Assert.That(result.Data.Length, Is.LessThanOrEqualTo(872));
        }

        [Test]
        public void JpegLimitFailureTriesTheExactMinimumAndReportsBytes()
        {
            int lastQuality = 0;
            var error = Assert.Throws<InvalidOperationException>(() => PromoPhotoCapture.FitJpeg(quality =>
            {
                lastQuality = quality;
                return new byte[1000];
            }, 500, 90, 73));
            Assert.That(lastQuality, Is.EqualTo(73));
            StringAssert.Contains("bytes", error.Message);
        }

        [Test]
        public void ExportUsesOneSequenceForBothFilesAndKeepsExistingFiles()
        {
            string folder = TemporaryExportFolder();
            try
            {
                Directory.CreateDirectory(folder);
                string existing = Path.Combine(folder, "Farm_itch_1080p.jpg");
                File.WriteAllBytes(existing, new byte[] { 7 });
                var pair = PromoPhotoCapture.WritePair(folder, "Farm", "_itch_1080p.jpg",
                    new byte[] { 1 }, new byte[] { 2 });
                Assert.That(Path.GetFileName(pair.Master), Is.EqualTo("Farm_02_Master_4K.png"));
                Assert.That(Path.GetFileName(pair.Itch), Is.EqualTo("Farm_02_itch_1080p.jpg"));
                Assert.That(File.ReadAllBytes(existing), Is.EqualTo(new byte[] { 7 }));
                Assert.Throws<ArgumentException>(() => PromoPhotoCapture.ResolveFolder("Assets/Photos"));
                Assert.Throws<ArgumentException>(() => PromoPhotoCapture.ValidateShotName("../Farm"));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public void PromoCameraFollowsASeparateCameraWithoutChangingIt()
        {
            var sourceObject = EditorUtility.CreateGameObjectWithHideFlags(
                "Photography camera", HideFlags.DontSave, typeof(Camera));
            try
            {
                var source = sourceObject.GetComponent<Camera>();
                var sourceData = source.GetUniversalAdditionalCameraData();
                sourceData.allowXRRendering = true;
                source.transform.SetPositionAndRotation(new Vector3(2, 3, 4), Quaternion.Euler(10, 35, 0));
                source.aspect = 1;
                source.fieldOfView = 41;
                source.nearClipPlane = 0.12f;
                source.farClipPlane = 75;

                using var studio = new PromoPhotoCapture();
                studio.CreateCamera();
                studio.Camera.aspect = 16f / 9f;
                Assert.That(studio.SyncSceneCamera(source), Is.True);
                Assert.That(studio.SyncSceneCamera(source), Is.False);
                Assert.That(studio.Camera.transform.position, Is.EqualTo(source.transform.position));
                Assert.That(Quaternion.Angle(studio.Camera.transform.rotation, source.transform.rotation), Is.LessThan(0.01f));
                Assert.That(studio.Camera.fieldOfView, Is.EqualTo(41));
                Assert.That(studio.Camera.nearClipPlane, Is.EqualTo(0.12f));
                Assert.That(studio.Camera.farClipPlane, Is.EqualTo(75));
                Assert.That(studio.Camera.aspect, Is.EqualTo(16f / 9f));
                Assert.That(studio.Camera.enabled, Is.False);
                Assert.That(studio.Camera.GetUniversalAdditionalCameraData().allowXRRendering, Is.False);

                source.orthographic = true;
                source.orthographicSize = 3;
                Assert.That(studio.SyncSceneCamera(source), Is.True);
                Assert.That(studio.Camera.orthographic, Is.True);
                Assert.That(studio.Camera.orthographicSize, Is.EqualTo(3));
                Assert.That(source.enabled, Is.True);
                Assert.That(source.aspect, Is.EqualTo(1));
                Assert.That(sourceData.allowXRRendering, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(sourceObject);
            }
        }

        [Test]
        public void EditModeUrpExportsBothPresetsWithCorrectOrientationAndAspect()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("This test requires a graphics device.");
            const string scenePath = "Assets/Shicheng/Sandbox/NPC_Test.unity";
            var scene = SceneManager.GetSceneByPath(scenePath);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var red = new Material(shader) { color = Color.red };
            var blue = new Material(shader) { color = Color.blue };
            var green = new Material(shader) { color = Color.green };
            Renderer source = null;
            Renderer outsideCover = null;
            string folder = TemporaryExportFolder();
            try
            {
                // One object in a loaded additive scene and one in the isolated photo stage.
                var origin = new Vector3(1000, 1500, 1000);
                source = Cube(scene, blue, origin + new Vector3(0, -0.55f, 5), new Vector3(4, 0.8f, 0.2f));
                outsideCover = Cube(scene, green, origin + new Vector3(1.55f, 0, 5), new Vector3(0.33f, 2, 0.2f));
                using var studio = new PromoPhotoCapture();
                studio.CreateCamera();
                var camera = studio.Camera;
                camera.transform.position = origin;
                camera.orthographic = true;
                camera.orthographicSize = 1;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.25f, 0.25f, 0.25f);
                Cube(studio.Stage, red, origin + new Vector3(0, 0.55f, 5), new Vector3(4, 0.8f, 0.2f));

                bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
                var screenshot = studio.CaptureBoth(folder, "Screenshot", PromoPhotoCapture.Framing.Screenshot,
                    PromoPhotoCapture.DefaultJpegLimit, 95, 55, Array.Empty<Renderer>());
                var cover = studio.CaptureBoth(folder, "Cover", PromoPhotoCapture.Framing.Cover,
                    PromoPhotoCapture.DefaultJpegLimit, 95, 55, new[] { source });
                Assert.That(camera.targetTexture, Is.Null);
                Assert.That(camera.overrideSceneCullingMask, Is.Zero);
                Assert.That(source.forceRenderingOff, Is.False);
                Assert.That(ShaderUtil.allowAsyncCompilation, Is.EqualTo(asyncCompilation));

                CheckImage(screenshot.Master, PromoPhotoCapture.MasterSize, true, true);
                CheckImage(screenshot.Itch, new Vector2Int(1920, 1080), true, true);
                CheckImage(cover.Master, PromoPhotoCapture.MasterSize, false, true);
                CheckImage(cover.Itch, new Vector2Int(1260, 1000), false, false);
                Assert.That(new FileInfo(screenshot.Itch).Length, Is.LessThanOrEqualTo(PromoPhotoCapture.DefaultJpegLimit));
                Assert.That(new FileInfo(cover.Itch).Length, Is.LessThanOrEqualTo(PromoPhotoCapture.DefaultJpegLimit));

                Assert.Throws<InvalidOperationException>(() => studio.CaptureBoth(folder, "TooLarge",
                    PromoPhotoCapture.Framing.Cover, 1, 55, 55, Array.Empty<Renderer>()));
                Assert.That(Directory.GetFiles(folder), Has.Length.EqualTo(4));
            }
            finally
            {
                if (source != null)
                    Object.DestroyImmediate(source.gameObject);
                if (outsideCover != null)
                    Object.DestroyImmediate(outsideCover.gameObject);
                if (openedHere)
                    EditorSceneManager.CloseScene(scene, true);
                Object.DestroyImmediate(red);
                Object.DestroyImmediate(blue);
                Object.DestroyImmediate(green);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        [Test]
        public void ActualKuriIdleRetargetsAndExpressionsStayOnThePreviewInstance()
        {
            const string scenePath = "Assets/Shicheng/Scenes/Shicheng_NPC.unity";
            const string prefabPath = "Assets/Shicheng/Prefabs/NPC.prefab";
            var scene = SceneManager.GetSceneByPath(scenePath);
            bool openedHere = !scene.isLoaded;
            if (openedHere)
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                bool sceneWasDirty = scene.isDirty;
                var prefabBefore = File.ReadAllBytes(prefabPath);
                var sceneBefore = File.ReadAllBytes(scenePath);
                var npc = scene.GetRootGameObjects().First(root =>
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) == prefabPath);
                var source = PromoPhotoSubject.FindModel(npc);
                var sourceAnimator = PromoPhotoSubject.FindAnimator(source);
                Assert.That(sourceAnimator, Is.Not.Null);
                var controller = sourceAnimator.runtimeAnimatorController;
                var idle = controller.animationClips.Single(animation => animation.name == "Idle");
                var sourceArm = sourceAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                var originalRotation = sourceArm.localRotation;
                var body = source.Vrm.Expression.Happy.MorphTargetBindings.First();
                var face = source.transform.Find(body.RelativePath).GetComponent<SkinnedMeshRenderer>();
                float originalWeight = face.GetBlendShapeWeight(body.Index);

                using (var studio = new PromoPhotoCapture())
                {
                    studio.CreateCamera();
                    using var subject = new PromoPhotoSubject(studio.Stage, source);
                    Assert.That(subject.Animator.avatar, Is.SameAs(sourceAnimator.avatar));
                    var arm = subject.Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    var rest = arm.localRotation;
                    subject.SetClip(idle);
                    subject.Sample(0f);
                    var start = arm.localRotation;
                    Assert.That(Quaternion.Angle(rest, start), Is.GreaterThan(5), "Idle should leave the bind pose.");
                    subject.Sample(0.72f);
                    Assert.That(Quaternion.Angle(start, arm.localRotation), Is.GreaterThan(0.1f),
                        "The time slider should change a real bone.");
                    subject.Sample(0f);
                    Assert.That(Quaternion.Angle(start, arm.localRotation), Is.LessThan(0.1f));

                    var keys = subject.ExpressionKeys;
                    Assert.That(keys, Is.SupersetOf(new[] { ExpressionKey.Neutral, ExpressionKey.Happy,
                        ExpressionKey.Sad, ExpressionKey.Angry, ExpressionKey.Surprised, ExpressionKey.Relaxed }));
                    var previewFace = subject.Animator.transform.Find(body.RelativePath).GetComponent<SkinnedMeshRenderer>();
                    var baselineWeight = previewFace.GetBlendShapeWeight(body.Index);
                    subject.SetExpression(ExpressionKey.Happy);
                    Assert.That(Mathf.Abs(previewFace.GetBlendShapeWeight(body.Index) - baselineWeight), Is.GreaterThan(1f));
                    subject.Sample(0.36f);
                    Assert.That(Mathf.Abs(previewFace.GetBlendShapeWeight(body.Index) - baselineWeight), Is.GreaterThan(1f));
                    subject.SetExpression(null);
                    Assert.That(previewFace.GetBlendShapeWeight(body.Index), Is.EqualTo(baselineWeight).Within(0.1f));
                }

                Assert.That(scene.isDirty, Is.EqualTo(sceneWasDirty));
                Assert.That(sourceAnimator.runtimeAnimatorController, Is.SameAs(controller));
                Assert.That(Quaternion.Angle(originalRotation, sourceArm.localRotation), Is.LessThan(0.01f));
                Assert.That(face.GetBlendShapeWeight(body.Index), Is.EqualTo(originalWeight));
                Assert.That(File.ReadAllBytes(prefabPath), Is.EqualTo(prefabBefore));
                Assert.That(File.ReadAllBytes(scenePath), Is.EqualTo(sceneBefore));
            }
            finally
            {
                if (openedHere)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        static Renderer Cube(Scene scene, Material material, Vector3 position, Vector3 scale)
        {
            var cube = EditorUtility.CreateGameObjectWithHideFlags(
                "Promo test cube", HideFlags.DontSave, typeof(MeshFilter), typeof(MeshRenderer));
            SceneManager.MoveGameObjectToScene(cube, scene);
            cube.transform.SetPositionAndRotation(position, Quaternion.identity);
            cube.transform.localScale = scale;
            cube.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var renderer = cube.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        static void CheckImage(string path, Vector2Int expectedSize, bool showBlue, bool showGreen)
        {
            var texture = new Texture2D(2, 2);
            try
            {
                Assert.That(texture.LoadImage(File.ReadAllBytes(path)), Is.True, path);
                Assert.That(new Vector2Int(texture.width, texture.height), Is.EqualTo(expectedSize), path);
                int x = texture.width / 2;
                var upper = texture.GetPixel(x, texture.height * 3 / 4);
                var lower = texture.GetPixel(x, texture.height / 4);
                var right = texture.GetPixel(texture.width * 94 / 100, texture.height / 2);
                Assert.That(upper.r - upper.b, Is.GreaterThan(0.4f), path);
                Assert.That(lower.b - lower.r, showBlue ? Is.GreaterThan(0.4f) : Is.LessThan(0.1f), path);
                Assert.That(right.g - right.r, showGreen ? Is.GreaterThan(0.4f) : Is.LessThan(0.1f), path);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        static string TemporaryExportFolder() => Path.Combine(Path.GetTempPath(), "FarmSidePromo-" + Guid.NewGuid().ToString("N"));
    }
}
