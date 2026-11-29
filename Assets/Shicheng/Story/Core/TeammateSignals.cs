using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>
    /// G (teammate hook-up): the signals Yunfan's and Zijian's code REALLY raises (checked against their returned code,
    /// Return_Yunfan.md / Return_Zijian.md, 2026-11-22). One row per signal shape; the pattern uses SignalPattern
    /// wildcards. Used by the signal catalog / validator (who raises it, is it real), the debug signal log (source column)
    /// and the integration check. Data only: add a row when a teammate adds a signal.
    /// Not listed = not raised by a teammate (ours, the panel's, or a name nobody raises any more).
    /// </summary>
    public static class TeammateSignals
    {
        public const string Yunfan = "Yunfan";
        public const string Zijian = "Zijian";

        public readonly struct Row
        {
            /// <summary>Signal pattern ('*' wildcard, '|' alternatives).</summary>
            public readonly string Pattern;
            public readonly string Owner;
            /// <summary>Raising code, relative to Assets/&lt;Owner&gt;/Scripts (file:line as of the hand-over).</summary>
            public readonly string Source;
            /// <summary>How often it comes (once / repeats / per animal ...), Chinese, for the docs.</summary>
            public readonly string Repeat;

            public Row(string pattern, string owner, string source, string repeat)
            {
                Pattern = pattern;
                Owner = owner;
                Source = source;
                Repeat = repeat;
            }
        }

        public static readonly Row[] All =
        {
            // ---- Zijian (outdoor). Plots are plot_1 .. plot_6.
            new Row("tilled:plot_*", Zijian, "FarmCareSite.cs:312", "每次成功翻地"),
            new Row("sowed:plot_*:carrot|sowed:plot_*:tomato", Zijian, "FarmCareSite.cs:334", "每株一次"),
            new Row("watered:plot_*", Zijian, "FarmCareSite.cs:322", "每次成功浇水（干地块）"),
            new Row("fertilized:plot_*", Zijian, "FarmCareSite.cs:342", "每次成功施肥"),
            new Row("task_done:harvest", Zijian, "FarmCareSite.cs:252", "每株一次（可连发）"),
            new Row("gate_open:front", Zijian, "FarmGateLock.cs:34", "每次加载首次开门一次"),
            new Row("fed:sheep|fed:cow", Zijian, "FarmFeedingWalk.cs:39", "每只每次（一次摇铃连发多条）"),
            new Row("milked:cow|sheared:sheep", Zijian, "FarmAnimalCare.cs:35", "每只每天一次"),
            // ---- Yunfan (indoor)
            new Row("player_in_bed:*", Yunfan, "Bedroom/Bed.cs:43", "每次抓枕头（连抓连发；无 player_out_of_bed）"),
            new Row("task_done:sleep_day1", Yunfan, "Bedroom/Bed.cs:46", "一次（我方不消费）"),
            new Row("kettle_filled", Yunfan, "Kitchen/Kettle.cs:47", "一次"),
            new Row("kettle_boiled", Yunfan, "Kitchen/Kettle.cs:64", "一次"),
            new Row("stove_on", Yunfan, "Kitchen/StoveBurner.cs:33", "可重复"),
            new Row("chopped:carrot|chopped:tomato", Yunfan, "Kitchen/Ingredient.cs:31", "每个食材一次"),
            new Row("washed:plate_1|washed:plate_2", Yunfan, "Interaction/Cleanable.cs:82", "各一次"),
            new Row("served:dish", Yunfan, "Interaction/PlaceSpot.cs:39", "每天一次（日更新后可再发）"),
            new Row("radio_on", Yunfan, "LivingRoom/Radio.cs:45", "每次开机"),
            new Row("anomaly:radio_sos", Yunfan, "LivingRoom/Radio.cs:66", "首次开机一次"),
            new Row("candle_lit:candle_1|candle_lit:candle_2", Yunfan, "LivingRoom/Flammable.cs:34", "各一次"),
            new Row("clue:mirror_card|clue:safe_note", Yunfan, "Core/TaskTracker.cs:94", "一次"),
            new Row("clue:red_book", Yunfan, "LivingRoom/SecretPanel.cs:49", "一次"),
            new Row("anomaly:secret_opened", Yunfan, "LivingRoom/SecretPanel.cs:48", "一次"),
            new Row("light_on:bedroom", Yunfan, "Interaction/LightSwitch.cs:23", "可重复"),
            new Row("item_found:hand_mirror", Yunfan, "Interaction/Cleanable.cs:80", "一次"),
            new Row("item_placed:hand_mirror@fireplace", Yunfan, "Interaction/PlaceSpot.cs:39", "一次"),
            new Row("door_tamper:study_door", Yunfan, "Study/KeyLock.cs:63", "可重复"),
            new Row("task_done:safe_opened", Yunfan, "Study/Keypad.cs:53", "一次"),
            // TaskTracker.cs:93 raises task_done:<id> once per task; the daily ones come again after day_tick (ResetTask).
            new Row("task_done:sweep_dust|task_done:water_houseplant|task_done:get_dressed", Yunfan, "Core/TaskTracker.cs:93", "日更新后可再发"),
            new Row("task_done:clean_window|task_done:read_list|task_done:bedroom_light", Yunfan, "Core/TaskTracker.cs:93", "一次"),
            new Row("task_done:make_tea|task_done:cook_soup|task_done:wash_dishes|task_done:serve_dish", Yunfan, "Core/TaskTracker.cs:93", "一次（serve_dish 每天一次）"),
            new Row("task_done:light_candle|task_done:light_fire|task_done:tune_radio", Yunfan, "Core/TaskTracker.cs:93", "一次（tune_radio = 开机）"),
            new Row("task_done:clue_tea_warning|task_done:clue_mirror_note|task_done:clue_diary|task_done:read_map", Yunfan, "Core/TaskTracker.cs:93", "一次"),
            new Row("task_done:restore_power|task_done:get_gate_key", Yunfan, "Core/TaskTracker.cs:93", "一次"),
            // list summaries (allDoneEvent): meanings changed in the hand-over, the story does not wait for them
            new Row("task_done:indoor_day1|task_done:indoor_day2|task_done:kitchen_day1|task_done:clues_all|task_done:escape_ready", Yunfan, "Core/TaskTracker.cs:96", "清单全部完成时（我方不等待）"),
        };

        /// <summary>
        /// Names a teammate raised before the hand-over and no longer raises. A wait for one of them would never end:
        /// the validator warns, the scripts must not use them.
        /// </summary>
        public static readonly string[] Retired = { "task_done:kitchen_light", "player_out_of_bed" };

        /// <summary>The row that covers the signal (after SignalAliases translation), or null.</summary>
        public static Row? Find(string signal)
        {
            if (string.IsNullOrEmpty(signal)) return null;
            // the bed's day argument is part of the real name: match the raw form first, then the canonical one
            foreach (var r in All)
                if (SignalPattern.Match(r.Pattern, signal)) return r;
            string canonical = SignalAliases.Canonical(signal);
            if (canonical == SignalMemory.SignalInBed) return Find(SignalMemory.SignalInBed + ":1");
            return null;
        }

        /// <summary>True when a teammate really raises the signal.</summary>
        public static bool IsReal(string signal) => Find(signal) != null;

        /// <summary>"Yunfan" / "Zijian" / null.</summary>
        public static string OwnerOf(string signal) => Find(signal)?.Owner;

        public static bool IsRetired(string signal)
        {
            if (string.IsNullOrEmpty(signal)) return false;
            foreach (var r in Retired)
                if (string.Equals(SignalAliases.Canonical(signal), r, StringComparison.Ordinal) || string.Equals(signal, r, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// Who a logged signal came from, for the debug signal log: Panel (debug buttons), Shicheng (our own emits),
        /// otherwise the teammate whose code raises it, else "Scene" (an unknown scene object).
        /// </summary>
        public static string SourceLabel(string signal, bool fromPanel, bool fromStorySystem)
        {
            if (fromPanel) return "Panel";
            if (fromStorySystem) return "Shicheng";
            return OwnerOf(signal) ?? "Scene";
        }
    }
}
