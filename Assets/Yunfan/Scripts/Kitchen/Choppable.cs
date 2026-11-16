using UnityEngine;

namespace Yunfan
{
    /// <summary>
    /// A whole vegetable that falls apart into pieces after enough knife strikes.
    /// The pieces are inactive children prepared in advance; they are released where the vegetable was.
    /// </summary>
    public class Choppable : MonoBehaviour
    {
        public ToolTarget cutZone;
        [Tooltip("Inactive children that replace the whole vegetable.")]
        public GameObject[] pieces;
        public FeedbackPlayer choppedFeedback;

        void OnEnable() { if (cutZone != null) cutZone.Completed += OnChopped; }
        void OnDisable() { if (cutZone != null) cutZone.Completed -= OnChopped; }

        void OnChopped()
        {
            if (choppedFeedback != null)
            {
                // The feedback object outlives the vegetable long enough to finish playing.
                choppedFeedback.transform.SetParent(transform.parent, true);
                choppedFeedback.Play();
                Destroy(choppedFeedback.gameObject, 3f);
            }
            foreach (var piece in pieces)
            {
                if (piece == null) continue;
                piece.transform.SetParent(transform.parent, true);
                piece.SetActive(true);
            }
            Destroy(gameObject);
        }
    }
}
