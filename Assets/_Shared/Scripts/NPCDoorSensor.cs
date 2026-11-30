using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Opens a door for the NPC (Kuri) and closes it again after she has gone through.
///
/// Put it on the door (or its frame) and assign the moving leaf. The leaf's pivot must sit on the hinge.
///   - She (any NPCMotor, or an object with <see cref="npcTag"/>) comes within <see cref="range"/> m of the closed leaf's
///     centre: the door swings open by <see cref="openAngle"/> degrees, AWAY from her (the side she is not on).
///   - When she has been out of range for <see cref="closeDelay"/> s it closes again — only if this sensor opened it.
///     A door the player opened, closed or is holding is never touched.
///   - While the player holds the door (any XRBaseInteractable on the door is selected) nothing is animated.
///   - Chase mode (<see cref="ChaseMode"/> = true, set by the chase logic): the door waits <see cref="ChaseOpenDelay"/> s
///     before opening, and <see cref="ShouldWait"/> tells NPC movement to pause in front of it until it is open enough.
/// The NavMesh must stay walkable through the doorway (do not carve it with a NavMeshObstacle on the leaf).
/// </summary>
[DisallowMultipleComponent]
public class NPCDoorSensor : MonoBehaviour
{
    [Tooltip("The moving door leaf (pivot on the hinge). Empty = this transform.")]
    public Transform doorLeaf;
    [Tooltip("Hinge axis in the leaf's local space (usually up).")]
    public Vector3 hingeAxis = Vector3.up;
    public enum SwingDirection { AwayFromNpc, Positive, Negative }
    public SwingDirection swingDirection;
    [Tooltip("Disable to deny automatic NPC opening without changing the player lock.")]
    public bool allowNpcOpening = true;
    [Range(10f, 170f)] public float openAngle = 95f;
    [Min(0.05f)] public float openSeconds = 0.7f;
    [Min(0.05f)] public float closeSeconds = 0.9f;
    [Tooltip("She opens the door from this far away (m, horizontal, from the closed leaf's centre).")]
    [Min(0.3f)] public float range = 1.2f;
    [Tooltip("Seconds she must be out of range before the door closes again.")]
    [Min(0f)] public float closeDelay = 1.0f;
    [Tooltip("Objects with this tag count as the NPC too (besides anything with NPCMotor). Empty = NPCMotor only.")]
    public string npcTag = "NPC";

    /// <summary>Chase mode (set by the chase logic): wait <see cref="ChaseOpenDelay"/> s before opening; NPCs pause at the door.</summary>
    public static bool ChaseMode;
    /// <summary>Seconds a door waits in chase mode before it opens.</summary>
    public static float ChaseOpenDelay = 0.8f;
    /// <summary>Raised when a door starts opening for an NPC (door, npc).</summary>
    public static event Action<NPCDoorSensor, Transform> Opening;

    public enum DoorState { Closed, WaitingToOpen, Opening, Open, Closing }

    public DoorState State => state;
    /// <summary>True when this sensor opened the door (only then it closes it again).</summary>
    public bool OpenedByNpc => openedByNpc;
    /// <summary>True while the player holds the door.</summary>
    public bool IsGrabbed { get; private set; }
    /// <summary>0 = closed, 1 = fully open.</summary>
    public float Openness => Mathf.Abs(ActualAngle) / Mathf.Max(1f, openAngle);
    /// <summary>World centre of the closed leaf (where the distance to her is measured).</summary>
    public Vector3 Center => Leaf.parent != null ? Leaf.parent.TransformPoint(centerInLeafParent) : centerInLeafParent;

    public float ActualAngle => LeafAngle();
    public bool StableForPassage => allowNpcOpening && isActiveAndEnabled &&
        state != DoorState.Closing && state != DoorState.WaitingToOpen &&
        Mathf.Abs(ActualAngle) >= Mathf.Min(82f, openAngle * 0.94f);

    readonly List<Transform> requests = new List<Transform>();
    public int RequestCount => requests.Count;
    bool traceCycle;
    public bool RequestOpen(Transform who)
    {
        if (!allowNpcOpening || !isActiveAndEnabled || who == null) return false;
        if (!requests.Contains(who))
        {
            requests.Add(who);
            if (who.TryGetComponent<NPCMotor>(out var motor)) traceCycle |= motor.tuning.logDoorTraversal;
        }
        nextScan = 0f;
        return true;
    }
    public void ReleaseOpen(Transform who) => requests.Remove(who);

