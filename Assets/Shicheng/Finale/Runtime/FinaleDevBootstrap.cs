using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Finale
{
    /// <summary>
    /// Editor only: when Shicheng_Finale is played on its own (no XROrigin in any loaded scene), spawn the XRI Starter
    /// XR Origin outside the entry door, the XR Device Simulator and a small floor to stand on outside the door; two
    /// frames later the flashlight is attached to the right hand and switched on. Darkness is on from the start.
    /// In the full game (Main + scenes) an XROrigin already exists, so it does nothing.
    /// </summary>
    public class FinaleDevBootstrap : MonoBehaviour
    {
        public const string XROriginPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        public const string SimulatorPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.5.1/XR Device Simulator/XR Device Simulator.prefab";

        public FinaleConfig config;
        public Transform roomRoot;
        public Transform entrancePoint;
        public FinaleAtmosphere atmosphere;
        public GameObject flashlightPrefab;
        [Tooltip("How far outside the entry wall (z = 0) the dev player starts.")]
        public float startOutside = 1.0f;

        /// <summary>True when this bootstrap spawned the rig (single-scene dev mode).</summary>
        public bool IsDevMode { get; private set; }

#if UNITY_EDITOR
        void Start()
        {
            if (FindAnyObjectByType<XROrigin>() != null) return;   // full game / a rig placed by hand

            var originPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(XROriginPrefabPath);
            var simulatorPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefabPath);
            if (originPrefab == null)
            {
                Debug.LogWarning("[Finale] dev bootstrap: XR Origin prefab not found at " + XROriginPrefabPath, this);
                return;
            }
            IsDevMode = true;
            if (atmosphere != null) atmosphere.ForceOn = true;

            Transform room = roomRoot != null ? roomRoot : transform;
            float doorX = entrancePoint != null ? room.InverseTransformPoint(entrancePoint.position).x : (config != null ? config.entryDoorCenterX : -6f);
            float t = config != null ? config.wallThickness : 0.3f;

            // A small floor outside the doorway (the basement is not there when this scene runs alone).
            var apron = GameObject.CreatePrimitive(PrimitiveType.Cube);
            apron.name = "DevApron (runtime)";
            apron.transform.SetParent(room, false);
            apron.transform.localScale = new Vector3(3f, t, 3f);
            apron.transform.localPosition = new Vector3(doorX, -t * 0.5f, -t - 1.5f);
            apron.transform.localRotation = Quaternion.identity;

            Vector3 start = room.TransformPoint(new Vector3(doorX, 0f, -t - startOutside));
            var rig = Instantiate(originPrefab, start, Quaternion.LookRotation(room.forward, Vector3.up));
            rig.name = "XR Origin (dev)";
            if (simulatorPrefab != null) Instantiate(simulatorPrefab).name = "XR Device Simulator (dev)";
            else Debug.LogWarning("[Finale] dev bootstrap: XR Device Simulator prefab not found at " + SimulatorPrefabPath, this);

            if (flashlightPrefab != null)
            {
                var lamp = Instantiate(flashlightPrefab, start + Vector3.up * 1f, Quaternion.LookRotation(room.forward, Vector3.up));
                lamp.name = "Flashlight (dev)";
                StartCoroutine(AttachLater(lamp.GetComponent<FlashlightBeam>(), start));
            }
            else
            {
                Debug.LogWarning("[Finale] dev bootstrap: no flashlight prefab assigned (run FarmSide/Finale/Build Flashlight Prefab, then Build Finale Scene).", this);
            }
            Debug.Log("[Finale] dev bootstrap: XR Origin, simulator and flashlight spawned (no XROrigin was loaded).", this);
        }

        IEnumerator AttachLater(FlashlightBeam lamp, Vector3 feet)
        {
            yield return null;
            yield return null;   // the rig's controllers exist and have their first pose
            if (lamp == null) yield break;
            if (lamp.AttachToHand(InteractorHandedness.Right)) lamp.SetOn(true);
            else
            {
                lamp.PlaceAt(feet + Vector3.up * 0.06f, Quaternion.Euler(0f, 0f, 90f), false);
                lamp.SetOn(true);
                Debug.LogWarning("[Finale] dev bootstrap: right controller not found; the flashlight lies at your feet (on).", this);
            }
        }
#endif
    }
}
