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
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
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
                if (crit.Amount == 6) Assert.AreEqual(5, flag.MaxSpeed, "an engine hit costs a span of its move for the rest of the fight");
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
            target.Pos = new Vec(20000, 0);
            Assert.AreEqual(Shot.Clear, b.Check(flag, driver.Weapon, target));
            b.Clouds.Add(new OpenCloud { Pos = new Vec(20000, 0), Radius = 1000 });
            Assert.AreEqual(Shot.OutOfRange, b.Check(flag, driver.Weapon, target), "a target in a cloud is three spans harder to reach");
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

        static OpenShip Dart() => new OpenShip
        {
            Name = "Dart", Art = "craft", Side = OpenSide.Player, IsCraft = true, Radius = 300, Hull = 2, MaxHull = 2, Move = 6000,
            Weapons = { new OpenWeapon { Name = "Dart", Fore = true, Sides = true, Aft = true, Range = OpenBattle.CraftReach, Damage = 2, Source = "craft" } },
        };

        static OpenCard LaunchDarts() => new OpenCard { Name = "Launch Darts", Kind = OpenKind.Launch, Cost = 1, Amount = 2 };

        [Test]
        public void LaunchingPutsCraftBesideTheShipFromTheHangar()
        {
            var b = Duel(out var flag, out var target);
            target.Pos = new Vec(15000, 0);
            b.Hangar = 5;
            b.PlayerCraft = Dart();
            b.Start();
            var launch = b.Grant(flag, LaunchDarts());
            Assert.IsNull(b.Use(flag.Id, launch, OpenChoice.None));
            Assert.AreEqual(3, b.Hangar);
            Assert.AreEqual(2, b.CraftOut(OpenSide.Player));
            var craft = b.Ships.Where(s => s.IsCraft).ToList();
            Assert.IsTrue(craft.All(c => c.Side == OpenSide.Player && OpenMath.Dist(c.Pos, flag.Pos) < 3000), "beside the ship");
            flag.AP = 3;
            launch.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, launch, OpenChoice.None));
            Assert.AreEqual(OpenBattle.MaxCraftOut, b.CraftOut(OpenSide.Player));
            flag.AP = 3;
            StringAssert.Contains("already out", b.WhyNot(flag, launch));
        }

        [Test]
        public void CraftFlyAtTheNearestEnemyAndAttackFromCloseIn()
        {
            var b = Duel(out var flag, out var target);
            target.Pos = new Vec(7000, 0);
            target.MaxSpeed = 0;
            b.Hangar = 2;
            b.PlayerCraft = Dart();
            b.Start();
            var dart = b.Spawn(flag, b.PlayerCraft);
            b.EndTurn();
            Assert.LessOrEqual(OpenMath.Dist(dart.Pos, target.Pos) - target.Radius - dart.Radius, OpenBattle.CraftReach, "it closed in");
            Assert.AreEqual(28, target.Hull, "and hit for 2");
            Assert.IsTrue(b.CommanderDamage.Count == 0);
        }

        [Test]
        public void ASortieSendsCraftFurtherAndHitsTwice()
        {
            var b = Duel(out var flag, out var target);
            target.Pos = new Vec(9000, 0);
            target.MaxSpeed = 0;
            b.PlayerCraft = Dart();
            b.Start();
            b.Spawn(flag, b.PlayerCraft);
            var sortie = b.AddOrder(new OpenCard { Name = "Dart Sortie", Kind = OpenKind.Sortie, Cost = 1 });
            b.Hand.Add(sortie);
            b.DrawPile.Remove(sortie);
            Assert.IsNull(b.Play(sortie.Id, OpenChoice.None));
            b.EndTurn();
            Assert.AreEqual(26, target.Hull, "two hits of 2");
        }

        [Test]
        public void CraftAloneDoNotKeepASideInTheFight()
        {
            var b = Duel(out var flag, out var target);
            b.PlayerCraft = Dart();
            b.Start();
            b.Spawn(flag, b.PlayerCraft);
            flag.Hull = 0;
            b.EndTurn();
            Assert.AreEqual(OpenOutcome.Defeat, b.Outcome);
        }

        [Test]
        public void ACarrierLaunchesCraftWhenItsDecksAreReady()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), -15000, 0, 0, 0);
            var carrier = b.Add(Sitter(), 15000, 0, 180, 0);
            carrier.Launches = 2;
            carrier.LaunchEvery = 2;
            b.EnemyCraft = Dart();
            b.EnemyCraft.Side = OpenSide.Enemy;
            b.Start();
            b.EndTurn();
            Assert.AreEqual(2, b.CraftOut(OpenSide.Enemy));
            Assert.IsTrue(b.Ships.Where(s => s.IsCraft).All(s => s.Side == OpenSide.Enemy));
            Assert.AreEqual(2, carrier.LaunchWait, "then it waits");
        }

        [Test]
        public void EnemiesDeclareTheirAimAndKeepToIt()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var frigate = b.Add(OpenContent.Frigate("Near"), 2000, 4000, 0, 0);
            var cruiser = b.Add(OpenContent.Cruiser(), 4500, 0, 90, 0); // broadside toward the flagship
            b.Start();
            Assert.GreaterOrEqual(cruiser.IntentTargetId, 0, "it says what it will shoot");
            StringAssert.Contains(" ", cruiser.IntentText);
            int aim = cruiser.IntentTargetId;
            b.EndTurn();
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Fired && e.ShipId == cruiser.Id && e.TargetId == aim), "and shoots it");
        }

        [Test]
        public void TheRunsDartsComeBackFromTheField()
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(5, c);
            r.Field = true;
            RunRules.Travel(r, c, RunRules.Choices(r)[0].Id);
            var b = FieldBattle.Build(r, c);
            Assert.AreEqual(r.Darts, b.Hangar);
            Assert.IsTrue(b.Ships[0].Abilities.Any(a => a.Kind == OpenKind.Launch), "the dart hangar's card is a launch ability");
            b.Start();
            b.Spawn(b.Ships[0], b.PlayerCraft);
            b.Hangar -= 1;
            foreach (var e in b.Ships.Where(s => s.Side == OpenSide.Enemy)) e.Hull = 0;
            b.EndTurn();
            Assert.AreEqual(r.Darts, FieldBattle.Result(b, r).Darts, "the hangar plus what is still out");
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
            CollectionAssert.IsEmpty(res.Junk, "junk is never drawn on the field, so a field run collects none");
        }
    }
}
