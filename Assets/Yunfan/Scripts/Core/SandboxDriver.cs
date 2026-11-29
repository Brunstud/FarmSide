using System.Collections;
using System.Reflection;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace Yunfan
{
    // Test scene only. Stands in for the story systems the house normally listens to:
    // the day counter, the time of day and the two signals that start the gramophone and the radio news.
    // Buttons on the hallway wall, or F5-F8 on the keyboard.
    public class SandboxDriver : MonoBehaviour
    {
        public PressButton nextDay, nextTime, gramophone, radio;
        public TMP_Text status;
        public string[] alsoLoad = new string[0];   // teammates' scenes to load next to the house

        bool playing;

        // the outdoor scene's wall collision for the simulator, refitted to this rig
        MonoBehaviour guard;
        FieldInfo guardHeight;
        CapsuleCollider guardShape;

        // The loaded scene may bring a player rig of its own; this scene already has one.
        // Its teleport targets are switched off too: the player stays in the house.
        IEnumerator LoadOthers()
        {
            foreach (var s in alsoLoad)
            {
                if (!SceneManager.GetSceneByName(s).isLoaded) yield return SceneManager.LoadSceneAsync(s, LoadSceneMode.Additive);
                foreach (var root in SceneManager.GetSceneByName(s).GetRootGameObjects())
                {
                    foreach (var rig in root.GetComponentsInChildren<XROrigin>(true)) rig.gameObject.SetActive(false);
                    foreach (var t in root.GetComponentsInChildren<BaseTeleportationInteractable>(true)) t.enabled = false;
                    // Its simulator collision helper assumes a taller rig and pins ours to the spot.
                    // It is refitted below; if that is not possible it is switched off.
                    foreach (var b in root.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (b == null || b.GetType().Name != "FarmSimulatorCollision") continue;
                        guardHeight = b.GetType().GetField("bodyHeight", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        if (guardHeight == null) b.enabled = false; else guard = b;
                    }
                }
            }
            // Both rigs share one input action asset, and switching the other rig off disables it.
            foreach (var m in FindObjectsByType<InputActionManager>(FindObjectsSortMode.None)) m.EnableInput();
            if (guard != null)
            {
                guard.SendMessage("Configure", FindFirstObjectByType<XROrigin>());
                FitGuard();
                guard.enabled = false;   // off and on: it takes the current pose as its starting point
                guard.enabled = true;
            }
            HideSimulators();
        }

        // keeps the helper's body capsule just clear of whatever the player stands on
        void FitGuard()
        {
            if (guard == null || Camera.main == null) return;
            float h = 1.6f;
            if (Physics.Raycast(Camera.main.transform.position, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore))
                h = Mathf.Clamp(hit.distance - 0.06f, 0.5f, 1.6f);
            guardHeight.SetValue(guard, h);
            if (guardShape == null)
            {
                var t = guard.transform.Find("Simulator Collision Query Shape");
                if (t != null) guardShape = t.GetComponent<CapsuleCollider>();
            }
            if (guardShape != null)
            {
                guardShape.height = h + 0.1f;
                guardShape.center = Vector3.down * (h - 0.1f) * 0.5f;
            }
        }

        // the keyboard-and-mouse simulator must not run on a headset
        static void HideSimulators()
        {
            if (Application.isEditor) return;
            foreach (var sim in FindObjectsByType<XRDeviceSimulator>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sim.gameObject.SetActive(false);
            foreach (var sim in FindObjectsByType<XRInteractionSimulator>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sim.gameObject.SetActive(false);
        }

        void Awake() { HideSimulators(); }

        void Start()
        {
            StartCoroutine(LoadOthers());
            nextDay.Pressed += NextDay;
            nextTime.Pressed += NextTime;
            gramophone.Pressed += Gramophone;
            radio.Pressed += Radio;
        }

        void OnEnable() { GameEvents.OnEvent += OnGameEvent; }
        void OnDisable() { GameEvents.OnEvent -= OnGameEvent; }

        // going to bed at night starts the next day
        void OnGameEvent(string id)
        {
            if (!id.StartsWith("player_in_bed:")) return;
            float h = GameClock.I.hour;
            if (h >= 18f || h < 5f) NextDay();
        }

        void Update()
        {
            FitGuard();
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.f5Key.wasPressedThisFrame) NextDay();
                if (keys.f6Key.wasPressedThisFrame) NextTime();
                if (keys.f7Key.wasPressedThisFrame) Gramophone();
                if (keys.f8Key.wasPressedThisFrame) Radio();
            }
            int h = (int)GameClock.I.hour;
            status.text = "Day " + TaskTracker.Day + "   " + h.ToString("00") + ":00";
        }

        void NextDay()
        {
            GameEvents.Raise("day_tick:" + (TaskTracker.Day + 1));
            GameClock.I.JumpTo(7f, 2f);
        }

        // morning -> late afternoon -> night -> morning
        void NextTime()
        {
            float h = GameClock.I.hour;
            float to = h >= 6f && h < 16.5f ? 17f : h >= 16.5f && h < 19.5f ? 20f : 7f;
            GameClock.I.JumpTo(to, 1f);
        }

        void Gramophone()
        {
            playing = !playing;
            GameEvents.Raise(playing ? "study_gramophone:play" : "study_gramophone:stop");
        }

        void Radio() { GameEvents.Raise("radio:switch"); }
    }
}
