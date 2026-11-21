using System.Collections.Generic;

namespace FarmSide.Story.Identity
{
    /// <summary>
    /// The part of the shared IGraveyard contract (Assets/_Shared/Scripts/Graveyard.cs) the identity system uses. The
    /// runtime adapter forwards to Graveyard.Current; tests use a fake.
    /// </summary>
    public interface IGraveSink
    {
        void Reset(int seed);
        void SetFixedNames(string mainName, IReadOnlyList<string> smallNames);
        bool AddGrave(string name);
    }

    /// <summary>
    /// P1: keeps the cemetery in step with the run. Full sync (a new run, a restored run, or a graveyard that registers
    /// late): Reset(run seed) -&gt; SetFixedNames("Sora", #1-#3) -&gt; AddGrave for every death of the run, oldest first.
    /// Each later death: AddGrave(the name that died) (false = it went onto the memorial stone; nothing to do).
    /// Without a graveyard nothing happens; the full sync on registration catches up.
    /// </summary>
    public sealed class GraveyardSync
    {
        public IGraveSink Sink { get; private set; }
        /// <summary>Graves placed (true) / names sent to the memorial (false) since the last full sync.</summary>
        public int Placed { get; private set; }
        public int OnMemorial { get; private set; }

        public void Attach(IGraveSink sink, SunshineIdentity run)
        {
            Sink = sink;
            FullSync(run);
        }

        public void Detach() => Sink = null;

        public void FullSync(SunshineIdentity run)
        {
            if (Sink == null || run == null) return;
            Placed = OnMemorial = 0;
            Sink.Reset(run.Seed);
            Sink.SetFixedNames(SunshineIdentity.FixedName, run.PredecessorNames());
            foreach (var name in run.DeadNames()) Add(name);
        }

        public void OnDeath(IdentityRecord record)
        {
            if (Sink != null) Add(record.Name);
        }

        void Add(string name)
        {
            if (Sink.AddGrave(name)) Placed++;
            else OnMemorial++;
        }
    }
}
