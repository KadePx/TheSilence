using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;

namespace Silence.Tests
{
    /// <summary>The field battle's depth: statuses that stack, weapon types, range bands, focus fire and momentum.</summary>
    public class OpenDepthTests
    {
        static OpenShip Sitter(int hull = 30, int shields = 0, int armor = 0) => new OpenShip
        {
            Name = "Sitter", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 500, Hull = hull, MaxHull = hull,
            Shields = shields, MaxShields = shields, Armor = new[] { armor, armor, armor, armor }, Agility = 0,
        };

        /// <summary>The flagship at the origin facing east and a sitting enemy dead ahead; every extra rule off unless the test turns it on.</summary>
        static OpenBattle Duel(out OpenShip flag, out OpenShip target, int distance = 8000, int shields = 0, int armor = 0)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            flag.MaxAP = 6;
            target = b.Add(Sitter(30, shields, armor), distance, 0, 180, 0);
            return b;
        }

        static OpenCard Gun(OpenBattle b, OpenShip ship, int damage, int range, OpenDamage type = OpenDamage.Kinetic, int stacks = 0)
            => b.Grant(ship, new OpenCard
            {
                Art = "deck_guns", Name = "Test gun", Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy,
                Weapon = new OpenWeapon { Name = "Test gun", Fore = true, Sides = true, Range = range, Damage = damage, Type = type, Stacks = stacks },
            });

        [Test]
        public void PointBlankHitsHarderAndLongRangeSofter()
        {
            var b = Duel(out var flag, out var target, 3500);
            b.RangeBands = true;
            var gun = Gun(b, flag, 5, 12000);
            b.Start();
            Assert.AreEqual(1, OpenBattle.BandOf(gun.Weapon, flag.Pos, target), "3000 to its edge is inside a third of 12000");
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
            Assert.AreEqual(23, target.Hull, "5 + 2 point blank");
            target.Pos = new Vec(6500, 0);
            gun.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
            Assert.AreEqual(18, target.Hull, "between a third and two thirds: 5");
            target.Pos = new Vec(11500, 0);
            gun.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
            Assert.AreEqual(14, target.Hull, "past two thirds: 5 - 1");
            Assert.AreEqual(-1, b.Log.Last(e => e.Kind == OpenEventKind.Fired).Band, "the event says which band, for the view");
        }

        [Test]
        public void MissilesHaveNoRangeBands()
        {
            var b = Duel(out var flag, out var target, 3500);
            b.RangeBands = true;
            var missile = new OpenWeapon { Name = "Rack", Missile = true, Range = 30000, Damage = 5 };
            Assert.AreEqual(0, OpenBattle.BandOf(missile, flag.Pos, target));
            Assert.AreEqual(5, b.Resolve(flag.Pos, flag, 5, target, "other", false, missile).Hull);
        }

        [Test]
        public void EveryHitAfterTheFirstInATurnDoesOneMore()
        {
            var b = Duel(out var flag, out var target);
            b.FocusFire = true;
            var one = Gun(b, flag, 4, 12000);
            var two = Gun(b, flag, 4, 12000);
            var three = Gun(b, flag, 4, 12000);
            b.Start();
            Assert.IsNull(b.Use(flag.Id, one, OpenChoice.At(target.Id)));
            Assert.AreEqual(26, target.Hull, "the first hit: 4");
            Assert.IsNull(b.Use(flag.Id, two, OpenChoice.At(target.Id)));
            Assert.AreEqual(21, target.Hull, "the second: 4 + 1");
            Assert.IsNull(b.Use(flag.Id, three, OpenChoice.At(target.Id)));
            Assert.AreEqual(16, target.Hull, "the third: still + 1, it does not grow");
            Assert.AreEqual(1, b.Log.Last(e => e.Kind == OpenEventKind.Fired).Focus);
            b.EndTurn();
            Assert.AreEqual(0, target.HitsTaken, "a new turn starts afresh");
        }

        [Test]
        public void ALanceIgnoresArmorAndAGunDoesNot()
        {
            var b = Duel(out var flag, out var target, armor: 3);
            var gun = Gun(b, flag, 6, 12000);
            var lance = Gun(b, flag, 6, 12000, OpenDamage.Lance);
            b.Start();
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
            Assert.AreEqual(27, target.Hull, "6 - 3 armor");
            Assert.IsNull(b.Use(flag.Id, lance, OpenChoice.At(target.Id)));
            Assert.AreEqual(21, target.Hull, "the lance: all 6");
        }

