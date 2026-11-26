using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class PaddockWalkValidation
{
    const string Pending = "FarmSide.R2.PaddockWalk";

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity");
        EditorSceneManager.OpenScene("Assets/Shicheng/Scenes/Shicheng_NPC.unity", OpenSceneMode.Additive);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.EraseBool(Pending);
            EditorApplication.delayCall += () => UnityEngine.Object.FindAnyObjectByType<FarmCare>().StartCoroutine(Walk());
        };
    }

    static IEnumerator Walk()
    {
        var yard = UnityEngine.Object.FindAnyObjectByType<FarmFeedingWalk>().transform.parent;
        var field = UnityEngine.Object.FindObjectsByType<NPCPoint>().Single(p => p.id == "farm_field");
        var walker = new GameObject("Paddock test visitor");
        walker.transform.position = field.transform.position;
        var agent = walker.AddComponent<NavMeshAgent>();
        agent.speed = 5;
        foreach (var spot in new[] { new Vector3(9, 0, 65), new Vector3(18, 0, 65) })
        {
            var goal = yard.TransformPoint(spot);
            if (!agent.isOnNavMesh || !agent.Warp(field.transform.position) || !agent.SetDestination(goal))
            {
                Debug.LogError("Could not start paddock walk at farm_field");
                EditorApplication.Exit(1);
                yield break;
            }
            var deadline = Time.realtimeSinceStartup + 40;
            do
            {
                yield return null;
                if (Time.realtimeSinceStartup > deadline || !NavMesh.SamplePosition(goal, out _, .20f, NavMesh.AllAreas)
                    || (!agent.pathPending && agent.pathStatus != NavMeshPathStatus.PathComplete))
                {
                    Debug.LogError("Paddock route interrupted at " + agent.transform.position + " toward " + goal);
                    EditorApplication.Exit(1);
                    yield break;
                }
            } while (agent.pathPending || Vector3.Distance(agent.transform.position, goal) > .25f);
            Debug.Log("R2_PADDOCK_ARRIVAL " + agent.transform.position.ToString("F2"));
        }
        Debug.Log("R2_PADDOCK_WALK_PASS");
        EditorApplication.Exit(0);
    }
}
