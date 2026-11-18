using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FarmSide.Story.Runtime
{
    /// <summary>Keys used by the story debug tools.</summary>
    public enum DebugKey { F1, F2, F3, F4, F6, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, F7, F8, LeftBracket, RightBracket, Digit7, Digit8, F10, F11, F5, F9 }

    /// <summary>
    /// Key polling that works with the new Input System (this project: Active Input Handling = Input System)
    /// and falls back to the legacy Input Manager when only that one is enabled.
    /// </summary>
    public static class DebugKeys
    {
        public static bool Down(DebugKey key)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            switch (key)
            {
                case DebugKey.F1: return kb.f1Key.wasPressedThisFrame;
                case DebugKey.F2: return kb.f2Key.wasPressedThisFrame;
                case DebugKey.F3: return kb.f3Key.wasPressedThisFrame;
                case DebugKey.F4: return kb.f4Key.wasPressedThisFrame;
                case DebugKey.F6: return kb.f6Key.wasPressedThisFrame;
                case DebugKey.Digit1: return kb.digit1Key.wasPressedThisFrame;
                case DebugKey.Digit2: return kb.digit2Key.wasPressedThisFrame;
                case DebugKey.Digit3: return kb.digit3Key.wasPressedThisFrame;
                case DebugKey.Digit4: return kb.digit4Key.wasPressedThisFrame;
                case DebugKey.Digit5: return kb.digit5Key.wasPressedThisFrame;
                case DebugKey.Digit6: return kb.digit6Key.wasPressedThisFrame;
                case DebugKey.Digit7: return kb.digit7Key.wasPressedThisFrame;
                case DebugKey.Digit8: return kb.digit8Key.wasPressedThisFrame;
                case DebugKey.F7: return kb.f7Key.wasPressedThisFrame;
                case DebugKey.F8: return kb.f8Key.wasPressedThisFrame;
                case DebugKey.F10: return kb.f10Key.wasPressedThisFrame;
                case DebugKey.F5: return kb.f5Key.wasPressedThisFrame;
                case DebugKey.F9: return kb.f9Key.wasPressedThisFrame;
                case DebugKey.F11: return kb.f11Key.wasPressedThisFrame;
                case DebugKey.LeftBracket: return kb.leftBracketKey.wasPressedThisFrame;
                case DebugKey.RightBracket: return kb.rightBracketKey.wasPressedThisFrame;
                default: return false;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            switch (key)
            {
                case DebugKey.F1: return Input.GetKeyDown(KeyCode.F1);
                case DebugKey.F2: return Input.GetKeyDown(KeyCode.F2);
                case DebugKey.F3: return Input.GetKeyDown(KeyCode.F3);
                case DebugKey.F4: return Input.GetKeyDown(KeyCode.F4);
                case DebugKey.F6: return Input.GetKeyDown(KeyCode.F6);
                case DebugKey.Digit1: return Input.GetKeyDown(KeyCode.Alpha1);
                case DebugKey.Digit2: return Input.GetKeyDown(KeyCode.Alpha2);
                case DebugKey.Digit3: return Input.GetKeyDown(KeyCode.Alpha3);
                case DebugKey.Digit4: return Input.GetKeyDown(KeyCode.Alpha4);
                case DebugKey.Digit5: return Input.GetKeyDown(KeyCode.Alpha5);
                case DebugKey.Digit6: return Input.GetKeyDown(KeyCode.Alpha6);
                case DebugKey.Digit7: return Input.GetKeyDown(KeyCode.Alpha7);
                case DebugKey.Digit8: return Input.GetKeyDown(KeyCode.Alpha8);
                case DebugKey.F7: return Input.GetKeyDown(KeyCode.F7);
                case DebugKey.F8: return Input.GetKeyDown(KeyCode.F8);
                case DebugKey.F10: return Input.GetKeyDown(KeyCode.F10);
                case DebugKey.F5: return Input.GetKeyDown(KeyCode.F5);
                case DebugKey.F9: return Input.GetKeyDown(KeyCode.F9);
                case DebugKey.F11: return Input.GetKeyDown(KeyCode.F11);
                case DebugKey.LeftBracket: return Input.GetKeyDown(KeyCode.LeftBracket);
                case DebugKey.RightBracket: return Input.GetKeyDown(KeyCode.RightBracket);
                default: return false;
            }
#else
            return false;
#endif
        }

        /// <summary>Either Ctrl key held (P3b: Ctrl+1-6 raise the alternative test signals).</summary>
        public static bool CtrlHeld
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var kb = Keyboard.current;
                return kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
#else
                return false;
#endif
            }
        }

        /// <summary>Either Shift key held (P2: Shift+1-8 toggles flag overrides).</summary>
        public static bool ShiftHeld
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var kb = Keyboard.current;
                return kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#else
                return false;
#endif
            }
        }
    }
}
