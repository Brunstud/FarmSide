using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FarmSide.Finale.EditorTools
{
    /// <summary>
    /// Builds Finale_Root/Generated (always rebuilt from FinaleConfig):
    ///   Architecture  - Floor, Ceiling, Walls (with both doorways and the name wall panel), hazard Stripes,
    ///                   WallPilasters, IBeams and the two ceiling PipeRuns (prefab instances).
    ///   Props/&lt;cat&gt;    - Pillars, Niches (with SpawnAnchors) and every non-detail FinaleConfig.props placement.
    ///   Details       - floor details (robot parts, oil stains, drains), standby LEDs, NameWall, WallMessages.
    ///   Doors         - door frames, ReturnDoor (warm, starts dark), ExitDoor (cold white), EntryBarrier.
    /// The only Lights are the two door point lights. Only the doors, the LEDs (and the runtime wrist tag) glow.
    /// Also: Validate Finale Layout (after baking the NavMesh) and scene statistics.
    /// </summary>
    internal static class FinaleSceneBuilder
    {
        const string ArchMeshFolder = FinaleMenus.FinaleFolder + "/Meshes";
        const int NotWalkableArea = 1;

        internal class Result
        {
            public GlowDoor ReturnDoor, ExitDoor;
            public EntryBarrier Barrier;
            public NameWall NameWall;
            public WallMessages Messages;
            public readonly List<string> Missing = new List<string>();
        }

        public static Result Build(Transform root, Transform generated, FinaleConfig cfg, FinaleAssets.Set mats)
        {
            var result = new Result();
            FinaleMenus.EnsureFolder(ArchMeshFolder);
            var arch = Child(generated, "Architecture");
            var props = Child(generated, "Props");
            var details = Child(generated, "Details");
            var doors = Child(generated, "Doors");

            BuildArchitecture(arch, cfg, mats);
            BuildRepeating(arch, cfg, result);

            // pillars and niches
            var structure = Child(props, "Structure");
            int i = 0;
            foreach (var p in cfg.pillarPositions)
            {
                var go = Instance("Pillar", structure, new Vector3(p.x, 0f, p.y), 0f, result);
                if (go != null)
                {
                    go.name = "Pillar_" + (++i);
                    go.transform.localScale = new Vector3(1f, cfg.ceilingHeight / 4f, 1f);
                }
            }
            var walls = Child(props, "Walls");
            i = 0;
            foreach (float z in cfg.nicheZ)
            {
                var go = Instance("Niche", walls, new Vector3(-cfg.roomWidth * 0.5f, 0f, z), 90f, result);
                if (go != null) go.name = "Niche_" + (++i);
            }

            // placed props and details
            foreach (var pl in cfg.props)
            {
                if (string.IsNullOrEmpty(pl.prefab)) continue;
                string cat = FinaleProps.Category(pl.prefab);
                var parent = FinaleProps.IsDetail(pl.prefab) ? Child(details, cat) : Child(props, cat);
                var go = Instance(pl.prefab, parent, pl.position, 0f, result);
                if (go == null) continue;
                go.transform.localRotation = Quaternion.Euler(pl.euler);
                go.transform.localScale = Vector3.one * (pl.scale > 0f ? pl.scale : 1f);
            }

            BuildDoors(doors, cfg, mats, result);

            // clues
            var wallGo = Child(details, "NameWall").gameObject;
            result.NameWall = wallGo.AddComponent<NameWall>();
            result.NameWall.config = cfg;
            result.NameWall.roomRoot = root;
            result.NameWall.audioSource = Audio(wallGo);
            var msgGo = Child(details, "Messages").gameObject;
            result.Messages = msgGo.AddComponent<WallMessages>();
            result.Messages.config = cfg;
            result.Messages.roomRoot = root;
            return result;
        }

        // ================================================================== architecture

        static void BuildArchitecture(Transform arch, FinaleConfig cfg, FinaleAssets.Set mats)
        {
            float w = cfg.roomWidth, l = cfg.roomLength, h = cfg.ceilingHeight, t = cfg.wallThickness, hw = w * 0.5f;
            float ex = cfg.entryDoorCenterX, edw = cfg.entryDoorWidth * 0.5f, edh = cfg.entryDoorHeight;
            float xdw = cfg.ExitDoorWidth * 0.5f, xdh = cfg.ExitDoorHeight;

            // floor (walkable) and ceiling (never walkable)
            Slabs(arch, "Floor", mats.Floor, 2f, true, new[] { (new Vector3(-hw - t, -t, -t), new Vector3(hw + t, 0f, l + t)) });
            var ceiling = Slabs(arch, "Ceiling", mats.Floor, 2f, true, new[] { (new Vector3(-hw - t, h, -t), new Vector3(hw + t, h + t, l + t)) });
            ceiling.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
            var mod = ceiling.AddComponent<NavMeshModifier>();
            mod.overrideArea = true;
            mod.area = NotWalkableArea;

            // walls with both doorways and the name wall panel (one object, one box collider per slab)
            var slabs = new List<(Vector3, Vector3)>
            {
                (new Vector3(-hw - t, 0f, -t), new Vector3(-hw, h, l + t)),     // left
                (new Vector3(hw, 0f, -t), new Vector3(hw + t, h, l + t)),       // right
            };
            AddWallWithHole(slabs, -t, 0f, -hw, hw, h, ex - edw, ex + edw, edh);
            AddWallWithHole(slabs, l, l + t, -hw, hw, h, -xdw, xdw, xdh);
            if (cfg.nameWallSurfaceX > -hw + 0.005f)
                slabs.Add((new Vector3(-hw, 0f, cfg.nameWallZMin), new Vector3(cfg.nameWallSurfaceX, 2.4f, cfg.nameWallZMax)));
            Slabs(arch, "Walls", mats.Concrete, 2f, true, slabs.ToArray());

            // hazard stripe band (visual only)
            float y0 = cfg.stripeBottom, y1 = cfg.stripeTop, d = 0.01f;
            var bands = new List<(Vector3, Vector3)>
            {
                (new Vector3(-hw, y0, 0f), new Vector3(-hw + d, y1, l)),
                (new Vector3(hw - d, y0, 0f), new Vector3(hw, y1, l)),
                (new Vector3(-hw, y0, 0f), new Vector3(ex - edw - 0.15f, y1, d)),    // stops at the door frame
                (new Vector3(ex + edw + 0.15f, y0, 0f), new Vector3(hw, y1, d)),
                (new Vector3(-hw, y0, l - d), new Vector3(-xdw - 0.15f, y1, l)),
                (new Vector3(xdw + 0.15f, y0, l - d), new Vector3(hw, y1, l)),
            };
            bands.RemoveAll(b => b.Item2.x - b.Item1.x < 0.02f);
            Slabs(arch, "Stripes", mats.Hazard, 0.5f, false, bands.ToArray());
        }

        static void AddWallWithHole(List<(Vector3, Vector3)> slabs, float z0, float z1, float x0, float x1, float h, float hx0, float hx1, float hh)
        {
            if (hx0 - x0 > 0.001f) slabs.Add((new Vector3(x0, 0f, z0), new Vector3(hx0, h, z1)));
            if (x1 - hx1 > 0.001f) slabs.Add((new Vector3(hx1, 0f, z0), new Vector3(x1, h, z1)));
            if (h - hh > 0.001f) slabs.Add((new Vector3(hx0, hh, z0), new Vector3(hx1, h, z1)));
        }

        /// <summary>One GameObject at the room origin: a mesh of boxes in room space (continuous UVs) + a BoxCollider per box.</summary>
        static GameObject Slabs(Transform parent, string name, Material mat, float tile, bool colliders, (Vector3 min, Vector3 max)[] boxes)
        {
            var mb = new MeshBuilder();
            foreach (var b in boxes) mb.BoxMinMax(mat, b.min, b.max, tile);
            var mesh = MeshBuilder.Save(mb.Build("Arch_" + name, out var used), $"{ArchMeshFolder}/Arch_{name}.asset");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = used;
            r.shadowCastingMode = colliders ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (colliders)
                foreach (var b in boxes)
                {
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = (b.min + b.max) * 0.5f;
                    bc.size = b.max - b.min;
                }
            else
                go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            FinaleProps.SetStatic(go, colliders);
            return go;
        }

        static void BuildRepeating(Transform arch, FinaleConfig cfg, Result result)
        {
            float w = cfg.roomWidth, l = cfg.roomLength, h = cfg.ceilingHeight, hw = w * 0.5f;
            float step = Mathf.Max(1f, cfg.pilasterSpacing);
            var pil = Child(arch, "Pilasters");
            float yScale = h / 4f;

            // side walls
            for (float z = step; z < l - 0.5f; z += step)
            {
                if (!NearNicheOrNameWall(z, cfg)) Scaled(Instance("WallPilaster", pil, new Vector3(-hw, 0f, z), 90f, result), yScale);
                Scaled(Instance("WallPilaster", pil, new Vector3(hw, 0f, z), -90f, result), yScale);
            }
            // end walls
            float doorClear = cfg.entryDoorWidth * 0.5f + 0.15f + 0.45f;
            float exitClear = cfg.ExitDoorWidth * 0.5f + 0.15f + 0.45f;
            for (float x = -hw + step * 0.5f; x < hw - 0.5f; x += step)
            {
                if (Mathf.Abs(x - cfg.entryDoorCenterX) > doorClear) Scaled(Instance("WallPilaster", pil, new Vector3(x, 0f, 0f), 0f, result), yScale);
                if (Mathf.Abs(x) > exitClear) Scaled(Instance("WallPilaster", pil, new Vector3(x, 0f, l), 180f, result), yScale);
            }

            // ceiling beams across X
            var beams = Child(arch, "Beams");
            for (float z = cfg.beamStartZ; z < l; z += Mathf.Max(0.5f, cfg.beamSpacing))
            {
                var b = Instance("IBeam", beams, new Vector3(0f, h, z), 0f, result);
                if (b != null) b.transform.localScale = new Vector3(w / 15f, 1f, 1f);
            }

            // ceiling pipe runs along Z (3 m segments)
            var pipes = Child(arch, "CeilingPipes");
            foreach (float x in cfg.ceilingPipeX)
                for (float z = 0f; z < l - 0.01f; z += 3f)
                    Instance("PipeRun", pipes, new Vector3(x, cfg.ceilingPipeY, z), 0f, result);
        }

        static bool NearNicheOrNameWall(float z, FinaleConfig cfg)
        {
            if (z > cfg.nameWallZMin - 0.3f && z < cfg.nameWallZMax + 0.3f) return true;
            foreach (float n in cfg.nicheZ)
                if (Mathf.Abs(z - n) < 0.6f + 0.25f) return true;
            return false;
        }

        static void Scaled(GameObject go, float yScale)
        {
            if (go != null) go.transform.localScale = new Vector3(1f, yScale, 1f);
        }

        // ================================================================== doors

        static void BuildDoors(Transform doors, FinaleConfig cfg, FinaleAssets.Set mats, Result result)
        {
            float l = cfg.roomLength, t = cfg.wallThickness;
            float ex = cfg.entryDoorCenterX, ew = cfg.entryDoorWidth, eh = cfg.entryDoorHeight;
            float xw = cfg.ExitDoorWidth, xh = cfg.ExitDoorHeight;

            // ---- entry: frame, warm return door (dark until lit), barrier ----
            var entry = Child(doors, "EntryDoorway");
            var frame = Instance("DoorFrame", entry, new Vector3(ex, 0f, 0f), 0f, result);
            if (frame != null) { frame.name = "DoorFrame_Entry"; frame.transform.localScale = new Vector3(ew / 1.2f, eh / 2.2f, 1f); }
            result.ReturnDoor = Door(entry, "ReturnDoor", true, new Vector3(ex, 0f, 0f), ew, eh, -t * 0.5f, 0.6f,
                new Vector3(0f, eh * 0.5f, -t * 0.5f), new Vector3(ew, eh, t * 0.5f), mats.DoorReturn, cfg);

            var barrierGo = new GameObject("EntryBarrier");
            barrierGo.transform.SetParent(entry, false);
            barrierGo.transform.localPosition = new Vector3(ex, 0f, 0f);
            var barrierBox = barrierGo.AddComponent<BoxCollider>();
            barrierBox.center = new Vector3(0f, eh * 0.5f, -t * 0.5f);
            barrierBox.size = new Vector3(ew, eh, t);
            barrierGo.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            result.Barrier = barrierGo.AddComponent<EntryBarrier>();
            result.Barrier.config = cfg;
            result.Barrier.barrier = barrierBox;
            result.Barrier.audioSource = Audio(barrierGo);

            // ---- exit: frame, cold white door ----
            var exit = Child(doors, "ExitDoorway");
            var exitFrame = Instance("DoorFrame", exit, new Vector3(0f, 0f, l), 180f, result);
            if (exitFrame != null) { exitFrame.name = "DoorFrame_Exit"; exitFrame.transform.localScale = new Vector3(xw / 1.2f, xh / 2.2f, 1f); }
            result.ExitDoor = Door(exit, "ExitDoor", false, new Vector3(0f, 0f, l), xw, xh, t * 0.5f, -0.6f,
                new Vector3(0f, xh * 0.5f, t * 0.75f), new Vector3(xw, xh, t * 0.5f), mats.DoorExit, cfg);
        }

        /// <summary>Glow plane (faces the room) + point light + blocker; GlowDoor on the parent. planeZ / lightZ are local to the door (room z of the wall).</summary>
        static GlowDoor Door(Transform parent, string name, bool isReturn, Vector3 at, float width, float height, float planeZ, float lightZ,
            Vector3 blockCenter, Vector3 blockSize, Material glowMat, FinaleConfig cfg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;

            var plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
            plane.name = "Glow";
            Object.DestroyImmediate(plane.GetComponent<Collider>());
            plane.transform.SetParent(go.transform, false);
            plane.transform.localPosition = new Vector3(0f, height * 0.5f, planeZ);
            plane.transform.localRotation = isReturn ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;   // quad faces -Z: turn the entry one toward +Z
            plane.transform.localScale = new Vector3(width, height, 1f);
            var r = plane.GetComponent<MeshRenderer>();
            r.sharedMaterial = glowMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, height * 0.55f, lightZ);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = isReturn ? cfg.returnDoorColor : cfg.exitDoorColor;
            light.intensity = cfg.doorLightIntensity;
            light.range = Mathf.Min(cfg.doorLightRange, 3.5f);
            light.shadows = LightShadows.None;
            light.enabled = !isReturn;

            var blockGo = new GameObject("Blocker");
            blockGo.transform.SetParent(go.transform, false);
            var box = blockGo.AddComponent<BoxCollider>();
            box.center = blockCenter;
            box.size = blockSize;
            box.enabled = !isReturn;
            blockGo.AddComponent<NavMeshModifier>().ignoreFromBuild = true;

            var door = go.AddComponent<GlowDoor>();
            door.config = cfg;
            door.isReturnDoor = isReturn;
            door.glow = r;
            door.doorLight = light;
            door.blocker = box;
            if (isReturn) door.audioSource = Audio(go);
            return door;
        }

        // ================================================================== helpers

        internal static Transform Child(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t != null) return t;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static GameObject Instance(string prefab, Transform parent, Vector3 localPos, float yaw, Result result)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(FinaleProps.PathOf(prefab));
            if (asset == null)
            {
                if (!result.Missing.Contains(prefab)) result.Missing.Add(prefab);
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        internal static AudioSource Audio(GameObject go)
        {
            var a = go.GetComponent<AudioSource>();
            if (a == null) a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = false;
            a.spatialBlend = 1f;
            a.volume = 0.5f;
            a.minDistance = 1f;
            a.maxDistance = 15f;
            a.rolloffMode = AudioRolloffMode.Logarithmic;
            return a;
        }

        // ================================================================== statistics

        /// <summary>Objects and triangles of the whole scene and of Generated (edit time; runtime robots / text not included).</summary>
        public static string Stats(Scene scene, Transform generated, out int sceneObjects, out int sceneTriangles)
        {
            sceneObjects = 0;
            sceneTriangles = 0;
            foreach (var go in scene.GetRootGameObjects())
            {
                sceneObjects += go.GetComponentsInChildren<Transform>(true).Length;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) sceneTriangles += MeshBuilder.Triangles(mf.sharedMesh);
            }
            int genObjects = generated != null ? generated.GetComponentsInChildren<Transform>(true).Length : 0;
            int genTris = 0;
            if (generated != null)
                foreach (var mf in generated.GetComponentsInChildren<MeshFilter>(true)) genTris += MeshBuilder.Triangles(mf.sharedMesh);
            int lights = generated != null ? generated.GetComponentsInChildren<Light>(true).Length : 0;
            return $"场景物体 {sceneObjects}（Generated {genObjects}），三角形 {sceneTriangles:N0}（Generated {genTris:N0}），Generated 下 Light {lights} 盏";
        }

        // ================================================================== validation (after baking)

        [MenuItem("FarmSide/Finale/Validate Finale Layout (after Bake)")]
        public static void Validate()
        {
            var cfg = FinaleMenus.GetOrCreateConfig();
            var rootGo = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "Finale_Root");
            if (rootGo == null)
            {
                EditorUtility.DisplayDialog("Validate Finale Layout", "活动场景里没有 Finale_Root（先打开 Shicheng_Finale）。", "OK");
                return;
            }
            var root = rootGo.transform;
            Physics.SyncTransforms();
            var sb = new StringBuilder();
            bool ok = true;
            Vector3 W(float x, float y, float z) => root.TransformPoint(new Vector3(x, y, z));

            // 1. connected: from just outside the safe zone to the exit point
            Vector3 from = W(cfg.entryDoorCenterX, 0f, cfg.safeZoneDepth + 1.2f), to = W(cfg.exitPoint.x, 0f, cfg.exitPoint.z);
            bool hasFrom = NavMesh.SamplePosition(from, out var hf, 1.5f, NavMesh.AllAreas);
            bool hasTo = NavMesh.SamplePosition(to, out var ht, 1.5f, NavMesh.AllAreas);
            var path = new NavMeshPath();
            bool connected = hasFrom && hasTo && NavMesh.CalculatePath(hf.position, ht.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            ok &= connected;
            sb.AppendLine(connected ? "✔ 入口区到出口连通" : (hasFrom && hasTo ? "✘ 入口区到出口不连通" : "✘ 找不到 NavMesh（先 Bake）"));

            // 2. straight routes >= routeCheckWidth
            var generated = root.Find("Generated");
            foreach (float x in cfg.routeCheckX)
            {
                string blocker = null;
                for (float z = cfg.safeZoneDepth + 0.8f; z <= cfg.roomLength - 1.5f && blocker == null; z += 0.5f)
                {
                    Vector3 p = W(x, 0f, z);
                    foreach (var c in Physics.OverlapCapsule(p + Vector3.up * 0.3f, p + Vector3.up * 1.9f, cfg.routeCheckWidth * 0.5f, ~0, QueryTriggerInteraction.Ignore))
                        if (generated != null && c.transform.IsChildOf(generated)) { blocker = $"{c.name} @ z {z:0.0}"; break; }
                }
                bool clear = blocker == null && !NavMesh.Raycast(W(x, 0f, cfg.safeZoneDepth + 0.8f), W(x, 0f, cfg.roomLength - 1.5f), out _, NavMesh.AllAreas);
                ok &= clear;
                sb.AppendLine(clear ? $"✔ 通路 x = {x}：宽 ≥ {cfg.routeCheckWidth} m，全程在 NavMesh 上"
                                    : $"✘ 通路 x = {x} 被挡：{blocker ?? "NavMesh 在这条线上断开"}");
            }

            // 3. the safe zone is not on the NavMesh
            int onMesh = 0, samples = 0;
            for (float x = -cfg.roomWidth * 0.5f + 0.6f; x < cfg.roomWidth * 0.5f - 0.5f; x += 1f)
            for (float z = 0.3f; z < cfg.safeZoneDepth - 0.2f; z += 0.8f)
            {
                samples++;
                if (NavMesh.SamplePosition(W(x, 0f, z), out var hit, 0.15f, NavMesh.AllAreas)) onMesh++;
            }
            ok &= onMesh == 0;
            sb.AppendLine(onMesh == 0 ? $"✔ SafeZone 不在 NavMesh 上（{samples} 个采样点）" : $"✘ SafeZone 里有 {onMesh}/{samples} 个采样点在 NavMesh 上（检查 SafeZone 的 NavMeshModifierVolume 后重新 Bake）");

            // 4. 5 m around the entrance / exit: no free-standing props
            foreach (var (label, pt, r) in new[] { ("入口", cfg.entrancePoint, cfg.entranceClearRadius), ("出口", cfg.exitPoint, cfg.exitClearRadius) })
            {
                var near = new List<string>();
                var props = generated != null ? generated.Find("Props") : null;
                var wallProps = props != null ? props.Find("Walls") : null;   // niches / pegboard are part of the walls
                if (props != null)
                    foreach (var c in Physics.OverlapSphere(W(pt.x, 1f, pt.z), r, ~0, QueryTriggerInteraction.Ignore))
                        if (c.transform.IsChildOf(props) && (wallProps == null || !c.transform.IsChildOf(wallProps)))
                        {
                            Vector3 cp = c.ClosestPoint(W(pt.x, 1f, pt.z));
                            if (FinalePlayer.Flat(cp, W(pt.x, 0f, pt.z)) < r) near.Add(c.name);
                        }
                ok &= near.Count == 0;
                sb.AppendLine(near.Count == 0 ? $"✔ {label} {r} m 内没有障碍物" : $"✘ {label} {r} m 内有：{string.Join(", ", near.Distinct())}");
            }

            sb.AppendLine();
            sb.AppendLine(Stats(SceneManager.GetActiveScene(), generated, out _, out _));
            Debug.Log("[Finale] Validate Finale Layout\n" + sb);
            EditorUtility.DisplayDialog(ok ? "Validate Finale Layout：通过" : "Validate Finale Layout：有问题", sb.ToString(), "OK");
        }
    }
}
