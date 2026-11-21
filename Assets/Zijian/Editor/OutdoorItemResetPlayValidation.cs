using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Yunfan;

public static class OutdoorItemResetPlayValidation
{
    const string Key="FarmSide.ValidateOutdoorItemReset";
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity");
        EditorSceneManager.OpenScene("Assets/Yunfan/Scenes/Yunfan_Indoor.unity", OpenSceneMode.Additive);
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state => {
            if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key,false))
                EditorApplication.delayCall+=Verify;
        };
    }
    static void Require(bool ok,string message)
    {
        if(!ok) throw new InvalidOperationException(message);
    }
    static void Verify()
    {
        SessionState.EraseBool(Key);
        try
        {
            Physics.simulationMode=SimulationMode.Script;
            var farm=UnityEngine.Object.FindAnyObjectByType<FarmCare>();
            var items=farm.GetComponentsInChildren<FarmShelfItem>();
            var homes=items.ToDictionary(x=>x,x=>x.transform.position);
            var beds=farm.GetComponentsInChildren<FarmCareSite>().Where(s=>s.name.Contains("Bed")).Take(2).ToArray();
            IXRSelectInteractor hand=new GameObject("Return button hand").AddComponent<XRRayInteractor>();
            foreach(var bed in beds)
            {
                var soil=bed.transform.parent.GetComponentsInChildren<Collider>().Single(c=>c.name=="Soil");
                foreach(string name in new[]{"Hoe","Carrot Seed Packet","Compost Pellet"})
                {
                    var item=items.First(i=>i.isActiveAndEnabled && i.name==name).GetComponent<XRGrabInteractable>();
                    item.interactionManager.SelectEnter(hand,item);
                    item.SendMessage("OnTriggerEnter",soil);
                    if(item.isSelected) item.interactionManager.SelectExit(hand,item);
                }
            }
            Require(farm.Seeds==4 && farm.Fertilizer==4,"Failed to spend two packets and two pellets");
            var present=items.Where(i=>i.isActiveAndEnabled).ToArray();
            var spent=items.Except(present).ToArray();
            Require(spent.Length==4,"Consumed pickup count");
            foreach(var item in present) item.transform.position+=new Vector3(2,-5,1);
            var kitchen=UnityEngine.Object.FindObjectsByType<Ingredient>().First(i=>!i.chopped && i.gameObject.scene.name=="Yunfan_Indoor");
            var indoorPosition=kitchen.transform.position;
            var shelf=farm.GetComponentInChildren<FarmHarvestShelf>();
            shelf.Harvest(false,4);
            var produce=shelf.GetComponentsInChildren<Ingredient>().Where(i=>!i.chopped).ToArray();
            Require(produce.Length==4,"Four harvest slots expected");
            foreach(var veg in produce) veg.transform.position+=Vector3.down*45;
            var button=farm.transform.Find("Outdoor item return/Return items").GetComponent<XRSimpleInteractable>();
            Physics.SyncTransforms();
            var collider=button.colliders.First();
            Require(Physics.Raycast(collider.bounds.center-button.transform.forward*.4f,button.transform.forward,out var hit,.6f) &&
                hit.collider==collider,"Roadside return button is obstructed");
            button.interactionManager.SelectEnter(hand,button);
            button.interactionManager.SelectExit(hand,button);
            farm.ResetOutdoorItems();
            Require(farm.Day==1 && farm.Seeds==4 && farm.Fertilizer==4,"Reset changed day or stock");
            Require(spent.All(i=>!i.gameObject.activeSelf),"Spent stock reappeared");
            Require(present.All(i=>Vector3.Distance(i.transform.position,homes[i])<.005f),"An available pickup missed its home");
            Require(kitchen.transform.position==indoorPosition,"Indoor ingredient was moved");
            Require(produce.All(i=>i.gameObject.activeSelf && Vector3.Distance(i.transform.position,shelf.transform.position)<1f),"Produce did not return intact");
            var hoe=present.Single(i=>i.name=="Hoe");
            hoe.transform.position+=Vector3.down*60;
            farm.StartCoroutine(CheckAutomatic(hoe,homes[hoe],produce[0],shelf));
        }
        catch(Exception error) {Debug.LogException(error);EditorApplication.Exit(1);}
    }
    static IEnumerator CheckAutomatic(FarmShelfItem hoe,Vector3 home,Ingredient veg,FarmHarvestShelf shelf)
    {
        veg.transform.position+=Vector3.down*60;
        Physics.SyncTransforms();
        yield return new WaitForSecondsRealtime(1.2f);
        try
        {
            Require(Vector3.Distance(hoe.transform.position,home)<.005f,"Automatic tool recovery failed");
            Require(veg.gameObject.activeSelf && Vector3.Distance(veg.transform.position,shelf.transform.position)<1f,"Automatic vegetable recovery failed");
            Debug.Log("OUTDOOR_RESET_PASS: spent 2 of 6 seeds and pellets, reset twice, verified surviving items, indoor exclusion, four original vegetables and automatic void recovery.");
            EditorApplication.Exit(0);
        }
        catch(Exception error) {Debug.LogException(error);EditorApplication.Exit(1);}
    }
}
