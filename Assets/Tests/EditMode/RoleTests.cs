using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>Ship roles: Monitor, Interdictor, Tug, Brander and Siege, and the hulls that have them.</summary>
    public class RoleTests
    {
        static OpenShip Sitter(string name = "Sitter", int speed = 0) => new OpenShip
        {
            Name = name, Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = speed, Radius = 500, Hull = 30, MaxHull = 30, Agility = 180,
        };

        static OpenBattle Duel(out OpenShip flag, out OpenShip target, int distance = 14000)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false, Ordinals = 6 };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            flag.MaxAP = 6;
            flag.HeatCap = 30;
            target = b.Add(Sitter(), distance, 0, 180, 0);
            return b;
        }

        static RunState AtFirstBattle(RunContent c, string hull)
        {
            var r = RunRules.NewRun(5, c);
            r.Field = true;
            Assert.IsNull(RunRules.AddShip(r, c, hull), hull);
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            return r;
        }

        [Test]
        public void SiegeFireArcsOverRocksButNotAtAnythingClose()
        {
            var b = Duel(out var flag, out var target);
            b.Rocks.Add(new OpenRock { Name = "Rock", Pos = new Vec(7000, 0), Radius = 1500 });
            var mortar = b.Grant(flag, Arsenal.SiegeMortar());
            var gun = b.Grant(flag, OpenContent.MassDriver());
            b.Start();
            Assert.AreEqual(Shot.Blocked, b.CheckNow(flag, gun.Weapon, target), "a gun needs a clear line");
            Assert.IsNull(b.Use(flag.Id, mortar, OpenChoice.At(target.Id)), "the mortar does not");
            Assert.AreEqual(23, target.Hull);
            target.Pos = new Vec(8000, 6000);
            mortar.Wait = 0;
            StringAssert.Contains("Too close", b.Use(flag.Id, mortar, OpenChoice.At(target.Id)));
        }

        [Test]
        public void AnInterdictorDragsAtEnemiesNearIt()
        {
            var b = Duel(out var flag, out var runner, 6000);
            runner.MaxSpeed = 6;
            var far = b.Add(Sitter("Far", 6), 20000, 9000, 180, 0);
            b.Start();
            Assert.AreEqual(6000, b.Ring(runner));
            flag.Interdict = FieldBattle.InterdictReach;
            Assert.AreEqual(4000, b.Ring(runner), "within 6 spans: 2 less");
            Assert.AreEqual(6000, b.Ring(far), "out of reach");
            var was = runner.Pos;
            b.EndTurn();
            Assert.LessOrEqual(OpenMath.Dist(was, runner.Pos), 4000, "and its move obeys it");
        }

        [Test]
        public void ABranderDestroysItselfAndBurnsEverythingNear()
        {
            var b = Duel(out var flag, out var near, 20000);
            var pyre = b.Add(new OpenShip { Name = "Pyre", Art = "asc_escort", Side = OpenSide.Player, MaxSpeed = 5, Radius = 500, Hull = 10, MaxHull = 10, Agility = 90 }, 12000, 0, 0, 0);
            near.Pos = new Vec(14000, 0);
            var far = b.Add(Sitter("Far"), 14000, 9000, 180, 0);
            var boom = b.Grant(pyre, Arsenal.PyreDetonate());
            b.Start();
            StringAssert.Contains("itself", b.Use(pyre.Id, boom, OpenChoice.At(flag.Id)));
            Assert.IsTrue(pyre.Alive);
            Assert.IsNull(b.Use(pyre.Id, boom, OpenChoice.At(pyre.Id)));
            Assert.IsFalse(pyre.Alive);
            Assert.AreEqual(4, b.Ordinals, "its crew");
            Assert.AreEqual(22, near.Hull);
            Assert.AreEqual(3, near.Burning);
            Assert.AreEqual(30, far.Hull);
            Assert.AreEqual(OpenOutcome.Ongoing, b.Outcome, "the flagship fights on");
        }

        [Test]
        public void AMonitorsLargeGunHitsHarderAndItTurnsSlowly([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            string hull = faction == "concord" ? "long_gun" : "sentence_bearer";
            var r = AtFirstBattle(c, hull);
            var b = FieldBattle.Build(r, c);
            var ship = b.Ships.First(s => s.Side == OpenSide.Player && s.Slot == r.Ships.Count - 1);
            Assert.AreEqual(FieldBattle.MonitorTurn, ship.Agility);
            var def = c.Hulls.Find(h => h.Id == hull);
            string big = def.Fit[def.Hardpoints.IndexOf("L")];
            int plain = FieldBattle.Ability(PaperCards.Get(big)).Weapon.Damage;
            var gun = ship.Abilities.First(a => a.Weapon != null && a.Name == FieldBattle.Ability(PaperCards.Get(big)).Name);
            Assert.AreEqual(plain + FieldBattle.MonitorDamage, gun.Weapon.Damage);
            StringAssert.Contains((plain + FieldBattle.MonitorDamage) + " dmg", gun.Text, "and its text says so");
        }

        [Test]
        public void EveryRoleHullJoinsFightsAndHasItsTrait([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var roles = c.Hulls.Where(h => h.Role != "").ToList();
            Assert.AreEqual(4, roles.Select(h => h.Role).Distinct().Count(), "four of the five roles");
            foreach (var hull in roles)
            {
                Assert.AreEqual(hull.Hardpoints.Count, hull.Fit.Count, hull.Id);
                for (int k = 0; k < hull.Fit.Count; k++)
                    if (hull.Fit[k] != "") Assert.IsTrue(Fleet.Fits(Fleet.SizeOf(hull.Fit[k]), hull.Hardpoints[k]), $"{hull.Id}: {hull.Fit[k]} in a {hull.Hardpoints[k]}");
                var r = AtFirstBattle(c, hull.Id);
                var b = FieldBattle.Build(r, c);
                var ship = b.Ships.First(s => s.Side == OpenSide.Player && s.Slot == r.Ships.Count - 1);
                switch (hull.Role)
                {
                    case "interdictor": Assert.AreEqual(FieldBattle.InterdictReach, ship.Interdict, hull.Id); break;
                    case "tug": Assert.IsTrue(ship.Abilities.Any(a => a.Weapon != null && a.Weapon.Push > 0), hull.Id); break;
                    case "brander": Assert.IsTrue(ship.Abilities.Any(a => a.Kind == OpenKind.Detonate), hull.Id); break;
                    case "siege": Assert.IsTrue(ship.Abilities.Any(a => a.Weapon != null && a.Weapon.Indirect), hull.Id); break;
                    case "monitor": Assert.AreEqual(FieldBattle.MonitorTurn, ship.Agility, hull.Id); break;
                }
                b.Start();
                for (int t = 0; t < 6 && b.Outcome == OpenOutcome.Ongoing; t++) OpenBot.PlayTurn(b);
            }
            Assert.IsNull(Fleet.SizeOf("detonate"), "a hull's own ability is not an item");
            Assert.IsNull(Fleet.SizeOf("tow_cable"));
        }
    }
}
