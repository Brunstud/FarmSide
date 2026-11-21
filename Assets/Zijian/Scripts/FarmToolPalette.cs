using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class FarmToolPalette : MonoBehaviour, IXRSelectFilter
{
    [SerializeField] Transform choices;
    [SerializeField] XRSimpleInteractable hoeChoice, canChoice;
    [SerializeField] TMP_Text hint;
    [SerializeField] XRGrabInteractable hoe, wateringCan;

    // Coordinates in Outdoor Structure space. The exclusion includes the door apron and cellar.
    [SerializeField] Rect meadow = new Rect(-24, 51, 48, 40);
    [SerializeField] Rect house = new Rect(-7.7f, 75.45f, 15.4f, 12.9f);
    InputAction toggle;
    Transform head, wrist, right;
    XRBaseInputInteractor selectingHand;
    XRGrabInteractable requested;
    XRSimpleInteractable selectedChoice;
    XRBaseInteractor[] rightInteractors;

    void Awake()
    {
        toggle = new InputAction("Farm tool palette", InputActionType.Button, "<XRController>{LeftHand}/primaryButton");
        choices.gameObject.SetActive(false);
        hoeChoice.selectFilters.Add(this);
        canChoice.selectFilters.Add(this);
        hoeChoice.selectEntered.AddListener(ChooseHoe);
        canChoice.selectEntered.AddListener(ChooseCan);
    }

    void OnEnable() => toggle.Enable();
    void OnDisable()
    {
        toggle.Disable();
        Close();
    }

    void OnDestroy()
    {
        toggle.Dispose();
    }

    void Update()
    {
        if (toggle.WasPressedThisFrame())
        {
            if (choices.gameObject.activeSelf) Close();
            else if (FindHands() && InFarm())
            {
                PositionChoices();
                hint.text = "Grip a tool with your right hand";
                choices.gameObject.SetActive(true);
            }
        }
        if (!choices.gameObject.activeSelf) return;
        if (!InFarm()) Close();
        else PositionChoices();
    }

    bool FindHands()
    {
        // Main owns the player when the additive outdoor Editor test rig is also loaded.
        var main = SceneManager.GetSceneByName("Main");
        XROrigin origin = null;
        if (main.isLoaded)
        {
            foreach (var obj in main.GetRootGameObjects())
            {
                origin = obj.GetComponentInChildren<XROrigin>();
                if (origin && origin.isActiveAndEnabled) break;
                origin = null;
            }
        }
        else if (Camera.main) origin = Camera.main.GetComponentInParent<XROrigin>();
        if (!origin || !origin.Camera || !origin.CameraFloorOffsetObject) return false;
        head = origin.Camera.transform;
        var offset = origin.CameraFloorOffsetObject.transform;
        wrist = offset.Find("Left Controller");
        right = offset.Find("Right Controller");
        if (!wrist || !right) return false;
        rightInteractors = right.GetComponentsInChildren<XRBaseInteractor>(true);
        var grip = right.GetComponentInChildren<NearFarInteractor>();
        if (grip && grip.interactionManager)
            hoeChoice.interactionManager = canChoice.interactionManager = grip.interactionManager;
        return true;
    }

    public bool canProcess => isActiveAndEnabled;
    public bool Process(IXRSelectInteractor hand, IXRSelectInteractable choice) =>
        hand is XRBaseInputInteractor && right && hand.transform.IsChildOf(right) && InFarm();

    bool InFarm()
    {
        if (!head || !head.gameObject.activeInHierarchy || !wrist || !right) return false;
        var local = transform.root.InverseTransformPoint(head.position);
        var footprint = new Vector2(local.x, local.z);
        return local.y >= 0 && local.y < 5 && meadow.Contains(footprint) && !house.Contains(footprint);
    }

    void PositionChoices()
    {
        var pos = wrist.position + head.up * .12f + head.forward * .07f;
        choices.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - head.position, head.up));
    }

    void ChooseHoe(SelectEnterEventArgs args) => Request(args, hoeChoice, hoe);
    void ChooseCan(SelectEnterEventArgs args) => Request(args, canChoice, wateringCan);

    void Request(SelectEnterEventArgs args, XRSimpleInteractable choice, XRGrabInteractable tool)
    {
        if (!choices.gameObject.activeInHierarchy || !InFarm() ||
            !(args.interactorObject is XRBaseInputInteractor hand) || !hand.transform.IsChildOf(right)) return;
        selectingHand = hand;
        selectedChoice = choice;
        requested = tool;
    }

    // Complete the handoff after XRI finishes processing the original selection.
    void LateUpdate()
    {
        if (!requested) return;
        var tool = requested;
        var hand = selectingHand;
        var choice = selectedChoice;
        requested = null;
        if (!InFarm()) { Close(); return; }
        if (!hand || !hand.IsSelecting(choice)) return;
        foreach (var interactor in rightInteractors)
            foreach (var held in interactor.interactablesSelected)
                if (!ReferenceEquals(held, choice))
                {
                    hint.text = "Release your held item first";
                    return;
                }
        if (tool.isSelected)
        {
            hint.text = "That tool is already held";
            return;
        }
        var manager = hand.interactionManager;
        manager.SelectExit((IXRSelectInteractor)hand, choice);
        // Start the grab at the wrist. Easing a selected hoe across the field could till beds on its way.
        var grip = hand.GetAttachTransform(tool);
        var attach = tool.attachTransform ? tool.attachTransform : tool.transform;
        var rotation = grip.rotation * Quaternion.Inverse(attach.rotation);
        var position = grip.position - rotation * (attach.position - tool.transform.position);
        var body = tool.GetComponent<Rigidbody>();
        body.position = position;
        body.rotation = rotation * tool.transform.rotation;
        tool.transform.SetPositionAndRotation(position, body.rotation);
        manager.SelectEnter((IXRSelectInteractor)hand, tool);
        if (hand.IsSelecting(tool))
        {
            FarmActionAudio.Play(FarmActionAudio.Cue.Equip, tool, grip.position);
            Close();
        }
    }

    void Close()
    {
        requested = null;
        selectingHand = null;
        selectedChoice = null;
        choices.gameObject.SetActive(false);
    }
}
