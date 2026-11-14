using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batch-only physics validation. No test objects are saved into the scene.
public static class FrontExitLatchPlayValidation
{
    const string Key="FarmSide.FrontExitLatch.Validation";
    static FrontExitLatch latch;
    static GameObject head;
    static double nextStep;
    static int step;
    [InitializeOnLoadMethod]
    static void Register() { EditorApplication.playModeStateChanged-=StateChanged;EditorApplication.playModeStateChanged+=StateChanged; }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity",OpenSceneMode.Single);
        SessionState.SetBool(Key,true);SessionState.SetBool(Key+".Failed",false);EditorApplication.EnterPlaymode();
    }
    static void StateChanged(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {
            latch=UnityEngine.Object.FindFirstObjectByType<FrontExitLatch>();
            head=new GameObject("Temporary Physics Test Head");
            head.transform.position=new Vector3(0,1.7f,57);
            var sphere=head.AddComponent<SphereCollider>();sphere.radius=.15f;sphere.isTrigger=true;
            var rb=head.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            step=0;nextStep=EditorApplication.timeSinceStartup+.5;EditorApplication.update+=Tick;
        }
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.update-=Tick;SessionState.SetBool(Key,false);
            EditorApplication.Exit(SessionState.GetBool(Key+".Failed",false)?1:0);
        }
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<nextStep)return;
        nextStep=EditorApplication.timeSinceStartup+.35;
        try
        {
            if(latch==null)throw new Exception("Missing front latch.");
            switch(step++)
            {
                case 0: Require(!latch.IsClosed,"Gate must initially be open");Move(55);break;
                case 1: Move(51);break;
                case 2: Require(!latch.IsClosed,"Non-player must not close gate");head.tag="Player";Move(53);break;
                case 3: Move(57);break;
                case 4: Require(!latch.IsClosed,"Initial entry from outside must stay open");Move(55);break;
                case 5: Move(57);break;
                case 6: Require(!latch.IsClosed,"Retreating inside must not close gate");Move(55);break;
                case 7: Move(51);break;
                case 8:
                    Require(latch.IsClosed,"Leaving through the front must latch gate");
                    var barrier=latch.transform.Find("Closed Front Gate").GetComponent<Collider>();
                    Require(barrier.enabled && barrier.gameObject.activeInHierarchy,"Closed barrier collider must be active");
                    Require(barrier.Raycast(new Ray(new Vector3(0,1.5f,51),Vector3.forward),out _,6),"Return must hit closed front gate");
                    Move(55);break;
                case 9:
                    Require(latch.IsClosed,"Gate must remain latched");
                    Debug.Log("FRONT_LATCH_PLAYMODE_OK: non-player ignored; entry and retreat allowed; outward crossing closes collider; return blocked.");
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();break;
            }
        }
        catch(Exception e)
        {
            Debug.LogException(e);SessionState.SetBool(Key+".Failed",true);EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();
        }
    }
    static void Move(float z) { head.transform.position=new Vector3(0,1.7f,z);Physics.SyncTransforms(); }
    static void Require(bool condition,string message) { if(!condition)throw new Exception(message); }
}
