using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Finale
{
    public class FinaleDevBootstrap : MonoBehaviour
    {
        public const string XROriginPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        public const string SimulatorPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.5.1/XR Device Simulator/XR Device Simulator.prefab";

        public FinaleConfig config;
        public Transform roomRoot;
        public Transform entrancePoint;
        public FinaleAtmosphere atmosphere;
        public EntryGate gate;
        public GameObject flashlightPrefab;
        public GameObject keyPrefab;

        public bool IsDevMode { get; private set; }
        public bool StartedAtGate { get; private set; }

        internal void PrepareSandboxAccess()
        {
            if (gate == null || config == null) return;
            if (FinaleConfig.DebugEnabled && config.devStartAtGate && isActiveAndEnabled) return;

            // Provide the unfinished story's access items while keeping the real lock and light threshold.
            gate.RequirePhysicalAccess = true;
            Physics.SyncTransforms();
            bool hasKey = System.Array.Exists(FindObjectsByType<KeyItem>(), item => item.keyId == config.gateKeyId);
            if (!hasKey) PlaceSandboxPickup(keyPrefab, 0.3f, "key");
            if (FlashlightBeam.All.Count == 0) PlaceSandboxPickup(flashlightPrefab, -0.3f, "flashlight");
        }

        void PlaceSandboxPickup(GameObject prefab, float side, string label)
        {
            // Probe the authored cellar floor on the approach side of the existing door.
            var sample = gate.transform.TransformPoint(new Vector3(side, 0.6f, -2f));
            var hits = Physics.RaycastAll(sample, Vector3.down, 1.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float distance = float.PositiveInfinity;
            Vector3 floor = default;
            foreach (var hit in hits)
            {
                if (hit.collider.gameObject.scene.name != "Yunfan_Indoor" || hit.normal.y < 0.7f || hit.distance >= distance) continue;
                distance = hit.distance;
                floor = hit.point;
            }
            if (prefab == null || float.IsPositiveInfinity(distance))
            {
                Debug.LogWarning($"[Finale] Could not place the Sandbox {label}. Check the Finale prefab assignment and cellar floor near EntryGate.", this);
                return;
            }

            var pickup = Instantiate(prefab, floor + Vector3.up * 0.15f, gate.transform.rotation);
            SceneManager.MoveGameObjectToScene(pickup, gameObject.scene);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        GameObject debugLamp, debugKey;
#if UNITY_EDITOR
        GameObject debugRig, debugSimulator;
#endif

        void OnDestroy()
        {
            if (debugLamp != null) Destroy(debugLamp);
            if (debugKey != null) Destroy(debugKey);
#if UNITY_EDITOR
            if (debugRig != null) Destroy(debugRig);
            if (debugSimulator != null) Destroy(debugSimulator);
#endif
        }

        IEnumerator Start()
        {
            if (config == null || roomRoot == null || gate == null) yield break;

            if (FinalePlayer.Origin == null)
            {
#if UNITY_EDITOR
                if (!SpawnStandaloneRig()) yield break;
#else
                yield break;
#endif
            }
            else if (!config.devStartAtGate) yield break;

            // Let the origin, controllers, and tracking-space offset get their initial pose.
            yield return null;
            yield return null;
            Vector3 start = config.devStartAtGate
                ? gate.transform.position - roomRoot.forward * config.devGateStartDistance
                : entrancePoint != null ? entrancePoint.position : gate.transform.position;

            if (!FinalePlayer.TeleportTo(start, roomRoot.forward)) yield break;
            if (config.devStartAtGate)
            {
                StartedAtGate = true;
                if (keyPrefab != null)
                {
                    debugKey = Instantiate(keyPrefab, start + roomRoot.TransformVector(config.devKeyAtFeetOffset), roomRoot.rotation);
                    SceneManager.MoveGameObjectToScene(debugKey, gameObject.scene);
                    if (config.devStartWithKeyInserted)
                    {
                        var keyLock = gate.GetComponentInChildren<KeyLock>(true);
                        var grab = debugKey.GetComponent<XRGrabInteractable>();
                        if (keyLock == null || !keyLock.TrySeatImmediately(grab))
                            Debug.LogWarning("[Finale] Could not seat the debug key in the entry lock.", this);
                    }
                }
                else Debug.LogWarning("[Finale] Debug start has no Key prefab assigned.", this);
            }

            if (flashlightPrefab == null)
            {
                Debug.LogWarning("[Finale] Debug start has no Flashlight prefab assigned.", this);
                yield break;
            }
            debugLamp = Instantiate(flashlightPrefab, start, roomRoot.rotation);
            SceneManager.MoveGameObjectToScene(debugLamp, gameObject.scene);
            var lamp = debugLamp.GetComponent<FlashlightBeam>();
            if (lamp != null && lamp.AttachToHand(InteractorHandedness.Right))
                lamp.SetOn(config.devStartFlashlightOn);
            else
            {
                Destroy(debugLamp);
                Debug.LogWarning("[Finale] Could not attach the debug flashlight to the right controller.", this);
            }
        }
#endif

#if UNITY_EDITOR
        bool SpawnStandaloneRig()
        {
            var originPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(XROriginPrefabPath);
            if (originPrefab == null)
            {
                Debug.LogWarning("[Finale] Standalone XR Origin prefab is missing.", this);
                return false;
            }

            IsDevMode = true;
            if (atmosphere != null) atmosphere.ForceOn = true;
            if (!config.devStartAtGate) gate.OpenImmediately();

            var apron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            apron.name = "Dev Apron";
            apron.transform.SetParent(roomRoot, false);
            apron.transform.localScale = config.devApronSize;
            apron.transform.localPosition = new Vector3(0f, -config.devApronSize.y * 0.5f, -config.wallThickness - config.devApronSize.z * 0.5f);

            Vector3 start = config.devStartAtGate
                ? gate.transform.position - roomRoot.forward * config.devGateStartDistance
                : entrancePoint != null ? entrancePoint.position : gate.transform.position;
            debugRig = Instantiate(originPrefab, start, roomRoot.rotation);
            debugRig.name = "XR Origin (dev)";
            var simulator = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefabPath);
            if (simulator != null)
            {
                debugSimulator = Instantiate(simulator);
                debugSimulator.name = "XR Device Simulator (dev)";
            }
            else Debug.LogWarning("[Finale] Standalone XR Device Simulator prefab is missing.", this);
            return true;
        }
#endif
    }
}
