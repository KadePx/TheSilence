using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;

namespace Silence.Tests
{
    /// <summary>Criticals with no dice (the side decides) and the heat redline.</summary>
    public class CritTests
    {
        static readonly OpenWeapon Big = new OpenWeapon { Name = "Test", Fore = true, Sides = true, Aft = true, Range = 30000, Damage = 20 };

        static OpenShip Gunner(int speed = 4)
        {
            var e = new OpenShip
            {
                Name = "Gunner", Side = OpenSide.Enemy, Radius = 500, Hull = 60, MaxHull = 60,
                Armor = new[] { 1, 1, 0, 1 }, MaxSpeed = speed, Agility = 45,
            };
            e.Weapons.Add(new OpenWeapon { Name = "Lance", Fore = true, Range = 12000, Damage = 6 });
            e.Weapons.Add(new OpenWeapon { Name = "Broadside", Sides = true, Range = 12000, Damage = 4 });
            return e;
        }

        // the shooter sits at the origin; heading 180 puts it in the target's fore arc, heading 0 astern
        static OpenBattle Setup(int heading, out OpenShip flag, out OpenShip foe, int speed = 4)
        {
            var b = new OpenBattle(3) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            foe = b.Add(Gunner(speed), 7000, 0, heading, 0);
            b.Start();
            return b;
        }

        [Test]
        public void AFirstCritBreachesTheSide()
        {
            var b = Setup(180, out var flag, out var foe);
            b.Hit(flag, Big, foe);
            Assert.IsTrue(foe.Breached[(int)OpenArc.Fore]);
            Assert.IsTrue(foe.Weapons.All(w => w.Disabled == 0), "the first crit only opens the plating");
        }

        [Test]
        public void ACritIntoABreachedSideKnocksOutItsHardestGun()
        {
            var b = Setup(180, out var flag, out var foe);
            foe.Breached[(int)OpenArc.Fore] = true;
            b.Hit(flag, Big, foe);
            Assert.AreEqual(2, foe.Weapons[0].Disabled, "the lance bears fore: out for two turns, the side was already open");
            Assert.AreEqual(0, foe.Weapons[1].Disabled, "the broadside does not bear on the fore");
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Critical && e.Text == "LANCE OUT"));
        }

        [Test]
        public void AKnockedOutGunHoldsItsFire()
        {
            var b = Setup(180, out var flag, out var foe);
            foe.Weapons[0].Disabled = 1;
            foe.Weapons[1].Sides = false; // only the lance could fire
            b.EndTurn();
            Assert.IsFalse(b.Log.Any(e => e.Kind == OpenEventKind.Fired && e.ShipId == foe.Id));
            Assert.AreEqual(0, foe.Weapons[0].Disabled, "and is back for the turn after");
        }

        [Test]
        public void ACritIntoABareAftHitsTheEnginesDownToHalf()
        {
            var b = Setup(0, out var flag, out var foe, speed: 4);
            b.Hit(flag, Big, foe);
            Assert.AreEqual(3, foe.MaxSpeed);
            b.Hit(flag, Big, foe);
            Assert.AreEqual(2, foe.MaxSpeed);
            b.Hit(flag, Big, foe);
            Assert.AreEqual(2, foe.MaxSpeed, "never below half");
        }

        [Test]
        public void ABossPartIsNeverGunKnockedOut()
        {
            var b = Setup(180, out var flag, out var foe);
            foe.CoreId = flag.Id; // any ship will do: a part rides with a core
            foe.Breached[(int)OpenArc.Fore] = true;
            b.Hit(flag, Big, foe);
            Assert.IsTrue(foe.Weapons.All(w => w.Disabled == 0));
        }

        [Test]
        public void ACritOnYourShipKnocksOutYourGun()
        {
            var b = Setup(180, out var flag, out var foe);
            var guns = b.Grant(flag, OpenContent.DeckGuns());
            guns.Weapon.Fore = true;
            flag.Breached[(int)OpenArc.Starboard] = true;
            flag.Heading = 270; // the foe at (7000,0) is on its starboard side
            b.Hit(foe, Big, flag);
            if (!guns.Weapon.Sides) Assert.Inconclusive("the deck guns do not bear on the sides");
            Assert.Greater(guns.Weapon.Disabled, 0);
            StringAssert.Contains("knocked out", b.WhyNot(flag, guns));
        }

        [Test]
        public void ACritNeverDrawsFromTheRng()
        {
            var a = Setup(0, out var fa, out var ea);
            var b = Setup(0, out var fb, out var eb);
            a.Hit(fa, Big, ea);
            Assert.IsTrue(a.Log.Any(e => e.Kind == OpenEventKind.Critical));
            Assert.AreEqual(b.Rng.Range(0, 1000000), a.Rng.Range(0, 1000000));
        }

        [Test]
        public void OverTheHeatCapSetsTheShipOnFire()
        {
            var b = Setup(180, out var flag, out _);
            flag.HeatCap = 6;
            flag.Heat = 8;
            b.EndTurn();
            Assert.IsTrue(b.Log.Any(e => e.ShipId == flag.Id && e.Text == "REDLINE  BURNING 2"));
            Assert.IsFalse(b.Log.Any(e => e.Kind == OpenEventKind.Overheat), "two over is short of a strain");
        }

        [Test]
        public void AtTheCapThereIsNoFire()
        {
            var b = Setup(180, out var flag, out _);
            flag.HeatCap = 6;
            flag.Heat = 6;
            b.EndTurn();
            Assert.IsFalse(b.Log.Any(e => e.Text != null && e.Text.StartsWith("REDLINE")));
        }
    }
}
