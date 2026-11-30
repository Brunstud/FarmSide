using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// B2: adds the pose states to NPC_Locomotion.controller (same import pipeline as Walk / Run: Humanoid, rotation and height
/// baked, root XZ baked so a pose never slides).
///   Clips (found by name under Assets/Shicheng/Animations): "Sitting Idle" -> Sit (loop), "Laying Idle" -> Lie (loop),
///   "Stabbing" -> Stab (once), "Crying" -> Crying (loop).
///   V0.2 B04 (Kuri is left-handed; the clips are left-hand versions): "Reaching Out" -> ReachOut (once, HOLDS ITS LAST FRAME:
///   no exit time; it ends only when she walks: IsMoving -> Idle, or by script / NpcActor.EndHoldOut),
///   "Drinking" -> Drinking (once, exit time -> Idle, IsMoving -> Idle).
///   S5: "Waving" -> WaveLeft (once, the right-hand wave with the state's Mirror ticked: the farm's Kuri is left-handed; the
///   motion of a state named "Wave" is copied when there is one). Trigger WaveLeft, DSL "anim waveleft". Build = only adds it.
///   Triggers: Sit, Lie, Stab, Cry, Stand, ReachOut, Drink, WaveLeft. DSL: "anim reachout", "anim drink", "anim stab", "anim cry", "pose sit".
///   Any State --Sit--> Sit, --Lie--> Lie, --Stab--> Stab, --Cry--> Crying, --ReachOut--> ReachOut, --Drink--> Drinking
///   (no transition to self); Sit / Lie / Crying --Stand--> Idle; Stab --exit time--> Idle.
/// NpcActor drives Sit / Lie / Stand through "pose"; "anim stab" / "anim cry" fire Stab / Cry (P3 uses them).
///   N2: one-shot seat clips without triggers (NpcSeatController cross-fades into them; root motion kept for MatchTarget):
///   "Stand To Sit" -> StandToSit, "Sit To Stand" -> SitToStand, "Standing Up" -> LieUp and LieDown (speed -1 = played backwards,
///   no generated clip). They hold their last frame; IsMoving -> Idle is only a safety exit.
/// Idempotent (the pose transitions are rebuilt each time) and undoable in one step (clip reimports are not undone).
/// Build Locomotion Animator calls <see cref="Apply"/> too.
/// </summary>
public static class NPCPoseSetup
{
    const string MenuPath = "FarmSide/Tools/Build/NPC/Add Poses To Locomotion Animator";
    const string AnimFolder = "Assets/Shicheng/Animations";

    internal sealed class PoseDef
    {
        public string State, ClipName, Trigger;
        public bool Loop, ExitByStand;
        /// <summary>V0.2 B04: also leave to Idle as soon as she walks (IsMoving); without exit time a non-loop clip holds its last frame.</summary>
        public bool ExitOnMove, HoldLastFrame;
        /// <summary>S5: tick the state's Mirror box (a right-hand clip becomes the left-hand version).</summary>
        public bool Mirror;
        /// <summary>S5: take the motion of this state instead of the clip when the controller already has it.</summary>
        public string CopyState;
        public float EnterDuration;
    }

    internal static readonly PoseDef[] Poses =
    {
        new PoseDef { State = "Sit", ClipName = "Sitting Idle", Trigger = "Sit", Loop = true, ExitByStand = true, EnterDuration = 0.4f },
        new PoseDef { State = "Lie", ClipName = "Laying Idle", Trigger = "Lie", Loop = true, ExitByStand = true, EnterDuration = 0.5f },
        new PoseDef { State = "Stab", ClipName = "Stabbing", Trigger = "Stab", Loop = false, ExitByStand = false, EnterDuration = 0.1f },
        new PoseDef { State = "Crying", ClipName = "Crying", Trigger = "Cry", Loop = true, ExitByStand = true, EnterDuration = 0.3f },
        new PoseDef { State = "ReachOut", ClipName = "Reaching Out", Trigger = "ReachOut", Loop = false, ExitByStand = false, ExitOnMove = true, HoldLastFrame = true, EnterDuration = 0.25f },
        new PoseDef { State = "Drinking", ClipName = "Drinking", Trigger = "Drink", Loop = false, ExitByStand = false, ExitOnMove = true, EnterDuration = 0.25f },
        new PoseDef { State = "WaveLeft", ClipName = "Waving", Trigger = "WaveLeft", Loop = false, ExitByStand = false, ExitOnMove = true, EnterDuration = 0.25f, Mirror = true, CopyState = "Wave" },
    };

