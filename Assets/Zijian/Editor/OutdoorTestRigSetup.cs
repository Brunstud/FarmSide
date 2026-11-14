using System;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class OutdoorTestRigSetup
{
    const string Outdoor="Assets/Zijian/Scenes/Zijian_Outdoor.unity";
    [MenuItem("FarmSide/Outdoor/Add Test XR Origin If Missing")]
    public static void AddIfMissing()
    {
        var scene=SceneManager.GetSceneByPath(Outdoor);
        if(!scene.isLoaded)scene=EditorSceneManager.OpenScene(Outdoor,OpenSceneMode.Additive);
        if(scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<XROrigin>(true)).Any())
        { Debug.Log("Outdoor XR Origin already exists; preserving it unchanged.");return; }
        var main=SceneManager.GetSceneByPath("Assets/Scenes/Main.unity");bool opened=!main.isLoaded;
        if(opened)main=EditorSceneManager.OpenScene("Assets/Scenes/Main.unity",OpenSceneMode.Additive);
        var source=main.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<XROrigin>(true)).Single();
        SceneManager.SetActiveScene(scene);
        var rig=UnityEngine.Object.Instantiate(source.gameObject);rig.name="XR Origin (Outdoor Test Rig)";
        SceneManager.MoveGameObjectToScene(rig,scene);
        rig.transform.SetPositionAndRotation(new Vector3(0,0,44),Quaternion.identity);
        rig.tag="EditorOnly"; // Retained in the scene/Editor Play Mode, excluded from player builds.
        Undo.RegisterCreatedObjectUndo(rig,"Restore outdoor test XR Origin");
        foreach(var t in rig.GetComponentsInChildren<Transform>(true))
            if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)!=0)throw new Exception("Missing rig script: "+t.name);
        var camera=rig.GetComponentInChildren<Camera>(true);
        if(camera==null || !camera.enabled)throw new Exception("Test rig needs an enabled camera.");
        if(!rig.GetComponentsInChildren<Collider>(true).Any(c=>c.CompareTag("Player")))throw new Exception("Configured Player head trigger was not copied.");
        // Ensure cloned rig components do not retain references to Main's scene objects.
        foreach(var component in rig.GetComponentsInChildren<Component>(true))
        {
            var serialized=new SerializedObject(component);var property=serialized.GetIterator();
            while(property.Next(true))if(property.propertyType==SerializedPropertyType.ObjectReference)
            {
                var obj=property.objectReferenceValue;
                var go=obj is GameObject g?g:obj is Component c?c.gameObject:null;
                if(go!=null && go.scene==main)throw new Exception("Test rig has external scene reference: "+component.name+"."+property.propertyPath);
            }
        }
        if(opened)EditorSceneManager.CloseScene(main,true);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        Debug.Log("OUTDOOR_TEST_RIG_OK: configured XR Origin, enabled camera, controllers and Player head trigger retained at (0,0,44).");
    }
}
