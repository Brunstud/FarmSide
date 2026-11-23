using System;
using UnityEngine;

namespace FarmSide.Menu
{
    public sealed class CreditsConfig : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string name;
            public string contribution;
            [TextArea] public string description;
        }

        [Serializable]
        public sealed class Section
        {
            public string title;
            public Entry[] entries;
        }

        public string initialTitle = "Sunshine Farm";
        public string revealedTitle = "FarmSide";
        public string tribute = "A Tribute to MiSide";
        public string course = "CS 417 · Intro to Extended Reality";
        public string project = "SIM Project";
        public Section[] sections = Array.Empty<Section>();

        [Min(1f)] public float scrollSpeed = 33f;
        [Min(0f)] public float openingHold = 2f;
        [Min(0f)] public float endingHold = 3f;
        public bool allowEndingASkip = true;
        public bool allowEndingBSkip = true;

        // Session E: Ending B full-screen credits (EndingBCreditsRig). Ending A keeps the chalkboard player above.
        // New fields: an existing CreditsConfig.asset reads these C# defaults until they are changed in the Inspector.
        [Header("Ending B · full-screen credits")]
        [Tooltip("Closing card after the scroll.")]
        public string endingBClosing = "Good night, Sunshine.";
        [Tooltip("Ending B scroll = scrollSpeed (same lines per second as the board) x this. < 1 = slower, heavier.")]
        [Range(0.3f, 1.5f)] public float endingBScrollScale = 0.85f;
        [Tooltip("Optional. One heartbeat; played endingBHeartbeats times at 60 bpm in the black before the title. Empty = silent.")]
        public AudioClip endingBHeartbeat;
        [Range(0, 6)] public int endingBHeartbeats = 4;
        [Tooltip("Optional. Looping bed under the title, scroll and closing card. Empty = silent.")]
        public AudioClip endingBAmbience;
        [Range(0f, 1f)] public float endingBAmbienceVolume = 0.45f;
        [Tooltip("Petal / light-dust particles behind the scroll (one particle system).")]
        [Range(0, 80)] public int endingBParticles = 40;
        [Tooltip("Arc of the cylindrical credits panel around the player, degrees.")]
        [Range(60f, 220f)] public float endingBArcDegrees = 150f;
        [Tooltip("Radius of the cylindrical credits panel (metres from the head).")]
        [Range(1.2f, 4f)] public float endingBRadius = 2.4f;
        [Tooltip("Seconds of black with the heartbeat before the title card.")]
        [Min(0f)] public float endingBBlackSeconds = 4f;
        [Tooltip("Title card: fade in + hold + fade out, seconds.")]
        [Min(1f)] public float endingBTitleSeconds = 6f;
        [Tooltip("Closing card hold before the final 2 s fade to black.")]
        [Min(0f)] public float endingBClosingHold = 4f;
    }
}
