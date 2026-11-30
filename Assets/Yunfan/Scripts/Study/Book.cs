using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // The trigger turns the page. The last page can raise an event.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Book : MonoBehaviour
    {
        [TextArea] public string[] pages;
        public Color[] inks;
        public Color[] papers;
        public GameObject[] extras;
        public TMP_Text text;
        public TMP_Text footer;
        public Renderer paper;
        public string lastPageSignal;
        public FeedbackPlayer flip;

        int page;

        void Awake()
        {
            GetComponent<XRGrabInteractable>().activated.AddListener(_ => Turn());
            Show();
        }

        void Turn()
        {
            page = (page + 1) % pages.Length;
            if (flip != null) flip.Play();
            TutorialPopup.CompleteFor(this);
            Show();
            if (page == pages.Length - 1 && !string.IsNullOrEmpty(lastPageSignal)) GameEvents.Raise(lastPageSignal);
        }

        void Show()
        {
            text.text = pages[page];
            if (inks != null && page < inks.Length) text.color = inks[page];
            if (footer != null) footer.text = (page + 1) + " / " + pages.Length;
            if (paper != null && papers != null && page < papers.Length)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", papers[page]);
                paper.SetPropertyBlock(block);
            }
            if (extras == null) return;
            for (int i = 0; i < extras.Length; i++)
                if (extras[i] != null) extras[i].SetActive(i == page);
        }
    }
}
