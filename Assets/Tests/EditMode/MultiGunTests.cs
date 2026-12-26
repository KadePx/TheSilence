using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;

namespace Silence.Tests
{
    /// <summary>On the field each enemy fires every gun that bears; bosses, their parts, Echoes and Feral ships fire one.</summary>
    public class MultiGunTests
    {
        static OpenWeapon Gun(string name, int damage, bool fore, bool sides)
            => new OpenWeapon { Name = name, Damage = damage, Fore = fore, Sides = sides, Range = 12000 };

        static OpenBattle Setup(out OpenShip flag, out OpenShip enemy, params OpenWeapon[] guns)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var e = new OpenShip
            {
                Name = "Gunner", Side = OpenSide.Enemy, Radius = 500, Hull = 30, MaxHull = 30,
                Armor = new[] { 0, 0, 0, 0 }, MaxSpeed = 2, Agility = 45,
            };
            e.Weapons.AddRange(guns);
            enemy = b.Add(e, 7000, 0, 180, 0); // the flagship sits dead ahead of it
            return b;
        }

        static int Shots(OpenBattle b, OpenShip s) => b.Log.Count(e => e.Kind == OpenEventKind.Fired && e.ShipId == s.Id);

        [Test]
        public void AnEnemyFiresEveryGunThatBears()
        {
            var b = Setup(out _, out var enemy, Gun("Lance", 4, true, true), Gun("Broadside", 3, true, true));
            b.Start();
            StringAssert.Contains("+ Broadside 3", enemy.IntentText, "the callout lists every gun that bears");
            b.EndTurn();
            Assert.AreEqual(2, Shots(b, enemy));
        }

        [Test]
        public void AGunThatDoesNoDamageIsNamedWithoutANumber()
        {
            var heat = FieldBattle.FamilyGun("ascendancy", false);
            Assert.IsTrue(heat.NoDamage, "the heat projector");
            Assert.AreEqual("no damage", heat.DamageText);
            Assert.AreEqual("4 dmg", Gun("Lance", 4, true, true).DamageText);

            var b = Setup(out _, out var enemy, Gun("Lance", 4, true, true), heat);
            b.Start();
            StringAssert.Contains("Lance 4", enemy.IntentText);
            StringAssert.Contains("Heat projector", enemy.IntentText);
            StringAssert.DoesNotContain("projector 0", enemy.IntentText);
        }

        [Test]
        public void AGunOutOfArcHoldsItsFire()
        {
            var b = Setup(out _, out var enemy, Gun("Lance", 4, true, false), Gun("Broadside", 3, false, true));
            b.Start();
            Assert.IsFalse(enemy.IntentText.Contains("Broadside"));
            b.EndTurn();
            Assert.AreEqual(1, Shots(b, enemy), "only the fore gun bears on a ship dead ahead");
        }

        [Test]
        public void TheHardestHitterFiresFirst()
        {
            var b = Setup(out _, out var enemy, Gun("Popgun", 2, true, true), Gun("Lance", 5, true, true));
            b.Start();
            b.EndTurn();
            var fired = b.Log.Where(e => e.Kind == OpenEventKind.Fired && e.ShipId == enemy.Id).ToList();
            CollectionAssert.AreEqual(new[] { "Lance", "Popgun" }, fired.Select(e => e.Text).ToArray());
            StringAssert.StartsWith("Lance", enemy.IntentText);
        }

        [Test]
        public void AnEchoStillFiresOneGun()
        {
            var b = Setup(out _, out var enemy, Gun("Lance", 4, true, true), Gun("Broadside", 3, true, true));
            enemy.Echo = true;
            b.Start();
            b.EndTurn();
            Assert.AreEqual(1, Shots(b, enemy));
        }

        [Test]
        public void ABossPartStillFiresOneGun()
        {
            var b = Setup(out _, out var enemy, Gun("Lance", 4, true, true), Gun("Broadside", 3, true, true));
            enemy.CoreId = 5;
            Assert.IsTrue(OpenAi.OneGun(b, enemy));
        }

        [Test]
        public void SecondaryGunsDealTheirShare()
        {
            var s = new OpenShip { Name = "Cruiser" };
            var main = Gun("Lance", 6, true, false);
            var side = Gun("Broadside", 4, false, true);
            var heat = new OpenWeapon { Name = "Heat projector", NoDamage = true, Damage = 0, HeatDealt = 2 };
            var torp = new OpenWeapon { Name = "Torpedoes", Missile = true, Damage = 5 };
            s.Weapons.AddRange(new[] { main, side, heat, torp });
            FieldBattle.Secondary(s, 50);
            Assert.AreEqual(6, main.Damage, "the hardest hitter keeps its damage");
            Assert.AreEqual(2, side.Damage);
            Assert.AreEqual(5, torp.Damage, "missiles are left alone");

            var lone = new OpenShip { Name = "Frigate" };
            var only = Gun("Fore guns", 6, true, false);
            lone.Weapons.Add(only);
            FieldBattle.Secondary(lone, 50);
            Assert.AreEqual(6, only.Damage, "a ship with one gun keeps it whole");
        }
    }
}
