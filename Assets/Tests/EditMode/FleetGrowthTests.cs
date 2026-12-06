using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>Growing the fleet on a field run: a cap that rises by sector, prizes from hard fights, hulls for sale.</summary>
    public class FleetGrowthTests
    {
        static RunState FieldRun(RunContent c, long seed = 3)
        {
            var r = RunRules.NewRun(seed, c);
            r.Field = true;
            return r;
        }

        /// <summary>Win the fight at the first node, fought as the given encounter.</summary>
        static RunState Won(RunContent c, string encounter, long seed = 5)
        {
            var r = FieldRun(c, seed);
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            Assert.AreEqual(RunPhase.Battle, r.Phase);
            r.PendingEncounter = encounter;
            var b = FieldBattle.Build(r, c);
            b.Start();
            foreach (var e in b.Ships.Where(s => s.Side == OpenSide.Enemy)) e.Hull = 0;
            b.EndTurn();
            RunRules.FinishBattle(r, c, FieldBattle.Result(b, r));
            Assert.AreEqual(RunPhase.Reward, r.Phase);
            return r;
        }

        [Test]
        public void EveryHullComesWithWhatFitsIt([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            Assert.GreaterOrEqual(c.Hulls.Count(h => h.Sale), 4);
            Assert.GreaterOrEqual(c.Hulls.Count(h => h.Prize), 2);
            foreach (var h in c.Hulls)
            {
                Assert.IsNotNull(UnitLibrary.Get(h.Unit), h.Id);
                Assert.IsNotEmpty(h.Hardpoints, h.Id);
                Assert.IsTrue(h.Hardpoints.All(s => s == Fleet.Small || s == Fleet.Medium || s == Fleet.Large || s == Fleet.System), h.Id);
                Assert.LessOrEqual(h.Fit.Count, h.Hardpoints.Count, h.Id);
                for (int k = 0; k < h.Fit.Count; k++)
                {
                    if (string.IsNullOrEmpty(h.Fit[k])) continue;
                    Assert.IsTrue(Fleet.IsItem(h.Fit[k]), $"{h.Id}: {h.Fit[k]}");
                    Assert.IsTrue(Fleet.Fits(Fleet.SizeOf(h.Fit[k]), h.Hardpoints[k]), $"{h.Id}: {h.Fit[k]} in {h.Hardpoints[k]}");
                }
                if (h.Sale) Assert.Greater(h.Price, 0, h.Id);
            }
        }

        [Test]
        public void TheFleetCapRisesSectorBySector()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            Assert.AreEqual(3, RunRules.FleetCap(r, c));
            r.Sector = 2;
            Assert.AreEqual(5, RunRules.FleetCap(r, c));
            r.Sector = 3;
            Assert.AreEqual(6, RunRules.FleetCap(r, c));
            r.Sector = 4;
            Assert.AreEqual(6, RunRules.FleetCap(r, c), "the last holds after");
        }

        [Test]
        public void ANewShipJoinsWithItsWeaponsFittedAndFightsInTheNextBattle()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            Assert.IsNull(RunRules.AddShip(r, c, "verdict"));
            Assert.AreEqual(3, r.Ships.Count);
            var ship = r.Ships[2];
            Assert.AreEqual("verdict", ship.HullId);
            Assert.AreEqual(ship.MaxHull, ship.Hull);
            var cards = ship.Fit.Where(id => id >= 0).Select(id => Fleet.Item(r, id).Card).ToList();
            CollectionAssert.AreEquivalent(new[] { "short_lance", "escort_guns", "broadside_battery" }, cards);
            Assert.IsNotNull(RunRules.AddShip(r, c, "needle"), "three is the cap in the first sector");
            Assert.AreEqual(3, r.Ships.Count);

            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            if (r.Phase != RunPhase.Battle) return;
            var b = FieldBattle.Build(r, c);
            var mine = b.Ships.Where(s => s.Side == OpenSide.Player && !s.IsCraft).ToList();
            Assert.AreEqual(3, mine.Count);
            Assert.IsTrue(mine[2].Abilities.Any(a => a.Name == "Broadside Battery"));
            Assert.AreEqual(mine.Count, mine.Select(s => s.Pos).Distinct().Count());
        }

        [Test]
        public void ALostShipLeavesRoomUnderTheCapAndTwoOfAHullGetNumbered()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            r.Sector = 2;
            Assert.IsNull(RunRules.AddShip(r, c, "needle"));
            Assert.IsNull(RunRules.AddShip(r, c, "needle"));
            Assert.AreEqual("Needle II", r.Ships[3].Name);
            Assert.IsNull(RunRules.AddShip(r, c, "verdict"));
            Assert.IsNotNull(RunRules.AddShip(r, c, "verdict"), "five living ships in sector 2");
            r.Ships[2].Alive = false;
            Assert.IsNull(RunRules.AddShip(r, c, "verdict"));
        }

        [Test]
        public void AnEliteLeavesAPrizeThatJoinsAtHalfHull([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var elite = c.Encounters.First(e => e.Tier == 2).Id;
            var r = Won(c, elite);
            int at = r.Reward.Picks.FindIndex(p => p.Kind == "ship");
            Assert.GreaterOrEqual(at, 0, "an elite leaves a hull behind");
            var p = r.Reward.Picks[at];
            Assert.IsTrue(c.Hulls.Single(h => h.Id == p.Id).Prize);
            Assert.IsNotEmpty(RunRules.Describe(r, c, p).text);
            if (r.Reward.RelicChoices.Count > 0) Assert.IsNull(RunRules.ChooseRelic(r, c, 0));
            Assert.IsNull(RunRules.TakeFieldReward(r, c, at));
            var ship = r.Ships.Last();
            Assert.AreEqual(p.Id, ship.HullId);
            Assert.AreEqual(ship.MaxHull * c.Config.PrizeHullPercent / 100, ship.Hull);

            var plain = Won(c, c.Encounters.First(e => e.Tier == 1).Id);
            Assert.IsFalse(plain.Reward.Picks.Any(x => x.Kind == "ship"), "an ordinary fight leaves no prize");

        }

        [Test]
        public void AShipyardSellsAHullAndWillNotTakeScrapForOneThatCannotJoin([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var r = FieldRun(c, 7);
            var yard = r.Nodes.First(n => n.Kind == NodeKind.Shipyard);
            r.CurrentNode = r.Nodes.First(n => n.Next.Contains(yard.Id)).Id;
            Assert.IsNull(RunRules.Travel(r, c, yard.Id));
            int at = r.Shop.Picks.FindIndex(p => p.Kind == "ship");
            Assert.GreaterOrEqual(at, 0);
            var hull = c.Hulls.Single(h => h.Id == r.Shop.Picks[at].Id);
            Assert.IsTrue(hull.Sale);
            Assert.AreEqual(hull.Price, r.Shop.PickPrices[at]);
            Assert.LessOrEqual(hull.MinSector, r.Sector);
            r.Scrap = 500;
            Assert.IsNull(RunRules.AddShip(r, c, hull.Id), "fill the fleet first");
            Assert.IsNotNull(RunRules.BuyPick(r, c, at));
            Assert.AreEqual(500, r.Scrap, "no scrap for a ship that cannot join");
            r.Ships[2].Alive = false;
            Assert.IsNull(RunRules.BuyPick(r, c, at));
            Assert.AreEqual(500 - hull.Price, r.Scrap);
            Assert.AreEqual(hull.Id, r.Ships.Last().HullId);
        }
        [Test]
        public void AnEventCanGiveAShipAndStripsItForScrapWhenTheFleetIsFull([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var ev = c.Events.Where(e => e.Choices.Any(x => x.Outcomes.Any(o => o.Kind == OutcomeKind.GainShip))).ToList();
            Assert.GreaterOrEqual(ev.Count, 2, "events that give ships");
            foreach (var e in ev)
                foreach (var o in e.Choices.SelectMany(x => x.Outcomes).Where(o => o.Kind == OutcomeKind.GainShip))
                    Assert.IsNotNull(RunRules.EventHull(RunRules.NewRun(1, c), c, o.Id), e.Id);
            var give = ev[0];
            int pick = give.Choices.FindIndex(x => x.Outcomes.Any(o => o.Kind == OutcomeKind.GainShip));
            var r = FieldRun(c, 9);
            r.Ordinals = r.MaxOrdinals;
            r.Approval = 3;
            r.Phase = RunPhase.Event;
            r.EventId = give.Id;
            int ships = r.Ships.Count;
            Assert.IsNull(RunRules.ChooseEvent(r, c, pick));
            Assert.AreEqual(ships + 1, r.Ships.Count);
            StringAssert.Contains("joins the fleet", r.EventResult);

            var full = FieldRun(c, 9);
            full.Ordinals = full.MaxOrdinals;
            full.Approval = 3;
            while (RunRules.LiveShips(full) < RunRules.FleetCap(full, c)) Assert.IsNull(RunRules.AddShip(full, c, RunRules.SaleHulls(full, c)[0].Id));
            full.Phase = RunPhase.Event;
            full.EventId = give.Id;
            int scrap = full.Scrap, count = full.Ships.Count;
            Assert.IsNull(RunRules.ChooseEvent(full, c, pick));
            Assert.AreEqual(count, full.Ships.Count);
            Assert.AreEqual(scrap + 40 + give.Choices[pick].Outcomes.Where(o => o.Kind == OutcomeKind.Scrap).Sum(o => o.Amount), full.Scrap, "stripped instead");
        }

        [Test]
        public void EveryMapHasAShipyardEarlyAndOneHalfway([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            for (long seed = 1; seed <= 20; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                int last = r.BossLayer;
                Assert.IsTrue(r.Nodes.Any(n => n.Kind == NodeKind.Shipyard && n.Layer <= System.Math.Max(2, last / 3)), $"seed {seed}: a yard by a third of the way");
                Assert.IsTrue(r.Nodes.Any(n => n.Kind == NodeKind.Shipyard && n.Layer == last / 2), $"seed {seed}: and halfway");
            }
        }

        [Test]
        public void AFieldShipyardSellsTwoDifferentHulls()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c, 7);
            var yard = r.Nodes.First(n => n.Kind == NodeKind.Shipyard);
            r.CurrentNode = r.Nodes.First(n => n.Next.Contains(yard.Id)).Id;
            Assert.IsNull(RunRules.Travel(r, c, yard.Id));
            var hulls = r.Shop.Picks.Where(p => p.Kind == "ship").Select(p => p.Id).ToList();
            Assert.AreEqual(System.Math.Min(2, RunRules.SaleHulls(r, c).Count), hulls.Count);
            Assert.AreEqual(hulls.Count, hulls.Distinct().Count());
        }
    }
}
