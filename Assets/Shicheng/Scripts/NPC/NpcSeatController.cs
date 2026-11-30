using System;
using System.Collections;
using System.Collections.Generic;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// N2: how she sits down, lies down and gets up at a <see cref="SeatPoint"/>. Driven by NpcActor ("pose sit|lie|stand"); added to
/// the NPC at run time when the scene has none (Create Seat Points adds it so the values below can be tuned).
///   SitAt:     walk to the approach point (doors as usual), turn her back to the seat, lock the motor (NPCMotor.SetPoseLock, the
///              existing "agent off" for poses), Stand To Sit + Animator.MatchTarget onto the seat point, then the Sit loop.
///   StandFrom: Sit To Stand + MatchTarget back to where she stood, then onto the NavMesh and unlock.
///   LieDownAt: Standing Up played backwards (state speed -1), then the Laying Idle loop; StandFrom plays it forwards.
/// MatchTarget cannot run on a backwards clip, so the lie-down is aligned by <see cref="SeatMath.ConvergeFactor"/>; the same
/// convergence removes what is left over after a MatchTarget window, so she always ends exactly on the seat.
/// <see cref="Interrupt"/> is the instant version: no clip, agent back, on the NavMesh (teleports, death, chase, offstage).
/// </summary>
[DisallowMultipleComponent]
public sealed class NpcSeatController : MonoBehaviour
{
    [Header("Animator states (Add Poses To Locomotion Animator)")]
    public string sitDownState = "StandToSit";
    public string sitUpState = "SitToStand";
    public string lieDownState = "LieDown";
    public string lieUpState = "LieUp";
    public string sitLoop = "Sit";
    public string lieLoop = "Lie";
    public string idleState = "Idle";

    [Header("MatchTarget windows (normalized clip time)")]
    [Tooltip("Stand To Sit (2.23 s): the hips go back and down from 0.30 to 0.70.")]
    public Vector2 sitDownWindow = new Vector2(0.30f, 0.70f);
    [Tooltip("Sit To Stand (2.27 s): the hips come up from 0.35 to 0.75.")]
    public Vector2 sitUpWindow = new Vector2(0.35f, 0.75f);
    [Tooltip("Standing Up forwards (6.07 s): from the ground onto her feet.")]
    public Vector2 lieUpWindow = new Vector2(0.20f, 0.55f);
    [Tooltip("Standing Up backwards: clip time runs down, so the first value is the larger one (aligned by convergence).")]
    public Vector2 lieDownWindow = new Vector2(0.60f, 0.20f);
    [Tooltip("After this clip time Standing Up only stands around: lie down starts / get up ends here.")]
    [Range(0.65f, 1f)] public float standingUpEnd = 0.85f;
    [Header("Getting off (SitToStand)")]
    [Tooltip("Normalized time (0..1) where getting off transitions to Idle/Walk, skipping the trailing bend (~0.60-0.70).")]
    [Range(0.4f, 0.95f)] public float getOffExitTime = SeatTiming.DefaultGetOffExitTime;
    [Tooltip("Crossfade duration (s) out of getting off into Idle/Walk (0.15-0.25 s).")]
    [Range(0.05f, 0.5f)] public float getOffBlend = SeatTiming.DefaultGetOffBlend;
    [Tooltip("Lying: blend from the clip's first frame (she sits on the ground there) into the Laying Idle loop. Off = hold that frame.")]
    public bool restInLayingIdle = true;
    [Min(0f)] public float lieBlendSeconds = 1.2f;
    [Tooltip("Hips farther than this (m) from the seat point after lying down: sit and look up at the sky instead.")]
    public float maxLieError = 0.3f;

    [Header("Walking / aligning")]
    public float walkTimeout = 15f;
    [Tooltip("Still farther than this (m) from the standing spot after walking: she does not sit (warning).")]
    public float maxAlignDistance = 2.5f;
    public float alignSeconds = 0.5f;
    [Tooltip("Turning her back to the seat (degrees per second).")]
    public float alignTurnSpeed = 200f;

