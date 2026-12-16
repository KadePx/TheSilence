using System.Linq;
using Silence.Core.Battle;
using Silence.Core.Run;

namespace Silence.Tests
{
    /// <summary>Shared steps for tests that walk a run: settle the pending fight without playing it.</summary>
    public static class TestRuns
    {
        /// <summary>The pending fight ends in a win with every ship as it went in.</summary>
        public static void Win(RunState r, RunContent c, int turns = 5)
            => RunRules.FinishBattle(r, c, new BattleResult
            {
                Outcome = BattleOutcome.Victory, Turns = turns, Ordinals = r.Ordinals, Darts = r.Darts,
                Hull = r.Ships.Select(s => s.Hull).ToArray(),
            });

        /// <summary>The pending fight is lost with the flagship.</summary>
        public static void Lose(RunState r, RunContent c, int turns = 5)
            => RunRules.FinishBattle(r, c, new BattleResult
            {
                Outcome = BattleOutcome.Defeat, Turns = turns, Ordinals = r.Ordinals, Darts = r.Darts,
                Hull = r.Ships.Select(_ => 0).ToArray(),
            });
    }
}
