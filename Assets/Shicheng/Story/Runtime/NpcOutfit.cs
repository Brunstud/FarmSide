using System;
using System.Collections;
using System.Collections.Generic;
using DeskSide.Avatar;
using FarmSide.Finale;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UniVRM10;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// O1: Kuri's outfits (Docs/Systems/Outfit.md). Put on the NPC root by FarmSide/Tools/Build/NPC/Setup Outfits.
    ///   - Memory: only the current model is kept. The others are Resources prefabs loaded on demand; after a swap the old model
    ///     is destroyed and its assets unloaded (both exist for the moment of the swap).
    ///   - Never in front of the player: a swap only happens in window A (she is in the study, its door is shut, every sight ray
    ///     is blocked) or window B (an opaque ScreenFader covers the view: sleep, menu and ending transitions).
    ///   - Request() waits for a window (requestTimeout), then warns and keeps the old outfit. Nothing ever blocks the story.
    ///   - While the view is black and no request waits, she is put into the outfit of the story stage (NpcOutfitSchedule):
    ///     day start, waking after a death, restart.
    /// Only the model child is replaced: the root, NavMeshAgent, NPCMotor, colliders and the story actor stay as they are.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NpcOutfit : MonoBehaviour
    {
        [Serializable]
        public sealed class Entry
        {
            public string key;
            [Tooltip("Path below a Resources folder (created by Setup Outfits).")]
            public string resource;

            public Entry() { }
            public Entry(string key, string resource) { this.key = key; this.resource = resource; }
        }

        [Tooltip("Outfit of the model that is saved in the NPC prefab.")]
        public string startOutfit = OutfitKeys.Work;
        public List<Entry> outfits = DefaultEntries();
        public NpcOutfitSchedule schedule = new NpcOutfitSchedule();
        [Min(0f), Tooltip("Seconds (game time) a request waits for a moment the player cannot see her. Then: warning, old outfit kept.")]
        public float requestTimeout = 20f;

        [Header("Window A: in the study, door shut, out of sight")]
        public string studyZoneId = "study";
        [Tooltip("Scene path of the study door (read only, its NPCDoorSensor).")]
        public string studyDoorPath = StudyEntryBlocker.DoorPath;
        [Tooltip("Layers that block sight. Triggers, her own colliders, the player's rig and held items never count.")]
        public LayerMask sightMask = Physics.DefaultRaycastLayers;

        [Header("Wiring (found on this object when empty)")]
        public AvatarLoader avatarLoader;
        public NPCMotor motor;
        public NPCGaze gaze;

        /// <summary>Raised after a swap with the new key.</summary>
        public event Action<string> OutfitChanged;

        public string Current => Requests.Current;
        public bool IsPending => Requests.IsPending;
        public bool IsReady => !IsPending;

        /// <summary>The view is black and the outfit of the current stage is still loading (SleepController keeps the eyes shut a moment).</summary>
        public static bool BlackSyncPending =>
            instance != null && instance.isActiveAndEnabled && ScreenFader.AnyCovering && instance.StageMismatch(out _);

        public const string ResourceFolder = "NpcOutfits";

        public static List<Entry> DefaultEntries()
        {
            var list = new List<Entry>();
            foreach (var key in OutfitKeys.All) list.Add(new Entry(key, ResourceFolder + "/" + key));
            return list;
        }

        static NpcOutfit instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        OutfitRequests requests;
        OutfitRequests Requests => requests ??= new OutfitRequests(startOutfit);
        NpcDirector director;
        ResourceRequest loading;
        string loadingKey, loadedKey;
        GameObject loaded;
        readonly HashSet<string> failed = new HashSet<string>(StringComparer.Ordinal);
        NPCDoorSensor door;
        float nextDoorScan;
        bool ticked;
        readonly RaycastHit[] hits = new RaycastHit[32];

        void Awake()
        {
            if (avatarLoader == null) avatarLoader = GetComponent<AvatarLoader>();
            if (motor == null) motor = GetComponent<NPCMotor>();
            if (gaze == null) gaze = GetComponent<NPCGaze>();
        }

        void OnEnable()
        {
            instance = this;
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
        }

        void OnDisable()
        {
            StoryBus.Signal -= OnSignal;
            if (instance == this) instance = null;
            Requests.Cancel();
        }

        // ------------------------------------------------------------------ API

        /// <summary>Ask for an outfit. Idempotent; done at once when she already wears it. False = unknown key.</summary>
        public bool Request(string key)
        {
            if (!isActiveAndEnabled || !Requests.Request(key, Time.timeAsDouble, requestTimeout)) return false;
            if (IsPending) EnsureLoaded(Requests.Pending);
            return true;
        }

        /// <summary>The player cannot see a swap right now (window A or B).</summary>
        public bool CanSwapNow() => OutfitWindow.CanSwap(SampleWindow());

        /// <summary>
        /// Put her into the outfit of the story stage now, without a window. Only for moments where she is placed anew anyway
        /// (first frame of the scene, save loaded).
        /// </summary>
        public void SyncToStageNow()
        {
            if (!ticked || !StageMismatch(out string key)) return;   // before the first Update: that one does it
            Requests.Cancel();
            var prefab = LoadNow(key);
            if (prefab != null) Swap(key, prefab, true);
        }

        // ------------------------------------------------------------------ frame

        internal void RestoreOutfit(string key)
        {
            if (string.IsNullOrEmpty(key)) { SyncToStageNow(); return; }
            Requests.Cancel();
            ticked = true;
            if (Current == key) return;
            var prefab = LoadNow(key);
            if (prefab != null) Swap(key, prefab, true);
        }

        void Update()
        {
            if (!ticked)
            {
                // First frame of the scene, nothing rendered yet: a save / debug start may already be at another stage.
                ticked = true;
                SyncToStageNow();
                return;
            }

            if (IsPending)
            {
                string key = Requests.Pending;
                bool ready = EnsureLoaded(key);
                switch (Requests.Tick(Time.timeAsDouble, ready, failed.Contains(key), ready && CanSwapNow()))
                {
                    case OutfitAction.Swap:
                        if (!Swap(key, loaded, true)) Requests.Cancel();
                        break;
                    case OutfitAction.TimedOut:
                        Debug.LogWarning($"[Outfit] '{key}': the player could see her for {requestTimeout:0} s; she keeps '{Current}' ({Describe(SampleWindow())}).", this);
                        DropLoaded();
                        break;
                    case OutfitAction.Failed:
                        Debug.LogWarning($"[Outfit] '{key}' could not be loaded; she keeps '{Current}'.", this);
                        break;
                }
                return;
            }

            if (director != null && director.GameplayPaused) return;
            if (ScreenFader.AnyCovering && StageMismatch(out string stage) && EnsureLoaded(stage)) Swap(stage, loaded, true);
        }

        void OnSignal(string signal)
        {
            // Eyes are closing: load the next morning's outfit ahead, so it is there as soon as the screen is black.
            if (signal != SignalMemory.SignalSleepStart || IsPending || !FindBoard(out var board)) return;
            bool story = director.Phase == StatPhase.Story;
            string key = schedule.KeyForMorning(story ? board.GetInt(SleepRules.DayKey, 1) + 1 : int.MaxValue);
            if (key != Current) EnsureLoaded(key);
        }

        bool FindBoard(out Blackboard board)
        {
            if (director == null && !TryGetComponent(out director)) director = FindFirstObjectByType<NpcDirector>();
            board = director != null ? director.Board : null;
            return board != null;
        }

        bool StageMismatch(out string key)
        {
            key = null;
            if (!FindBoard(out var board)) return false;
            key = schedule.KeyFor(board, director.Phase == StatPhase.Story);
            return key != Current && OutfitKeys.IsKnown(key) && !failed.Contains(key);
        }

        // ------------------------------------------------------------------ loading

        string PathOf(string key)
        {
            foreach (var e in outfits) if (e != null && e.key == key) return e.resource;
            return null;
        }

        /// <summary>True once the prefab of that outfit is in memory (starts the load when needed).</summary>
        bool EnsureLoaded(string key)
        {
            if (loaded != null && loadedKey == key) return true;
            if (failed.Contains(key)) return false;
            if (loading == null || loadingKey != key)
            {
                loaded = null;
                loadedKey = null;
                loadingKey = key;
                loading = Resources.LoadAsync<GameObject>(PathOf(key) ?? "");
            }
            if (!loading.isDone) return false;
            return Take(key, loading.asset as GameObject);
        }

        GameObject LoadNow(string key)
        {
            if (loaded == null || loadedKey != key) Take(key, Resources.Load<GameObject>(PathOf(key) ?? ""));
            return loaded;
        }

        bool Take(string key, GameObject prefab)
        {
            loading = null;
            loadingKey = null;
            loaded = prefab;
            loadedKey = prefab != null ? key : null;
            if (prefab != null) return true;
            failed.Add(key);
            Debug.LogError($"[Outfit] Resources/{PathOf(key)} not found. Run FarmSide/Tools/Build/NPC/Setup Outfits.", this);
            return false;
        }

        void DropLoaded()
        {
            loaded = null;
            loadedKey = null;
            loading = null;
            loadingKey = null;
        }

        // ------------------------------------------------------------------ swap

        bool Swap(string key, GameObject prefab, bool signal)
        {
            var oldVrm = avatarLoader != null ? avatarLoader.Current : null;
            var oldAnimator = motor != null ? motor.animator : null;
            if (oldVrm == null || oldAnimator == null) return Fail(key, "no current model / Animator");

            var old = oldVrm.transform;
            var go = Instantiate(prefab, old.parent, false);
            go.name = prefab.name;
            go.transform.SetLocalPositionAndRotation(old.localPosition, old.localRotation);
            go.transform.SetSiblingIndex(old.GetSiblingIndex());
            var vrm = go.GetComponentInChildren<Vrm10Instance>(true);
            var animator = go.GetComponentInChildren<Animator>(true);
            if (vrm == null || animator == null || !animator.isHuman)
            {
                Destroy(go);
                return Fail(key, "not a Humanoid VRM");
            }
            _ = vrm.Runtime;   // built now, in the bind pose, like the prefab's own model
            // NPC_Stargaze: zero tangents on the hair accessory + _NORMALMAP = NaN in MToon, Bloom turns it into white haze.
            // After Runtime so the stripper edits the material copies Vrm10 already made (Docs/Systems/Outfit.md).
            if (key == OutfitKeys.Stargazing && go.GetComponent<VrmNormalMapStripper>() == null) go.AddComponent<VrmNormalMapStripper>();
            vrm.UpdateType = oldVrm.UpdateType;

            CopyAnimatorSetup(oldAnimator, animator);
            animator.Rebind();   // starts in Idle

            motor.RebindAnimator(animator);
            if (gaze != null) gaze.Rebind(animator, vrm);
            if (TryGetComponent<NpcActor>(out var actor)) actor.RebindModel(oldAnimator, animator);   // hands, seated pose, offstage
            animator.Update(0f);

            old.gameObject.SetActive(false);
            old.SetParent(null, false);   // out of every GetComponentInChildren from here on
            avatarLoader.SetAvatar(vrm);  // expressions, blinking, lip sync
            Destroy(old.gameObject);

            string before = Current;
            Requests.Complete(key);
            DropLoaded();
            StartCoroutine(UnloadOld());
            Debug.Log($"[Outfit] {before} -> {key}.", this);
            OutfitChanged?.Invoke(key);
            if (signal) StorySignalLog.RaiseSystem(OutfitKeys.SignalChangedPrefix + key);
            return true;
        }

        /// <summary>
        /// S-A: what the new model's Animator takes over from the old one (the locomotion controller with the pose states / triggers,
        /// culling, update mode). Seat and pose code always read NPCMotor.animator, so after <see cref="NPCMotor.RebindAnimator"/> they
        /// use the new Animator with the same controller. Tested by S_A_SeatBindingTests (Editor).
        /// </summary>
        public static void CopyAnimatorSetup(Animator from, Animator to)
        {
            if (from == null || to == null) return;
            to.runtimeAnimatorController = from.runtimeAnimatorController;
            to.cullingMode = from.cullingMode;
            to.updateMode = from.updateMode;
        }

        bool Fail(string key, string why)
        {
            failed.Add(key);
            DropLoaded();
            Debug.LogError($"[Outfit] '{key}': {why}; she keeps '{Current}'.", this);
            return false;
        }

        static IEnumerator UnloadOld()
        {
            yield return null;   // Destroy happens at the end of the frame
            yield return null;
            yield return Resources.UnloadUnusedAssets();
        }

        // ------------------------------------------------------------------ windows

        OutfitWindowState SampleWindow()
        {
            var s = new OutfitWindowState { ScreenBlack = ScreenFader.AnyCovering };
            if (s.ScreenBlack) return s;
            s.NpcInStudy = InStudy();
            s.DoorClosed = s.NpcInStudy && StudyDoorClosed();
            s.SightBlocked = s.DoorClosed && SightBlocked();
            return s;
        }

        static string Describe(OutfitWindowState s) =>
            !s.NpcInStudy ? "she is not in the study" : !s.DoorClosed ? "the study door is not shut" : !s.SightBlocked ? "a sight line is free" : "window open";

        bool InStudy()
        {
            Vector3 body = transform.position + Vector3.up * 0.9f;
            foreach (var zone in StoryZone.Active)
                if (zone != null && zone.ZoneId == studyZoneId && zone.Contains(body)) return true;
            return false;
        }

        bool StudyDoorClosed()
        {
            if (door == null && Time.unscaledTime >= nextDoorScan)
            {
                nextDoorScan = Time.unscaledTime + 2f;
                var go = GameObject.Find(studyDoorPath);
                if (go != null) door = go.GetComponentInChildren<NPCDoorSensor>();
                if (door == null) Debug.LogWarning($"[Outfit] no NPCDoorSensor at '{studyDoorPath}': she can only change behind a black screen.", this);
            }
            return door != null && door.isActiveAndEnabled && door.State == NPCDoorSensor.DoorState.Closed && !door.IsGrabbed;
        }

        bool SightBlocked()
        {
            var cam = FinalePlayer.Camera;
            var animator = motor != null ? motor.animator : null;
            if (cam == null || animator == null || !animator.isHuman) return false;
            Transform rig = PlayerRig(cam);
            return Blocked(cam, rig, animator.GetBoneTransform(HumanBodyBones.Head)) &&
                   Blocked(cam, rig, animator.GetBoneTransform(HumanBodyBones.Hips)) &&
                   Blocked(cam, rig, animator.GetBoneTransform(HumanBodyBones.LeftFoot));
        }

        static Transform PlayerRig(Camera cam)
        {
            var cc = cam.GetComponentInParent<CharacterController>();
            if (cc != null) return cc.transform;
            var origin = FinalePlayer.Origin;
            return origin != null && cam.transform.IsChildOf(origin.transform) ? origin.transform : cam.transform;
        }

        // A line cast that skips what is not a wall (a mask cannot: she is on Default like the house).
        bool Blocked(Camera cam, Transform rig, Transform target)
        {
            if (target == null) return false;
            Vector3 from = cam.transform.position, to = target.position - from;
            float distance = to.magnitude;
            if (distance < 0.05f) return false;
            int n = Physics.RaycastNonAlloc(from, to / distance, hits, distance, sightMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var other = hits[i].collider.transform;
                if (other.IsChildOf(transform) || other.IsChildOf(rig)) continue;
                var item = other.GetComponentInParent<XRBaseInteractable>();
                if (item != null && item.isSelected) continue;   // something the player holds up
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ preview (Editor and development builds)

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [ContextMenu("Preview work")] void PreviewWork() => Preview(OutfitKeys.Work);
        [ContextMenu("Preview stargazing")] void PreviewStargazing() => Preview(OutfitKeys.Stargazing);
        [ContextMenu("Preview kitchen")] void PreviewKitchen() => Preview(OutfitKeys.Kitchen);
        [ContextMenu("Preview sleepwear")] void PreviewSleepwear() => Preview(OutfitKeys.Sleepwear);

        /// <summary>Swap at once, also in front of the player (no signal; the next black screen puts the stage outfit back).</summary>
        void Preview(string key)
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Outfit] Preview works in Play mode only.", this); return; }
            if (key == Current) return;
            failed.Remove(key);
            Requests.Cancel();
            var prefab = LoadNow(key);
            if (prefab != null) Swap(key, prefab, false);
        }
#endif
    }
}
