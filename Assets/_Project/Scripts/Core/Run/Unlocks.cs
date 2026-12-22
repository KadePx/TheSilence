using System;
using System.Collections.Generic;
using System.Linq;
using Silence.Core.Random;

namespace Silence.Core.Run
{
    /// <summary>Long-term fleet history, hull unlocks and faction progress.</summary>
    [Serializable]
    public sealed class Profile
    {
        public List<string> Unlocked = new List<string>();
        /// <summary>The Fleet Log: sprite keys of every ship met in battle, on either side (rare variants end "_rare").</summary>
        public List<string> Seen = new List<string>();
        /// <summary>Of <see cref="Seen"/>, the ones the Fleet Log has not been opened on yet: it reveals them, once.</summary>
        public List<string> NewInLog = new List<string>();
        /// <summary>How many enemy ships of each kind you have destroyed (one entry per kind that has any).</summary>
        public List<ShipTally> Destroyed = new List<ShipTally>();
        public int Runs, Wins;
        public List<string> BriefedFactions = new List<string>();
        /// <summary>The best score each faction has finished a run with (one entry per faction that has one).</summary>
        public List<FactionBest> Bests = new List<FactionBest>();
        public List<FactionService> Service = new List<FactionService>();
        /// <summary>Relic ids of the accolades the flagship picker has already shown as new.</summary>
        public List<string> SeenAccolades = new List<string>();

        // Old profiles prove one finish per best score. Their total run count cannot be split by faction.
        public int Renown(string faction) =>
            Service?.Find(s => s.Faction == faction)?.Renown ?? (Best(faction) >= 0 ? 1 : 0);

        public int DestroyedOf(string art) => Destroyed?.Find(x => x.Art == art)?.Count ?? 0;

        /// <summary>The faction's best score so far, or -1 before its first counted run.</summary>
        public int Best(string faction)
        {
            var b = Bests?.Find(x => x.Faction == faction);
            return b == null ? -1 : b.Score;
        }
    }

    [Serializable]
    public sealed class ShipTally
    {
        public string Art = "";
        public int Count;
    }

    [Serializable]
    public sealed class FactionBest
    {
        public string Faction = "";
        public int Score;
    }

    /// <summary>
    /// Starter capitals and how they are unlocked. A hull with no goal is open from the first run; one with a goal
    /// opens, for good, at the end of the first run that meets it. A run begins with one of three starters dealt from
    /// the open ones.
    /// </summary>
    public static class Unlocks
    {
        /// <summary>Kept in <see cref="Profile.Unlocked"/> once the Chorus answers.</summary>
        public const string ChorusKey = "faction_chorus";

        /// <summary>The Chorus can be commanded once any run has reached the second sector (or any run has been won).</summary>
        public static bool ChorusOpen(Profile p) => p.Wins > 0 || p.Unlocked.Contains(ChorusKey);

        public static bool IsOpen(HullDef h, Profile p) => string.IsNullOrEmpty(h.Goal) || p.Unlocked.Contains(h.Id);

        public static List<HullDef> Starters(RunContent c) => c.Hulls.Where(h => h.Starter).ToList();

        /// <summary>Up to three open starters, dealt from the seed; each reroll deals again.</summary>
        public static List<HullDef> Deal(RunContent c, Profile p, long seed, int reroll = 0)
        {
            var open = Starters(c).Where(h => IsOpen(h, p)).ToList();
            var rng = new Pcg32(unchecked((ulong)seed), 91UL + (ulong)reroll);
            rng.Shuffle(open);
            return open.Take(3).ToList();
        }

        /// <summary>Whether a finished run met a goal.</summary>
        public static bool Met(string goal, RunState r) => GoalMet(goal, r) == true;

        // Unknown content must never be advertised as an attainable goal.
        public static HullDef NextGoal(RunState r, RunContent c, Profile p) =>
            c.Hulls.FirstOrDefault(h => h.Starter && !IsOpen(h, p) &&
                !string.IsNullOrWhiteSpace(h.Unlock) && GoalMet(h.Goal, r) == false);

        static bool? GoalMet(string goal, RunState r)
        {
            switch (goal)
            {
                case "sector2": return r.Sector >= 2;
                case "win": return r.Result == RunResult.Victory;
                case "elite": return r.ElitesWon >= 1;
                case "nemesis": return r.Nemesis.Id != "" && !r.Nemesis.Alive;
                case "ships4": return RunRules.LiveShips(r) >= 4;
                case "scrap300": return r.Scrap >= 300;
                default: return null;
            }
        }

        /// <summary>
        /// Count a finished run on the profile, once: the hulls whose goals it met are unlocked. Returns the hulls it
        /// unlocked (none the second time it is asked).
        /// </summary>
        public static List<HullDef> Record(RunState r, RunContent c, Profile p)
        {
            var opened = new List<HullDef>();
            if (r.Recorded || r.Phase != RunPhase.Over || r.Result == RunResult.Ongoing) return opened;
            r.Recorded = true;
            Accolades.Record(r, p); // before writing the first best score
            p.Runs++;
            if (!ChorusOpen(p) && (Met("sector2", r) || r.Result == RunResult.Victory))
            {
                p.Unlocked.Add(ChorusKey);
                r.OpenedChorus = true;
            }
            if (r.Result == RunResult.Victory) p.Wins++;
            // the faction's best score: beaten only if there was one to beat
            if (p.Bests == null) p.Bests = new List<FactionBest>();
            int score = RunRules.Score(r), best = p.Best(r.Faction);
            if (score > best)
            {
                r.NewBest = best >= 0;
                var entry = p.Bests.Find(x => x.Faction == r.Faction);
                if (entry == null) p.Bests.Add(new FactionBest { Faction = r.Faction, Score = score });
                else entry.Score = score;
            }
            foreach (var h in c.Hulls)
                if (!IsOpen(h, p) && Met(h.Goal, r))
                {
                    p.Unlocked.Add(h.Id);
                    (r.OpenedHulls ??= new List<string>()).Add(h.Id);
                    opened.Add(h);
                }
            return opened;
        }
    }
}
