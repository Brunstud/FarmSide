using System.Runtime.CompilerServices;
using FarmSide.Story.Runtime;

[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]

namespace FarmSide.Menu
{
    /// <summary>
    /// Settings "Reset Progress": the two-step tap state machine and the file clearing. No scene objects, so it is unit-testable.
    /// What is cleared: farm_side_ending_progress.json (+ .tmp, .bak) and farmside_story.json. There is no separate team save in
    /// the project (the only other persisted values are the comfort / outline PlayerPrefs, which are settings and stay).
    /// </summary>
    internal static class ProgressReset
    {
        public const float ConfirmSeconds = 5f;
        public const float ClearedSeconds = 1.5f;
        public const string IdleLabel = "Reset Progress";
        public const string ConfirmLabel = "Tap again to confirm";
        public const string ClearedLabel = "Cleared";

        internal enum Phase { Idle, Confirm, Cleared }

        /// <summary>First tap arms (5 s), a second tap inside the window executes, the window lapsing disarms.</summary>
        internal sealed class Prompt
        {
            Phase phase;
            float until;

            public Phase Current => phase;

            public string Label => phase == Phase.Confirm ? ConfirmLabel : phase == Phase.Cleared ? ClearedLabel : IdleLabel;

            /// <summary>Returns true when this tap must run the reset.</summary>
            public bool Tap(float now)
            {
                Tick(now);
                if (phase == Phase.Cleared) return false;
                if (phase == Phase.Idle)
                {
                    phase = Phase.Confirm;
                    until = now + ConfirmSeconds;
                    return false;
                }
                phase = Phase.Cleared;
                until = now + ClearedSeconds;
                return true;
            }

            public void Tick(float now)
            {
                if (phase != Phase.Idle && now >= until) phase = Phase.Idle;
            }

            public void Cancel() => phase = Phase.Idle;
        }

        internal struct Receipt
        {
            public bool endingFilesGone, storyFileGone;
            public string teamSave;
            public bool Ok => endingFilesGone && storyFileGone;
        }

        /// <summary>Deletes the saved files (the caller zeroes the in-memory state).</summary>
        internal static Receipt ClearFiles()
        {
            var receipt = new Receipt
            {
                endingFilesGone = EndingProgress.DeleteFiles(),
                teamSave = "No team save is stored in this project, so nothing else was touched.",
            };
            StorySaveFile.Delete();
            receipt.storyFileGone = !StorySaveFile.Exists;
            return receipt;
        }

        /// <summary>The title state the menu shows for a given record: Revealed once Ending A was cleared (ever, or this session).</summary>
        internal static MenuTitleMode TitleModeFor(EndingProgress progress, bool revealedThisSession, bool simulateUnlock) =>
            revealedThisSession || progress.revealedMenuUnlocked || simulateUnlock ? MenuTitleMode.Revealed : MenuTitleMode.Initial;
    }
}
