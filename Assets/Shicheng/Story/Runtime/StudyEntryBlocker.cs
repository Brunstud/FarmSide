using System.Collections;
using System.Collections.Generic;
using FarmSide.Finale;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// Keeps the player's BODY out of her study while it is sealed (<see cref="StudyGate"/>: Day 1, and Day 2 until the night
    /// investigation hands over the key). No scene / prefab change: the component creates itself after the first scene load
    /// (GetOrAdd, DontDestroyOnLoad) and only reads the door's transform / bounds.
    ///   1. Box: an invisible solid BoxCollider over the doorway (Indoor_Root/House/Study/StudyDoor: door width + <see cref="WidthPad"/>,
    ///      <see cref="BoxHeight"/> m high, <see cref="BoxThickness"/> m thick), on a layer that collides with the rig's layer. Enabled only
    ///      while sealed and the player is outside; her colliders are ignored (Physics.IgnoreCollision) so she walks through it, and
    ///      being a runtime collider it is never baked into the NavMesh. Needs the rig's CharacterController.
    ///   2. Teleport: a select filter on every XRI teleportation interactable refuses a landing inside the study zone (the same
    ///      "invalid point" look as any other bad landing; no message).
    ///   3. Eject: the head inside the study zone while sealed (leaning in, pushed in, no CharacterController) = 0.3 s fade to black,
    ///      the rig is moved <see cref="SafeDistance"/> m outside the door (FinalePlayer.TeleportTo), fade in. No new line: the existing
    ///      reactions.story study reactions still fire on enter:study.
    ///   4. The door leaf and the bookcase door are kinematic with their XRGrabInteractable off until Yunfan's KeyLock / Reveal release
    ///      them, so they cannot be pulled open (verified in StudyDoor.prefab / SecretDoor.prefab, nothing to add here).
    /// S-B: every time the sealed door stops the player (pressed against the box, or walking into it; an eject too) the player's inner
    /// voice speaks, at most once per <see cref="StudyGate.ThoughtCooldown"/> s: <see cref="StudyGate.ThoughtSealed"/> on Day 1 / Day 2
    /// before the evening, the fireside words <see cref="ThinkLineId"/> while <c>d2.study_blocked</c> (set by day2.story, cleared by
    /// d2_leave). Safety: when that key is true but neither d2_fireside nor d2_leave is the running story task for <see cref="ClearGrace"/> s
    /// the component clears it itself. Day 3+: not sealed here; the door itself is Yunfan's KeyLock (StudyDoor.prefab).
    /// Editor only: FarmSide/Tools/Debug/Unlock Study (EditorPrefs <see cref="DebugPref"/>) turns the whole thing off.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StudyEntryBlocker : MonoBehaviour
    {
        public const string BlockKey = "d2.study_blocked";
        public const string DoorPath = "Indoor_Root/House/Study/StudyDoor";
        public const string ZoneKey = "player.in.study";
        public const string ZoneId = "study";
        /// <summary>EditorPrefs bool of the debug switch (Editor menu FarmSide/Tools/Debug/Unlock Study).</summary>
        public const string DebugPref = "FarmSide.Debug.UnlockStudy";
        // Inner voice, uneasy, quiet: "...Not now. I shouldn't leave her alone." (defined in lines.csv)
        public const string ThinkLineId = "P_d2_study_blocked";
        public const float ThinkDistance = 1.2f, ThinkCooldown = 8f, FadeSeconds = 0.3f, ClearGrace = 3f, SafeDistance = 1.0f;
        /// <summary>The blocker box: door width plus this (m); at least this high / thick (m).</summary>
        public const float WidthPad = 0.4f, BoxHeight = 2.2f, BoxThickness = 0.3f;

        static StudyEntryBlocker instance;
        static bool sealedNow;

        /// <summary>True while the study is closed to the player's body (read by the teleport filter).</summary>
        public static bool IsSealed => sealedNow;

        /// <summary>Editor-only debug switch; always false in a build.</summary>
        public static bool DebugUnlock
        {
            get
            {
#if UNITY_EDITOR
                if (Time.realtimeSinceStartup >= debugNextRead)
                {
                    debugNextRead = Time.realtimeSinceStartup + 1f;
                    debugCached = UnityEditor.EditorPrefs.GetBool(DebugPref, false);
                }
                return debugCached;
#else
                return false;
#endif
            }
        }
#if UNITY_EDITOR
        static float debugNextRead;
        static bool debugCached;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            sealedNow = false;
#if UNITY_EDITOR
            debugNextRead = 0f;
            debugCached = false;
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => GetOrAdd();

        /// <summary>The one blocker (created on first use).</summary>
        public static StudyEntryBlocker GetOrAdd()
        {
            if (instance != null) return instance;
            var go = new GameObject("Shicheng Study Entry Blocker");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<StudyEntryBlocker>();
            return instance;
        }

        NpcDirector director;
        NpcActor actor;
        BoxCollider box;
        float nextScan, nextThink, nextIgnore, nextFilterScan, staleSince = -1f;
        bool warnedNoDoor, teleporting, wasActive;
        Vector3 lastOutsideFeet, lastOutsideForward = Vector3.forward;
        bool hasOutside;
        float lastBoxDistance = float.PositiveInfinity;   // S-B: previous frame, to tell "walking into it" from "standing near it"
        // the door's footprint, measured while it is closed
        GameObject doorObject;
        Vector3 doorCenter, doorAxis = Vector3.forward;
        float doorFloorY;
        readonly HashSet<Collider> ignored = new HashSet<Collider>();
        readonly List<Collider> scratch = new List<Collider>();
        readonly HashSet<BaseTeleportationInteractable> filtered = new HashSet<BaseTeleportationInteractable>();
        readonly TeleportFilter filter = new TeleportFilter();

        public bool BoxActive => box != null && box.enabled;

        void Update()
        {
            if (director == null || actor == null)
            {
                if (Time.unscaledTime >= nextScan)
                {
                    nextScan = Time.unscaledTime + 1f;
                    if (director == null) director = FindFirstObjectByType<NpcDirector>();
                    if (actor == null) actor = FindFirstObjectByType<NpcActor>();
                }
                if (director == null)
                {
                    sealedNow = false;
                    SetBox(false);
                    return;
                }
            }
            var board = director.Board;
            if (board == null) return;

            bool fireside = board.GetBool(BlockKey);
            if (fireside && !StillOnItsTask(board))
            {
                if (staleSince < 0f) staleSince = Time.unscaledTime;
                else if (Time.unscaledTime - staleSince >= ClearGrace)
                {
                    board.Set(BlockKey, false);
                    fireside = false;
                    StoryLog.Info("[Story] study fireside block cleared: the fireside task is no longer running.");
                }
            }
            else staleSince = -1f;

            int day = board.GetInt("day", 1);
            bool active = StudyGate.IsSealed(day, board.GetBool(StudyGate.KeyPickedKey), board.GetBool(StudyGate.SafeOpenedKey), DebugUnlock);
            sealedNow = active;
            if (active != wasActive)
            {
                wasActive = active;
                hasOutside = false;
                StoryLog.Info(active ? $"[Story] study sealed (day {day})." : $"[Story] study open (day {day}).");
            }

            if (Time.unscaledTime >= nextFilterScan)
            {
                nextFilterScan = Time.unscaledTime + 3f;
                HookTeleportInteractables();
            }

            if (!active)
            {
                SetBox(false);
                return;
            }

            bool inStudy = board.GetBool(ZoneKey);
            var cam = FinalePlayer.Camera;
            if (cam == null) return;
            if (!inStudy)
            {
                lastOutsideFeet = FinalePlayer.Feet;
                lastOutsideForward = FinalePlayer.FlatForward;
                hasOutside = true;
            }

            if (HasCharacterController(cam) && EnsureBox())
            {
                // off while the player is inside or being moved out (never locked in), on again once they are out
                bool want = !inStudy && !teleporting;
                if (box.enabled != want) SetBox(want);
                else if (want && Time.unscaledTime >= nextIgnore) ApplyIgnore(false);
                if (!inStudy && box.enabled)
                {
                    float distance = Vector3.Distance(box.ClosestPoint(lastOutsideFeet), lastOutsideFeet);
                    bool blocked = StudyGate.IsBlockedPush(distance, lastBoxDistance, ThinkDistance);
                    lastBoxDistance = distance;
                    if (StudyGate.ShouldThink(active, blocked, Time.time, nextThink)) Bump(fireside, "blocked at the door");
                }
                else lastBoxDistance = float.PositiveInfinity;
            }
            else SetBox(false);

            if (StudyGate.ShouldEject(active, inStudy) && !teleporting) StartCoroutine(EjectPlayer(fireside));
        }

        bool StillOnItsTask(Blackboard board)
        {
            var story = director.Core?.Story;
            if (story == null || !story.IsActive || story.Task == null) return false;
            string id = story.Task.Id;
            return id == "d2_fireside" || id == "d2_leave";
        }

        static bool HasCharacterController(Camera cam)
        {
            var cc = cam.GetComponentInParent<CharacterController>();
            return cc != null && cc.enabled;
        }

        void Bump(bool fireside, string why)
        {
            nextThink = Time.time + StudyGate.ThoughtCooldown;
            string line = StudyGate.BlockedThought(fireside);
            bool said = actor != null && actor.Think(line, out _);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"[Story] study sealed: {why} -> inner voice '{line}' ({(said ? "shown" : actor == null ? "no NpcActor yet" : "line refused")}).", this);
#endif
        }

        // ------------------------------------------------------------------ the box

        void SetBox(bool on)
        {
            if (box == null || box.enabled == on) return;
            box.enabled = on;
            // an ignore pair can be dropped when a collider is switched off and on: set them again
            if (on) ApplyIgnore(true);
        }

        /// <summary>Make the box ignore every collider of every NpcActor (she walks through it; CharacterController / capsule included).</summary>
        void ApplyIgnore(bool reset)
        {
            nextIgnore = Time.unscaledTime + 2f;
            if (box == null) return;
            if (reset) ignored.Clear();
            bool was = box.enabled;
            if (!was) box.enabled = true;   // IgnoreCollision wants both colliders active
            foreach (var npc in FindObjectsByType<NpcActor>(FindObjectsSortMode.None))
            {
                npc.GetComponentsInChildren(false, scratch);
                foreach (var c in scratch)
                    if (c != null && c.enabled && c != box && ignored.Add(c)) Physics.IgnoreCollision(box, c, true);
            }
            if (!was) box.enabled = false;
        }

        /// <summary>Measure the door while it is closed (an open leaf would give the wrong footprint).</summary>
        bool EnsureDoor()
        {
            if (doorObject != null) return true;
            var door = GameObject.Find(DoorPath);
            if (door == null)
            {
                if (!warnedNoDoor)
                {
                    warnedNoDoor = true;
                    Debug.LogWarning($"[Story] StudyEntryBlocker: '{DoorPath}' not found; using the fade-out fallback only (no solid box).", this);
                }
                return false;
            }
            var sensor = door.GetComponent<NPCDoorSensor>();
            if (sensor != null && sensor.State != NPCDoorSensor.DoorState.Closed) return false;
            var bounds = BoundsOf(door.transform);
            bool xWide = bounds.size.x >= bounds.size.z;
            doorObject = door;
            doorCenter = bounds.center;
            doorAxis = xWide ? Vector3.forward : Vector3.right;   // the door's thickness axis = the way through
            doorFloorY = bounds.min.y;
            return true;
        }

        bool EnsureBox()
        {
            if (box != null) return true;
            if (!EnsureDoor()) return false;
            var bounds = BoundsOf(doorObject.transform);
            bool xWide = bounds.size.x >= bounds.size.z;
            float wide = Mathf.Max(xWide ? bounds.size.x : bounds.size.z, 0.9f) + WidthPad;
            float thick = Mathf.Max(xWide ? bounds.size.z : bounds.size.x, 0.1f) + 0.1f;
            thick = Mathf.Max(thick, BoxThickness);
            float height = Mathf.Max(bounds.size.y, BoxHeight);
            var go = new GameObject("Study Entry Blocker (runtime, invisible)");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(doorCenter.x, doorFloorY + height * 0.5f - 0.05f, doorCenter.z);
            go.layer = CollidingLayer(doorObject.layer);
            box = go.AddComponent<BoxCollider>();
            box.size = xWide ? new Vector3(wide, height, thick) : new Vector3(thick, height, wide);   // go is unscaled and unrotated
            box.enabled = false;
            Debug.Log($"[Story] StudyEntryBlocker: box {box.size} at {go.transform.position} (door '{doorObject.name}', layer {go.layer}).", this);
            return true;
        }

        static Bounds BoundsOf(Transform door)
        {
            bool has = false;
            var b = new Bounds(door.position, Vector3.zero);
            foreach (var r in door.GetComponentsInChildren<Renderer>())
            {
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!has)
                foreach (var c in door.GetComponentsInChildren<Collider>())
                {
                    if (c.isTrigger) continue;
                    if (!has) { b = c.bounds; has = true; }
                    else b.Encapsulate(c.bounds);
                }
            return has ? b : new Bounds(door.position + Vector3.up, new Vector3(1f, 2f, 0.2f));
        }

        /// <summary>A layer that collides with the player rig's layer: the door's own, else Default, else any.</summary>
        static int CollidingLayer(int doorLayer)
        {
            var cam = FinalePlayer.Camera;
            var cc = cam != null ? cam.GetComponentInParent<CharacterController>() : null;
            int rig = cc != null ? cc.gameObject.layer : 0;
            if (!Physics.GetIgnoreLayerCollision(rig, doorLayer)) return doorLayer;
            if (!Physics.GetIgnoreLayerCollision(rig, 0)) return 0;
            for (int l = 0; l < 32; l++)
                if (!Physics.GetIgnoreLayerCollision(rig, l)) return l;
            return 0;
        }

        // ------------------------------------------------------------------ eject: head inside while sealed

        /// <summary>Where to put the player: <see cref="SafeDistance"/> m outside the door; the last spot they stood outside when there is no door.</summary>
        bool TryGetSafePoint(out Vector3 feet, out Vector3 forward)
        {
            feet = lastOutsideFeet;
            forward = lastOutsideForward;
            if (EnsureDoor())
            {
                float sign;
                var zone = FindZone();
                Vector3 sum = Vector3.zero;
                int n = 0;
                if (zone != null)
                    foreach (var zb in zone.Boxes)
                        if (zb != null) { sum += zb.transform.TransformPoint(zb.center); n++; }   // collider.bounds is empty while the zone's boxes are disabled
                if (n > 0) sign = StudyGate.OutwardSign(doorCenter, sum / n, doorAxis);
                else sign = hasOutside && Vector3.Dot(lastOutsideFeet - doorCenter, doorAxis) < 0f ? -1f : 1f;
                feet = StudyGate.SafePoint(doorCenter, doorAxis, sign, SafeDistance, hasOutside ? lastOutsideFeet.y : doorFloorY);
                Vector3 look = doorCenter - feet;
                look.y = 0f;
                if (look.sqrMagnitude > 1e-4f) forward = look.normalized;
                return true;
            }
            return hasOutside;
        }

        IEnumerator EjectPlayer(bool fireside)
        {
            teleporting = true;
            // S-B: an eject is a block too: the inner voice (cooldown shared with the door)
            if (Time.time >= nextThink) Bump(fireside, "ejected from the study");
            ScreenFader fader = null;
            foreach (var f in FindObjectsByType<ScreenFader>(FindObjectsSortMode.None))
                if (f != null && f.isActiveAndEnabled && f.fadeMaterial != null) { fader = f; break; }
            if (fader != null) yield return fader.FadeOut(Color.black, FadeSeconds);
            if (!TryGetSafePoint(out var feet, out var forward) || !FinalePlayer.TeleportTo(feet, forward))
                Debug.LogWarning("[Story] StudyEntryBlocker: could not move the player back out of the study.", this);
            else StoryLog.Info($"[Story] study sealed: player moved out to {feet}.");
            if (fader != null) yield return fader.FadeIn(FadeSeconds);
            // let the zone catch up with the new position before the next check
            yield return new WaitForSeconds(0.5f);
            teleporting = false;
        }

        // ------------------------------------------------------------------ teleport: refuse a landing in the study

        static StoryZone FindZone()
        {
            foreach (var z in StoryZone.Active)
                if (z != null && z.ZoneId == ZoneId) return z;
            return null;
        }

        void HookTeleportInteractables()
        {
            foreach (var t in FindObjectsByType<BaseTeleportationInteractable>(FindObjectsSortMode.None))
                if (t != null && filtered.Add(t)) t.selectFilters.Add(filter);
        }

        /// <summary>Select filter on a teleportation interactable: false = "this point is not valid" (same as a bad landing).</summary>
        sealed class TeleportFilter : IXRSelectFilter
        {
            public bool canProcess => true;

            public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
            {
                if (!sealedNow) return true;
                Vector3 p;
                if (interactable is TeleportationAnchor anchor)
                    p = (anchor.teleportAnchorTransform != null ? anchor.teleportAnchorTransform : anchor.transform).position;
                else if (interactor is XRRayInteractor ray && ray.TryGetCurrent3DRaycastHit(out var hit)) p = hit.point;
                else return true;
                var zone = FindZone();
                if (zone == null) return true;
                bool feet = zone.Contains(p + Vector3.up * 0.1f), head = zone.Contains(p + Vector3.up * 1.6f);
                return !StudyGate.TeleportBlocked(true, feet, head);
            }
        }
    }
}
