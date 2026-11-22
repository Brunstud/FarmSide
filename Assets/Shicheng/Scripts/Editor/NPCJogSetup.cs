using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// D3-B: adds jogging to NPC_Locomotion.controller (root motion, no In Place clip), the same way as NPCRunSetup.
///   Parameters: IsJogging (bool), JogSpeed (float, default 1) — read by NPCMotor (gait Jog, chase tiers 1-3).
///   State Jog: a Humanoid clip under Assets/Shicheng/Animations whose file name contains "Jog" ("Jog Forward" first),
///   looping, root XZ kept as root motion, playback rate = JogSpeed. A clip without root motion (In Place) is skipped.
///   Transitions (checked before the existing ones of each state):
///     Idle / StartWalk / Walk / StopWalk(Mirror) / TurnLeft / TurnRight / Run --IsMoving &amp;&amp; IsJogging--> Jog
///     Jog --IsMoving &amp;&amp; IsRunning--> Run,  Jog --IsMoving &amp;&amp; !IsJogging--> Walk,  Jog --!IsMoving--> StopWalk
/// Idempotent (Jog's transitions are rebuilt each time) and undoable (one Undo step; the clip import settings are an
/// asset reimport and are not undone). Without a usable clip only the parameters are added (NPCMotor then plays Run at
/// the jog rate). Build Locomotion Animator calls <see cref="Apply"/> too, so a rebuild keeps jogging.
/// </summary>
public static class NPCJogSetup
{
    const string MenuPath = "FarmSide/Tools/Build/NPC/Add Jog To Locomotion Animator";
    const string AnimFolder = "Assets/Shicheng/Animations";
    internal const string JogState = "Jog";
    internal const string IsJogging = "IsJogging";
    internal const string JogSpeed = "JogSpeed";
    /// <summary>Below this root speed (m/s) the clip is treated as In Place and skipped.</summary>
    const float MinRootSpeed = 0.5f;