        [Test]
        public void PlasmaPastTheShieldsSetsAFireThatBurnsDownATurnAtATime()
        {
            var b = Duel(out var flag, out var target);
            var plasma = Gun(b, flag, 3, 12000, OpenDamage.Plasma, 2);
            b.Start();
            Assert.IsNull(b.Use(flag.Id, plasma, OpenChoice.At(target.Id)));
            Assert.AreEqual(27, target.Hull);
            Assert.AreEqual(2, target.Burning);
            plasma.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, plasma, OpenChoice.At(target.Id)));
            Assert.AreEqual(4, target.Burning, "more plasma adds to the fire");
            Assert.AreEqual(24, target.Hull);
            b.EndTurn();
            Assert.AreEqual(20, target.Hull, "4 hull as its turn begins");
            Assert.AreEqual(3, target.Burning, "then it burns 1 lower");
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Burned && e.ShipId == target.Id && e.Amount == 4));
            b.EndTurn();
            Assert.AreEqual(17, target.Hull);
            Assert.AreEqual(2, target.Burning);
        }

        [Test]
        public void PlasmaStoppedByShieldsSetsNoFire()
        {
            var b = Duel(out var flag, out var target, shields: 5);
            var plasma = Gun(b, flag, 3, 12000, OpenDamage.Plasma, 2);
            b.Start();
            Assert.IsNull(b.Use(flag.Id, plasma, OpenChoice.At(target.Id)));
            Assert.AreEqual(0, target.Burning);
            Assert.AreEqual(30, target.Hull);
        }

        [Test]
        public void AFireBurnsThroughShieldsAndArmorAndCanKill()
        {
            var b = Duel(out var flag, out var target, shields: 4, armor: 3);
            b.Start();
            target.Burning = 5;
            target.Hull = 4;
            b.EndTurn();
            Assert.IsFalse(target.Alive, "4 hull left and a fire of 5");
            Assert.AreEqual(OpenOutcome.Victory, b.Outcome);
        }

        [Test]
        public void VentingAndRepairsPutAFireOutOnYourShips()
        {
            var b = Duel(out var flag, out var target);
            var vent = b.Grant(flag, OpenContent.VentPlasma());
            var patch = b.Grant(flag, OpenContent.PatchCrews());
            b.Start();
            flag.Burning = 3;
            Assert.IsNull(b.Use(flag.Id, vent, OpenChoice.None));
            Assert.AreEqual(0, flag.Burning);
            flag.Burning = 2;
            Assert.IsNull(b.Use(flag.Id, patch, OpenChoice.None));
            Assert.AreEqual(0, flag.Burning, "even at full hull the crews put it out");
            flag.Burning = 2;
            b.EndTurn();
            Assert.AreEqual(28, flag.Hull, "left alone it burns your ship as your turn begins");
            Assert.AreEqual(1, flag.Burning);
        }

        [Test]
        public void IonStripsShieldsDoesNoHullDamageAndStopsThemComingBack()
        {
            var b = Duel(out var flag, out var target, shields: 5);
            var ion = Gun(b, flag, 2, 12000, OpenDamage.Ion, 2);
            b.Start();
            int arc = (int)OpenMath.ArcOf(target.Pos, target.Heading, flag.Pos);
            Assert.IsNull(b.Use(flag.Id, ion, OpenChoice.At(target.Id)));
            Assert.AreEqual(30, target.Hull, "no hull damage");
            Assert.AreEqual(1, target.ShieldArcs[arc], "twice its damage off the shields: 5 - 4");
            Assert.AreEqual(2, target.Ionised);
            ion.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, ion, OpenChoice.At(target.Id)));
            Assert.AreEqual(0, target.ShieldArcs[arc]);
            Assert.AreEqual(30, target.Hull, "nor does what is left over reach the hull");
            Assert.AreEqual(4, target.Ionised);
            b.EndTurn();
            Assert.AreEqual(0, target.ShieldArcs[arc], "ionised: its shields do not come back");
            Assert.AreEqual(3, target.Ionised, "and the ion fades by 1 a turn");
            target.Ionised = 0;
            b.EndTurn();
            Assert.AreEqual(1, target.ShieldArcs[arc], "clear of it, they do");
        }

        [Test]
        public void AnIonisedEnemysGunsDoOneLess()
        {
            var b = Duel(out var flag, out var target);
            var gun = new OpenWeapon { Name = "Gun", Fore = true, Range = 12000, Damage = 6 };
            int before = b.Resolve(target.Pos, target, 6, flag, "guns", true, gun).Hull;
            target.Ionised = 2;
            Assert.AreEqual(before - 1, b.Resolve(target.Pos, target, 6, flag, "guns", true, gun).Hull);
        }

        [Test]
        public void AShipThatHasNotMovedReachesASpanFurther()
        {
            var b = Duel(out var flag, out var target, 13200);
            b.Momentum = true;
            var gun = Gun(b, flag, 5, 12000);
            b.Start();
            Assert.AreEqual(Shot.Clear, b.CheckNow(flag, gun.Weapon, target), "12700 to its edge: past 12000, inside 13000 while steady");
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(0, 1000)));
            target.Pos = new Vec(13200, 1000);
            Assert.AreEqual(Shot.OutOfRange, b.CheckNow(flag, gun.Weapon, target), "once it has moved, the gun is back to its own range");
        }

        [Test]
        public void AShipThatMovedItsWholeRingIsHarderToHitUntilItsNextTurn()
        {
            var b = Duel(out var flag, out var target, 30000);
            b.Momentum = true;
            b.Start();
            int ring = OpenBattle.MoveRange(flag);
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(ring, 0)));
            var gun = new OpenWeapon { Name = "Gun", Fore = true, Range = 60000, Damage = 9 };
            int hold = b.Resolve(target.Pos, target, 9, flag, "guns", true, gun).Hull;
            b.EndTurn();
            Assert.AreEqual(0, flag.Evading, "it lasts through the enemy's turn only");
            // the same again, looked at while the enemy has the turn
            var c = Duel(out var flag2, out var target2, 30000);
            c.Momentum = true;
            c.Start();
            Assert.IsNull(c.MoveTo(flag2.Id, new Vec(ring / 2, 0)));
            flag2.Evading = 0;
            int plain = c.Resolve(target2.Pos, target2, 9, flag2, "guns", true, gun).Hull;
            flag2.Evading = 1;
            Assert.AreEqual(plain - 1, c.Resolve(target2.Pos, target2, 9, flag2, "guns", true, gun).Hull, "+1 armor on every side");
            Assert.AreEqual(hold, plain, "before the turn ends there is no bonus yet");
        }

        [Test]
        public void AnEnemyThatMovesItsWholeRingIsEvadingAndOneThatHoldsIsSteady()
        {
            var b = new OpenBattle(1);
            b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var escort = b.Add(OpenContent.Escort("Blade escort"), 34000, 0, 180, 0);
            b.Start();
            b.EndTurn();
            Assert.AreEqual(OpenBattle.MoveRange(escort), escort.MovedThisTurn, "far out of reach, it closes by its whole ring");
            Assert.AreEqual(1, escort.Evading);
            Assert.AreEqual(0, b.Steady(escort));
            escort.MaxSpeed = 0;
            b.EndTurn();
            Assert.AreEqual(0, escort.Evading, "held still");
            Assert.AreEqual(OpenBattle.SteadyReach, b.Steady(escort));
        }

        [Test]
        public void TheForecastIsWhatTheHitDoes()
        {
            var b = Duel(out var flag, out var target, 3500, shields: 2, armor: 1);
            b.RangeBands = true;
            b.FocusFire = true;
            var gun = Gun(b, flag, 5, 12000);
            b.Start();
            var said = b.Resolve(flag.Pos, flag, 5, target, "guns", false, gun.Weapon);
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
            Assert.AreEqual(30 - said.Hull, target.Hull);
            Assert.AreEqual(4, said.Hull, "5 + 2 point blank - 2 shields - 1 armor");
        }

        [Test]
        public void AnIonisedShipOfYoursHasAnActionFewerButNeverNone()
        {
            var b = Duel(out var flag, out var target);
            b.Start();
            flag.MaxAP = 3;
            flag.Ionised = 2;
            b.EndTurn();
            Assert.AreEqual(2, flag.AP, "ionised as the turn began: 3 less 1");
            Assert.AreEqual(1, flag.Ionised);
            b.EndTurn();
            Assert.AreEqual(2, flag.AP, "still ionised as this turn began");
            Assert.AreEqual(0, flag.Ionised);
            b.EndTurn();
            Assert.AreEqual(3, flag.AP, "clear of it");
            flag.MaxAP = 1;
            flag.Ionised = 1;
            b.EndTurn();
            Assert.AreEqual(1, flag.AP, "never less than 1");
        }

        [Test]
        public void ACriticalHitBreachesTheArmorOnTheSideItCameThrough()
        {
            var b = Duel(out var flag, out var target, 8000, 0, 2);
            var gun = Gun(b, flag, 7, 12000);
            b.Start();
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
            Assert.AreEqual(25, target.Hull, "7 - 2 armor: 5 hull, a critical");
            Assert.IsTrue(target.Breached[(int)OpenArc.Fore]);
            Assert.IsFalse(target.Breached[(int)OpenArc.Aft], "only the side it came through");
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Boost && e.Text == "ARMOR BREACHED"));
            gun.Wait = 0;
            Assert.AreEqual(7, b.Resolve(flag.Pos, flag, 7, target, "guns", false, gun.Weapon).Hull, "the forecast knows the plating is open");
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
            Assert.AreEqual(18, target.Hull, "no armor on that side now");
        }

        [Test]
        public void AHitThatIsNotCriticalBreachesNothingAndBareSidesCannotBreach()
        {
            var b = Duel(out var flag, out var target, 8000, 0, 2);
            b.Start();
            b.Hit(flag, new OpenWeapon { Name = "Gun", Fore = true, Range = 12000, Damage = 6 }, target);
            Assert.IsFalse(target.Breached.Any(x => x), "4 hull is no critical");
            var bare = Duel(out var flag2, out var target2);
            bare.Start();
            bare.Hit(flag2, new OpenWeapon { Name = "Gun", Fore = true, Range = 12000, Damage = 9 }, target2);
            Assert.IsFalse(target2.Breached.Any(x => x), "there is no plating to open");
        }

        [Test]
        public void RepairsCloseABreach()
        {
            var b = Duel(out var flag, out var target);
            var patch = b.Grant(flag, OpenContent.PatchCrews());
            b.Start();
            flag.Breached[(int)OpenArc.Port] = true;
            Assert.IsNull(b.Use(flag.Id, patch, OpenChoice.None));
            Assert.IsFalse(flag.Breached.Any(x => x));
        }

        [Test]
        public void EveryOrderIsThereEachTurnAndRestsAfterUse()
        {
            var b = Duel(out var flag, out var target);
            var rally = b.AddOrder(OpenContent.Rally());
            var line = b.AddOrder(OpenContent.HoldTheLine());
            b.Start();
            b.Command = 5;
            Assert.IsNull(b.WhyNot(rally));
            Assert.IsNull(b.WhyNot(line));
            Assert.IsNull(b.Play(rally.Id, OpenChoice.At(flag.Id)));
            Assert.IsNull(b.Play(line.Id, OpenChoice.None));
            Assert.IsNotNull(b.Play(rally.Id, OpenChoice.At(flag.Id)), "once a turn");
            b.EndTurn();
            Assert.IsNotNull(b.WhyNot(rally), "Rally rests a turn");
            Assert.IsNotNull(b.WhyNot(line), "Hold the Line rests two");
            Assert.AreEqual(2, b.Orders.Count, "nothing is dealt or discarded");
            b.EndTurn();
            Assert.IsNull(b.WhyNot(rally), "Rally is back");
            Assert.IsNotNull(b.WhyNot(line));
            b.EndTurn();
            Assert.IsNull(b.WhyNot(line), "Hold the Line is back");
        }

        [Test]
        public void MarksStackAndEachHitUsesOne()
        {
            var b = Duel(out var flag, out var target);
            b.Start();
            var one = b.AddOrder(OpenContent.ConcentrateFire());
            var two = b.AddOrder(OpenContent.ConcentrateFire());
            b.Command = 3;
            Assert.IsNull(b.Play(one.Id, OpenChoice.At(target.Id)));
            Assert.IsNull(b.Play(two.Id, OpenChoice.At(target.Id)));
            Assert.AreEqual(8, target.Marked, "4 and 4");
            var gun = new OpenWeapon { Name = "Gun", Fore = true, Range = 12000, Damage = 3 };
            b.Hit(flag, gun, target);
            Assert.AreEqual(26, target.Hull, "3 and 1 more");
            Assert.AreEqual(7, target.Marked);
            b.EndTurn();
            Assert.AreEqual(7, target.Marked, "a mark stays until it is used");
            target.Marked = 1;
            b.Hit(flag, gun, target);
            b.Hit(flag, gun, target);
            Assert.AreEqual(19, target.Hull, "4 with the last mark, then 3");
        }

        [Test]
        public void FlakHitsEveryCraftInReachAndShootsDownEverySalvoThere()
        {
            var b = Duel(out var flag, out var target, 30000);
            var flak = b.Grant(flag, OpenContent.Flak());
            OpenShip Craft(int x, int y) => b.Add(new OpenShip { Name = "Dart", Side = OpenSide.Enemy, IsCraft = true, Hull = 2, MaxHull = 2, Radius = 500, MaxSpeed = 4, Move = 3000, Armor = new[] { 0, 0, 0, 0 } }, x, y, 180, 0);
            var near = Craft(4000, 0);
            var alsoNear = Craft(0, 5000);
            var far = Craft(12000, 0);
            b.Start();
            var rack = new OpenWeapon { Name = "Rack", Missile = true, Range = 40000, Damage = 5, Speed = 8000 };
            var salvo = b.Launch(target, rack, flag);
            salvo.Pos = new Vec(5000, 0);
            var mine = b.Launch(flag, rack, target);
            mine.Pos = new Vec(3000, 0);
            Assert.IsNull(b.Use(flag.Id, flak, OpenChoice.None));
            Assert.IsFalse(near.Alive);
            Assert.IsFalse(alsoNear.Alive);
            Assert.IsTrue(far.Alive, "12 spans is out of reach");
            Assert.IsFalse(salvo.Alive, "their salvo is shot down");
            Assert.IsTrue(mine.Alive, "yours is not");
            Assert.AreEqual(30, target.Hull, "a capital ship is no target for flak");
            Assert.AreEqual(1, flag.Heat);
        }

        [Test]
        public void OnlyHardFightsCarryASignatureWeapon()
        {
            Assert.IsNull(Silence.Core.Run.FieldBattle.Signature("ascendancy", 0, false));
            Assert.IsNull(Silence.Core.Run.FieldBattle.Signature("concord", 1, false));
            Assert.IsNull(Silence.Core.Run.FieldBattle.Signature("concord", 4, false), "a convoy is not an elite");
            var elite = Silence.Core.Run.FieldBattle.Signature("concord", 2, false);
            Assert.AreEqual(OpenDamage.Plasma, elite.Type, "the Concord's guns throw plasma");
            Assert.AreEqual(2, elite.Stacks);
            Assert.AreEqual(3, Silence.Core.Run.FieldBattle.Signature("concord", 3, false).Stacks, "a gate leaves one more than an elite");
            var gate = Silence.Core.Run.FieldBattle.Signature("ascendancy", 3, false);
            Assert.AreEqual(OpenDamage.Ion, gate.Type, "the Ascendancy's lances carry ion");
            Assert.AreEqual(2, gate.Stacks, "ion: 2 at a gate");
            Assert.AreEqual(1, Silence.Core.Run.FieldBattle.Signature("ascendancy", 2, false).Stacks, "and 1 at an elite");
            Assert.AreEqual(2, Silence.Core.Run.FieldBattle.Signature("ascendancy", 1, true).Stacks, "a nemesis as a gate, whatever the node");
        }

        [Test]
        public void TheEnemyOpensWithIonOnFreshShieldsThenTurnsToItsGuns()
        {
            var b = new OpenBattle(1) { Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var foe = b.Add(Sitter(), 8000, 0, 180, 0);
            foe.Weapons.Add(new OpenWeapon { Name = "Guns", Fore = true, Range = 12000, Damage = 4 });
            foe.Weapons.Add(new OpenWeapon { Name = "Ion lance", Fore = true, Range = 12000, Damage = 3, Type = OpenDamage.Ion, Stacks = 2 });
            b.Start();
            StringAssert.StartsWith("Ion lance", foe.IntentText, "4 damage would all go into 4 shields: the ion is worth more");
            b.EndTurn();
            Assert.AreEqual(27, flag.Hull, "every gun that bears fires: the ion strips the shield, then the guns get through");
            Assert.AreEqual(1, flag.Ionised, "2, less 1 as your turn began");
            Assert.AreEqual(0, flag.ShieldArcs[(int)OpenArc.Fore], "and no shields came back");
            StringAssert.StartsWith("Guns", foe.IntentText, "shields down and already ionised: now the guns");
        }

        [Test]
        public void AnEnemyPicketShootsDownOneSalvoATurnAndHitsYourCraft()
        {
            var b = Duel(out var flag, out var target, 30000);
            target.FlakReach = 5000;
            target.FlakDamage = 2;
            var dart = b.Add(new OpenShip { Name = "Dart", Side = OpenSide.Player, IsCraft = true, Hull = 3, MaxHull = 3, Radius = 500, MaxSpeed = 4, Move = 3000, Armor = new[] { 0, 0, 0, 0 } }, 26000, 0, 0, 0);
            var far = b.Add(new OpenShip { Name = "Dart", Side = OpenSide.Player, IsCraft = true, Hull = 3, MaxHull = 3, Radius = 500, MaxSpeed = 4, Move = 3000, Armor = new[] { 0, 0, 0, 0 } }, 10000, 9000, 0, 0);
            b.Start();
            var rack = new OpenWeapon { Name = "Rack", Missile = true, Range = 40000, Damage = 5, Speed = 8000 };
            var near = b.Launch(flag, rack, target);
            near.Pos = new Vec(27000, 0);
            var second = b.Launch(flag, rack, target);
            second.Pos = new Vec(26000, 0);
            b.PicketFlak(target);
            Assert.IsFalse(near.Alive, "the nearest salvo is shot down");
            Assert.IsTrue(second.Alive, "one a turn");
            Assert.AreEqual(1, dart.Hull, "2 flak damage to a craft in reach");
            Assert.AreEqual(3, far.Hull);
            Assert.AreEqual(flag.MaxHull, flag.Hull, "a capital ship is no target for flak");
        }

        [Test]
        public void ASpotterMarksTheShipItDeclaresAndThenWaitsTwoTurns()
        {
            var b = Duel(out var flag, out var target, 8000);
            target.Weapons.Add(new OpenWeapon { Name = "Guns", Fore = true, Sides = true, Range = 20000, Damage = 4 });
            target.Spotter = 2;
            flag.Shields = flag.MaxShields = 0;
            flag.Armor = new[] { 0, 0, 0, 0 };
            b.Start();
            Assert.AreEqual(flag.Id, target.IntentTargetId);
            Assert.AreEqual(2, flag.Marked, "marked as the enemy declares");
            int hull = flag.Hull;
            b.EndTurn();
            Assert.AreEqual(hull - 5, flag.Hull, "4 and 1 for the mark");
            Assert.AreEqual(1, flag.Marked, "one mark used, and no new one for two turns");
            b.EndTurn();
            Assert.AreEqual(0, flag.Marked);
            b.EndTurn();
            Assert.AreEqual(2, flag.Marked, "the third turn after, it spots again");
        }

        [Test]
        public void OnlyHardFightsBringASpotterAndAPicket()
        {
            var c = Silence.Data.ContentLoader.Load();
            var r = Silence.Core.Run.RunRules.NewRun(3, c);
            r.Field = true;
            Assert.IsNull(Silence.Core.Run.RunRules.Travel(r, c, Silence.Core.Run.RunRules.Choices(r)[0].Id));
            var plain = Silence.Core.Run.FieldBattle.Build(r, c);
            Assert.IsFalse(plain.Ships.Any(s => s.Spotter > 0 || s.FlakReach > 0), "an ordinary fight has neither");
        }

        [Test]
        public void GuardCannotRefireAGunThatFiredThisTurn()
        {
            var b = Duel(out var flag, out var target);
            var gun = Gun(b, flag, 5, 12000);
            var guard = b.Grant(flag, OpenContent.Guard());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
            Assert.AreEqual(25, target.Hull);
            Assert.IsNull(b.Use(flag.Id, guard, OpenChoice.None));
            b.CheckGuards(target);
            Assert.AreEqual(25, target.Hull, "its only gun has fired this turn: no second shot");
            Assert.IsTrue(flag.Guarding, "and the guard holds");
        }

        [Test]
        public void GuardUsesAnUnfiredGun()
        {
            var b = Duel(out var flag, out var target);
            var big = Gun(b, flag, 8, 12000);
            var small = Gun(b, flag, 3, 12000);
            var guard = b.Grant(flag, OpenContent.Guard());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, big, OpenChoice.At(target.Id)));
            Assert.IsNull(b.Use(flag.Id, guard, OpenChoice.None));
            b.CheckGuards(target);
            Assert.AreEqual(19, target.Hull, "8, then the guard's 3 from the gun that had not fired");
            Assert.IsFalse(flag.Guarding);
            Assert.AreEqual(1, small.Wait, "that gun has now fired this turn");
            b.EndTurn();
            Assert.AreEqual(0, small.Wait, "and is ready again next turn");
        }

        [Test]
        public void IonOnABareArcLeavesNoIonised()
        {
            var b = Duel(out var flag, out var target);
            var ion = Gun(b, flag, 3, 12000, OpenDamage.Ion, 2);
            b.Start();
            Assert.IsNull(b.Use(flag.Id, ion, OpenChoice.At(target.Id)));
            Assert.AreEqual(0, target.Ionised, "no shield stripped: nothing takes hold");
            Assert.IsFalse(b.Log.Any(e => e.Kind == OpenEventKind.Boost && e.Text.StartsWith("IONISED")));
        }

        [Test]
        public void IonOnAShieldedArcIonises()
        {
            var b = Duel(out var flag, out var target, shields: 1);
            var ion = Gun(b, flag, 3, 12000, OpenDamage.Ion, 2);
            b.Start();
            Assert.IsNull(b.Use(flag.Id, ion, OpenChoice.At(target.Id)));
            Assert.AreEqual(2, target.Ionised, "one shield stripped is enough");
        }

        [Test]
        public void TheEnemyDoesNotWasteIonOnABareArc()
        {
            var b = new OpenBattle(1) { Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var foe = b.Add(Sitter(), 8000, 0, 180, 0);
            foe.Weapons.Add(new OpenWeapon { Name = "Guns", Fore = true, Range = 12000, Damage = 4 });
            foe.Weapons.Add(new OpenWeapon { Name = "Ion lance", Fore = true, Range = 12000, Damage = 3, Type = OpenDamage.Ion, Stacks = 2 });
            flag.Shields = flag.MaxShields = 0;
            b.Start();
            StringAssert.StartsWith("Guns", foe.IntentText, "no shields to strip: the ion would do nothing");
        }

        [Test]
        public void AHushedEnemyLosesItsEvadingAndIsNotSteady()
        {
            var b = Duel(out var flag, out var target, 30000);
            b.Momentum = true;
            b.Start();
            target.Evading = 1;
            target.Hushed = 1;
            b.EndTurn();
            Assert.AreEqual(0, target.Hushed);
            Assert.AreEqual(0, target.Evading, "held still by the song, it is not evading");
            Assert.AreEqual(0, b.Steady(target), "nor steadied: the song gives its guns no reach");
        }

        [Test]
        public void ASnaredEnemyDoesNotEvadeOnHalfARing()
        {
            var b = Duel(out var flag, out var target, 30000);
            b.Momentum = true;
            target.MaxSpeed = 4;
            b.Start();
            target.Snared = 1;
            int half = OpenBattle.MoveRange(target);
            Assert.AreEqual(2 * OpenMath.Span, half);
            b.EnemyMove(target, new Vec(target.Pos.X, target.Pos.Y + half));
            Assert.AreEqual(0, target.Evading, "half its ring is not a whole one");
            target.Snared = 0;
            b.EnemyMove(target, new Vec(target.Pos.X, target.Pos.Y + OpenBattle.FullRing(target)));
            Assert.AreEqual(1, target.Evading, "its whole ring is");
        }

        [Test]
        public void ABoardedEscortNeitherFiresNorMoves()
        {
            var b = Duel(out var flag, out var target, 9000);
            target.MaxSpeed = 4;
            target.Agility = 90;
            target.Weapons.Add(new OpenWeapon { Name = "Guns", Fore = true, Sides = true, Aft = true, Range = 30000, Damage = 20 });
            target.StunnedThroughTurn = 1;
            b.Start();
            var at = target.Pos;
            b.EndTurn();
            Assert.AreEqual(30, flag.Hull, "it does not fire");
            Assert.AreEqual(at, target.Pos, "nor move");
            b.EndTurn();
            Assert.Less(flag.Hull, 30, "once the boarding party is done, it fights again");
        }
    }
}
