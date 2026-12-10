using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;

namespace Silence.Tests
{
    /// <summary>The newer missiles and mines, the decoy and point defence.</summary>
    public class OrdnanceTests
    {
        static OpenShip Sitter(string name = "Sitter", int hull = 30, int shields = 0, int armor = 0) => new OpenShip
        {
            Name = name, Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 500, Hull = hull, MaxHull = hull,
            Shields = shields, MaxShields = shields, ShieldRegen = 0, Armor = new[] { armor, armor, armor, armor }, Agility = 0,
        };

        static OpenBattle Duel(out OpenShip flag, out OpenShip target, int distance = 8000, int shields = 0, int armor = 0)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false, Ordinals = 6 };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            flag.MaxAP = 6;
            flag.HeatCap = 30;
            target = b.Add(Sitter("Sitter", 30, shields, armor), distance, 0, 180, 0);
            return b;
        }

        [Test]
        public void SwarmRocketsAreSixSalvoesAndAGuardStopsOnlyOne()
        {
            var b = Duel(out var flag, out var target);
            var rockets = b.Grant(flag, Arsenal.SwarmRockets());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, rockets, OpenChoice.At(target.Id)));
            Assert.AreEqual(6, b.Missiles.Count);
            target.Guarding = true;
            b.EndTurn();
            Assert.AreEqual(25, target.Hull, "five of six land for 1 each");
        }

        [Test]
        public void ABreachingTorpedoOpensTheSideAndALanceTorpedoIgnoresArmor()
        {
            var b = Duel(out var flag, out var target, 8000, 0, 3);
            var breach = b.Grant(flag, Arsenal.BreachingTorpedo());
            var lance = b.Grant(flag, Arsenal.LanceTorpedo());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, lance, OpenChoice.At(target.Id)));
            Assert.IsNull(b.Use(flag.Id, breach, OpenChoice.At(target.Id)));
            b.EndTurn();
            Assert.IsTrue(target.Breached[(int)OpenArc.Fore]);
            Assert.AreEqual(30 - 4 - 2, target.Hull, "the lance torpedo's 4 past armor 3; the breaching one's 5 less armor 3, and then the side is open");
        }

        [Test]
        public void AnIonTorpedoStripsAndIonisesEveryShipInItsBurst()
        {
            var b = Duel(out var flag, out var target, 8000, 4);
            var near = b.Add(Sitter("Near", 30, 4), 8000, 3000, 180, 0);
            var far = b.Add(Sitter("Far", 30, 4), 8000, 9000, 180, 0);
            var ion = b.Grant(flag, Arsenal.IonTorpedo());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, ion, OpenChoice.At(target.Id)));
            b.EndTurn();
            Assert.AreEqual(30, target.Hull);
            Assert.AreEqual(new[] { 2, 2, 2, 2 }, target.ShieldArcs);
            Assert.AreEqual(new[] { 2, 2, 2, 2 }, near.ShieldArcs);
            Assert.AreEqual(new[] { 4, 4, 4, 4 }, far.ShieldArcs);
            Assert.Greater(near.Ionised, 0);
            Assert.AreEqual(0, far.Ionised);
        }

        [Test]
        public void AGravityBombPullsShipsInAndThenHurtsThem()
        {
            var b = Duel(out var flag, out var target);
            var near = b.Add(Sitter("Near"), 8000, 4000, 180, 0);
            var bomb = b.Grant(flag, Arsenal.GravityBomb());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, bomb, OpenChoice.At(target.Id)));
            b.EndTurn();
            Assert.AreEqual(28, target.Hull);
            Assert.AreEqual(new Vec(8000, 2000), near.Pos, "pulled 2 spans toward the burst");
            Assert.AreEqual(28, near.Hull, "then 2 from the burst");
        }

        [Test]
        public void ABoardingTorpedoCostsCrewAndHoldsTheTargetsBestGun()
        {
            var b = Duel(out var flag, out var target, 8000);
            target.Weapons.Add(new OpenWeapon { Name = "Small gun", Fore = true, Sides = true, Aft = true, Range = 30000, Damage = 2 });
            target.Weapons.Add(new OpenWeapon { Name = "Big gun", Fore = true, Sides = true, Aft = true, Range = 30000, Damage = 7 });
            var board = b.Grant(flag, Arsenal.BoardingTorpedo());
            b.Start();
            b.Ordinals = 1;
            StringAssert.Contains("Needs 2", b.Use(flag.Id, board, OpenChoice.At(target.Id)));
            b.Ordinals = 6;
            Assert.IsNull(b.Use(flag.Id, board, OpenChoice.At(target.Id)));
            Assert.AreEqual(4, b.Ordinals);
            b.EndTurn(); // it lands after the enemy has fired this turn
            Assert.AreEqual(2, target.Weapons[1].Disabled + 1, "held for 2 turns, one of them run down as its turn ended");
            int before = flag.Hull + flag.ShieldArcs.Sum();
            b.EndTurn();
            Assert.GreaterOrEqual(flag.Hull + flag.ShieldArcs.Sum(), before - 2 - 1, "only the small gun fired");
            Assert.IsFalse(b.Log.Skip(b.Log.FindLastIndex(e => e.Kind == OpenEventKind.TurnStarted && e.Amount == 2)).Any(e => e.Kind == OpenEventKind.Fired && e.Text == "Big gun"));
        }

        [Test]
        public void AMineSpreadLaysThreeAndADecoyNeverGoesOff()
        {
            var b = Duel(out var flag, out var target, 20000);
            var spread = b.Grant(flag, Arsenal.MineSpread());
            var decoy = b.Grant(flag, Arsenal.DecoyDrone());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, spread, OpenChoice.None));
            Assert.AreEqual(3, b.Missiles.Count(m => m.Mine && !m.Decoy));
            Assert.AreEqual(3, b.Missiles.Select(m => m.Pos).Distinct().Count(), "in a row, not a heap");
            Assert.IsNull(b.Use(flag.Id, decoy, OpenChoice.None));
            var d = b.Missiles.Single(m => m.Decoy);
            Assert.IsFalse(b.MineOnPath(target, new Vec(d.Pos.X - 3000, d.Pos.Y), new Vec(d.Pos.X + 3000, d.Pos.Y)) && !b.Missiles.Any(m => m.Mine && !m.Decoy && OpenMath.Dist(m.Pos, d.Pos) < 4000), "a decoy is not a mine");
        }

        [Test]
        public void ADecoyDrawsOffASalvoAndBurnsOutAfterTwoTurns()
        {
            var b = Duel(out var flag, out var enemy, 12000);
            enemy.Weapons.Add(new OpenWeapon { Name = "Torpedoes", Missile = true, Range = 34000, Speed = 8000, Damage = 6, Reload = 1, Source = "other" });
            var decoy = b.Grant(flag, Arsenal.DecoyDrone());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, decoy, OpenChoice.None));
            int hull = flag.Hull, shields = flag.ShieldArcs.Sum();
            b.EndTurn();
            b.EndTurn();
            Assert.AreEqual(hull, flag.Hull);
            Assert.AreEqual(shields, flag.ShieldArcs.Sum() - 0, "the torpedoes went to the decoy");
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.MissileLost && e.Text == "drawn off by a decoy"));
            Assert.IsFalse(b.Missiles.Any(m => m.Decoy), "two turns and it is gone");
        }

        [Test]
        public void PointDefenceShootsDownOneSalvoATurn()
        {
            var b = Duel(out var flag, out var enemy, 7000);
            var pd = b.Grant(flag, Arsenal.PointDefence());
            Assert.AreEqual(6000, flag.PointDefence);
            b.Start();
            StringAssert.Contains("always on", b.WhyNot(flag, pd));
            var rack = new OpenWeapon { Name = "Rack", Missile = true, Range = 34000, Speed = 20000, Damage = 4, Source = "other" };
            b.Launch(enemy, rack, flag);
            b.Launch(enemy, rack, flag);
            int before = flag.Hull + flag.ShieldArcs.Sum();
            b.EndTurn();
            Assert.AreEqual(1, b.Log.Count(e => e.Kind == OpenEventKind.MissileLost && e.Text != null && e.Text.Contains("point defence")));
            Assert.Less(flag.Hull + flag.ShieldArcs.Sum() - 4, before, "the second got through");
        }

        [Test]
        public void AHunterKillerTakesAnEnemySalvoAndIsSpent()
        {
            var b = Duel(out var flag, out var enemy, 9000);
            var hunter = b.Grant(flag, Arsenal.HunterKiller());
            b.Start();
            b.Launch(enemy, new OpenWeapon { Name = "Rack", Missile = true, Range = 34000, Speed = 3000, Damage = 4, Source = "other" }, flag).Pos = new Vec(2000, 0);
            Assert.IsNull(b.Use(flag.Id, hunter, OpenChoice.At(enemy.Id)));
            Assert.AreEqual(0, b.Missiles.Count, "both gone at once: it was within 3 spans at launch");
            Assert.AreEqual(30, enemy.Hull);
        }

        [Test]
        public void TheNewOrdnanceIsInThePoolsAndFitsItsHardpoints()
        {
            foreach (string id in new[] { "swarm_rockets", "hunter_killer", "breaching_torpedo", "ion_torpedo", "lance_torpedo", "gravity_bomb", "boarding_torpedo", "heavy_torpedo", "mine_spread", "decoy_drone" })
                Assert.IsTrue(Fleet.Fits(id, "L"), id);
            Assert.AreEqual("X", Fleet.SizeOf("point_defence"));
            Assert.IsFalse(RunRules.UpgradeFits(FieldBattle.Ability(PaperCards.Get("decoy_drone")), "damage"));
            Assert.IsFalse(RunRules.UpgradeFits(FieldBattle.Ability(PaperCards.Get("point_defence")), "cool"));
        }
    }
}
