using System;
using System.Linq;
using UnityEngine.AI;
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

    static void VerifyExpandedPen(FarmCare farm)
    {
        var root = farm.transform.root;
        var pen = root.Find("Animal Area");
        var ground = pen.Find("Paddock Ground").GetComponent<Renderer>().bounds;
        Require(Mathf.Abs(ground.size.x * ground.size.z - 240f) < .1f, "Animal pen covers 240 square metres");

        bool Outside(Bounds bounds, float margin) =>
            bounds.max.x + margin < ground.min.x || bounds.min.x - margin > ground.max.x ||
            bounds.max.z + margin < ground.min.z || bounds.min.z - margin > ground.max.z;

        var pile = farm.GetComponentsInChildren<FarmCareSite>().Single(s => s.name == "Fallen log pile");
        var spots = new SerializedObject(pile).FindProperty("logSpots");
        var rocks = farm.GetComponentsInChildren<FarmCareSite>().Where(s => s.name.StartsWith("Farm Rock Station"))
            .SelectMany(s => s.GetComponentsInChildren<Collider>()).ToArray();
        for (int i = 0; i < spots.arraySize; i++)
        {
            var pos = pile.transform.TransformPoint(spots.GetArrayElementAtIndex(i).vector3Value);
            var clearance = new Bounds(pos, new Vector3(1.4f, .4f, 1.4f));
            Require(Outside(clearance, .15f), "Log spawn overlaps animal pen: " + pos);
            Require(rocks.All(r => !r.bounds.Intersects(clearance)), "Log spawn overlaps an outcrop: " + pos);
        }
        Require(rocks.All(r => Outside(r.bounds, .15f)), "Rock inside animal fence");
        foreach (var tree in farm.transform.Find("Meadow Trees").GetComponentsInChildren<Renderer>())
            Require(Outside(tree.bounds, .1f), "Maple overlaps the fence: " + tree.bounds.center);
        foreach (string path in new[] { "Cross Path", "Animal Yard Path", "Main Farm Path", "East Exit Trail" })
        {
            var lane = root.GetComponentsInChildren<Renderer>().Single(r => r.name == path);
            Require(Outside(lane.bounds, .11f), "Fence encroaches on " + path);
        }

        var hinge = root.GetComponentsInChildren<FarmGateMotion>().Single(g => g.name == "Side Outside-Only Gate").Hinge;
        var panels = hinge.GetComponentsInChildren<Renderer>();
        var rails = pen.GetComponentsInChildren<Renderer>().Where(r => r.transform.parent.name == "Fence Run").ToArray();
        Require(panels.Length > 0 && rails.Length > 0, "Side door and fence geometry present");
        var originalRotation = hinge.localRotation;
        try
        {
            for (int angle = 0; angle <= 90; ++angle)
            {
                hinge.localRotation = Quaternion.Euler(0, -angle, 0);
                foreach (var panel in panels)
                {
                    var clearance = panel.bounds;
                    clearance.Expand(.4f);
                    Require(rails.All(rail => !clearance.Intersects(rail.bounds)),
                        "Side door has less than 20 cm of fence clearance at " + angle + " degrees");
                }
            }
        }
        finally { hinge.localRotation = originalRotation; }

        var entry = root.Find("Integration Anchors/Animal Yard Entrance").position;
        var approach = entry - root.forward * 1.4f + root.up;
        Require(!Physics.SphereCast(approach, .32f, root.forward, out _, 2.4f, ~0, QueryTriggerInteraction.Ignore),
            "Animal gate admits a person from the road");
        for (float x = ground.min.x + .5f; x < ground.max.x; x += 1f)
            for (float z = ground.min.z + .5f; z < ground.max.z; z += 1f)
                Require(!NavMesh.SamplePosition(new Vector3(x, ground.max.y, z), out _, .18f, NavMesh.AllAreas),
                    "Animal yard excluded from the outdoor NavMesh");
    }

    static void VerifyAnimalMotion(FarmCare farm)
    {
        var animals = farm.transform.root.GetComponentsInChildren<Animator>().Where(a =>
            a.runtimeAnimatorController && a.runtimeAnimatorController.name.EndsWith(" pasture")).ToArray();
        Require(animals.Length == 3, "Animated cow and two sheep in the outdoor pen");
        foreach (var animal in animals)
        {
            animal.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var skin = animal.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones = skin.bones;
            var clip = animal.runtimeAnimatorController.animationClips.Single(c =>
                c.name.EndsWith(animal.name == "Cow" ? "|WalkSlow" : "|Jump"));
            string state = clip.name.Split('|').Last();
            animal.Play(state, 0, .13f);
            animal.Update(0);
            var before = bones.Select(b => b.localRotation).ToArray();
            animal.Update(clip.length * .31f);
            Require(bones.Where((b, i) => Quaternion.Angle(b.localRotation, before[i]) > 1f).Any(),
                animal.name + " movement clip animates the skinned model");
        }
    }

    static void VerifyCowWandering(FarmCare farm)
    {
        var cow = farm.transform.root.GetComponentInChildren<FarmCowWalk>();
        var pen = cow.transform.parent.Find("Paddock Ground");
        var body = cow.GetComponent<BoxCollider>();
        var random = UnityEngine.Random.state;
        UnityEngine.Random.InitState(417);
        var headings = new System.Collections.Generic.HashSet<int>();
        for (int i = 0; i < 5000; i++)
        {
            var previous = cow.transform.position;
            cow.SendMessage("Advance", .1f);
            var step = pen.InverseTransformDirection(cow.transform.position - previous);
            if (step.sqrMagnitude < .000001f) continue;
            float angle = Mathf.Atan2(step.x, step.z) * Mathf.Rad2Deg;
            int heading = Mathf.RoundToInt(angle / 45f);
            Require(Mathf.Abs(Mathf.DeltaAngle(angle, heading * 45f)) < .1f, "Cow walks along a compass heading");
            headings.Add((heading + 8) % 8);
            Physics.SyncTransforms();
            var center = cow.transform.TransformPoint(body.center);
            var hits = Physics.OverlapBox(center, body.size * .49f, cow.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            Require(hits.All(c => c.transform.IsChildOf(cow.transform)), "Cow clears the shelter, animals and pen fixtures");
            var pos = pen.InverseTransformPoint(cow.transform.position);
            Require(Mathf.Abs(pos.x) < .5f && Mathf.Abs(pos.z) < .5f, "Cow stays inside the yard");
        }
        UnityEngine.Random.state = random;
        Require(headings.Count == 8, "Cow demonstrated all eight walking directions");
        Debug.Log("COW_WANDER_PASS: eight headings and obstacle clearance across 500 simulated seconds.");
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
            VerifyExpandedPen(farm);
            VerifyAnimalMotion(farm);
            VerifyCowWandering(farm);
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
            var pile = sites.Single(s => s.name.Contains("Fallen log pile"));
            var logs = pile.GetComponentsInChildren<XRSimpleInteractable>();
            int VisibleUnits(string bin) => rack.Find(bin + " crate").GetComponentsInChildren<Renderer>()
                .Count(r => r.name == bin + " unit");
            Require(farm.Wood == 0 && farm.Stone == 0 && VisibleUnits("wood") == 0 && VisibleUnits("stone") == 0,
                "Both material crates start empty");
            var initial = logs.Select(l => l.transform.position).ToArray();
            Require(initial.Length == 20 && initial.All(pos => initial.Count(other => Vector3.Distance(pos, other) < 3) == 1),
                "Logs occupy separate meadow locations");
            var rocks = sites.Where(s => s.name.StartsWith("Farm Rock Station")).ToArray();
            Require(rocks.Length == 5, "Five independent mineable outcrops");
            var rock = rocks[0];
            var outcrop = rock.GetComponentInChildren<XRSimpleInteractable>();
            Require(outcrop.colliders.Count == 3 && outcrop.colliders.All(c => c is MeshCollider face
                && face.sharedMesh == face.GetComponent<MeshFilter>().sharedMesh), "Each outcrop slab has matching mining geometry");
            Physics.SyncTransforms();
            var crown = outcrop.colliders.OrderByDescending(c => c.bounds.max.y).First();
            var ray = new Ray(crown.bounds.center + Vector3.up * 2f, Vector3.down);
            Require(Physics.Raycast(ray, out var hit, 3f) && outcrop.colliders.Contains(hit.collider),
                "Outcrop surface is reachable by the mining ray");
            Require(rack.Find("stone crate").GetComponentsInChildren<MeshFilter>(true)
                .Count(f => f.name == "stone unit" && f.sharedMesh.name == "Chipped fieldstone") == 9,
                "Collected stone uses the chipped stone model");
            var support = farm.GetComponentsInChildren<XRSimpleInteractable>().First(x => x.name == "Front Support");
            Require(sites.Length == 13 && !farm.GetComponentsInChildren<Transform>().Any(t =>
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
            var leaf = bed.GetComponentsInChildren<Transform>().First(t => t.name == "Carrot frond");
            var upright = leaf.localRotation;
            var compost = beds[1].transform.Find("Compost flecks").gameObject;
            Require(!compost.activeSelf, "Untreated bed has no compost");
            var dry = SoilColor(bed);
            UseItem(bed, "Watering Can");
            var wet = SoilColor(bed);
            Require(wet.grayscale < dry.grayscale * .5f && SoilColor(beds[1]) == dry, "Only watered soil darkens");
            UseItem(bed, "Watering Can");
            UseItem(beds[1], "Compost Pellet");
            UseItem(beds[1], "Compost Pellet");
            Require(compost.activeSelf && farm.Fertilizer == 5, "One fertilizer per crop");
            Press(farm, "Next day");
            Require(SoilColor(bed) == dry && SoilColor(beds[5]) == prepared, "Beds dry at dawn");
            Require(farm.transform.Find("Day control/Calendar window").GetComponent<TMP_Text>().text == "DAY 2", "Day on road control");
            Require(!PlantTarget(bed).enabled, "A normal crop needs another watered night");
            HandHarvest(beds[1], direct);
            Require(farm.Tomatoes == 2 && farm.TomatoSeeds == 3 && farm.Carrots == 0, "Fertilized dry crop harvestable next morning");
            Require(!compost.activeSelf, "Harvest clears compost");
            var carried = CarryProduce(space, "tomato", farm.transform.TransformPoint(new Vector3(-5, 1, 58)));
            farm.RetryDay();
            Require(!carried.gameObject.activeSelf && farm.Crops == 0, "Retry revokes today's delivery including carried produce");
            HandHarvest(beds[1], direct);
            carried = CarryProduce(space, "tomato", farm.transform.TransformPoint(new Vector3(-5, 1, 58)));
            farm.BeginDay(farm.Day);
            Require(farm.Day == 2 && farm.Crops == 2, "Repeated day is idempotent");
            // The road control already advanced the first day. Advance the story clock for the next date.
            farm.NextDay();
            Require(Quaternion.Angle(leaf.localRotation, upright) > 30f, "Missed watering wilts leaves independently of height");
            Require(!PlantTarget(bed).enabled && carried.gameObject.activeSelf, "A dry day does not grow a normal crop");
            UseItem(bed, "Watering Can");
            Require(Quaternion.Angle(leaf.localRotation, upright) < .1f, "Water restores leaf posture");
            UseItem(beds[2], "Watering Can");
            Require(farm.Crops == 2, "Dry night pauses normal crop");
            farm.BeginDay(farm.Day + 3);
            HandHarvest(bed, direct);
            Require(farm.Carrots == 2 && farm.CarrotSeeds == 2 && farm.Tomatoes == 2, "Two watered nights yield carrots and carrot seed");
            CarryProduce(space, "carrot", farm.transform.TransformPoint(new Vector3(-5, 1, 57)));
            Plant(bed, "Tomato Seed Packet");
            Press(beds[2], "Soil");
            Require(farm.Crops == 4, "Skipped days do not multiply one watering");
            SelectObject(support);
            SelectObject(logs[1]);
            Require(farm.Wood == 1 && farm.Stone == 0 && VisibleUnits("wood") == 1 && !logs[1].gameObject.activeSelf, "First log yields one timber");
            SelectObject(rock.GetComponentInChildren<XRSimpleInteractable>());
            Require(farm.Stone == 1 && VisibleUnits("stone") == 1, "First mining action yields one stone");
            SelectObject(support);
            Require(farm.Wood == 0 && farm.Stone == 0, "Shelter repair spends collected materials");
            farm.RetryDay();
            Require(bed.transform.Find("Model Anchor").Cast<Transform>().Single(t => t.gameObject.activeSelf).name == "Carrot Plants(Clone)",
                "Retry restores the previous crop species");
            Require(farm.Day == 6 && farm.Crops == 2 && rock.GetComponentInChildren<Collider>(), "Morning checkpoint");
            Require(logs.All(l => l.gameObject.activeSelf) && farm.Wood == 0, "Retry restores today's logs and stock");
            for (int i = 0; i < 10; i++)
            {
                SelectObject(logs[i]);
                SelectObject(rocks[i / 3].GetComponentInChildren<XRSimpleInteractable>());
                int quantity = i + 1;
                Require(farm.Wood == quantity && farm.Stone == quantity
                    && VisibleUnits("wood") == Mathf.Min(quantity, 9) && VisibleUnits("stone") == Mathf.Min(quantity, 9),
                    "Each crate shows its exact stock up to nine: " + quantity);
            }
            SelectObject(support);
            Require(farm.Wood == 9 && farm.Stone == 9 && VisibleUnits("wood") == 9 && VisibleUnits("stone") == 9,
                "Spending the tenth unit keeps nine models on display");
            SelectObject(support);
            Require(farm.Wood == 8 && farm.Stone == 8 && VisibleUnits("wood") == 8 && VisibleUnits("stone") == 8,
                "Eight remaining resources show eight models");
            farm.RetryDay();
            foreach (var log in logs) SelectObject(log);
            foreach (var site in rocks)
                for (int hitIndex = 0; hitIndex < 3; hitIndex++) SelectObject(site.GetComponentInChildren<XRSimpleInteractable>());
            Require(farm.Wood == 20 && farm.Stone == 15 && rocks.All(site => !site.GetComponentInChildren<Collider>()),
                "Twenty logs and five three-hit outcrops can be fully collected");
            for (int i = 0; i < 3; i++) SelectObject(support);
            Require(farm.Wood == 17 && farm.Stone == 12 && carried.gameObject.activeSelf, "Three repairs use earned materials");
            Plant(beds[4], "Tomato Seed Packet");
            var tomatoLeaf = beds[4].GetComponentsInChildren<Transform>().First(t => t.name == "Leaf");
            var tomatoUpright = tomatoLeaf.localRotation;
            farm.NextDay();
            var returned = logs.Single(l => l.gameObject.activeSelf);
            var returnedPosition = returned.transform.position;
            Require(initial.All(p => Vector3.Distance(p, returnedPosition) > 3), "One log regrows in a new spot at dawn");
            SelectObject(returned);
            Require(farm.Wood == 18, "Regrown log can be collected");
            Require(Quaternion.Angle(tomatoLeaf.localRotation, tomatoUpright) > 30f, "A dry tomato wilts");
            UseItem(beds[4], "Watering Can");
            Require(Quaternion.Angle(tomatoLeaf.localRotation, tomatoUpright) < .1f, "Water revives tomato foliage");
            farm.RetryDay();
            Require(logs.Single(l => l.gameObject.activeSelf) == returned && returned.transform.position == returnedPosition
                && farm.Wood == 17, "Retry restores the same morning spawn without rerolling");
            Require(Quaternion.Angle(tomatoLeaf.localRotation, tomatoUpright) > 30f, "Retry restores wilted morning foliage");
            Debug.Log("FARM_CARE_MODELS_PASS: log harvest, shelf timber, compost, wilt and recovery, day retry and animated animal bones.");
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

