using System.Collections.Generic;
using UnityEngine;

namespace Yunfan
{
    /// <summary>
    /// Short message that pops up at a world position and disappears by itself.
    /// Call <see cref="Error"/> when the player does something that cannot work yet
    /// (wrong tool, missing item) and <see cref="Info"/> for neutral state changes.
    /// </summary>
    public class HintToast : MonoBehaviour
    {
        const float Duration = 3.5f;
        const float RepeatDelay = 2.5f;   // the same message is not repeated faster than this

        static HintToast instance;
        static readonly Dictionary<string, float> lastShown = new Dictionary<string, float>();

        /// <summary>Raised for every error hint; other systems can count mistakes with it.</summary>
        public static event System.Action<string> ErrorShown;

        HintPanel panel;
        AudioSource audioSource;
        AudioClip errorClip, infoClip;
        float hideAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            lastShown.Clear();
            ErrorShown = null;
        }

        public static void Error(string message, Vector3 worldPosition)
        {
            if (Show(message, worldPosition, HintStyle.Error)) ErrorShown?.Invoke(message);
        }

        public static void Info(string message, Vector3 worldPosition)
        {
            Show(message, worldPosition, HintStyle.Info);
        }

        static bool Show(string message, Vector3 worldPosition, HintStyle style)
        {
            if (string.IsNullOrEmpty(message) || !Application.isPlaying) return false;
            if (lastShown.TryGetValue(message, out float t) && Time.time - t < RepeatDelay) return false;
            lastShown[message] = Time.time;

            if (instance == null)
            {
                var go = new GameObject("HintToast");
                instance = go.AddComponent<HintToast>();
            }
            instance.Display(message, worldPosition, style);
            return true;
        }

        void Awake()
        {
            panel = HintPanel.Create("Panel", transform);
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
            audioSource.minDistance = 0.5f;
            audioSource.maxDistance = 8f;
            errorClip = Resources.Load<AudioClip>("Yunfan/sfx_error");
            infoClip = Resources.Load<AudioClip>("Yunfan/sfx_info");
        }

        void Display(string message, Vector3 worldPosition, HintStyle style)
        {
            // Keep the panel between the spot and the player's eyes so furniture does not hide it.
            var cam = Camera.main;
            Vector3 pos = worldPosition + Vector3.up * 0.18f;
            if (cam != null) pos = Vector3.MoveTowards(pos, cam.transform.position, 0.12f);
            transform.position = pos;
            panel.Show(message, style);
            hideAt = Time.time + Duration;
            var clip = style == HintStyle.Error ? errorClip : infoClip;
            if (clip != null) audioSource.PlayOneShot(clip, 0.7f);
        }

        void Update()
        {
            if (panel.IsShown && Time.time >= hideAt) panel.Hide();
        }
    }
}
