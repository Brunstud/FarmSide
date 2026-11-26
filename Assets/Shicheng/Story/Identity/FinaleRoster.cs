using System;
using System.Collections.Generic;

namespace FarmSide.Story.Identity
{
    /// <summary>Finale robot layer (Finale.md M7.3): A = Tea (fastest), B = Chase 1, C = died inside the Finale (slowest).</summary>
    public enum RobotLayer { A, B, C }

    /// <summary>One robot of the Finale roster: its layer, the name written on it, and its saved sex / VRM model.</summary>
    public struct RobotSlot
    {
        public RobotLayer Layer;
        public string Name;
        /// <summary>Sunshine number of the name's owner (#1 ...).</summary>
        public int SourceIndex;
        public SunshineSex Sex;
        public string Model;
        /// <summary>C layer: which Finale death of this run it is (1 = the first), used to find the death spot. 0 otherwise.</summary>
        public int FinaleDeathNumber;

        public override string ToString() => $"{Layer}:{Name}";
    }

    /// <summary>One name on the Finale name wall (Finale.md M7.3).</summary>
    public struct WallName
    {
        public string Name;
        public bool Crossed;
        /// <summary>Sunshine number (#4 = Sora).</summary>
        public int Index;
        public SunshineSex Sex;
        public string Model;
        /// <summary>A death of this run (not #1-#3 or Sora).</summary>
        public bool IsRunDeath;
        public DeathCause Cause;
        /// <summary>For Finale deaths: 1 = the first Finale death of this run. 0 otherwise.</summary>
        public int FinaleDeathNumber;

        public override string ToString() => Crossed ? $"~{Name}~" : Name;
    }

    /// <summary>Every cap of the Finale roster (FinaleConfig holds the tuned values).</summary>
    [Serializable]
    public sealed class FinaleRosterLimits
    {
        /// <summary>A layer: at most this many robots.</summary>
        public int aCap = 3;
        /// <summary>A layer: Tea deaths of this run add at most this many robots to the base #1, #2.</summary>
        public int teaExtraCap = 1;
        /// <summary>A + B at the entrance: at most this many (A takes its places first).</summary>
        public int entryCap = 6;
        /// <summary>A + B + C: at most this many.</summary>
        public int totalCap = 12;
    }

    /// <summary>
    /// P1-a patch + V0.5 S3 (Finale.md M7.3): how many robots of each layer the Finale has, and whose names + sex/models
    /// they carry. Pure logic over a <see cref="SunshineIdentity"/>:
    ///   A = #1, #2 (Tea) + min(Tea deaths of this run, teaExtraCap), at most aCap;
    ///   B = #3 (Chase 1) + Chase 1 deaths of this run, while A + B &lt;= entryCap (A first);
    ///   C = one per Finale death of this run, while A + B + C &lt;= totalCap.
    /// Within a layer the names are the layer's sources (oldest first); when there are more sources than robots the
    /// newest names replace the oldest ones. No deaths at all = 3 robots (2 A + 1 B; 2 Male + 1 Female, never Sora).
    /// </summary>
    public static class FinaleRoster
    {
        /// <summary>#1, #2 are the A layer's base names; #3 is the B layer's.</summary>
        public const int BaseA = 2;
        public const int BaseB = 1;

        public static List<RobotSlot> Build(SunshineIdentity run, FinaleRosterLimits limits)
        {
            var result = new List<RobotSlot>();
            if (run == null) return result;
            limits ??= new FinaleRosterLimits();

            var aSources = new List<IdentityRecord>();
            var bSources = new List<IdentityRecord>();
            var cSources = new List<IdentityRecord>();
            foreach (var p in run.Predecessors)
                (p.Cause == DeathCause.Chase1 ? bSources : aSources).Add(p);
            foreach (var h in run.History)
            {
                if (h.Cause == DeathCause.Tea) aSources.Add(h);
                else if (h.Cause == DeathCause.Chase1) bSources.Add(h);
                else cSources.Add(h);
            }

            int total = Math.Max(0, limits.totalCap);
            int entry = Math.Min(Math.Max(0, limits.entryCap), total);
            int teaDeaths = run.TeaDeaths;
            int aCount = Math.Min(BaseA + Math.Min(teaDeaths, Math.Max(0, limits.teaExtraCap)), Math.Max(0, limits.aCap));
            aCount = Math.Min(Math.Min(aCount, aSources.Count), entry);
            int bCount = Math.Min(Math.Min(BaseB + run.Chase1Deaths, bSources.Count), entry - aCount);
            int cCount = Math.Min(cSources.Count, total - aCount - bCount);

            AddNewest(result, aSources, aCount, RobotLayer.A);
            AddNewest(result, bSources, bCount, RobotLayer.B);
            AddNewest(result, cSources, Math.Max(0, cCount), RobotLayer.C);
            return result;
        }

        /// <summary>The newest <paramref name="count"/> sources, oldest of them first.</summary>
        static void AddNewest(List<RobotSlot> into, List<IdentityRecord> sources, int count, RobotLayer layer)
        {
            int first = Math.Max(0, sources.Count - Math.Max(0, count));
            for (int i = first; i < sources.Count; i++)
                into.Add(new RobotSlot
                {
                    Layer = layer,
                    Name = sources[i].Name,
                    SourceIndex = sources[i].Index,
                    Sex = sources[i].Sex,
                    Model = SunshineAvatar.NormalizeModel(sources[i].Model, sources[i].Sex),
                    FinaleDeathNumber = layer == RobotLayer.C ? i + 1 : 0,
                });
        }

        public static int Count(List<RobotSlot> roster, RobotLayer layer)
        {
            int n = 0;
            if (roster != null) foreach (var s in roster) if (s.Layer == layer) n++;
            return n;
        }

        /// <summary>
        /// The name wall, top to bottom: #1, #2, #3 (crossed), Sora (not crossed, Female), then every death of this run in
        /// order (crossed; Tea, Chase 1 and Finale alike).
        /// </summary>
        public static List<WallName> WallNames(SunshineIdentity run)
        {
            var list = new List<WallName>();
            if (run == null) return list;
            foreach (var p in run.Predecessors)
                list.Add(new WallName
                {
                    Name = p.Name,
                    Crossed = true,
                    Index = p.Index,
                    Sex = p.Sex,
                    Model = SunshineAvatar.NormalizeModel(p.Model, p.Sex),
                    Cause = p.Cause,
                });
            list.Add(new WallName
            {
                Name = SunshineIdentity.FixedName,
                Crossed = false,
                Index = SunshineIdentity.FixedIndex,
                Sex = SunshineIdentity.FixedSex,
                Model = SunshineIdentity.FixedModel,
            });
            int finale = 0;
            foreach (var h in run.History)
                list.Add(new WallName
                {
                    Name = h.Name,
                    Crossed = true,
                    Index = h.Index,
                    Sex = h.Sex,
                    Model = SunshineAvatar.NormalizeModel(h.Model, h.Sex),
                    IsRunDeath = true,
                    Cause = h.Cause,
                    FinaleDeathNumber = h.Cause == DeathCause.Finale ? ++finale : 0,
                });
            return list;
        }
    }
}
