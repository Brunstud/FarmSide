namespace FarmSide.Story
{
    /// <summary>
    /// V0.3 P2 (pure logic of the Menu): which Menu song plays, and when Kuri may announce the unlocked Farm Life mode.
    /// The Menu layer itself lives in StoryBgmController; the hint request in MenuController.
    /// </summary>
    public static class MenuLogic
    {
        /// <summary>
        /// The Menu song: Initial (Ending A never cleared) = <paramref name="initial"/>, Revealed (cleared once, forever after) =
        /// <paramref name="revealed"/>. A missing clip falls back to the other one, so the Menu is never silent just because one file is
        /// missing; null only when both are missing (the caller then keeps whatever it had).
        /// </summary>
        public static T PickMenuSong<T>(bool revealed, T initial, T revealedSong) where T : class =>
            revealed ? revealedSong ?? initial : initial ?? revealedSong;

        /// <summary>
        /// The Farm Life unlock hint: only in the Revealed state, only while the sign is available, only once per save, and not before the
        /// Ending A credits are over (<paramref name="creditsOver"/>).
        /// </summary>
        public static bool ShouldHintFarmLife(bool revealed, bool farmLifeUnlocked, bool alreadyHinted, bool creditsOver) =>
            revealed && farmLifeUnlocked && !alreadyHinted && creditsOver;

        /// <summary>
        /// The hint waits for a gap: nothing of hers is being performed or spoken, the player is not in a click / transition / other page.
        /// </summary>
        public static bool IsGap(bool performing, bool speaking, bool pageIsHome, bool pendingClick, bool transitioning) =>
            !performing && !speaking && pageIsHome && !pendingClick && !transitioning;
    }
}
