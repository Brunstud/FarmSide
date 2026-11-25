using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>
    /// S2: music layers, low to high. A higher layer always wins; inside a layer the higher priority wins, then the newest.
    /// Exclusive is the Ending B song: it is not a cue, it is the lock of <see cref="MusicArbiter"/>.
    /// </summary>
    public enum MusicLayer { Daily = 0, Story = 1, Exclusive = 2 }

    /// <summary>
    /// S2 (pure logic of StoryBgmController): which cue should play, and the exclusive lock. While locked the cues are still
    /// recorded (they start, end and are cleared as usual) but nothing may switch; after the lock <see cref="Best"/> is the
    /// answer for NOW. Locking forgets every cue that was on before, so the music from before the lock never comes back.
    /// </summary>
    public sealed class MusicArbiter
    {
        sealed class Entry
        {
            public object Cue;
            public MusicLayer Layer;
            public int Priority;
            public bool Endless;
        }

        readonly List<Entry> on = new List<Entry>();   // in start order

        public string LockId { get; private set; }
        public bool Locked => LockId != null;

        /// <summary>False when another lock (or the same one) is already held, or the id is empty.</summary>
        public bool TryLock(string id)
        {
            if (string.IsNullOrEmpty(id) || Locked) return false;
            LockId = id;
            on.Clear();
            return true;
        }

        public bool Unlock(string id)
        {
            if (!Locked || LockId != id) return false;
            LockId = null;
            return true;
        }

        /// <summary>An endless cue (no end signal) is replaced by a cue of the same or a higher rank.</summary>
        public void Start(object cue, MusicLayer layer, int priority, bool endless)
        {
            on.RemoveAll(e => e.Cue == cue || (e.Endless && Rank(layer, priority, e) >= 0));
            on.Add(new Entry { Cue = cue, Layer = layer, Priority = priority, Endless = endless });
        }

        public bool End(object cue) => on.RemoveAll(e => e.Cue == cue) > 0;

        public void Clear() => on.Clear();

        /// <summary>The cue that should play (null = the daily music). The newest wins between equals.</summary>
        public object Best()
        {
            Entry best = null;
            foreach (var e in on)
                if (best == null || Rank(e.Layer, e.Priority, best) >= 0) best = e;
            return best?.Cue;
        }

        static int Rank(MusicLayer layer, int priority, Entry other) =>
            layer != other.Layer ? layer.CompareTo(other.Layer) : priority.CompareTo(other.Priority);
    }

    /// <summary>
    /// V03-B (hysteresis of the farm-work cue): a cue that has a hold time is kept alive by every matching start signal and ends by
    /// itself after that many real seconds without one. A repeated start signal (every hoe swing) only moves the deadline: it never
    /// restarts the music, because the cue is already the best one. Pure logic; time is passed in.
    /// </summary>
    public sealed class CueHold
    {
        readonly Dictionary<object, float> until = new Dictionary<object, float>();

        public bool IsHeld(object cue) => until.ContainsKey(cue);

        /// <summary>A start signal arrived: the cue stays on until now + seconds (seconds &lt;= 0 = no hold, nothing recorded).</summary>
        public void Arm(object cue, float now, float seconds)
        {
            if (seconds > 0f) until[cue] = now + seconds;
        }

        public void Cancel(object cue) => until.Remove(cue);

        public void Clear() => until.Clear();

        /// <summary>The cues whose hold has run out (removed from the table).</summary>
        public List<object> TakeExpired(float now)
        {
            List<object> done = null;
            foreach (var kv in until)
                if (now >= kv.Value) (done ?? (done = new List<object>())).Add(kv.Key);
            if (done == null) return null;
            foreach (var cue in done) until.Remove(cue);
            return done;
        }
    }

    public enum ExclusiveStep
    {
        /// <summary>Nothing to do (not started, app suspended, or inside the grace time).</summary>
        Waiting,
        Playing,
        /// <summary>The source fell silent in the middle: un-pause it (never Play again).</summary>
        Resume,
        /// <summary>The clip reached its end.</summary>
        Finished,
        /// <summary>The clip never started, or was stopped from outside: release the lock.</summary>
        Lost,
    }

    /// <summary>
    /// S2 (pure logic): has the exclusive clip been played to its end? Judged only by the source's own progress
    /// (timeSamples / isPlaying), never by game time, so Time.timeScale, loads and long frames cannot end it early.
    /// A pause of the application or a lost focus is waited out.
    /// </summary>
    public sealed class ExclusivePlayback
    {
        /// <summary>Real seconds of silence in the middle of the clip before it counts as stopped from outside.</summary>
        public const float StallGrace = 1.5f;
        /// <summary>Real seconds a clip may take to start (a compressed clip that is still loading).</summary>
        public const float StartGrace = 10f;
        /// <summary>Last heard position this close to the end (seconds) = the clip has ended (a source reports 0 after its end).</summary>
        public const float EndWindow = 1f;

        int total, window, last;
        bool heard, resumed;
        float silent;

        public int LastSample => last;
        public bool Heard => heard;

        public void Begin(int totalSamples, int frequency)
        {
            total = totalSamples;
            window = (int)(EndWindow * frequency);
            last = 0;
            heard = resumed = false;
            silent = 0f;
        }

        /// <summary>realDelta = unscaled seconds since the last call (a long frame counts as 0.1 s at most).</summary>
        public ExclusiveStep Tick(bool isPlaying, int timeSamples, bool suspended, float realDelta)
        {
            if (isPlaying)
            {
                heard = true;
                resumed = false;
                silent = 0f;
                if (timeSamples > last) last = timeSamples;
                return timeSamples >= total - 1 ? ExclusiveStep.Finished : ExclusiveStep.Playing;
            }
            if (suspended) return ExclusiveStep.Waiting;
            if (heard && last >= total - window) return ExclusiveStep.Finished;
            silent += realDelta < 0.1f ? realDelta : 0.1f;
            if (silent >= (heard ? StallGrace : StartGrace)) return ExclusiveStep.Lost;
            if (!heard || resumed) return ExclusiveStep.Waiting;
            resumed = true;
            return ExclusiveStep.Resume;
        }
    }
}
