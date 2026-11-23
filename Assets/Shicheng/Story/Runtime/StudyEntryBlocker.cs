using System.Collections;
using FarmSide.Finale;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// I-A: keeps the player out of her study during the Day 2 fireside talk (she should not be left alone, and the study is
    /// opened later for the night investigation). Driven by ONE blackboard key, <c>d2.study_blocked</c>, which day2.story sets
    /// at the start of d2_fireside and clears when she leaves in d2_leave. No scene / prefab change: the component creates
    /// itself after the first scene load (GetOrAdd, DontDestroyOnLoad) and only reads the door's transform / bounds.
    ///   Blocked + the player's rig has a CharacterController (the XR Origin of the main scene): an invisible box collider is
    ///     created over the doorway (Indoor_Root/House/Study/StudyDoor; slightly larger than the door; on a layer that collides
    ///     with the rig's layer). It is switched off while the player stands inside the study so nobody is ever locked in.
    ///   Blocked + no CharacterController (or no door found): fallback — the moment player.in.study turns true the player is
    ///     put back where they last stood outside the study (0.2 s fade out / in when a ScreenFader is available).
    ///   Either way, walking up to the doorway (<= <see cref="ThinkDistance"/> m, cooldown <see cref="ThinkCooldown"/> s) shows
    ///   the inner-voice line <see cref="ThinkLineId"/> (never voiced).
    /// Safety: when the key is true but neither d2_fireside nor d2_leave is the running story task for
    /// <see cref="ClearGrace"/> s (aborted, jumped, loaded, died, another day) the component clears the key itself.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StudyEntryBlocker : MonoBehaviour
    {
        public const string BlockKey = "d2.study_blocked";
        public const string DoorPath = "Indoor_Root/House/Study/StudyDoor";
        public const string ZoneKey = "player.in.study";
        // Inner voice, uneasy, quiet: "...Not now. I shouldn't leave her alone." (defined in lines.csv)
        public const string ThinkLineId = "P_d2_study_blocked";
        public const float ThinkDistance = 1.2f, ThinkCooldown = 8f, FadeSeconds = 0.2f, ClearGrace = 3f;
        /// <summary>The blocker box is the door's bounds plus this much (m): along the door, thickness, height.</summary>
        public const float WidthPad = 0.4f, ThicknessPad = 0.5f, HeightPad = 0.2f;

        static StudyEntryBlocker instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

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
        float nextScan, nextThink, staleSince = -1f;
        bool warnedNoDoor, teleporting, wasActive;
        Vector3 lastOutsideFeet, lastOutsideForward = Vector3.forward;
        bool hasOutside;

        public bool BoxActive => box != null && box.enabled;

        void Update()
        {
            if (director == null || actor == null)
            {
                if (Time.unscaledTime < nextScan) return;
                nextScan = Time.unscaledTime + 1f;
                if (director == null) director = FindFirstObjectByType<NpcDirector>();
                if (actor == null) actor = FindFirstObjectByType<NpcActor>();
                if (director == null) return;
            }
            var board = director.Board;
            if (board == null) return;

            bool flag = board.GetBool(BlockKey);
            if (flag && !StillOnItsTask(board))
            {
                if (staleSince < 0f) staleSince = Time.unscaledTime;
                else if (Time.unscaledTime - staleSince >= ClearGrace)
                {
                    board.Set(BlockKey, false);
                    flag = false;
                    StoryLog.Info("[Story] study entry unblocked: the fireside task is no longer running.");
                }
            }
            else staleSince = -1f;

            bool active = flag && board.GetInt("day", 1) == 2;
            if (active != wasActive)
            {
                wasActive = active;
                hasOutside = false;
                if (active) StoryLog.Info("[Story] study entry blocked (Day 2 fireside).");
            }
            if (!active)
            {
                if (box != null && box.enabled) box.enabled = false;
                return;
            }

            bool inStudy = board.GetBool(ZoneKey);
            var cam = FinalePlayer.Camera;
            if (cam == null) return;
            Vector3 feet = FinalePlayer.Feet;
            if (!inStudy)
            {
                lastOutsideFeet = feet;
                lastOutsideForward = FinalePlayer.FlatForward;
                hasOutside = true;
            }

            bool physical = HasCharacterController(cam) && EnsureBox();
            if (physical)
            {
                // never lock the player in: off while they stand inside, on again once they are out
                if (box.enabled == inStudy) box.enabled = !inStudy;
                if (!inStudy && Time.time >= nextThink && box.enabled && Vector3.Distance(box.ClosestPoint(feet), feet) <= ThinkDistance)
                    Bump();
            }
            else
            {
                if (box != null && box.enabled) box.enabled = false;
                if (inStudy && hasOutside && !teleporting) StartCoroutine(PutBackOutside());
            }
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

        void Bump()
        {
            nextThink = Time.time + ThinkCooldown;
            if (actor != null) actor.Think(ThinkLineId, out _);
        }

        // ------------------------------------------------------------------ the box

        bool EnsureBox()
        {
            if (box != null) return true;
            var door = GameObject.Find(DoorPath);
            if (door == null)
            {
                if (!warnedNoDoor)
                {
                    warnedNoDoor = true;
                    Debug.LogWarning($"[Story] StudyEntryBlocker: '{DoorPath}' not found; using the teleport-back fallback.", this);
                }
                return false;
            }
            var bounds = BoundsOf(door.transform);
            bool xWide = bounds.size.x >= bounds.size.z;
            float wide = Mathf.Max(xWide ? bounds.size.x : bounds.size.z, 0.9f) + WidthPad;
            float thick = Mathf.Max(xWide ? bounds.size.z : bounds.size.x, 0.1f) + ThicknessPad;
            float height = Mathf.Max(bounds.size.y, 2f) + HeightPad;
            var go = new GameObject("Study Entry Blocker (runtime, invisible)");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(bounds.center.x, bounds.min.y + height * 0.5f - 0.05f, bounds.center.z);
            go.layer = CollidingLayer(door.layer);
            box = go.AddComponent<BoxCollider>();
            box.size = xWide ? new Vector3(wide, height, thick) : new Vector3(thick, height, wide);   // go is unscaled and unrotated
            box.enabled = false;
            Debug.Log($"[Story] StudyEntryBlocker: box {box.size} at {go.transform.position} (door '{door.name}', layer {go.layer}).", this);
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

        // ------------------------------------------------------------------ fallback: no CharacterController

        IEnumerator PutBackOutside()
        {
            teleporting = true;
            nextThink = Time.time + ThinkCooldown;
            if (actor != null) actor.Think(ThinkLineId, out _);
            ScreenFader fader = null;
            foreach (var f in FindObjectsByType<ScreenFader>(FindObjectsSortMode.None))
                if (f != null && f.isActiveAndEnabled && f.fadeMaterial != null) { fader = f; break; }
            if (fader != null) yield return fader.FadeOut(Color.black, FadeSeconds);
            if (!FinalePlayer.TeleportTo(lastOutsideFeet, lastOutsideForward))
                Debug.LogWarning("[Story] StudyEntryBlocker: could not move the player back out of the study.", this);
            if (fader != null) yield return fader.FadeIn(FadeSeconds);
            // let the zone catch up with the new position before the next check
            yield return new WaitForSeconds(0.5f);
            teleporting = false;
        }
    }
}
