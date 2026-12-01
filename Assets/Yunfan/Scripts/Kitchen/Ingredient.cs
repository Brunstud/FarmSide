using UnityEngine;

namespace Yunfan
{
    // A whole vegetable is replaced by its pieces after enough knife hits.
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
