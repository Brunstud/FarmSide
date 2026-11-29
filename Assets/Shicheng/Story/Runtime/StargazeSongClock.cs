using System;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// S5: feeds <see cref="SongClock"/> (key song.time) while the player stargazes. stargaze:start = 0 s; then the position of
    /// the AudioSource that plays the stargazing cue's clip (StoryBgmController cue whose startSignal matches stargaze:start, read
    /// only). No clip on that cue yet = the frame time counts instead. stargaze:end / sleep / waking up stop it. Creates itself;
    /// no Update outside the stargazing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StargazeSongClock : MonoBehaviour
    {
        const string SignalStart = "stargaze:start";
        const string SignalEnd = "stargaze:end";

        static StargazeSongClock instance;

        readonly SongClock song = new SongClock();
        AudioSource[] sources = Array.Empty<AudioSource>();
        AudioClip clip;
        NpcDirector director;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("Shicheng Stargaze Song Clock");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<StargazeSongClock>();
        }

        void Awake()
        {
            instance = this;
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
            enabled = false;
        }

        void OnDestroy()
        {
            StoryBus.Signal -= OnSignal;
            if (instance == this) instance = null;
        }

        void OnSignal(string id)
        {
            switch (id)
            {
                case SignalStart:
                    Bind();
                    song.Start();
                    Write();   // 0 before the next story step reads it (an earlier run may have left a late time)
                    enabled = true;
                    break;
                case SignalEnd:
                case SignalMemory.SignalSleepStart:
                case SignalMemory.SignalAwake:
                    song.Stop();
                    enabled = false;
                    break;
            }
        }

        void Bind()
        {
            clip = null;
            sources = Array.Empty<AudioSource>();
            var bgm = StoryBgmController.Instance;
            if (bgm != null)
            {
                foreach (var cue in bgm.cues)
                    if (cue != null && cue.clip != null && !string.IsNullOrEmpty(cue.startSignal) && SignalPattern.Match(cue.startSignal, SignalStart))
                    { clip = cue.clip; break; }
                sources = bgm.GetComponentsInChildren<AudioSource>(true);
            }
            if (clip == null) Debug.Log("[Stargaze] No clip on the stargazing music cue: the talk is timed by the frame time instead.", this);
            if (director == null) director = FindAnyObjectByType<NpcDirector>();
        }

        void Update()
        {
            song.Tick(Time.deltaTime, Position());
            Write();
        }

        double Position()
        {
            if (clip == null) return -1;
            foreach (var src in sources)
                if (src != null && src.clip == clip && src.isPlaying && clip.frequency > 0)
                    return (double)src.timeSamples / clip.frequency;
            return -1;
        }

        void Write()
        {
            if (director == null || director.Board == null) return;
            director.Board.SetSystem(SongClock.TimeKey, StoryValue.From(Math.Round(song.Time, 2)));
        }
    }
}
