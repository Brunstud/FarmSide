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

        void Reset() => Configure3D(GetComponent<AudioSource>());

        // A voice that is not 3D yet (a source added by hand) becomes the spatial voice; a configured one is left alone.
        void Awake()
        {
            var s = Source;
            s.playOnAwake = false;
            if (s.spatialBlend < 1f) Configure3D(s);
        }

        static void Configure3D(AudioSource s)
        {
            s.playOnAwake = false;
            s.spatialBlend = 1f;          // 3D voice coming from her mouth
            s.minDistance = 1f;
            s.maxDistance = 15f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
        }
    }
}
