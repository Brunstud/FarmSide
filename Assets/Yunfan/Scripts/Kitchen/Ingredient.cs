using UnityEngine;

namespace Yunfan
{
    // Food for the soup pot. A whole vegetable has a cut zone and hidden pieces;
    // after enough knife hits the pieces take its place.
    public class Ingredient : MonoBehaviour
    {
        public string ingredientId;
        public bool chopped;
        public ToolTarget cutZone;
        public GameObject[] pieces;
        public FeedbackPlayer choppedFeedback;

        void Awake()
        {
            if (cutZone != null) cutZone.Completed += Split;
        }

        void Split()
        {
            // the sound has to outlive this object
            choppedFeedback.transform.SetParent(transform.parent, true);
            choppedFeedback.Play();
            Destroy(choppedFeedback.gameObject, 3f);
            foreach (var piece in pieces)
            {
                piece.transform.SetParent(transform.parent, true);
                piece.SetActive(true);
            }
            GameEvents.Raise("chopped:" + ingredientId);
            Destroy(gameObject);
        }
    }
}
