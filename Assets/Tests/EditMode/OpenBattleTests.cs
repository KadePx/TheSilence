using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;

namespace Silence.Tests
{
    /// <summary>The gridless prototype: arcs, range, sight, drift, turning and replay from a seed.</summary>
    public class OpenBattleTests
    {
        static OpenShip Target(int hull = 20, int shields = 0) => new OpenShip
        {
            Name = "Target", Side = OpenSide.Enemy, Radius = 500, Hull = hull, MaxHull = hull, Shields = shields, MaxShields = shields,
            Armor = new[] { 3, 1, 0, 1 }, MaxSpeed = 2, Agility = 45,
        };

        static OpenBattle Duel(out OpenShip flag, out OpenShip target, int tx, int ty, int theading = 180)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            target = b.Add(Target(), tx, ty, theading, 0);
            return b;
        }

        /// <summary>Give a ship an ability (it gets its actions when the battle starts).</summary>
        static OpenCard Give(OpenBattle b, OpenCard ability, OpenShip ship) => b.Grant(ship, ability);

        /// <summary>Put a fleet order straight into the hand.</summary>
        static OpenCard Order(OpenBattle b, OpenCard card)
        {
            b.AddOrder(card);
            b.DrawPile.Remove(card);
            b.Hand.Add(card);
            return card;
        }

        [Test]
        public void SineTableIsSymmetric()
        {
            Assert.AreEqual(0, OpenMath.Sin(0));
            Assert.AreEqual(1000, OpenMath.Sin(90));
            Assert.AreEqual(-1000, OpenMath.Sin(270));
            Assert.AreEqual(500, OpenMath.Sin(150));
            Assert.AreEqual(-866, OpenMath.Cos(150));
            Assert.AreEqual(1000, OpenMath.Cos(360));
        }

        [Test]
        public void ArcsFollowTheHeading()
        {
            var at = new Vec(0, 0);
            Assert.AreEqual(OpenArc.Fore, OpenMath.ArcOf(at, 0, new Vec(3000, 500)));
            Assert.AreEqual(OpenArc.Aft, OpenMath.ArcOf(at, 0, new Vec(-3000, -500)));
            Assert.AreEqual(OpenArc.Starboard, OpenMath.ArcOf(at, 0, new Vec(0, 3000)), "Y grows toward the camera: the ship's right when heading 0");
            Assert.AreEqual(OpenArc.Port, OpenMath.ArcOf(at, 0, new Vec(0, -3000)));
            Assert.AreEqual(OpenArc.Fore, OpenMath.ArcOf(at, 90, new Vec(0, 3000)));
            Assert.AreEqual(OpenArc.Starboard, OpenMath.ArcOf(at, 90, new Vec(-3000, 0)));
            Assert.AreEqual(OpenArc.Starboard, OpenMath.ArcOf(at, 0, new Vec(3000, 2000)), "34 degrees off the bow is outside the fore arc");
            Assert.AreEqual(45, OpenMath.Bearing(at, new Vec(3000, 2500)), "bearings come in eight points");
        }

        [Test]
        public void GunsNeedArcRangeAndSight()
        {
            var b = Duel(out var flag, out var target, 0, 4000);
            var side = OpenContent.DeckGuns().Weapon;
            var fore = OpenContent.MassDriver().Weapon;
            Assert.AreEqual(Shot.Clear, b.Check(flag, side, target));
            Assert.AreEqual(Shot.OutOfArc, b.Check(flag, fore, target));
            target.Pos = new Vec(0, 14600);
            Assert.AreEqual(Shot.OutOfRange, b.Check(flag, side, target), "range is measured to the edge of the base: 14600 - 500 is over 14000");
            target.Pos = new Vec(0, 8000);
            Assert.AreEqual(Shot.Clear, b.Check(flag, side, target));
            b.Rocks.Add(new OpenRock { Name = "Wreck", Pos = new Vec(300, 2500), Radius = 600 });
            Assert.AreEqual(Shot.Blocked, b.Check(flag, side, target));
            target.Pos = new Vec(3000, 3000);
            Assert.AreEqual(Shot.Clear, b.Check(flag, side, target), "a step to the side clears the wreck");
        }

