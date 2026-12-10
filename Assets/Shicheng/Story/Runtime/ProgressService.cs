using FarmSide.Menu;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    public readonly struct ProgressSummary
    {
        public readonly bool valid;
        public readonly int day;
        public readonly string checkpointLabel, savedAt;
        internal ProgressSummary(StorySaveData story)
        {
            valid = story != null;
            day = story?.day ?? 0;
            checkpointLabel = story?.checkpointLabel ?? "";
            savedAt = story?.savedAt ?? "";
        }
    }

    public static class ProgressService
    {
        static ProgressStore store;
        internal static ProgressStore Store => store ??= new ProgressStore(Application.persistentDataPath, Debug.LogWarning);
        internal static ProgressStore StorageOverride
        {
            get => store;
            set => store = value;
        }
        internal static NpcDirector Director { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Initialize()
        {
            store = null;
            Director = null;
            EndingProgress.ClearMemory();
            StoryGameplay.StartNewRun();
        }

        public static ProgressSummary TryReadSummary()
        {
            Store.TryRead(out var data);
            return new ProgressSummary(data.story);
        }

        public static bool CanManualSave(out string reason)
        {
            return CanManualSave(Director != null && Director.SessionReady, Director != null && Director.Core != null && Director.StoryBusy, out reason);
        }

        internal static bool CanManualSave(bool sessionReady, bool busy, out string reason)
        {
            reason = !sessionReady ? "No active story session" : busy ? "Story task is running" : "";
            return reason.Length == 0;
        }

        public static bool ManualSave() => CanManualSave(out _) && Director.SaveGame();
        public static string ReturnToMenuPlan(bool save)
        {
            if (save) ManualSave();
            return TryReadSummary().checkpointLabel;
        }

        public static bool HasHint(string id) => Store.TryRead(out var data) && data.ui.hintsShown.Contains(id);
        public static bool MarkHintShown(string id) => !string.IsNullOrEmpty(id) && (HasHint(id) ||
            Store.Change(data =>
            {
                if (!data.ui.hintsShown.Contains(id)) data.ui.hintsShown.Add(id);
            }));

        public static bool ResetAll()
        {
            if (!Store.Reset()) return false;
            EndingProgress.ClearMemory();
            Director?.ForgetCheckpoint();
            StoryGameplay.StartNewRun();
            return true;
        }
    }

    // Called by the menu before entering the normal StoryGameplay scene transition.
    public static class StoryGameplay
    {
        static bool resume;
        internal static bool ContinueRequested => resume;
        public static void StartNewRun() => resume = false;
        public static void BeginFromSave() => resume = true;
        internal static bool TakeContinue()
        {
            bool requested = resume;
            resume = false;
            return requested;
        }
    }
}
