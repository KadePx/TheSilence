using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The newer weapon families on the field: rail, arc, graviton, thermal, and the guns that came with them.</summary>
    public class ArsenalTests
    {
        static OpenShip Sitter(string name = "Sitter", int hull = 30, int shields = 0, int armor = 0) => new OpenShip
        {
            Name = name, Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 500, Hull = hull, MaxHull = hull,
            Shields = shields, MaxShields = shields, Armor = new[] { armor, armor, armor, armor }, Agility = 0,
        };

        static OpenBattle Duel(out OpenShip flag, out OpenShip target, int distance = 8000, int shields = 0, int armor = 0)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            flag.MaxAP = 6;
            flag.HeatCap = 30;
            target = b.Add(Sitter("Sitter", 30, shields, armor), distance, 0, 180, 0);
            return b;
        }

        [Test]
        public void ARailShotGoesOnThroughToTheShipBehindForHalf()
        {
            var b = Duel(out var flag, out var front);
            var behind = b.Add(Sitter("Behind"), 12000, 0, 180, 0);
            var aside = b.Add(Sitter("Aside"), 9000, 6000, 180, 0);
            var far = b.Add(Sitter("Far"), 20000, 0, 180, 0);
            var rail = b.Grant(flag, Arsenal.RailGun());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, rail, OpenChoice.At(front.Id)));
            Assert.AreEqual(24, front.Hull, "6 to the target");
            Assert.AreEqual(27, behind.Hull, "half to the next in line within 6 spans");
            Assert.AreEqual(30, aside.Hull, "off the line");
            Assert.AreEqual(30, far.Hull, "too far behind, and only one ship is pierced");
        }

        [Test]
        public void TheSpinalRailBreachesASideWithNoShieldsUp()
        {
            var b = Duel(out var flag, out var bare, 8000, 0, 2);
            var shielded = b.Add(Sitter("Shielded", 30, 3, 2), 8000, 9000, 180, 0);
            var rail = b.Grant(flag, Arsenal.SpinalRail());
            rail.Weapon.Sides = true;
            b.Start();
            Assert.IsNull(b.Use(flag.Id, rail, OpenChoice.At(bare.Id)));
            Assert.IsTrue(bare.Breached.Any(x => x), "no shields on that side: its plating is opened");
            rail.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, rail, OpenChoice.At(shielded.Id)));
            Assert.IsFalse(shielded.Breached.Any(x => x) && shielded.Hull > 25, "a shielded side is not breached by the rule (a critical may still do it)");
        }

        [Test]
        public void AnArcJumpsToTheNearestOthersForOneLessEachTime()
        {
            var b = Duel(out var flag, out var first);
            var second = b.Add(Sitter("Second"), 8000, 3000, 180, 0);
            var third = b.Add(Sitter("Third"), 8000, 6000, 180, 0);
            var fourth = b.Add(Sitter("Fourth"), 8000, 9000, 180, 0);
            var lone = b.Add(Sitter("Lone"), -20000, 0, 180, 0);
            var arc = b.Grant(flag, Arsenal.StormLattice());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, arc, OpenChoice.At(first.Id)));
            Assert.AreEqual(26, first.Hull, "4");
            Assert.AreEqual(27, second.Hull, "3 on the first jump");
            Assert.AreEqual(28, third.Hull, "2 on the second");
            Assert.AreEqual(30, fourth.Hull, "two jumps and no more");
            Assert.AreEqual(30, lone.Hull);
            Assert.AreEqual(1, first.Ionised);
            Assert.AreEqual(1, third.Ionised, "the lattice ionises each ship it touches");
        }

        [Test]
        public void AGravitonLancePushesOrPullsAsChosen()
        {
            var b = Duel(out var flag, out var target);
            var lance = b.Grant(flag, Arsenal.GravitonLance());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, lance, OpenChoice.At(target.Id)));
            Assert.AreEqual(new Vec(11000, 0), target.Pos, "pushed 3 spans along the line of fire");
            Assert.AreEqual(28, target.Hull);
            lance.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, lance, new OpenChoice { TargetId = target.Id, Pull = true }));
            Assert.AreEqual(new Vec(8000, 0), target.Pos, "and pulled back");
        }

        [Test]
        public void ATractorBeamDoesNoDamageAndTethers()
        {
            var b = Duel(out var flag, out var target, 6000, 3);
            b.RangeBands = true;
            b.FocusFire = true;
            var beam = b.Grant(flag, Arsenal.TractorBeam());
            b.Start();
            target.Marked = 2;
            Assert.IsNull(b.Use(flag.Id, beam, OpenChoice.At(target.Id)));
            Assert.AreEqual(30, target.Hull);
            Assert.AreEqual(3, target.ShieldArcs[(int)OpenArc.Fore], "not even with a mark, point blank: it does no damage");
            Assert.AreEqual(2, target.Tethered);
            Assert.AreEqual(flag.Id, target.TetheredBy);
        }

        [Test]
        public void HeatMakesAnEnemyHoldFireAndVent()
        {
            var b = Duel(out var flag, out var target, 6000);
            target.Weapons.Add(new OpenWeapon { Name = "Gun", Fore = true, Sides = true, Aft = true, Range = 20000, Damage = 5 });
            var heat = b.Grant(flag, Arsenal.Calefactor());
            b.Start();
            Assert.AreEqual(5, target.HeatCap, "a sixth of 30 hull");
            Assert.IsNull(b.Use(flag.Id, heat, OpenChoice.At(target.Id)));
            Assert.AreEqual(3, target.Heat);
            Assert.AreEqual(30, target.Hull);
            Assert.IsFalse(OpenBattle.Overheated(target));
            int hull = flag.Hull, shields = flag.ShieldArcs.Sum();
            b.EndTurn();
            Assert.Less(flag.Hull + flag.ShieldArcs.Sum(), hull + shields + 1, "under its cap it fires as usual");
            Assert.AreEqual(2, target.Heat, "and sheds 1 a turn");
            heat.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, heat, OpenChoice.At(target.Id)));
            Assert.IsTrue(OpenBattle.Overheated(target), "5 of 5");
            hull = flag.Hull;
            int before = flag.ShieldArcs.Sum();
            b.EndTurn();
            Assert.AreEqual(hull, flag.Hull);
            Assert.GreaterOrEqual(flag.ShieldArcs.Sum(), before, "overheated: it held fire");
            Assert.AreEqual(0, target.Heat, "and vented the lot");
        }

        [Test]
        public void AnAutocannonHitsTwiceAndTheSecondGetsFocusFire()
        {
            var b = Duel(out var flag, out var target);
            b.FocusFire = true;
            var gun = b.Grant(flag, Arsenal.Autocannon());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
            Assert.AreEqual(30 - 2 - 3, target.Hull);
            Assert.AreEqual(2, b.Log.Count(e => e.Kind == OpenEventKind.Fired && e.TargetId == target.Id));
        }

        [Test]
        public void AFlechetteBatteryHitsEveryEnemyInArcAndRange()
        {
            var b = Duel(out var flag, out var ahead, 6000);
            var beside = b.Add(Sitter("Beside"), 0, 6000, 180, 0);
            var astern = b.Add(Sitter("Astern"), -6000, 0, 180, 0);
            var far = b.Add(Sitter("Far"), 12000, 3000, 180, 0);
            var gun = b.Grant(flag, Arsenal.FlechetteBattery());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(ahead.Id)));
            Assert.AreEqual(27, ahead.Hull);
            Assert.AreEqual(27, beside.Hull, "in a side arc and in range");
            Assert.AreEqual(30, astern.Hull, "no aft arc");
            Assert.AreEqual(30, far.Hull, "out of range");
        }

        [Test]
        public void ASiegeShellSetsFiresRoundItsTargetAndAnIonTorrentStripsEverySide()
        {
            var b = Duel(out var flag, out var target, 10000, 5);
            var near = b.Add(Sitter("Near"), 10000, 2000, 180, 0);
            var far = b.Add(Sitter("Far"), 10000, 9000, 180, 0);
            var siege = b.Grant(flag, Arsenal.PlasmaSiegeGun());
            var torrent = b.Grant(flag, Arsenal.IonTorrent());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, torrent, OpenChoice.At(target.Id)));
            Assert.AreEqual(new[] { 1, 1, 1, 1 }, target.ShieldArcs, "4 off the side it hit and 4 off every other");
            Assert.AreEqual(3, target.Ionised);
            Assert.IsNull(b.Use(flag.Id, siege, OpenChoice.At(target.Id)));
            Assert.AreEqual(2, target.Burning);
            Assert.AreEqual(2, near.Burning, "within 2 spans of the target");
            Assert.AreEqual(0, far.Burning);
        }

        [Test]
        public void AnUndertowTendrilOnlyPullsAndAFeverCloudHeats()
        {
            var b = Duel(out var flag, out var target, 9000);
            var tendril = b.Grant(flag, Arsenal.UndertowTendril());
            var fever = b.Grant(flag, Arsenal.FeverSpore());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, tendril, OpenChoice.At(target.Id)));
            Assert.AreEqual(new Vec(6000, 0), target.Pos);
            Assert.AreEqual(1, target.Snared);
            Assert.IsNull(b.Use(flag.Id, fever, OpenChoice.At(target.Id)));
            b.EndTurn();
            Assert.AreEqual(1, target.Heat, "a turn in the fever cloud");
        }

        [Test]
        public void EveryArsenalWeaponIsAnItemWithTextAndASize()
        {
            foreach (string id in Arsenal.Ids)
            {
                var def = PaperCards.Get(id);
                var a = FieldBattle.Ability(def);
                Assert.IsNotNull(a, id);
                if (Arsenal.SizeOf(id) == null) { Assert.IsFalse(Fleet.IsItem(id), id + " is a hull's own ability, not an item"); continue; }
                Assert.IsFalse(string.IsNullOrEmpty(a.Text), id);
                Assert.IsTrue(Fleet.IsItem(id), id + " is an item");
                Assert.Contains(Fleet.SizeOf(id), new[] { "S", "M", "L", "X" }, id);
                if (a.Weapon != null) Assert.AreEqual(a.Weapon.NoDamage, !RunRules.UpgradeFits(a, "damage"), id + ": no damage upgrade for a gun that does none");
            }
        }

        [Test]
        public void EveryFactionsRewardPoolOffersNewWeaponsItKnows()
        {
            foreach (string faction in new[] { ContentLoader.Ascendancy, "concord", "chorus" })
            {
                var c = ContentLoader.Load(faction);
                int n = 0;
                foreach (var reward in c.Rewards)
                {
                    Assert.DoesNotThrow(() => PaperCards.Get(reward.Card), faction + ": " + reward.Card);
                    if (Arsenal.SizeOf(reward.Card) != null) n++;
                }
                Assert.GreaterOrEqual(n, 3, faction + " has arsenal weapons to find");
            }
        }

        [Test]
        public void AHardEnemyFleetsFamilyGunWorksInTheAisHands()
        {
            foreach (string fleet in new[] { "ascendancy", "concord" })
                foreach (bool first in new[] { true, false })
                {
                    var b = new OpenBattle(3);
                    var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
                    flag.Shields = 0;
                    var escort = b.Add(new OpenShip { Name = "Escort", Art = "asc_escort", Side = OpenSide.Player, MaxSpeed = 4, Radius = 600, Hull = 14, MaxHull = 14, HeatCap = 4, Vent = 1, Agility = 90 }, -3000, 0, 0, 0);
                    var enemy = b.Add(Sitter("Gunner", 30), 7000, 0, 180, 0);
                    var w = FieldBattle.FamilyGun(fleet, first);
                    w.Sides = w.Aft = true;
                    enemy.Weapons.Add(w);
                    b.Start();
                    int hull = flag.Hull + escort.Hull, heat = flag.Heat;
                    var pos = flag.Pos;
                    b.EndTurn();
                    bool did = flag.Hull + escort.Hull < hull || flag.Heat > heat || flag.Pos != pos || b.Log.Any(e => e.Kind == OpenEventKind.Fired && e.ShipId == enemy.Id);
                    Assert.IsTrue(did, $"{fleet} {(first ? "first" : "second")}: {w.Name} fired");
                }
        }
    }
}
