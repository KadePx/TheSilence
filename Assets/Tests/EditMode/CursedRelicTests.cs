using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The six cursed relics: each a strong gain with a cost, offered only past the first gate and at Relic Sites.</summary>
    public class CursedRelicTests
    {
        static readonly string[] Ids = { "hollow_crown", "quiet_engine", "unwritten_order", "second_shadow", "hungry_map", "last_light" };

        static OpenBattle FirstFight(RunContent c, string relic, long seed = 5)
        {
            var r = RunRules.NewRun(seed, c);
            r.Field = true;
            if (relic != null) r.Relics.Add(relic);
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            Assert.AreEqual(RunPhase.Battle, r.Phase);
            return FieldBattle.Build(r, c);
        }

        [Test]
        public void CursedRelicsAreNeverInThePoolButAGatePastTheFirstOffersOne([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            foreach (string id in Ids)
            {
                Assert.IsTrue(c.Relic(id).Cursed, id);
                StringAssert.StartsWith("Cursed.", c.Relic(id).Text, id + ": it says so first");
            }
            Assert.IsFalse(RunRules.RelicPool(RunRules.NewRun(1, c), c).Any(x => x.Cursed));

            RunState Gate(int sector)
            {
                var r = RunRules.NewRun(7, c);
                r.Field = true;
                r.Sector = sector;
                r.PendingEncounter = c.Encounters.First(e => e.Tier == 3 && System.Math.Max(1, e.Sector) == sector && e.Then == "" && !c.Encounters.Any(x => x.Then == e.Id)).Id;
                r.Phase = RunPhase.Battle;
                RunRules.FinishBattle(r, c, new BattleResult { Outcome = Silence.Core.Battle.BattleOutcome.Victory, Turns = 9, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => s.Hull).ToArray() });
                Assert.AreEqual(RunPhase.SectorClear, r.Phase);
                return r;
            }
            Assert.IsFalse(Gate(1).SectorRelics.Any(id => c.Relic(id).Cursed), "the first gate's offer is ordinary");
            var second = Gate(2);
            Assert.AreEqual(3, second.SectorRelics.Count);
            Assert.AreEqual(1, second.SectorRelics.Count(id => c.Relic(id).Cursed), "the second gate offers one, with two ordinary relics beside it");

            // and each Relic Site names two, with a way to leave
            var sites = c.Events.Where(e => e.Id.StartsWith("relic_site")).ToList();
            Assert.AreEqual(2, sites.Count);
            foreach (var site in sites)
            {
                Assert.AreEqual(3, site.Choices.Count);
                Assert.IsEmpty(site.Choices[2].Outcomes, "leaving costs nothing");
                foreach (var choice in site.Choices.Take(2)) Assert.IsTrue(c.Relic(choice.Outcomes[0].Id).Cursed);
            }
        }

        [Test]
        public void HollowCrownGivesTheFlagshipAnActionAndTakesHullAtEachGate()
        {
            var c = ContentLoader.Load("ascendancy");
            Assert.AreEqual(FirstFight(c, null).Ships.First(s => s.Flagship).MaxAP + 1, FirstFight(c, "hollow_crown").Ships.First(s => s.Flagship).MaxAP);

            var r = RunRules.NewRun(3, c);
            r.Field = true;
            r.Relics.Add("hollow_crown");
            int max = r.Flagship.MaxHull;
            r.Phase = RunPhase.SectorClear;
            r.SectorRelics.Clear();
            Assert.IsNull(RunRules.EnterNextSector(r, c, -1));
            Assert.AreEqual(max - RunRules.HollowCrownCost, r.Flagship.MaxHull);
            Assert.LessOrEqual(r.Flagship.Hull, r.Flagship.MaxHull);
        }

        [Test]
        public void TheQuietEngineStopsAbilityHeatAndSlowsYourShields()
        {
            OpenBattle Duel(bool quiet, out OpenShip flag, out OpenCard gun)
            {
                var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
                if (quiet) b.Perks.Keys.Add("quiet_engine");
                flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
                flag.HeatCap = 30;
                var foe = b.Add(new OpenShip { Name = "Frigate", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 600, Hull = 60, MaxHull = 60 }, 9000, 0, 180, 0);
                gun = b.Grant(flag, new OpenCard { Art = "deck_guns", Name = "Hot gun", Kind = OpenKind.Fire, Cost = 1, Heat = 3, Target = OpenTarget.Enemy, Weapon = new OpenWeapon { Name = "Hot gun", Fore = true, Sides = true, Aft = true, Range = 90000, Damage = 1 } });
                b.Start();
                Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(foe.Id)));
                return b;
            }
            Duel(false, out var hot, out _);
            Duel(true, out var cool, out _);
            Assert.AreEqual(3, hot.Heat);
            Assert.AreEqual(0, cool.Heat, "no heat from the ability");

            // shields: a ship that regenerates 1 an arc regenerates none
            var b2 = new OpenBattle(1);
            b2.Perks.Keys.Add("quiet_engine");
            var f2 = b2.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            b2.Add(new OpenShip { Name = "Frigate", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 600, Hull = 60, MaxHull = 60 }, 30000, 0, 180, 0);
            b2.Start();
            f2.ShieldRegen = 1;
            for (int i = 0; i < 4; i++) f2.ShieldArcs[i] = 0;
            b2.EndTurn();
            Assert.AreEqual(0, f2.ShieldArcs.Sum(), "1 less on every arc");
        }

        [Test]
        public void UnwrittenOrderGivesTwoCommandAndHoldsBackOneOrderATurn()
        {
            OpenBattle Fleet(bool unwritten)
            {
                var b = new OpenBattle(1);
                if (unwritten) b.Perks.Keys.Add("unwritten_order");
                b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
                b.Add(new OpenShip { Name = "Frigate", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 600, Hull = 60, MaxHull = 60 }, 30000, 0, 180, 0);
                foreach (var o in new[] { OpenContent.ConcentrateFire(), OpenContent.HoldTheLine(), OpenContent.Rally() }) b.AddOrder(o);
                b.Start();
                return b;
            }
            var plain = Fleet(false);
            var cursed = Fleet(true);
            Assert.AreEqual(plain.Command + 2, cursed.Command);
            Assert.AreEqual(3, plain.Orders.Count(o => plain.WhyNot(o) == null));
            Assert.AreEqual(2, cursed.Orders.Count(o => cursed.WhyNot(o) == null), "one of the three cannot be given this turn");
            Assert.IsTrue(cursed.Log.Any(e => e.Text != null && e.Text.StartsWith("UNWRITTEN  ")));
            cursed.EndTurn();
            Assert.AreEqual(2, cursed.Orders.Count(o => cursed.WhyNot(o) == null), "and one again the next turn");
        }

        [Test]
        public void SecondShadowAddsAnEchoOfYourFlagshipThatIsNotCarriedHomeAndDeepensTheSilence()
        {
            var c = ContentLoader.Load("ascendancy");
            var plain = FirstFight(c, null);
            var b = FirstFight(c, "second_shadow");
            Assert.AreEqual(plain.Ships.Count(s => s.Side == OpenSide.Player && !s.IsCraft) + 1, b.Ships.Count(s => s.Side == OpenSide.Player && !s.IsCraft));
            var flag = b.Ships.First(s => s.Flagship);
            var shadow = b.Ships.Single(s => s.Echo);
            Assert.AreEqual(OpenSide.Player, shadow.Side);
            Assert.AreEqual(flag.MaxHull / 2, shadow.MaxHull);
            Assert.IsFalse(shadow.Flagship);
            Assert.AreEqual(-1, shadow.Slot, "not one of the run's ships");
            Assert.AreEqual(flag.Abilities.Count(a => a.Kind == OpenKind.Fire && a.CrewCost == 0), shadow.Abilities.Count(a => a.Kind == OpenKind.Fire), "it has the flagship's guns");

            OpenBattle Silence(bool shadowed)
            {
                var r = RunRules.NewRun(4, c);
                r.Field = true;
                if (shadowed) r.Relics.Add("second_shadow");
                r.Sector = 4;
                r.PendingEncounter = "silence";
                r.Phase = RunPhase.Battle;
                return FieldBattle.Build(r, c);
            }
            var deep = Silence(true);
            var usual = Silence(false);
            Assert.Greater(deep.Get(deep.Boss.CoreId).MaxHull, usual.Get(usual.Boss.CoreId).MaxHull);
        }

        [Test]
        public void HungryMapDoublesScrapAndQuickensTheRivals()
        {
            var c = ContentLoader.Load("ascendancy");
            var relic = c.Relic("hungry_map");
            Assert.AreEqual(100, relic.ScrapPercent);
            Assert.Greater(relic.RivalRate, 0);

            (int scrap, int rival) Fight(bool hungry)
            {
                var r = RunRules.NewRun(9, c);
                r.Field = true;
                if (hungry) r.Relics.Add("hungry_map");
                int had = r.Scrap;
                Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
                int rival = r.ConcordProgress;
                RunRules.FinishBattle(r, c, new BattleResult { Outcome = Silence.Core.Battle.BattleOutcome.Victory, Turns = 5, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => s.Hull).ToArray() });
                return (r.Scrap - had, rival);
            }
            var plain = Fight(false);
            var hungry = Fight(true);
            Assert.AreEqual(plain.scrap * 2, hungry.scrap);
            Assert.AreEqual(plain.rival + relic.RivalRate, hungry.rival, "the rival gains more on the same jump");
        }

        [Test]
        public void LastLightHoldsTheFlagshipAtOneOnceAndThinsTheRestOfTheFleet()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            b.Perks.Keys.Add("last_light");
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var foe = b.Add(new OpenShip { Name = "Frigate", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 600, Hull = 60, MaxHull = 60 }, 9000, 0, 180, 0);
            var gun = new OpenWeapon { Name = "Big gun", Fore = true, Sides = true, Aft = true, Range = 90000, Damage = 500, Type = OpenDamage.Lance };
            b.Start();
            b.Hit(foe, gun, flag);
            Assert.AreEqual(1, flag.Hull, "held at 1");
            Assert.AreEqual(OpenOutcome.Ongoing, b.Outcome);
            Assert.IsTrue(b.Log.Any(e => e.Text == "LAST LIGHT  HOLDS AT 1"));
            b.Hit(foe, gun, flag);
            Assert.IsFalse(flag.Alive, "once a fight");

            var c = ContentLoader.Load("ascendancy");
            var plain = FirstFight(c, null).Ships.Where(s => s.Side == OpenSide.Player && !s.IsCraft).ToList();
            var thin = FirstFight(c, "last_light").Ships.Where(s => s.Side == OpenSide.Player && !s.IsCraft).ToList();
            Assert.AreEqual(plain[0].MaxHull, thin[0].MaxHull, "the flagship keeps its hull");
            Assert.AreEqual(plain[1].MaxHull * 75 / 100, thin[1].MaxHull, "its escort has a quarter less");
        }
    }
}
