using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// D3-C (D-11/12): the danger-tea cup is the one scene cup (object "TeaCup", item id tea_cup), shared with the Day 1 tea.
    /// V0.2 B04 design decision: CLICK = DRINK. While she holds the cup out (Offering), the player clicking her
    /// (<see cref="KuriClickTarget"/>) or selecting / grabbing this cup counts as "took the tea and drank it"; there is no
    /// separate "picked up" vs "drank" step, and the player never has to pull the cup out of her hand (it is a child of her
    /// hand bone and NpcActor.Hold switched its colliders / interactables off). Both paths raise tea:accepted, and
    /// TeaFlow.Accept settles once, so only one of them counts. Then <see cref="DrinkAway"/> shrinks the cup away (0.8 s)
    /// before drank:tea and Die(Tea).
    /// NpcActor.Hold switches every collider and XR interactable of a held prop off, so <see cref="Arm"/> switches them on
    /// only while the cup is held out and off again afterwards. Grabbed fires once per arming. <see cref="GetOrAdd"/> adds
    /// this component (and a kinematic Rigidbody / a disabled XRGrabInteractable when the cup and its children have none)
    /// at run time; no prefab needs to carry it. If no cup could be held, MainLineCoordinator builds <see cref="CreatePlaceholder"/>.
    /// Once set down (expired tea, NpcActor.PlaceHeldProp) it is disarmed: an ordinary scene cup, clicking it does nothing.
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
        bool listening, fired, warnedNoGrab;
        Vector3 drinkScale;
        bool drinking;
        readonly List<Renderer> hidden = new List<Renderer>();

        public bool Armed { get; private set; }

        void Awake() => Cache();

        void Cache()
        {
            // B04: the cup's interactable may sit on a child (Yunfan's TeaCup); only a missing one is a warning
            if (grab == null) grab = GetComponentInChildren<XRGrabInteractable>(true);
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
            else if (on && !warnedNoGrab)
            {
                warnedNoGrab = true;
                Debug.LogWarning("[D3] DangerousTeaCup: no XRGrabInteractable on the cup or its children; clicking Kuri still accepts the tea.", this);
            }
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (!Armed || fired) return;
            fired = true;
            Debug.Log("[D3] the player took the danger tea (cup selected).", this);
            Grabbed?.Invoke();
        }

        /// <summary>
        /// B04: the tea is drunk: the cup can no longer be taken (a player's hand that grabbed it lets go, it goes back to
        /// her hand), shrinks away over <paramref name="seconds"/> and is hidden. <see cref="RestoreAfterDrink"/> brings it
        /// back (full size, visible) before it is set down.
        /// </summary>
        public IEnumerator DrinkAway(float seconds, Transform handPoint, Vector3 localPosition, Quaternion localRotation)
        {
            Cache();
            Armed = false;
            fired = true;
            if (grab != null)
            {
                var manager = grab.interactionManager;
                if (grab.isSelected && manager != null)
                    foreach (var interactor in new List<IXRSelectInteractor>(grab.interactorsSelecting))
                        manager.SelectExit(interactor, (IXRSelectInteractable)grab);
                grab.enabled = false;
            }
            foreach (var c in colliders) if (c != null) c.enabled = false;
            if (handPoint != null && transform.parent != handPoint)
            {
                transform.SetParent(handPoint, false);
                transform.SetLocalPositionAndRotation(localPosition, localRotation);
            }
            if (!drinking) drinkScale = transform.localScale;
            drinking = true;
            float t = 0f;
            seconds = Mathf.Max(0.05f, seconds);
            while (t < seconds && this != null)
            {
                t += Time.deltaTime;
                transform.localScale = drinkScale * Mathf.Lerp(1f, 0.05f, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            if (this == null) yield break;
            hidden.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (r != null && r.enabled) { r.enabled = false; hidden.Add(r); }
        }

        /// <summary>Undo <see cref="DrinkAway"/>: full size and visible again (it is then set down empty).</summary>
        public void RestoreAfterDrink()
        {
            if (!drinking) return;
            drinking = false;
            transform.localScale = drinkScale;
            foreach (var r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
        }

        /// <summary>The component on a held cup, added (with the XR pieces it needs) when missing.</summary>
        public static DangerousTeaCup GetOrAdd(GameObject go)
        {
            if (go == null) return null;
            var existing = go.GetComponent<DangerousTeaCup>();
            if (existing != null) return existing;
            if (go.GetComponentInChildren<Rigidbody>(true) == null)
            {
                var body = go.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
            }
            if (go.GetComponentInChildren<XRGrabInteractable>(true) == null)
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
