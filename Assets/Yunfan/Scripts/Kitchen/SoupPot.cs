using System.Collections.Generic;
using UnityEngine;

namespace Yunfan
{
    // Needs the chopped ingredients dropped in (trigger on this object), salt, then stirring.
    public class SoupPot : MonoBehaviour
    {
        public string[] required = { "carrot", "tomato" };
        public PourReceiver saltReceiver;
        public ToolTarget stirZone;
        public Renderer soup;
        public Color rawColor = new Color(0.75f, 0.70f, 0.55f);
        public Color cookedColor = new Color(0.80f, 0.35f, 0.15f);
        public FeedbackPlayer splashFeedback;
        public FeedbackPlayer saltFeedback;
        public FeedbackPlayer steam;
        public GameObject bowl;         // served soup, appears beside the stove when it's cooked
        public string taskGroup;
        public string taskId;

        readonly HashSet<string> added = new HashSet<string>();
        float salt;

        void Awake()
        {
            saltReceiver.Received += OnSalt;
            stirZone.Progressed += p => SetColor(Color.Lerp(rawColor, cookedColor, p));
            stirZone.Completed += () =>
            {
                steam.SetLoop(true);
                if (bowl != null)
                {
                    bowl.SetActive(true);
                    HintPanel.Toast("The soup is ready. Carry the bowl to the table.", bowl.transform.position, false);
                }
                TaskTracker.Report(taskGroup, taskId);
            };
            SetColor(rawColor);
            UpdateLock();
        }

        void OnTriggerEnter(Collider other)
        {
            var ingredient = other.GetComponentInParent<Ingredient>();
            if (ingredient == null) return;
            if (!ingredient.chopped)
            {
                HintPanel.Toast("That is too big for the pot. Chop it with the knife first.", transform.position);
                return;
            }
            added.Add(ingredient.ingredientId);
            splashFeedback.PlayAt(other.transform.position);
            Destroy(ingredient.gameObject);
            UpdateLock();
        }

        void OnSalt(PourSource source, float seconds)
        {
            if (salt >= 1f || source.contentId != "salt") return;
            salt += seconds;    // one second of pouring is enough
            if (salt < 1f) return;
            saltFeedback.Play();
            HintPanel.Toast("That is enough salt.", transform.position, false);
            UpdateLock();
        }

        // stirring only counts once everything is in
        void UpdateLock()
        {
            var missing = new List<string>();
            foreach (var id in required)
                if (!added.Contains(id)) missing.Add("chopped " + id);
            if (salt < 1f) missing.Add("salt");
            stirZone.locked = missing.Count > 0;
            stirZone.lockedHint = "Not ready to stir yet. Still missing: " + string.Join(", ", missing) + ".";
        }

        void SetColor(Color c)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", c);
            soup.SetPropertyBlock(block);
        }
    }
}
