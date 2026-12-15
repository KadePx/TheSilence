using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;

namespace Silence.Tests
{
    /// <summary>The honest intent line and the forecast of the enemy's guns.</summary>
    public class ForecastTests
    {
        static OpenWeapon Gun(string name, int damage, bool fore, bool sides)
            => new OpenWeapon { Name = name, Damage = damage, Fore = fore, Sides = sides, Range = 12000 };

        static OpenShip Gunner(string name, params OpenWeapon[] guns)
        {
            var e = new OpenShip
            {
                Name = name, Side = OpenSide.Enemy, Radius = 500, Hull = 30, MaxHull = 30,
                Armor = new[] { 1, 1, 0, 1 }, MaxSpeed = 2, Agility = 45,
            };
            e.Weapons.AddRange(guns);
            return e;
        }

        [Test]
        public void SlippedWhenTheTargetLeavesEveryArc()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var foe = b.Add(Gunner("Lancer", Gun("Lance", 4, true, false)), 7000, 0, 180, 0);
            b.Start();
            Assert.AreEqual(flag.Id, foe.IntentTargetId);
            Assert.IsFalse(OpenAi.Slipped(b, foe));
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(0, 5000)), "out of its fore arc");
            Assert.IsTrue(OpenAi.Slipped(b, foe));
            Assert.IsEmpty(OpenAi.Forecast(b, out _), "nothing else to shoot: the forecast says no shot");
            Assert.IsNull(b.UndoMove());
            Assert.IsFalse(OpenAi.Slipped(b, foe));
        }

        [Test]
        public void TheForecastChangesNothing()
        {
            var b = new OpenBattle(1);
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            b.Add(Gunner("Gunner", Gun("Lance", 6, true, true), Gun("Broadside", 4, true, true)), 7000, 0, 180, 0);
            b.Start();
            string Snap() => string.Join("|", b.Ships.Select(s => $"{s.Pos}{s.Heading}{s.Hull}{s.HitsTaken}{s.Evading}{s.Marked}{s.MovedThisTurn}{s.Corroded}{string.Join(",", s.ShieldArcs)}{string.Join(",", s.Breached)}"));
            string before = Snap();
            int log = b.Log.Count;
            var threats = OpenAi.Forecast(b, out _, flag.Id, new Vec(-3000, 2000), 90);
            Assert.IsNotEmpty(threats);
            Assert.AreEqual(before, Snap());
            Assert.AreEqual(log, b.Log.Count, "the forecast writes nothing to the log");
        }

        [Test]
        public void TheForecastMatchesTheEnemyTurn()
        {
            var b = new OpenBattle(7);
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var escort = b.Add(OpenContent.Escort("Blade"), 0, 4000, 0, 0);
            b.Add(Gunner("Gunner", Gun("Lance", 7, true, true), Gun("Broadside", 4, true, true)), 7000, 1000, 180, 0);
            b.Add(Gunner("Second", Gun("Guns", 5, true, true)), 6000, 5000, 180, 0);
            b.Start();
            var threats = OpenAi.Forecast(b, out bool approx);
            Assert.IsFalse(approx);
            Assert.AreEqual(3, threats.Count, "every gun that bears");
            int flagHull = flag.Hull, escortHull = escort.Hull;
            b.EndTurn();
            var fired = b.Log.Where(e => e.Kind == OpenEventKind.Fired && b.Get(e.ShipId).Side == OpenSide.Enemy).ToList();
            CollectionAssert.AreEqual(fired.Select(e => (e.ShipId, e.TargetId, e.Text, e.Amount)).ToArray(),
                threats.Select(t => (t.ShooterId, t.TargetId, t.Weapon, t.Hull)).ToArray());
            Assert.AreEqual(threats.Where(t => t.TargetId == flag.Id).Sum(t => t.Hull), flagHull - flag.Hull);
            Assert.AreEqual(threats.Where(t => t.TargetId == escort.Id).Sum(t => t.Hull), escortHull - escort.Hull);
        }

        [Test]
        public void AMoveOutOfArcClearsTheForecast()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            b.Add(Gunner("Lancer", Gun("Lance", 4, true, false)), 7000, 0, 180, 0);
            b.Start();
            Assert.IsTrue(OpenAi.Forecast(b, out _).Any(t => t.TargetId == flag.Id));
            Assert.IsFalse(OpenAi.Forecast(b, out _, flag.Id, new Vec(0, 5000)).Any(t => t.TargetId == flag.Id));
        }

        [Test]
        public void AHushedEnemyStillFiresInTheForecast()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var foe = b.Add(Gunner("Lancer", Gun("Lance", 4, true, false)), 7000, 0, 180, 0);
            b.Start();
            foe.Hushed = 2; // it holds still, but its guns still fire
            Assert.AreEqual(1, OpenAi.Forecast(b, out _).Count(t => t.ShooterId == foe.Id));
        }
    }
}
