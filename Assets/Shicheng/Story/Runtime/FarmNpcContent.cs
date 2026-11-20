using System;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    // Defaults for the existing farm NPC until its own scene has an authored director.
    public sealed class FarmNpcContent : ScriptableObject
    {
        [SerializeField] TextAsset[] scripts;
        [SerializeField] TextAsset lines, rewards, schedule, routes, activities;
        [SerializeField] NpcStatsConfig stats;

        internal static NpcDirector Bind(NPCMotor motor)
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
            director.schedule = content.schedule;
            director.routes = content.routes;
            director.activities = content.activities;
            director.config = content.stats;
            director.startTask = "intro_wake";
            return director;
        }
    }
}
