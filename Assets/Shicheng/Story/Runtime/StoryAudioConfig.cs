using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// P3a: settings for the voice workflow (FarmSide/Tools/Story/Export TTS Script). The emotion -&gt; TTS prefix table is
    /// empty by default; fill e.g. joy -&gt; "(happy)" when the TTS service understands such markers.
    /// FarmSide/Tools/Story/Export TTS Script creates it at Assets/Shicheng/Story/Data/StoryAudioConfig.asset when missing.
    /// </summary>
    [CreateAssetMenu(fileName = "StoryAudioConfig", menuName = "FarmSide/Story Audio Config")]
    public class StoryAudioConfig : ScriptableObject
    {
        [Serializable]
        public struct EmotionPrefix
        {
            public string emotion;
            [Tooltip("Put in front of the exported text, e.g. (happy). Empty = nothing.")]
            public string prefix;

            public EmotionPrefix(string e, string p)
            {
                emotion = e;
                prefix = p;
            }
        }

        [Tooltip("S7: Fish Audio model version; part of the clip cache key.")]
        public string fishModelVersion = "s2";
        [Tooltip("S7: Fish Audio voice (reference id / name); part of the clip cache key. Empty = the account default.")]
        public string fishVoice = "";

        [Tooltip("Emotion tag (first emotion tag of the line) -> TTS prefix.")]
        public List<EmotionPrefix> ttsPrefixes = Defaults();

        static List<EmotionPrefix> Defaults()
        {
            var list = new List<EmotionPrefix>();
            foreach (var e in TtsScript.Emotions) list.Add(new EmotionPrefix(e, ""));
            return list;
        }

        public string PrefixFor(string emotion)
        {
            if (ttsPrefixes == null) return "";
            foreach (var p in ttsPrefixes)
                if (string.Equals(p.emotion, emotion, StringComparison.OrdinalIgnoreCase)) return p.prefix ?? "";
            return "";
        }
    }
}
