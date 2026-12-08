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
            [Tooltip("Dense block: every entry is ONE small line (name \u2014 contribution), no blank line between entries, description ignored.")]
            public bool compact;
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
        [Tooltip("Title card: fade in + hold + fade out, seconds. With the song: the hold after the title has faded in.")]
        [Min(1f)] public float endingBTitleSeconds = 6f;
        [Tooltip("Closing card hold before the final 2 s fade to black.")]
        [Min(0f)] public float endingBClosingHold = 4f;
        [Tooltip("With the song: if the scroll would still be running when the closing card has to start to finish before the song ends, scroll faster (never slower) so the credits end with the song.")]
        public bool endingBFitToSong = true;
        [Tooltip("Largest speed-up the fit may apply (1 = never speed up).")]
        [Range(1f, 3f)] public float endingBMaxFitSpeedup = 2.5f;

        // S2: the Ending B song. Empty song = Ending B without it, with the old timing (black endingBBlackSeconds, then the title).
        public const string EndingBSongLock = "ending_b_song";
        [Header("Ending B · song")]
        [Tooltip("P1: played once from the teleport back (before the welcome lines) to its end, through the sealing, credits, cellar, home and Farm Life. Empty = no song, old timing.")]
        public AudioClip endingBSong;
        [Tooltip("Sample of the first sung syllable; the title appears there (the black cut is kept at least 1 s before it). 0 = not marked (old timing). Set it with FarmSide/Tools/Debug/Song Cue Marker.")]
        [Min(0)] public int firstVocalSample;
        [Tooltip("Title fade-in at the first vocal, seconds (only with the song).")]
        [Min(0.02f)] public float titleFadeIn = 0.3f;
        [Range(0f, 1f)] public float endingBSongVolume = 0.5f;
    }
}
