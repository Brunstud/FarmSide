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

        public string initialTitle = "Cozy Farm Simulator";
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
    }
}
