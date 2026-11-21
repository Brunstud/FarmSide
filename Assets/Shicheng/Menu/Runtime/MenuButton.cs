using System;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace FarmSide.Menu
{
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class MenuButton : MonoBehaviour
    {
        public enum Command { Start, Settings, Credits, Quit, Back, ToggleCreditsPause, FarmLife }

        [SerializeField] Command command;
        [SerializeField] TMP_Text label;
        [SerializeField] Transform face;
        [SerializeField] Renderer faceRenderer;
        [SerializeField] Material restMaterial, hoverMaterial, pressedMaterial;

        XRSimpleInteractable interactable;
        float pressedUntil;

        public event Action<MenuButton> HoverChanged;
        public event Action<MenuButton> Selected;
        public Command ButtonCommand => command;
        public bool IsHovered => isActiveAndEnabled && interactable != null && interactable.isHovered;

        public void Configure(Command action, TMP_Text text, Renderer renderer, Material rest,
            Material hover, Material pressed)
        {
            command = action;
            label = text;
            face = text.transform.parent;
            faceRenderer = renderer;
            restMaterial = rest;
            hoverMaterial = hover;
            pressedMaterial = pressed;
        }

        internal void SetCommand(Command value, string text)
        {
            command = value;
            SetLabel(text);
        }

        public void SetLabel(string text) => label.text = text;

        public void SetInputEnabled(bool enabled)
        {
            if (interactable == null) interactable = GetComponent<XRSimpleInteractable>();
            interactable.enabled = enabled;
            if (!enabled) SetAppearance(restMaterial, 0f);
        }

        void Awake() => interactable = GetComponent<XRSimpleInteractable>();

        void OnEnable()
        {
            interactable.firstHoverEntered.AddListener(OnHoverEntered);
            interactable.lastHoverExited.AddListener(OnHoverExited);
            interactable.selectEntered.AddListener(OnSelected);
            interactable.selectExited.AddListener(OnReleased);
            RefreshAppearance();
        }

        void OnDisable()
        {
            interactable.firstHoverEntered.RemoveListener(OnHoverEntered);
            interactable.lastHoverExited.RemoveListener(OnHoverExited);
            interactable.selectEntered.RemoveListener(OnSelected);
            interactable.selectExited.RemoveListener(OnReleased);
            pressedUntil = 0f;
            SetAppearance(restMaterial, 0f);
        }

        void Update()
        {
            if (pressedUntil <= 0f || Time.unscaledTime < pressedUntil) return;
            pressedUntil = 0f;
            RefreshAppearance();
        }

        public void ShowPress(float duration)
        {
            pressedUntil = Time.unscaledTime + duration;
            RefreshAppearance();
        }

        void OnHoverEntered(HoverEnterEventArgs args) => OnHoverChanged();
        void OnHoverExited(HoverExitEventArgs args) => OnHoverChanged();
        void OnReleased(SelectExitEventArgs args) => RefreshAppearance();

        void OnSelected(SelectEnterEventArgs args)
        {
            RefreshAppearance();
            Selected?.Invoke(this);
        }

        void OnHoverChanged()
        {
            RefreshAppearance();
            HoverChanged?.Invoke(this);
        }

        void RefreshAppearance()
        {
            if (interactable.isSelected || pressedUntil > 0f)
                SetAppearance(pressedMaterial, 0.005f);
            else
                SetAppearance(IsHovered ? hoverMaterial : restMaterial, 0f);
        }

        void SetAppearance(Material material, float inset)
        {
            faceRenderer.sharedMaterial = material;
            face.localPosition = Vector3.forward * inset;
        }
    }
}
