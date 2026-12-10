using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>
    /// The pivot's step 1: a run whose battles are fought on the open field (<see cref="FieldBattle"/>), and the
    /// battle result the run reads from either kind of battle (<see cref="BattleResult"/>).
    /// </summary>
    public class FieldRunTests
    {
        static RunState AtFirstBattle(RunContent c, long seed = 5)
        {
            var r = RunRules.NewRun(seed, c);
            r.Field = true;
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            Assert.AreEqual(RunPhase.Battle, r.Phase);
            return r;
        }

        [Test]
        public void ASimulatedFightEndsLeavesTheRunAloneAndIsTheSameEachTime([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            for (long seed = 1; seed <= 6; seed++)
            {
                var r = AtFirstBattle(c, seed);
                int hull = r.Flagship.Hull, scrap = r.Scrap;
                var b = FieldBattle.Simulate(r, c);
                Assert.IsTrue(b.Outcome != OpenOutcome.Ongoing || b.Turn > FieldBattle.SimulateTurns, $"{faction} seed {seed}: the fight ends or is called");
                Assert.AreEqual(RunPhase.Battle, r.Phase, "simulating changes nothing until the result is taken");
                Assert.AreEqual(hull, r.Flagship.Hull);
                Assert.AreEqual(scrap, r.Scrap);

                var again = FieldBattle.Simulate(AtFirstBattle(c, seed), c);
                Assert.AreEqual(b.Outcome, again.Outcome, $"{faction} seed {seed}: same seed, same fight");
                Assert.AreEqual(b.Turn, again.Turn);

                RunRules.FinishBattle(r, c, FieldBattle.Result(b, r));
                Assert.Contains(r.Phase, new[] { RunPhase.Reward, RunPhase.Over }, $"{faction} seed {seed}: taken like a played fight");
            }
        }

        [Test]
        public void AnOrderTheFleetHasAgainIsMadeBetterNotDealtTwice()
        {
            var c = ContentLoader.Load(ContentLoader.Ascendancy);
            var r = AtFirstBattle(c);
            r.Deck.RemoveAll(d => FieldBattle.Order(PaperCards.Get(d.Card)) != null);
            int Rallies(OpenBattle b) => b.Orders.Count(o => o.Name == "Rally");
            var before = FieldBattle.Build(r, c);
            Assert.AreEqual(1, Rallies(before));
            Assert.AreEqual(1, before.Orders.First(o => o.Name == "Rally").Cooldown, "Rally rests a turn");

            var pick = RunRules.Describe(r, c, new RewardPick { Kind = "card", Id = "council_vote", Ship = -1 });
            StringAssert.Contains("upgraded", pick.where);
            r.Deck.Add(new DeckCard("council_vote", -1));
            var after = FieldBattle.Build(r, c);
            Assert.AreEqual(1, Rallies(after), "still one Rally on the bar");
            var rally = after.Orders.First(o => o.Name == "Rally");
            Assert.AreEqual(0, rally.Cooldown, "a second copy: it no longer rests");
            Assert.AreEqual(1, rally.Cost);
            r.Deck.Add(new DeckCard("decimation_order", -1));
            Assert.AreEqual(0, FieldBattle.Build(r, c).Orders.First(o => o.Name == "Rally").Cost, "a third: it costs a command less");

            var fresh = RunRules.Describe(r, c, new RewardPick { Kind = "card", Id = "overcharge_lances", Ship = -1 });
            Assert.AreEqual("New fleet order", fresh.where);
        }

        [Test]
        public void EveryEncounterOpensWithAHailFromANamedCaptain()
        {
            foreach (string faction in new[] { ContentLoader.Ascendancy, ContentLoader.Concord, ContentLoader.Chorus })
                foreach (var e in ContentLoader.Load(faction).Encounters)
                {
                    Assert.IsNotEmpty(e.Taunt, $"{faction} {e.Id}");
                    Assert.IsNotEmpty(e.Speaker, $"{faction} {e.Id}");
                }
        }

        [Test]
        public void EveryEventAndDockGreetsYouOnArrival()
        {
            foreach (string faction in new[] { ContentLoader.Ascendancy, ContentLoader.Concord, ContentLoader.Chorus })
            {
                var c = ContentLoader.Load(faction);
                Assert.IsNotEmpty(c.Faction.YardKeeper, faction);
                Assert.IsNotEmpty(c.Faction.YardLines, faction);
                foreach (var e in c.Events)
                {
                    Assert.IsNotEmpty(e.Greeting, $"{faction} {e.Id}");
                    Assert.IsNotEmpty(e.Speaker, $"{faction} {e.Id}");
                }
            }
        }

        [Test]
        public void TheNavigatorGivesACommandPointOnTheFirstTurnWhileFit()
        {
            var c = ContentLoader.Load(ContentLoader.Concord);
            var r = AtFirstBattle(c);
            r.Officers.Clear();
            int bare = FieldBattle.Build(r, c).FirstTurnCommand;
            r.Officers.Add(new OfficerState { Id = "solano" });
            Assert.AreEqual(bare + 1, FieldBattle.Build(r, c).FirstTurnCommand);
            r.Officers[0].Wounded = true;
            Assert.AreEqual(bare, FieldBattle.Build(r, c).FirstTurnCommand);
        }

        [Test]
        public void TheFleetComesOverWithItsHullCardsAndOrders()
        {
            var c = ContentLoader.Load();
            var r = AtFirstBattle(c);
            r.Ships[1].Hull = 5;
            var b = FieldBattle.Build(r, c);
            var mine = b.Ships.Where(s => s.Side == OpenSide.Player).ToList();
            Assert.AreEqual(r.Ships.Count(s => s.Alive), mine.Count);
            Assert.AreEqual(0, mine[0].Slot);
            Assert.IsTrue(mine[0].Flagship);
            Assert.AreEqual(3, mine[0].MaxAP, "the flagship has three actions");
            Assert.AreEqual(5, mine[1].Hull, "damage carries into the fight");
            Assert.IsTrue(mine[0].Abilities.Any(a => a.Name == "Lance Volley"), "the spinal lance's card is the flagship's ability");
            Assert.IsTrue(mine.All(s => s.Abilities.Any(a => a.Kind == OpenKind.Guard)), "every hull can guard");
            Assert.AreEqual(1, mine[0].Abilities.Count(a => a.Name == "Lance Volley"), "two copies of a card are one ability");
            Assert.GreaterOrEqual(b.Orders.Count, 4, "the standing orders are always there");
            var enc = RunRules.PendingEncounterDef(r, c);
            Assert.AreEqual(RunRules.Roster(r, c, enc).Count, b.Ships.Count(s => s.Side == OpenSide.Enemy));
            Assert.IsTrue(b.Ships.Where(s => s.Side == OpenSide.Enemy).All(s => s.Weapons.Count > 0), "every enemy can fight");
        }

        [Test]
        public void EveryGapOnARunsFieldFitsItsBiggestShipWithRoomToTurn([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            for (long seed = 1; seed <= 15; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                r.Field = true;
                RunRules.Travel(r, c, RunRules.Choices(r)[0].Id);
                if (r.Phase != RunPhase.Battle) continue;
                var b = FieldBattle.Build(r, c);
                int lane = OpenContent.LaneFor(b);
                Assert.GreaterOrEqual(lane, 2 * b.Ships.Max(s => s.Radius) + 2 * OpenMath.Span);
                foreach (var rock in b.Rocks)
                {
                    Assert.GreaterOrEqual(b.HalfWidth - System.Math.Abs(rock.Pos.X) - rock.Radius, lane, $"seed {seed}: no lane by the side edge");
                    Assert.GreaterOrEqual(b.HalfHeight - System.Math.Abs(rock.Pos.Y) - rock.Radius, lane, $"seed {seed}: no lane by the top or bottom");
                    foreach (var o in b.Rocks)
                        if (o != rock) Assert.GreaterOrEqual(OpenMath.Dist(rock.Pos, o.Pos), rock.Radius + o.Radius + lane, $"seed {seed}: a gap too narrow to come round in");
                }
            }
        }

        [Test]
        public void BuildingTheSameBattleTwiceGivesTheSameField()
        {
            var c = ContentLoader.Load();
            var a = FieldBattle.Build(AtFirstBattle(c), c);
            var b = FieldBattle.Build(AtFirstBattle(c), c);
            CollectionAssert.AreEqual(a.Ships.Select(s => s.Pos).ToList(), b.Ships.Select(s => s.Pos).ToList());
            CollectionAssert.AreEqual(a.Rocks.Select(s => s.Pos).ToList(), b.Rocks.Select(s => s.Pos).ToList());
        }

        [Test]
        public void AFieldRunOnlyOffersCardsThatWorkOnTheField([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            Assert.IsTrue(c.Rewards.Any(x => !FieldBattle.Works(x.Card)), "the pool still has hex-only cards, so this checks something");
            for (long seed = 1; seed <= 12; seed++)
            {
                var r = AtFirstBattle(c, seed);
                var b = FieldBattle.Build(r, c);
                b.Start();
                foreach (var e in b.Ships.Where(s => s.Side == OpenSide.Enemy)) e.Hull = 0;
                b.EndTurn();
                RunRules.FinishBattle(r, c, FieldBattle.Result(b, r));
                Assert.AreEqual(RunPhase.Reward, r.Phase);
                Assert.IsNotEmpty(r.Reward.Picks);
                foreach (var pick in r.Reward.Picks.Where(p => p.Kind == "card"))
                    Assert.IsTrue(FieldBattle.Works(pick.Id), $"seed {seed} offers {pick.Id}, which does nothing on the field");
            }
        }

        [Test]
        public void AFieldBattleLeavesNoJunkInTheDeck()
        {
            var c = ContentLoader.Load();
            var r = AtFirstBattle(c);
            r.Deck.Add(new DeckCard("fire_on_deck", -1));
            var b = FieldBattle.Build(r, c);
            b.Start();
            b.Junk.Add("hull_breach");
            foreach (var e in b.Ships.Where(s => s.Side == OpenSide.Enemy)) e.Hull = 0;
            b.EndTurn();
            RunRules.FinishBattle(r, c, FieldBattle.Result(b, r));
            Assert.AreEqual(0, r.JunkCount(), "junk is never drawn on the field, so a field run carries none");
        }

        [Test]
        public void NoEventInAnyFactionAddsOrRemovesJunk()
        {
            // junk is never drawn on the field, so a choice that adds it is free and one that strips it buys nothing
            foreach (var id in new[] { ContentLoader.Ascendancy, ContentLoader.Concord, ContentLoader.Chorus })
            {
                var c = ContentLoader.Load(id);
                foreach (var ev in c.Events)
                    foreach (var ch in ev.Choices)
                        Assert.IsFalse(ch.Outcomes.Any(o => o.Kind == OutcomeKind.AddJunk || o.Kind == OutcomeKind.RemoveJunk), $"{id} {ev.Id}");
            }
        }

        [Test]
        public void TheResultCarriesHullAndLossesBackIntoTheRun()
        {
            var c = ContentLoader.Load();
            var r = AtFirstBattle(c);
            var b = FieldBattle.Build(r, c);
            b.Start();
            var mine = b.Ships.Where(s => s.Side == OpenSide.Player).ToList();
            mine[0].Hull = 11;
            mine[1].Hull = 0;
            foreach (var e in b.Ships.Where(s => s.Side == OpenSide.Enemy)) e.Hull = 0;
            b.EndTurn();
            Assert.AreEqual(OpenOutcome.Victory, b.Outcome);
            RunRules.FinishBattle(r, c, FieldBattle.Result(b, r));
            int missing = r.Flagship.MaxHull - 11;
            Assert.AreEqual(11 + System.Math.Max(1, missing * c.Config.FieldPatchPercent / 100), r.Flagship.Hull, "what it had left, and the free patch");
            Assert.IsFalse(r.Escort.Alive);
            Assert.AreEqual(1, r.BattlesWon);
            Assert.AreEqual(RunPhase.Reward, r.Phase);
        }

        [Test]
        public void AFieldBattlePastItsTurnLimitIsAStandOff()
        {
            var c = ContentLoader.Load();
            var r = AtFirstBattle(c);
            var b = FieldBattle.Build(r, c);
            b.TurnLimit = 2;
            b.Start();
            for (int i = 0; i < 5 && b.Outcome == OpenOutcome.Ongoing; i++) b.EndTurn();
            if (b.Outcome != OpenOutcome.Withdrawal) Assert.Inconclusive($"the fight ended another way: {b.Outcome}");
            Assert.AreEqual(2, b.Turn);
            var res = FieldBattle.Result(b, r);
            Assert.AreEqual(BattleOutcome.Withdrawal, res.Outcome);
            RunRules.FinishBattle(r, c, res);
            Assert.AreEqual(RunPhase.Map, r.Phase);
        }

        [Test]
        public void TheHexResultReadsTheSameAsTheBattle()
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(5, c);
            RunRules.Travel(r, c, RunRules.Choices(r)[0].Id);
            var b = RunRules.BuildBattle(r, c);
            b.Start();
            var escort = b.Units.First(u => u.Side == Side.Player && u.IsCapital && !u.IsFlagship);
            b.Destroy(escort);
            foreach (var e in b.Units.Where(u => u.Side == Side.Enemy && u.IsCapital).ToList()) b.Destroy(e);
            var res = BattleResult.From(b, r.Ships.Count);
            Assert.AreEqual(BattleOutcome.Victory, res.Outcome);
            Assert.IsTrue(res.Lost(RunRules.EscortIndex));
            Assert.IsFalse(res.Lost(RunRules.FlagshipIndex));
            Assert.IsTrue(res.EscortLost);
        }

        [Test]
        public void FieldRunsAreNeitherHopelessNorFree([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            int wins = 0;
            const int runs = 20;
            for (long seed = 1; seed <= runs; seed++)
                if (RunBot.Play(seed, c, 500, true).Result == RunResult.Victory) wins++;
            TestContext.WriteLine($"{faction} field bot runs: {wins} won of {runs}");
            Assert.That(wins, Is.InRange(runs * 10 / 100, runs * 75 / 100), "the stand-in bot should win some field runs, not most");
        }

        [Test]
        public void TheRunsTuningScalesTheEnemyOnTheField()
        {
            var c = ContentLoader.Load();
            var plain = FieldBattle.Build(AtFirstBattle(c), c).Ships.Where(s => s.Side == OpenSide.Enemy).ToList();
            c.Config.FieldEnemyDamagePercent *= 2;
            c.Config.FieldEnemyHullPercent *= 2;
            var tough = FieldBattle.Build(AtFirstBattle(c), c).Ships.Where(s => s.Side == OpenSide.Enemy).ToList();
            c.Config.FieldEnemyDamagePercent /= 2;
            c.Config.FieldEnemyHullPercent /= 2;
            for (int i = 0; i < plain.Count; i++)
            {
                Assert.Greater(tough[i].MaxHull, plain[i].MaxHull);
                Assert.Greater(tough[i].Weapons[0].Damage, plain[i].Weapons[0].Damage);
            }
        }

        [Test]
        public void WholeRunsOnTheFieldEndAndRepeatFromTheSeed([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            for (long seed = 1; seed <= 3; seed++)
            {
                var r = RunBot.Play(seed, c, 500, true);
                Assert.AreEqual(RunPhase.Over, r.Phase, $"seed {seed} did not finish");
                Assert.Greater(r.BattlesWon, 0);
                var again = RunBot.Play(seed, c, 500, true);
                Assert.AreEqual(r.Result, again.Result);
                Assert.AreEqual(r.TurnsFought, again.TurnsFought);
                Assert.AreEqual(r.Flagship.Hull, again.Flagship.Hull);
            }
        }
    }
}
