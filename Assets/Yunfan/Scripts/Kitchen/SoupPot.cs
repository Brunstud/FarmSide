using System.Collections.Generic;
using UnityEngine;

namespace Yunfan
{
    /// <summary>
    /// Soup pot. Needs every chopped ingredient dropped in (trigger collider on this object),
    /// salt poured in, and then stirring with the spoon. Stirring too early gives a hint that
    /// lists what is missing.
    /// </summary>
    public class SoupPot : MonoBehaviour
    {
        public string[] requiredIngredients = { "carrot", "tomato" };
        public PourReceiver saltReceiver;
        public float saltSeconds = 1f;
        public ToolTarget stirZone;
        [Tooltip("Surface of the soup; spins while stirred and changes colour when done.")]
        public Transform soupSurface;
        public Renderer soupRenderer;
        public Color rawColor = new Color(0.75f, 0.70f, 0.55f);
        public Color cookedColor = new Color(0.80f, 0.35f, 0.15f);
        public FeedbackPlayer splashFeedback;
        public FeedbackPlayer saltFeedback;
        public LoopFeedback steam;
        public string taskGroup;
        public string taskId;

        readonly HashSet<string> added = new HashSet<string>();
        MaterialPropertyBlock block;
        float salt;
        bool salted, done;
        float lastProgress;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            SetColor(rawColor);
            UpdateLock();
        }

        void OnEnable()
        {
            if (saltReceiver != null) saltReceiver.Received += OnSalt;
            if (stirZone != null)
            {
                stirZone.Progressed += OnStirred;
                stirZone.Completed += OnStirDone;
            }
        }

        void OnDisable()
        {
            if (saltReceiver != null) saltReceiver.Received -= OnSalt;
            if (stirZone != null)
            {
                stirZone.Progressed -= OnStirred;
                stirZone.Completed -= OnStirDone;
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (done) return;
            var ingredient = other.GetComponentInParent<Ingredient>();
            if (ingredient == null) return;
            if (!ingredient.chopped)
            {
                HintToast.Error("That is too big for the pot. Chop it with the knife first.", transform.position);
                return;
            }
            bool wanted = System.Array.IndexOf(requiredIngredients, ingredient.ingredientId) >= 0;
            if (!wanted) return;
            added.Add(ingredient.ingredientId);
            if (splashFeedback != null) splashFeedback.PlayAt(other.transform.position);
            Destroy(ingredient.gameObject);
            UpdateLock();
        }

        void OnSalt(PourSource source, float seconds)
        {
            if (salted || source.contentId != "salt") return;
            salt += seconds / saltSeconds;
            if (salt < 1f) return;
            salted = true;
            if (saltFeedback != null) saltFeedback.Play();
            HintToast.Info("That is enough salt.", transform.position);
            UpdateLock();
        }

        void UpdateLock()
        {
            if (stirZone == null) return;
            var missing = new List<string>();
            foreach (var id in requiredIngredients)
                if (!added.Contains(id)) missing.Add("chopped " + id);
            if (!salted) missing.Add("salt");
            stirZone.locked = missing.Count > 0;
            stirZone.lockedHint = "Not ready to stir yet. Still missing: " + string.Join(", ", missing) + ".";
        }

        void OnStirred(float progress)
        {
            if (soupSurface != null)
                soupSurface.Rotate(0f, (progress - lastProgress) * 1440f, 0f, Space.Self);
            lastProgress = progress;
            SetColor(Color.Lerp(rawColor, cookedColor, progress));
        }

        void OnStirDone()
        {
            if (done) return;
            done = true;
            SetColor(cookedColor);
            if (steam != null) steam.SetActive(true);
            TaskTracker.Report(taskGroup, taskId);
        }

        void SetColor(Color c)
        {
            if (soupRenderer == null) return;
            soupRenderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", c);
            soupRenderer.SetPropertyBlock(block);
        }
    }
}
