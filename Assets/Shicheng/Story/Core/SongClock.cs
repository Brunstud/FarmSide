using System;

namespace FarmSide.Story
{
    /// <summary>
    /// S5: playback time of the song a talk is cut to (Day 1 stargazing, "First Step"), as the read-only key song.time (seconds):
    /// <c>wait_until song.time &gt;= 71 timeout=20</c>. Pure logic; StargazeSongClock feeds it every frame.
    ///   the song is heard        = the time IS the playback position (frame rate, hitches and voice lengths cannot drift)
    ///   not heard (no clip yet,  = the time goes on with the frame time, so the talk never hangs on a missing / short / looping clip
    ///   ended, looped around)
    /// </summary>
    public sealed class SongClock
    {
        public const string TimeKey = "song.time";

        /// <summary>The song counts as over after this many seconds without sound (a pause of the game adds nothing: dt is 0).</summary>
        public const double EndSilence = 1.0;
        const double LoopBack = 0.5;

        public static bool IsKey(string key) => key == TimeKey;

        public bool Running { get; private set; }
        public double Time { get; private set; }
        /// <summary>True once the song has ended (or jumped back to its start): from then on the frame time drives.</summary>
        public bool Ended { get; private set; }

        bool heardOnce;
        double lastPosition, silence;

        public void Start()
        {
            Running = true;
            Time = 0;
            Ended = heardOnce = false;
            lastPosition = silence = 0;
        }

        public void Stop() => Running = false;

        /// <param name="position">Playback position in seconds, or a negative value when the song is not playing.</param>
        public void Tick(double dt, double position)
        {
            if (!Running) return;
            dt = Math.Max(0, dt);
            if (!Ended && position >= 0)
            {
                if (heardOnce && position < lastPosition - LoopBack) Ended = true;   // a looping clip went back to its start
                else
                {
                    heardOnce = true;
                    silence = 0;
                    Time = lastPosition = position;
                    return;
                }
            }
            if (!Ended && heardOnce)
            {
                silence += dt;
                if (silence > EndSilence) Ended = true;
            }
            Time += dt;
        }
    }
}
