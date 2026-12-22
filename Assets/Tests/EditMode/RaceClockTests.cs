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

        [TestCase("mine")]
        [TestCase("immune")]
        [TestCase("jump")]
        [TestCase("free")]
        [TestCase("smuggled")]
        [TestCase("spent")]
        [TestCase("third")]
        public void LanePreviewMatchesTravelWithoutMovingTheFleet(string scenario)
        {
            var c = ContentLoader.Load("chorus");
            var r = RunRules.NewRun(5, c);
            RunRules.AcceptEdict(r, c, 0);
            r.CurrentNode = 0;
            r.ConcordProgress = scenario == "third" ? 0 : c.Config.MineLead;
            r.ChorusProgress = c.Config.MineLead * 2;
            r.PlayerProgress = 0;
            r.Nemesis.Node = -1;
            r.Relics.Clear();
            bool jump = scenario == "jump" || scenario == "free" || scenario == "smuggled" || scenario == "spent";
            if (scenario == "immune") r.Relics.Add(c.Relics.First(x => x.MineProof).Id);
            if (scenario == "free") r.Relics.Add(c.Relics.First(x => x.FreeJumps).Id);
            if (scenario == "smuggled" || scenario == "spent") r.Relics.Add("smugglers_lane");
            if (scenario == "spent") r.SmugglerSector = r.Sector;
            int id = jump ? r.Nodes.First(n => n.Layer == 2).Id : r.Current.Next[0];
            if (jump) r.Current.Jumps.Add(id);
            r.Node(id).Kind = NodeKind.Battle;
            r.Escort.Hull = 1;
            int hull = r.Flagship.Hull, lead = r.ConcordProgress;
            string before = RunJson.ToJson(r);
            var cost = RunRules.LaneCost(r, c, id);
            Assert.AreEqual(before, RunJson.ToJson(r));
            Assert.AreEqual(jump, cost.jump);
            Assert.AreEqual(scenario == "smuggled", cost.smuggled);
            Assert.AreEqual(scenario == "mine" ? c.Config.MineDamage :
                scenario == "jump" || scenario == "spent" ? c.Config.JumpHullCost : 0, cost.hull);
            Assert.IsNull(RunRules.Travel(r, c, id));
            Assert.AreEqual(hull - cost.hull, r.Flagship.Hull);
            Assert.AreEqual(1, r.Escort.Hull);
            if (cost.smuggled) Assert.AreEqual(lead, r.ConcordProgress);
            if (scenario == "mine") StringAssert.Contains(c.Faction.RivalName, r.TravelNote);
        }

        [Test]
        public void YardPreviewIncludesUnpaidTimeAndMineImmunity()
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(5, c);
            r.CurrentNode = 0;
            r.Phase = RunPhase.Shipyard;
            r.Shop.Purchases = 2;
            r.Relics.Clear();
            r.PlayerProgress = 30;
            int delay = RunRules.YardDelay(r, c, 1);
            r.ConcordProgress = r.PlayerProgress + c.Config.MineLead - delay;
            Assert.IsFalse(RunRules.LanesMined(r, c, RunRules.YardDelay(r, c)));
            Assert.IsTrue(RunRules.LanesMined(r, c, delay));
            r.Shop.Purchases++;
            Assert.IsNull(RunRules.LeaveShipyard(r, c));
            Assert.IsTrue(RunRules.LanesMined(r, c));
            r.Relics.Add(c.Relics.First(x => x.MineProof).Id);
            Assert.IsFalse(RunRules.LanesMined(r, c, delay));
        }

        [Test]
        public void GreetingMemoryAndRecapSurviveReloadButNotANewRun()
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(5, c);
            r.Greetings = null; // old save
            Assert.IsTrue(RunRules.RememberGreeting(r, "yard:a"));
            r.Reward.Highlight = "Last shot";
            r.Reward.Breakdown = "Hull damage";
            var loaded = RunJson.FromJson(RunJson.ToJson(r));
            Assert.IsFalse(RunRules.RememberGreeting(loaded, "yard:a"));
            Assert.IsTrue(RunRules.RememberGreeting(loaded, "event:a"));
            Assert.AreEqual(r.Reward.Highlight, loaded.Reward.Highlight);
            Assert.AreEqual(r.Reward.Breakdown, loaded.Reward.Breakdown);
            Assert.IsTrue(RunRules.RememberGreeting(RunRules.NewRun(5, c), "yard:a"));
        }

        [Test]
        public void CondensedVictoryRequiresAPreviousWinAndAnOrdinaryBattleWithoutLosses()
        {
            var c = ContentLoader.Load();
            var r = AtFirstBattle(c);
            var enc = new EncounterDef { Id = "routine", Tier = 1 };
            r.Current.Encounter = r.PendingEncounter = enc.Id;
            var b = Duel(out var flag, out var enemy, false);
            enemy.IsCommander = false;
            enemy.Hull = 0;
            b.Outcome = OpenOutcome.Victory;
            bool Quick() => FieldBattle.RoutineVictory(r, enc, b);
            Assert.IsFalse(Quick());
            r.BattlesWon++;
            Assert.IsTrue(Quick());
            foreach (var kind in new[] { NodeKind.Event, NodeKind.Boss, NodeKind.Nemesis, NodeKind.Elite })
            {
                r.Current.Kind = kind;
                Assert.IsFalse(Quick());
            }
            r.Current.Kind = NodeKind.Battle;
            foreach (int tier in new[] { 0, 2, 3, 4, 5 }) { enc.Tier = tier; Assert.IsFalse(Quick()); }
            enc.Tier = 1;
            enc.Then = "chain";
            Assert.IsFalse(Quick());
            enc.Then = "";
            b.IsGate = true;
            Assert.IsFalse(Quick());
            b.IsGate = false;
            b.Outcome = OpenOutcome.Withdrawal;
            Assert.IsFalse(Quick());
            b.Outcome = OpenOutcome.Defeat;
            Assert.IsFalse(Quick());
            b.Outcome = OpenOutcome.Victory;
            enemy.Rare = true;
            Assert.IsFalse(Quick());
            enemy.Rare = false;
            Assert.IsTrue(Quick());
            flag.Hull = 0;
            Assert.IsFalse(Quick());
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
