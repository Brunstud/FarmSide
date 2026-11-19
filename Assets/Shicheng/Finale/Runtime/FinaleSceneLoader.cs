using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmSide.Finale
{
    /// <summary>
    /// Put into Shicheng_NPC by FarmSide/Finale/Add Finale Loader To Active Scene: loads Shicheng_Finale additively on
    /// Start when it is not loaded yet. (The scene must be in Build Settings for LoadSceneAsync to find it.)
    /// </summary>
    public class FinaleSceneLoader : MonoBehaviour
    {
        public string sceneName = "Shicheng_Finale";

        void Start()
        {
            if (SceneManager.GetSceneByName(sceneName).isLoaded) return;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogWarning($"[Finale] scene '{sceneName}' is not in Build Settings; add it (File > Build Profiles) to load the finale.", this);
                return;
            }
            SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            Debug.Log($"[Finale] loading {sceneName} (additive)", this);
        }
    }
}
