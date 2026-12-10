using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>Relics and modules that build on the field battle's statuses, bands and momentum (combat pass, step 5d).</summary>
    public class OpenPerkTests
    {
        static OpenShip Sitter(int hull = 30, int shields = 0) => new OpenShip
        {
            Name = "Sitter", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 500, Hull = hull, MaxHull = hull,
            Shields = shields, MaxShields = shields, Armor = new[] { 0, 0, 0, 0 }, Agility = 0,
        };

        /// <summary>The flagship at the origin facing east and a sitting enemy dead ahead; bands, focus and momentum off unless the test turns them on.</summary>
        static OpenBattle Duel(out OpenShip flag, out OpenShip target, int distance = 8000, int shields = 0)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            flag.MaxAP = 6;
            target = b.Add(Sitter(30, shields), distance, 0, 180, 0);
            return b;
        }

        static OpenWeapon Weapon(int damage, OpenDamage type = OpenDamage.Kinetic, int stacks = 0, int range = 12000)
            => new OpenWeapon { Name = "Test gun", Fore = true, Sides = true, Range = range, Damage = damage, Type = type, Stacks = stacks };

        [Test]
        public void YourPlasmaAndIonLeaveMoreAndTheirsDoNot()
        {
            var b = Duel(out var flag, out var target);
            b.Perks.PlasmaStacks = 1;
            b.Perks.IonStacks = 1;
            b.Start();
            b.Hit(flag, Weapon(3, OpenDamage.Plasma, 2), target);
            Assert.AreEqual(3, target.Burning, "2 and 1 more");
            for (int i = 0; i < 4; i++) target.ShieldArcs[i] = 4; // ion takes hold only where it strips a shield
            b.Hit(flag, Weapon(3, OpenDamage.Ion, 2), target);
            Assert.AreEqual(3, target.Ionised, "2 and 1 more");
            b.Hit(target, Weapon(12, OpenDamage.Plasma, 2), flag);
            Assert.AreEqual(2, flag.Burning, "the enemy's fire is as it was");
            for (int i = 0; i < 4; i++) flag.ShieldArcs[i] = 4;
            b.Hit(target, Weapon(3, OpenDamage.Ion, 2), flag);
            Assert.AreEqual(2, flag.Ionised);
        }

        [Test]
        public void HitsOnABurningOrIonisedShipDoMore()
        {
            var b = Duel(out var flag, out var target);
            b.Perks.BurningBonus = 1;
            b.Perks.IonisedBonus = 2;
            var gun = Weapon(4);
            Assert.AreEqual(4, b.Resolve(flag.Pos, flag, 4, target, "guns", false, gun).Hull);
            target.Burning = 2;
            Assert.AreEqual(5, b.Resolve(flag.Pos, flag, 4, target, "guns", false, gun).Hull, "burning: 1 more");
            target.Ionised = 1;
            Assert.AreEqual(7, b.Resolve(flag.Pos, flag, 4, target, "guns", false, gun).Hull, "and ionised: 2 more");
            target.Burning = 0;
            target.Ionised = 0;
            int plain = b.Resolve(target.Pos, target, 12, flag, "guns", true, gun).Hull;
            flag.Burning = 2;
            flag.Ionised = 2;
            Assert.AreEqual(plain, b.Resolve(target.Pos, target, 12, flag, "guns", true, gun).Hull, "nothing for the enemy");
        }

        [Test]
        public void FocusFireAndPointBlankCanBeSharpened()
        {
            var b = Duel(out var flag, out var target, 3500);
            b.RangeBands = true;
            b.FocusFire = true;
            b.Perks.PointBlank = 1;
            b.Perks.Focus = 1;
            var gun = Weapon(5);
            Assert.AreEqual(8, b.Resolve(flag.Pos, flag, 5, target, "guns", false, gun).Hull, "5, point blank 2, and 1 more");
            target.HitsTaken = 1;
            var hit = b.Resolve(flag.Pos, flag, 5, target, "guns", false, gun);
            Assert.AreEqual(10, hit.Hull, "and focus fire 1, and 1 more");
            Assert.AreEqual(2, hit.Focus, "the event carries the whole focus bonus");
        }

        [Test]
        public void TheLongGlassSparesLancesOnly()
        {
            var b = Duel(out var flag, out var target, 11500);
            b.RangeBands = true;
            b.Perks.LanceNoLong = true;
            Assert.AreEqual(5, b.Resolve(flag.Pos, flag, 5, target, "lance", false, Weapon(5, OpenDamage.Lance)).Hull, "a lance loses nothing at long range");
            Assert.AreEqual(4, b.Resolve(flag.Pos, flag, 5, target, "guns", false, Weapon(5)).Hull, "a gun still does");
            Assert.AreEqual(4, b.Resolve(target.Pos, target, 5, flag, "lance", true, Weapon(5, OpenDamage.Lance)).Hull, "and so does an enemy lance");
        }

        [Test]
        public void ASteadyShipOfYoursReachesFurtherStill()
        {
            var b = Duel(out var flag, out var target);
            b.Momentum = true;
            b.Perks.SteadyReach = OpenMath.Span;
            b.Start();
            Assert.AreEqual(2 * OpenMath.Span, b.Steady(flag));
            Assert.AreEqual(OpenMath.Span, b.Steady(target), "the enemy's steady guns are as they were");
        }

        [Test]
        public void EvadingCanTurnMoreAside()
        {
            int Lost(int perk)
            {
                var b = Duel(out var flag, out var target, 30000);
                b.Momentum = true;
                b.Perks.Evading = perk;
                target.Weapons.Add(new OpenWeapon { Name = "Gun", Fore = true, Range = 60000, Damage = 12 });
                b.Start();
                Assert.IsNull(b.MoveTo(flag.Id, new Vec(OpenBattle.MoveRange(flag), 0)));
                int before = flag.Hull;
                b.EndTurn();
                return before - flag.Hull;
            }
            int plain = Lost(0);
            Assert.Greater(plain, 1, "the gun gets through");
            Assert.AreEqual(plain - 1, Lost(1), "1 more armor while evading");
        }

        [Test]
        public void AshSealsMakeWhatIsSetOnYourShipsSmaller()
        {
            var b = Duel(out var flag, out var target);
            b.Perks.StatusWard = 1;
            b.Start();
            b.Hit(target, Weapon(12, OpenDamage.Plasma, 2), flag);
            Assert.AreEqual(1, flag.Burning);
            b.Hit(target, Weapon(3, OpenDamage.Ion, 1), flag);
            Assert.AreEqual(0, flag.Ionised, "one stack, less one: nothing takes hold");
            Assert.IsFalse(b.Log.Any(e => e.Kind == OpenEventKind.Boost && e.Text.StartsWith("IONISED")), "and nothing is called out");
            b.Hit(flag, Weapon(3, OpenDamage.Plasma, 2), target);
            Assert.AreEqual(2, target.Burning, "what you set on them is untouched");
        }

        [Test]
        public void YourIonCanMarkWhatItHits()
        {
            var b = Duel(out var flag, out var target);
            b.Perks.IonMarks = 1;
            b.Start();
            b.Hit(flag, Weapon(3, OpenDamage.Ion, 1), target);
            Assert.AreEqual(target.Id, b.MarkedId);
            Assert.AreEqual(30, target.Hull);
            b.Hit(flag, Weapon(4), target);
            Assert.AreEqual(25, target.Hull, "4 and the mark's 1");
            b.EndTurn();
            Assert.AreEqual(-1, b.MarkedId, "until your next turn");
        }

        [Test]
        public void ABurningWreckSetsFireToItsNeighbours()
        {
            var b = Duel(out var flag, out var target);
            var near = b.Add(Sitter(), 8000, 3000, 180, 0);
            var far = b.Add(Sitter(), 8000, 14000, 180, 0);
            b.Perks.BurnSpread = 2;
            b.Start();
            target.Hull = 3;
            target.Burning = 1;
            b.Hit(flag, Weapon(5), target);
            Assert.IsFalse(target.Alive);
            Assert.AreEqual(2, near.Burning, "inside 3 spans of the wreck");
            Assert.AreEqual(0, far.Burning);
        }

        [Test]
        public void AShipThatBurnsToDeathSpreadsItsFireToo()
        {
            var b = Duel(out var flag, out var target);
            var near = b.Add(Sitter(), 8000, 3000, 180, 0);
            b.Perks.BurnSpread = 2;
            b.Start();
            target.Hull = 1;
            target.Burning = 1;
            b.EndTurn();
            Assert.IsFalse(target.Alive);
            Assert.Greater(near.Burning + near.MaxHull - near.Hull, 0, "the neighbour caught it");
        }

        [Test]
        public void AnEnemyWithNoFireOnItSpreadsNothing()
        {
            var b = Duel(out var flag, out var target);
            var near = b.Add(Sitter(), 8000, 3000, 180, 0);
            b.Perks.BurnSpread = 2;
            b.Start();
            target.Hull = 3;
            b.Hit(flag, Weapon(5), target);
            Assert.IsFalse(target.Alive);
            Assert.AreEqual(0, near.Burning);
        }

        // ------------------------------------------------------------ the run

        static RunState AtFirstBattle(RunContent c, bool field = true)
        {
            var r = RunRules.NewRun(5, c);
            r.Field = field;
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            return r;
        }

        [Test]
        public void ARelicsNumbersReachTheBattle([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var r = AtFirstBattle(c);
            Assert.AreEqual(0, FieldBattle.Build(r, c).Perks.PlasmaStacks);
            foreach (string id in new[] { "slow_fuse", "grounding_rods", "ember_sights", "dead_circuit", "gunnery_tables", "boarding_sights", "long_glass", "gyro_cradle", "ghost_wake", "ash_seals", "spotting_arc", "pyre_charge" })
                RunRules.GainRelic(r, c, id);
            var p = FieldBattle.Build(r, c).Perks;
            Assert.AreEqual(1, p.PlasmaStacks);
            Assert.AreEqual(1, p.IonStacks);
            Assert.AreEqual(1, p.BurningBonus);
            Assert.AreEqual(1, p.IonisedBonus);
            Assert.AreEqual(1, p.Focus);
            Assert.AreEqual(1, p.PointBlank);
            Assert.IsTrue(p.LanceNoLong);
            Assert.AreEqual(OpenMath.Span, p.SteadyReach, "a span, in plane units");
            Assert.AreEqual(1, p.Evading);
            Assert.AreEqual(1, p.StatusWard);
            Assert.AreEqual(1, p.IonMarks);
            Assert.AreEqual(2, p.BurnSpread);
        }

        [Test]
        public void OnlyAFieldRunIsOfferedWhatOnlyWorksOnTheField([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            Assert.AreEqual(15, c.Relics.Count(x => x.FieldOnly && x.Perk == ""), "the older field relics; the build relics (with a Perk) are counted in BuildRelicTests");
            Assert.IsFalse(c.Relics.Any(x => x.FieldOnly && x.Trophy));
            Assert.AreEqual(5, c.Modules.Count(m => m.FieldOnly));
            var hex = AtFirstBattle(c, false);
            Assert.IsFalse(RunRules.RelicPool(hex, c).Any(x => x.FieldOnly), "on the hex board they would do nothing");
            var field = AtFirstBattle(c);
            Assert.AreEqual(15, RunRules.RelicPool(field, c).Count(x => x.FieldOnly && x.Perk == ""));
            RunRules.GainRelic(field, c, "slow_fuse");
            Assert.IsFalse(RunRules.RelicPool(field, c).Any(x => x.Id == "slow_fuse"), "never one already held");
        }

        [Test]
        public void TheNewModulesFitASlotAndTheirCardsWorkOnTheField([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            foreach (var m in c.Modules.Where(m => m.FieldOnly))
            {
                CollectionAssert.Contains(c.Config.Slots, m.Slot, m.Id);
                foreach (string card in m.Cards) Assert.IsTrue(FieldBattle.Works(card), card);
                Assert.IsTrue(m.Cards.Select(x => FieldBattle.Version(PaperCards.Get(x))).Any(v => v.Weapon != null && (v.Weapon.Type == OpenDamage.Plasma || v.Weapon.Type == OpenDamage.Ion || v.Weapon.Missile || v.Weapon.Mine)), m.Id + " brings plasma, ion or ordnance");
            }
        }

        [TestCase("ion_lance", OpenDamage.Ion)]
        [TestCase("storm_coil", OpenDamage.Ion)]
        [TestCase("ion_cannon", OpenDamage.Ion)]
        [TestCase("plasma_battery", OpenDamage.Plasma)]
        [TestCase("plasma_projector", OpenDamage.Plasma)]
        [TestCase("fire_salvo", OpenDamage.Plasma)]
        public void TheNewCardsAreIonOrPlasmaOnTheField(string card, OpenDamage type)
        {
            var v = FieldBattle.Version(PaperCards.Get(card));
            Assert.AreEqual(OpenKind.Fire, v.Kind);
            Assert.AreEqual(type, v.Weapon.Type);
            Assert.Greater(v.Weapon.Stacks, 0);
        }

        [Test]
        public void AFittedIonLanceIsTheFlagshipsAbility()
        {
            var c = ContentLoader.Load();
            var r = AtFirstBattle(c);
            var ion = Fleet.Add(r, c, "ion_lance", 0);
            Assert.IsNull(Fleet.Mount(r, c, ion.Id, 0, 1));
            var flag = FieldBattle.Build(r, c).Ships.First(s => s.Flagship);
            var lance = flag.Abilities.Single(a => a.Name == "Ion Lance");
            Assert.AreEqual(OpenDamage.Ion, lance.Weapon.Type);
        }
    }
}
