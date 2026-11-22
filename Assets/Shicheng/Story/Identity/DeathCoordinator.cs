using System;
using UnityEngine;

namespace FarmSide.Story.Identity
{
    /// <summary>
    /// D3-A (D-05): one death = one commit. A death reported again within <see cref="WindowSeconds"/> (the same frame, a
    /// second trigger of the same chase / tea, a debug double click) is ignored, whatever its cause. Pure logic (tests).
    /// </summary>
    public sealed class DeathGate
    {
        public const double DefaultWindowSeconds = 1.0;

        public double WindowSeconds = DefaultWindowSeconds;
        public int Committed { get; private set; }
        public DeathCause? LastCause { get; private set; }

        double lastAt = double.NegativeInfinity;

        /// <summary>True when this death should be processed (first report), false for a repeat within the window.</summary>
        public bool TryCommit(DeathCause cause, double now)
        {
            if (now - lastAt < WindowSeconds) return false;
            lastAt = now;
            LastCause = cause;
            Committed++;
            return true;
        }
    }

    /// <summary>
    /// D3-A (D-05/06/07): the single death entry for Tea / Chase1 / Finale. Order is fixed:
    ///   1. dedupe (<see cref="DeathGate"/>);
    ///   2. identity change through <see cref="SunshineRegistry.RecordDeath"/> (new name, wrist tag, new grave via the
    ///      existing GraveyardSync / WristTag listeners; NpcDirector applies the death protection on OnIdentityChanged);
    ///   3. <see cref="Died"/>: position / time handling by the runtime (NpcDirector: Tea = sleep to the next 08:30,
    ///      Chase1 = respawn at Chase1_Checkpoint; the Finale keeps its own checkpoint retry in FinaleController).
    /// Nothing else is reset: no scene reload, seen.* / clues / puzzles / crops / unlocked doors all stay.
    /// </summary>
    public static class DeathCoordinator
    {
        static readonly DeathGate gate = new DeathGate();

        /// <summary>After the identity change: (cause, record of the Sunshine who died).</summary>
        public static event Action<DeathCause, IdentityRecord> Died;

        public static int Committed => gate.Committed;

        /// <summary>Report a death now. Returns the record of the one who died, or null when it was a repeat.</summary>
        public static IdentityRecord? Die(DeathCause cause) => Die(cause, Time.realtimeSinceStartupAsDouble);

        public static IdentityRecord? Die(DeathCause cause, double now)
        {
            if (!gate.TryCommit(cause, now))
            {
                Debug.Log($"[Death] {cause} ignored: the same death was already processed (within {gate.WindowSeconds:0.#} s).");
                return null;
            }
            var record = SunshineRegistry.RecordDeath(cause);
            Debug.Log($"[Death] {cause}: {record} -> you are #{SunshineRegistry.CurrentIndex} {SunshineRegistry.CurrentName}.");
            Died?.Invoke(cause, record);
            return record;
        }
    }
}
