using System.Collections.Generic;
using System.Linq;
using Silence.Core.Battle;

namespace Silence.Core.Run
{
    /// <summary>
    /// What the run takes back from a finished battle, whichever rules fought it: the hex battle
    /// (<see cref="Battle.Battle"/>) or the field (<see cref="Open.OpenBattle"/>, through <see cref="FieldBattle"/>).
    /// <see cref="RunRules.FinishBattle(RunState, RunContent, BattleResult)"/> reads only this.
    /// </summary>
    public sealed class BattleResult
    {
        public BattleOutcome Outcome;
        public int Turns;
        /// <summary>Ordinals (crew) left after the fight.</summary>
        public int Ordinals;
        public int OrdinalsExpended;
        /// <summary>Craft in the hangar plus craft still out at the end; -1 when the fight did not touch them.</summary>
        public int Darts = -1;
        /// <summary>Hull of each run ship at the end, by index into <see cref="RunState.Ships"/>; -1: it did not fight.</summary>
        public int[] Hull = new int[0];
        /// <summary>Critical hits the flagship took (each wounds an officer).</summary>
        public int FlagshipCrits;
        /// <summary>Rare enemy variants destroyed (each pays a bounty on a win).</summary>
        public int RareKills;
        /// <summary>Scrap picked up from the table during the fight (paid on a win).</summary>
        public int Salvage;
        /// <summary>Junk card ids still in the deck at the end.</summary>
        public List<string> Junk = new List<string>();
        /// <summary>Names of lost ships whose Echoes the Silence wore and the fleet destroyed (R13).</summary>
        public List<string> LaidToRest = new List<string>();

        public bool CommanderPresent, CommanderKilled, CommanderEscaped;
        public int CommanderHull;
        /// <summary>Damage the commander took, by source ("lance", "guns", "craft", "other").</summary>
        public Dictionary<string, int> CommanderDamage = new Dictionary<string, int>();
        /// <summary>The run slot of the ship that did the commander the most hull damage (R12), or -1. The hex battle leaves it -1.</summary>
        public int CommanderQuarry = -1;

        public bool Fought(int ship) => ship < Hull.Length && Hull[ship] >= 0;
        public bool Lost(int ship) => Fought(ship) && Hull[ship] == 0;
        /// <summary>Any ship of the fleet was destroyed.</summary>
        public bool AnyLost => Enumerable.Range(0, Hull.Length).Any(Lost);
        /// <summary>A ship other than the flagship was destroyed.</summary>
        public bool EscortLost => Enumerable.Range(1, System.Math.Max(0, Hull.Length - 1)).Any(Lost);

        /// <summary>The result of a hex battle. Run ships map to units by the flagship flag, as they were added.</summary>
        public static BattleResult From(Battle.Battle b, int ships)
        {
            var res = new BattleResult
            {
                Outcome = b.Outcome, Turns = b.Turn, Ordinals = b.Ordinals, OrdinalsExpended = b.OrdinalsExpended,
                Darts = b.DartsInHangar >= 0 ? b.DartsInHangar + b.PlayerCraftCount() : -1,
                Hull = Enumerable.Repeat(-1, ships).ToArray(),
            };
            var players = b.Units.Where(u => u.Side == Side.Player && u.IsCapital).ToList();
            for (int i = 0; i < ships; i++)
            {
                var unit = players.Find(u => u.IsFlagship == (i == RunRules.FlagshipIndex));
                if (unit != null) res.Hull[i] = unit.Alive ? unit.Hull : 0;
            }
            var flag = players.Find(u => u.IsFlagship);
            if (flag != null) res.FlagshipCrits = flag.Alive ? b.Log.Count(e => e.Kind == EventKind.Critical && e.UnitId == flag.Id) : -1;
            foreach (var pile in new[] { b.Deck.DrawPile, b.Deck.Hand, b.Deck.Discard })
                foreach (var card in pile)
                    if (card.Def.IsJunk) res.Junk.Add(card.Def.Id);
            var commander = b.Units.Find(u => u.IsCommander);
            if (commander != null)
            {
                res.CommanderPresent = true;
                res.CommanderKilled = !commander.Alive && !commander.Escaped;
                res.CommanderEscaped = commander.Escaped;
                res.CommanderHull = commander.Hull;
                foreach (var kv in b.CommanderDamage) res.CommanderDamage[kv.Key] = kv.Value;
            }
            return res;
        }
    }
}
