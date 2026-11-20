using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Finale.EditorTools
{
    internal static class FinaleGatePrefabs
    {
        const string PrefabFolder = "Assets/Shicheng/Prefabs";
        const string GatePath = PrefabFolder + "/EntryGate.prefab";
        const string KeyPath = PrefabFolder + "/Key.prefab";

        [MenuItem("FarmSide/Tools/Build/Finale/Build Entry Gate and Key Prefabs", false, 1020)]
        public static void BuildPrefabs()
        {
            var config = FinaleMenus.GetOrCreateConfig();
            var rust = FinaleAssets.Materials(config).Rust;
            Build(config, rust, true);
            AssetDatabase.SaveAssets();
        }

        internal static (GameObject gate, GameObject key) Build(FinaleConfig config, Material rust, bool overwrite)
        {
            FinaleMenus.EnsureFolder(PrefabFolder);
            var gate = AssetDatabase.LoadAssetAtPath<GameObject>(GatePath);
            var key = AssetDatabase.LoadAssetAtPath<GameObject>(KeyPath);
            if (gate == null || overwrite) gate = BuildGate(config, rust);
            if (key == null || overwrite) key = BuildKey(config, rust);
            return (gate, key);
        }

        static GameObject BuildGate(FinaleConfig config, Material rust)
        {
            var root = new GameObject("EntryGate");
            try
            {
                var gate = root.AddComponent<EntryGate>();
                gate.config = config;

                float width = config.entryDoorWidth;
                float height = config.entryDoorHeight;
                float trim = config.gateFrameWidth;
                float depth = config.gateFrameDepth;
                var frame = FinaleSceneBuilder.Child(root.transform, "Frame");
                foreach (int side in new[] { -1, 1 })
                {
                    Box(frame, side < 0 ? "Left Jamb" : "Right Jamb",
                        new Vector3(side * (width + trim) * 0.5f, height * 0.5f, depth * 0.5f),
                        new Vector3(trim, height, depth), rust);
                }
                Box(frame, "Lintel", new Vector3(0f, height + trim * 0.5f, depth * 0.5f),
                    new Vector3(config.GateFrameOuterSize.x, trim, depth), rust);

                var hinge = FinaleSceneBuilder.Child(root.transform, "Hinge");
                hinge.localPosition = new Vector3(-width * 0.5f, 0f, 0f);
                hinge.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                var leaf = Box(hinge, "Leaf", new Vector3(width * 0.5f, height * 0.5f, 0f),
                    new Vector3(width - 2f * config.gateLeafClearance, height - 2f * config.gateLeafClearance, config.gateLeafDepth), rust);
                gate.hinge = hinge;
                gate.leaf = leaf;

                var lockObject = FinaleSceneBuilder.Child(hinge, "Key Lock");
                var lockCenter = new Vector3(width - config.gateLockInset, config.gateLockHeight,
                    -(config.gateLeafDepth + config.gateLockSize.z) * 0.5f);
                lockObject.localPosition = lockCenter;
                var lockVisual = Box(lockObject, "Housing", Vector3.zero, config.gateLockSize, rust);
                Object.DestroyImmediate(lockVisual);
                gate.audioSource = FinaleSceneBuilder.Audio(lockObject.gameObject);

                var trigger = lockObject.gameObject.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.radius = config.gateSocketRadius;
                var socket = lockObject.gameObject.AddComponent<XRSocketInteractor>();
                socket.attachTransform = FinaleSceneBuilder.Child(lockObject, "Key Seat");
                socket.showInteractableHoverMeshes = false;
                socket.hoverSocketSnapping = true;
                socket.socketSnappingRadius = config.gateSocketRadius;
                var keyLock = lockObject.gameObject.AddComponent<KeyLock>();
                keyLock.seatedPose = socket.attachTransform;
                keyLock.gate = gate;

                return PrefabUtility.SaveAsPrefabAsset(root, GatePath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static GameObject BuildKey(FinaleConfig config, Material rust)
        {
            var root = new GameObject("Key");
            try
            {
                var body = root.AddComponent<Rigidbody>();
                body.mass = config.keyMass;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

                var stem = config.keyStemSize;
                var bow = config.keyBowSize;
                var tooth = config.keyToothSize;
                Box(root.transform, "Bow", new Vector3(0f, 0f, -stem.z - bow.z * 0.5f), bow, rust);
                Box(root.transform, "Stem", new Vector3(0f, 0f, -stem.z * 0.5f), stem, rust);
                Box(root.transform, "Tooth", new Vector3(tooth.x * 0.5f, 0f, -tooth.z * 0.5f), tooth, rust);

                var grab = root.AddComponent<XRGrabInteractable>();
                grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
                grab.useDynamicAttach = true;
                grab.throwOnDetach = false;
                root.AddComponent<KeyItem>().keyId = config.gateKeyId;
                return PrefabUtility.SaveAsPrefabAsset(root, KeyPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static BoxCollider Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(position, Quaternion.identity);
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go.GetComponent<BoxCollider>();
        }
    }
}

