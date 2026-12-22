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
        public void CoachDistinguishesASeekerFromASalvoThatWillHitARock()
        {
            var b = new OpenBattle(1);
            var s = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var foe = b.Add(Gunner("Target"), 8000, 0, 180, 0);
            var gun = b.Grant(s, new OpenCard { Kind = OpenKind.Fire, Target = OpenTarget.Enemy,
                Weapon = new OpenWeapon { Missile = true, Range = 13000, Speed = 4000 } });
            b.Start();
            b.Rocks.Add(new OpenRock { Pos = new Vec(4000, 0), Radius = 600 });
            Assert.IsFalse(b.ClearShotNow(s, gun, foe));
            gun.Weapon.Seeker = true;
            Assert.IsTrue(b.ClearShotNow(s, gun, foe));
            gun.Wait = 1;
            Assert.IsFalse(b.ClearShotNow(s, gun, foe));
        }

        [Test]
        public void CoursePreviewChecksFacingAndBurnCostWithoutSpendingActions()
        {
            var b = new OpenBattle(1);
            var s = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            b.Add(Gunner("Target"), 14500, 0, 180, 0);
            b.Grant(s, new OpenCard { Kind = OpenKind.Fire, Target = OpenTarget.Enemy, Cost = 2, Weapon = Gun("Shot", 4, true, false) });
            b.Start();
            var to = new Vec(3000, 0);
            int actions = s.AP;
            Assert.AreEqual(1, b.GunsAfterMove(s, to, 0, 2));
            Assert.AreEqual(0, b.GunsAfterMove(s, to, 180, 2));
            Assert.AreEqual(0, b.GunsAfterMove(s, to, 0, 1));
            Assert.AreEqual(actions, s.AP);
            Assert.AreEqual(new Vec(0, 0), s.Pos);
            Assert.IsFalse(b.CanUndo);
        }

        [Test]
        public void PreviewSongCountsAnOverlappingCantorOnlyOnce()
        {
            var b = new OpenBattle(1);
            var singer = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var ally = b.Add(OpenContent.Flagship(), 3000, 0, 0, 0);
            var other = b.Add(OpenContent.Flagship(), 6000, 0, 0, 0);
            singer.SynapseReach = 4000;
            Assert.IsTrue(b.InSynapse(ally));
            Assert.IsFalse(b.InSynapseAfterMove(ally, singer, new Vec(-2500, 0)));
            Assert.IsFalse(b.InSynapseAfterMove(ally, ally, new Vec(5000, 0)));
            other.SynapseReach = 3000;
            Assert.IsTrue(b.InSynapseAfterMove(ally, singer, new Vec(-2500, 0)));
            Assert.IsTrue(b.InSynapse(ally));
        }

        [TestCase(false, false, 5)]
        [TestCase(true, false, 14)]
        [TestCase(true, true, 18)]
        public void FirstImpactAndCostMatchTheChosenOptions(bool expend, bool relics, int expected)
        {
            var b = new OpenBattle(1) { Ordinals = 24 };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var foe = b.Add(Gunner("Target"), 16000, 0, 180, 0);
            var lance = b.Grant(flag, new OpenCard
            {
                Kind = OpenKind.Fire, Name = "Lance", Cost = 2, Heat = 3, Target = OpenTarget.Enemy,
                ExpendCost = 3, ExpendBonus = 6, ExpendIgnoresShields = true,
                Weapon = new OpenWeapon { Fore = true, Damage = 9, Type = OpenDamage.Lance, Range = 18000 }
            });
            if (relics) { b.Perks.Keys.Add("cold_optics"); b.Perks.Keys.Add("quiet_engine"); }
            b.Start();
            foe.ShieldArcs[(int)OpenArc.Fore] = 3;
            int events = b.Log.Count, actions = flag.AP;
            var preview = b.PreviewShot(flag, lance, foe, expend);
            b.PreviewShot(flag, lance, foe, !expend);
            Assert.AreEqual(expected, preview.Hull);
            Assert.AreEqual(events, b.Log.Count);
            Assert.AreEqual(actions, flag.AP);
            Assert.AreEqual(24, b.Ordinals);
            Assert.IsFalse(b.Perks.ColdOpticsUsed);
            Assert.AreEqual(relics ? 0 : 3, b.HeatCost(lance));
            Assert.IsNull(b.Use(flag.Id, lance, OpenChoice.At(foe.Id, expend)));
            Assert.AreEqual(preview.Hull, b.Log.Last(e => e.Kind == OpenEventKind.Fired).Amount);
            Assert.AreEqual(expend ? 21 : 24, b.Ordinals);
            Assert.AreEqual(b.HeatCost(lance), flag.Heat);
            Assert.AreEqual(relics, b.Perks.ColdOpticsUsed);
        }

        [Test]
        public void PreviewingSharedDamageDoesNotHurtTheAnthem()
        {
            var b = new OpenBattle(1) { RangeBands = false };
            var ship = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var core = b.Add(Gunner("Anthem"), 10000, 0, 180, 0);
            var foe = b.Add(Gunner("Escort"), 7000, 0, 180, 0);
            core.SynapseReach = 5000;
            b.Boss = new OpenBoss { Kind = "anthem", CoreId = core.Id };
            var card = new OpenCard { Weapon = new OpenWeapon { Type = OpenDamage.Lance, Damage = 9 } };
            var preview = b.PreviewShot(ship, card, foe, false);
            Assert.AreEqual(4, preview.Hull);
            Assert.AreEqual(30, core.Hull);
            Assert.AreEqual(30, foe.Hull);
            Assert.AreEqual(preview.Hull, b.Hit(ship, card.Weapon, foe));
            Assert.AreEqual(25, core.Hull);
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
