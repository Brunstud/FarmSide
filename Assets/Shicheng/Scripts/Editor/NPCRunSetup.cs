using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// P0: adds running to NPC_Locomotion.controller (root motion, no In Place clip).
///   Parameters: IsRunning (bool), RunSpeed (float, default 1) — read by NPCMotor.SetGait / runSpeed.
///   State Run: the first Humanoid clip under Assets/Shicheng/Animations whose file name contains "Run",
///   looping, root XZ kept as root motion, playback rate = RunSpeed.
///   Transitions (checked before the existing ones of each state):
///     Idle / StartWalk / Walk / StopWalk(Mirror) / TurnLeft / TurnRight --IsMoving &amp;&amp; IsRunning--> Run
///     Run --IsMoving &amp;&amp; !IsRunning--> Walk,  Run --!IsMoving--> StopWalk
/// Idempotent (Run's transitions are rebuilt each time) and undoable (one Undo step; the clip import settings
/// are an asset reimport and are not undone). Without a Run clip only the parameters are added.
/// Build Locomotion Animator calls <see cref="Apply"/> too, so a rebuild keeps running.
/// </summary>
public static class NPCRunSetup
{
    const string MenuPath = "FarmSide/Tools/Build/NPC/Add Run To Locomotion Animator";
    const string AnimFolder = "Assets/Shicheng/Animations";
    internal const string RunState = "Run";
    internal const string IsRunning = "IsRunning";
    internal const string RunSpeed = "RunSpeed";
    const string IsMoving = "IsMoving";