    Transform Requester()
    {
        for (int i = requests.Count - 1; i >= 0; i--)
            if (!requests[i] || !requests[i].gameObject.activeInHierarchy) requests.RemoveAt(i);
        return requests.Count == 0 ? null : requests[0];
    }

    static readonly List<NPCDoorSensor> all = new List<NPCDoorSensor>();
    public static IReadOnlyList<NPCDoorSensor> All => all;

    static readonly List<Transform> npcs = new List<Transform>();
    static float npcsFoundAt = -10f;

    DoorState state = DoorState.Closed;
    bool openedByNpc;
    Quaternion closedLocal;
    Vector3 centerInLeafParent;
    float currentAngle, fromAngle, toAngle, animTime, animSeconds, waitUntil, outOfRangeSince = -1f, nextScan, lastSetAngle;
    Transform opener;
    XRBaseInteractable[] interactables = new XRBaseInteractable[0];
    Rigidbody leafBody;
    bool bodyWasKinematic, prepared;
    HingeJoint hinge;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        all.Clear();
        npcs.Clear();
        npcsFoundAt = -10f;
        ChaseMode = false;
        ChaseOpenDelay = 0.8f;
        Opening = null;
    }

    Transform Leaf => doorLeaf != null ? doorLeaf : transform;

    void Awake() => Prepare();

    /// <summary>Capture the closed pose (Awake; tests call it directly). Idempotent.</summary>
    public void Prepare()
    {
        if (prepared) return;
        prepared = true;
        var leaf = Leaf;
        closedLocal = leaf.localRotation;
        Vector3 center = leaf.position;
        var renderers = leaf.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            center = b.center;
        }
        centerInLeafParent = leaf.parent != null ? leaf.parent.InverseTransformPoint(center) : center;
        var list = new List<XRBaseInteractable>(GetComponentsInChildren<XRBaseInteractable>(true));
        if (doorLeaf != null)
            foreach (var i in doorLeaf.GetComponentsInChildren<XRBaseInteractable>(true))
                if (!list.Contains(i)) list.Add(i);
        interactables = list.ToArray();
        leafBody = leaf.GetComponent<Rigidbody>();
        hinge = leaf.GetComponent<HingeJoint>();
    }

    void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    void OnDisable()
    {
        all.Remove(this);
        requests.Clear();
        if (state == DoorState.Opening || state == DoorState.Closing) EndAnimation();
        state = prepared && Mathf.Abs(ActualAngle) > 5f ? DoorState.Open : DoorState.Closed;
        outOfRangeSince = -1f;
    }

    // ------------------------------------------------------------------ frame

    void Update()
    {
        IsGrabbed = AnyGrabbed();
        if (IsGrabbed)
        {
            // The player owns the door now: stop animating and never auto-close what they moved.
            if (state == DoorState.Opening || state == DoorState.Closing) EndAnimation();
            openedByNpc = false;
            state = Mathf.Abs(LeafAngle()) > 5f ? DoorState.Open : DoorState.Closed;
            return;
        }

        Transform requester = Requester();
        if (state == DoorState.Closing && requester != null && allowNpcOpening)
        {
            EndAnimation();
            opener = requester;
            // Retrace this closing swing; changing sign here sweeps across the requester.
            StartAnimation(DoorState.Opening, lastOpenTarget, openSeconds);
            Opening?.Invoke(this, opener);
        }
        if (state == DoorState.Opening || state == DoorState.Closing) { Animate(); return; }
        if (state == DoorState.WaitingToOpen)
        {
            if (!allowNpcOpening || (requester == null && (explicitWait || opener == null ||
                Vector3.Distance(opener.position, Center) > range + 0.6f))) state = DoorState.Closed;
            else if (Time.time >= waitUntil) { opener = requester != null ? requester : opener; BeginOpen(); }
            return;
        }

        // The player may have pushed the door (physics door) since we last set it.
        if (Mathf.Abs(Mathf.DeltaAngle(LeafAngle(), lastSetAngle)) > 3f)
        {
            openedByNpc = false;
            state = Mathf.Abs(LeafAngle()) > 5f ? DoorState.Open : DoorState.Closed;
            lastSetAngle = LeafAngle();
        }

        if (Time.time < nextScan) return;
        nextScan = Time.time + 0.1f;
        var npc = NearestNpc(out float distance, true);
        bool inRange = npc != null && distance <= range;
        bool needsOpen = state == DoorState.Closed || (state == DoorState.Open && !StableForPassage && requester != null);
        if (allowNpcOpening && needsOpen && (requester != null || inRange))
        {
            explicitWait = requester != null;
            opener = requester != null ? requester : npc;
            if (ChaseMode && ChaseOpenDelay > 0f)
            {
                state = DoorState.WaitingToOpen;
                waitUntil = Time.time + ChaseOpenDelay;
            }
            else BeginOpen();
            return;
        }
        if (state == DoorState.Open && openedByNpc)
        {
            // A cancelled task drops its lease immediately. A body still in the swing keeps the door safe.
            bool near = requester != null || (NearestNpc(out float occupied, false) != null && occupied <= range + 0.4f);
            if (near) { outOfRangeSince = -1f; return; }
            if (outOfRangeSince < 0f) outOfRangeSince = Time.time;
            if (Time.time - outOfRangeSince >= closeDelay) BeginClose();
        }
    }

    // ------------------------------------------------------------------ NPC detection

    Transform NearestNpc(out float distance, bool opening)
    {
        RefreshNpcs(npcTag);
        Vector3 c = Center;
        Transform best = null;
        distance = float.MaxValue;
        foreach (var t in npcs)
        {
            if (t == null || !t.gameObject.activeInHierarchy) continue;
            Vector3 d = t.position - c;
            if (Mathf.Abs(d.y) > 1.65f) continue;
            if (opening && t.TryGetComponent<NPCMotor>(out var motor) && motor.UsesDoorRequests(this)) continue;
            d.y = 0f;
            float m = d.magnitude;
            if (m < distance) { distance = m; best = t; }
        }
        return best;
    }

    static void RefreshNpcs(string tag)
    {
        if (Time.time - npcsFoundAt < 1f) return;
        npcsFoundAt = Time.time;
        npcs.Clear();
        foreach (var m in FindObjectsByType<NPCMotor>(FindObjectsSortMode.None)) npcs.Add(m.transform);
        if (string.IsNullOrEmpty(tag)) return;
        try
        {
            foreach (var go in GameObject.FindGameObjectsWithTag(tag))
                if (!npcs.Contains(go.transform)) npcs.Add(go.transform);
        }
        catch (UnityException) { /* tag not defined in this project: NPCMotor only */ }
    }

    bool AnyGrabbed()
    {
        foreach (var i in interactables)
            if (i != null && i.isSelected) return true;
        return false;
    }

    // ------------------------------------------------------------------ animation

    /// <summary>Leaf angle (degrees, signed) around the hinge relative to the closed pose.</summary>
    float LeafAngle()
    {
        var delta = Quaternion.Inverse(closedLocal) * Leaf.localRotation;
        delta.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f) angle -= 360f;
        return Vector3.Dot(axis, hingeAxis.normalized) >= 0f ? angle : -angle;
    }

    void SetAngle(float angle)
    {
        currentAngle = angle;
        lastSetAngle = angle;
        Leaf.localRotation = closedLocal * Quaternion.AngleAxis(angle, hingeAxis.normalized);
    }

    /// <summary>+openAngle or -openAngle: the one that moves the leaf's centre away from the NPC.</summary>
    public float AwayAngle(Vector3 npcPosition)
    {
        Prepare();
        var leaf = Leaf;
        var parent = leaf.parent;
        Vector3 Swung(float angle)
        {
            Quaternion r = closedLocal * Quaternion.AngleAxis(angle, hingeAxis.normalized) * Quaternion.Inverse(closedLocal);
            Vector3 local = leaf.localPosition + r * (centerInLeafParent - leaf.localPosition);
            return parent != null ? parent.TransformPoint(local) : local;
        }
        float plus = Flat(Swung(openAngle) - npcPosition), minus = Flat(Swung(-openAngle) - npcPosition);
        float chosen = swingDirection == SwingDirection.Positive ? openAngle :
            swingDirection == SwingDirection.Negative ? -openAngle : plus >= minus ? openAngle : -openAngle;
        if (hinge == null || !hinge.useLimits) return chosen;
        float sign = Vector3.Dot(hinge.axis, hingeAxis) >= 0f ? 1f : -1f;
        var limits = hinge.limits;
        float Clamp(float angle) => sign * Mathf.Clamp(sign * angle, limits.min, limits.max);
        if (swingDirection == SwingDirection.AwayFromNpc && Mathf.Abs(Clamp(chosen)) < Mathf.Abs(Clamp(-chosen)))
            chosen = -chosen;
        return Clamp(chosen);
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude; }

    float lastOpenTarget;
    bool explicitWait;

    void BeginOpen()
    {
        toAngle = opener != null ? AwayAngle(opener.position) : openAngle;
        lastOpenTarget = toAngle;
        StartAnimation(DoorState.Opening, toAngle, openSeconds);
        openedByNpc = true;
        outOfRangeSince = -1f;
        if (traceCycle) Debug.Log($"[Door] {Time.time:F2} OpeningStarted {name} angle={ActualAngle:F1}",this);
        Opening?.Invoke(this, opener);
    }

    public event Action<NPCDoorSensor> Closing;
    void BeginClose()
    {
        StartAnimation(DoorState.Closing, 0f, closeSeconds);
        if (traceCycle) Debug.Log($"[Door] {Time.time:F2} ClosingStarted {name}",this);
        Closing?.Invoke(this);
    }

    void StartAnimation(DoorState next, float target, float seconds)
    {
        fromAngle = LeafAngle();
        toAngle = target;
        animTime = 0f;
        animSeconds = Mathf.Max(0.05f, seconds * Mathf.Clamp01(Mathf.Abs(target - fromAngle) / Mathf.Max(1f, openAngle)));
        state = next;
        if (leafBody != null)
        {
            bodyWasKinematic = leafBody.isKinematic;
            leafBody.isKinematic = true;
        }
    }

    void Animate()
    {
        animTime += Time.deltaTime;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(animTime / animSeconds));
        SetAngle(Mathf.Lerp(fromAngle, toAngle, k));
        if (animTime < animSeconds) return;
        var finished = state;
        EndAnimation();
        state = finished == DoorState.Opening ? DoorState.Open : DoorState.Closed;
        if (state == DoorState.Closed) { openedByNpc = false; traceCycle = false; }
    }

    void EndAnimation()
    {
        if (leafBody != null) leafBody.isKinematic = bodyWasKinematic;
    }

    // ------------------------------------------------------------------ NPC movement support

    /// <summary>
    /// Chase mode only: true when an NPC at <paramref name="npcPosition"/> heading along <paramref name="moveDirection"/>
    /// should stop in front of a door that is not open enough yet (closed, waiting the chase delay, opening, or held shut
    /// by the player). NPCMotor pauses its walk while this is true.
    /// </summary>
    public static bool ShouldWait(Vector3 npcPosition, Vector3 moveDirection, out NPCDoorSensor door) =>
        ShouldWait(npcPosition, moveDirection, all, out door);

    /// <summary>Same as above over the given doors (tests).</summary>
    public static bool ShouldWait(Vector3 npcPosition, Vector3 moveDirection, IEnumerable<NPCDoorSensor> doors, out NPCDoorSensor door)
    {
        door = null;
        if (!ChaseMode) return false;
        moveDirection.y = 0f;
        foreach (var d in doors)
        {
            if (d == null || (Application.isPlaying && !d.isActiveAndEnabled)) continue;
            d.Prepare();
            Vector3 to = d.Center - npcPosition;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist > d.range + 0.3f) continue;
            if (dist > 0.4f && moveDirection.sqrMagnitude > 1e-4f && Vector3.Dot(moveDirection.normalized, to / dist) < 0.2f) continue;
            bool ready = d.StableForPassage; // Legacy proximity hint; the motor also checks physical clearance.
            if (ready) continue;
            door = d;
            return true;
        }
        return false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.5f);
        Vector3 c = Application.isPlaying ? Center : Leaf.position;
        Gizmos.DrawWireSphere(c, range);
    }
}
