using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FarmSide.Story
{
    public enum TimeSource { Story, Debug, Demo }

    public sealed class StoryStage
    {
        public string Id, Task, Label, Kind, PlayerPoint, NpcPoint, WorldDeps;
        public int Day, Order, Minute;
        public float Hour => Minute / 60f;
        public bool DemoSkip;
    }

    public sealed class StageTimeline
    {
        readonly List<StoryStage> rows = new List<StoryStage>();
        public IReadOnlyList<StoryStage> Rows => rows;

        public StageTimeline(string csv)
        {
            foreach (string raw in csv.Trim().Split('\n').Skip(1))
            {
                var c = raw.TrimEnd('\r').Split(',');
                if (c.Length != 11 || !TryMinute(c[2], out int minute))
                    throw new FormatException("Invalid StageTimeline row: " + raw);
                rows.Add(new StoryStage { Id=c[0], Day=int.Parse(c[1]), Minute=minute, Task=c[3], Label=c[4],
                    Kind=c[5], PlayerPoint=c[6], NpcPoint=c[7], Order=int.Parse(c[8]), DemoSkip=bool.Parse(c[9]), WorldDeps=c[10] });
            }
            rows.Sort((a,b) => a.Order.CompareTo(b.Order));
        }

        public static bool TryMinute(string text, out int minute)
        {
            minute = 0;
            if (!DateTime.TryParseExact(text, new[]{"H:mm","HH:mm"}, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var time)) return false;
            minute = time.Hour * 60 + time.Minute;
            return true;
        }

        public StoryStage Find(string id) => rows.Find(s => s.Id == id);

        public StoryStage Resolve(int day, float hour)
        {
            var timed = rows.Where(s => s.Day == day && s.Kind == "time").ToList();
            int now = ((int)Math.Floor(hour * 60 + 0.0001) + 1080) % 1440; // story day starts at 06:00
            return timed.Where(s => (s.Minute + 1080) % 1440 <= now)
                .OrderByDescending(s => (s.Minute + 1080) % 1440)
                .ThenBy(s => now == (s.Minute + 1080) % 1440 ? s.Order : -s.Order)
                .FirstOrDefault() ?? timed.FirstOrDefault();
        }

    }
}
