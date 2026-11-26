using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace FarmSide.Menu
{
    static partial class MenuSceneBuilder
    {
        /// <summary>
        /// S6: the right-hand wave for Menu Kuri (M01 / M04 / M14). The animation already exists (X Bot@Waving.fbx, the right hand);
        /// this only adds a "Wave" state to Generated/MenuKuriIdle.controller (the presenter cross-fades into it and back to
        /// Standing). Idempotent: a controller that already has a Wave state with a motion is left alone. Undo-able. No scene change:
        /// the Menu scene's Animator already references this controller asset. Without the state the lines play without the wave.
        /// </summary>
        [MenuItem("FarmSide/Tools/Build/Menu/Add Wave To Menu Kuri Controller (fill missing)", false, 1042)]
        static void AddWaveToMenuController()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string path = GeneratedAssets + "/MenuKuriIdle.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                Debug.LogWarning($"[Menu] {path} does not exist yet. Run FarmSide > Tools > Build > Menu Scene first (it adds the Wave state itself).");
                return;
            }
            Undo.RecordObject(controller, "Add Wave To Menu Kuri Controller");
            Debug.Log(EnsureWaveState(controller)
                ? "[Menu] Added the Wave state to MenuKuriIdle.controller. Save the project."
                : "[Menu] MenuKuriIdle.controller already has a usable Wave state, or Waving.fbx could not be prepared (see warnings); nothing changed.");
        }

        static bool EnsureWaveState(AnimatorController controller)
        {
            var machine = controller.layers[0].stateMachine;
            var existing = machine.states.FirstOrDefault(entry => entry.state.name == "Wave").state;
            if (existing != null && existing.motion != null) return false;

            var clip = ImportMenuIdle("X Bot@Waving.fbx", false);
            if (!UsableIdle(clip, false))
            {
                Debug.LogWarning("[Menu] X Bot@Waving.fbx did not import as a usable Humanoid clip; no Wave state was added.");
                return false;
            }
            var state = existing != null ? existing : machine.AddState("Wave");
            state.motion = clip;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return true;
        }
    }
}