        [Test]
        public void ARefusedAbilityChangesNothing()
        {
            var b = Duel(out var flag, out var target, 6500, 0);
            b.Start();
            var guns = Give(b, OpenContent.DeckGuns(), flag);
            Assert.AreEqual("Not in arc.", b.Use(flag.Id, guns, OpenChoice.At(target.Id)));
            Assert.AreEqual(flag.MaxAP, flag.AP, "no actions spent");
            Assert.AreEqual(0, flag.Heat);
            Assert.AreEqual(0, guns.Wait);
        }

        [Test]
        public void ShieldsThenTheArmorOfTheArcHit()
        {
            var b = Duel(out var flag, out var target, 4000, 0, theading: 180);
            b.Start();
            target.Shields = 2;
            var driver = Give(b, OpenContent.MassDriver(), flag);
            Assert.IsNull(b.Use(flag.Id, driver, OpenChoice.At(target.Id)));
            Assert.AreEqual(17, target.Hull, "8 - 2 shields - 3 fore armor");
            var e = b.Log.Last(x => x.Kind == OpenEventKind.Fired);
            Assert.AreEqual(OpenArc.Fore, e.Arc);
            Assert.AreEqual(2, e.Absorbed);
            Assert.AreEqual(3, e.Armored);

            target.Heading = 0; // now the same shot comes in from astern
            flag.Heat = 0;
            flag.AP = flag.MaxAP;
            var again = Give(b, OpenContent.MassDriver(), flag);
            Assert.IsNull(b.Use(flag.Id, again, OpenChoice.At(target.Id)));
            Assert.AreEqual(11, target.Hull, "the aft arc kept its own 2 shields, and has no armor: 6 go through");
            Assert.AreEqual(2, b.Log.Last(x => x.Kind == OpenEventKind.Fired).Absorbed);
        }

