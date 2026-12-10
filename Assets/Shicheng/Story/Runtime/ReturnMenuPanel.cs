using FarmSide.Finale;
using FarmSide.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

namespace FarmSide.Story.Runtime
{
    internal sealed class ReturnMenuPanel : MonoBehaviour
    {
        static readonly Vector3 Offset = new Vector3(0f, -0.16f, 0.55f);
        internal static bool IsOpen { get; private set; }
        MenuSceneFlow flow;
        NpcDirector director;
        InputAction menu;
        Transform panel;
        TextMeshPro saveReturn;
        Material wood;
        readonly MenuProgressRules.ReturnGesture gesture = new MenuProgressRules.ReturnGesture();
        bool pausedByPanel;

        internal void Bind(MenuSceneFlow owner) => flow = owner;

        void OnEnable()
        {
            menu = new InputAction("Return menu (short press)", InputActionType.Button, "<XRController>{LeftHand}/menuButton");
            menu.Enable();
        }

        void OnDisable()
        {
            menu?.Dispose();
            menu = null;
            gesture.Cancel();
            Close();
        }

        void OnDestroy()
        {
            if (wood != null) Destroy(wood);
        }

        bool Eligible()
        {
            if (flow == null || !flow.CanOpenReturnPanel || ScreenFader.AnyCovering) return false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var debug = FindAnyObjectByType<StoryDebugVrPanel>();
            if (debug != null && debug.IsOpen) return false;
#endif
            return true;
        }

        void Update()
        {
            bool eligible = Eligible();
            if (!eligible)
            {
                gesture.Cancel();
                if (IsOpen) Close();
            }
            double now = Time.unscaledTimeAsDouble;
            if (menu.WasPressedThisFrame()) gesture.Press(eligible, now);
            if (menu.WasReleasedThisFrame() && gesture.Release(eligible, now))
            {
                if (IsOpen) Close();
                else Open();
            }
            if (IsOpen) VrPanelPlacement.Follow(panel, Offset, false);
        }

        void Open()
        {
            if (panel == null) Build();
            director = ProgressService.Director;
            pausedByPanel = director != null && !director.GameplayPaused;
            if (pausedByPanel) director.SetPausedForUi(true, freezeTime: false);
            bool canSave = ProgressService.CanManualSave(out _);
            saveReturn.text = MenuProgressRules.SaveReturnLabel(canSave, ProgressService.ReturnToMenuPlan(false));
            panel.gameObject.SetActive(true);
            IsOpen = true;
            VrPanelPlacement.Follow(panel, Offset, true);
        }

        void Close()
        {
            if (panel != null) panel.gameObject.SetActive(false);
            if (pausedByPanel && director != null) director.SetPausedForUi(false, freezeTime: false);
            pausedByPanel = false;
            director = null;
            IsOpen = false;
        }

        void Return(bool requestSave)
        {
            if (!IsOpen || !Eligible()) return;
            if (requestSave && ProgressService.CanManualSave(out _) && !ProgressService.ManualSave())
            {
                KuriSubtitle.PlayerVoiceSubtitle.Instance.Speak("Can’t save right now.");
                return;
            }
            Close();
            flow.BeginPanelReturn();
        }

        void Build()
        {
            panel = new GameObject("Return Menu Panel").transform;
            panel.SetParent(transform, false);
            wood = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
            wood.color = new Color(0.20f, 0.12f, 0.07f);
            AddButton("Resume", 0.07f, Close);
            saveReturn = AddButton("", 0f, () => Return(true));
            AddButton("Return without saving", -0.07f, () => Return(false));
        }

        TextMeshPro AddButton(string text, float y, System.Action press)
        {
            const float width = 0.52f, height = 0.06f;
            var button = GameObject.CreatePrimitive(PrimitiveType.Cube);
            button.transform.SetParent(panel, false);
            button.transform.localPosition = new Vector3(0f, y, 0f);
            button.transform.localScale = new Vector3(width, height, 0.012f);
            button.GetComponent<MeshRenderer>().sharedMaterial = wood;
            var collider = button.GetComponent<BoxCollider>();
            collider.isTrigger = true;
            var interactable = button.AddComponent<XRSimpleInteractable>();
            var poke = button.AddComponent<XRPokeFilter>();
            poke.pokeInteractable = interactable;
            poke.pokeCollider = collider;
            poke.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData { pokeDirection = PokeAxis.Z });
            interactable.selectEntered.AddListener(_ => press());

            var label = new GameObject("Label").AddComponent<TextMeshPro>();
            label.transform.SetParent(button.transform, false);
            label.transform.localPosition = Vector3.back * 0.52f;
            label.transform.localScale = new Vector3(1f / width, 1f / height, 1f);
            label.rectTransform.sizeDelta = new Vector2(width, height);
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 0.11f;
            label.fontSizeMax = 0.19f;
            label.text = text;
            return label;
        }
    }
}
