using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public static class FarmAchievementPlayValidation
{
    const string Pending = "FarmSide.ValidateFarmAchievements";

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
                EditorApplication.delayCall += Verify;
        };
    }

    static void Require(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    static void Verify()
    {
        SessionState.EraseBool(Pending);
        try
        {
            var signals = new System.Collections.Generic.List<string>();
            GameEvents.OnEvent += signals.Add;
            var farm = UnityEngine.Object.FindAnyObjectByType<FarmCare>();
            var animals = farm.transform.root.GetComponentsInChildren<FarmAnimalCare>();
            var cow = animals.Single(a => a.name == "Cow");
            var secondCow = animals.Single(a => a.name == "Cow 2");
            var sheep = animals.Where(a => a.name == "Sheep_Clover" || a.name == "Sheep_Mallow").ToArray();
            Require(sheep.Length == 2, "Both sheep have interactions");
            var display = farm.transform.Find("Farm trophy display");
            var farmer = display.Find("Farmer Master").gameObject;
            var cowPrize = display.Find("Friend of Cow").gameObject;
            var sheepPrize = display.Find("Friend of Sheep").gameObject;
            bool Shines(GameObject prize) => prize.transform.Find("Gold foot").GetComponent<MeshRenderer>().sharedMaterial.IsKeywordEnabled("_EMISSION");
            foreach (var prize in new[] { farmer, cowPrize, sheepPrize })
                Require(prize.activeInHierarchy && !Shines(prize) && prize.GetComponentInChildren<TMP_Text>(true).text == prize.name,
                    "Named trophy visible and dark before earning: " + prize.name);
            IXRSelectInteractor hand = new GameObject("Achievement validation hand").AddComponent<XRRayInteractor>();
            void Select(XRSimpleInteractable target)
            {
                target.interactionManager.SelectEnter(hand, target);
                if (target && target.isSelected) target.interactionManager.SelectExit(hand, target);
            }
            int Sounds(string name) => UnityEngine.Object.FindObjectsByType<AudioSource>()
                .Count(a => a.clip && a.clip.name == name && a.spatialBlend == 1f);
            void Care(FarmAnimalCare animal, bool success)
            {
                string call = animal == cow || animal == secondCow ? "Moo" : "Baa";
                string careSignal = call == "Moo" ? "milked:cow" : "sheared:sheep";
                int beforeCare = signals.Count(s => s == careSignal);
                int before = Sounds(call);
                int hearts = animal.GetComponentsInChildren<ParticleSystem>().Length;
                Physics.SyncTransforms();
                var body = animal.colliders.Single();
                Require(Physics.Raycast(body.bounds.center + animal.transform.up * 2.5f, -animal.transform.up,
                    out var hit, 3, 1, QueryTriggerInteraction.Ignore) && hit.collider == body,
                    "Animal ray selection surface " + animal.name);
                Select(animal);
                Require(signals.Count(s => s == careSignal) == beforeCare + (success ? 1 : 0), "Animal story event");
                Require(Sounds(call) == before + (success ? 1 : 0), "Animal sound count " + call);
                var bursts = animal.GetComponentsInChildren<ParticleSystem>();
                Require(bursts.Length == hearts + (success ? 1 : 0), "Animal heart count");
                if (success)
                {
                    var burst = bursts.Last();
                    var mat = burst.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                    Require(burst.particleCount == 8 && !burst.main.loop && mat && mat.shader.isSupported &&
                        !ShaderUtil.ShaderHasError(mat.shader), "Heart burst and shader");
                }
            }
            Care(cow,true); Care(cow,false); Care(sheep[0],true); Care(sheep[0],false);
            Require(!Shines(cowPrize) && !Shines(sheepPrize), "Repeated care counted");
            Care(sheep[1],true);
            Require(Shines(sheepPrize) && !Shines(cowPrize), "Two distinct sheep on one day");
            farm.ResetOutdoorItems(); farm.BeginDay(farm.Day);
            Care(cow,false); Care(sheep[1],false);
            Care(secondCow,true); Care(secondCow,false);
            Require(Shines(cowPrize), "Both cows can be milked independently");
            farm.NextDay(); Care(cow,true); Care(cow,false); Care(sheep[0],true);
            Require(Shines(cowPrize) && Shines(sheepPrize) && !Shines(farmer), "Independent friend achievements");

            var beds = farm.GetComponentsInChildren<FarmCareSite>().Where(s => s.name.Contains("Bed")).Take(4).ToArray();
            for (int i=0; i<beds.Length; i++)
            {
                var bed=beds[i];
                signals.Clear();
                var soil=bed.transform.parent.GetComponentsInChildren<Collider>().Single(c=>c.name=="Soil");
                foreach (string tool in new[] {"Hoe", i%2==0 ? "Carrot Seed Packet" : "Tomato Seed Packet", "Watering Can", "Compost Pellet"})
                {
                    var item=farm.GetComponentsInChildren<XRGrabInteractable>().First(g=>g.name==tool);
                    item.interactionManager.SelectEnter(hand,item);
                    item.SendMessage("OnTriggerEnter",soil);
                    if(item.isSelected) item.interactionManager.SelectExit(hand,item);
                }
                int before=farm.Crops;
                bed.Work();
                Require(farm.Crops==before,"Immature plant yielded food");
                string plot = "plot_" + (i + 1);
                string crop = i % 2 == 0 ? "carrot" : "tomato";
                Require(signals.SequenceEqual(new[]{"tilled:"+plot,"sowed:"+plot+":"+crop,"watered:"+plot,"fertilized:"+plot}), "Successful plot events and no early harvest");
                int day = farm.Day + 1;
                GameEvents.Raise("day_tick:"+day);
                GameEvents.Raise("day_tick:"+day);
                GameEvents.Raise("day_tick:"+(day-1));
                Require(farm.Day==day, "Duplicate or stale story day");
                Select(bed.transform.Find("Model Anchor").GetComponentInChildren<XRSimpleInteractable>());
                bed.Work();
                Require(signals.Count(s=>s=="task_done:harvest")==1,"One harvest event per ripe plant");
                Require(farm.Crops-before==(i<3?2:4),"Yield on harvested plant "+(i+1));
                Require(Shines(farmer)==(i>=2),"Farmer Master unlock timing");
            }
            Require(farm.Carrots==4 && farm.Tomatoes==6 && farm.CarrotSeeds==3 && farm.TomatoSeeds==3,
                "Mixed harvest and seed totals");
            GameEvents.OnEvent -= signals.Add;
            Debug.Log("FARM_ACHIEVEMENTS_PASS: individual daily locks, species milestones, labeled trophies, hearts and calls, mixed harvest yields 2/2/2/4.");
            EditorApplication.Exit(0);
        }
        catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
