using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// R2-C: the living-room sounds during the Day 2 fireside talk (fireside:start .. fireside:end; also ended by sleep:start / player_awake).
    ///   - fire and candle loops: volume x talkMultiplier (0.25), restored to the cached original afterwards;
    ///   - the radio speaker: muted for the talk (see <see cref="RadioGate"/>: a radio that was already on stays muted after the talk until it is
    ///     switched off once; a radio the player switches on after the talk is heard);
    ///   - while the radio is heard (outside the talk) the story music fades out (<see cref="StoryBgmController.ExternalMusic"/>, about 1 s) and
    ///     comes back when the radio is off, so there are never two music sources.
    /// The AudioSources are found at run time by hierarchy-path tokens; nothing in the scene is edited. A category with no source is warned
    /// about once and skipped. Yunfan's FeedbackPlayer loops rewrite their volume every Update, so the scaling is applied in LateUpdate from the
    /// value they just wrote (<see cref="DuckedVolume"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LivingRoomAmbience : MonoBehaviour
    {
        public const string SignalTalkStart = "fireside:start", SignalTalkEnd = "fireside:end";

        [Header("Source lookup (hierarchy path contains; '|' = alternatives, case-insensitive)")]
        public string fireTokens = AmbienceRules.DefaultFireTokens;
        public string candleTokens = AmbienceRules.DefaultCandleTokens;
        public string radioTokens = AmbienceRules.DefaultRadioTokens;

        [Header("Talk")]
        [Range(0f, 1f)] public float talkMultiplier = AmbienceRules.TalkMultiplier;
        [Tooltip("Seconds the fire / candle loops take to reach (and leave) the talk level.")]
        [Min(0.01f)] public float glideSeconds = 0.8f;

        sealed class Tracked
        {
            public AudioSource Source;
            public AmbienceKind Kind;
            public readonly DuckedVolume Volume = new DuckedVolume();
        }

        readonly List<Tracked> sources = new List<Tracked>();
        readonly HashSet<AmbienceKind> warned = new HashSet<AmbienceKind>();
        readonly RadioGate gate = new RadioGate();
        bool talk;
        float multiplier = 1f, nextScan;

        public bool Talking => talk;

        public static LivingRoomAmbience Attach(NpcDirector director)
        {
            if (director == null) return null;
            if (!director.TryGetComponent<LivingRoomAmbience>(out var a)) a = director.gameObject.AddComponent<LivingRoomAmbience>();
            return a;
        }

        void OnEnable()
        {
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
        }

        void OnDisable()
        {
            StoryBus.Signal -= OnSignal;
            EndTalk();
            Restore();
            StoryBgmController.ExternalMusic = false;
        }

        void OnSignal(string signal)
        {
            if (signal == SignalTalkStart) BeginTalk();
            else if (signal == SignalTalkEnd || signal == "sleep:start" || signal == "player_awake") EndTalk();
        }

        void BeginTalk()
        {
            if (talk) return;
            talk = true;
            Scan(true);
            gate.TalkStart(RadioPlaying());
            Debug.Log($"[Ambience] talk start: {Count(AmbienceKind.Fire)} fire, {Count(AmbienceKind.Candle)} candle, {Count(AmbienceKind.Radio)} radio source(s) found.", this);
        }

        void EndTalk()
        {
            if (!talk) return;
            talk = false;
            gate.TalkEnd(RadioPlaying());
            Debug.Log("[Ambience] talk end: fire / candle volumes restored" + (gate.Muted ? "; the radio stays muted until it is switched off once." : "."), this);
        }

        void Update()
        {
            if (sources.Count == 0 && Time.unscaledTime >= nextScan) Scan(false);
            bool playing = RadioPlaying();
            gate.Update(playing);
            // the story music steps aside only for a radio the player can hear (never during the talk: it is muted then)
            StoryBgmController.ExternalMusic = !talk && gate.Audible(playing);
        }

        void LateUpdate()
        {
            multiplier = Mathf.MoveTowards(multiplier, talk ? talkMultiplier : 1f, Time.unscaledDeltaTime * (1f - talkMultiplier) / glideSeconds);
            for (int i = sources.Count - 1; i >= 0; i--)
            {
                var t = sources[i];
                if (t.Source == null) { sources.RemoveAt(i); continue; }
                if (t.Kind == AmbienceKind.Radio) { t.Source.mute = gate.Muted; continue; }
                t.Source.volume = t.Volume.Step(t.Source.volume, multiplier);
            }
        }

        bool RadioPlaying()
        {
            foreach (var t in sources)
                if (t.Kind == AmbienceKind.Radio && t.Source != null && t.Source.isPlaying) return true;
            return false;
        }

        int Count(AmbienceKind kind)
        {
            int n = 0;
            foreach (var t in sources) if (t.Kind == kind) n++;
            return n;
        }

        /// <summary>Finds the room's AudioSources by path. warn = report a category that has none (once per kind).</summary>
        void Scan(bool warn)
        {
            nextScan = Time.unscaledTime + 5f;
            var known = new HashSet<AudioSource>();
            foreach (var t in sources) known.Add(t.Source);
            foreach (var src in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (src == null || known.Contains(src) || src.GetComponentInParent<StoryBgmController>() != null) continue;
                var kind = AmbienceRules.Classify(PathOf(src.transform), fireTokens, candleTokens, radioTokens);
                if (kind == AmbienceKind.None) continue;
                sources.Add(new Tracked { Source = src, Kind = kind });
            }
            if (!warn) return;
            foreach (var kind in new[] { AmbienceKind.Fire, AmbienceKind.Candle, AmbienceKind.Radio })
                if (Count(kind) == 0 && warned.Add(kind))
                    Debug.LogWarning($"[Ambience] no AudioSource found for '{kind}' (path tokens '{(kind == AmbienceKind.Fire ? fireTokens : kind == AmbienceKind.Candle ? candleTokens : radioTokens)}'): skipped. Send the hierarchy path and I fix the tokens.", this);
        }

        /// <summary>Back to the original values (the radio audible again).</summary>
        void Restore()
        {
            foreach (var t in sources)
            {
                if (t.Source == null) continue;
                if (t.Kind == AmbienceKind.Radio) t.Source.mute = false;
                else t.Source.volume = t.Volume.Natural > 0f ? t.Volume.Natural : t.Source.volume;
            }
            multiplier = 1f;
        }

        static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, '/').Insert(0, p.name);
            return sb.ToString();
        }
    }
}
