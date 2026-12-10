using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The boss framework (phases, telegraphs, table rules, parts) and its first boss, the Undertow.</summary>
    public class BossTests
    {
        static OpenBattle Fight(out OpenShip flag, out OpenShip core, int flagX = -8000)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), flagX, 0, 0, 0);
            flag.MaxAP = 8;
            flag.HeatCap = 60;
            var weight = b.Add(new OpenShip { Name = "Frigate", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 600, Hull = 20, MaxHull = 20, Agility = 0 }, 12000, 9000, 180, 0);
            var boss = Bosses.Build(b, "undertow");
            core = b.Get(boss.CoreId);
            core.Weapons.Clear();
            return b;
        }

        static OpenCard Gun(OpenBattle b, OpenShip ship, int damage, bool lance = false)
            => b.Grant(ship, new OpenCard { Art = "deck_guns", Name = "Test gun", Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy, Weapon = new OpenWeapon { Name = "Test gun", Fore = true, Sides = true, Aft = true, Range = 60000, Damage = damage, Type = lance ? OpenDamage.Lance : OpenDamage.Kinetic } });

        [Test]
        public void TheWellDragsEveryShipInEachRoundButNotItsWeights()
        {
            var b = Fight(out var flag, out var core);
            var weight = b.Ships.First(s => s.Name == "Weight");
            b.Rocks.Add(new OpenRock { Name = "Rock", Pos = new Vec(-9000, 12000), Radius = 1000 });
            b.Start();
            Assert.AreEqual(new Vec(-8000, 0), flag.Pos, "not on the first round");
            var rock = b.Rocks[0].Pos;
            var held = weight.Pos;
            b.EndTurn();
            Assert.AreEqual(new Vec(-5000, 0), flag.Pos, "3 spans toward the lens");
            Assert.AreEqual(held, weight.Pos, "a Weight does not move");
            Assert.Less(OpenMath.Dist(b.Rocks[0].Pos, core.Pos), OpenMath.Dist(rock, core.Pos), "rocks slide in too");
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Boost && e.Text.StartsWith("BOSS  THE WELL")));
        }

        [Test]
        public void AShipThatEndsCloseToTheLensIsCrushedPastShieldsAndArmor()
        {
            var b = Fight(out var flag, out var core, 12000 - 2200 - 1300 - 5000);
            b.Start();
            int shields = flag.ShieldArcs.Sum();
            b.EndTurn();
            Assert.LessOrEqual(OpenMath.Dist(flag.Pos, core.Pos) - flag.Radius - core.Radius, Bosses.WellReach);
            Assert.AreEqual(flag.MaxHull - Bosses.WellDamage, flag.Hull);
            Assert.GreaterOrEqual(flag.ShieldArcs.Sum(), shields, "its shields were not asked");
        }

        [Test]
        public void TheLensPulseIsDeclaredATurnAheadAndThrowsShipsOut()
        {
            var b = Fight(out var flag, out var core, 4000);
            b.Start();
            Assert.IsEmpty(b.Telegraphs, "round 1");
            b.EndTurn();
            Assert.IsEmpty(b.Telegraphs, "round 2");
            b.EndTurn();
            Assert.AreEqual(1, b.Telegraphs.Count, "round 3: the pulse is on the table before it happens");
            StringAssert.Contains("LENS PULSE", b.Telegraphs[0].Text);
            flag.Pos = new Vec(6000, 0);
            int before = OpenMath.Dist(flag.Pos, core.Pos);
            b.EndTurn();
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Blast && e.Style == "pulse"));
            Assert.Greater(OpenMath.Dist(flag.Pos, core.Pos), before, "thrown out by the pulse, more than the next round's pull brings back");
            Assert.IsEmpty(b.Telegraphs, "and the ring is gone until the next one is due");
        }

        [Test]
        public void AtHalfHullTheWellDeepensAndOnlyTheOpenSideCanBeHit()
        {
            var b = Fight(out var flag, out var core, -20000);
            var gun = Gun(b, flag, 31, true);
            var small = Gun(b, flag, 4, true);
            b.Start();
            core.Shields = 0;
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(core.Id)));
            Assert.AreEqual(1, b.Boss.Phase, "past half its hull");
            Assert.AreEqual(Bosses.WellPullDeep, b.Boss.Pull);
            int hull = core.Hull;
            // the flagship is to its west; it faces west, so that is its fore side: open first
            Assert.AreEqual((int)OpenArc.Fore, core.GapArc);
            Assert.IsNull(b.Use(flag.Id, small, OpenChoice.At(core.Id)));
            Assert.AreEqual(hull - 4, core.Hull, "through the gap");
            b.EndTurn();
            Assert.AreNotEqual((int)OpenArc.Fore, core.GapArc, "the gap has moved round");
            hull = core.Hull;
            small.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, small, OpenChoice.At(core.Id)));
            Assert.AreEqual(hull, core.Hull, "the ring turns it");
            Assert.IsTrue(b.Log.Last(e => e.Kind == OpenEventKind.Fired).Deflected);
        }

        [Test]
        public void AnchorStoneAndAnchoredShipsCannotBeMoved()
        {
            var b = Fight(out var flag, out var core);
            b.Perks.Keys.Add("anchor_stone");
            b.Start();
            b.EndTurn();
            b.EndTurn();
            Assert.AreEqual(new Vec(-8000, 0), flag.Pos, "the Well does not move it");
            Assert.AreEqual(0, b.Shove(flag.Pos, core, 3000), "nor does anything move the lens");
            b.Tether(core, flag, 2);
            Assert.AreEqual(0, flag.Tethered);
        }

        [Test]
        public void ACoreTakesItsPartsWithItAndPartsRideWhereItGoes()
        {
            var b = new OpenBattle(1);
            var flag = b.Add(OpenContent.Flagship(), -20000, 0, 0, 0);
            var core = b.Add(new OpenShip { Name = "Core", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 1000, Hull = 20, MaxHull = 20 }, 10000, 0, 180, 0);
            var part = b.Add(new OpenShip { Name = "Part", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 500, Hull = 8, MaxHull = 8, CoreId = core.Id, PartOffset = new Vec(0, 2500) }, 10000, 2500, 180, 0);
            b.Boss = new OpenBoss { Kind = "test", CoreId = core.Id };
            b.Start();
            core.Pos = new Vec(8000, 1000);
            b.EndTurn();
            Assert.AreEqual(new Vec(8000, 3500), part.Pos, "it rides with its core");
            var gun = Gun(b, flag, 40, true);
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(core.Id)));
            Assert.IsFalse(part.Alive, "and goes with it");
            Assert.AreEqual(OpenOutcome.Victory, b.Outcome);
        }

        [Test]
        public void TheUndertowHoldsTheSecondGateInSomeRunsAndGivesItsTrophy([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var enc = c.Encounters.Find(e => e.Id == "undertow");
            Assert.IsNotNull(enc);
            Assert.AreEqual(3, enc.Tier);
            Assert.AreEqual(2, enc.Sector);
            Assert.IsTrue(Bosses.Known(enc.Boss));
            Assert.IsTrue(c.Relic(enc.Trophy).Trophy);
            Assert.IsFalse(RunRules.RelicPool(RunRules.NewRun(1, c), c).Any(x => x.Id == enc.Trophy), "a trophy is never in the pool");

            var r = RunRules.NewRun(4, c);
            r.Field = true;
            r.Sector = 2;
            r.PendingEncounter = "undertow";
            r.Phase = RunPhase.Battle;
            var b = FieldBattle.Build(r, c);
            Assert.IsNotNull(b.Boss);
            Assert.AreEqual(3, b.Ships.Count(s => s.Side == OpenSide.Enemy && !s.IsCraft), "the lens and two Weights");
            Assert.IsTrue(b.Ships.Where(s => s.Side == OpenSide.Enemy && !s.IsCraft).All(s => s.Anchored));
            b.Start();
            for (int t = 0; t < 60 && b.Outcome == OpenOutcome.Ongoing; t++) OpenBot.PlayTurn(b);
            Assert.AreNotEqual(OpenOutcome.Ongoing, b.Outcome, "the bot's fight with it ends");

            var res = new BattleResult { Outcome = Silence.Core.Battle.BattleOutcome.Victory, Turns = 9, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => s.Hull).ToArray() };
            RunRules.FinishBattle(r, c, res);
            Assert.Contains(enc.Trophy, r.Relics);
            Assert.AreEqual("undertow", r.LastGate);
        }

        [Test]
        public void OverManyRunsTheSecondGateIsSometimesTheUndertowAndSometimesNot()
        {
            var c = ContentLoader.Load("concord");
            int undertow = 0, other = 0;
            for (long seed = 1; seed <= 24; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                r.Field = true;
                r.Phase = RunPhase.SectorClear;
                r.SectorRelics.Clear();
                Assert.IsNull(RunRules.EnterNextSector(r, c, -1));
                if (RunRules.Gate(r, c).Id == "undertow") undertow++; else other++;
            }
            Assert.Greater(undertow, 0);
            Assert.Greater(other, 0);
        }
    }
}
