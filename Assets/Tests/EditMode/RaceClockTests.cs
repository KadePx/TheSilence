using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The race clock a field fight carries, and a nemesis commander's two lines.</summary>
    public class RaceClockTests
    {
        static RunState AtFirstBattle(RunContent c)
        {
            var r = RunRules.NewRun(5, c);
            r.Field = true;
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            Assert.AreEqual(RunPhase.Battle, r.Phase);
            return r;
        }

        [Test]
        public void AFieldBattleCarriesTheRaceTurnAndTurnLimit()
        {
            var c = ContentLoader.Load();
            var b = FieldBattle.Build(AtFirstBattle(c), c);
            Assert.AreEqual(c.Config.LongBattleTurns, b.RaceTurn);
            Assert.AreEqual(c.Config.LongBattleDelay, b.RaceDelay);
            Assert.AreEqual(c.Config.WithdrawalDelay, b.WithdrawalDelay);
            Assert.Greater(b.TurnLimit, b.RaceTurn);
            Assert.IsFalse(b.IsGate, "the first fight is not a gate");
        }

        [Test]
        public void ANemesisFightCarriesItsCommandersLines()
        {
            var c = ContentLoader.Load();
            var r = AtFirstBattle(c);
            r.PendingEncounter = RunRules.NemesisEncounterId;
            var b = FieldBattle.Build(r, c);
            var def = c.Nemesis(r.Nemesis.Id);
            Assert.AreEqual(def.Name, b.CommanderName);
            Assert.AreEqual(def.BarkHurt, b.BarkHurt);
            Assert.AreEqual(def.BarkDeath, b.BarkDeath);
        }

        [Test]
        public void EveryCommanderHasBothLines([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            foreach (var n in c.Nemeses)
            {
                Assert.IsNotEmpty(n.BarkHurt, n.Id);
                Assert.IsNotEmpty(n.BarkDeath, n.Id);
            }
        }

        static OpenBattle Duel(out OpenShip flag, out OpenShip boss, bool lines = true)
        {
            var b = new OpenBattle(2) { RangeBands = false, FocusFire = false, Momentum = false };
            if (lines) { b.CommanderName = "Test"; b.BarkHurt = "hurt"; b.BarkDeath = "dead"; }
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            boss = b.Add(OpenContent.Escort("Boss"), 7000, 0, 180, 0);
            boss.IsCommander = true;
            boss.Hull = boss.MaxHull = 40;
            b.Start();
            return b;
        }

        static readonly OpenWeapon Gun = new OpenWeapon { Name = "Test", Fore = true, Sides = true, Aft = true, Range = 30000, Damage = 9 };

        [Test]
        public void TheCommanderSpeaksOnceWhenItFirstFallsBelowHalf()
        {
            var b = Duel(out var flag, out var boss);
            b.Hit(flag, Gun, boss);
            Assert.IsFalse(b.Log.Any(e => e.Kind == OpenEventKind.Comms), "still above half");
            while (boss.Hull * 2 >= boss.MaxHull) b.Hit(flag, Gun, boss);
            b.Hit(flag, new OpenWeapon { Name = "Tap", Fore = true, Sides = true, Aft = true, Range = 30000, Damage = 6 }, boss);
            Assert.IsTrue(boss.Alive);
            Assert.AreEqual(1, b.Log.Count(e => e.Kind == OpenEventKind.Comms && e.Text == "hurt"));
        }

        [Test]
        public void ItsLastWordsComeWithTheKillingBlow()
        {
            var b = Duel(out var flag, out var boss);
            while (boss.Alive) b.Hit(flag, Gun, boss);
            int said = b.Log.FindIndex(e => e.Kind == OpenEventKind.Comms && e.Text == "dead");
            Assert.GreaterOrEqual(said, 0);
            Assert.Less(said, b.Log.FindIndex(e => e.Kind == OpenEventKind.Destroyed && e.ShipId == boss.Id), "the line before the wreck");
        }

        [Test]
        public void AFightWithNoLinesSaysNothing()
        {
            var b = Duel(out var flag, out var boss, lines: false);
            while (boss.Alive) b.Hit(flag, Gun, boss);
            Assert.IsFalse(b.Log.Any(e => e.Kind == OpenEventKind.Comms));
        }
    }
}
