using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// Patch J: FarmSide/Tools/Build/Story/Apply Lead Distance Default — old serialized NPCMotor instances (prefabs and the open
    /// scenes) do not get the default of the new field NPCMotor.tuning.leadWaitDistance (they hold 0). Sets 5.0 on those only.
    /// Idempotent (a second run changes nothing), Undo-able for scene objects, touches no other field.
    /// </summary>
    public static class LeadDistanceMenu
    {
        const string Command = "FarmSide/Tools/Build/Story/Apply Lead Distance Default";
        public const float Default = 5f;

        [MenuItem(Command, false, 1111)]
        static void Apply()
        {
            int changed = 0, seen = 0;
            // Prefab assets: edit the serialized property so only leadWaitDistance is written.
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                bool dirty = false;
                try
                {
                    foreach (var motor in root.GetComponentsInChildren<NPCMotor>(true))
                    {
                        seen++;
                        if (Fix(motor, false)) { dirty = true; changed++; }
                    }
                    if (dirty) PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            // Open scenes (Undo-able).
            foreach (var motor in Object.FindObjectsByType<NPCMotor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (EditorUtility.IsPersistent(motor)) continue;
                seen++;
                if (Fix(motor, true))
                {
                    changed++;
                    EditorSceneManager.MarkSceneDirty(motor.gameObject.scene);
                }
            }
            Debug.Log($"[Story] Apply Lead Distance Default: {changed} of {seen} NPCMotor instance(s) set to {Default:0.0} m (the rest already had a value).");
        }

        static bool Fix(NPCMotor motor, bool undo)
        {
            var so = new SerializedObject(motor);
            var prop = so.FindProperty("tuning.leadWaitDistance");
            if (prop == null || prop.floatValue != 0f) return false;   // only the uninitialised (0) ones
            if (undo) Undo.RecordObject(motor, "Apply Lead Distance Default");
            prop.floatValue = Default;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (undo) EditorUtility.SetDirty(motor);
            return true;
        }
    }
}
