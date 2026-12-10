using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;

namespace Silence.Tests
{
    /// <summary>The statuses the new weapon families use: Tethered, Jammed, Silenced, and being shoved.</summary>
    public class OpenStatusTests
    {
        static OpenShip Sitter(int hull = 30) => new OpenShip
        {
            Name = "Sitter", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 4, Radius = 500, Hull = hull, MaxHull = hull,
            Shields = 3, MaxShields = 3, Armor = new[] { 2, 2, 2, 2 }, Agility = 180,
        };

        static OpenBattle Duel(out OpenShip flag, out OpenShip target, int distance = 8000)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            target = b.Add(Sitter(), distance, 0, 180, 0);
            return b;
        }

        static OpenCard Gun(OpenBattle b, OpenShip ship, int range, bool missile = false)
            => b.Grant(ship, new OpenCard
            {
                Art = "deck_guns", Name = "Test gun", Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy,
                Weapon = new OpenWeapon { Name = "Test gun", Fore = true, Sides = true, Range = range, Damage = 3, Missile = missile },
            });

        [Test]
        public void ATetheredShipOfYoursCannotMoveFurtherFromItsHolderButCanMoveNearer()
        {
            var b = Duel(out var flag, out var holder, 8000);
            b.Start();
            b.Tether(holder, flag, 2);
            Assert.AreEqual(2, flag.Tethered);
            Assert.AreEqual(10000, flag.TetherLength, "8 spans apart now, plus a span a turn");
            StringAssert.Contains("Tethered", b.MoveTo(flag.Id, new Vec(-3000, 0)), "11 spans away is past the line");
            Assert.AreEqual(new Vec(0, 0), flag.Pos, "a refused move changes nothing");
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(-2000, 0)), "10 spans away is the line's length");
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(1000, 0)), "nearer is always allowed");
        }

        [Test]
        public void ATetherRunsDownByATurnAndPartsWhenTheHolderDies()
        {
            var b = Duel(out var flag, out var holder, 8000);
            holder.MaxSpeed = 0;
            b.Start();
            b.Tether(holder, flag, 2);
            b.EndTurn();
            Assert.AreEqual(1, flag.Tethered, "one of its turns has gone");
            b.EndTurn();
            Assert.AreEqual(0, flag.Tethered);
            Assert.AreEqual(-1, flag.TetheredBy);

            b.Tether(holder, flag, 3);
            Assert.IsTrue(b.TetherHolds(flag, flag.Pos, new Vec(flag.Pos.X - 5000, flag.Pos.Y)));
            holder.Hull = 0;
            Assert.IsFalse(b.TetherHolds(flag, flag.Pos, new Vec(flag.Pos.X - 5000, flag.Pos.Y)), "the line parts with the ship that held it");
        }

        [Test]
        public void ATetheredEnemyStaysOnItsLine()
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var b = new OpenBattle(seed);
                var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
                var runner = b.Add(Sitter(), 6000, 0, 0, 0);
                runner.MaxSpeed = 8;
                runner.Weapons.Add(new OpenWeapon { Name = "Long gun", Fore = true, Sides = true, Range = 30000, Damage = 1 }); // it would like to stand far off
                b.Start();
                b.Tether(flag, runner, 2);
                int line = runner.TetherLength;
                b.EndTurn();
                Assert.LessOrEqual(OpenMath.Dist(flag.Pos, runner.Pos), line, $"seed {seed}: its move ended inside the line");
                Assert.AreEqual(1, runner.Tethered, "and its turn ran the tether down");
            }
        }

        [Test]
        public void JammedGunsReachThreeSpansLessAStackAndMissilesDoNot()
        {
            var b = Duel(out var flag, out var target, 8500); // 8 spans to its edge
            var gun = Gun(b, flag, 10000);
            var rack = Gun(b, flag, 10000, true);
            b.Start();
            Assert.AreEqual(Shot.Clear, b.CheckNow(flag, gun.Weapon, target));
            b.Jam(flag, 1);
            Assert.AreEqual(Shot.OutOfRange, b.CheckNow(flag, gun.Weapon, target), "10 spans less 3 is 7: short of 8");
            Assert.AreEqual(Shot.Clear, b.CheckNow(flag, rack.Weapon, target), "missiles are not guns");
            Assert.IsNotNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)), "the rules refuse the shot, not just the forecast");
            b.Jam(flag, 5);
            Assert.AreEqual(Shot.Clear, b.Check(new Vec(7000, 0), 0, gun.Weapon, target, b.Steady(flag)), "however jammed, guns still reach a span");
            Assert.AreEqual(Shot.OutOfRange, b.Check(new Vec(6900, 0), 0, gun.Weapon, target, b.Steady(flag)));
            b.EndTurn();
            Assert.AreEqual(5, flag.Jammed, "one stack wears off at the end of each of its turns");
        }

        [Test]
        public void AJammedEnemyCannotHitFromWhereItCouldBefore()
        {
            var b = Duel(out var flag, out var enemy, 9800); // 8.5 spans to the flagship's edge
            enemy.MaxSpeed = 0;
            enemy.Weapons.Add(new OpenWeapon { Name = "Gun", Fore = true, Sides = true, Range = 10000, Damage = 6 });
            b.Start();
            b.Jam(enemy, 1);
            int hull = flag.Hull, shields = flag.ShieldArcs.Sum();
            b.EndTurn();
            Assert.AreEqual(hull, flag.Hull);
            Assert.AreEqual(shields, flag.ShieldArcs.Sum(), "its shot fell short");
            Assert.AreEqual(0, enemy.Jammed, "and the jam wore off with its turn");
        }

        [Test]
        public void ASilencedShipCanOnlyMoveAndFireAndASilencedFlagshipGivesNoOrders()
        {
            var b = Duel(out var flag, out var target, 6000);
            var gun = Gun(b, flag, 12000);
            var brace = b.Grant(flag, OpenContent.Brace());
            var guard = b.Grant(flag, OpenContent.Guard());
            var order = b.AddOrder(OpenContent.ConcentrateFire());
            b.Start();
            b.Silence(flag, 1);
            StringAssert.Contains("Silenced", b.WhyNot(flag, brace));
            StringAssert.Contains("Silenced", b.WhyNot(flag, guard));
            StringAssert.Contains("Silenced", b.WhyNot(order));
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)), "it still fires");
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(-1000, 0)), "and still moves");
            b.EndTurn();
            Assert.AreEqual(0, flag.Silenced, "one turn");
            Assert.IsNull(b.WhyNot(flag, brace));
            Assert.IsNull(b.WhyNot(order));
        }

        [Test]
        public void AShoveMovesAShipStraightAwayAndAPullBringsItNearer()
        {
            var b = Duel(out var flag, out var target, 8000);
            b.Start();
            Assert.AreEqual(3000, b.Shove(flag.Pos, target, 3000));
            Assert.AreEqual(new Vec(11000, 0), target.Pos);
            Assert.AreEqual(30, target.Hull, "open space: no harm");
            Assert.AreEqual(3000, b.Shove(flag.Pos, target, 3000, true));
            Assert.AreEqual(new Vec(8000, 0), target.Pos);
            target.Pos = new Vec(3500, 0);
            int went = b.Shove(flag.Pos, target, 6000, true);
            Assert.Less(went, 6000, "a pull stops short of where it is pulled to");
            Assert.GreaterOrEqual(OpenMath.Dist(flag.Pos, target.Pos), flag.Radius + target.Radius, "and never onto the ship pulling");
        }

        [Test]
        public void ShovedIntoARockItStopsAndTakesTwoStraightThrough()
        {
            var b = Duel(out var flag, out var target, 8000);
            b.Rocks.Add(new OpenRock { Pos = new Vec(11000, 0), Radius = 1000 });
            b.Start();
            int shields = target.ShieldArcs.Sum();
            int went = b.Shove(flag.Pos, target, 3000);
            Assert.Less(went, 3000);
            Assert.GreaterOrEqual(OpenMath.Dist(target.Pos, new Vec(11000, 0)), 1500, "it stops at the rock, not in it");
            Assert.AreEqual(30 - OpenBattle.ShoveRockDamage, target.Hull);
            Assert.AreEqual(shields, target.ShieldArcs.Sum(), "shields and armor do not help");
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Collision && e.ShipId == target.Id && e.Amount == 2));

            target.Hull = 1;
            target.Pos = new Vec(8000, 0);
            b.Shove(flag.Pos, target, 3000);
            Assert.IsFalse(target.Alive, "the rock can finish a ship");
        }

        [Test]
        public void AShoveStopsAtTheEdgeAndAtAnotherShipWithoutHarm()
        {
            var b = Duel(out var flag, out var target, 8000);
            var wall = b.Add(Sitter(), 10000, 0, 180, 0);
            b.Start();
            b.Shove(flag.Pos, target, 3000);
            Assert.Less(target.Pos.X, 10000 - 999, "it stops short of the ship behind it");
            Assert.AreEqual(30, target.Hull);
            Assert.AreEqual(30, wall.Hull);
            wall.Pos = new Vec(0, 15000);
            target.Pos = new Vec(b.HalfWidth - 1000, 0);
            b.Shove(flag.Pos, target, 3000);
            Assert.LessOrEqual(target.Pos.X + target.Radius, b.HalfWidth, "nothing is shoved off the field");
            Assert.AreEqual(30, target.Hull);
        }
    }
}
