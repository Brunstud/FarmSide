using System;
using System.Collections;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public static class FarmPalettePlayValidation
{
    const string Pending = "FarmSide.ValidatePalette";

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorSceneManager.OpenScene("Assets/Yunfan/Scenes/Yunfan_Indoor.unity", OpenSceneMode.Additive);
        EditorSceneManager.OpenScene("Assets/Shicheng/Scenes/Shicheng_NPC.unity", OpenSceneMode.Additive);
        EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity", OpenSceneMode.Additive);
        void OnlyMain<T>() where T : Component
        {
            var matches = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include);
            Require(matches.Length == 1 && matches[0].gameObject.scene.path == "Assets/Scenes/Main.unity",
                "Expected exactly one " + typeof(T).Name + " across all scenes, owned by Main");
        }
        OnlyMain<XROrigin>();
        OnlyMain<AudioListener>();
        OnlyMain<UnityEngine.EventSystems.EventSystem>();
        Debug.Log("R2_SHARED_XR_PASS");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            EditorApplication.delayCall += () =>
            {
                var palette = UnityEngine.Object.FindAnyObjectByType<FarmToolPalette>();
                palette.StartCoroutine(Verify());
            };
        };
    }

    static void Require(bool pass, string reason)
    {
        if (!pass) throw new InvalidOperationException(reason);
    }

    static IEnumerator Verify()
    {
        var checks = Exercise();
        while (true)
        {
            bool more;
            try { more = checks.MoveNext(); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); yield break; }
            if (!more) break;
            yield return checks.Current;
        }
        Debug.Log("FARM_PALETTE_PASS: combined rig, physical tools, doorway and indoor input.");
        EditorApplication.Exit(0);
    }

    static IEnumerator Exercise()
    {
        var palette = UnityEngine.Object.FindAnyObjectByType<FarmToolPalette>();
        var menu = palette.transform.Find("Tool choices");
        var main = SceneManager.GetSceneByName("Main");
        var rig = main.GetRootGameObjects().SelectMany(obj => obj.GetComponentsInChildren<XROrigin>()).Single();
        var farm = palette.transform.root;
        var hand = rig.CameraFloorOffsetObject.transform.Find("Right Controller").GetComponentInChildren<NearFarInteractor>();
        // Set hand poses explicitly in batch mode, which also has the editor simulator's pose devices.
        var rightController = rig.CameraFloorOffsetObject.transform.Find("Right Controller");
        rightController.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>().enabled = false;
        var left = InputSystem.AddDevice<XRSimulatedController>();
        var right = InputSystem.AddDevice<XRSimulatedController>();
        InputSystem.SetDeviceUsage(left, CommonUsages.LeftHand);
        InputSystem.SetDeviceUsage(right, CommonUsages.RightHand);
        XRSimulatedControllerState Pose() => new XRSimulatedControllerState
        {
            isTracked = true, trackingState = 3, devicePosition = new Vector3(.2f, 1.2f, .3f),
            deviceRotation = Quaternion.identity
        };
        void MoveHead(Vector3 position)
        {
            rig.MoveCameraToWorldLocation(position);
            UnityEngine.Object.FindAnyObjectByType<FarmSimulatorCollision>().ResetCollisionPose();
            Physics.SyncTransforms();
        }
        void X(bool down) => InputSystem.QueueStateEvent(left, Pose().WithButton(ControllerButton.PrimaryButton, down));
        var rightPosition = Pose().devicePosition;
        void Grip(bool down, bool trigger = false)
        {
            var pose = Pose().WithButton(ControllerButton.GripButton, down);
            pose.devicePosition = rightPosition;
            pose = pose.WithButton(ControllerButton.TriggerButton, trigger);
            pose.trigger = trigger ? 1 : 0;
            pose.grip = down ? 1 : 0;
            InputSystem.QueueStateEvent(right, pose);
        }
        X(false); Grip(false); yield return null; yield return null;
        MoveHead(farm.TransformPoint(new Vector3(-7, 1.6f, 62)));
        // The starter rig uses a wildcard solely to locate the left haptic output device.
        var bound = InputSystem.ListEnabledActions().Where(a => a.controls.Contains(left.primaryButton))
            .Where(a => !(a.actionMap?.name == "XRI Left" && a.name == "Haptic Device" &&
                a.bindings.All(b => b.effectivePath == "<XRController>{LeftHand}/*"))).ToArray();
        // Finale registers its own button and gates its response on the held flashlight.
        Require(bound.Count(a => a.name == "Farm tool palette") == 1 &&
            bound.All(a => a.name == "Farm tool palette" || a.name == "FlashlightLeftPrimary"),
            "Unexpected enabled left X bindings: " + string.Join(", ", bound.Select(a => a.ToString())));
        Require(!menu.gameObject.activeSelf, "Palette starts closed");
        foreach (var name in new[] { "Hoe", "Watering can" })
        {
            X(true); yield return null; yield return null;
            Require(menu.gameObject.activeSelf, "Left X opens wrist choices outdoors");
            X(false); yield return null;
            var choice = menu.Find(name + " tile").GetComponent<XRSimpleInteractable>();
            var tool = farm.GetComponentsInChildren<XRGrabInteractable>().Single(g =>
                string.Equals(g.name, name, StringComparison.OrdinalIgnoreCase));
            var originalToolCount = UnityEngine.Object.FindObjectsByType<FarmShelfItem>(FindObjectsInactive.Include).Length;
            rightController.position += choice.transform.position - hand.transform.position;
            Physics.SyncTransforms();
            rightPosition = rig.CameraFloorOffsetObject.transform.InverseTransformPoint(choice.transform.position);
            Grip(false); yield return null; yield return new WaitForFixedUpdate(); yield return null;
            Grip(true); yield return null;
            yield return null; yield return null;
            Require(!menu.gameObject.activeSelf && hand.IsSelecting(tool), "Palette equips the existing " + name);
            Require(Vector3.Distance(tool.GetAttachTransform(hand).position, hand.GetAttachTransform(tool).position) < .15f,
                "Equipped tool is at the hand");
            Require(UnityEngine.Object.FindObjectsByType<FarmShelfItem>(FindObjectsInactive.Include).Length == originalToolCount,
                "Palette uses the original tool instance");
            Grip(false); yield return null; yield return null;
            Require(!tool.isSelected && tool.GetComponent<Rigidbody>().useGravity, "Normal grip release drops " + name);
            rightPosition = new Vector3(.35f, 1, .6f);
            rightController.localPosition = rightPosition;
            Grip(false); yield return null;
        }

        MoveHead(new Vector3(0, 1.6f, -7));
        X(true); yield return null; yield return null;
        Require(menu.gameObject.activeSelf, "Farm side of house door permits tools");
        X(false); yield return null;
        MoveHead(new Vector3(0, 1.6f, -5.8f)); yield return null; yield return null;
        Require(!menu.gameObject.activeSelf, "Crossing front doorway closes an open palette");
        var spray = UnityEngine.Object.FindAnyObjectByType<Yunfan.SprayBottle>().GetComponent<XRGrabInteractable>();
        int sprays = 0;
        spray.activated.AddListener(_ => sprays++);
        Grip(true); yield return null;
        hand.interactionManager.SelectEnter((IXRSelectInteractor)hand, spray);
        X(true); yield return null; yield return null;
        Require(!menu.gameObject.activeSelf && hand.IsSelecting(spray) && sprays == 0,
            "Indoor X leaves the held spray bottle alone");
        Grip(true, true); yield return null; yield return null;
        Require(hand.IsSelecting(spray) && sprays == 1, "Indoor trigger still activates the spray bottle");
        Grip(false); yield return null;
        X(false); yield return null;
        MoveHead(new Vector3(4, -1.3f, -3)); X(true); yield return null; yield return null;
        Require(!menu.gameObject.activeSelf, "Cellar cannot open palette");
        // Exercise the stock right-stick sector, ray, reticle and provider in the combined scene.
        var area = farm.GetComponentInChildren<OutdoorTeleportArea>();
        var ray = rightController.GetComponentsInChildren<XRRayInteractor>(true).Single(r => r.name == "Teleport Interactor");
        var visual = ray.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals.XRInteractorLineVisual>();
        void Stick(Vector2 value)
        {
            var pose = Pose();
            pose.primary2DAxis = value;
            InputSystem.QueueStateEvent(right, pose);
        }
        MoveHead(farm.TransformPoint(new Vector3(0, 1.6f, 61)));
        rightController.SetPositionAndRotation(rig.Camera.transform.position + new Vector3(.25f, -.3f, .45f),
            Quaternion.Euler(45, 0, 0));
        Physics.SyncTransforms();
        Stick(Vector2.up);
        for (int i = 0; i < 16; ++i) yield return null;
        var hasHit = ray.TryGetCurrent3DRaycastHit(out var landing);
        Require(ray.isActiveAndEnabled && visual && visual.isActiveAndEnabled && hasHit && ray.IsSelecting(area),
            "Stock teleport preview must select meadow; ray=" + ray.isActiveAndEnabled + " hit=" + landing.collider +
            " at=" + landing.point + " camera=" + rig.Camera.transform.position + " manager=" + (area.interactionManager == ray.interactionManager));
        var before = rig.Camera.transform.position;
        Require(Vector2.Distance(new Vector2(before.x, before.z), new Vector2(landing.point.x, landing.point.z)) > .5f,
            "Preview a distinct destination");
        Stick(Vector2.zero);
        for (int i = 0; i < 8; ++i) yield return null;
        var landed = rig.Camera.transform.position;
        Require(Vector2.Distance(new Vector2(landed.x, landed.z), new Vector2(landing.point.x, landing.point.z)) < .2f,
            "Stick release lands at preview");
        MoveHead(before);
        rightController.SetPositionAndRotation(before + new Vector3(.25f, -.3f, .45f), Quaternion.Euler(45, 0, 0));
        Stick(Vector2.up);
        for (int i = 0; i < 12; ++i) yield return null;
        Require(ray.IsSelecting(area) && ray.TryGetCurrent3DRaycastHit(out landing), "Second meadow preview");
        // A short solid prop beside the ray intrudes into the player's landing footprint.
        var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.localScale = new Vector3(.2f, .45f, .2f);
        obstacle.transform.position = landing.point + new Vector3(.24f, .225f, 0);
        Physics.SyncTransforms();
        for (int i = 0; i < 3; ++i) yield return null;
        Require(!area.IsSelectableBy((IXRSelectInteractor)ray), "Occupied landing must invalidate the preview");
        Stick(Vector2.zero);
        for (int i = 0; i < 8; ++i) yield return null;
        Require(Vector2.Distance(new Vector2(before.x, before.z),
            new Vector2(rig.Camera.transform.position.x, rig.Camera.transform.position.z)) < .08f, "Moved onto an occupied landing");
        UnityEngine.Object.Destroy(obstacle);
        foreach (var local in new[] { new Vector3(0, 1.6f, 79), new Vector3(9, 1.6f, 63.4f), new Vector3(22, 1.6f, 63.9f) })
        {
            MoveHead(farm.TransformPoint(local));
            rightController.position = rig.Camera.transform.position + new Vector3(.25f, -.3f, .45f);
            Physics.SyncTransforms();
            Stick(Vector2.up);
            for (int i = 0; i < 8; ++i) yield return null;
            bool inPen = local.x > 0;
            Require(ray.IsSelecting(area) == inPen, "Unexpected teleport preview at " + local + "; hit " + (ray.TryGetCurrent3DRaycastHit(out var penHit) ? penHit.collider.name + " at " + penHit.point : "none"));
            var startPosition = rig.Camera.transform.position;
            Stick(Vector2.zero);
            for (int i = 0; i < 8; ++i) yield return null;
            if (inPen) yield return new WaitForSeconds(.4f);
            float moved = Vector2.Distance(new Vector2(startPosition.x, startPosition.z),
                new Vector2(rig.Camera.transform.position.x, rig.Camera.transform.position.z));
            Require(inPen ? moved >= .08f : moved < .08f, "Unexpected teleport movement at " + local + " from " + startPosition + " to " + rig.Camera.transform.position);
        }
        Debug.Log("FARM_TELEPORT_PASS: right stick previews and lands at meadow hit; house rejected and clear paddock accepted.");
        InputSystem.RemoveDevice(right);
        InputSystem.RemoveDevice(left);
    }
}
