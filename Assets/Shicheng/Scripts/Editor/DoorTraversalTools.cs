using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class DoorTraversalTools
{
    const string Menu = "FarmSide/Tools/NPC/Door Traversal/";
    public const string Npc = "Assets/Shicheng/Scenes/Shicheng_NPC.unity";
    public const string Indoor = "Assets/Yunfan/Scenes/Yunfan_Indoor.unity";
    public const string Outdoor = "Assets/Zijian/Scenes/Zijian_Outdoor.unity";
    const string DrawKey = "FarmSide.DoorTraversal.Draw";
    static readonly (string door,string group,string a,string b,Vector3 center,float yaw,float aDepth,float bDepth)[] layout =
    {
        ("FrontDoor","Exterior","frontdoor_approach_in","frontdoor_approach_out",new Vector3(0,0,-5.9f),0,1.52f,2.08f),
        ("BedroomDoor","Bedroom","bedroom_approach_in","bedroom_approach_out",new Vector3(-1.8f,0,3),-90,1.48f,1.48f),
        ("StudyDoor","Study","study_approach_in","study_approach_out",new Vector3(2.6f,0,5.2f),90,1.48f,1.48f),
        ("CellarHatch","Cellar","cellar_approach_top","cellar_approach_bottom",new Vector3(2,-1.4f,2.25f),0,2.94f,3.0f)
    };

    static Scene Target()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var s = SceneManager.GetSceneByPath(Npc);
        if (!s.isLoaded) throw new InvalidOperationException("请先 additive 打开 Shicheng_NPC");
        return s;
    }

    static Transform Child(string name, Scene scene, Transform parent, out bool created)
    {
        var t = parent ? parent.Find(name) : scene.GetRootGameObjects().FirstOrDefault(o => o.name == name)?.transform;
        created = !t;
        if (t) return t;
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Generate Door Traversal Points");
        if (parent) Undo.SetTransformParent(go.transform, parent, "Door point parent");
        return go.transform;
    }

    [MenuItem(Menu + "Generate Door Traversal Points")]
    public static void Generate()
    {
        var scene = Target();
        var previous = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        try
        {
            var root = Child("DoorTraversalPoints", scene, null, out _);
            foreach (var row in layout)
            {
                var group = Child(row.door, scene, root, out bool created);
                if (created) group.SetPositionAndRotation(row.center, Quaternion.Euler(0,row.yaw,0));
                var p = group.GetComponent<DoorTraversalPortal>();
                if (!p)
                {
                    p = Undo.AddComponent<DoorTraversalPortal>(group.gameObject);
                    p.sensorPath = "Indoor_Root/House/" + row.group + "/" + row.door;
                    if (row.door == "FrontDoor") p.link = scene.GetRootGameObjects().FirstOrDefault(o=>o.name=="DoorLink")?.GetComponent<NavMeshLink>();
                    if (row.door == "CellarHatch")
                    {
                        p.rampHalfRun=2.35f; p.rampHalfRise=1.4f; p.halfWidth=0.5f; p.swingDepth=2.35f;
                    }
                }
                Transform CreatePoint(string id, float depth)
                {
                    var t = Child(id, scene, group, out bool fresh);
                    if (fresh) t.SetPositionAndRotation(p.Centerline(depth), Quaternion.LookRotation(-Mathf.Sign(depth)*p.Normal));
                    return t;
                }
                var a = CreatePoint(row.a,row.aDepth);
                var b = CreatePoint(row.b,-row.bDepth);
                if (p.sideA != a || p.sideB != b)
                {
                    Undo.RecordObject(p,"Bind points");
                    p.sideA=a; p.sideB=b; p.confirmed=false;
                    EditorUtility.SetDirty(p);
                }
            }
        }
        finally { SceneManager.SetActiveScene(previous); }
    }

    static IEnumerable<DoorTraversalPortal> Pairs() => Target().GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<DoorTraversalPortal>(true));

    [MenuItem(Menu + "Auto Place Door Traversal Points")]
    public static void AutoPlace()
    {
        Physics.SyncTransforms();
        foreach (var p in Pairs())
        {
            if (p.confirmed || !p.sideA || !p.sideB) continue;
            // Snap the current proposal locally. Never replace a hand-edited XZ or facing with the factory coordinates.
            foreach (var point in new[] {p.sideA,p.sideB})
                if (Sample(point.position, out var hit) && Mathf.Abs(hit.position.y-point.position.y)>0.001f)
                {
                    Undo.RecordObject(point,"Snap feet to NavMesh");
                    point.position = new Vector3(point.position.x,hit.position.y,point.position.z);
                }
            // Only expand the search for untouched factory proposals, and only along the centreline.
            // Every candidate must be on this floor, outside the sweep; the pair then receives the full validation.
            var row=layout.First(x=>x.door==p.name);
            foreach(var point in new[]{p.sideA,p.sideB})
            {
                float depth=point==p.sideA ? row.aDepth : -row.bDepth;
                if (Vector3.Distance(point.position,p.Centerline(depth))>0.02f || Sample(point.position,out _)) continue;
                for(int k=1;k<=8;k++)
                {
                    var candidate=p.Centerline(depth+Mathf.Sign(depth)*0.12f*k);
                    if (!Sample(candidate,out var hit)) continue;
                    Undo.RecordObject(point,"Find door landing");
                    point.position=hit.position;
                    break;
                }
            }
            Confirm(p);
        }
    }

    [MenuItem(Menu + "Confirm Selected Door Traversal Points")]
    public static void ConfirmSelected()
    {
        var s = Target();
        foreach (var p in Selection.transforms.Select(t=>t.GetComponentInParent<DoorTraversalPortal>()).Distinct())
            if (p && p.gameObject.scene == s) Confirm(p);
    }

    static void Confirm(DoorTraversalPortal p)
    {
        var problem = ValidatePair(p);
        Undo.RecordObject(p,"Confirm door traversal pair");
        p.confirmed = problem == null;
        EditorUtility.SetDirty(p);
        Debug.Log($"[DoorPoints] {p.name} {(p.confirmed ? "Confirmed" : "NeedsManualPlacement " + problem)}",p);
    }

    static bool Sample(Vector3 position,out NavMeshHit hit) => NavMesh.SamplePosition(position,out hit,0.19f,
        new NavMeshQueryFilter { agentTypeID=0, areaMask=NavMesh.AllAreas }) &&
        Vector2.Distance(new Vector2(position.x,position.z),new Vector2(hit.position.x,hit.position.z))<0.08f;

    public static string ValidatePair(DoorTraversalPortal p)
    {
        Physics.SyncTransforms();
        if (!SceneManager.GetSceneByPath(Indoor).isLoaded || !GameObject.Find(p.sensorPath)?.GetComponent<NPCDoorSensor>())
            return "室内场景或门绑定缺失 " + p.sensorPath;
        if (p.name == "FrontDoor")
        {
            if (!SceneManager.GetSceneByPath(Outdoor).isLoaded || !p.link || !p.link.activated || !p.link.bidirectional)
                return "室外场景或双向 DoorLink 缺失";
            foreach (var end in new[] {p.link.startPoint,p.link.endPoint})
                if (!Sample(p.link.transform.TransformPoint(end),out _)) return "DoorLink 端点采样失败";
        }
        if (!p.sideA || !p.sideB) return "缺少点位";
        var motor = Target().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<NPCMotor>(true)).FirstOrDefault();
        if (!motor || !motor.TryGetComponent<CapsuleCollider>(out var body)) return "未找到栗子胶囊";
        var clearance = new NpcBodyClearance();
        foreach (var point in new[] {p.sideA,p.sideB})
        {
            float d = p.Depth(point.position);
            int side = point == p.sideA ? 1 : -1;
            if (d*side < p.swingDepth + motor.TransitRadiusForEditor() || Mathf.Abs(p.Lateral(point.position)) > motor.tuning.doorLateralTolerance)
                return point.name + " 门侧、中心线或扫掠间距错误";
            if (Vector3.Angle(point.forward,-side*p.Normal)>motor.tuning.doorHeadingTolerance) return point.name+" 朝向错误";
            if (Mathf.Abs(point.position.y-p.Floor(d))>0.18f || !Sample(point.position,out var hit)) return point.name+" 楼层或采样错误";
            if (!clearance.Clear(body,hit.position,hit.position,motor.tuning.doorSkin)) return point.name+" 实体重叠 "+clearance.Blocker;
        }
        var path = new NavMeshPath();
        foreach (var from in new[] {p.sideA,p.sideB})
        {
            var to = from == p.sideA ? p.sideB : p.sideA;
            if (!NavMesh.CalculatePath(from.position,to.position,NavMesh.AllAreas,path)) return "PathInvalid";
            if (path.status != NavMeshPathStatus.PathComplete) return path.status.ToString();
            var corners=path.corners;
            if (!p.Crosses(from.position,corners,corners.Length,out _,out _)) return "完整路径绕过门洞";
            if (NpcRoutePolicy.SecretCrossing(from.position,corners,corners.Length)) return "路径穿过暗门";
        }
        return null;
    }

    static float TransitRadiusForEditor(this NPCMotor motor) => motor.GetComponent<NavMeshAgent>().radius + motor.tuning.doorSkin;

    [MenuItem(Menu + "Validate Door Traversal Points")]
    public static void Validate()
    {
        foreach (var p in Pairs())
            Debug.Log($"[DoorPoints] {p.name} {ValidatePair(p) ?? "采样与路径通过"} {(p.confirmed ? "Confirmed" : "NeedsManualPlacement")}",p);
    }

    [MenuItem(Menu + "Save Shicheng_NPC")]
    public static void Save() => EditorSceneManager.SaveScene(Target());

    [MenuItem(Menu + "Show Door Traversal Gizmos")]
    static void Toggle()
    {
        EditorPrefs.SetBool(DrawKey,!EditorPrefs.GetBool(DrawKey,true));
        SceneView.RepaintAll();
    }

    [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
    static void Draw(DoorTraversalPortal p,GizmoType type)
    {
        if (!EditorPrefs.GetBool(DrawKey,true)) return;
        Handles.color=p.confirmed ? Color.green : Color.yellow;
        Handles.DrawLine(p.Center-p.transform.right*p.halfWidth,p.Center+p.transform.right*p.halfWidth,3f);
        if (!p.sideA || !p.sideB) return;
        Handles.DrawDottedLine(p.sideA.position,p.sideB.position,4f);
        foreach(var t in new[]{p.sideA,p.sideB})
        {
            Handles.DrawWireDisc(t.position,Vector3.up,0.19f);
            Handles.DrawWireDisc(t.position+Vector3.up*1.68f,Vector3.up,0.19f);
            Handles.DrawLine(t.position,t.position+Vector3.up*1.68f);
            Handles.color=Color.blue;
            Handles.ArrowHandleCap(0,t.position,t.rotation,0.5f,EventType.Repaint);
        }
        if(p.link)
        {
            Handles.color=Color.cyan;
            Handles.DrawLine(p.link.transform.TransformPoint(p.link.startPoint),p.link.transform.TransformPoint(p.link.endPoint),3f);
        }
    }

    // Batch-mode entry point; never invokes a teammate builder or saves any additive scene other than NPC.
    public static void PrepareBatch()
    {
        EditorSceneManager.OpenScene(Npc);
        EditorSceneManager.OpenScene(Indoor,OpenSceneMode.Additive);
        EditorSceneManager.OpenScene(Outdoor,OpenSceneMode.Additive);
        Generate();
        Generate();
        if (Pairs().Count()!=4 || Pairs().Any(p=>p.transform.childCount!=2)) throw new Exception("点位生成重复");
        AutoPlace();
        Validate();
        Save();
    }
}
