using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Yunfan;

public static class HarvestBagPlayValidation
{
    const string Key = "FarmSide.ValidateHarvestBag";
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
            if (state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key,false))
                EditorApplication.delayCall += Verify;
        };
    }

    static void Require(bool value, string reason)
    {
        if (!value) throw new InvalidOperationException(reason);
    }

    static void Verify()
    {
        SessionState.EraseBool(Key);
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            var shelf = UnityEngine.Object.FindAnyObjectByType<FarmHarvestShelf>();
            var bag = shelf.GetComponentInChildren<FarmHarvestBag>();
            var pot = UnityEngine.Object.FindAnyObjectByType<SoupPot>();
            var label = bag.GetComponentInChildren<TMP_Text>();
            var hand = new GameObject("Bag validation hand").AddComponent<XRRayInteractor>();
            var manager = bag.interactionManager;
            void Take() => manager.SelectEnter((IXRSelectInteractor)hand, bag);
            void PutDown() => manager.SelectExit((IXRSelectInteractor)hand, bag);
            void Step()
            {
                Physics.SyncTransforms();
                Physics.Simulate(.02f);
            }
            void Count(int expected) => Require(label.text.Contains(expected+"/4") &&
                label.text.StartsWith(expected==4 ? "FULL" : "HARVEST BAG"), "Bag label: "+label.text);
            Ingredient[] Whole() => shelf.GetComponentsInChildren<Ingredient>().Where(f => !f.chopped).ToArray();

            // With the bag parked, harvested crops still land on the counter.
            shelf.Harvest(false,1);
            var first = Whole().Single();
            var grip = first.GetComponent<XRGrabInteractable>();
            manager.SelectEnter((IXRSelectInteractor)hand,grip);
            var mouth = bag.GetComponents<BoxCollider>().Single(c => c.isTrigger && !bag.colliders.Contains(c));
            first.transform.position = mouth.bounds.center;
            Step(); Step(); Count(0);
            manager.SelectExit((IXRSelectInteractor)hand,grip);
            Step(); Step(); Count(1);
            Require(!first.gameObject.activeSelf && Whole().Length==0,"Packed shelf item still in world");
            Take();
            Require(bag.isSelected,"Bag cannot be picked up");
            var farm=shelf.GetComponentInParent<FarmCare>();
            var bed=farm.GetComponentsInChildren<FarmCareSite>().First(s=>s.name.Contains("Bed"));
            var soil=bed.transform.parent.GetComponentsInChildren<Collider>().Single(c=>c.name=="Soil");
            IXRSelectInteractor freeHand=new GameObject("Harvest validation hand").AddComponent<XRRayInteractor>();
            foreach(string tool in new[]{"Hoe","Carrot Seed Packet","Compost Pellet"})
            {
                var grab=farm.GetComponentsInChildren<XRGrabInteractable>().First(g=>g.name==tool);
                manager.SelectEnter(freeHand,grab);
                grab.SendMessage("OnTriggerEnter",soil);
                if(grab.isSelected) manager.SelectExit(freeHand,grab);
            }
            farm.NextDay();
            var plant=bed.transform.Find("Model Anchor").GetComponentInChildren<XRSimpleInteractable>();
            manager.SelectEnter(freeHand,plant);
            if(plant && plant.isSelected) manager.SelectExit(freeHand,plant);
            Count(3);
            shelf.Harvest(true,2);
            Count(4);
            var overflow=Whole().Single();
            Require(overflow.ingredientId=="tomato","Excess crop was lost");
            overflow.transform.position=mouth.bounds.center;
            Step(); Step(); Count(4);
            Require(overflow.gameObject.activeSelf,"Full bag consumed the fifth vegetable");
            overflow.transform.position=shelf.transform.position;
            var spaces=bag.GetComponentsInChildren<FarmBagSlot>().OrderBy(s=>s.name).ToArray();
            Physics.SyncTransforms();
            foreach(var pocket in spaces)
            {
                var top=pocket.colliders.First();
                Require(Physics.Raycast(top.bounds.center+bag.transform.up*.5f,-bag.transform.up,out var hit,
                    .6f,1,QueryTriggerInteraction.Ignore) && hit.collider==top,"XR ray cannot reach "+pocket.name);
            }
            Require(spaces.Count(s=>s.transform.Find("Carrot").gameObject.activeSelf)==3,"Expected three visible carrots");
            var tomato=spaces.Single(s=>s.transform.Find("Tomato").gameObject.activeSelf);
            var swap=spaces.First(s=>s!=tomato);
            void Tap(FarmBagSlot space)
            {
                manager.SelectEnter(freeHand,space);
                manager.SelectExit(freeHand,space);
            }
            Tap(tomato); Tap(swap);
            Require(swap.transform.Find("Tomato").gameObject.activeSelf,"Swapping pockets did not move the tomato");
            PutDown();
            bag.transform.position+=Vector3.down*50;
            farm.ResetOutdoorItems();
            Require(bag.transform.localPosition.y>0,"Bag did not return to stand");
            Count(4); Take();
            bag.transform.position = pot.transform.position + new Vector3(.45f,.4f,0);
            Physics.SyncTransforms();
            PutDown();
            var ray = (XRRayInteractor)freeHand;
            void SetTrigger(XRRayInteractor controller, bool down, bool pressed)
            {
                var input = controller.activateInput;
                input.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                input.manualPerformed = down;
                input.manualFramePerformed = pressed ? Time.frameCount : -1;
            }
            manager.HoverEnter((IXRHoverInteractor)ray, swap);
            void Point(bool down, bool pressed)
            {
                SetTrigger(ray, down, pressed);
                bag.ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase.Dynamic);
            }
            Point(false, false); Count(4);
            Point(true, true); Count(3);
            Point(true, false); Count(3);
            manager.HoverExit((IXRHoverInteractor)ray, swap);
            Take();
            void Unpack()
            {
                foreach (bool down in new[] { false, true })
                {
                    SetTrigger(hand, down, down);
                    hand.PreprocessInteractor(XRInteractionUpdateOrder.UpdatePhase.Dynamic);
                    hand.ProcessInteractor(XRInteractionUpdateOrder.UpdatePhase.Dynamic);
                }
            }
            Require(!swap.transform.Find("Tomato").gameObject.activeSelf,"Selected tomato was not unpacked");
            for(int i=0;i<3;i++) Unpack();
            Require(first.gameObject.activeSelf && Vector3.Distance(first.transform.position,bag.transform.position)<.5f,
                "Original physical vegetable did not return beside bag in kitchen");
            Unpack(); Count(0);
            var food=Whole();
            Require(food.Length==5 && food.Count(f=>f.ingredientId=="carrot")==3 &&
                food.Count(f=>f.ingredientId=="tomato")==2,"Unpack lost or duplicated food");
            PutDown();
            foreach (string id in new[]{"carrot","tomato"})
            {
                var veg=food.First(f=>f.ingredientId==id && f!=overflow);
                Require(veg.cutZone && veg.cutZone.requiredTool=="knife","Unpacked vegetable missing knife interaction");
                var piece=veg.pieces[0].GetComponent<Ingredient>();
                veg.SendMessage("Split");
                Require(piece.isActiveAndEnabled && piece.chopped && piece.ingredientId==id,"Bad chopped ingredient");
                var trigger=pot.GetComponents<Collider>().Single(c=>c.isTrigger);
                piece.transform.position += trigger.bounds.center - piece.GetComponentInChildren<Collider>().bounds.center;
                Step();
            }
            var salt=UnityEngine.Object.FindObjectsByType<PourSource>().First(p=>p.contentId=="salt");
            pot.saltReceiver.Receive(salt,1.1f);
            Require(!pot.stirZone.locked,"Soup pot failed to accept the unpacked vegetables");
            Debug.Log("HARVEST_BAG_PASS: 3 carrots and 1 tomato, FULL sign, fifth item rejected, overflow on shelf, slot swap, loaded bag recovery, selected unpack and kitchen ingredients.");
            EditorApplication.Exit(0);
        }
        catch(Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }
}
