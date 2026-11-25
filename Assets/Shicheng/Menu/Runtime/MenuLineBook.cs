using System.Collections.Generic;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using UnityEngine;

namespace FarmSide.Menu
{
    /// <summary>
    /// P2: the stable ids of every Menu line. They name the declarations in Story/Data/Scripts/menu.story (the single source of the
    /// text and the Fish tone) and the voice files Resources/StoryAudio/&lt;id&gt;.
    /// </summary>
    public static class MenuLineIds
    {
        public const string WelcomeInitial = "L_menu_welcome_initial", WelcomeRevealed = "L_menu_welcome_revealed";
        public const string M01 = "L_menu_m01_hello", M02 = "L_menu_m02_goods", M03 = "L_menu_m03_inside";
        public const string M04 = "L_menu_m04_farewell", M05 = "L_menu_m05_settings", M06 = "L_menu_m06_credits_first";
        public const string M07 = "L_menu_m07_credits_cleared_1", M08 = "L_menu_m08_credits_cleared_2";
        public const string M09 = "L_menu_m09_quit_1", M10 = "L_menu_m10_quit_2", M11 = "L_menu_m11_quit_3";
        public const string M12 = "L_menu_m12_quit_cleared_1", M13 = "L_menu_m13_quit_cleared_2";
        public const string M14 = "L_menu_m14_ending_welcome_1", M15 = "L_menu_m15_ending_welcome_2";
        public const string HoverInitialStart = "L_menu_hover_initial_start", HoverInitialSettings = "L_menu_hover_initial_settings";
        public const string HoverInitialCredits = "L_menu_hover_initial_credits", HoverInitialQuit = "L_menu_hover_initial_quit";
        public const string HoverRevealedStart = "L_menu_hover_revealed_start", HoverRevealedSettings = "L_menu_hover_revealed_settings";
        public const string HoverRevealedCredits = "L_menu_hover_revealed_credits", HoverRevealedQuit = "L_menu_hover_revealed_quit";
        public const string HoverRevealedFarmLife = "L_menu_hover_revealed_farmlife";
        public const string FarmLifeUnlock = "L_menu_farmlife_unlock";

        public static readonly string[] FirstWelcome = { M01, M02, M03 };
        public static readonly string[] CreditsFirst = { M06 };
        public static readonly string[] CreditsCleared = { M07, M08 };
        public static readonly string[] QuitFirst = { M09, M10, M11 };
        public static readonly string[] QuitCleared = { M12, M13 };
        public static readonly string[] EndingWelcome = { M14, M15 };

        /// <summary>Every id, in the order of menu.story.</summary>
        public static readonly string[] All =
        {
            WelcomeInitial, WelcomeRevealed, M01, M02, M03, M04, M05, M06, M07, M08, M09, M10, M11, M12, M13, M14, M15,
            HoverInitialStart, HoverInitialSettings, HoverInitialCredits, HoverInitialQuit,
            HoverRevealedStart, HoverRevealedSettings, HoverRevealedCredits, HoverRevealedQuit, HoverRevealedFarmLife, FarmLifeUnlock,
        };
    }

    /// <summary>
    /// P2: looks a Menu line up BY ID in menu.story without a Director (the Menu scene has none): the script is read from
    /// FarmNpcContent (Register Day 3 Scripts adds it) and parsed once; in the Editor the file itself is the fallback. Missing book or id =
    /// the line's own <see cref="MenuConfig.Line.text"/> (so an old scene or a missing file never breaks the Menu). The voice is
    /// Resources/StoryAudio/&lt;id&gt; (same rule as every story line) unless the line has its own clip.
    /// </summary>
    internal static class MenuLineBook
    {
        const string ScriptName = "menu";
        static Dictionary<string, LineEntry> book;
        static readonly Dictionary<string, AudioClip> voices = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { book = null; voices.Clear(); }

        /// <summary>The text to perform (tags included): menu.story first, the line's own text as the fallback.</summary>
        public static string TextOf(MenuConfig.Line line)
        {
            if (line == null) return "";
            if (!string.IsNullOrEmpty(line.id) && Book().TryGetValue(line.id, out var entry) && !string.IsNullOrWhiteSpace(entry.Text)) return entry.Text;
            return line.text ?? "";
        }

        /// <summary>The voice clip: the line's own clip, else Resources/StoryAudio/&lt;id&gt;; null = subtitles only.</summary>
        public static AudioClip VoiceOf(MenuConfig.Line line)
        {
            if (line == null) return null;
            if (line.voice != null) return line.voice;
            if (string.IsNullOrEmpty(line.id)) return null;
            if (!voices.TryGetValue(line.id, out var clip) || clip == null)
            {
                clip = Resources.Load<AudioClip>(StoryAudioPaths.ResourcePathFor(line.id));
                voices[line.id] = clip;
            }
            return clip;
        }

        /// <summary>Parses a menu.story text into id -> line (also used by tests and the voice tools).</summary>
        public static Dictionary<string, LineEntry> Parse(string text)
        {
            var map = new Dictionary<string, LineEntry>(System.StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return map;
            foreach (var line in StoryParser.Parse(text, ScriptName + ".story").InlineLines)
                if (!line.Draft) map[line.Id] = line;
            return map;
        }

        static Dictionary<string, LineEntry> Book()
        {
            if (book != null) return book;
            book = new Dictionary<string, LineEntry>(System.StringComparer.Ordinal);
            var content = Resources.Load<FarmNpcContent>("FarmNpcContent");
            if (content != null && content.ScriptAssets != null)
                foreach (var asset in content.ScriptAssets)
                    if (asset != null && asset.name == ScriptName) { book = Parse(asset.text); break; }
#if UNITY_EDITOR
            if (book.Count == 0)
            {
                var file = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Shicheng/Story/Data/Scripts/menu.story");
                if (file != null) book = Parse(file.text);
            }
#endif
            if (book.Count == 0)
                Debug.LogWarning("[Menu] menu.story is not registered in FarmNpcContent (run FarmSide > Tools > Build > Story > Register Day 3 Scripts). The Menu uses the fallback texts in MenuConfig.");
            return book;
        }
    }
}
