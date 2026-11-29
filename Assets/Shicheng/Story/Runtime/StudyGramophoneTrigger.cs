using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// V1.0 (B09-S): the study gramophone easter egg. Yunfan's Gramophone component plays its own 3-D AudioSource (Catch You Now) when it hears
    /// study_gramophone:play and stops on study_gramophone:stop; this only decides WHEN to say so:
    ///   - play: the player walks into the study zone (enter:study) in the ordinary life of Day 3 (free mode, no chase, no old-door plea) or in the
    ///     Ending B Farm Life (endb.done). Never on Day 1 / Day 2: the first secret sneak keeps its own music (cue investigation = Sleep) and the
    ///     gramophone never covers it.
    ///   - stop: <see cref="stopDelaySeconds"/> after the player left the study (exit:study) for good. In between the 3-D distance and Yunfan's
    ///     door muffling make it fade away by themselves; re-entering cancels the stop.
    /// It is a room sound, not global music: StoryBgmController's cue "gramophone" has no clip and never plays it.
    /// The clip itself lives on Yunfan's Gramophone AudioSource (StoryBgmController.gramophoneClip is only the reference to drag there).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StudyGramophoneTrigger : MonoBehaviour
    {
        public const string SignalPlay = "study_gramophone:play", SignalStop = "study_gramophone:stop";
        public const string ZoneStudy = "study";

        public NpcDirector director;
        [Tooltip("Seconds after leaving the study before the record is stopped.")]
        [Min(0f)] public float stopDelaySeconds = 8f;

        bool playing;
        float stopAt = -1f;

        public bool Playing => playing;

        public static StudyGramophoneTrigger Attach(NpcDirector director)
        {
            if (director == null) return null;
            if (!director.TryGetComponent<StudyGramophoneTrigger>(out var t)) t = director.gameObject.AddComponent<StudyGramophoneTrigger>();
            t.director = director;
            return t;
        }

        void OnEnable()
        {
            StoryBus.Ensure();
            StoryBus.Signal += OnSignal;
        }

        void OnDisable()
        {
            StoryBus.Signal -= OnSignal;
            playing = false;
            stopAt = -1f;
        }

        void OnSignal(string signal)
        {
            if (signal == "enter:" + ZoneStudy)
            {
                stopAt = -1f;
                if (!playing && Allowed())
                {
                    playing = true;
                    StoryBus.Raise(SignalPlay);
                }
            }
            else if (signal == "exit:" + ZoneStudy && playing)
            {
                stopAt = Time.unscaledTime + stopDelaySeconds;
            }
            else if (signal == SignalStop) playing = false;   // somebody else (Yunfan) stopped it
        }

        void Update()
        {
            if (stopAt < 0f || Time.unscaledTime < stopAt) return;
            stopAt = -1f;
            if (!playing) return;
            playing = false;
            StoryBus.Raise(SignalStop);
        }

        /// <summary>Ordinary life only: Day 3+ free mode without danger, or the Ending B Farm Life once its morning scene is over.</summary>
        bool Allowed()
        {
            if (director == null || !director.isActiveAndEnabled || director.Board == null) return false;
            var phase = director.Phase;
            if (phase == StatPhase.EndingB) return director.Board.GetBool(SocialCoordinator.EndingBDoneKey);
            if (phase != StatPhase.Free) return false;
            var main = director.MainLine != null ? director.MainLine.Logic : null;
            if (main != null && (main.Chase1Loop || main.Blocked)) return false;
            if (director.Core != null && director.Core.Chase.IsActive) return false;
            return true;
        }
    }
}
