using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit;

// Temporary day control for the standalone outdoor scene and the additive farm.
public sealed class FarmDayButton : MonoBehaviour
{
    [SerializeField] FarmCare farm;
    [SerializeField] XRSimpleInteractable button;
    [SerializeField] bool resetOutdoorItems;
    int lastPressFrame = -1;

    bool mouseWasDown;

    void OnEnable()
    {
        button.selectEntered.AddListener(Select);
        mouseWasDown = Mouse.current?.leftButton.isPressed ?? false;
    }

    void OnDisable() => button.selectEntered.RemoveListener(Select);
    void Select(SelectEnterEventArgs args) => Press();

    void Update()
    {
        var mouse = Mouse.current;
        bool down = mouse?.leftButton.isPressed ?? false;
        bool clicked = down && !mouseWasDown;
        mouseWasDown = down;
        if (!clicked) return;
        var camera = Camera.main;
        if (!camera) camera = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>()?.Camera;
        if (camera && Physics.Raycast(camera.ScreenPointToRay(mouse.position.ReadValue()), out var hit)
            && button.colliders.Contains(hit.collider)) Press();
    }

    void Press()
    {
        // The simulator may send a mouse and XR selection for the same click.
        if (lastPressFrame == Time.frameCount) return;
        lastPressFrame = Time.frameCount;
        if (resetOutdoorItems)
        {
            farm.ResetOutdoorItems();
            farm.ShowRecovery("Outdoor items returned.", button.transform.position);
        }
        else farm.NextDay();
    }
}
