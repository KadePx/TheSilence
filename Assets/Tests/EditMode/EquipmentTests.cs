using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The equipment systems: always-on gear for a system hardpoint.</summary>
    public class EquipmentTests
    {
        static OpenShip Gunner(int damage = 6, int range = 30000) => new OpenShip
        {
            Name = "Gunner", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 500, Hull = 30, MaxHull = 30, Agility = 0,
            Weapons = { new OpenWeapon { Name = "Gun", Fore = true, Sides = true, Aft = true, Range = range, Damage = damage } },
        };

        static OpenBattle Duel(out OpenShip flag, out OpenShip enemy, int distance = 8000, int damage = 6)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            flag.Shields = flag.MaxShields = 0;
            flag.Armor = new[] { 0, 0, 0, 0 };
            flag.MaxAP = 6;
            enemy = b.Add(Gunner(damage), distance, 0, 180, 0);
            return b;
        }

        static OpenCard Gun(OpenBattle b, OpenShip ship, int damage, int range)
            => b.Grant(ship, new OpenCard { Art = "deck_guns", Name = "Test gun", Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy, Weapon = new OpenWeapon { Name = "Test gun", Fore = true, Sides = true, Range = range, Damage = damage } });

        [Test]
        public void ReactiveArmorTakesThreeOffTheFirstHitOnASideEachTurn()
        {
            var b = Duel(out var flag, out var enemy);
            var second = b.Add(Gunner(), 9000, 1000, 180, 0);
            b.Grant(flag, Arsenal.ReactiveArmor());
            b.Start();
            b.EndTurn();
            Assert.AreEqual(30 - 3 - 6, flag.Hull, "the first hit on the fore side does 3 less, the second all 6");
            b.EndTurn();
            Assert.AreEqual(30 - 9 - 9, flag.Hull, "and it is ready again the next turn");
        }

        [Test]
        public void AblativePlatingIsLostFirstAndDoesNotGoHome()
        {
            var c = ContentLoader.Load(ContentLoader.Ascendancy);
            var r = RunRules.NewRun(1, c);
            r.Field = true;
            var b = Duel(out var flag, out var enemy);
            flag.Slot = RunRules.FlagshipIndex;
            flag.Hull = flag.MaxHull = r.Flagship.MaxHull;
            b.Grant(flag, Arsenal.AblativePlating());
            Assert.AreEqual(r.Flagship.MaxHull + 8, flag.Hull);
            b.Start();
            b.EndTurn();
            Assert.AreEqual(2, flag.Ablative, "6 came off the plating");
            enemy.Hull = 0;
            b.EndTurn();
            Assert.AreEqual(r.Flagship.MaxHull, FieldBattle.Result(b, r).Hull[RunRules.FlagshipIndex], "the ship itself was not touched, and the plating left over is not kept");
        }

        [Test]
        public void AfterburnersAreFreeOnceATurn()
        {
            var b = Duel(out var flag, out var enemy);
            var burn = b.Grant(flag, Arsenal.Afterburners());
            b.Start();
            int ap = flag.AP, left = flag.MoveLeft;
            Assert.IsNull(b.Use(flag.Id, burn, OpenChoice.None));
            Assert.AreEqual(ap, flag.AP);
            Assert.AreEqual(left + 3000, flag.MoveLeft);
            Assert.AreEqual(2, flag.Heat);
            Assert.IsNotNull(b.Use(flag.Id, burn, OpenChoice.None), "once a turn");
        }

        [Test]
        public void AHeatSinkVentsMoreAndShrugsOffOneThermalHit()
        {
            var b = Duel(out var flag, out var enemy);
            enemy.Weapons[0] = new OpenWeapon { Name = "Heat projector", Fore = true, Sides = true, Aft = true, Range = 30000, NoDamage = true, HeatDealt = 3 };
            b.Grant(flag, Arsenal.HeatSink());
            var vent = b.Grant(flag, OpenContent.VentPlasma());
            b.Start();
            b.EndTurn();
            Assert.AreEqual(0, flag.Heat, "the first thermal hit adds none");
            b.EndTurn();
            Assert.AreEqual(3 - flag.Vent, flag.Heat, "the second does");
            flag.Heat = 6;
            Assert.IsNull(b.Use(flag.Id, vent, OpenChoice.None));
            Assert.AreEqual(0, flag.Heat, "3 and 3 more");
        }

        [Test]
        public void AShieldCapacitorChargesTwoPastTheMaximum()
        {
            var b = Duel(out var flag, out var enemy, 8000, 0);
            enemy.Weapons.Clear();
            flag.MaxShields = 3;
            flag.Shields = 3;
            b.Grant(flag, Arsenal.ShieldCapacitor());
            b.Start();
            b.EndTurn();
            b.EndTurn();
            b.EndTurn();
            Assert.AreEqual(new[] { 5, 5, 5, 5 }, flag.ShieldArcs);
        }

        [Test]
        public void DamageControlSeesToOneThingATurnFireFirst()
        {
            var b = Duel(out var flag, out var enemy, 8000, 0);
            enemy.Weapons.Clear();
            flag.Armor = new[] { 2, 2, 2, 2 };
            b.Grant(flag, Arsenal.DamageControl());
            b.Start();
            flag.Burning = 3;
            flag.Breached[1] = true;
            flag.Corroded = 1;
            int hull = flag.Hull;
            b.EndTurn();
            Assert.AreEqual(0, flag.Burning);
            Assert.AreEqual(hull, flag.Hull, "the fire is out before it burns");
            Assert.IsTrue(flag.Breached[1]);
            b.EndTurn();
            Assert.IsFalse(flag.Breached[1]);
            b.EndTurn();
            Assert.AreEqual(0, flag.Corroded);
        }

        [Test]
        public void ATargetingComputerDropsTheLongPenaltyAndAddsAtPointBlank()
        {
            var b = Duel(out var flag, out var enemy, 11500);
            b.RangeBands = true;
            enemy.Weapons.Clear();
            var gun = Gun(b, flag, 5, 12000);
            b.Grant(flag, Arsenal.TargetingComputer());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(enemy.Id)));
            Assert.AreEqual(25, enemy.Hull, "long range, no penalty");
            enemy.Pos = new Vec(3500, 0);
            gun.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(enemy.Id)));
            Assert.AreEqual(25 - 5 - 2 - 1, enemy.Hull, "point blank: +2 and 1 more");
        }

        [Test]
        public void AJammerHidesAShipFromFarGunsAndColdRunningFromEverythingWhileCold()
        {
            var b = Duel(out var flag, out var enemy, 15000);
            var gun = enemy.Weapons[0];
            var rack = new OpenWeapon { Name = "Rack", Missile = true, Range = 34000, Damage = 4 };
            b.Start();
            Assert.AreEqual(Shot.Clear, b.Check(enemy, gun, flag));
            b.Grant(flag, Arsenal.Jammer());
            Assert.AreEqual(Shot.OutOfRange, b.Check(enemy, gun, flag), "more than 12 spans off");
            Assert.AreEqual(Shot.Clear, b.Check(enemy, rack, flag), "missiles still find it");
            enemy.Pos = new Vec(11000, 0);
            Assert.AreEqual(Shot.Clear, b.Check(enemy, gun, flag));

            flag.JammerRange = 0;
            enemy.Pos = new Vec(18000, 0);
            b.Grant(flag, Arsenal.ColdRunning());
            Assert.AreEqual(Shot.OutOfRange, b.Check(enemy, rack, flag), "cold, and more than 15 spans off");
            flag.Heat = 1;
            Assert.AreEqual(Shot.Clear, b.Check(enemy, rack, flag), "any heat gives it away");
        }

        [Test]
        public void ACommandRelayAddsCommandNearTheFlagship()
        {
            var b = Duel(out var flag, out var enemy, 20000, 0);
            enemy.Weapons.Clear();
            var escort = b.Add(new OpenShip { Name = "Escort", Art = "asc_escort", Side = OpenSide.Player, MaxSpeed = 4, Radius = 600, Hull = 14, MaxHull = 14, Agility = 90 }, -4000, 0, 0, 0);
            b.Grant(escort, Arsenal.CommandRelay());
            b.Start();
            Assert.AreEqual(b.MaxCommand + 1, b.Command);
            escort.Pos = new Vec(-12000, 0);
            b.EndTurn();
            Assert.AreEqual(b.MaxCommand, b.Command, "too far from the flagship");
        }

        [Test]
        public void AMagazineShortensLauncherRestsAndAHangarExtensionAddsCraftThatAreNotKept()
        {
            var c = ContentLoader.Load(ContentLoader.Ascendancy);
            var r = RunRules.NewRun(1, c);
            r.Darts = 4;
            var b = Duel(out var flag, out var enemy);
            b.Hangar = 4;
            var torp = b.Grant(flag, Arsenal.HeavyTorpedo());
            var gun = Gun(b, flag, 5, 12000);
            gun.Cooldown = 2;
            b.Grant(flag, Arsenal.Magazine());
            b.Grant(flag, Arsenal.HangarExtension());
            b.Start();
            Assert.AreEqual(1, torp.Cooldown, "2 less 1");
            Assert.AreEqual(2, gun.Cooldown, "guns are not launchers");
            Assert.AreEqual(6, b.Hangar);
            enemy.Hull = 0;
            b.EndTurn();
            Assert.AreEqual(4, FieldBattle.Result(b, r).Darts, "the extra two do not go home");
        }

        [Test]
        public void EverySystemGoesInASystemHardpointAndIsOfferedSomewhere()
        {
            string[] systems = { "point_defence", "reactive_armor", "ablative_plating", "afterburners", "heat_sink", "shield_capacitor", "damage_control", "targeting_computer", "jammer", "cold_running", "tractor_projector", "command_relay", "magazine", "hangar_extension" };
            var offered = new[] { ContentLoader.Ascendancy, "concord", "chorus" }.SelectMany(f => ContentLoader.Load(f).Rewards.Select(x => x.Card)).ToList();
            foreach (string id in systems)
            {
                Assert.AreEqual("X", Fleet.SizeOf(id), id);
                Assert.IsNotNull(FieldBattle.Ability(PaperCards.Get(id)), id);
                Assert.Contains(id, offered, id + " is in a reward pool");
            }
        }
    }
}