    [MenuItem(MenuPath, true)]
    static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(MenuPath, false, 1021)]
    static void AddJogMenu()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(NPCSetup.ControllerPath);
        if (controller == null)
        {
            EditorUtility.DisplayDialog("NPC", $"{NPCSetup.ControllerPath} not found. Run Build Locomotion Animator first.", "OK");
            return;
        }
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Add Jog To Locomotion Animator");
        string report = Apply(controller, true);
        Undo.CollapseUndoOperations(group);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[NPCSetup] " + report, controller);
        EditorUtility.DisplayDialog("Add Jog To Locomotion Animator", report, "OK");
    }

    /// <summary>"*Jog*" model files in the animation folder: "Jog Forward" first, then by name (stable choice).</summary>
    internal static List<string> FindJogModels() => AssetDatabase.FindAssets("t:Model", new[] { AnimFolder })
        .Select(AssetDatabase.GUIDToAssetPath)
        .Where(path => Path.GetFileNameWithoutExtension(path).IndexOf("Jog", StringComparison.OrdinalIgnoreCase) >= 0)
        .Where(path => AssetImporter.GetAtPath(path) is ModelImporter)
        .Distinct()
        .OrderBy(path => Path.GetFileNameWithoutExtension(path).IndexOf("Jog Forward", StringComparison.OrdinalIgnoreCase) >= 0 ? 0 : 1)
        .ThenBy(path => path, StringComparer.Ordinal)
        .ToList();

    /// <summary>Add parameters, the Jog state and its transitions. Returns a one-paragraph report.</summary>
    internal static string Apply(AnimatorController controller, bool undo)
    {
        if (controller == null || controller.layers.Length == 0) return "Jog: no controller / base layer.";
        var report = new List<string>();
        if (undo) Undo.RegisterCompleteObjectUndo(controller, "Add Jog Parameters");

        if (AddParameter(controller, new AnimatorControllerParameter { name = IsJogging, type = AnimatorControllerParameterType.Bool }))
            report.Add($"added parameter {IsJogging}");
        if (AddParameter(controller, new AnimatorControllerParameter { name = JogSpeed, type = AnimatorControllerParameterType.Float, defaultFloat = 1f }))
            report.Add($"added parameter {JogSpeed}");

        var candidates = FindJogModels();
        AnimationClip clip = null;
        string clipPath = null;
        foreach (var path in candidates)
        {
            // Same import pipeline as the walk / run clips: Humanoid, looping, rotation / height baked, XZ = root motion.
            if (!NPCSetup.ConfigureClip(path, true, false)) continue;
            var c = NPCSetup.LoadClip(path);
            if (c == null || !c.isHumanMotion) { report.Add($"skipped {Path.GetFileName(path)} (not a Humanoid clip)"); continue; }
            if (NPCSetup.HorizontalSpeed(c) < MinRootSpeed)
            {
                report.Add($"skipped {Path.GetFileName(path)} (no root motion: In Place?)");
                continue;
            }
            clip = c;
            clipPath = path;
            break;
        }

        if (clip == null)
        {
            report.Add(candidates.Count == 0
                ? $"no clip with \"Jog\" in its name under {AnimFolder}: parameters only; Jog plays Run at the jog rate"
                : "no usable Humanoid Jog clip with root motion: parameters only; Jog plays Run at the jog rate");
            report.Add("import Mixamo \"Jog Forward\" (In Place unticked) and run this menu again");
            return "Jog: " + string.Join("; ", report) + ".";
        }

        var sm = controller.layers[0].stateMachine;
        if (undo) Undo.RegisterCompleteObjectUndo(sm, "Add Jog State");
        AnimatorState State(string name) => sm.states.Select(s => s.state).FirstOrDefault(s => s.name == name);

        var jog = State(JogState);
        if (jog == null)
        {
            jog = sm.AddState(JogState, new Vector3(1050f, 120f));
            report.Add("added state Jog");
        }
        if (undo) Undo.RegisterCompleteObjectUndo(jog, "Configure Jog State");
        jog.motion = clip;
        jog.speedParameterActive = true;
        jog.speedParameter = JogSpeed;
        jog.writeDefaultValues = State("Walk")?.writeDefaultValues ?? jog.writeDefaultValues;

        // Idempotent: drop every transition into or out of Jog, then rebuild them.
        foreach (var s in sm.states.Select(x => x.state))
        {
            var stale = s == jog ? s.transitions.ToArray() : s.transitions.Where(t => t.destinationState == jog).ToArray();
            if (stale.Length == 0) continue;
            if (undo) Undo.RegisterCompleteObjectUndo(s, "Rebuild Jog Transitions");
            foreach (var t in stale) s.RemoveTransition(t);
        }

        int into = 0;
        foreach (var (name, duration) in new[]
                 {
                     ("Idle", 0.25f), ("StartWalk", 0.25f), ("Walk", 0.3f), ("StopWalk", 0.25f), ("StopWalkMirror", 0.25f),
                     ("TurnLeft", 0.2f), ("TurnRight", 0.2f), (NPCRunSetup.RunState, 0.3f),
                 })
        {
            var from = State(name);
            if (from == null) continue;
            if (undo) Undo.RegisterCompleteObjectUndo(from, "Add Jog Transition");
            var t = NPCSetup.Link(from, jog, duration, null, true);
            t.AddCondition(AnimatorConditionMode.If, 0f, IsJogging);
            // Checked first: otherwise Idle -> StartWalk (IsMoving) would always win.
            from.transitions = new[] { t }.Concat(from.transitions.Where(x => x != t)).ToArray();
            into++;
        }

        int outOf = 0;
        var run = State(NPCRunSetup.RunState);
        if (run != null)
        {
            NPCSetup.Link(jog, run, 0.3f, null, true).AddCondition(AnimatorConditionMode.If, 0f, NPCRunSetup.IsRunning);
            outOf++;
        }
        var walk = State("Walk");
        if (walk != null)
        {
            var t = NPCSetup.Link(jog, walk, 0.3f, null, true);
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, IsJogging);
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, NPCRunSetup.IsRunning);
            outOf++;
        }
        var stop = State("StopWalk") ?? State("Idle");
        if (stop != null)
        {
            NPCSetup.Link(jog, stop, 0.3f, null, false);
            outOf++;
        }

        float speed = NPCSetup.HorizontalSpeed(clip);
        report.Add($"Jog = {Path.GetFileName(clipPath)} ({speed:0.00} m/s at JogSpeed 1; set NpcStatsConfig > Chase > jogClipSpeed to it); " +
                   $"{into} transition(s) in, {outOf} out");
        if (candidates.Count > 1) report.Add("other candidates: " + string.Join(", ", candidates.Where(p => p != clipPath).Select(Path.GetFileName)));
        return "Jog: " + string.Join("; ", report) + ".";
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
