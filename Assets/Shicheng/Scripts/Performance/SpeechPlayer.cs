using UnityEngine;

namespace DeskSide.Voice
{
    /// <summary>
    /// FarmSide stand-in for DeskSide's SpeechPlayer: only exposes the AudioSource that plays her voice,
    /// which LipSyncDriver (copied unchanged from DeskSide) reads for lip sync.
    /// Put it on a child near her mouth; the AudioSource is set up as a 3D (spatial) voice.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class SpeechPlayer : MonoBehaviour
    {
        AudioSource source;

        public AudioSource Source
        {
            get
            {
                if (source == null) source = GetComponent<AudioSource>();
                return source;
            }
        }

        void Reset()
        {
            var s = GetComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;          // 3D voice coming from her mouth
            s.minDistance = 1f;
            s.maxDistance = 15f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
        }
    }
}
