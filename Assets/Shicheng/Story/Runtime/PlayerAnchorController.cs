using System.Collections;
using System.Collections.Generic;
using FarmSide.Finale;
using FarmSide.Story.Identity;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// S6: VR player anchors (PlayerAnchor_Stargaze / _Lunch / _Fireside under StoryPoints/PlayerAnchors in Shicheng_NPC).
    /// The story raises "anchor:enter:&lt;name&gt;" once the player is next to her (the existing wait_player); this component then
    ///   1. skips (and answers anyway) when the point is missing / unplaced / unconfirmed, there is no XR rig, or the player is
    ///      more than <see cref="AnchorLogic.MaxSnapDistance"/> from it;
    ///   2. fades to black (<see cref="fadeSeconds"/>), moves the XR rig so the HEAD is at the anchor's position (translation only:
    ///      the rig is never rotated and the real head turning is untouched), locks move / teleport providers (turning stays),
    ///      fades back in, then raises "anchor:ready:&lt;name&gt;".
    /// The lock always ends: the scene's end signal or "anchor:release" (fade, stand back where the player was), a chase /
    /// caught / Finale signal or the watchdog (stand back at once), sleep / wake-up / death / scene unload (only unlock, the
    /// other system moves the player), the component being destroyed. Watchdog = expected scene length + 60 s (real time).
    /// Creates itself after the first scene load (DontDestroyOnLoad); no scene change needed besides placing the points.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerAnchorController : MonoBehaviour
    {
        [Tooltip("Fade to black / back (real seconds each).")]
        [Min(0.1f)] public float fadeSeconds = 0.5f;

        static PlayerAnchorController instance;

        /// <summary>True while a player is anchored (or being snapped).</summary>
        public static bool Locked => instance != null && instance.active != null;

        /// <summary>Q3: name of the anchor holding the player ("stargaze" ...), null when none (skipped / not placed / released).</summary>
        public static string ActiveName => instance != null && instance.active != null ? instance.active.Name : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => GetOrAdd();

        public static PlayerAnchorController GetOrAdd()
        {
            if (instance != null) return instance;
            var go = new GameObject("Shicheng Player Anchors");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PlayerAnchorController>();
            return instance;
        }

        AnchorLogic.Def active;
        Coroutine routine;
        ScreenFader fader;
        float lockedAt;
        Vector3 savedCamera;
        bool hasSaved;
        readonly Dictionary<LocomotionProvider, bool> locked = new Dictionary<LocomotionProvider, bool>();
        readonly HashSet<string> warned = new HashSet<string>();

        void Awake()
        {
            instance = this;
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
            DeathCoordinator.Died += OnDied;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        void OnDestroy()
        {
            StoryBus.Signal -= OnSignal;
            DeathCoordinator.Died -= OnDied;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            Unlock();
            if (instance == this) instance = null;
        }

        void OnSignal(string id)
        {
            string name = AnchorLogic.ParseEnter(id);
            if (name != null)
            {
                Begin(name);
                return;
            }
            if (active == null) return;
            switch (AnchorLogic.Classify(active, id))
            {
                case AnchorLogic.EndKind.Normal: End(true, true); break;
                case AnchorLogic.EndKind.Abort: End(false, true); break;
                case AnchorLogic.EndKind.UnlockOnly: End(false, false); break;
            }
        }

        void OnDied(DeathCause cause, IdentityRecord record) { if (active != null) End(false, false); }

        void OnSceneUnloaded(Scene scene) { if (active != null) End(false, false); }

        void Update()
        {
            if (active == null || routine != null) return;
            if (Time.unscaledTime - lockedAt > AnchorLogic.WatchdogSeconds(active))
            {
                Debug.LogWarning($"[Anchor] '{active.Name}' watchdog: the scene never ended; the player is released.", this);
                End(false, true);
            }
        }

        void Begin(string name)
        {
            var def = AnchorLogic.Find(name);
            if (def == null)
            {
                Debug.LogWarning($"[Anchor] Unknown anchor '{name}'.", this);
                Raise(AnchorLogic.ReadyPrefix + name);
                return;
            }
            if (active == def && routine == null) { Raise(AnchorLogic.ReadyPrefix + def.Name); return; }
            if (active != null) End(false, true);   // one anchor at a time; the old one lets go first
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Snap(def));
        }

        IEnumerator Snap(AnchorLogic.Def def)
        {
            string skip = CanSnap(def, out var point);
            if (skip != null)
            {
                if (warned.Add(def.PointId + skip)) Debug.LogWarning($"[Anchor] '{def.Name}' skipped: {skip}", this);
                // wait_signal only hears signals raised after its step began: answer a couple of frames later
                yield return null;
                yield return null;
                routine = null;
                Raise(AnchorLogic.ReadyPrefix + def.Name);
                yield break;
            }

            active = def;
            lockedAt = Time.unscaledTime;
            Lock();   // sticks the moment the fade starts: no walking off while the screen goes dark
            yield return Fade(true);
            var cam = FinalePlayer.Camera;
            if (cam == null || active != def) { Cleanup(); yield break; }
            savedCamera = cam.transform.position;
            hasSaved = true;
            MoveCamera(point.position);
            lockedAt = Time.unscaledTime;
            yield return Fade(false);
            routine = null;
            Debug.Log($"[Anchor] '{def.Name}' reached at {point.position}.", this);
            Raise(AnchorLogic.ReadyPrefix + def.Name);
        }

        /// <summary>Null when the player can be snapped, else the reason it is skipped.</summary>
        string CanSnap(AnchorLogic.Def def, out Transform point)
        {
            point = null;
            foreach (var marker in FindObjectsByType<StoryPointPlacement>(FindObjectsSortMode.None))
                if (marker != null && marker.PointId == def.PointId) { point = marker.transform; break; }
            if (point == null) return $"{def.PointId} is not in the loaded scenes (Add Player Anchors, then place it).";
            var p = point.position;
            var placement = point.GetComponent<StoryPointPlacement>();
            if (!placement.Configured || !point.gameObject.activeInHierarchy || AnchorLogic.LooksUnplaced(p.x, p.y, p.z))
                return $"{def.PointId} is not placed / confirmed yet.";
            var origin = FinalePlayer.Origin;
            if (origin == null || origin.Camera == null) return "no XR Origin (desktop test player).";
            if (!AnchorLogic.CloseEnough(FinalePlayer.Flat(origin.Camera.transform.position, p)))
                return $"the player is more than {AnchorLogic.MaxSnapDistance} m away.";
            return null;
        }

        /// <summary>Ends the lock. stand = move the player back where they were; fade = through black (only with stand).</summary>
        internal void CancelForStage() => End(false, false);

        void End(bool fade, bool stand)
        {
            if (active == null) return;
            if (routine != null) { StopCoroutine(routine); routine = null; }
            var def = active;
            if (fade && stand && isActiveAndEnabled)
            {
                routine = StartCoroutine(Stand(def));
                return;
            }
            if (stand && hasSaved && FinalePlayer.Origin != null) MoveCamera(savedCamera);
            Cleanup();
            Debug.Log($"[Anchor] '{def.Name}' released.", this);
            Raise(AnchorLogic.Released);
        }

        IEnumerator Stand(AnchorLogic.Def def)
        {
            yield return Fade(true);
            if (hasSaved && FinalePlayer.Origin != null) MoveCamera(savedCamera);
            Cleanup(openFade: false);
            routine = null;
            yield return Fade(false);
            Debug.Log($"[Anchor] '{def.Name}' released.", this);
            Raise(AnchorLogic.Released);
        }

        void Cleanup(bool openFade = true)
        {
            Unlock();
            active = null;
            hasSaved = false;
            routine = null;
            if (openFade && fader != null && fader.Alpha > 0f && isActiveAndEnabled) StartCoroutine(fader.FadeIn(0.3f));
        }

        void Lock()
        {
            Unlock();
            var origin = FinalePlayer.Origin;
            if (origin == null) return;
            foreach (var provider in origin.GetComponentsInChildren<LocomotionProvider>(true))
            {
                // Turning stays (the real head is never forced; turning in the chair is the player's own choice).
                if (provider == null || provider is ContinuousTurnProvider || provider is SnapTurnProvider) continue;
                locked[provider] = provider.enabled;
                provider.enabled = false;
            }
        }

        void Unlock()
        {
            foreach (var item in locked)
                if (item.Key != null && item.Value) item.Key.enabled = true;
            locked.Clear();
        }

        /// <summary>Rig translation only: the head ends at the world position; rotation is never touched.</summary>
        static void MoveCamera(Vector3 head)
        {
            var origin = FinalePlayer.Origin;
            if (origin == null || origin.Camera == null) return;
            var cc = origin.Camera.GetComponentInParent<CharacterController>();
            bool wasEnabled = cc != null && cc.enabled;
            if (wasEnabled) cc.enabled = false;   // otherwise the controller snaps the rig back
            try { origin.MoveCameraToWorldLocation(head); }
            finally { if (wasEnabled) cc.enabled = true; }
            Physics.SyncTransforms();
        }

        IEnumerator Fade(bool toBlack)
        {
            var screen = Fader();
            if (screen == null) yield break;
            yield return toBlack ? screen.FadeOut(Color.black, fadeSeconds) : screen.FadeIn(fadeSeconds);
        }

        ScreenFader Fader()
        {
            if (fader != null) return fader;
            var go = new GameObject("Anchor Fade");
            go.transform.SetParent(transform, false);
            fader = go.AddComponent<ScreenFader>();
            foreach (var other in FindObjectsByType<ScreenFader>(FindObjectsSortMode.None))
                if (other != fader && other.fadeMaterial != null) { fader.fadeMaterial = other.fadeMaterial; fader.config = other.config; break; }
            if (fader.fadeMaterial == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader != null)
                {
                    fader.fadeMaterial = new Material(shader) { name = "Anchor Fade (runtime)" };
                    ScreenFader.MakeTransparent(fader.fadeMaterial);
                }
            }
            return fader;
        }

        static void Raise(string signal) => StoryBus.Raise(signal);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [ContextMenu("Debug/Enter Stargaze")] void DebugStargaze() => Begin("stargaze");
        [ContextMenu("Debug/Enter Lunch")] void DebugLunch() => Begin("lunch");
        [ContextMenu("Debug/Enter Fireside")] void DebugFireside() => Begin("fireside");
        [ContextMenu("Debug/Release")] void DebugRelease() => End(true, true);
#endif
    }
}