    [Header("Chairs")]
    [Tooltip("Her chair slides out when she comes this close to it (m).")]
    public float chairPullDistance = 1.5f;
    public float chairSlideSeconds = 0.6f;
    [Tooltip("Stand To Sit: the chair slides home from here (normalized time).")]
    [Range(0f, 1f)] public float chairInAt = 0.45f;
    [Tooltip("Sit To Stand: the chair slides out from here (normalized time).")]
    [Range(0f, 1f)] public float chairOutAt = 0.30f;
    [Tooltip("After she got up: a chair goes home once she and the player are this far from it (m) ...")]
    public float chairClearDistance = 0.7f;
    [Tooltip("... or after this long (s).")]
    public float chairReturnTimeout = 20f;
    [Tooltip("The player's chair is not pulled while the player is this close to it (m).")]
    public float playerChairGuard = 0.9f;

    readonly SeatFlow flow = new SeatFlow();
    NpcActor actor;
    NPCMotor motor;
    NPCGaze gaze;
    SeatPoint seat;
    NpcChair chair, playerChair;
    Vector3 stand;
    bool chairPulled, applyRoot;
    string loop;
    readonly HashSet<string> warned = new HashSet<string>();

    public SeatPoint Seat => seat;
    public bool Busy => flow.Busy;
    public bool Walking => flow.Walking;
    public bool Seated => flow.Seated;
    public SeatPhase Phase => flow.Phase;

    /// <summary>S-A (P0 fix): the story body. Resolved lazily: NpcActor is added at run time (FarmNpcContent.Bind) AFTER this
    /// scene component's Awake, so a reference cached in Awake stayed null and every sit / lie was refused.</summary>
    public NpcActor Actor { get { EnsureRefs(); return actor; } }
    public NPCMotor Motor { get { EnsureRefs(); return motor; } }
    /// <summary>The Animator in use NOW (NPCMotor.animator; an outfit swap replaces it, never cache it).</summary>
    public Animator Animator => Motor != null ? motor.animator : null;

    void Awake() => EnsureRefs();

    /// <summary>Fill whatever reference is still missing (cheap; called at every entry point).</summary>
    void EnsureRefs()
    {
        if (actor == null) actor = GetComponent<NpcActor>();
        if (motor == null) motor = GetComponent<NPCMotor>();
        if (gaze == null) gaze = GetComponent<NPCGaze>();
    }

    /// <summary>S-A: NpcActor hands itself over before every seat sequence (works whatever the component order was).</summary>
    public void Bind(NpcActor body, NPCMotor bodyMotor)
    {
        if (body != null) actor = body;
        if (bodyMotor != null) motor = bodyMotor;
        EnsureRefs();
    }

    void OnDisable() { if (flow.Busy) Interrupt(); }

    void Update()
    {
        if (!flow.Busy) return;
        EnsureRefs();
        if (NPCDoorSensor.ChaseMode)
        {
            if (actor != null) actor.ForceStand();   // a chase starts: up at once
            if (flow.Busy) Interrupt();
            return;
        }
        // A one-shot clip (drink, reach out) ends in the standing Idle: back to the seated loop.
        if (flow.Seated && InState(idleState)) FadeTo(loop, 0.3f);
    }

    // ------------------------------------------------------------------ public

    /// <summary>Sit down at a chair / sofa. <paramref name="seating"/> is called when the sit-down clip starts.</summary>
    public IEnumerator SitAt(SeatPoint target, Action seating = null) => Enter(target, false, seating);

    /// <summary>Lie down (Standing Up backwards).</summary>
    public IEnumerator LieDownAt(SeatPoint target, Action seating = null) => Enter(target, true, seating);

