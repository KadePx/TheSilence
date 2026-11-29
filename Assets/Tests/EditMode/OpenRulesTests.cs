using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>
    /// The pivot's step 2: the battle rules of the hex game, on the field. Shields by arc, heat past the cap,
    /// criticals, a commander breaking off, ion storms and nebula clouds, Ordinals and Expend.
    /// </summary>
    public class OpenRulesTests
    {
        static OpenShip Sitter(int hull = 30, int shields = 0) => new OpenShip
        {
            Name = "Sitter", Side = OpenSide.Enemy, Radius = 500, Hull = hull, MaxHull = hull, Shields = shields, MaxShields = shields,
            Armor = new[] { 0, 0, 0, 0 }, MaxSpeed = 2, Agility = 45,
        };

        static OpenBattle Duel(out OpenShip flag, out OpenShip target, int hull = 30, int shields = 0)
        {
            var b = new OpenBattle(1);
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            target = b.Add(Sitter(hull, shields), 4000, 0, 180, 0);
            return b;
        }

        [Test]
        public void EachArcHasItsOwnShields()
        {
            var b = Duel(out var flag, out var target, shields: 3);
            b.Start();
            var driver = b.Grant(flag, OpenContent.MassDriver());
            Assert.IsNull(b.Use(flag.Id, driver, OpenChoice.At(target.Id)));
            Assert.AreEqual(0, target.ShieldArcs[(int)OpenArc.Fore], "the fore arc took the hit");
            Assert.AreEqual(3, target.ShieldArcs[(int)OpenArc.Aft], "the other arcs are untouched");
            Assert.AreEqual(3, target.ShieldArcs[(int)OpenArc.Port]);
        }

        [Test]
        public void ShieldsComeBackOnEveryArcButNotInAnIonStorm()
        {
            foreach (bool storm in new[] { false, true })
            {
                var b = Duel(out var flag, out var target, shields: 3);
                b.NoShieldRegen = storm;
                b.Start();
                flag.ShieldArcs[(int)OpenArc.Port] = 0;
                b.EndTurn();
                Assert.AreEqual(storm ? 0 : 1, flag.ShieldArcs[(int)OpenArc.Port], storm ? "an ion storm keeps shields down" : "one back a turn");
            }
        }

        [Test]
        public void FourOverTheCapStrainsTheReactor()
        {
            var b = Duel(out var flag, out var target);
            b.Start();
            flag.Heat = flag.HeatCap + OpenBattle.StrainMargin;
            int hull = flag.Hull;
            b.EndTurn();
            Assert.AreEqual(hull - OpenBattle.StrainDamage, flag.Hull, "6 hull, straight through");
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Overheat && e.Text == "REACTOR STRAIN"));
            Assert.LessOrEqual(flag.Heat, flag.HeatCap);
        }

        [Test]
        public void FiveHullInOneHitIsACritical()
        {
            var b = Duel(out var flag, out var target);
            b.Start();
            var driver = b.Grant(flag, OpenContent.MassDriver());
            Assert.IsNull(b.Use(flag.Id, driver, OpenChoice.At(target.Id)));
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Critical && e.ShipId == target.Id), "8 hull is a critical");

            var small = Duel(out var f2, out var t2);
            small.Start();
            var guns = small.Grant(f2, OpenContent.OutriderGuns());
            f2.Heading = 0;
            Assert.IsNull(small.Use(f2.Id, guns, OpenChoice.At(t2.Id)));
            Assert.IsFalse(small.Log.Any(e => e.Kind == OpenEventKind.Critical), "4 hull is not");
        }

        [Test]
        public void ACriticalOnYourShipLeavesJunkOrHitsTheEngines()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var b = new OpenBattle(seed);
                var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 2);
                var foe = b.Add(OpenContent.Cruiser(), 4000, 0, 180, 0);
                b.Start();
                b.Hit(foe, new OpenWeapon { Name = "Test", Fore = true, Sides = true, Range = 9000, Damage = 20 }, flag);
                var crit = b.Log.Last(e => e.Kind == OpenEventKind.Critical);
                if (crit.Amount == 6) Assert.AreEqual(1, flag.Speed, "an engine hit costs a speed");
                else Assert.AreEqual(1, b.Junk.Count, "anything else is a junk card");
            }
        }

        [Test]
        public void ACommanderBreaksOffAfterTheEnemyHasActed()
        {
            var b = Duel(out var flag, out var target, hull: 30);
            target.IsCommander = true;
            target.FleesAtHull = 12;
            var other = b.Add(Sitter(), 20000, 9000, 180, 0);
            b.Start();
            target.Hull = 10;
            b.EndTurn();
            Assert.IsTrue(target.Escaped);
            Assert.IsFalse(target.Alive, "it has left the field");
            Assert.AreEqual(OpenOutcome.Ongoing, b.Outcome, "the rest fight on");
            other.Hull = 0;
            b.EndTurn();
            Assert.AreEqual(OpenOutcome.Victory, b.Outcome);
        }

        [Test]
        public void DamageToACommanderIsTalliedAndWardsTakeOffLanceHits()
        {
            var b = Duel(out var flag, out var target);
            target.IsCommander = true;
            target.LanceWard = 3;
            b.Start();
            var driver = b.Grant(flag, OpenContent.MassDriver());
            Assert.IsNull(b.Use(flag.Id, driver, OpenChoice.At(target.Id)));
            Assert.AreEqual(25, target.Hull, "8 less a ward of 3");
            Assert.AreEqual(5, b.CommanderDamage["lance"]);
        }

        [Test]
        public void ACloudCutsTheReachOfShotsFromOrIntoIt()
        {
            var b = Duel(out var flag, out var target);
            var driver = b.Grant(flag, OpenContent.MassDriver());
            target.Pos = new Vec(7000, 0);
            Assert.AreEqual(Shot.Clear, b.Check(flag, driver.Weapon, target));
            b.Clouds.Add(new OpenCloud { Pos = new Vec(7000, 0), Radius = 1000 });
            Assert.AreEqual(Shot.OutOfRange, b.Check(flag, driver.Weapon, target), "a target in a cloud is a span harder to reach");
        }

        [Test]
        public void ExpendSpendsOrdinalsForAHarderShotPastShields()
        {
            var b = Duel(out var flag, out var target, shields: 4);
            b.Ordinals = 5;
            b.Start();
            var lance = FieldBattle.Ability(PaperCards.Get("lance_volley"));
            b.Grant(flag, lance);
            flag.Heading = 0;
            Assert.AreEqual(3, lance.ExpendCost);
            Assert.IsNull(b.Use(flag.Id, lance, OpenChoice.At(target.Id, true)));
            Assert.AreEqual(2, b.Ordinals);
            Assert.AreEqual(3, b.OrdinalsExpended);
            Assert.AreEqual(4, target.ShieldArcs[(int)OpenArc.Fore], "past the shields");
            Assert.AreEqual(30 - 15, target.Hull, "9 and 6 more");
            flag.AP = 3;
            lance.Wait = 0;
            StringAssert.Contains("Ordinals", b.Use(flag.Id, lance, OpenChoice.At(target.Id, true)), "two left is not enough");
        }

        [Test]
        public void WithNoCrewLeftEveryOrderCostsOneMore()
        {
            var b = Duel(out var flag, out var target);
            var rally = b.AddOrder(OpenContent.Rally());
            Assert.AreEqual(1, b.CostOf(rally), "crew not tracked: the plain cost");
            b.Ordinals = 0;
            Assert.AreEqual(2, b.CostOf(rally));
        }

        [Test]
        public void ExtraCommandOnTheFirstTurnOnly()
        {
            var b = Duel(out var flag, out var target);
            b.FirstTurnCommand = 1;
            b.Start();
            Assert.AreEqual(b.MaxCommand + 1, b.Command);
            b.EndTurn();
            Assert.AreEqual(b.MaxCommand, b.Command);
        }

        [Test]
        public void TheRunGetsTheFieldsJunkCritsCrewAndCommander()
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(5, c);
            r.Field = true;
            RunRules.Travel(r, c, RunRules.Choices(r)[0].Id);
            var b = FieldBattle.Build(r, c);
            Assert.AreEqual(r.Ordinals, b.Ordinals, "the fleet's crew comes into the fight");
            b.Start();
            b.Ordinals -= 3;
            b.OrdinalsExpended += 3;
            b.Junk.Add("hull_breach");
            foreach (var e in b.Ships.Where(s => s.Side == OpenSide.Enemy)) e.Hull = 0;
            b.EndTurn();
            var res = FieldBattle.Result(b, r);
            Assert.AreEqual(r.Ordinals - 3, res.Ordinals);
            Assert.AreEqual(3, res.OrdinalsExpended);
            CollectionAssert.Contains(res.Junk, "hull_breach");
        }
    }
}
