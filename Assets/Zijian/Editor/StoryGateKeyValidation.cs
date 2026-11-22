using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Yunfan;

public static class StoryGateKeyValidation
{
    const string Pending = "FarmSide.ValidateLateGateKey";
    static AsyncOperation loading;
    static double deadline;
    static float start;
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Yunfan/Scenes/Yunfan_Indoor.unity");
        SessionState.SetBool(Pending,true);
        EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state => {
            if(state!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending,false))return;
            SessionState.EraseBool(Pending);
            start=Time.time;Time.timeScale=12;deadline=EditorApplication.timeSinceStartup+120;
            EditorApplication.update+=Check;
        };
    }
    static void Check()
    {
        try
        {
            if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("Waiting for late outdoor key");
            if(Time.time-start<31)return;
            if(loading==null)
            {
                Time.timeScale=1;
                loading=SceneManager.LoadSceneAsync("Zijian_Outdoor",LoadSceneMode.Additive);
                return;
            }
            if(!loading.isDone)return;
            var gate=UnityEngine.Object.FindObjectsByType<FarmGateLock>().Single(g=>g.Rule==FarmGateLock.GateRule.FrontKey);
            var spot=UnityEngine.Object.FindAnyObjectByType<GateKeySpot>();
            var key=gate.RequiredKey;
            if(!spot || spot.standIn.gameObject.activeSelf || key.name!="GateKey_Front" ||
                key.GetComponent<FarmKeyRespawn>().Home!=spot.transform || Vector3.Distance(key.position,spot.transform.position)>.15f)
                throw new InvalidOperationException("Real key missing at cellar spot after delayed additive load");
            int opens=0;
            void Count(string id){if(id=="gate_open:front")opens++;}
            GameEvents.OnEvent+=Count;
            var farm=UnityEngine.Object.FindAnyObjectByType<FarmCare>();
            if(farm.Day!=1 || gate.TryUseKey(null) || !gate.TryUseKey(key))throw new Exception("Initial gate or day state");
            var player=new GameObject("Checkpoint crossing"){tag="Player"};
            var body=player.AddComponent<BoxCollider>();
            player.transform.position=gate.transform.TransformPoint(Vector3.forward);Physics.SyncTransforms();
            gate.SendMessage("OnTriggerEnter",body);
            player.transform.position=gate.transform.TransformPoint(Vector3.back);Physics.SyncTransforms();
            gate.SendMessage("OnTriggerExit",body);
            var before=key.position;
            GameEvents.Raise("day_tick:3");GameEvents.Raise("day_tick:3");GameEvents.Raise("day_tick:2");
            if(!gate.HasExited || !gate.IsOpen || !gate.TryUseKey(key) || opens!=1 || farm.Day!=3 || key.position!=before)
                throw new InvalidOperationException("Checkpoint retry or story day changed unlock/key");
            if(farm.transform.Find("Day control/Next day").gameObject.activeInHierarchy ||
                !farm.GetComponentsInChildren<FarmDayButton>().Any(b=>b.isActiveAndEnabled))
                throw new InvalidOperationException("Calendar and recovery controls");
            GameEvents.OnEvent-=Count;
            Debug.Log("STORY_GATE_KEY_PASS: indoor waited 31 game seconds, real outdoor key placed in cellar, one front-gate event, exit and day retry preserved unlock and key.");
            EditorApplication.update-=Check;EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.update-=Check;EditorApplication.Exit(1);}
    }
}
