using System;
using UnityEngine;

namespace FarmSide.Finale
{
    [CreateAssetMenu(fileName = "FinaleAudioConfig", menuName = "FarmSide/Finale Audio Config")]
    public sealed class FinaleAudioConfig : ScriptableObject
    {
        [Serializable]
        public struct Sound
        {
            public AudioClip clip;
            [Range(0f, 1f)] public float volume;
            [Min(0f)] public float minDistance;
            [Min(0.1f)] public float maxDistance;
            public Vector2 pitchRange;
            [Range(0, 256)] public int priority;
        }

        [Serializable]
        public struct Ambience
        {
            public AudioClip clip;
            [Range(0f, 1f)] public float volume;
            public bool spatial;
            [Min(0f)] public float minDistance;
            [Min(0.1f)] public float maxDistance;
            public Vector2 pitchRange;
            [Range(0, 256)] public int priority;

            public Sound AsSound() => new Sound
            {
                clip = clip, volume = volume, minDistance = minDistance, maxDistance = maxDistance,
                pitchRange = pitchRange, priority = priority
            };
        }

        public Sound servo = Cue(0.23f, 10f, 160, 0.09f);
        public Sound footsteps = Cue(0.35f, 13f, 140, 0.12f);
        public Sound wake = Cue(0.45f, 12f, 90);
        public Sound freeze = Cue(0.28f, 10f, 145);
        public Sound stun = Cue(0.40f, 12f, 110);
        public Sound landing = Cue(0.52f, 18f, 75);
        public Sound whisper = Cue(0.35f, 8f, 100, 0.07f);
        public Sound keyClick = Cue(0.50f, 7f, 70);
        public Sound gateCreak = Cue(0.48f, 10f, 75);
        public Sound flashlightToggle = Cue(0.33f, 5f, 85);
        public Sound flashlightMode = Cue(0.30f, 5f, 85);
        public Sound flash = Cue(0.42f, 8f, 70);
        public Sound flashReady = Cue(0.22f, 1f, 80);
        public Sound returnDoor = Cue(0.50f, 14f, 65);
        public Sound wallScrape = Cue(0.43f, 8f, 75);
        public Sound wallWrite = Cue(0.35f, 8f, 75);
        public Sound caught = Cue(0.54f, 1f, 30);
        public Sound restart = Cue(0.33f, 1f, 35);
        public Sound heartbeat = Cue(0.60f, 1f, 50, 0f);
        public Sound reach = Cue(0.55f, 10f, 55, 0.05f);
        public Sound grabWhisper = Cue(0.65f, 1f, 35, 0.03f);
        public Sound tagClick = Cue(0.25f, 5f, 120);
        public Sound lockHum = Cue(0.25f, 10f, 155, 0f);
        [HideInInspector] public Sound exitHum;
        public Sound coldDoorHum = Cue(0.40f, 14f, 145, 0f);
        public Ambience darkRoomAmbience = new Ambience
        {
            volume = 0.18f, minDistance = 1f, maxDistance = 15f, pitchRange = Vector2.one, priority = 170
        };

        [Header("Robot timing and source budget")]
        [Min(0.1f)] public float whisperDistance = 6f;
        public Vector2 whisperInterval = new Vector2(8f, 15f);
        [Min(0.05f)] public float freezeCooldown = 0.8f;
        [Min(0.05f)] public float stepLength = 0.48f;
        [Min(0f)] public float movementThreshold = 0.08f;
        [Range(0, 4)] public int maxSimultaneousWhispers = 2;
        [Range(1, 16)] public int oneShotVoiceLimit = 12;

        [Header("Highlights")]
        [Min(0.1f)] public float exitPulseDistance = 6f;
        [Min(0f)] public float exitPulseSpeed = 1f;
        [Range(0f, 0.5f)] public float exitPulseAmount = 0.15f;
        [Range(0f, 1f)] public float exitFarVolume = 0.15f;
        [Min(0f)] public float eyeHoldSeconds = 1f;
        [Min(0.01f)] public float eyeFadeSeconds = 0.4f;
        public Vector3 eyeOffset = new Vector3(0.031f, 0.095f, 0.103f);
        [Min(0.001f)] public float eyeDiameter = 0.014f;
        [ColorUsage(false, true)] public Color eyeColor = new Color(0.9f, 0.22f, 0.08f);

        static Sound Cue(float volume, float range, int priority, float pitchSpread = 0.04f) => new Sound
        {
            volume = volume, minDistance = 1f, maxDistance = range, priority = priority,
            pitchRange = new Vector2(1f - pitchSpread, 1f + pitchSpread)
        };
    }
}
