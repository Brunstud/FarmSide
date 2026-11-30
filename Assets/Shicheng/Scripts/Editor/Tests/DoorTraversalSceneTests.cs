using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// The batch runner uses a disposable copy of the three formal scenes. In the GUI, open these scenes first.
// EnterPlayMode restores the editor's scene contents when the test exits.
public sealed class DoorTraversalSceneTests
{
    [UnityTest]
    public IEnumerator FormalDoorRoundTrips()
    {
        foreach (string path in new[]{DoorTraversalTools.Npc,DoorTraversalTools.Indoor,DoorTraversalTools.Outdoor})
            if (!SceneManager.GetSceneByPath(path).isLoaded)
                EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        yield return new EnterPlayMode();
        var motor=Object.FindFirstObjectByType<NPCMotor>();
        Assert.IsNotNull(motor);
        foreach(var director in Object.FindObjectsByType<NpcDirector>(FindObjectsSortMode.None)) director.enabled=false;
        if (motor.TryGetComponent<NPCFollowPlayer>(out var follow)) follow.enabled=false;
        if (motor.TryGetComponent<NpcActor>(out var actor)) { actor.ForceClearBody(); actor.enabled=false; }
        for(int i=0;i<300 && !motor.IsReady;i++) yield return null;
        Assert.IsTrue(motor.IsReady,"NPC not bound to formal NavMesh");
        Assert.IsTrue(motor.animator && motor.animator.runtimeAnimatorController && motor.animator.avatar,
            "真实模型/Animator 缺失。检查 VRM 导入日志及 Shader，用图形后端重新导入。");
        motor.animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        float oldFrame=Time.captureDeltaTime;
        Time.captureDeltaTime=1f/45f;
        int failures=0;
        int rounds=System.Environment.GetCommandLineArgs().Contains("-doorSmoke") ? 1 : 20;
        try
        {
            foreach(var p in DoorTraversalPortal.All.ToArray())
            {
                if (!p.confirmed) { Debug.LogWarning("[DoorTrial] pending placement "+p.name); continue; }
                foreach(int side in new[]{1,-1})
                {
                    var times=new List<float>();
                    int retries=0,failed=0;
                    float stalled=0;
                    for(int i=0;i<rounds;i++)
                    {
                        var from=side==1?p.sideA:p.sideB;
                        var to=side==1?p.sideB:p.sideA;
                        motor.Stop();
                        Assert.IsTrue(NavMesh.SamplePosition(from.position,out var hit,0.19f,NavMesh.AllAreas));
                        // Fixture setup only, outside the measured interval. Actual crossing must use the motor.
                        int until=100;
                        while(p.Sensor && p.Sensor.State==NPCDoorSensor.DoorState.Opening && until-->0) yield return null;
                        NpcTeleport.Warp(motor,hit.position,from.rotation,WarpReason.Rebind);
                        yield return null;
                        motor.HardStop();
                        motor.tuning.logDoorTraversal=i==0;
                        float started=Time.time;
                        bool issued=motor.GoTo(to.position,0.05f,true);
                        bool crossed=false;
                        int warpFrame=NpcTeleport.LastWarpFrame;
                        while(issued && !motor.NavigationFailed && Time.time-started<20f)
                        {
                            yield return null;
                            crossed |= p.Depth(motor.transform.position)*side < -motor.TransitRadius;
                            if (motor.WaitingAtDoor || motor.BlockedReason!=null) stalled+=Time.deltaTime;
                            if (crossed && !motor.TraversalPending && !motor.IsOnLink && !motor.IsMoving) break;
                        }
                        bool passed=issued && crossed && !motor.NavigationFailed && !motor.TraversalPending &&
                            !motor.IsOnLink && !motor.IsMoving && p.Sensor && p.Sensor.RequestCount==0 &&
                            NpcTeleport.LastWarpFrame==warpFrame && Mathf.Abs(motor.transform.position.y-to.position.y)<0.5f;
                        if(motor.RecoveryAttempted) retries++;
                        if(passed) times.Add(Time.time-started);
                        else { failed++; Debug.LogWarning($"[DoorTrial] failed {p.name} side={side} pos={motor.transform.position:F2} goal={to.position:F2} wait={motor.BlockedReason} angle={p.Sensor?.ActualAngle:F1} path={motor.Agent.pathStatus} corners={string.Join(" | ", motor.Agent.path.corners.Select(c=>c.ToString("F2")))}"); }
                        // Identical deterministic failures need fixing before endurance sampling.
                        if(failed>=2 && times.Count==0) break;
                    }
                    times.Sort();
                    var mean=times.Count>0?times.Average():float.NaN;
                    var p95=times.Count>0?times[Mathf.CeilToInt(times.Count*0.95f)-1]:float.NaN;
                    Debug.Log($"[DoorTrial] {p.name} from={side} pass={times.Count} failed={failed} mean={mean:F3} P95={p95:F3} waitSum={stalled:F3} retries={retries}");
                    failures+=failed;
                }
            }
        }
        finally { motor.Stop(); Time.captureDeltaTime=oldFrame; }
        yield return new ExitPlayMode();
        Assert.Zero(failures,"Read [DoorTrial] for each direction");
    }
}
