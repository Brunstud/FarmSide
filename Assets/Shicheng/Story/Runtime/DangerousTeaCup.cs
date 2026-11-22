using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// D3-C (D-11/12): the danger-tea cup is the one scene cup (object "TeaCup", item id tea_cup), shared with the Day 1 tea.
    /// Grabbing it while she holds it out = drinking it. NpcActor.Hold switches every collider and XR interactable of a held
    /// prop off, so this component switches them back on only while she is holding the cup out (<see cref="Arm"/>) and
    /// switches them off again afterwards. Grabbed fires once per arming. <see cref="GetOrAdd"/> adds it (and a kinematic
    /// Rigidbody / a disabled XRGrabInteractable if the cup has none) at run time; no prefab needs to carry it.
    /// If no cup could be held, MainLineCoordinator builds <see cref="CreatePlaceholder"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DangerousTeaCup : MonoBehaviour
    {
        /// <summary>The story item id (hold tea_cup): the same item as the Day 1 tea.</summary>
        public const string ItemId = "tea_cup";
        /// <summary>Name of the placeholder cup (matches the tea_cup rules).</summary>
        public const string ObjectName = "TeaCup";

        public event Action Grabbed;

        XRGrabInteractable grab;
        Collider[] colliders;
        bool listening, fired;

        public bool Armed { get; private set; }

        void Awake() => Cache();

        void Cache()
        {
            if (grab == null) grab = GetComponent<XRGrabInteractable>();
            if (colliders == null || colliders.Length == 0) colliders = GetComponentsInChildren<Collider>(true);
            if (grab != null && !listening)
            {
                grab.selectEntered.AddListener(OnSelectEntered);
                listening = true;
            }
        }

        void OnDestroy()
        {
            if (grab != null && listening) grab.selectEntered.RemoveListener(OnSelectEntered);
        }

        /// <summary>
        /// On: the player can take the cup (only while it is held out). Off: no interaction. ignoreRoot = her body (the
        /// cup must not push her character controller around while it is in her hand).
        /// </summary>
        public void Arm(bool on, Transform ignoreRoot = null)
        {
            Cache();
            Armed = on;
            fired = false;
            if (on && ignoreRoot != null)
                foreach (var mine in colliders)
                    foreach (var hers in ignoreRoot.GetComponentsInChildren<Collider>(true))
                        if (mine != null && hers != null && mine != hers && !hers.transform.IsChildOf(transform)) Physics.IgnoreCollision(mine, hers, true);
            foreach (var c in colliders) if (c != null) c.enabled = on;
            if (grab != null) grab.enabled = on;
            else if (on) Debug.LogWarning("[D3] DangerousTeaCup has no XRGrabInteractable: the player cannot take it (use the panel's Accept Tea).", this);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (!Armed || fired) return;
            fired = true;
            Debug.Log("[D3] the player took the danger tea.", this);
            Grabbed?.Invoke();
        }

        /// <summary>The component on a held cup, added (with the XR pieces it needs) when missing.</summary>
        public static DangerousTeaCup GetOrAdd(GameObject go)
        {
            if (go == null) return null;
            var existing = go.GetComponent<DangerousTeaCup>();
            if (existing != null) return existing;
            if (go.GetComponent<Rigidbody>() == null)
            {
                var body = go.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
            }
            if (go.GetComponent<XRGrabInteractable>() == null)
            {
                var interactable = go.AddComponent<XRGrabInteractable>();
                interactable.movementType = XRBaseInteractable.MovementType.Instantaneous;
                interactable.throwOnDetach = false;
                interactable.enabled = false;   // only while she holds the cup out
            }
            return go.AddComponent<DangerousTeaCup>();
        }

        /// <summary>Simplest cup: a small cylinder with a kinematic body and a (disabled) XRGrabInteractable, Instantaneous.</summary>
        public static GameObject CreatePlaceholder()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = ObjectName;
            go.transform.localScale = new Vector3(0.07f, 0.045f, 0.07f);
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var interactable = go.AddComponent<XRGrabInteractable>();
            interactable.movementType = XRBaseInteractable.MovementType.Instantaneous;
            interactable.throwOnDetach = false;
            interactable.enabled = false;
            go.AddComponent<DangerousTeaCup>();
            return go;
        }
    }
}
