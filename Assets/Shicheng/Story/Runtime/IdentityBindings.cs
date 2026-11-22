using System.Collections.Generic;
using FarmSide.Shared;
using FarmSide.Story.Identity;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// P1: connects SunshineRegistry (Story/Identity, pure) to the scene services, without any scene object:
    ///   - the wrist band (R2-P1, was the watch): PlayerIdentity.Provider reads SunshineRegistry.CurrentName;
    ///   - the cemetery (Zijian's IGraveyard, Assets/_Shared/Scripts/Graveyard.cs): full sync on a new / restored run and
    ///     whenever a graveyard registers (Reset(seed) -&gt; SetFixedNames("Sora", #1-#3) -&gt; AddGrave for every death, in
    ///     order); AddGrave(name) on every later death. No graveyard = nothing happens; registering later catches up.
    /// </summary>
    public static class IdentityBindings
    {
        /// <summary>Forwards to the registered IGraveyard.</summary>
        sealed class GraveyardSink : IGraveSink
        {
            readonly IGraveyard target;
            public GraveyardSink(IGraveyard target) => this.target = target;
            public void Reset(int seed) => target.Reset(seed);
            public void SetFixedNames(string mainName, IReadOnlyList<string> smallNames) => target.SetFixedNames(mainName, smallNames);
            public bool AddGrave(string name) => target.AddGrave(name);
        }

        static readonly GraveyardSync sync = new GraveyardSync();
        static IGraveyard attached;

        /// <summary>For the debug panel: is a graveyard connected, and how many graves / memorial names were sent.</summary>
        public static bool GraveyardConnected => attached != null && Graveyard.Current == attached;
        public static int GravesPlaced => sync.Placed;
        public static int MemorialNames => sync.OnMemorial;

        // After SunshineRegistry clears its events (SubsystemRegistration) and before it starts the run (BeforeSceneLoad).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Install()
        {
            attached = null;
            sync.Detach();
            PlayerIdentity.Provider = () => SunshineRegistry.CurrentName;

            SunshineRegistry.OnRunStarted -= OnRunStarted;
            SunshineRegistry.OnRunStarted += OnRunStarted;
            SunshineRegistry.OnDeathRecorded -= OnDeathRecorded;
            SunshineRegistry.OnDeathRecorded += OnDeathRecorded;
            Graveyard.Registered -= OnGraveyardRegistered;
            Graveyard.Registered += OnGraveyardRegistered;

            if (Graveyard.Current != null) OnGraveyardRegistered(Graveyard.Current);
        }

        static void OnGraveyardRegistered(IGraveyard graveyard)
        {
            if (graveyard == null) return;
            attached = graveyard;
            try
            {
                sync.Attach(new GraveyardSink(graveyard), SunshineRegistry.Instance);
                Debug.Log($"[Identity] graveyard synced: Sora + {SunshineRegistry.Predecessors.Count} predecessors, {SunshineRegistry.History.Count} death(s) ({sync.Placed} graves, {sync.OnMemorial} on the memorial).");
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
            }
        }

        static void OnRunStarted(SunshineIdentity run)
        {
            if (Graveyard.Current == null) return;
            if (Graveyard.Current != attached) { OnGraveyardRegistered(Graveyard.Current); return; }
            try { sync.FullSync(run); }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        static void OnDeathRecorded(IdentityRecord record)
        {
            var current = Graveyard.Current;
            if (current == null)
            {
                attached = null;
                sync.Detach();
                return;
            }
            // A graveyard we have not synced yet: the full sync already includes this death.
            if (current != attached) { OnGraveyardRegistered(current); return; }
            try
            {
                int before = sync.Placed;
                sync.OnDeath(record);
                Debug.Log(sync.Placed > before ? $"[Identity] grave added for {record.Name}." : $"[Identity] {record.Name} written on the memorial stone (no free grave).");
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}
