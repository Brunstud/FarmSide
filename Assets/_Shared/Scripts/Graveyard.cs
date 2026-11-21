// Assets/_Shared/Scripts/Graveyard.cs   (shared contract: Shicheng calls, Zijian implements)
using System;
using System.Collections.Generic;

namespace FarmSide.Shared
{
    public interface IGraveyard
    {
        /// Number of spawnable grave slots (excluding the 4 fixed graves).
        int Capacity { get; }

        /// Writes names on the 4 fixed graves. smallNames.Count == 3.
        void SetFixedNames(string mainName, IReadOnlyList<string> smallNames);

        /// New run: removes spawned graves, clears the memorial, and precomputes
        /// non-overlapping slots from this seed (same seed → same slots and order).
        void Reset(int seed);

        /// Places a grave with this name in the next free slot and returns true.
        /// When all slots are used, appends the name to the memorial stone and returns false.
        bool AddGrave(string name);
    }

    public static class Graveyard
    {
        public static IGraveyard Current { get; private set; }
        public static event Action<IGraveyard> Registered;

        public static void Register(IGraveyard g) { Current = g; Registered?.Invoke(g); }
        public static void Unregister(IGraveyard g) { if (Current == g) Current = null; }
    }
}
