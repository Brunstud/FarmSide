using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.XR.CoreUtils;

public static class OutdoorCollisionAudit
{
    public static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
    public static void Run()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity",OpenSceneMode.Single);
        var lines=new List<string>();
        foreach(var root in scene.GetRootGameObjects())
        {
            lines.Add("ROOT "+root.name);
            foreach(var rig in root.GetComponentsInChildren<XROrigin>(true))
                lines.Add($"RIG {PathOf(rig.transform)} camera={rig.Camera?.name} controller={rig.GetComponent<CharacterController>()!=null} playerTriggers={rig.GetComponentsInChildren<Collider>(true).Count(c=>c.CompareTag("Player"))}");
            foreach(var r in root.GetComponentsInChildren<Renderer>(true))
                if(r.enabled&&!r.GetComponentsInParent<Collider>(true).Any(c=>c.enabled&&!c.isTrigger))lines.Add($"UNCOVERED {PathOf(r.transform)} size={r.bounds.size} centre={r.bounds.center}");
            lines.Add($"COLLIDERS {root.GetComponentsInChildren<Collider>(true).Length}");
        }
        Directory.CreateDirectory("Logs");File.WriteAllLines("Logs/CollisionBaseline.txt",lines);
        Debug.Log("COLLISION_AUDIT_WRITTEN: Logs/CollisionBaseline.txt");
    }
}
