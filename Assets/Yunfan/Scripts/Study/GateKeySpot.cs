using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Yunfan
{
    // Where the farm's front gate key waits in the cellar. The real key belongs to the outdoor scene:
    // once that scene is loaded it is moved here. Until then (or in a test scene) a stand-in lies here.
    public class GateKeySpot : MonoBehaviour
    {
        public XRGrabInteractable standIn;
        public string taskGroup;
        public string taskId;
        public string foundMessage;
        public FeedbackPlayer foundFeedback;

        bool placed, found;
        void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            SceneBootstrap.AllScenesLoaded += PlaceKey;
        }

        void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneBootstrap.AllScenesLoaded -= PlaceKey;
        }

        void Start()
        {
            standIn.selectEntered.AddListener(_ => Found());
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
