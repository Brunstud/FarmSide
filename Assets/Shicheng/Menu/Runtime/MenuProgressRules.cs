namespace FarmSide.Menu
{
    internal static class MenuProgressRules
    {
        internal const double HoldSeconds = 0.8;

        internal static bool ShowContinue(bool valid) => valid;
        internal sealed class ReturnGesture
        {
            double? pressedAt;

            internal void Press(bool eligible, double now) => pressedAt = eligible ? now : (double?)null;
            internal void Cancel() => pressedAt = null;
            internal bool Release(bool eligible, double now)
            {
                bool shortPress = pressedAt.HasValue && now >= pressedAt.Value && now < pressedAt.Value + HoldSeconds;
                Cancel();
                return eligible && shortPress;
            }
        }

        internal static string SaveReturnLabel(bool canSave, string label) => canSave ? "Save & Return" :
            "Return (last auto-save: " + (string.IsNullOrEmpty(label) ? "none" : label) + ")";

        internal static bool CanOfferSaveHint(bool wearing, bool saveWindow, bool alreadyShown)
            => wearing && saveWindow && !alreadyShown;
    }
}
