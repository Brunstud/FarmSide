using System.Collections.Generic;
using System.IO;
using System.Text;
using FarmSide.Story.Runtime;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FarmSide.Story.EditorTools
{
    /// <summary>FarmSide/Story menus: script validation and the story test scene.</summary>
    public static class StoryMenus
    {
        const string SearchRoot = "Assets/Shicheng";
        const string DataFolder = "Assets/Shicheng/Story/Data";
        const string LinesPath = DataFolder + "/lines.csv";
        const string TestScriptPath = DataFolder + "/Scripts/test_p1.story";
        const string NpcPrefabPath = "Assets/Shicheng/Prefabs/NPC.prefab";
        const string ScenePath = "Assets/Shicheng/Scenes/StoryTest.unity";
        const string SceneAssetFolder = "Assets/Shicheng/Scenes/StoryTest";
        // P2
        const string ReactionsPath = DataFolder + "/reactions.story";
        const string TestP2Path = DataFolder + "/Scripts/test_p2.story";
        const string Day1Path = DataFolder + "/Scripts/day1.story";   // P3b
        const string SchedulePath = DataFolder + "/schedule.csv";
        const string RoutesPath = DataFolder + "/routes.csv";
        const string ActivitiesPath = DataFolder + "/activities.csv";
        const string ConfigPath = DataFolder + "/NpcStatsConfig.asset";
        // P3a
        internal const string RewardsPath = DataFolder + "/rewards.csv";
        internal const string ManifestPath = StoryAudioPaths.ExportFolder + "/tts_manifest.json";

        /// <summary>
        /// P3a: every .story under Assets/Shicheng (and lines.csv when withLines) read straight from disk.
        /// assetOf maps the file names used in messages to asset paths.
        /// </summary>
        internal static StoryLibrary LoadLibraryFromDisk(bool withLines, Dictionary<string, string> assetOf, out int scriptCount)
        {
            var lib = new StoryLibrary();
            if (withLines)
            {
                if (File.Exists(LinesPath))
                {
                    lib.LoadLines(File.ReadAllText(LinesPath), "lines.csv");
                    assetOf["lines.csv"] = LinesPath;
                }
                else
                {
                    lib.Issues.Add(new StoryError("lines.csv", 0, $"line table not found at {LinesPath}"));
                }
            }

            var files = Directory.GetFiles(SearchRoot, "*.story", SearchOption.AllDirectories);
            foreach (var f in files)
            {
                string path = f.Replace('\\', '/');
                string name = Path.GetFileName(path);
                if (assetOf.ContainsKey(name)) Debug.LogWarning($"[Story] Two scripts named {name}; messages will be ambiguous ({path}).");
                assetOf[name] = path;
                lib.AddScript(name, File.ReadAllText(path));
            }
            scriptCount = files.Length;
            return lib;
        }

        /// <summary>P3a: ids (file names without extension) of the clips in Resources/StoryAudio.</summary>
        internal static HashSet<string> VoiceFileIds()
        {
            var set = new HashSet<string>();
            if (!Directory.Exists(StoryAudioPaths.AssetFolder)) return set;
            foreach (var f in Directory.GetFiles(StoryAudioPaths.AssetFolder))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (System.Array.IndexOf(StoryAudioPaths.Extensions, ext) >= 0) set.Add(Path.GetFileNameWithoutExtension(f));
            }
            return set;
        }

        /// <summary>P3a: does the line have a clip (audio column path under Resources, or StoryAudio/&lt;id&gt;)?</summary>
        internal static System.Func<LineEntry, bool> HasVoice(HashSet<string> voiceIds) => line =>
            voiceIds.Contains(line.Id) || (!string.IsNullOrEmpty(line.Audio) && Resources.Load<AudioClip>(line.Audio) != null);

        internal static TtsManifest LoadManifest() =>
            File.Exists(ManifestPath) ? TtsManifest.FromJson(File.ReadAllText(ManifestPath)) : new TtsManifest();

        // ------------------------------------------------------------------ Validate All Scripts

        [MenuItem("FarmSide/Tools/Validation/Story/Validate All Scripts")]
        public static void ValidateAllScripts()
        {
            var assetOf = new Dictionary<string, string>();   // file name in messages -> asset path (for Console pinging)
            var lib = LoadLibraryFromDisk(true, assetOf, out int scriptCount);

            var points = CollectPointIds();
            var issues = StoryValidator.Validate(lib, points.Count > 0 ? points : null, p => Resources.Load<AudioClip>(p) != null);

            // P2: routine tables
            var routine = LoadRoutine(issues, assetOf);
            var config = AssetDatabase.LoadAssetAtPath<NpcStatsConfig>(ConfigPath);
            routine.Validate(points.Count > 0 ? points : null, issues, config != null ? config.settings.sleepPoint : "bed");

            // P3a: rewards table, CSV encoding, voices
            if (File.Exists(RewardsPath))
            {
                RewardTable.Parse(File.ReadAllText(RewardsPath), "rewards.csv", issues);
                assetOf["rewards.csv"] = RewardsPath;
            }
            foreach (var f in Directory.GetFiles(DataFolder, "*.csv", SearchOption.AllDirectories))
            {
                string path = f.Replace('\\', '/');
                if (!TextEncodingCheck.IsValidUtf8(File.ReadAllBytes(path)))
                {
                    string name = Path.GetFileName(path);
                    assetOf[name] = path;
                    issues.Add(new StoryError(name, 0, TextEncodingCheck.Utf8Hint));
                }
            }
            var voiceIds = VoiceFileIds();
            issues.AddRange(VoiceCheck.Validate(lib.Lines, HasVoice(voiceIds), voiceIds, LoadManifest()));

            int errors = StoryValidator.CountErrors(issues);
            int warnings = issues.Count - errors;

            foreach (var e in issues)
            {
                Object context = assetOf.TryGetValue(e.File ?? "", out var assetPath) ? AssetDatabase.LoadMainAssetAtPath(assetPath) : null;
                if (e.IsError) Debug.LogError("[Story] " + e, context);
                else Debug.LogWarning("[Story] " + e, context);
            }

            var sb = new StringBuilder();
            sb.Append($"{scriptCount} script(s), {lib.Tasks.Count} task(s), {lib.Lines.Count} line(s) ({lib.InlineLines.Count} inline), " +
                      $"{routine.Schedule.Entries.Count} schedule slot(s), {voiceIds.Count} voice file(s)\n");
            sb.Append($"Errors: {errors}   Warnings: {warnings}\n");
            if (points.Count == 0) sb.Append("(NPCPoint check skipped: no NPCPoint in the open scenes)\n");
            else sb.Append($"(checked against {points.Count} NPCPoint(s) in the open scenes)\n");
            if (issues.Count > 0)
            {
                sb.Append('\n');
                int shown = 0;
                foreach (var e in issues)
                {
                    if (!e.IsError) continue;
                    if (shown++ >= 12) break;
                    sb.Append("✖ ").Append(e).Append('\n');
                }
                foreach (var e in issues)
                {
                    if (e.IsError) continue;
                    if (shown++ >= 12) break;
                    sb.Append("⚠ ").Append(e).Append('\n');
                }
                if (issues.Count > 12) sb.Append($"… {issues.Count - 12} more in the Console\n");
            }
            Debug.Log($"[Story] Validate All Scripts: {errors} error(s), {warnings} warning(s).");
            EditorUtility.DisplayDialog(errors == 0 ? "Story validation passed" : "Story validation failed", sb.ToString(), "OK");
        }

        static RoutineData LoadRoutine(List<StoryError> issues, Dictionary<string, string> assetOf)
        {
            var data = new RoutineData();
            if (File.Exists(SchedulePath)) { data.Schedule = Schedule.Parse(File.ReadAllText(SchedulePath), "schedule.csv", issues); assetOf["schedule.csv"] = SchedulePath; }
            if (File.Exists(RoutesPath)) { data.Routes = RouteTable.Parse(File.ReadAllText(RoutesPath), "routes.csv", issues); assetOf["routes.csv"] = RoutesPath; }
            if (File.Exists(ActivitiesPath)) { data.Activities = ActivityTable.Parse(File.ReadAllText(ActivitiesPath), "activities.csv", issues); assetOf["activities.csv"] = ActivitiesPath; }
            return data;
        }

        static HashSet<string> CollectPointIds()
        {
            var set = new HashSet<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var p in root.GetComponentsInChildren<NPCPoint>(true))
                        if (!string.IsNullOrEmpty(p.id)) set.Add(p.id);
            }
            return set;
        }

        // ------------------------------------------------------------------ Create Story Test Scene

        [MenuItem("FarmSide/Tools/Debug/Story/Create Story Test Scene")]
        public static void CreateStoryTestScene()
        {
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Story", $"{ScenePath} already exists.\nOverwrite it?", "Overwrite", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var npcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NpcPrefabPath);
            if (npcPrefab == null)
            {
                EditorUtility.DisplayDialog("Story", $"NPC prefab not found at {NpcPrefabPath}.\nRun FarmSide/Tools/Build/NPC/Build NPC Prefab first.", "OK");
                return;
            }
            var lines = AssetDatabase.LoadAssetAtPath<TextAsset>(LinesPath);
            var reactions = AssetDatabase.LoadAssetAtPath<TextAsset>(ReactionsPath);
            var day1 = AssetDatabase.LoadAssetAtPath<TextAsset>(Day1Path);   // P3b: replaces test_p2 (still in the folder: add it by hand)
            var scheduleCsv = AssetDatabase.LoadAssetAtPath<TextAsset>(SchedulePath);
            var routesCsv = AssetDatabase.LoadAssetAtPath<TextAsset>(RoutesPath);
            var activitiesCsv = AssetDatabase.LoadAssetAtPath<TextAsset>(ActivitiesPath);
            var rewardsCsv = AssetDatabase.LoadAssetAtPath<TextAsset>(RewardsPath);   // P3a
            foreach (var (asset, path) in new (Object, string)[]
                     { (lines, LinesPath), (reactions, ReactionsPath), (day1, Day1Path), (scheduleCsv, SchedulePath), (routesCsv, RoutesPath), (activitiesCsv, ActivitiesPath), (rewardsCsv, RewardsPath) })
                if (asset == null) Debug.LogWarning($"[Story] {path} not found / not imported as TextAsset. Assign it to NpcDirector by hand.");
            var config = AssetDatabase.LoadAssetAtPath<NpcStatsConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<NpcStatsConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
                Debug.Log($"[Story] Created {ConfigPath} with default values.");
            }

            EnsureFolder(SceneAssetFolder);
            var matGround = GetMaterial("Mat_Ground", new Color(0.45f, 0.55f, 0.4f));
            var matBlock = GetMaterial("Mat_Block", new Color(0.6f, 0.55f, 0.5f));
            var matPoint = GetMaterial("Mat_Point", new Color(0.25f, 0.5f, 1f));
            var matArea = GetMaterial("Mat_Area", new Color(1f, 0.8f, 0.25f));
            var matForbidden = GetMaterial("Mat_Forbidden", new Color(0.85f, 0.2f, 0.2f));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Light
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // Ground (30 x 30) + a wall, all under Ground_Root so the NavMeshSurface collects them.
            var groundRoot = new GameObject("Ground_Root");
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(groundRoot.transform, false);
            ground.transform.localScale = new Vector3(3f, 1f, 3f);
            ground.GetComponent<Renderer>().sharedMaterial = matGround;
            MakeBlock(groundRoot.transform, "Wall", new Vector3(1f, 1f, 5f), new Vector3(8f, 2f, 0.4f), matBlock);
            MakeBlock(groundRoot.transform, "Bed", new Vector3(-11f, 0.3f, 9f), new Vector3(2f, 0.6f, 1.2f), matBlock);
            MakeBlock(groundRoot.transform, "Stove", new Vector3(10f, 0.5f, 11.3f), new Vector3(1.2f, 1f, 0.8f), matBlock);
            MakeBlock(groundRoot.transform, "HideWall", new Vector3(2.5f, 1f, 11.3f), new Vector3(3f, 2f, 0.4f), matBlock);   // P2: hide from her view

            var surface = groundRoot.AddComponent<NavMeshSurface>();
            surface.agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID;   // Humanoid
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            // NPC points (outside Ground_Root: markers must not carve the NavMesh).
            var pointsRoot = new GameObject("NPCPoints").transform;
            MakePoint(pointsRoot, "bed", new Vector3(-9.5f, 0f, 9f), Vector3.left, matPoint);
            MakePoint(pointsRoot, "bed_side", new Vector3(-8f, 0f, 7.5f), new Vector3(1f, 0f, -1f), matPoint);
            MakePoint(pointsRoot, "kitchen_stove", new Vector3(10f, 0f, 10f), Vector3.forward, matPoint);
            // P2: faces the forbidden cellar (~5 m) during eat / read, so detection can be tested; HideWall blocks the view.
            MakePoint(pointsRoot, "dining_chair", new Vector3(6f, 0f, 9f), new Vector3(-1f, 0f, 1f), matPoint);
            MakePoint(pointsRoot, "field_a", new Vector3(-9f, 0f, -9f), Vector3.forward, matPoint);
            MakePoint(pointsRoot, "field_b", new Vector3(-3f, 0f, -9f), Vector3.forward, matPoint);
            MakePoint(pointsRoot, "coop", new Vector3(9f, 0f, -9f), Vector3.right, matPoint);
            MakePoint(pointsRoot, "door_cellar", new Vector3(4f, 0f, 12f), Vector3.forward, matPoint);
            MakePoint(pointsRoot, "forbidden_cellar", new Vector3(4f, 0f, 14f), Vector3.forward, matForbidden);
            // P2: route:yard
            MakePoint(pointsRoot, "yard_a", new Vector3(-4f, 0f, 1f), Vector3.right, matPoint);
            MakePoint(pointsRoot, "yard_b", new Vector3(4f, 0f, 1f), Vector3.back, matPoint);
            MakePoint(pointsRoot, "yard_c", new Vector3(0f, 0f, -4f), Vector3.left, matPoint);

            // Player trigger areas (AreaTrigger raises enter:<id> / exit:<id>).
            var areasRoot = new GameObject("Areas").transform;
            MakeArea(areasRoot, "field_a", new Vector3(-9f, 0f, -9f), new Vector3(4f, 2f, 4f), matArea);
            MakeArea(areasRoot, "field_b", new Vector3(-3f, 0f, -9f), new Vector3(4f, 2f, 4f), matArea);
            MakeArea(areasRoot, "kitchen", new Vector3(9f, 0f, 9.5f), new Vector3(5f, 2f, 4f), matArea);
            MakeArea(areasRoot, "coop", new Vector3(9f, 0f, -9f), new Vector3(4f, 2f, 4f), matArea);
            MakeArea(areasRoot, "forbidden_cellar", new Vector3(4f, 0f, 14f), new Vector3(6f, 2f, 4f), matForbidden);
            MakeArea(areasRoot, "door_cellar", new Vector3(4f, 0f, 10.8f), new Vector3(4f, 2f, 1.6f), matArea);   // P3b: day1 anomaly_cellar_door (enter:door_cellar)
            MakeArea(areasRoot, "exit_gate", new Vector3(-13.5f, 0f, 0f), new Vector3(2.5f, 2f, 4f), matForbidden);   // P2: near_exit

            // Game clock
            var clock = new GameObject("GameClock").AddComponent<GameClock>();
            clock.hour = 6f;                    // P3b: 06:00; the story moves the time (idle mode Fixed)
            clock.flowing = false;
            clock.gameMinutesPerSecond = 1f;

            // NPC
            var npc = (GameObject)PrefabUtility.InstantiatePrefab(npcPrefab, scene);
            npc.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
            var actor = npc.GetComponent<NpcActor>();
            if (actor == null) actor = npc.AddComponent<NpcActor>();

            // Desktop test player: root on the floor with a CharacterController, camera at eye height.
            var player = new GameObject("TestPlayer");
            player.tag = "Player";
            player.transform.SetPositionAndRotation(new Vector3(-2f, 0f, 2f), Quaternion.Euler(0f, -45f, 0f));
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            camGo.AddComponent<AudioListener>();
            player.AddComponent<DesktopTestPlayer>().head = camGo.transform;

            // Director (P2; replaces the P1 StoryRunner) + debug overlay
            var storyGo = new GameObject("Story");
            var director = storyGo.AddComponent<NpcDirector>();
            director.actor = actor;
            var scripts = new List<TextAsset>();
            if (reactions != null) scripts.Add(reactions);
            if (day1 != null) scripts.Add(day1);
            director.scripts = scripts.ToArray();
            director.lines = lines;
            director.schedule = scheduleCsv;
            director.routes = routesCsv;
            director.activities = activitiesCsv;
            director.rewards = rewardsCsv;
            director.config = config;
            // P3a/P3b: the story owns GameClock.flowing; Fixed = the clock only moves by clock jump (opening day); dinner switches to flow.
            director.controlClock = true;
            director.idleMode = IdleClockMode.Fixed;
            director.startClockFlow = false;
            director.clockMinutesPerSecond = 1f;
            director.startTask = "intro_wake";
            storyGo.AddComponent<StoryDebugOverlay>().director = director;

            // Bake and store the NavMesh next to the scene.
            surface.BuildNavMesh();
            string navPath = SceneAssetFolder + "/NavMesh-Ground_Root.asset";
            if (AssetDatabase.LoadMainAssetAtPath(navPath) != null) AssetDatabase.DeleteAsset(navPath);
            if (surface.navMeshData != null) AssetDatabase.CreateAsset(surface.navMeshData, navPath);
            else Debug.LogWarning("[Story] NavMesh bake produced no data; bake Ground_Root's NavMeshSurface by hand.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = storyGo;
            Debug.Log($"[Story] Story test scene created: {ScenePath}. Press Play; WASD + right mouse to move, F1 for the story panel.");
        }

        static void MakeBlock(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.position = pos;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static GameObject MakeVisual(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPos;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = mat;
            return cube;
        }

        static void MakePoint(Transform parent, string id, Vector3 pos, Vector3 forward, Material mat)
        {
            var go = new GameObject("Point_" + id);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(forward.normalized, Vector3.up));
            go.AddComponent<NPCPoint>().id = id;

            MakeVisual(go.transform, "Marker", new Vector3(0f, 0.03f, 0f), new Vector3(0.5f, 0.06f, 0.5f), mat);
            MakeVisual(go.transform, "Arrow", new Vector3(0f, 0.05f, 0.4f), new Vector3(0.1f, 0.06f, 0.35f), mat);

            var label = new GameObject("Label");
            label.transform.SetParent(go.transform, false);
            label.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            var tmp = label.AddComponent<TextMeshPro>();
            tmp.text = id;
            tmp.fontSize = 3f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.rectTransform.sizeDelta = new Vector2(4f, 0.6f);
            label.AddComponent<FaceCameraBillboard>();
        }

        static void MakeArea(Transform parent, string areaId, Vector3 floorCenter, Vector3 size, Material mat)
        {
            var go = new GameObject("Area_" + areaId);
            go.transform.SetParent(parent, false);
            go.transform.position = floorCenter + Vector3.up * (size.y * 0.5f);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            go.AddComponent<AreaTrigger>().areaId = areaId;
            MakeVisual(go.transform, "Pad", new Vector3(0f, -size.y * 0.5f + 0.01f, 0f), new Vector3(size.x, 0.02f, size.z), mat);
        }

        static Material GetMaterial(string name, Color color)
        {
            string path = $"{SceneAssetFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
