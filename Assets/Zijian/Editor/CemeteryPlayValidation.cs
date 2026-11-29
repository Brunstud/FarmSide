using System;
using System.Linq;
using FarmSide.Shared;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class CemeteryPlayValidation
{
    const string Pending = "FarmSide.CemeteryValidation";
    static NavMeshAgent visitor;
    static Transform destination;
    static NavMeshObstacle[] spawned;
    static double deadline;
    static int startFrame;
    static bool walking;

    [MenuItem("FarmSide/Zijian/Validate cemetery in Play Mode")]
    public static void Run()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
                EditorApplication.delayCall += Begin;
        };
    }

    static void Require(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    static void Finish(Exception failure = null)
    {
        EditorApplication.update -= CheckNavigation;
        if (failure != null) Debug.LogException(failure);
        else Debug.Log("CEMETERY_PASS: fixed names, 20 graves, overflow, seeded replay, clearance, carving and farmhouse visitor arrival.");
        if (Application.isBatchMode) EditorApplication.Exit(failure == null ? 0 : 1);
        else EditorApplication.ExitPlaymode();
    }

    static void Begin()
    {
        SessionState.EraseBool(Pending);
        try
        {
            var site = UnityEngine.Object.FindAnyObjectByType<FarmGraveyard>();
            var api = Graveyard.Current;
            Require(ReferenceEquals(api, site) && api.Capacity == 20, "Cemetery registration or capacity");
            destination = NPCPoint.All["CemeterySora"].transform;
            var memorial = site.transform.Find("Memorial stone").GetComponentInChildren<TMP_Text>(true);
            var fixedStones = site.GetComponentsInChildren<NavMeshObstacle>();
            Require(fixedStones.Length == 4, "Expected four fixed graves");
            Require(!memorial.gameObject.activeInHierarchy && fixedStones.All(s => s.carving &&
                (s.name == "Grave_Sora" ? s.GetComponentInChildren<TMP_Text>().text == "Sora" : !string.IsNullOrWhiteSpace(s.GetComponentInChildren<TMP_Text>().text))), "Initial grave state");
            site.enabled = false;
            Require(Graveyard.Current == null, "Disabled cemetery was still registered");
            site.enabled = true;
            Require(ReferenceEquals(Graveyard.Current, site), "Cemetery did not register again");

            const string longName = "WWWWWWWWWW";
            api.SetFixedNames(longName, new[] { longName, longName, longName });
            foreach (var stone in fixedStones)
            {
                var label = stone.GetComponentInChildren<TMP_Text>();
                label.ForceMeshUpdate();
                var bounds = label.textBounds;
                var rect = label.rectTransform.rect;
                Require(label.textInfo.characterCount == 10 && label.textInfo.lineCount == 1 &&
                    label.textInfo.characterInfo.Take(10).All(c => c.isVisible) &&
                    rect.Contains(bounds.min) && rect.Contains(bounds.max), "Ten letters must fit the inscription");
            }
            Pose[] Replay(int seed)
            {
                api.Reset(seed);
                Require(!memorial.gameObject.activeInHierarchy && memorial.text == "", "Memorial reset");
                api.SetFixedNames("Sora", new[]{"Aoi","Ren","Mika"});
                var fixedNames = fixedStones.Select(s => s.GetComponentInChildren<TMP_Text>().text).ToArray();
                Require(fixedNames.SequenceEqual(new[]{"Sora","Aoi","Ren","Mika"}), "Incorrect fixed inscriptions");
                for (int i=0; i<25; i++)
                    Require(api.AddGrave("Test"+i) == (i<20), "Capacity boundary at "+i);
                Require(memorial.gameObject.activeInHierarchy && memorial.text == "Test20\nTest21\nTest22\nTest23\nTest24", "Overflow memorial");
                for (int i=25; i<36; i++) api.AddGrave("Test"+i);
                Require(memorial.text.Split('\n').SequenceEqual(Enumerable.Range(24,12).Select(i=>"Test"+i)), "Memorial history limit");
                spawned = site.GetComponentsInChildren<NavMeshObstacle>().Where(s=>s.name=="Gravestone_Small(Clone)").ToArray();
                Require(spawned.Length==20, "Spawned grave count");
                var poses = spawned.Select(s=>new Pose(s.transform.position,s.transform.rotation)).ToArray();
                for(int i=0;i<poses.Length;i++)
                {
                    var grave = spawned[i];
                    Require(grave.carving && grave.GetComponentInChildren<TMP_Text>().text=="Test"+i, "Spawned grave or name");
                    var p = site.transform.InverseTransformPoint(poses[i].position);
                    Require(Mathf.Abs(p.y)<.03f && Mathf.Abs(p.x)>1.5f && Mathf.Abs(p.x)<6.75f && Mathf.Abs(p.z)<4.55f, "Plot bounds or path clearance");
                    Require(Quaternion.Angle(site.transform.rotation,poses[i].rotation)<=8.01f, "Grave rotation");
                    foreach(var other in fixedStones.Concat(spawned.Take(i)))
                    {
                        var offset=grave.transform.InverseTransformPoint(other.transform.position);
                        Require(Vector3.Distance(other.transform.position,poses[i].position)>=1.2f, "Minimum grave spacing");
                        Require(Mathf.Abs(offset.x)>1.12f || Mathf.Abs(offset.z)>2.3f, "Grave footprints overlap");
                    }
                }
                return poses;
            }
            var first=Replay(123);
            var otherSeed=Replay(417);
            Require(!first.SequenceEqual(otherSeed), "Seed did not vary the layout");
            Require(first.SequenceEqual(Replay(123)), "Replay did not reproduce the same poses in order");
            var start = site.transform.root.TransformPoint(new Vector3(0,0,75));
            Require(NavMesh.SamplePosition(start,out var hit,.5f,NavMesh.AllAreas), "Farmhouse doorstep is off mesh");
            var go = new GameObject("Cemetery navigation visitor");
            go.transform.position=hit.position;
            visitor=go.AddComponent<NavMeshAgent>();
            visitor.radius=.25f;visitor.speed=4;visitor.stoppingDistance=.10f;
            walking=false;startFrame=Time.frameCount;deadline=EditorApplication.timeSinceStartup+70;
            EditorApplication.update+=CheckNavigation;
        }
        catch(Exception e) { Finish(e); }
    }

    static void CheckNavigation()
    {
        try
        {
            if (EditorApplication.timeSinceStartup>deadline) throw new TimeoutException("Visitor failed to reach Sora");
            if (Time.frameCount<startFrame+6) return;
            if (!walking)
            {
                foreach(var grave in spawned)
                    Require(!NavMesh.SamplePosition(grave.transform.position,out _,.15f,NavMesh.AllAreas), "New grave footprint was not carved");
                foreach(float x in new[]{-.92f,0,.92f})
                foreach(float z in new[]{-.92f,0,.92f})
                {
                    var at=destination.TransformPoint(new Vector3(x,0,z));
                    Require(NavMesh.SamplePosition(at,out var spot,.16f,NavMesh.AllAreas), "Visiting area obstructed");
                    var path=new NavMeshPath();
                    Require(visitor.CalculatePath(spot.position,path) && path.status==NavMeshPathStatus.PathComplete,"Farmhouse route to Sora incomplete");
                }
                Require(visitor.SetDestination(destination.position), "Could not start visitor");
                walking=true;
            }
            else if (!visitor.pathPending && Vector3.Distance(visitor.transform.position,destination.position)<.25f)
                Finish();
        }
        catch(Exception e) { Finish(e); }
    }
}
