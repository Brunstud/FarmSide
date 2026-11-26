using System;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    // Defaults for the existing farm NPC until its own scene has an authored director.
    public sealed class FarmNpcContent : ScriptableObject
    {
        [SerializeField] TextAsset[] scripts;
        [SerializeField] TextAsset lines, rewards, schedule, routes, activities;
        [SerializeField] TextAsset storySchedule, storyRoutes;
        [SerializeField] NpcStatsConfig stats;

        /// <summary>P2: the story scripts, so the Menu (no Director) can read menu.story.</summary>
        internal TextAsset[] ScriptAssets => scripts;

        internal static NpcDirector Bind(NPCMotor motor, bool storyMode)
        {
            var content = Resources.Load<FarmNpcContent>("FarmNpcContent");
            if (content == null)
                throw new InvalidOperationException("Shicheng_NPC needs an authored NpcDirector or the FarmNpcContent asset.");

            var actor = motor.GetComponent<NpcActor>();
            if (actor == null) actor = motor.gameObject.AddComponent<NpcActor>();
            var director = motor.gameObject.AddComponent<NpcDirector>();
            director.actor = actor;
            director.scripts = content.scripts;
            director.lines = content.lines;
            director.rewards = content.rewards;
            bool hasStoryRoutine = storyMode && content.storySchedule != null && content.storyRoutes != null;
            director.schedule = hasStoryRoutine ? content.storySchedule : content.schedule;
            director.routes = hasStoryRoutine ? content.storyRoutes : content.routes;
            director.activities = content.activities;
            director.config = content.stats;
            director.startTask = "intro_wake";
            return director;
        }
    }
}