    /// <summary>Get up from the current seat, agent back on the NavMesh at the end.</summary>
    public IEnumerator StandFrom()
    {
        EnsureRefs();
        if (!flow.BeginLeave()) { Trace($"stand refused: phase {flow.Phase}"); yield break; }
        int run = flow.Run;
        var from = seat;
        SetGaze(false, false);
        Quaternion rot = from.SeatRotation;
        float blend = SeatTiming.ClampGetOffBlend(getOffBlend);
        if (loop == lieLoop)
        {
            yield return Play(run, lieUpState, restInLayingIdle ? 1f : 0.2f, 0f, standingUpEnd, lieUpWindow, true, stand, rot, null);
        }
        else
        {
            bool chairOut = false;
            float exitN = SeatTiming.ClampGetOffExitTime(getOffExitTime);
            Vector2 win = SeatTiming.ClampWindowBeforeExit(sitUpWindow, exitN);
            yield return Play(run, sitUpState, 0.25f, 0f, exitN, win, true, stand, rot, n =>
            {
                if (chairOut || !chairPulled || chair == null || n < chairOutAt) return;
                chairOut = true;
                chair.SlideOut(from.pullDistance, chairSlideSeconds);
            });
        }
        if (run != flow.Run) yield break;
        if (!IsLeavingToLocomotion(motor.animator)) FadeTo(idleState, blend);

        // Onto the NavMesh (the standing spot may be carved by the pulled chair).
        if (Sample(stand, 1.5f, out var floor) && Vector3.Distance(floor, transform.position) > 0.02f)
        {
            Vector3 start = transform.position;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(start, floor, Mathf.SmoothStep(0f, 1f, t / 0.35f));
                yield return null;
                if (run != flow.Run) yield break;
            }
            transform.position = floor;
        }
        motor.SetPoseLock(false);
        ReturnChairs();
        flow.Finish();
        seat = null;
    }

    /// <summary>The instant version of <see cref="StandFrom"/>: whatever she is doing at the seat ends now.</summary>
    public void Interrupt()
    {
        EnsureRefs();
        var cut = flow.Interrupt();
        if (cut == SeatPhase.None) return;
        SetGaze(false, false);
        if (cut >= SeatPhase.Aligning && motor != null)
        {
            motor.PoseMotion = null;
            var anim = motor.animator;
            if (anim != null && anim.isActiveAndEnabled && anim.isMatchingTarget) anim.InterruptMatchTarget(false);
            if (cut >= SeatPhase.Entering) FadeTo(idleState, 0.1f);
            if (Sample(stand, 2f, out var floor) || Sample(transform.position, 3f, out floor))
                NpcTeleport.Warp(motor, floor, transform.rotation, WarpReason.Rebind);
            motor.SetPoseLock(false);
        }
        ReturnChairs();
        seat = null;
    }

    // ------------------------------------------------------------------ entry

    IEnumerator Enter(SeatPoint target, bool lie, Action seating)
    {
        EnsureRefs();
        var anim = Animator;
        string problem = SeatChecks.EntryProblem(target != null, target != null && target.Placed, motor != null, actor != null,
                                                 anim != null && anim.runtimeAnimatorController != null, flow.Busy);
        if (problem != null || !flow.Begin())
        {
            problem ??= "the seat flow refused to begin";
            StoryLog.Warn($"[Seat] {(lie ? "lie" : "sit")} refused at '{(target != null ? target.name : "null")}': {problem} (phase {flow.Phase}); she does not {(lie ? "lie down" : "sit")}.");
            Trace($"step 0 FAIL: {problem}");
            yield break;
        }
        Trace($"step 0 ok: seat '{target.name}' resolved ({target.kind}), animator '{anim.name}' controller '{anim.runtimeAnimatorController.name}'");
        int run = flow.Run;
        seat = target;
        loop = lie ? lieLoop : sitLoop;
        chairPulled = false;
        chair = target.kind == SeatPoint.Kind.Chair ? NpcChair.Find(target.furniture, target.furnitureName) : null;

        if (target.kind == SeatPoint.Kind.Chair && target.pullPlayerChair && LunchDay())
        {
            yield return PullPlayerChair(run);
            if (run != flow.Run) yield break;
        }

        // 1. walk to the approach point; the chair slides out while she comes near
        var source = SeatMath.PickStand(target.approachPoint.position, 0.35f, 2.5f, Sample, out stand);
        Trace($"step 1: '{target.name}' ({(lie ? "lie" : "sit")}): approach {source} {Vector3.Distance(stand, target.approachPoint.position):0.00} m off, walking {Flat(transform.position - stand):0.0} m");
        if (source != SeatMath.StandSource.OnMesh && warned.Add(target.name + "approach"))
            Debug.LogWarning(source == SeatMath.StandSource.Nearest
                ? $"[Seat] '{target.name}': the approach point is off the NavMesh; she stands at the nearest point ({Vector3.Distance(stand, target.approachPoint.position):0.00} m away)."
                : $"[Seat] '{target.name}': no NavMesh within 2.5 m of the approach point.", target);
        bool pull = chair != null && chair.HasRoomBehind(target.pullDistance, Filter);
        if (chair != null && !pull && warned.Add(target.name + "room"))
            Debug.LogWarning($"[Seat] no NavMesh behind chair '{chair.name}': it is not pulled, she just sits.", chair);
        yield return Walk(run, stand, () =>
        {
            if (!pull || chairPulled || Flat(transform.position - chair.Home) > chairPullDistance) return;
            chairPulled = true;
            chair.SlideOut(target.pullDistance, chairSlideSeconds);
        });
        if (run != flow.Run) { Trace($"step 2 FAIL: '{target.name}': walk cut (another command / interrupt changed the run)"); yield break; }
        Trace($"step 2: '{target.name}': walk ended {actor.MoveStatus}, {Flat(transform.position - stand):0.00} m from the standing spot (limit {maxAlignDistance:0.0} m)");
        if (Flat(transform.position - stand) > maxAlignDistance)
        {
            // R2-D: this is the "15 s fallback": the walk ended (arrived / unreachable / timeout) too far from the standing spot, so she never sits.
            // It goes to the story log too (debug overlay / log file), not only the Unity console, so a missed sit-down is never silent.
            string miss = $"[Seat] '{target.name}' not reached ({Flat(transform.position - stand):0.0} m left, walk ended {actor.MoveStatus}); she stays on her feet. Check that the approach point is on the NavMesh and not blocked.";
            Debug.LogWarning(miss, target);
            StoryLog.Warn(miss);
            Trace("step 2 FAIL: approach not reached");
            Interrupt();
            yield break;
        }
        if (pull && !chairPulled)
        {
            chairPulled = true;
            chair.SlideOut(target.pullDistance, chairSlideSeconds);
        }

        // 2. turn her back to the seat, exactly on the standing spot
        flow.Advance(SeatPhase.Aligning);
        Trace($"step 3: '{target.name}': approach reached, aligning (motor locked)");
        motor.SetPoseLock(true);
        Vector3 fromPos = transform.position;
        Quaternion fromRot = transform.rotation, rot = target.SeatRotation;
        float seconds = Mathf.Max(alignSeconds, Quaternion.Angle(fromRot, rot) / Mathf.Max(30f, alignTurnSpeed));
        for (float t = 0f; t < seconds || (chairPulled && chair != null && chair.Moving); t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
            transform.SetPositionAndRotation(Vector3.Lerp(fromPos, stand, k), Quaternion.Slerp(fromRot, rot, k));
            yield return null;
            if (run != flow.Run) yield break;
        }
        transform.SetPositionAndRotation(stand, rot);

        // 3. the clip
        flow.Advance(SeatPhase.Entering);
        seating?.Invoke();
        Vector3 seatPos = target.seatPoint.position;
        // Q3: a seat point left at another height than the floor she stands on (e.g. y = 0 under a mound) would pull her
        // into / above the ground: use the floor height instead.
        seatPos.y = PoseRules.SeatHeight(seatPos.y, stand.y, PoseRules.MaxSeatHeightGap, out bool lifted);
        if (lifted && warned.Add(target.name + "height"))
            Debug.LogWarning($"[Seat] '{target.name}': the seat point is {target.seatPoint.position.y - stand.y:+0.00;-0.00} m from the floor she stands on; using the floor height. Move the seat point onto the ground.", target);
        Trace($"step 4: '{target.name}': playing {(lie ? lieDownState : sitDownState)} (can play: {CanPlay(lie ? lieDownState : sitDownState)})");
        if (lie)
        {
            yield return Play(run, lieDownState, 0.25f, standingUpEnd, 0f, lieDownWindow, false, seatPos, rot, null);
        }
        else
        {
            bool pushed = false;
            yield return Play(run, sitDownState, 0.2f, 0f, 0.95f, sitDownWindow, true, seatPos, rot, n =>
            {
                if (pushed || !chairPulled || chair == null || n < chairInAt) return;
                pushed = true;
                chair.SlideSeated(ChairRest.SeatedOffset(target.pullDistance, target.seatedPullDistance), chairSlideSeconds);   // not all the way in
            });
        }
        if (run != flow.Run) { Trace($"step 5 FAIL: '{target.name}': clip cut (run changed)"); yield break; }

        // 4. settle
        if (lie && HipsError(out float error) && error > maxLieError)
        {
            Debug.LogWarning($"[Seat] '{target.name}': her hips are {error:0.00} m from the seat point after lying down; she sits and looks at the sky instead.", target);
            loop = sitLoop;
            FadeTo(sitLoop, 0.6f);
            SetGaze(false, true);
        }
        else if (lie)
        {
            if (restInLayingIdle)
            {
                FadeTo(lieLoop, lieBlendSeconds);
                yield return new WaitForSeconds(lieBlendSeconds);
                if (run != flow.Run) yield break;
            }
            SetGaze(true, true);
        }
        else FadeTo(sitLoop, 0.35f);
        flow.Advance(SeatPhase.Seated);
        Trace($"step 6 ok: '{target.name}': seated, loop '{loop}' (in state: {InState(loop)})");
        StoryLog.Info($"[Story] {name}: {(lie ? "lies" : "sits")} at seat '{target.name}'.");
    }

    /// <summary>Q3 diagnosis: one line per branch of the seat sequence (editor / development builds only).</summary>
    [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    void Trace(string message) => Debug.Log("[Seat] " + message, this);

    // ------------------------------------------------------------------ walking / chairs

    IEnumerator Walk(int run, Vector3 to, Action tick)
    {
        actor.SeatWalk(to);
        float began = Time.time;
        while (Time.time - began < walkTimeout)
        {
            yield return null;
            if (run != flow.Run) yield break;
            tick?.Invoke();
            var s = actor.MoveStatus;
            if (s == MoveStatus.Moving) continue;
            if (s == MoveStatus.Unreachable && (motor.IsMoving || Time.time - began < 1f)) continue;   // partial path: as far as it goes
            break;
        }
        actor.SeatWalkEnd();
    }

    /// <summary>Day 2 on: at the Day 1 tea only her own chair is used.</summary>
    static bool LunchDay()
    {
        var director = FindAnyObjectByType<NpcDirector>();
        return director != null && director.Board != null && director.Board.GetInt(SleepRules.DayKey, 1) >= 2;
    }

    IEnumerator PullPlayerChair(int run)
    {
        playerChair = NpcChair.Find(null, seat.playerChairName);
        float d = seat.playerPullDistance;
        if (playerChair == null || !playerChair.AtHome || PlayerNear(playerChair, d) || !playerChair.HasRoomBehind(d, Filter)) yield break;
        if (!Sample(playerChair.SpotBehind(d), 0.8f, out var spot)) yield break;
        yield return Walk(run, spot, null);
        if (run != flow.Run) yield break;
        if (Flat(transform.position - spot) > 1.2f || PlayerNear(playerChair, d)) yield break;
        playerChair.SlideOut(d, chairSlideSeconds);
        yield return new WaitForSeconds(chairSlideSeconds + 0.2f);
    }

    bool PlayerNear(NpcChair c, float d)
    {
        var cam = Camera.main;
        return cam != null && SeatMath.FlatDistanceToSegment(cam.transform.position, c.Home, c.SpotBehind(d)) < playerChairGuard;
    }

    void ReturnChairs()
    {
        if (chair != null) chair.ReturnWhenClear(transform, chairClearDistance, chairSlideSeconds, chairReturnTimeout);
        if (playerChair != null) playerChair.ReturnWhenClear(transform, chairClearDistance, chairSlideSeconds, chairReturnTimeout);
    }

    // ------------------------------------------------------------------ clips

    /// <summary>
    /// Play a base-layer state from startN to endN (backwards when endN is smaller; the state itself has speed -1) and bring the
    /// body onto pos / rot: MatchTarget in the window plus convergence for the rest, or convergence in the window alone.
    /// </summary>
    IEnumerator Play(int run, string state, float fade, float startN, float endN, Vector2 window, bool matchTarget,
                     Vector3 pos, Quaternion rot, Action<float> progress)
    {
        var anim = motor.animator;
        if (!CanPlay(state))
        {
            if (warned.Add(state))
                Debug.LogWarning($"[Seat] the Animator has no '{state}' state: she slides into place. Run FarmSide/Tools/Build/NPC/Add Poses To Locomotion Animator.", this);
            progress?.Invoke(1f);
            FadeTo(flow.Phase == SeatPhase.Entering ? loop : idleState, 0.4f);
            Vector3 p0 = transform.position;
            Quaternion r0 = transform.rotation;
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.8f);
                transform.SetPositionAndRotation(Vector3.Lerp(p0, pos, k), Quaternion.Slerp(r0, rot, k));
                yield return null;
                if (run != flow.Run) yield break;
            }
            transform.SetPositionAndRotation(pos, rot);
            yield break;
        }

        foreach (var p in anim.parameters)
            if (p.type == AnimatorControllerParameterType.Trigger) anim.ResetTrigger(p.nameHash);
        int hash = Hash(anim, state);
        if (Mathf.Approximately(startN, 0f))
        {
            anim.CrossFadeInFixedTime(hash, fade, 0, 0f);
        }
        else
        {
            float length = anim.GetCurrentAnimatorStateInfo(0).length;
            if (!(length > 0.1f) || float.IsInfinity(length)) length = 1f;
            anim.CrossFade(hash, fade / length, 0, startN);
        }
        applyRoot = true;
        motor.PoseMotion = ApplyPoseMotion;

        bool forward = endN >= startN, matched = false, logged = false, entered = false;
        float began = Time.time, last = 0f;
        while (Time.time - began < 12f)
        {
            yield return null;
            if (run != flow.Run) yield break;   // Interrupt already cleared PoseMotion
            // S-A: an outfit swap replaces the Animator (NpcActor.RebindModel plays the same state on the new one): follow it
            if (motor.animator != anim && motor.animator != null)
            {
                Trace($"{state}: the Animator was replaced (outfit swap) during the clip; following the new one");
                anim = motor.animator;
                hash = Hash(anim, state);
                matched = false;
            }
            if (anim == null) break;
            bool inTransition = anim.IsInTransition(0);
            int curHash = anim.GetCurrentAnimatorStateInfo(0).fullPathHash;
            int nextHash = inTransition ? anim.GetNextAnimatorStateInfo(0).fullPathHash : 0;
            if (!TryInfo(anim, hash, out var info))
            {
                if (SeatTiming.ReachedOrTransitioningOut(entered, inTransition, curHash, nextHash, hash, 0f, endN, forward))
                    break;
                if (Time.time - began > 1.5f) { Trace($"{state}: FAIL the state never became current (another clip took the layer)"); break; }
                continue;
            }
            if (!entered) { entered = true; Trace($"{state}: state switch ok after {Time.time - began:0.00} s"); }
            float n = info.normalizedTime;
            progress?.Invoke(n);
            if (matchTarget && !matched && last <= 0f && !inTransition && n < window.y - 0.05f)
            {
                anim.MatchTarget(pos, rot, AvatarTarget.Root, new MatchTargetWeightMask(Vector3.one, 1f), Mathf.Max(window.x, n + 0.01f), window.y);
                matched = true;
            }
            float w = matched ? SeatMath.WindowProgress(n, window.y, endN) : SeatMath.WindowProgress(n, window.x, window.y);
            if (w > last)
            {
                if (!logged)
                {
                    logged = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    Debug.Log($"[Seat] {state}: {(matched ? "after MatchTarget" : "before converging")} {Vector3.Distance(transform.position, pos):0.000} m / {Quaternion.Angle(transform.rotation, rot):0.0} deg from the target.", this);
#endif
                }
                float k = SeatMath.ConvergeFactor(last, w);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, pos, k), Quaternion.Slerp(transform.rotation, rot, k));
                if (w >= 1f) applyRoot = false;   // arrived: the rest of the clip must not move her off it
                last = w;
            }
            if (SeatTiming.ReachedOrTransitioningOut(entered, inTransition, curHash, nextHash, hash, n, endN, forward)) break;
        }
        if (anim != null && anim.isMatchingTarget) anim.InterruptMatchTarget(false);
        motor.PoseMotion = null;
        transform.SetPositionAndRotation(pos, rot);
    }

    void ApplyPoseMotion(Vector3 delta, Quaternion turn)
    {
        if (!applyRoot) return;
        transform.position += delta;
        transform.rotation = Quaternion.Euler(0f, turn.eulerAngles.y, 0f) * transform.rotation;
    }

    bool CanPlay(string state)
    {
        var anim = motor.animator;
        return anim != null && anim.runtimeAnimatorController != null && anim.isActiveAndEnabled && anim.HasState(0, Hash(anim, state));
    }

    static int Hash(Animator anim, string state) => Animator.StringToHash(anim.GetLayerName(0) + "." + state);

    static bool TryInfo(Animator anim, int hash, out AnimatorStateInfo info)
    {
        info = anim.GetCurrentAnimatorStateInfo(0);
        if (!anim.IsInTransition(0)) return info.fullPathHash == hash;
        info = anim.GetNextAnimatorStateInfo(0);
        return info.fullPathHash == hash;
    }

    bool InState(string state)
    {
        var anim = motor.animator;
        return CanPlay(state) && !anim.IsInTransition(0) && anim.GetCurrentAnimatorStateInfo(0).fullPathHash == Hash(anim, state);
    }

    bool IsLeavingToLocomotion(Animator anim)
    {
        if (anim == null || anim.runtimeAnimatorController == null) return false;
        int idle = Hash(anim, idleState);
        int walk = Hash(anim, "StartWalk");
        if (anim.IsInTransition(0))
        {
            int next = anim.GetNextAnimatorStateInfo(0).fullPathHash;
            return next == idle || next == walk;
        }
        int cur = anim.GetCurrentAnimatorStateInfo(0).fullPathHash;
        return cur == idle || cur == walk;
    }

    void FadeTo(string state, float seconds)
    {
        if (!CanPlay(state)) return;
        var anim = motor.animator;
        int hash = Hash(anim, state);
        if (!anim.IsInTransition(0) && anim.GetCurrentAnimatorStateInfo(0).fullPathHash == hash) return;
        if (anim.IsInTransition(0) && anim.GetNextAnimatorStateInfo(0).fullPathHash == hash) return;
        anim.CrossFadeInFixedTime(hash, seconds, 0);
    }

    bool HipsError(out float error)
    {
        error = 0f;
        var anim = motor.animator;
        var hips = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
        if (hips == null) return false;
        error = Flat(hips.position - seat.seatPoint.position);
        return true;
    }

    void SetGaze(bool lie, bool sky)
    {
        if (gaze == null) return;
        gaze.Lying = lie;
        gaze.LookAtSky = sky;
    }

    // ------------------------------------------------------------------ NavMesh

    NavMeshQueryFilter Filter => new NavMeshQueryFilter
    {
        agentTypeID = motor.Agent != null ? motor.Agent.agentTypeID : 0,
        areaMask = motor.Agent != null ? motor.Agent.areaMask : NavMesh.AllAreas,
    };

    bool Sample(Vector3 p, float radius, out Vector3 hit)
    {
        bool ok = NavMesh.SamplePosition(p, out var h, radius, Filter);
        hit = ok ? h.position : p;
        return ok;
    }

    static float Flat(Vector3 v)
    {
        v.y = 0f;
        return v.magnitude;
    }
}