        /// <summary>Kade's turn 12: two friends touching, each in the way of every course the other could take.</summary>
        [Test]
        public void ShipsOfOneNameAreNumbered()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var first = b.Add(OpenContent.Escort("Blade escort"), 0, 0, 0, 0);
            Assert.AreEqual("Blade escort", first.Name, "alone, a ship keeps its name");
            var second = b.Add(OpenContent.Escort("Blade escort"), 3000, 0, 0, 0);
            var third = b.Add(OpenContent.Escort("Blade escort"), 6000, 0, 0, 0);
            var other = b.Add(OpenContent.Cruiser(), 9000, 0, 0, 0);
            Assert.AreEqual("Blade escort 1", first.Name);
            Assert.AreEqual("Blade escort 2", second.Name);
            Assert.AreEqual("Blade escort 3", third.Name);
            Assert.AreEqual("Verdict cruiser", other.Name);
        }

        // ------------------------------------------------------------ moving your ships: a ring, click to move, then face

        [Test]
        public void AShipMovesNowToAPointInItsRingAndFacesTheWayItWent()
        {
            var b = Duel(out var flag, out _, 0, -9000);
            b.Start();
            Assert.AreEqual(6000, flag.MoveLeft, "a span for each point of speed (6)");
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(3000, 3000)));
            Assert.AreEqual(new Vec(3000, 3000), flag.Pos, "it moves at once");
            Assert.AreEqual(6000 - 4242, flag.MoveLeft);
            Assert.AreEqual(45, flag.Heading, "facing the way it went");
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Moved && e.ShipId == flag.Id));
        }

        [Test]
        public void ItMovesNoFurtherThanItsRingButMayMoveAgainWithWhatIsLeft()
        {
            var b = Duel(out var flag, out _, 0, -9000);
            b.Start();
            StringAssert.Contains("can move 6", b.MoveTo(flag.Id, new Vec(7000, 0)));
            Assert.AreEqual(new Vec(0, 0), flag.Pos, "a refused move changes nothing");
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(4000, 0)));
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(6000, 0)), "2 spans left");
            StringAssert.Contains("as far as it can", b.MoveTo(flag.Id, new Vec(6500, 0)));
        }

        [Test]
        public void WrecksEnemiesAndTheEdgeBarTheWayAndFriendsArePassedButNotLandedOn()
        {
            var b = Duel(out var flag, out _, 0, 4000);
            var friend = b.Add(OpenContent.Flagship(), -3000, 0, 0, 0);
            b.Rocks.Add(new OpenRock { Name = "Wreck", Pos = new Vec(3000, 0), Radius = 800 });
            b.Start();
            StringAssert.Contains("Wreckage", b.MoveTo(flag.Id, new Vec(5000, 0)));
            StringAssert.Contains("enemy", b.MoveTo(flag.Id, new Vec(0, 6000)));
            StringAssert.Contains("your ships", b.MoveTo(flag.Id, new Vec(-3000, 0)), "it may not end on a friend");
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(-6000, 0)), "but passes one by");
            flag.Pos = new Vec(b.HalfWidth - 2000, 0);
            flag.MoveLeft = 6000;
            StringAssert.Contains("off the field", b.MoveTo(flag.Id, new Vec(b.HalfWidth + 500, 0)));
        }

        [Test]
        public void ItTurnsWithinItsAgilityOfTheWayItWentAndItsGunsBearAtOnce()
        {
            var b = Duel(out var flag, out var target, 0, 9000);
            b.Start(); // agility 90
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(3000, 0)));
            Assert.AreEqual(OpenArc.Starboard, OpenMath.ArcOf(flag.Pos, flag.FacingNow, target.Pos));
            Assert.IsNull(b.Face(flag.Id, 90));
            Assert.AreEqual(OpenArc.Fore, OpenMath.ArcOf(flag.Pos, flag.FacingNow, target.Pos), "the enemy is on its bow this turn");
            StringAssert.Contains("can turn 90", b.Face(flag.Id, 135));
            Assert.IsNull(b.Face(flag.Id, 270), "90 the other way");
            Assert.IsNull(b.Face(flag.Id, 0), "and back, free");
        }

        [Test]
        public void HardAboutAndComeAboutTurnFurtherOnceATurn()
        {
            var b = Duel(out var flag, out _, 0, -9000);
            var hard = Give(b, OpenContent.HardAbout(), flag);
            var come = Give(b, OpenContent.ComeAbout(), flag);
            flag.MaxAP = 3;
            b.Start();
            Assert.IsNotNull(b.Face(flag.Id, 135));
            Assert.IsNull(b.Use(flag.Id, come, OpenChoice.None));
            Assert.IsNull(b.Face(flag.Id, 135), "Come About: 45 more");
            Assert.IsNotNull(b.Use(flag.Id, come, OpenChoice.None), "once a turn");
            Assert.IsNull(b.Use(flag.Id, hard, OpenChoice.None));
            Assert.IsNull(b.Face(flag.Id, 180), "and Hard About: any way");
            b.EndTurn();
            Assert.AreEqual(0, flag.FaceBonus, "the extra turn lasts the one turn");
        }

        [Test]
        public void BurnGrowsTheRingBeforeOrAfterMoving()
        {
            var b = Duel(out var flag, out _, 0, -9000);
            b.Start();
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(6000, 0)));
            Assert.AreEqual(0, flag.MoveLeft);
            var burn = Give(b, OpenContent.Burn(), flag);
            Assert.IsNull(b.Use(flag.Id, burn, OpenChoice.None));
            Assert.AreEqual(2000, flag.MoveLeft);
            Assert.AreEqual(1, flag.Heat);
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(8000, 0)));
        }

        [Test]
        public void NothingOfYoursDriftsAndTheRingComesBackEachTurn()
        {
            var b = Duel(out var flag, out var target, 0, -20000);
            b.Start();
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(2000, 0)));
            b.EndTurn();
            Assert.AreEqual(new Vec(2000, 0), flag.Pos, "it stays where you left it");
            Assert.AreEqual(6000, flag.MoveLeft);
            StringAssert.Contains("Not your ship", b.MoveTo(target.Id, new Vec(0, -18000)));
            StringAssert.Contains("Not your ship", b.Face(target.Id, 90));
        }

        [Test]
        public void TheFieldIsTheSameForASeedAndKeepsLanesOpen()
        {
            var a = OpenContent.BreakersYard(5);
            var again = OpenContent.BreakersYard(5);
            var other = OpenContent.BreakersYard(6);
            CollectionAssert.AreEqual(a.Rocks.Select(r => r.Pos).ToList(), again.Rocks.Select(r => r.Pos).ToList());
            CollectionAssert.AreNotEqual(a.Rocks.Select(r => r.Pos).ToList(), other.Rocks.Select(r => r.Pos).ToList());
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var b = OpenContent.BreakersYard(seed);
                int lane = OpenContent.LaneFor(b);
                Assert.GreaterOrEqual(b.Rocks.Count, 6, $"seed {seed}: too open, nothing to hide behind");
                b.Start();
                foreach (var s in b.Ships)
                {
                    b.DriftEnd(s, out var stop);
                    Assert.AreEqual(Stop.None, stop, $"seed {seed}: {s.Name} starts on a course into something");
                }
                foreach (var r in b.Rocks)
                {
                    Assert.LessOrEqual(System.Math.Abs(r.Pos.X) + r.Radius, b.HalfWidth);
                    Assert.LessOrEqual(System.Math.Abs(r.Pos.Y) + r.Radius, b.HalfHeight);
                    Assert.GreaterOrEqual(b.HalfWidth - System.Math.Abs(r.Pos.X) - r.Radius, lane, $"seed {seed}: no lane at the side edge");
                    Assert.GreaterOrEqual(b.HalfHeight - System.Math.Abs(r.Pos.Y) - r.Radius, lane, $"seed {seed}: no lane at the top or bottom");
                    foreach (var s in b.Ships)
                        Assert.GreaterOrEqual(OpenMath.Dist(r.Pos, s.Pos), r.Radius + s.Radius + OpenContent.StartClearance, $"seed {seed}: rock on a start");
                    foreach (var o in b.Rocks)
                        if (o != r) Assert.GreaterOrEqual(OpenMath.Dist(r.Pos, o.Pos), r.Radius + o.Radius + lane, $"seed {seed}: no lane");
                    Assert.GreaterOrEqual(lane, 2 * b.Ships.Max(x => x.Radius) + 2 * OpenMath.Span, "a lane fits the biggest ship with two spans to turn in");
                }
            }
        }

        [Test]
        public void HeatALittlePastTheCapIsAllowedAndCostsNothing()
        {
            var b = Duel(out var flag, out var target, 0, 4000);
            b.Start();
            flag.Heat = 5;
            var guns = Give(b, OpenContent.DeckGuns(), flag);
            Assert.IsNull(b.Use(flag.Id, guns, OpenChoice.At(target.Id)), "a ship may run hot");
            Assert.AreEqual(6, flag.Heat);
            Assert.Less(flag.Heat - flag.HeatCap, OpenBattle.StrainMargin, "the test needs the ship over the cap but short of a strain");
            Assert.Greater(flag.Heat, flag.HeatCap);
            b.EndTurn();
            Assert.IsFalse(b.Log.Any(e => e.Kind == OpenEventKind.Overheat), "short of a strain, nothing happens");
            Assert.AreEqual(System.Math.Max(0, 6 - flag.Vent), flag.Heat, "and the heat stays, to drain as usual");
        }

        [Test]
        public void EnemyFiresFromWhereItSatThenMoves()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var escort = b.Add(OpenContent.Escort("Blade escort"), 3500, 0, 180, 1);
            b.Start();
            flag.Shields = 0;
            b.EndTurn();
            Assert.AreEqual(28, flag.Hull, "4 dmg - 2 fore armor");
            var first = b.Log.First(e => e.ShipId == escort.Id && e.Kind != OpenEventKind.TurnStarted);
            Assert.AreEqual(OpenEventKind.Fired, first.Kind, "it fires before it moves or turns");
            Assert.AreEqual(new Vec(3500, 0), first.From, "from where it sat");
            Assert.AreEqual(0, escort.Speed, "nothing drifts: it moves to a spot or holds");
        }

        static OpenShip SittingTarget(OpenBattle b, int x, int y)
        {
            var t = b.Add(Target(20), x, y, 180, 0);
            t.MaxSpeed = 0;
            t.Armor = new[] { 0, 0, 0, 0 };
            return t;
        }

        [Test]
        public void MissilesFlyOverTurnsAndHitFromAnyArc()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var t = SittingTarget(b, 15000, 0);
            b.Start();
            var salvo = Give(b, OpenContent.MissileSalvo(), flag);
            Assert.AreEqual(Shot.Clear, b.Check(flag, salvo.Weapon, t));
            Assert.IsNull(b.Use(flag.Id, salvo, OpenChoice.At(t.Id)));
            Assert.AreEqual(1, b.Missiles.Count);
            Assert.AreEqual(20, t.Hull, "launched, not yet arrived");
            b.EndTurn();
            Assert.AreEqual(new Vec(10000, 0), b.Missiles[0].Pos, "10 spans a turn");
            Assert.AreEqual(20, t.Hull);
            b.EndTurn();
            Assert.AreEqual(15, t.Hull, "5 dmg on arrival");
            Assert.AreEqual(0, b.Missiles.Count);
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Fired && e.Missile));
        }

        [Test]
        public void MissilesNeedNoArcButWrecksStopThem()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var behind = SittingTarget(b, -12000, 0);
            b.Rocks.Add(new OpenRock { Name = "Wreck", Pos = new Vec(-6000, 0), Radius = 900 });
            b.Start();
            var salvo = Give(b, OpenContent.MissileSalvo(), flag);
            Assert.AreEqual(Shot.OutOfArc, b.Check(flag, OpenContent.MassDriver().Weapon, behind), "guns cannot bear astern");
            Assert.AreEqual(Shot.Clear, b.Check(flag, salvo.Weapon, behind), "missiles can, and need no line of sight to launch");
            Assert.IsNull(b.Use(flag.Id, salvo, OpenChoice.At(behind.Id)));
            b.EndTurn();
            Assert.AreEqual(0, b.Missiles.Count, "lost on the wreck");
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.MissileLost));
            Assert.AreEqual(20, behind.Hull);
        }

        [Test]
        public void EnemyCruisersLaunchOnAReload()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var cruiser = b.Add(OpenContent.Cruiser(), 16000, 0, 180, 0);
            b.Start();
            b.EndTurn();
            Assert.AreEqual(1, b.Log.Count(e => e.Kind == OpenEventKind.Launched && e.ShipId == cruiser.Id), "out of gun range, so it launches");
            b.EndTurn();
            Assert.AreEqual(1, b.Log.Count(e => e.Kind == OpenEventKind.Launched && e.ShipId == cruiser.Id), "then reloads");
        }

        [Test]
        public void EnemyBehindAWreckCannotFire()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var escort = b.Add(OpenContent.Escort("Blade escort"), 3900, 0, 180, 0);
            b.Rocks.Add(new OpenRock { Name = "Wreck", Pos = new Vec(2000, 100), Radius = 500 });
            b.Start();
            Assert.IsFalse(OpenAi.Fire(b, escort));
            Assert.AreEqual(30, flag.Hull);
        }

        [Test]
        public void ADestroyedShipTakesItsCardsWithIt()
        {
            var b = OpenContent.BreakersYard(3);
            b.Start();
            var outrider = b.Ships.First(s => s.Name == "Open Hand");
            var cruiser = b.Ships.First(s => s.Name == "Verdict cruiser");
            outrider.Hull = 1;
            outrider.Shields = 0;
            b.Hit(cruiser, cruiser.Weapons[0], outrider);
            Assert.IsFalse(outrider.Alive);
            Assert.IsFalse(b.DrawPile.Concat(b.Hand).Concat(b.Discard).Any(c => c.SourceId == outrider.Id));
            Assert.AreEqual(OpenOutcome.Ongoing, b.Outcome);
        }

        [Test]
        public void TheSameSeedReplaysTheSameBattle()
        {
            string Run(ulong seed)
            {
                var b = OpenContent.BreakersYard(seed);
                b.Start();
                for (int i = 0; i < 60 && b.Outcome == OpenOutcome.Ongoing; i++) OpenBot.PlayTurn(b);
                return b.Outcome + " " + b.Turn + " " + string.Join(";", b.Log.Select(e => $"{e.Kind},{e.ShipId},{e.TargetId},{e.Amount},{e.To}"));
            }
            Assert.AreEqual(Run(11), Run(11));
            Assert.AreNotEqual(Run(11), Run(12));
        }

        [Test]
        public void BotBattlesEndAndNoBasesEverOverlap()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var b = OpenContent.BreakersYard(seed);
                b.Start();
                for (int i = 0; i < 80 && b.Outcome == OpenOutcome.Ongoing; i++)
                {
                    OpenBot.PlayTurn(b);
                    var live = b.Ships.Where(s => s.Alive).ToList();
                    foreach (var s in live)
                    {
                        foreach (var o in live)
                            if (o != s) Assert.GreaterOrEqual(OpenMath.Dist(s.Pos, o.Pos), s.Radius + o.Radius, $"seed {seed}: {s.Name} overlaps {o.Name}");
                        foreach (var r in b.Rocks)
                            Assert.GreaterOrEqual(OpenMath.Dist(s.Pos, r.Pos), s.Radius + r.Radius, $"seed {seed}: {s.Name} inside {r.Name}");
                    }
                }
                Assert.AreNotEqual(OpenOutcome.Ongoing, b.Outcome, $"seed {seed} did not finish in 80 turns");
            }
        }
    
        [Test]
        public void AbilitiesSpendActionsAndSomeMustRest()
        {
            var b = Duel(out var flag, out var target, 4000, 0);
            var driver = Give(b, OpenContent.MassDriver(), flag);
            var guns = Give(b, OpenContent.DeckGuns(), flag);
            var salvo = Give(b, OpenContent.MissileSalvo(), flag);
            b.Start();
            Assert.AreEqual(2, flag.AP);
            Assert.IsNull(b.Use(flag.Id, driver, OpenChoice.At(target.Id)));
            Assert.AreEqual(0, flag.AP);
            StringAssert.Contains("needs 1 actions, has 0", b.Use(flag.Id, guns, OpenChoice.At(target.Id)));
            b.EndTurn();
            Assert.AreEqual(2, flag.AP, "actions come back each turn");
            Assert.IsNull(b.Use(flag.Id, salvo, OpenChoice.At(target.Id)));
            b.EndTurn();
            StringAssert.Contains("ready in 1 turn", b.Use(flag.Id, salvo, OpenChoice.At(target.Id)), "Rests a turn");
            b.EndTurn();
            Assert.IsNull(b.Use(flag.Id, salvo, OpenChoice.At(target.Id)));
        }

        [Test]
        public void GuardFiresAtAnEnemyThatMovesIntoItsArc()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            Give(b, OpenContent.DeckGuns(), flag);
            var guard = Give(b, OpenContent.Guard(), flag);
            var escort = b.Add(OpenContent.Escort("Blade escort"), 12000, 12000, 180, 0);
            b.Start();
            Assert.IsNull(b.Use(flag.Id, guard, OpenChoice.None));
            Assert.AreEqual(0, flag.AP, "Guard takes the actions left");
            b.CheckGuards(escort);
            Assert.AreEqual(escort.MaxHull, escort.Hull, "out of reach: nothing happens and the guard holds");
            Assert.IsTrue(flag.Guarding);
            escort.Pos = new Vec(0, 4000); // it has moved onto the starboard beam, in range
            b.CheckGuards(escort);
            Assert.Less(escort.Hull, escort.MaxHull);
            Assert.IsFalse(flag.Guarding, "a guard fires once");
        }

        [Test]
        public void GuardShootsDownASalvoAimedAtTheShip()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var guard = Give(b, OpenContent.Guard(), flag);
            var cruiser = b.Add(OpenContent.Cruiser(), 16000, 0, 180, 0);
            cruiser.MaxSpeed = 0;
            cruiser.Weapons.RemoveAll(w => !w.Missile); // only its missiles: its lance would reach from here
            b.Start();
            b.EndTurn(); // the cruiser launches; the salvo flies its first leg
            Assert.AreEqual(1, b.Missiles.Count);
            Assert.IsNull(b.Use(flag.Id, guard, OpenChoice.None));
            b.EndTurn();
            Assert.AreEqual(30, flag.Hull);
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.MissileLost && e.Text.StartsWith("shot down")));
        }

        [Test]
        public void FleetOrdersMarkArmorAndRally()
        {
            var b = Duel(out var flag, out var target, 4000, 0, theading: 180);
            var driver = Give(b, OpenContent.MassDriver(), flag);
            b.Start();
            Assert.AreEqual(3, b.Command);
            var mark = Order(b, OpenContent.ConcentrateFire());
            Assert.IsNull(b.Play(mark.Id, OpenChoice.At(target.Id)));
            Assert.IsNull(b.Use(flag.Id, driver, OpenChoice.At(target.Id)));
            Assert.AreEqual(14, target.Hull, "8 + 1 marked - 3 fore armor");
            Assert.AreEqual(3, target.Marked, "one of the four marks used");
            var rally = Order(b, OpenContent.Rally());
            Assert.IsNull(b.Play(rally.Id, OpenChoice.At(flag.Id)));
            Assert.AreEqual(1, flag.AP, "+1 action after spending both");
            var hold = Order(b, OpenContent.HoldTheLine());
            Assert.AreEqual("Not enough command.", b.Play(hold.Id, OpenChoice.None), "1 left, it costs 2");
            b.EndTurn();
            hold = Order(b, OpenContent.HoldTheLine());
            Assert.IsNull(b.Play(hold.Id, OpenChoice.None));
            Assert.AreEqual(2, flag.BraceArmor);
            Assert.AreEqual(-1, b.MarkedId, "the mark lasted one round");
        }

        [Test]
        public void TheEnemyFleetMovesTogetherThenComesRoundToFace()
        {
            var b = OpenContent.BreakersYard(4);
            b.Start();
            int n = b.Log.Count;
            b.EndTurn();
            var enemy = b.Log.Skip(n).Where(e => e.ShipId >= 0 && e.ShipId < b.Ships.Count && b.Ships[e.ShipId].Side == OpenSide.Enemy).ToList();
            int lastMove = enemy.FindLastIndex(e => e.Kind == OpenEventKind.Moved);
            int firstTurn = enemy.FindIndex(e => e.Kind == OpenEventKind.Turned);
            Assert.GreaterOrEqual(lastMove, 0, "the fleet closes");
            if (firstTurn >= 0) Assert.Greater(firstTurn, lastMove, "every ship has moved before any turns");
            Assert.IsFalse(enemy.Any(e => e.Kind == OpenEventKind.Collision), "no enemy plans a collision");
        }

        [Test]
        public void AnEnemyDeclaresWhereItWillMoveAndGoesThereWhateverYouDo()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var escort = b.Add(OpenContent.Escort("Blade escort"), 30000, 0, 180, 0);
            b.Start();
            Assert.IsTrue(escort.IntentMoves, "out of reach, it means to close");
            var spot = escort.IntentPos;
            Assert.LessOrEqual(OpenMath.Dist(escort.Pos, spot), OpenBattle.MoveRange(escort), "inside its ring, as your moves are");
            Assert.Less(OpenMath.Dist(spot, flag.Pos), 30000, "toward you");
            flag.Pos = new Vec(0, 15000); // you move away after it has declared
            b.EndTurn();
            Assert.AreEqual(spot, escort.Pos, "it goes where it said it would");
            Assert.AreEqual(0, escort.Speed, "and does not drift on");
        }

        [Test]
        public void AnEnemyBarredFromItsSpotPicksAnotherAndNeverRamsAnything()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var escort = b.Add(OpenContent.Escort("Blade escort"), 30000, 0, 180, 0);
            b.Start();
            var spot = escort.IntentPos;
            b.Rocks.Add(new OpenRock { Name = "Wreck", Pos = spot, Radius = 900 }); // wreckage drifts onto the spot
            b.EndTurn();
            Assert.AreNotEqual(spot, escort.Pos);
            Assert.AreNotEqual(new Vec(30000, 0), escort.Pos, "it still moves, round the wreck");
            Assert.AreEqual(escort.MaxHull, escort.Hull);
            Assert.IsFalse(b.Log.Any(e => e.Kind == OpenEventKind.Collision));
        }

        [Test]
        public void AnEnemyTurnsNoFurtherThanItsAgilityFromTheWayItWent()
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var b = OpenContent.BreakersYard(seed);
                b.Start();
                for (int turn = 0; turn < 4 && b.Outcome == OpenOutcome.Ongoing; turn++)
                {
                    var before = b.Ships.Select(s => (s.Pos, s.Heading)).ToList();
                    int count = b.Ships.Count;
                    b.EndTurn();
                    for (int i = 0; i < count; i++)
                    {
                        var s = b.Ships[i];
                        if (!s.Alive || s.Side != OpenSide.Enemy || s.IsCraft) continue;
                        Assert.LessOrEqual(OpenMath.Dist(before[i].Pos, s.Pos), OpenBattle.MoveRange(s) + 1, $"{s.Name} stays in its ring");
                        int from = s.Pos == before[i].Pos ? before[i].Heading : OpenMath.Bearing(before[i].Pos, s.Pos);
                        Assert.LessOrEqual(System.Math.Abs(OpenMath.Diff(from, s.Heading)), OpenBattle.FaceLimit(s), $"{s.Name} turns within its agility");
                    }
                }
            }
        }

        [Test]
        public void AnEngineHitShrinksAnEnemysRing()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var escort = b.Add(OpenContent.Escort("Blade escort"), 30000, 0, 180, 0);
            int ring = OpenBattle.MoveRange(escort);
            escort.MaxSpeed--;
            Assert.AreEqual(ring - OpenMath.Span, OpenBattle.MoveRange(escort));
        }
    }
}
