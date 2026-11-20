using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace FarmSide.Menu
{
    public sealed class MenuRig : MonoBehaviour
    {
#if UNITY_EDITOR
        public const string EditorSimulatorPath =
            "Assets/Samples/XR Interaction Toolkit/3.5.1/XR Device Simulator/XR Device Simulator.prefab";
#endif

        [SerializeField] MenuConfig config;
        [SerializeField] MenuKuriPresenter kuri;
        [SerializeField] MenuLocalSky sky;
        GameObject standalone;

        public void Configure(MenuConfig menuConfig, MenuKuriPresenter presenter, MenuLocalSky localSky)
        {
            config = menuConfig;
            kuri = presenter;
            sky = localSky;
        }

        void Start()
        {
            var origin = FindFirstObjectByType<XROrigin>();
            if (origin == null || !origin.isActiveAndEnabled)
            {
                var scene = gameObject.scene;
                if (scene != SceneManager.GetActiveScene() || SceneManager.sceneCount != 1 ||
                    FindFirstObjectByType<XROrigin>(FindObjectsInactive.Include) != null)
                {
                    Debug.LogWarning("[Menu] An additive launch needs an active XR Origin supplied by its host.", this);
                    return;
                }

                if (config.xrOriginPrefab == null)
                {
                    Debug.LogError("[Menu] MenuConfig is missing the standalone XR Origin prefab.", this);
                    return;
                }

                origin = CreateStandaloneRig();
            }

            if (origin.Camera != null)
            {
                kuri.SetLookTarget(origin.Camera.transform);
                if (sky != null) sky.SetCamera(origin.Camera);
            }
            else
                Debug.LogWarning("[Menu] The XR Origin has no camera assigned.", this);
            if (EventSystem.current == null || EventSystem.current.GetComponent<XRUIInputModule>() == null)
                Debug.LogWarning("[Menu] Settings needs an active EventSystem with XRUIInputModule.", this);
        }

        XROrigin CreateStandaloneRig()
        {
            standalone = new GameObject("Standalone XR");
            standalone.SetActive(false);
            standalone.transform.SetParent(transform, false);
            var instance = Instantiate(config.xrOriginPrefab, standalone.transform, false);
            instance.name = "XR Origin";
            if (FindAnyObjectByType<EventSystem>() == null && instance.GetComponentInChildren<EventSystem>(true) == null)
            {
                var ui = new GameObject("Menu EventSystem");
                ui.transform.SetParent(standalone.transform, false);
                ui.AddComponent<EventSystem>();
                var module = ui.AddComponent<XRUIInputModule>();
                module.activeInputMode = XRUIInputModule.ActiveInputMode.InputSystemActions;
            }

            // Configure the instance before input and locomotion components receive OnEnable.
            foreach (var provider in instance.GetComponentsInChildren<LocomotionProvider>(true))
                provider.enabled = false;
            foreach (var input in instance.GetComponentsInChildren<ControllerInputActionManager>(true))
                input.smoothMotionEnabled = true; // Prevent the teleport ray from replacing the board ray.

#if UNITY_EDITOR
            EnsureEditorSimulator(standalone.transform);
#endif
            standalone.SetActive(true);
            return instance.GetComponentInChildren<XROrigin>();
        }

#if UNITY_EDITOR
        internal static void EnsureEditorSimulator(Transform parent)
        {
            var simulatorPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(EditorSimulatorPath);
            // The project already uses the classic XRI sample simulator.
#pragma warning disable CS0618
            bool simulatorExists = FindAnyObjectByType<UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRDeviceSimulator>(
                FindObjectsInactive.Include) != null;
#pragma warning restore CS0618
            if (simulatorPrefab != null && !simulatorExists)
            {
                var simulator = Instantiate(simulatorPrefab, parent, false);
                simulator.name = "XR Device Simulator (Editor)";
            }
            else if (simulatorPrefab == null)
                Debug.LogWarning("[Menu] XR Device Simulator prefab missing. Use connected XR controllers.", parent);
        }
#endif

        public void ReleaseStandaloneRig()
        {
            if (standalone == null) return;
            kuri.SetLookTarget(null);
            if (sky != null) sky.SetCamera(null);
            standalone.SetActive(false);
            Destroy(standalone);
            standalone = null;
        }
    }
}
