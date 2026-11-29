using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>O1: Kuri's four outfits (Docs/Systems/Outfit.md).</summary>
    public static class OutfitKeys
    {
        public const string Work = "work";
        public const string Stargazing = "stargazing";
        public const string Kitchen = "kitchen";
        public const string Sleepwear = "sleepwear";

        public static readonly string[] All = { Work, Stargazing, Kitchen, Sleepwear };

        /// <summary>Raised as outfit:changed:&lt;key&gt; after a swap that really happened (never recorded under seen.*).</summary>
        public const string SignalChangedPrefix = "outfit:changed:";

        public static bool IsKnown(string key) => key != null && Array.IndexOf(All, key) >= 0;
    }

    /// <summary>O1: one row of the default outfit table.</summary>
    [Serializable]
    public sealed class OutfitStage
    {
        [Tooltip("From this story day on.")]
        public int day = 1;
        [Tooltip("Blackboard key that must be true (that day only). Empty = from the morning on.")]
        public string afterKey = "";
        [Tooltip("work / stargazing / kitchen / sleepwear.")]
        public string outfit = OutfitKeys.Work;

        public OutfitStage() { }

        public OutfitStage(int day, string afterKey, string outfit)
        {
            this.day = day;
            this.afterKey = afterKey;
            this.outfit = outfit;
        }
    }

    /// <summary>
    /// O1: what she wears by default at each point of the story, from existing blackboard keys only (nothing new is saved).
    /// The last matching row wins. Outside the story phase (Day 3+, Sandbox, Farm Life, Ending B) the last day's outfit is used.
    /// </summary>
    [Serializable]
    public sealed class NpcOutfitSchedule
    {
        public List<OutfitStage> stages = new List<OutfitStage>
        {
            new OutfitStage(1, "", OutfitKeys.Work),
            new OutfitStage(1, "d1.tea_done", OutfitKeys.Stargazing),
            new OutfitStage(2, "", OutfitKeys.Kitchen),
            new OutfitStage(2, "d2.lunch_done", OutfitKeys.Sleepwear),   // her afternoon rest starts right after lunch
            new OutfitStage(3, "", OutfitKeys.Work),
        };

        /// <summary>The outfit for this day and these blackboard values. story = false: free / settled sessions (day 3 row).</summary>
        public string KeyFor(Blackboard board, bool story)
        {
            int day = board != null ? board.GetInt("day", 1) : 1;
            return Pick(story ? day : int.MaxValue, key => board != null && board.GetBool(key));
        }

        /// <summary>The outfit she wakes up in on that day (used to load it ahead while the eyes close).</summary>
        public string KeyForMorning(int day) => Pick(day, _ => false);

        string Pick(int day, Func<string, bool> isTrue)
        {
            string result = OutfitKeys.Work;
            foreach (var s in stages)
            {
                if (s == null || s.day > day) continue;
                if (!string.IsNullOrEmpty(s.afterKey) && (s.day != day || !isTrue(s.afterKey))) continue;
                result = s.outfit;
            }
            return result;
        }
    }

    /// <summary>O1: what the swap decision looks at.</summary>
    public struct OutfitWindowState
    {
        /// <summary>Window B: the view is fully covered.</summary>
        public bool ScreenBlack;
        /// <summary>Window A: all three must hold.</summary>
        public bool NpcInStudy, DoorClosed, SightBlocked;
    }

    public static class OutfitWindow
    {
        public static bool CanSwap(OutfitWindowState s) => s.ScreenBlack || (s.NpcInStudy && s.DoorClosed && s.SightBlocked);
    }

    public enum OutfitAction { None, Swap, TimedOut, Failed }

    /// <summary>
    /// O1: the pending request (pure logic of NpcOutfit). A request for the outfit she wears is done at once; a repeated request
    /// keeps its first deadline; a new one replaces the old. After the deadline it is dropped and she keeps what she wears.
    /// </summary>
    public sealed class OutfitRequests
    {
        public string Current { get; private set; }
        public string Pending { get; private set; }
        public bool IsPending => Pending != null;
        double deadline;

        public OutfitRequests(string current) => Current = current;

        /// <summary>False = unknown key (nothing changes).</summary>
        public bool Request(string key, double now, double timeout)
        {
            if (!OutfitKeys.IsKnown(key)) return false;
            if (key == Current) { Pending = null; return true; }
            if (key == Pending) return true;
            Pending = key;
            deadline = now + timeout;
            return true;
        }

        /// <summary>One frame. Swap: the caller swaps and calls <see cref="Complete"/> (or <see cref="Cancel"/>).</summary>
        public OutfitAction Tick(double now, bool loaded, bool failed, bool canSwap)
        {
            if (!IsPending) return OutfitAction.None;
            if (failed) { Pending = null; return OutfitAction.Failed; }
            if (loaded && canSwap) return OutfitAction.Swap;
            if (now < deadline) return OutfitAction.None;
            Pending = null;
            return OutfitAction.TimedOut;
        }

        public void Complete(string key)
        {
            Current = key;
            if (Pending == key) Pending = null;
        }

        public void Cancel() => Pending = null;
    }

    /// <summary>O1: optional body capability for "outfit" (NpcActor with NpcOutfit).</summary>
    public interface IOutfitActor
    {
        /// <summary>Key of what she wears.</summary>
        string Outfit { get; }
        /// <summary>A change is waiting for its moment (ends by itself: done, timed out or failed).</summary>
        bool OutfitPending { get; }
        /// <summary>Ask for an outfit; False = not possible (unknown key / no NpcOutfit).</summary>
        bool RequestOutfit(string key);
    }
}

namespace FarmSide.Story.Steps
{
    /// <summary>
    /// O1: outfit &lt;key&gt; — change clothes and wait for it. The body swaps only while the player cannot see it; when no such
    /// moment comes in time it warns, keeps the old outfit and the script continues. Already wearing it = done at once.
    /// </summary>
    public sealed class OutfitStep : Step
    {
        /// <summary>Safety only: the request itself times out earlier (NpcOutfit.requestTimeout).</summary>
        public const double MaxWait = 60;

        public string Key;

        static bool warned;

        public override StepStatus Enter(StepContext c)
        {
            if (!(c.Actor is IOutfitActor body))
            {
                if (!warned) StoryLog.Warn($"[Story] {Location} outfit: this NPC body has no outfits (no IOutfitActor); skipped.");
                warned = true;
                return StepStatus.Done;
            }
            if (body.RequestOutfit(Key)) return Tick(c);
            StoryLog.Warn($"[Story] {Location} outfit '{Key}': not possible; she keeps '{body.Outfit}'.");
            return StepStatus.Done;
        }

        public override StepStatus Tick(StepContext c)
        {
            var body = (IOutfitActor)c.Actor;
            if (body.OutfitPending && c.Now - c.StartTime < MaxWait)
            {
                c.WaitReason = "outfit " + Key + ": waiting until the player cannot see her";
                return StepStatus.Running;
            }
            if (body.Outfit != Key) StoryLog.Warn($"[Story] {Location} outfit '{Key}': not changed, she keeps '{body.Outfit}'; continuing.");
            return StepStatus.Done;
        }

        public override void CollectRefs(StoryRefs refs) => refs.EmitSignal(OutfitKeys.SignalChangedPrefix + Key, this);
    }
}
