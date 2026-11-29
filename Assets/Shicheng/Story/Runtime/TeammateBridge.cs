using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// G: the ONE adapter between the story and the teammates' scene objects (Yunfan's Indoor, Zijian's Outdoor). It never
    /// references a teammate's C# type (a rename on their side cannot break our build): methods are called with
    /// SendMessage(..., DontRequireReceiver), objects are found by name / path, and only Unity / XRI / _Shared types are used.
    /// Created by itself after the first scene load (DontDestroyOnLoad); re-runs for <see cref="RetrySeconds"/> after every
    /// scene load, so Indoor / Outdoor / Finale / Shicheng_NPC work in any loading order.
    ///   1. NPCPoint ids that exist in our scene AND a teammate's (Yunfan's NPCPoints/door_in, kitchen_stove): NPCPoint.All
    ///      keeps whichever enabled last; the story always uses OURS (re-asserted every second, one log line per id).
    ///   2. Old door key: the grabbable key named like "OldDoorKey" (Finale scene, ours) is put on Zijian's
    ///      OldDoorKeyPedestal/OldDoorKeySpot (world position, the spot's up), kinematic while it settles, once, and only
    ///      while the player has never taken it. Missing key or spot: one Console warning.
    ///   3. Cellar hatch (Yunfan's Cellar/CellarHatch, a HingeJoint door; R2: it now carries an NPCDoorSensor, and then the
    ///      sensor drives it and we stand down; the rest of this item applies only to a hatch WITHOUT a sensor): when she heads
    ///      down / up the cellar stairs and the hatch is shut, its own hinge motor lifts it open (the joint limits give the
    ///      only open direction, 0..90 deg, so it can never swing into the floor; ~0.6 s); when she has left and the player is
    ///      not holding it, it is closed again. A hatch the player opened is never closed by us.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TeammateBridge : MonoBehaviour
    {
        public const float RetrySeconds = 10f;
        public const string OldKeySpotName = "OldDoorKeySpot";
        public const string OldKeySpotPath = "Zijian_Outdoor/Outdoor Structure/Exterior Maze/OldDoorKeyPedestal/OldDoorKeySpot";
        public const string CellarHatchName = "CellarHatch";
        public const string CellarHatchPath = "Indoor_Root/House/Cellar/CellarHatch";
        const string OldKeyItemId = "old_door_key";
        const string OldKeyPickup = "item_pickup:" + OldKeyItemId;

        static TeammateBridge instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("Shicheng Teammate Bridge");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<TeammateBridge>();
        }

        // ------------------------------------------------------------------ calls into teammates' components

        /// <summary>Yunfan's TeaCup.SetFull(bool) (full = visible tea + steam; false = empty, can be filled again).</summary>
        public static void SetCupFull(GameObject cup, bool full)
        {
            if (cup != null) cup.SendMessage("SetFull", full, SendMessageOptions.DontRequireReceiver);
        }

        // ------------------------------------------------------------------ loop

        float retryUntil, nextTry, nextPointCheck, nextActorScan;
        bool oldKeyDone, oldKeyTaken, warnedOldKey;
        readonly List<NPCPoint> ourDuplicates = new List<NPCPoint>();
        readonly HashSet<string> loggedDuplicates = new HashSet<string>();
        NpcActor actor;

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
            Arm();
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            StoryBus.Signal -= OnSignal;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Arm();

        void Arm()
        {
            retryUntil = Time.unscaledTime + RetrySeconds;
            nextTry = 0f;
        }

        void OnSignal(string id)
        {
            if (id == OldKeyPickup) oldKeyTaken = true;
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (now >= nextPointCheck)
            {
                nextPointCheck = now + 1f;
                ReassertOurPoints();
            }
            TickHatch();
            if (now > retryUntil || now < nextTry) return;
            nextTry = now + 0.5f;
            bool last = nextTry > retryUntil;
            ScanPoints();
            if (!oldKeyDone) TryPlaceOldKey(last);
            if (hatch == null) FindHatch(last);
        }

        // ------------------------------------------------------------------ 1. NPCPoint priority

        /// <summary>Our points: placed by StoryPointsSetup (StoryPointPlacement) or living in a Shicheng_* scene.</summary>
        public static bool IsOurPoint(NPCPoint p) =>
            p != null && (p.GetComponent<StoryPointPlacement>() != null || p.gameObject.scene.name.StartsWith("Shicheng", System.StringComparison.Ordinal));

        void ScanPoints()
        {
            var all = FindObjectsByType<NPCPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var ours = new Dictionary<string, NPCPoint>();
            foreach (var p in all)
                if (p != null && p.isActiveAndEnabled && !string.IsNullOrEmpty(p.id) && IsOurPoint(p)) ours[p.id] = p;
            foreach (var p in all)
            {
                if (p == null || string.IsNullOrEmpty(p.id) || IsOurPoint(p) || !ours.TryGetValue(p.id, out var mine)) continue;
                if (!ourDuplicates.Contains(mine)) ourDuplicates.Add(mine);
                if (loggedDuplicates.Add(p.id))
                    Debug.Log($"[Story] NPCPoint '{p.id}' exists twice: ours ({PathOf(mine.transform)}) and '{p.gameObject.scene.name}' " +
                              $"({PathOf(p.transform)}). The story uses ours.", mine);
            }
            ReassertOurPoints();
        }

        void ReassertOurPoints()
        {
            for (int i = ourDuplicates.Count - 1; i >= 0; i--)
            {
                var mine = ourDuplicates[i];
                if (mine == null) { ourDuplicates.RemoveAt(i); continue; }
                if (!mine.isActiveAndEnabled) continue;
                if (!NPCPoint.All.TryGetValue(mine.id, out var current) || current != mine) NPCPoint.All[mine.id] = mine;
            }
        }

        // ------------------------------------------------------------------ 2. old door key on the maze pedestal

        void TryPlaceOldKey(bool lastTry)
        {
            if (oldKeyTaken) { oldKeyDone = true; return; }
            var spot = FindInScenes(OldKeySpotName, "OldDoorKeyPedestal");
            var key = FindOldKey();
            if (spot == null || key == null)
            {
                if (lastTry && !warnedOldKey && (spot != null || key != null))
                {
                    warnedOldKey = true;
                    Debug.LogWarning(spot == null
                        ? $"[Story] Old door key found ({PathOf(key)}) but no '{OldKeySpotPath}' (Zijian's Outdoor not loaded?): the key stays where it is."
                        : $"[Story] '{OldKeySpotName}' found but no grabbable key named like 'OldDoorKey' (Finale scene; FarmSide/Tools/Build/Story/Add Old Door Key): nothing to put on the pedestal.");
                }
                return;
            }
            var grab = key.GetComponentInParent<XRBaseInteractable>();
            if (grab != null && grab.isSelected) { oldKeyDone = true; return; }   // in the player's hand: leave it
            oldKeyDone = true;
            StartCoroutine(PlaceOnSpot(key, spot));
        }

        IEnumerator PlaceOnSpot(Transform key, Transform spot)
        {
            var body = key.GetComponent<Rigidbody>();
            bool wasKinematic = body != null && body.isKinematic;
            if (body != null) body.isKinematic = true;
            key.rotation = Quaternion.FromToRotation(key.up, spot.up) * key.rotation;
            key.position = spot.position + spot.up * (HeightAboveBottom(key, spot.up) + 0.01f);
            Debug.Log($"[Story] old door key put on the maze pedestal ({PathOf(spot)}).", key);
            yield return new WaitForSeconds(0.3f);
            yield return new WaitForFixedUpdate();
            if (body != null && !wasKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = false;
            }
        }

        /// <summary>A grabbable (Rigidbody) object recognised as old_door_key (name contains OldDoorKey; pedestal / spot excluded).</summary>
        static Transform FindOldKey()
        {
            var catalog = ItemCatalog.Active;
            foreach (var body in FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (body != null && ItemRules.Normalize(body.name).Contains("olddoorkey") && catalog.Is(body.gameObject, OldKeyItemId))
                    return body.transform;
            return null;
        }

        static float HeightAboveBottom(Transform t, Vector3 up)
        {
            bool any = false;
            float min = float.MaxValue;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled) continue;
                var b = r.bounds;
                foreach (var corner in Corners(b))
                {
                    float d = Vector3.Dot(corner - t.position, up);
                    if (d < min) min = d;
                }
                any = true;
            }
            return any ? Mathf.Max(0f, -min) : 0.02f;
        }

        static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
        }

        // ------------------------------------------------------------------ 3. cellar hatch

        /// <summary>She is this close (horizontal, m) to the hatch on her way down / up: open it.</summary>
        public const float HatchOpenRange = 2.5f;
        /// <summary>She is this far (horizontal, m) and not on the stairs: close the hatch we opened.</summary>
        public const float HatchCloseRange = 3.5f;
        /// <summary>Hinge motor speed (deg/s): 90 deg in about 0.6 s.</summary>
        public const float HatchSpeed = 150f;

        Transform hatch;
        HingeJoint hatchJoint;
        Rigidbody hatchBody;
        XRBaseInteractable hatchGrab;
        bool hatchOpenedByUs, hatchWarned;
        int hatchDrive;   // +1 opening, -1 closing, 0 idle
        float hatchDriveUntil;

        void FindHatch(bool last)
        {
            hatch = FindInScenes(CellarHatchName, "Cellar");
            if (hatch == null)
            {
                if (last && !hatchWarned)
                {
                    hatchWarned = true;
                    Debug.LogWarning($"[Story] cellar hatch '{CellarHatchName}' not found ({CellarHatchPath}): she gets no help with the hatch.");
                }
                return;
            }
            // R2: Yunfan's NPCDoorSensor opens it by rotating the leaf itself; a second driver (our hinge motor) would fight it.
            if (hatch.GetComponent<NPCDoorSensor>() != null) return;
            hatchJoint = hatch.GetComponent<HingeJoint>();
            hatchBody = hatch.GetComponent<Rigidbody>();
            hatchGrab = hatch.GetComponent<XRBaseInteractable>();
            if (hatchJoint == null && !hatchWarned)
            {
                hatchWarned = true;
                Debug.LogWarning($"[Story] {PathOf(hatch)} has no HingeJoint: she walks through the closed hatch (Yunfan: door sensor with a fixed opening direction).", hatch);
            }
        }

        void TickHatch()
        {
            if (hatch == null || hatchJoint == null) return;
            if (hatchDrive != 0) { DriveHatch(); return; }
            if (actor == null && Time.unscaledTime >= nextActorScan)
            {
                nextActorScan = Time.unscaledTime + 2f;
                actor = FindFirstObjectByType<NpcActor>();
            }
            if (actor == null || !actor.isActiveAndEnabled) return;
            bool playerHolds = hatchGrab != null && hatchGrab.isSelected;
            if (playerHolds) { hatchOpenedByUs = false; return; }   // the player has it: never fight them

            Vector3 h = hatch.position, n = actor.transform.position;
            float horizontal = new Vector2(n.x - h.x, n.z - h.z).magnitude;
            bool below = n.y < h.y - 0.5f;
            var agent = actor.GetComponent<NavMeshAgent>();
            bool hasPath = agent != null && agent.enabled && agent.isOnNavMesh && agent.hasPath;
            bool goingDown = hasPath && agent.destination.y < h.y - 1f && !below;
            bool goingUp = hasPath && agent.destination.y > h.y - 0.5f && below;
            bool closed = hatchJoint.angle < 10f;

            if (closed && !hatchOpenedByUs && horizontal < HatchOpenRange && (goingDown || goingUp))
            {
                hatchOpenedByUs = true;
                StartDrive(+1);
            }
            else if (hatchOpenedByUs && !closed && horizontal > HatchCloseRange && !below)
            {
                hatchOpenedByUs = false;
                StartDrive(-1);
            }
        }

        void StartDrive(int direction)
        {
            hatchDrive = direction;
            hatchDriveUntil = Time.unscaledTime + 1.5f;
            hatchJoint.useMotor = true;
            hatchJoint.motor = new JointMotor { targetVelocity = direction * HatchSpeed, force = 4000f, freeSpin = false };
            if (hatchBody != null) hatchBody.WakeUp();
        }

        void DriveHatch()
        {
            float angle = hatchJoint.angle;
            bool there = hatchDrive > 0 ? angle >= hatchJoint.limits.max - 3f : angle <= hatchJoint.limits.min + 1f;
            bool grabbed = hatchGrab != null && hatchGrab.isSelected;
            if (!there && !grabbed && Time.unscaledTime < hatchDriveUntil) return;
            hatchJoint.useMotor = false;
            if (hatchBody != null) hatchBody.angularVelocity = Vector3.zero;
            hatchDrive = 0;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>First transform with this name in the loaded scenes (inactive ones too), preferring one whose parent path contains the hint.</summary>
        static Transform FindInScenes(string name, string pathHint)
        {
            Transform fallback = null;
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name != name) continue;
                        if (string.IsNullOrEmpty(pathHint) || PathOf(t).Contains(pathHint)) return t;
                        if (fallback == null) fallback = t;
                    }
            }
            return fallback;
        }

        public static string PathOf(Transform t)
        {
            if (t == null) return "";
            string path = t.name;
            for (var p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
            return path;
        }
    }
}
