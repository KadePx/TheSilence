using System;
using System.Collections.Generic;

namespace Silence.Core.Run
{
    [Serializable]
    public sealed class FactionService
    {
        public string Faction = "";
        public int Renown;
    }

    /// <summary>Service unlocks one optional exchange at launch. The ranks themselves give no stat bonuses.</summary>
    public static class Accolades
    {
        public const int MaxRank = 4, Cost = 10;

        public static int Required(int rank) => rank switch
        {
            1 => 0, 2 => 1, 3 => 4, 4 => 9,
            _ => throw new ArgumentOutOfRangeException(nameof(rank))
        };

        public static int Rank(int renown)
        {
            for (int rank = MaxRank; rank > 1; rank--)
                if (renown >= Required(rank)) return rank;
            return 1;
        }

        public static RelicDef AtRank(RunContent c, int rank) =>
            rank > 1 && rank <= MaxRank ? c.Relics.Find(x => x.AccoladeRank == rank && !x.Trophy && !x.Cursed) : null;

        /// <summary>Earned accolades this profile has not been shown yet, lowest rank first.</summary>
        public static List<RelicDef> Fresh(RunContent c, Profile p)
        {
            var fresh = new List<RelicDef>();
            int rank = Rank(p.Renown(c.Faction.Id));
            for (int tier = 2; tier <= rank; tier++)
            {
                var relic = AtRank(c, tier);
                if (relic != null && p.SeenAccolades?.Contains(relic.Id) != true) fresh.Add(relic);
            }
            return fresh;
        }

        /// <summary>Remember that these have been shown, so each is new only once.</summary>
        public static void MarkSeen(Profile p, List<RelicDef> shown)
        {
            p.SeenAccolades ??= new List<string>();
            foreach (var relic in shown)
                if (!p.SeenAccolades.Contains(relic.Id)) p.SeenAccolades.Add(relic.Id);
        }

        // Called once inside Unlocks.Record, while the previous best still describes the old profile.
        internal static void Record(RunState r, Profile p)
        {
            int before = p.Renown(r.Faction);
            p.Service ??= new List<FactionService>();
            var entry = p.Service.Find(s => s.Faction == r.Faction);
            if (entry == null)
            {
                entry = new FactionService { Faction = r.Faction };
                p.Service.Add(entry);
            }
            r.RenownGained = Math.Max(1, Math.Min(4, r.Sector)) + (r.Result == RunResult.Victory ? 1 : 0);
            entry.Renown = r.RenownAfter = before + r.RenownGained;
        }

        // Only called when constructing the run. A stale, locked or foreign choice costs nothing.
        internal static void Issue(RunState r, RunContent c, Profile p, string id)
        {
            if (string.IsNullOrEmpty(id) || p == null || r.Scrap < Cost || r.Relics.Contains(id)) return;
            int rank = Rank(p.Renown(r.Faction));
            for (int tier = 2; tier <= rank; tier++)
            {
                if (AtRank(c, tier)?.Id != id) continue;
                r.Scrap -= Cost;
                r.Accolade = id;
                RunRules.GainRelic(r, c, id);
                return;
            }
        }
    }
}
