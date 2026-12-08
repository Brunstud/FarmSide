using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // The outdoor scene's gate key is moved here once loaded. Until then a stand-in lies here.
    // Neither can be taken before the cellar has power.
    public class GateKeySpot : MonoBehaviour
    {
        public XRGrabInteractable standIn;
        public string taskGroup;
        public string taskId;
        public string foundMessage;
        public FeedbackPlayer foundFeedback;
        public string unlockEvent = "task_done:restore_power";

        bool placed, found, unlocked;
        Rigidbody real;     // the outdoor scene's key, once it has been moved here
        void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            SceneBootstrap.AllScenesLoaded += PlaceKey;
            GameEvents.OnEvent += OnGameEvent;
        }

        void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneBootstrap.AllScenesLoaded -= PlaceKey;
            GameEvents.OnEvent -= OnGameEvent;
        }

        void OnGameEvent(string id)
        {
            if (id != unlockEvent || unlocked) return;
            unlocked = true;
            Hold(standIn.GetComponent<Rigidbody>());
            Hold(real);
        }

        // frozen and not grabbable until the power is on
        void Hold(Rigidbody key)
        {
            if (key == null) return;
            key.isKinematic = !unlocked;
            var grab = key.GetComponent<XRGrabInteractable>();
            if (grab != null) grab.enabled = unlocked;
        }

        void Start()
        {
            standIn.selectEntered.AddListener(_ => Found());
            Hold(standIn.GetComponent<Rigidbody>());
            PlaceKey();
        }

        void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (scene.name == "Zijian_Outdoor") PlaceKey();
        }

        void PlaceKey()
        {
            if (placed) return;
            foreach (var gate in FindObjectsByType<FarmGateLock>(FindObjectsSortMode.None))
            {
                var key = gate.RequiredKey;
                if (key == null) continue;
                key.linearVelocity = Vector3.zero;
                key.angularVelocity = Vector3.zero;
                key.transform.SetPositionAndRotation(transform.position, transform.rotation);
                key.position = transform.position;
                key.rotation = transform.rotation;
                // a key dropped out of the world comes back here, not to the yard
                var respawn = key.GetComponent<FarmKeyRespawn>();
                if (respawn != null) respawn.Configure(transform);
                var grab = key.GetComponent<XRGrabInteractable>();
                if (grab != null) grab.selectEntered.AddListener(_ => Found());
                standIn.gameObject.SetActive(false);
                real = key;
                Hold(key);
                placed = true;
                return;
            }
        }

        void Found()
        {
            if (found) return;
            found = true;
            if (foundFeedback != null) foundFeedback.Play();
            HintPanel.Toast(foundMessage, transform.position, false);
            TaskTracker.Report(taskGroup, taskId);
        }
    }
}