    internal const string StandTrigger = "Stand";

    /// <summary>N2: seat clips (state, clip, playback speed).</summary>
    internal static readonly (string State, string ClipName, float Speed)[] SeatClips =
    {
        ("StandToSit", "Stand To Sit", 1f),
        ("SitToStand", "Sit To Stand", 1f),
        ("LieDown", "Standing Up", -1f),
        ("LieUp", "Standing Up", 1f),
    };

    [MenuItem(MenuPath, true)]
    static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(MenuPath, false, 1022)]
    static void AddPosesMenu()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(NPCSetup.ControllerPath);
        if (controller == null)
        {
            EditorUtility.DisplayDialog("NPC", $"{NPCSetup.ControllerPath} not found. Run Build Locomotion Animator first.", "OK");
            return;
        }
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Add Poses To Locomotion Animator");
        string report = Apply(controller, true);
        Undo.CollapseUndoOperations(group);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[NPCSetup] " + report, controller);
        EditorUtility.DisplayDialog("Add Poses To Locomotion Animator", report, "OK");
    }

    /// <summary>Model file whose name contains the clip name ("X Bot@Sitting Idle.fbx").</summary>
    internal static string FindModel(string clipName) => AssetDatabase.FindAssets("t:Model", new[] { AnimFolder })
        .Select(AssetDatabase.GUIDToAssetPath)
        .Where(p => Path.GetFileNameWithoutExtension(p).IndexOf(clipName, StringComparison.OrdinalIgnoreCase) >= 0)
        .Where(p => AssetImporter.GetAtPath(p) is ModelImporter)
        .OrderBy(p => p, StringComparer.Ordinal)
        .FirstOrDefault();

    internal static string Apply(AnimatorController controller, bool undo)
    {
        if (controller == null || controller.layers.Length == 0) return "Poses: no controller / base layer.";
        var report = new List<string>();
        if (undo) Undo.RegisterCompleteObjectUndo(controller, "Add Pose Parameters");
        foreach (var name in Poses.Select(p => p.Trigger).Append(StandTrigger))
            if (AddTrigger(controller, name)) report.Add("trigger " + name);

        var sm = controller.layers[0].stateMachine;
        if (undo) Undo.RegisterCompleteObjectUndo(sm, "Add Pose States");
        AnimatorState State(string n) => sm.states.Select(s => s.state).FirstOrDefault(s => s.name == n);
        var idle = State("Idle");
        if (idle == null) return "Poses: no Idle state (run Build Locomotion Animator first).";
        var startWalk = State("StartWalk");
        ResolveGetOffTiming(out float getOffExitTime, out float getOffBlend);

        int added = 0, missing = 0;
        float y = 260f;
        foreach (var def in Poses)
        {
            string path = FindModel(def.ClipName);
            AnimationClip clip = null;
            if (path != null && NPCSetup.ConfigureClip(path, def.Loop, true))
            {
                clip = NPCSetup.LoadClip(path);
                if (clip != null && !clip.isHumanMotion) { report.Add($"{Path.GetFileName(path)} is not Humanoid"); clip = null; }
            }
            if (clip == null)
            {
                missing++;
                report.Add($"no clip \"{def.ClipName}\" (state {def.State} skipped)");
                continue;
            }

            var state = State(def.State);
            if (state == null)
            {
                state = sm.AddState(def.State, new Vector3(1050f, y));
                added++;
            }
            y += 70f;
            if (undo) Undo.RegisterCompleteObjectUndo(state, "Configure Pose State");
            var copied = def.CopyState != null ? State(def.CopyState) : null;
            state.motion = copied != null && copied.motion != null ? copied.motion : clip;
            if (def.Mirror) state.mirror = true;
            state.writeDefaultValues = idle.writeDefaultValues;

            // Idempotent: drop Any State transitions into this state and the state's own transitions, then rebuild.
            foreach (var t in sm.anyStateTransitions.Where(t => t.destinationState == state).ToArray()) sm.RemoveAnyStateTransition(t);
            foreach (var t in state.transitions.ToArray()) state.RemoveTransition(t);

            var enter = sm.AddAnyStateTransition(state);
            enter.hasExitTime = false;
            enter.hasFixedDuration = true;
            enter.duration = def.EnterDuration;
            enter.canTransitionToSelf = false;
            enter.interruptionSource = TransitionInterruptionSource.None;
            enter.AddCondition(AnimatorConditionMode.If, 0f, def.Trigger);

            if (def.ExitByStand)
            {
                var exit = NPCSetup.Link(state, idle, 0.45f, null, null);
                exit.AddCondition(AnimatorConditionMode.If, 0f, StandTrigger);
            }
            else if (!def.HoldLastFrame)
            {
                NPCSetup.Link(state, idle, 0.2f, 0.92f, null);
            }
            if (def.ExitOnMove) NPCSetup.Link(state, idle, 0.2f, null, true);   // she starts walking: arm down, Idle hands over to the walk
            report.Add($"{def.State} = {Path.GetFileName(path)}");
        }

        foreach (var (stateName, clipName, speed) in SeatClips)   // N2
        {
            string path = FindModel(clipName);
            // Rotation and height baked like every clip, XZ NOT baked: the root has to travel onto the seat.
            AnimationClip clip = path != null && NPCSetup.ConfigureClip(path, false, false) ? NPCSetup.LoadClip(path) : null;
            if (clip == null || !clip.isHumanMotion)
            {
                missing++;
                report.Add($"no humanoid clip \"{clipName}\" (state {stateName} skipped)");
                continue;
            }
            var state = State(stateName);
            if (state == null)
            {
                state = sm.AddState(stateName, new Vector3(1300f, y));
                added++;
            }
            y += 70f;
            if (undo) Undo.RegisterCompleteObjectUndo(state, "Configure Seat State");
            state.motion = clip;
            state.speed = speed;
            state.writeDefaultValues = idle.writeDefaultValues;
            foreach (var t in sm.anyStateTransitions.Where(t => t.destinationState == state).ToArray()) sm.RemoveAnyStateTransition(t);
            foreach (var t in state.transitions.ToArray()) state.RemoveTransition(t);

            if (stateName == "SitToStand")
            {
                if (startWalk != null) NPCSetup.Link(state, startWalk, getOffBlend, getOffExitTime, true);
                NPCSetup.Link(state, idle, getOffBlend, getOffExitTime, null);
                NPCSetup.Link(state, idle, getOffBlend, null, true);
                report.Add($"{stateName} = {Path.GetFileName(path)} (exit {getOffExitTime:0.##}, blend {getOffBlend:0.##} s)");
            }
            else if (stateName == "StandToSit")
            {
                NPCSetup.Link(state, idle, 0.2f, null, true);
                var sitState = State("Sit");
                if (sitState != null) NPCSetup.Link(state, sitState, 0.25f, 0.92f, null);
                report.Add($"{stateName} = {Path.GetFileName(path)}");
            }
            else
            {
                NPCSetup.Link(state, idle, getOffBlend, null, true);
                report.Add($"{stateName} = {Path.GetFileName(path)}{(speed < 0f ? " (backwards)" : "")}");
            }
        }
        return $"Poses: {string.Join("; ", report)}" + (added > 0 ? $" ({added} new state(s))" : "") + (missing > 0 ? $"; {missing} clip(s) missing" : "") + ".";
    }

    static void ResolveGetOffTiming(out float exitTime, out float blend)
    {
        var seat = UnityEngine.Object.FindAnyObjectByType<NpcSeatController>();
        if (seat == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Shicheng/Prefabs/NPC.prefab");
            if (prefab != null) seat = prefab.GetComponentInChildren<NpcSeatController>(true);
        }
        exitTime = FarmSide.Story.SeatTiming.ClampGetOffExitTime(seat != null ? seat.getOffExitTime : FarmSide.Story.SeatTiming.DefaultGetOffExitTime);
        blend = FarmSide.Story.SeatTiming.ClampGetOffBlend(seat != null ? seat.getOffBlend : FarmSide.Story.SeatTiming.DefaultGetOffBlend);
    }

    static bool AddTrigger(AnimatorController controller, string name)
    {
        var existing = controller.parameters.FirstOrDefault(p => p.name == name);
        if (existing != null)
        {
            if (existing.type != AnimatorControllerParameterType.Trigger)
                Debug.LogWarning($"[NPCSetup] Parameter '{name}' exists with type {existing.type}; expected Trigger. Left unchanged.");
            return false;
        }
        controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
        return true;
    }
}
