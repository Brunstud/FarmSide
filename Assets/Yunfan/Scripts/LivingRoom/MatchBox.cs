using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Yunfan
{
    // Grab the box and a new match ends up in that hand. The box stays where it is.
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class MatchBox : MonoBehaviour
    {
        public GameObject matchTemplate;    // inactive child
        public FeedbackPlayer feedback;

        XRSimpleInteractable box;

        void Awake()
        {
            box = GetComponent<XRSimpleInteractable>();
            box.selectEntered.AddListener(Take);
        }

        void Take(SelectEnterEventArgs args)
        {
            var hand = args.interactorObject;
            var match = Instantiate(matchTemplate, hand.GetAttachTransform(box).position, matchTemplate.transform.rotation, transform.parent);
            match.SetActive(true);
            if (feedback != null) feedback.Play();
            StartCoroutine(PutInHand(hand, match.GetComponent<XRGrabInteractable>()));
        }

        IEnumerator PutInHand(IXRSelectInteractor hand, XRGrabInteractable match)
        {
            // the new match has to register with the manager first
            yield return null;
            var manager = box.interactionManager;
            if (box.isSelected) manager.SelectExit(hand, box);
            manager.SelectEnter(hand, match);
        }
    }
}
