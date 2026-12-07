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
        public enum Command { Start, Settings, Credits, Quit, Back, ToggleCreditsPause, FarmLife, Continue }

        [SerializeField] Command command;
        [SerializeField] TMP_Text label;
        [SerializeField] Transform face;
        [SerializeField] Renderer faceRenderer;
        [SerializeField] Material restMaterial, hoverMaterial, pressedMaterial;

        // Optional M7 feedback. The defaults reproduce the original inset-only behaviour.
        [SerializeField] GameObject hoverHighlight;
        [SerializeField] Vector3 hoverOffset;
        [SerializeField] Vector3 pressedOffset = new(0f, 0f, 0.005f);
        [SerializeField] AudioSource pressSource;
        [SerializeField] AudioClip pressClip;

        XRSimpleInteractable interactable;
        float pressedUntil;
        Vector3 faceRest;
        bool faceRestKnown;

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

        public void ConfigureFeedback(GameObject highlight, Vector3 hover, Vector3 pressed, AudioSource source, AudioClip clip)
        {
            hoverHighlight = highlight;
            hoverOffset = hover;
            pressedOffset = pressed;
            pressSource = source;
            pressClip = clip;
        }

        internal void SetCommand(Command value, string text)
        {
            command = value;
            SetLabel(text);
        }

        public void SetLabel(string text) => label.text = text;

        internal void SetCheckpointLabel(string text)
        {
            if (label is TextMeshPro mesh && !mesh.enableAutoSizing)
            {
                mesh.enableAutoSizing = true;
                mesh.fontSizeMax = mesh.fontSize;
                mesh.fontSizeMin = mesh.fontSize * 0.42f;
            }
            label.text = "Continue\n<size=65%>" + text + "</size>";
        }

        public void SetInputEnabled(bool enabled)
        {
            if (interactable == null) interactable = GetComponent<XRSimpleInteractable>();
            interactable.enabled = enabled;
            if (!enabled) SetAppearance(restMaterial, Vector3.zero, false);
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
            SetAppearance(restMaterial, Vector3.zero, false);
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
            if (pressSource != null && (pressClip != null || pressSource.clip != null))
                pressSource.PlayOneShot(pressClip != null ? pressClip : pressSource.clip);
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
            bool hovered = IsHovered;
            if (interactable.isSelected || pressedUntil > 0f)
                SetAppearance(pressedMaterial, pressedOffset, hovered);
            else
                SetAppearance(hovered ? hoverMaterial : restMaterial, hovered ? hoverOffset : Vector3.zero, hovered);
        }

        void SetAppearance(Material material, Vector3 offset, bool highlight)
        {
            // The first call happens at rest, before any hover or press offset is applied.
            if (!faceRestKnown)
            {
                faceRest = face.localPosition;
                faceRestKnown = true;
            }
            faceRenderer.sharedMaterial = material;
            face.localPosition = faceRest + offset;
            if (hoverHighlight != null && hoverHighlight.activeSelf != highlight) hoverHighlight.SetActive(highlight);
        }
    }
}
