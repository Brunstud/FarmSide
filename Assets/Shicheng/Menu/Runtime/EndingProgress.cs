using System;
using FarmSide.Story.Runtime;

namespace FarmSide.Menu
{
    [Serializable]
    internal sealed class EndingProgress
    {
        public int version;
        public bool endingACompleted, endingBCompleted, farmLifeUnlocked, revealedMenuUnlocked, farmLifeHinted;
        internal static EndingProgress Live { get; set; }
        internal static EndingProgress Fresh() => Live = new EndingProgress { version = 1 };
        internal void Normalize() => farmLifeUnlocked = revealedMenuUnlocked = endingACompleted;
        internal static bool ResetEndingOnly()
        {
            if (!ProgressService.Store.Change(data => data.ending = new EndingProgress { version = 1 })) return false;
            ClearMemory();
            return true;
        }
        internal static bool DeleteFiles() => ProgressService.ResetAll();
        public static string FilePath => ProgressService.Store.PathName;

        public static EndingProgress Read()
        {
            ProgressService.Store.TryRead(out var data);
            if (Live == null) Fresh();
            Live.Merge(data.ending);
            return Live;
        }

        internal static void ClearMemory()
        {
            if (Live != null)
                Live.endingACompleted = Live.endingBCompleted = Live.farmLifeUnlocked =
                    Live.revealedMenuUnlocked = Live.farmLifeHinted = false;
        }

        void Merge(EndingProgress other)
        {
            endingACompleted |= other.endingACompleted;
            endingBCompleted |= other.endingBCompleted;
            farmLifeHinted |= other.farmLifeHinted;
            Normalize();
        }

        public void RecordFarmLifeHint()
        {
            farmLifeHinted = true;
            ProgressService.Store.Change(data => data.ending.Merge(this));
            Live?.Merge(this);
        }

        public void RecordCompletion(bool returned)
        {
            if (returned) endingBCompleted = true;
            else endingACompleted = true;
            Normalize();
            ProgressService.Store.Change(data =>
            {
                data.ending.Merge(this);
                data.story = null;
            });
            Live?.Merge(this);
        }
    }
}
