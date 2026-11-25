using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // A book held in the hand: pulling the trigger turns the page. Reaching the last page
    // can raise an event. After the last page it starts again from the first.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Book : MonoBehaviour
    {
        [TextArea] public string[] pages;
        public Color[] inks;            // optional, one per page
        public Color[] papers;          // optional, one per page
        public GameObject[] extras;     // optional, shown only on their page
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
