using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The build relics: each one is a rule of its own, switched on by its key.</summary>
    public class BuildRelicTests
    {
        static OpenShip Sitter(string name = "Sitter", int hull = 30, int shields = 0, int armor = 0) => new OpenShip
        {
            Name = name, Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 500, Hull = hull, MaxHull = hull,
            Shields = shields, MaxShields = shields, ShieldRegen = 0, Armor = new[] { armor, armor, armor, armor }, Agility = 0,
        };

        static OpenBattle Duel(out OpenShip flag, out OpenShip target, string perk, int distance = 8000, int shields = 0, int armor = 0)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false, Ordinals = 6 };
            if (perk != null) b.Perks.Keys.Add(perk);
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            flag.MaxAP = 8;
            flag.HeatCap = 40;
            target = b.Add(Sitter("Sitter", 30, shields, armor), distance, 0, 180, 0);
            return b;
        }

        [Test]
        public void RailRelics()
        {
            foreach (var (perk, behindHull) in new[] { ((string)null, 27), ("tungsten_cores", 24), ("plumb_line", 25) })
            {
                var b = Duel(out var flag, out var front, perk);
                var behind = b.Add(Sitter("Behind"), 12000, 0, 180, 0);
                var rail = b.Grant(flag, Arsenal.RailGun());
                b.Start();
                Assert.IsNull(b.Use(flag.Id, rail, OpenChoice.At(front.Id)));
                Assert.AreEqual(behindHull, behind.Hull, perk ?? "none");
            }
        }

        [Test]
        public void ArcRelics()
        {
            var b = Duel(out var flag, out var first, "copper_halo");
            b.Perks.Keys.Add("ground_fault");
            var second = b.Add(Sitter("Second"), 8000, 3000, 180, 0);
            var third = b.Add(Sitter("Third"), 8000, 6000, 180, 0);
            var craft = b.Add(new OpenShip { Name = "Dart", Art = "dart", Side = OpenSide.Enemy, IsCraft = true, MaxSpeed = 8, Radius = 200, Hull = 6, MaxHull = 6, Weapons = { new OpenWeapon { Name = "Guns", Damage = 1 } } }, 8000, 8500, 180, 0);
            var arc = b.Grant(flag, Arsenal.ArcProjector());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, arc, OpenChoice.At(first.Id)));
            Assert.AreEqual(29, third.Hull, "the second jump");
            Assert.IsFalse(craft.Alive, "a third jump, and onto a craft: gone");
        }

        [Test]
        public void GravitonRelics()
        {
            var b = Duel(out var flag, out var target, "lodestone");
            b.Perks.Keys.Add("shatter_point");
            b.Rocks.Add(new OpenRock { Name = "Rock", Pos = new Vec(14000, 0), Radius = 1000 });
            var lance = b.Grant(flag, Arsenal.GravitonLance());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, lance, OpenChoice.At(target.Id)));
            Assert.Greater(target.Pos.X, 12000, "5 spans, not 3: far enough to reach the rock");
            Assert.AreEqual(30 - 2 - 4, target.Hull, "and the rock does 4");
        }

        [Test]
        public void ThermalRelics()
        {
            var b = Duel(out var flag, out var target, "feverglass");
            b.Perks.Keys.Add("kindling_doctrine");
            var heat = b.Grant(flag, Arsenal.SunLance());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, heat, OpenChoice.At(target.Id)));
            Assert.AreEqual(6, target.Heat, "5 and 1 more");
            b.EndTurn();
            Assert.AreEqual(2, target.Burning, "overheated: Burning 2");
        }

        [Test]
        public void MissileRelics()
        {
            var b = Duel(out var flag, out var target, "wide_racks");
            b.Perks.Keys.Add("fuse_discipline");
            b.Perks.Keys.Add("paper_trail");
            var friend = b.Add(new OpenShip { Name = "Friend", Art = "asc_escort", Side = OpenSide.Player, MaxSpeed = 4, Radius = 500, Hull = 14, MaxHull = 14, Agility = 90 }, 8000, 2500, 0, 0);
            var rockets = b.Grant(flag, Arsenal.SwarmRockets());
            var bomb = b.Grant(flag, Arsenal.GravityBomb());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, rockets, OpenChoice.At(target.Id)));
            Assert.AreEqual(8, b.Missiles.Count);
            Assert.IsNull(b.Use(flag.Id, bomb, OpenChoice.At(target.Id)));
            target.Guarding = true;
            b.EndTurn();
            Assert.AreEqual(14, friend.Hull, "its own burst leaves it alone");
            Assert.AreEqual(b.MaxCommand + 1, b.Command, "one rocket was shot down by the guard");
        }

        [Test]
        public void GunRelics()
        {
            var b = Duel(out var flag, out var target, "cold_optics", 8000, 0, 2);
            var lance = b.Grant(flag, new OpenCard { Art = "lance_volley", Name = "Lance", Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy, Weapon = new OpenWeapon { Name = "Lance", Fore = true, Range = 20000, Damage = 4, Type = OpenDamage.Lance } });
            var gun = b.Grant(flag, new OpenCard { Art = "deck_guns", Name = "Gun", Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy, Weapon = new OpenWeapon { Name = "Gun", Fore = true, Range = 20000, Damage = 4 } });
            b.Start();
            Assert.IsNull(b.Use(flag.Id, lance, OpenChoice.At(target.Id)));
            Assert.AreEqual(22, target.Hull, "4 and Cold Optics' 4");
            lance.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, lance, OpenChoice.At(target.Id)));
            Assert.AreEqual(18, target.Hull, "only the first");
            b.Perks.Keys.Add("shell_hoist");
            b.Perks.Keys.Add("ledger_of_wounds");
            for (int i = 0; i < 4; i++) target.Breached[i] = false;
            target.Hull = 30;
            target.Breached[(int)OpenArc.Fore] = true;
            target.Burning = 1;
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
            Assert.AreEqual(30 - (4 + 2 + 2), target.Hull, "Shell Hoist +2 into the open side; Ledger +1 each for Breached and Burning");
        }

        [Test]
        public void FleetRelics()
        {
            var b = Duel(out var flag, out var target, "quorum_bell", 30000);
            b.Perks.Keys.Add("patient_hull");
            flag.MaxShields = 4;
            flag.Shields = 1;
            for (int i = 0; i < 4; i++)
                b.Add(new OpenShip { Name = "Friend " + i, Art = "asc_escort", Side = OpenSide.Player, MaxSpeed = 4, Radius = 500, Hull = 14, MaxHull = 14, Agility = 90 }, -4000 - i * 2000, 6000, 0, 0);
            b.Start();
            Assert.AreEqual(b.MaxCommand + 2, b.Command, "five ships: two past the third");
            b.EndTurn();
            Assert.GreaterOrEqual(flag.ShieldArcs.Min(), 3, "it held its fire: 2 shields back on every side");

            var lone = Duel(out var only, out _, "lone_star", 30000);
            lone.Start();
            Assert.AreEqual(only.MaxAP + 2, only.AP);
        }

        [Test]
        public void BrawlAndStatusRelics()
        {
            var b = Duel(out var flag, out var enemy, "grapnel_teeth", 3500);
            b.Perks.Keys.Add("contagion_logic");
            b.Perks.Keys.Add("bleed_valves");
            flag.Shields = flag.MaxShields = 0;
            flag.Armor = new[] { 0, 0, 0, 0 };
            enemy.Weapons.Add(new OpenWeapon { Name = "Gun", Fore = true, Sides = true, Aft = true, Range = 20000, Damage = 5 });
            var heir = b.Add(Sitter("Heir"), 5000, 1500, 180, 0);
            var vent = b.Grant(flag, OpenContent.VentPlasma());
            var gun = b.Grant(flag, new OpenCard { Art = "deck_guns", Name = "Gun", Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy, Weapon = new OpenWeapon { Name = "Gun", Fore = true, Sides = true, Range = 20000, Damage = 9 } });
            b.Start();
            flag.Heat = 4;
            Assert.IsNull(b.Use(flag.Id, vent, OpenChoice.None));
            Assert.AreEqual(29, enemy.Hull, "3 vented: 1 to an enemy within 3 spans");
            enemy.Hull = 5;
            enemy.Burning = 2;
            enemy.Marked = 0;
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(enemy.Id)));
            Assert.IsFalse(enemy.Alive);
            Assert.AreEqual(2, heir.Burning, "its fire passed on");
            heir.Weapons.Add(new OpenWeapon { Name = "Gun", Fore = true, Sides = true, Aft = true, Range = 20000, Damage = 5 });
            int hull = flag.Hull;
            b.EndTurn();
            Assert.AreEqual(hull - 4, flag.Hull, "an enemy within 4 spans: 1 armor");
        }

        [Test]
        public void MartyrsFuseAndMothersLantern()
        {
            var b = Duel(out var flag, out var near, "martyrs_fuse", 20000);
            var pyre = b.Add(new OpenShip { Name = "Pyre", Art = "asc_escort", Side = OpenSide.Player, MaxSpeed = 5, Radius = 500, Hull = 10, MaxHull = 10, Agility = 90 }, 12000, 0, 0, 0);
            near.Pos = new Vec(16300, 0);
            var boom = b.Grant(pyre, Arsenal.Detonate());
            b.Start();
            Assert.IsNull(b.Use(pyre.Id, boom, OpenChoice.At(pyre.Id)));
            Assert.AreEqual(22, near.Hull, "3.8 spans to its edge: inside 4");
            Assert.AreEqual(5, near.Burning);
        }

        [Test]
        public void MapRelics([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            Assert.GreaterOrEqual(c.Relics.Count(x => x.Perk != ""), 15, "the build relics are in this faction's pool");
            foreach (var relic in c.Relics.Where(x => x.Perk != "")) Assert.IsTrue(relic.FieldOnly && !relic.Trophy && relic.Text != "", relic.Id);

            var r = RunRules.NewRun(3, c);
            r.Field = true;
            Assert.IsFalse(RunRules.HasPerk(r, c, "spare_keel"));
            RunRules.GainRelic(r, c, "spare_keel");
            Assert.IsTrue(RunRules.HasPerk(r, c, "spare_keel"));
            if (r.Ships.Count < 2) return;
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            var res = new BattleResult { Outcome = Silence.Core.Battle.BattleOutcome.Victory, Turns = 3, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => s.Hull).ToArray() };
            res.Hull[RunRules.EscortIndex] = 0;
            RunRules.FinishBattle(r, c, res);
            Assert.IsTrue(r.Ships[RunRules.EscortIndex].Alive, "the spare keel");
            Assert.GreaterOrEqual(r.Ships[RunRules.EscortIndex].Hull, 1);
            Assert.IsTrue(r.SpareKeelUsed);
        }
    }
}