    [MenuItem(MenuPath, true)]
    static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(MenuPath, false, 1021)]
    static void AddRunMenu()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(NPCSetup.ControllerPath);
        if (controller == null)
        {
            EditorUtility.DisplayDialog("NPC", $"{NPCSetup.ControllerPath} not found. Run Build Locomotion Animator first.", "OK");
            return;
        }
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Add Run To Locomotion Animator");
        string report = Apply(controller, true);
        Undo.CollapseUndoOperations(group);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[NPCSetup] " + report, controller);
        EditorUtility.DisplayDialog("Add Run To Locomotion Animator", report, "OK");
    }

    /// <summary>Find "*Run*" model files in the animation folder (sorted, so the choice is stable).</summary>
    internal static List<string> FindRunModels() => AssetDatabase.FindAssets("t:Model", new[] { AnimFolder })
        .Select(AssetDatabase.GUIDToAssetPath)
        .Where(path => Path.GetFileNameWithoutExtension(path).IndexOf("Run", StringComparison.OrdinalIgnoreCase) >= 0)
        .Where(path => AssetImporter.GetAtPath(path) is ModelImporter)
        .Distinct()
        .OrderBy(path => path, StringComparer.Ordinal)
        .ToList();

    /// <summary>Add parameters, the Run state and its transitions. Returns a one-paragraph report.</summary>
    internal static string Apply(AnimatorController controller, bool undo)
    {
        if (controller == null || controller.layers.Length == 0) return "Run: no controller / base layer.";
        var report = new List<string>();
        if (undo) Undo.RegisterCompleteObjectUndo(controller, "Add Run Parameters");

        if (AddParameter(controller, new AnimatorControllerParameter { name = IsRunning, type = AnimatorControllerParameterType.Bool }))
            report.Add($"added parameter {IsRunning}");
        if (AddParameter(controller, new AnimatorControllerParameter { name = RunSpeed, type = AnimatorControllerParameterType.Float, defaultFloat = 1f }))
            report.Add($"added parameter {RunSpeed}");

        var candidates = FindRunModels();
        AnimationClip clip = null;
        string clipPath = null;
        foreach (var path in candidates)
        {
            // Same import pipeline as the walk clips: Humanoid, looping, rotation / height baked, XZ = root motion.
            if (!NPCSetup.ConfigureClip(path, true, false)) continue;
            var c = NPCSetup.LoadClip(path);
            if (c == null || !c.isHumanMotion) { report.Add($"skipped {Path.GetFileName(path)} (not a Humanoid clip)"); continue; }
            clip = c;
            clipPath = path;
            break;
        }

        if (clip == null)
        {
            report.Add(candidates.Count == 0
                ? $"no clip with \"Run\" in its name under {AnimFolder}: parameters only; she walks when asked to run"
                : "no usable Humanoid Run clip: parameters only");
            return "Run: " + string.Join("; ", report) + ".";
        }

        var sm = controller.layers[0].stateMachine;
        if (undo) Undo.RegisterCompleteObjectUndo(sm, "Add Run State");
        AnimatorState State(string name) => sm.states.Select(s => s.state).FirstOrDefault(s => s.name == name);

        var run = State(RunState);
        if (run == null)
        {
            run = sm.AddState(RunState, new Vector3(1050f, 0f));
            report.Add("added state Run");
        }
        if (undo) Undo.RegisterCompleteObjectUndo(run, "Configure Run State");
        run.motion = clip;
        run.speedParameterActive = true;
        run.speedParameter = RunSpeed;
        run.writeDefaultValues = State("Walk")?.writeDefaultValues ?? run.writeDefaultValues;

        // Idempotent: drop every transition into or out of Run, then rebuild them.
        foreach (var s in sm.states.Select(x => x.state))
        {
            var stale = s == run ? s.transitions.ToArray() : s.transitions.Where(t => t.destinationState == run).ToArray();
            if (stale.Length == 0) continue;
            if (undo) Undo.RegisterCompleteObjectUndo(s, "Rebuild Run Transitions");
            foreach (var t in stale) s.RemoveTransition(t);
        }

        int into = 0;
        foreach (var (name, duration) in new[]
                 {
                     ("Idle", 0.25f), ("StartWalk", 0.25f), ("Walk", 0.3f), ("StopWalk", 0.25f), ("StopWalkMirror", 0.25f),
                     ("TurnLeft", 0.2f), ("TurnRight", 0.2f),
                 })
        {
            var from = State(name);
            if (from == null) continue;
            if (undo) Undo.RegisterCompleteObjectUndo(from, "Add Run Transition");
            var t = NPCSetup.Link(from, run, duration, null, true);
            t.AddCondition(AnimatorConditionMode.If, 0f, IsRunning);
            // Checked first: otherwise Idle -> StartWalk (IsMoving) would always win.
            from.transitions = new[] { t }.Concat(from.transitions.Where(x => x != t)).ToArray();
            into++;
        }

        int outOf = 0;
        var walk = State("Walk");
        if (walk != null)
        {
            NPCSetup.Link(run, walk, 0.3f, null, true).AddCondition(AnimatorConditionMode.IfNot, 0f, IsRunning);
            outOf++;
        }
        var stop = State("StopWalk") ?? State("Idle");
        if (stop != null)
        {
            NPCSetup.Link(run, stop, 0.3f, null, false);
            outOf++;
        }

        float speed = NPCSetup.HorizontalSpeed(clip);
        report.Add($"Run = {Path.GetFileName(clipPath)} ({speed:0.00} m/s at RunSpeed 1); {into} transition(s) in, {outOf} out");
        if (candidates.Count > 1) report.Add("other candidates: " + string.Join(", ", candidates.Where(p => p != clipPath).Select(Path.GetFileName)));
        return "Run: " + string.Join("; ", report) + ".";
    }

    static bool AddParameter(AnimatorController controller, AnimatorControllerParameter parameter)
    {
        var existing = controller.parameters.FirstOrDefault(p => p.name == parameter.name);
        if (existing != null)
        {
            if (existing.type != parameter.type)
                Debug.LogWarning($"[NPCSetup] Parameter '{parameter.name}' exists with type {existing.type}; expected {parameter.type}. Left unchanged.");
            return false;
        }
        controller.AddParameter(parameter);
        return true;
    }
}
