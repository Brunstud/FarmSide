using System;
using System.Linq;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using TMPro;
using Yunfan;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public static class FarmCarePlayValidation
{
    const string Pending = "FarmSide.ValidateCare";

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

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static IXRSelectInteractor hand;

    static void Press(Component station, string name)
    {
        var scope = name == "Soil" ? station.transform.parent : station.transform;
        var button = scope.GetComponentsInChildren<XRSimpleInteractable>().Single(x => x.name == name);

        var collider = button.GetComponent<Collider>();
        Physics.SyncTransforms();
        var direction = name == "Soil" || name == "Fertilizer sack" ? Vector3.down : button.transform.forward;
        var ray = new Ray(collider.bounds.center - direction * .45f, direction);
        Require(Physics.Raycast(ray, out var hit, .5f) && hit.collider == collider, "Obstructed button: " + name);
        button.interactionManager.SelectEnter(hand, button);
        if (button.isSelected) button.interactionManager.SelectExit(hand, button);
    }

    static void Plant(FarmCareSite bed, string packet = "Carrot Seed Packet")
    {
        UseItem(bed, "Hoe");
        UseItem(bed, packet);
    }

    static void UseItem(FarmCareSite bed, string name)
    {
        var farm = bed.GetComponentInParent<FarmCare>();
        // Take a middle unit so consuming the wrong end of a shelf stack fails the test.
        var candidates = farm.GetComponentsInChildren<XRGrabInteractable>().Where(g => g.name == name).ToArray();
        var grab = candidates[candidates.Length / 2];
        var others = candidates.Where(g => g != grab).ToArray();
        var soil = bed.transform.parent.GetComponentsInChildren<Collider>().Single(c => c.name == "Soil");
        var target = soil.bounds.center + Vector3.up * soil.bounds.extents.y;
        var trigger = grab.GetComponentsInChildren<Collider>().Single(c => c.isTrigger);

        grab.interactionManager.SelectEnter(hand, grab);
        Physics.SyncTransforms();
        grab.transform.position += target - trigger.bounds.center + Vector3.up * .22f;
        StepPhysics();
        Require(grab.isSelected, "Item used before soil contact");
        grab.transform.position -= Vector3.up * .22f;
        StepPhysics();
        StepPhysics();
        if (grab.isSelected)
        {
            // Lay unused items in the aisle so the next soil selection has a clear ray.
            grab.transform.position += bed.transform.right * 1.1f + Vector3.up * .25f;
            StepPhysics();
            grab.interactionManager.SelectExit(hand, grab);
        }
        StepPhysics();
        Require(others.All(g => g.gameObject.activeSelf), "A different shelf unit was consumed");
    }

    static void VerifyDrop(FarmCare farm, string name, float x)
    {
        var grab = farm.GetComponentsInChildren<XRGrabInteractable>().First(g => g.name == name);
        var release = farm.transform.TransformPoint(new Vector3(x, 1.5f, 58));
        grab.interactionManager.SelectEnter(hand, grab);
        grab.transform.position = release;
        Physics.SyncTransforms();
        grab.interactionManager.SelectExit(hand, grab);
        var body = grab.GetComponent<Rigidbody>();
        Require(!body.isKinematic && body.useGravity, name + " must fall on release");
        for (int i = 0; i < 150; i++) StepPhysics();
        var landed = body.position;
        Require(landed.y < release.y - .45f && landed.y > release.y - 1.65f
            && Mathf.Abs(landed.x - release.x) < 1f, name + " must land near the release point: " + landed);
        for (int i = 0; i < 50; i++) StepPhysics();
        Require(Vector3.Distance(body.position, landed) < .08f, name + " must settle on the ground");
        grab.interactionManager.SelectEnter(hand, grab);
        Require(grab.isSelected, name + " can be picked up again");
        grab.interactionManager.SelectExit(hand, grab);
    }

    static void StepPhysics()
    {
        Physics.SyncTransforms();
        Physics.Simulate(.02f);
    }

    static void SelectObject(XRSimpleInteractable target)
    {
        target.interactionManager.SelectEnter(hand, target);
        if (target && target.isSelected) target.interactionManager.SelectExit(hand, target);
    }

    static void CheckShelfTargets(FarmCare farm)
    {
        Physics.SyncTransforms();
        foreach (var pick in farm.GetComponentsInChildren<FarmShelfItem>().Where(p =>
            p.name.EndsWith("Seed Packet") || p.name == "Compost Pellet"))
        {
            var grab = pick.GetComponent<XRGrabInteractable>();
            var solid = grab.colliders.Single(c => !c.isTrigger);
            // Approach off-centre at fingertip height, including each formerly obscured pellet.
            var aim = solid.bounds.center + farm.transform.right * (.65f * solid.bounds.extents.x);
            Require(Physics.Raycast(aim - farm.transform.forward * .55f, farm.transform.forward,
                out var hit, .65f, ~0, QueryTriggerInteraction.Collide) && grab.colliders.Contains(hit.collider),
                "Clear registered grab surface for " + pick.name);
        }
    }

    static XRSimpleInteractable PlantTarget(FarmCareSite bed) =>
        bed.transform.Find("Model Anchor").GetComponentInChildren<XRSimpleInteractable>();

    static void HandHarvest(FarmCareSite bed, XRDirectInteractor direct)
    {
        var target = PlantTarget(bed);
        Require(target && target.enabled, "Plant is ripe");
        var fruit = target.colliders.First();
        direct.transform.position = fruit.bounds.center;
        Physics.SyncTransforms();
        Require(Physics.OverlapSphere(direct.transform.position, .05f, ~0, QueryTriggerInteraction.Collide).Contains(fruit)
            && target.interactionManager.TryGetInteractableForCollider(fruit, out var registered) && ReferenceEquals(registered, target),
            "Hand can reach a registered fruit collider");
        target.interactionManager.SelectEnter((IXRSelectInteractor)direct, target);
        if (target && target.isSelected) target.interactionManager.SelectExit((IXRSelectInteractor)direct, target);
    }

    static XRGrabInteractable CarryProduce(FarmHarvestShelf space, string id, Vector3 place)
    {
        var ingredient = space.GetComponentsInChildren<Ingredient>().First(i => !i.chopped && i.ingredientId == id);
        var item = ingredient.GetComponent<XRGrabInteractable>();
        Require(item && ingredient.cutZone && ingredient.cutZone.requiredTool == "knife" && ingredient.choppedFeedback && ingredient.pieces.Length == 4 && ingredient.pieces.All(p =>
            p.GetComponent<Ingredient>().ingredientId == id && p.GetComponent<Ingredient>().chopped), "Matches kitchen's whole and chopped ingredients");
        item.interactionManager.SelectEnter(hand, item);
        Require(item.isSelected, "Harvested vegetable can be picked up");
        item.transform.position = place;
        StepPhysics();
        item.interactionManager.SelectExit(hand, item);
        Require(item.gameObject.activeSelf && Vector3.Distance(item.transform.position, place) < .1f, "Vegetable stays at its drop position");
        return item;
    }

    static System.Collections.IEnumerator VerifyDesktopClick(FarmCare farm)
    {
        // Use a separate frame from the XR selection and inject a real mouse state transition.
        yield return null;
        var control = farm.GetComponentInChildren<FarmDayButton>();
        var button = control.transform.Find("Next day");
        var original = Camera.main;
        if (original) original.tag = "Untagged";
        var camera = new GameObject("Day control validation camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.transform.SetPositionAndRotation(button.position - button.forward, button.rotation);
        var mouse = InputSystem.AddDevice<Mouse>();
        var state = new MouseState { position = camera.WorldToScreenPoint(button.position) };
        InputSystem.QueueStateEvent(mouse, state);
        InputSystem.Update();
        control.SendMessage("Update");
        int day = farm.Day;
        InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left));
        InputSystem.Update();
        control.SendMessage("Update");
        control.SendMessage("Update");
        try
        {
            Require(farm.Day == day + 1, "Desktop mouse click advances the farm day once");
            InputSystem.RemoveDevice(mouse);
            if (original) original.tag = "MainCamera";
            UnityEngine.Object.Destroy(camera.gameObject);
            Debug.Log("FARM_DESKTOP_DAY_PASS: mouse click on the roadside button advanced one day.");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    static Color SoilColor(FarmCareSite bed)
    {
        var block = new MaterialPropertyBlock();
        bed.transform.parent.GetComponentsInChildren<Renderer>().Single(r => r.name == "Soil").GetPropertyBlock(block);
        return block.GetColor("_BaseColor");
    }

    static void Verify()
    {
        SessionState.SetBool(Pending, false);
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            hand = new GameObject("Farm validation ray").AddComponent<XRRayInteractor>();
            var farm = UnityEngine.Object.FindAnyObjectByType<FarmCare>();
            CheckShelfTargets(farm);
            var palm = new GameObject("Harvest validation hand");
            palm.AddComponent<SphereCollider>().isTrigger = true;
            palm.AddComponent<Rigidbody>().isKinematic = true;
            var direct = palm.AddComponent<XRDirectInteractor>();
            VerifyDrop(farm, "Watering Can", -1.5f);
            VerifyDrop(farm, "Hoe", -6f);
            VerifyDrop(farm, "Carrot Seed Packet", -4.5f);
            VerifyDrop(farm, "Compost Pellet", -3f);
            var rack = farm.GetComponentInChildren<FarmSupplyShelf>().transform;
            var west = farm.transform.Find("West Fertilizer Shelf");
            Require(rack.Cast<Transform>().Count(t => t.name == "Shelf") == 1
                && west.Cast<Transform>().Count(t => t.name == "Shelf") == 1, "Each shelf has one tier");
            Require(west.localPosition.x < rack.localPosition.x && west.GetComponentsInChildren<FarmShelfItem>()
                .Count(i => i.name == "Compost Pellet") == 6, "Fertilizer lives on west shelf");
            var trees = farm.transform.Find("Meadow Trees");
            Require(trees.childCount == 9 && trees.GetComponentInChildren<XRBaseInteractable>() == null, "Scenery-only trees");
            foreach (string bin in new[] { "wood crate", "stone crate", "Carrot packets crate", "Tomato packets crate" })
                Require(Mathf.Abs(rack.Find(bin).localPosition.y - 1.05f) < .025f, "Single-tier stock: " + bin);
            Require(rack.localPosition.x > -4 && farm.transform.Find("Day control/Next day") && !rack.Find("Next day"), "Shelf and road control placement");
            var space = farm.GetComponentInChildren<FarmHarvestShelf>();
            var sites = farm.GetComponentsInChildren<FarmCareSite>();
            var beds = sites.Where(s => s.name.Contains("Bed")).ToArray();
            Require(beds.Length == 6, "Expected six beds");
            var bed = beds[0];
            var rock = sites.Single(s => s.name.Contains("Rock"));
            var support = farm.GetComponentsInChildren<XRSimpleInteractable>().First(x => x.name == "Front Support");
            Require(sites.Length == 8 && !farm.GetComponentsInChildren<Transform>().Any(t =>
                t.name == "FIELD JOURNAL" || t.name == "ANIMAL SHELTER" || t.name == "STONE OUTCROP" || t.name.Contains("Tree Station")), "Outdoor stations");
            UseItem(bed, "Carrot Seed Packet");
            Require(farm.Seeds == 6, "Untilled soil consumed a seed");
            var bare = SoilColor(beds[5]);
            var ridges = beds[5].GetComponentsInChildren<Renderer>().Single(r => r.name == "Tilled furrows");
            UseItem(beds[5], "Watering Can");
            Require(!ridges.enabled && SoilColor(beds[5]) == bare, "Unprepared soil rejected water");
            UseItem(beds[5], "Hoe");
            Require(ridges.enabled, "One hoe contact reveals furrows");
            var prepared = SoilColor(beds[5]);
            Press(beds[5], "Soil");
            Require(SoilColor(beds[5]) == prepared, "Selecting soil cannot water it");
            UseItem(beds[5], "Watering Can");
            Require(SoilColor(beds[5]).grayscale < prepared.grayscale * .5f, "Prepared empty bed accepts water");
            Plant(bed);
            Plant(beds[1], "Tomato Seed Packet");
            Plant(beds[2]);
            var shelf = farm.GetComponentInChildren<FarmSupplyShelf>();
            Require(farm.CarrotSeeds == 1 && farm.TomatoSeeds == 2, "Crop-specific seed counts");
            Require(shelf.GetComponentsInChildren<FarmShelfItem>().Count(r => r.name.EndsWith("Seed Packet")) == 3, "Visible packets");
            Require(bed.transform.Find("Model Anchor/Carrot Plants(Clone)") &&
                beds[1].transform.Find("Model Anchor/Tomato Plants(Clone)"), "Packet selects matching plant");
            var dry = SoilColor(bed);
            UseItem(bed, "Watering Can");
            var wet = SoilColor(bed);
            Require(wet.grayscale < dry.grayscale * .5f && SoilColor(beds[1]) == dry, "Only watered soil darkens");
            UseItem(bed, "Watering Can");
            UseItem(beds[1], "Compost Pellet");
            UseItem(beds[1], "Compost Pellet");
            Require(farm.Fertilizer == 5, "One fertilizer per crop");
            Press(farm, "Next day");
            Require(SoilColor(bed) == dry && SoilColor(beds[5]) == prepared, "Beds dry at dawn");
            Require(farm.transform.Find("Day control/Calendar window").GetComponent<TMP_Text>().text == "DAY 2", "Day on road control");
            Require(!PlantTarget(bed).enabled, "A normal crop needs another watered night");
            HandHarvest(beds[1], direct);
            Require(farm.Tomatoes == 2 && farm.TomatoSeeds == 3 && farm.Carrots == 0, "Fertilized dry crop harvestable next morning");
            var carried = CarryProduce(space, "tomato", farm.transform.TransformPoint(new Vector3(-5, 1, 58)));
            farm.RetryDay();
            Require(!carried.gameObject.activeSelf && farm.Crops == 0, "Retry revokes today's delivery including carried produce");
            HandHarvest(beds[1], direct);
            carried = CarryProduce(space, "tomato", farm.transform.TransformPoint(new Vector3(-5, 1, 58)));
            farm.BeginDay(farm.Day);
            Require(farm.Day == 2 && farm.Crops == 2, "Repeated day is idempotent");
            // The road control already advanced the first day. Advance the story clock for the next date.
            farm.NextDay();
            Require(!PlantTarget(bed).enabled && carried.gameObject.activeSelf, "A dry day does not grow a normal crop");
            UseItem(bed, "Watering Can");
            UseItem(beds[2], "Watering Can");
            Require(farm.Crops == 2, "Dry night pauses normal crop");
            farm.BeginDay(farm.Day + 3);
            HandHarvest(bed, direct);
            Require(farm.Carrots == 2 && farm.CarrotSeeds == 2 && farm.Tomatoes == 2, "Two watered nights yield carrots and carrot seed");
            CarryProduce(space, "carrot", farm.transform.TransformPoint(new Vector3(-5, 1, 57)));
            Plant(bed, "Tomato Seed Packet");
            Press(beds[2], "Soil");
            Require(farm.Crops == 4, "Skipped days do not multiply one watering");
            SelectObject(rock.GetComponentInChildren<XRSimpleInteractable>());
            SelectObject(support);
            Require(farm.Wood == 2 && farm.Stone == 0, "Direct shelter repair");
            farm.RetryDay();
            for (int i = 0; i < 3; i++) SelectObject(rock.GetComponentInChildren<XRSimpleInteractable>());
            Require(farm.Stone == 3 && !rock.GetComponentInChildren<Collider>(), "Direct rock depletion");
            for (int i = 0; i < 3; i++) SelectObject(support);
            Require(farm.Wood == 0 && farm.Stone == 0, "All three repairs with shelf timber");
            farm.RetryDay();
            Require(bed.transform.Find("Model Anchor").Cast<Transform>().Single(t => t.gameObject.activeSelf).name == "Carrot Plants(Clone)", "Retry restores the previous crop species");
            Require(farm.Day == 6 && farm.Crops == 2 && farm.Wood == 3 && rock.GetComponentInChildren<Collider>(), "Morning checkpoint");
            Require(carried.gameObject.activeSelf, "Earlier harvest survives retry");
            Debug.Log("FARM_CARE_PLAY_PASS: exposed grab targets, roadside day button, direct-hand harvest, portable kitchen ingredients, rollback, four gravity drops, settled poses, re-grabs, single-level shelves, west fertilizer, decorative trees, carrot and tomato packets, matching harvests and crop retries, real physics contacts, one-touch tilling, raised furrows, reusable watering can, exact stock consumption, invalid soil, watered days, harvest, retry, direct mining and shelter repair.");
            farm.StartCoroutine(VerifyDesktopClick(farm));
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }
}

