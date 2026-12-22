using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>R7: the Log's sentences, the killer on a wreck, the debrief of a lost fight and where a run was lost.</summary>
    public class LogAndDebriefTests
    {
        static OpenWeapon Gun(string name, int damage) => new OpenWeapon { Name = name, Fore = true, Sides = true, Aft = true, Range = 30000, Damage = damage };

        static OpenShip Gunner(string name = "Gunner")
        {
            var e = new OpenShip
            {
                Name = name, Side = OpenSide.Enemy, Radius = 500, Hull = 60, MaxHull = 60,
                Armor = new[] { 1, 1, 0, 1 }, MaxSpeed = 4, Agility = 45,
            };
            e.Weapons.Add(new OpenWeapon { Name = "Lance", Fore = true, Range = 12000, Damage = 6 });
            return e;
        }

        // the flagship at the origin facing east; the foe 7 spans east facing it (so a hit on the foe lands on its bow)
        static OpenBattle Setup(out OpenShip flag, out OpenShip foe, bool focus = false)
        {
            var b = new OpenBattle(3) { RangeBands = false, FocusFire = focus, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            foe = b.Add(Gunner(), 7000, 0, 180, 0);
            b.Start();
            return b;
        }

        static OpenEvent Last(OpenBattle b, OpenEventKind kind) => b.Log.Last(e => e.Kind == kind);

        [Test]
        public void PreviewAndRefusalAreFreeAndABurstPaysOnce()
        {
            var b = Setup(out var flag, out var foe);
            var gun = Gun("Burst", 2);
            gun.Shots = 3;
            var card = b.Grant(flag, new OpenCard { Kind = OpenKind.Fire, Weapon = gun, Name = gun.Name,
                Target = OpenTarget.Enemy, Cost = 1, ExpendCost = 3, ExpendBonus = 1 });
            b.Ordinals = 2;
            int start = b.Log.Count;
            b.PreviewShot(flag, card, foe, true);
            Assert.IsNotNull(b.Use(flag.Id, card, OpenChoice.At(foe.Id, true)));
            Assert.AreEqual(start, b.Log.Count);
            Assert.AreEqual(2, b.Ordinals);
            b.Ordinals = 24;
            Assert.IsNull(b.Use(flag.Id, card, OpenChoice.At(foe.Id, true)));
            Assert.AreEqual(3, b.Log.Count(e => e.Kind == OpenEventKind.Fired));
            var paid = b.Log.Single(e => e.Kind == OpenEventKind.CrewPaid);
            Assert.AreEqual(flag.Id, paid.ShipId);
            Assert.AreEqual(3, paid.ExpendCrew);
            Assert.AreEqual(0, paid.RequiredCrew);
            Assert.AreEqual(21, paid.RemainingCrew);
            Assert.AreEqual(3, b.OrdinalsExpended);
            Assert.AreEqual(3, OpenFightReport.Of(b).Paid);
            Assert.AreEqual(1, OpenNarration.Lines(b).Count(l => l.Text.Contains("spent 3 Ordinals")));
        }

        [Test]
        public void MandatoryCostIsPaidAtLaunchEvenWhenImpactComesLater()
        {
            var b = Setup(out var flag, out var foe);
            b.Ordinals = 9;
            var card = b.Grant(flag, OpenContent.MissileSalvo());
            card.CrewCost = 2;
            foe.Hull = 1;
            foe.Armor = new int[4];
            Assert.IsNull(b.Use(flag.Id, card, OpenChoice.At(foe.Id)));
            var cost = Last(b, OpenEventKind.CrewPaid);
            Assert.AreEqual(2, cost.RequiredCrew);
            Assert.AreEqual(0, cost.ExpendCrew);
            Assert.AreEqual(7, cost.RemainingCrew);
            Assert.IsTrue(foe.Alive);
            b.EndTurn();
            Assert.AreEqual(1, b.Log.Count(e => e.Kind == OpenEventKind.CrewPaid));
            Assert.AreEqual(2, b.OrdinalsExpended);
            var report = OpenFightReport.Of(b);
            Assert.AreEqual(2, report.Paid);
            Assert.AreEqual(flag.Id, report.FinisherId);
            Assert.AreEqual(card.Weapon.Name, report.Weapon);
        }

        [Test]
        public void ARealBreachIsSaidOnceAndALethalHitIsNotACritical()
        {
            var b = Setup(out var flag, out var foe);
            b.Hit(flag, Gun("Pike", 6), foe);
            Assert.AreEqual(1, OpenNarration.Lines(b).Count(l => l.Text.Contains("breached")));
            var crit = Last(b, OpenEventKind.Critical);
            Assert.AreEqual(OpenEffect.Breach, crit.Effect);
            Assert.AreEqual("bow breached", OpenFightReport.EffectText(crit));
            StringAssert.Contains("bow breached", OpenFightReport.Of(b).Moment);
            b.Hit(flag, Gun("Pike", 7), foe);
            Assert.AreEqual("Lance disabled", OpenFightReport.EffectText(Last(b, OpenEventKind.Critical)));
            b.Hit(flag, Gun("Pike", 60), foe);
            Assert.AreEqual(2, OpenFightReport.Of(b).Crits);
        }

        [Test]
        public void AMinorCraftCanFinishTheFightWithoutWinningTopDamage()
        {
            var b = Setup(out var flag, out var foe);
            var dart = b.Add(Gunner("Ordinal Dart"), 1000, 0, 0, 0);
            dart.Side = OpenSide.Player;
            dart.IsCraft = true;
            foe.Hull = 16;
            b.Hit(flag, Gun("Lance", 15), foe);
            b.Hit(dart, Gun("Needle", 2), foe);
            b.EndTurn();
            var r = OpenFightReport.Of(b);
            Assert.AreEqual(1, r.Fleet);
            Assert.AreEqual(1, r.Kills);
            Assert.AreEqual(dart.Id, r.FinisherId);
            Assert.AreEqual(foe.Id, r.VictimId);
            Assert.AreEqual("Needle", r.Weapon);
            Assert.AreEqual(flag.Name, r.TopShip);
            Assert.AreEqual(14, r.TopDamage);
            Assert.AreEqual("Ordinal Dart finished Gunner.", r.Moment);
            var death = Last(b, OpenEventKind.Destroyed);
            death.TargetId = flag.Id;
            Assert.IsFalse(OpenFightReport.LinkedHit(b, death, b.Log.Count, out _));
            death.HitRef = 0;
            Assert.AreEqual("Gunner destroyed.", OpenNarration.Describe(b, death));
        }

        [Test]
        public void ACollisionDoesNotBorrowAnEarlierWeapon()
        {
            var b = Setup(out var flag, out var foe);
            b.Hit(flag, Gun("Lance", 9), foe);
            b.Crush(foe, 100, "Rock");
            b.EndTurn();
            var r = OpenFightReport.Of(b);
            Assert.AreEqual(OpenLoss.Collision, r.Cause);
            Assert.AreEqual(-1, r.FinisherId);
            Assert.AreEqual("", r.Weapon);
            StringAssert.Contains("impact", r.Moment);
        }

        [Test]
        public void EscapesAndScuttledPartsAreNotKills()
        {
            var b = Setup(out var flag, out var foe);
            b.Hit(flag, Gun("Lance", 3), foe);
            b.Scuttle(foe);
            b.Outcome = OpenOutcome.Victory;
            Assert.AreEqual(0, OpenFightReport.Of(b).Kills);
            Assert.AreEqual(-1, OpenFightReport.Of(b).FinisherId);
            b.Log.Add(new OpenEvent { Kind = OpenEventKind.Escaped, ShipId = foe.Id, TargetId = -1 });
            var report = OpenFightReport.Of(b);
            Assert.AreEqual(0, report.Kills);
            Assert.AreEqual(-1, report.FinisherId);
            Assert.AreEqual(OpenNarration.Describe(b, b.Log.Last()), report.Moment);
        }

        [Test]
        public void BossPartsDoNotDisplaceTheCoreKill()
        {
            var b = Setup(out var flag, out var core);
            var part = b.Add(Gunner("Crane"), 8000, 2000, 0, 0);
            part.CoreId = core.Id;
            b.Hit(flag, Gun("Lance", 100), core);
            b.Scuttle(part);
            b.EndTurn();
            var r = OpenFightReport.Of(b);
            Assert.AreEqual(1, r.Kills);
            Assert.AreEqual(core.Id, r.VictimId);
            Assert.AreEqual(flag.Id, r.FinisherId);
            Assert.AreEqual("Lance", r.Weapon);
        }

        [Test]
        public void ABoardingPartyCanTakeOutAGunWithoutACritical()
        {
            var b = Setup(out var flag, out var foe);
            var w = OpenContent.MissileSalvo().Weapon;
            w.NoDamage = true;
            w.Disable = 2;
            b.Launch(flag, w, foe);
            b.EndTurn();
            var held = b.Log.Single(e => e.Effect == OpenEffect.Weapon);
            Assert.IsTrue(OpenFightReport.LinkedHit(b, held, b.Log.Count, out var shot));
            Assert.AreEqual(0, shot.Amount);
            var r = OpenFightReport.Of(b);
            Assert.AreEqual(0, r.Crits);
            Assert.AreEqual(0, r.Dealt);
            StringAssert.Contains("Lance disabled", r.Moment);
        }

        [Test]
        public void ChainAndRequiredCostShareOnePayment()
        {
            var b = Setup(out var flag, out var foe);
            b.Add(Gunner("Second"), 8000, 2000, 0, 0);
            var gun = Gun("Chain", 3);
            gun.Jumps = 1;
            gun.JumpReach = 4000;
            var card = b.Grant(flag, new OpenCard { Kind = OpenKind.Fire, Weapon = gun, Name = gun.Name,
                Target = OpenTarget.Enemy, Cost = 1, CrewCost = 2, ExpendCost = 3, ExpendBonus = 1 });
            b.Ordinals = 4;
            Assert.IsNotNull(b.Use(flag.Id, card, OpenChoice.At(foe.Id, true)));
            Assert.AreEqual(0, b.OrdinalsExpended);
            b.Ordinals = 5;
            Assert.IsNull(b.Use(flag.Id, card, OpenChoice.At(foe.Id, true)));
            var paid = b.Log.Single(e => e.Kind == OpenEventKind.CrewPaid);
            Assert.AreEqual(3, paid.ExpendCrew);
            Assert.AreEqual(2, paid.RequiredCrew);
            Assert.AreEqual(0, paid.RemainingCrew);
            Assert.AreEqual(5, b.OrdinalsExpended);
            Assert.AreEqual(2, b.Log.Count(e => e.Kind == OpenEventKind.Fired));
        }

        [Test]
        public void OtherMitigationIsNotBaseArmorAndBlockedHitsDoNotClaimHull()
        {
            var b = Setup(out var flag, out var foe);
            foe.BraceArmor = 3;
            b.Hit(flag, Gun("Battery", 3), foe);
            var e = Last(b, OpenEventKind.Fired);
            Assert.AreEqual(1, e.PlateBlocked);
            var text = OpenNarration.Describe(b, e);
            StringAssert.Contains("1 armor", text);
            StringAssert.Contains("2 blocked", text);
            StringAssert.DoesNotContain("hull", text);
            Assert.AreEqual(0, OpenFightReport.Of(b).Dealt);
        }

        [Test]
        public void DescribeAHitNamesShooterSideAndArmour()
        {
            var b = Setup(out var flag, out var foe, focus: true);
            b.Hit(flag, Gun("Heavy Laser", 3), foe);
            Assert.AreEqual($"{flag.Name}: Heavy Laser at Gunner, bow: 1 armor, 2 hull", OpenNarration.Describe(b, Last(b, OpenEventKind.Fired)));
            b.Hit(flag, Gun("Heavy Laser", 3), foe);
            Assert.AreEqual($"{flag.Name}: Heavy Laser at Gunner, bow: 1 armor, 3 hull (focus +1)", OpenNarration.Describe(b, Last(b, OpenEventKind.Fired)));

            // and the other way: the foe's shot on the flagship's shields and plating
            b.Hit(foe, Gun("Lance", 4), flag);
            string said = OpenNarration.Describe(b, Last(b, OpenEventKind.Fired));
            StringAssert.StartsWith($"Gunner: Lance at {flag.Name}, bow: ", said);
            StringAssert.Contains("shields", said);
        }

        [Test]
        public void DescribeACritNamesItsEffect()
        {
            var b = Setup(out var flag, out var foe);
            foe.Breached[(int)OpenArc.Fore] = true;
            b.Hit(flag, Gun("Test", 20), foe);
            Assert.AreEqual("Critical on Gunner: Lance knocked out.", OpenNarration.Describe(b, Last(b, OpenEventKind.Critical)));

            var b2 = Setup(out var flag2, out var foe2);
            b2.Hit(flag2, Gun("Test", 20), foe2);
            Assert.AreEqual("Critical on Gunner: bow plating breached.", OpenNarration.Describe(b2, Last(b2, OpenEventKind.Critical)));
        }

        [Test]
        public void ADestroyedEventNamesItsKiller()
        {
            var b = Setup(out var flag, out var foe);
            foe.Hull = 2;
            b.Hit(flag, Gun("Heavy Laser", 6), foe);
            var dead = Last(b, OpenEventKind.Destroyed);
            Assert.AreEqual(foe.Id, dead.ShipId);
            Assert.AreEqual(flag.Id, dead.TargetId);
            Assert.AreEqual($"Gunner destroyed by {flag.Name}.", OpenNarration.Describe(b, dead));
        }

        [Test]
        public void AMissileKillIsCreditedToItsLauncher()
        {
            var b = Setup(out var flag, out var foe);
            foe.Hull = 1;
            foe.Armor = new int[4];
            b.Launch(flag, OpenContent.MissileSalvo().Weapon, foe);
            b.EndTurn();
            Assert.IsFalse(foe.Alive);
            Assert.AreEqual(flag.Id, Last(b, OpenEventKind.Destroyed).TargetId, "the ship that launched it");
        }

        [Test]
        public void AFireKillIsCreditedToTheShipThatSetIt()
        {
            var b = Setup(out var flag, out var foe);
            b.Hit(flag, new OpenWeapon { Name = "Plasma", Type = OpenDamage.Plasma, Stacks = 3, Fore = true, Sides = true, Aft = true, Range = 30000, Damage = 2 }, foe);
            Assert.Greater(foe.Burning, 0);
            Assert.AreEqual(flag.Id, foe.BurnedBy);
            foe.Hull = 1;
            b.EndTurn();
            Assert.IsFalse(foe.Alive, "the fire finished it");
            var dead = Last(b, OpenEventKind.Destroyed);
            Assert.AreEqual(flag.Id, dead.TargetId);
            var report = OpenFightReport.Of(b);
            Assert.AreEqual(OpenLoss.Burning, report.Cause);
            Assert.AreEqual(-1, report.FinisherId);
            StringAssert.Contains("burned", report.Moment);
        }

        [Test]
        public void ALogLineKnowsWhoseHalfOfTheRoundItWas()
        {
            var b = Setup(out var flag, out var foe);
            b.Hit(flag, Gun("Heavy Laser", 2), foe);
            b.EndTurn();
            var lines = OpenNarration.Lines(b);
            Assert.IsTrue(lines.Any(l => l.Turn == 1 && !l.Theirs && l.Text.StartsWith(flag.Name + ": Heavy Laser")), "your shot, in your half");
            Assert.IsTrue(lines.Any(l => l.Turn == 1 && l.Theirs && l.Text.StartsWith("Gunner: Lance at " + flag.Name)), "theirs, in theirs");
            Assert.IsFalse(lines.Any(l => l.Text.StartsWith("Gunner: Lance") && !l.Theirs));
        }

        static OpenBattle Ambush(out OpenShip flag, out OpenShip ahead, out OpenShip astern)
        {
            var b = new OpenBattle(3) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            ahead = b.Add(Gunner("Lancer"), 7000, 0, 180, 0);
            astern = b.Add(Gunner("Reaver"), -7000, 0, 0, 0);
            b.Start();
            flag.Hull = flag.MaxHull = 200;
            flag.ShieldArcs = new int[4];
            flag.Armor = new[] { 2, 2, 0, 2 };
            return b;
        }

        [Test]
        public void DebriefNamesTheShipThatDidTheMostHull()
        {
            var b = Ambush(out var flag, out var ahead, out var astern);
            b.Hit(ahead, Gun("Ion Lance", 5), flag);    // 2 armor, 3 hull
            b.Hit(astern, Gun("Autocannon", 2), flag);  // 2 hull, bare stern
            b.Hit(astern, Gun("Autocannon", 2), flag);  // 2 hull
            var d = OpenDebrief.Of(b);
            Assert.AreEqual(astern.Id, d.KillerId);
            Assert.AreEqual("Reaver", d.KillerShip);
            Assert.AreEqual("Autocannon", d.KillerWeapon);
            Assert.AreEqual(4, d.KillerHull);
            Assert.AreEqual(7, d.Hull);
        }

        [Test]
        public void DebriefCountsHullThroughBareSides()
        {
            var b = Ambush(out var flag, out var ahead, out var astern);
            b.Hit(ahead, Gun("Gun", 4), flag);   // bow: 2 armor, 2 hull
            b.Hit(astern, Gun("Gun", 4), flag);  // stern, no plating: 4 hull
            var d = OpenDebrief.Of(b);
            Assert.AreEqual(6, d.Hull);
            Assert.AreEqual(2, d.HullByArc[(int)OpenArc.Fore]);
            Assert.AreEqual(4, d.HullByArc[(int)OpenArc.Aft]);
            Assert.AreEqual(4, d.BareHull);
            Assert.AreEqual(66, d.BareArcPercent);
        }

        [Test]
        public void DamageLeaderSurvivesReloadEvenWhenSomeoneElseLandedTheLastShot()
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(5, c);
            r.PendingEncounter = c.Encounters.First(e => e.Tier == 1).Id;
            r.Phase = RunPhase.Battle;
            var b = Ambush(out var flag, out var ahead, out var astern);
            flag.Slot = 0;
            flag.Hull = 6;
            b.Hit(ahead, Gun("Cannon", 6), flag);
            b.Hit(astern, Gun("Needle", 2), flag);
            b.Outcome = OpenOutcome.Defeat;
            Assert.AreEqual(astern.Id, OpenFightReport.Of(b).FinisherId);
            RunRules.FinishBattle(r, c, FieldBattle.Result(b, r));
            var saved = RunJson.FromJson(RunJson.ToJson(r)).LastDefeat.Evidence;
            Assert.AreEqual("Lancer", saved.Attacker);
            Assert.AreEqual("Cannon", saved.Weapon);
            Assert.AreEqual(4, saved.HullDamage);
            Assert.AreEqual(0, saved.Hits);
        }

        [Test]
        public void ExposedHitsMustReachTheSameSideOfOneShipWithoutShieldsArmorOrLances()
        {
            var b = Ambush(out var flag, out var ahead, out var astern);
            var r = RunRules.NewRun(5, ContentLoader.Load());
            var other = b.Add(OpenContent.Frigate("Escort"), 0, 3000, 0, 0);
            void Hit(int id, OpenArc arc, OpenDamage type = OpenDamage.Kinetic, int shields = 0, int armor = 0)
                => b.Log.Add(new OpenEvent { Kind = OpenEventKind.Fired, ShipId = astern.Id, TargetId = id,
                    Arc = arc, Amount = 2, Absorbed = shields, Armored = armor, Type = type, Text = "Gun" });
            b.Outcome = OpenOutcome.Defeat;
            Hit(flag.Id, OpenArc.Port);
            Hit(flag.Id, OpenArc.Aft);
            Hit(other.Id, OpenArc.Port);
            Hit(flag.Id, OpenArc.Port, OpenDamage.Lance);
            Hit(flag.Id, OpenArc.Port, shields: 1);
            Hit(flag.Id, OpenArc.Port, armor: 1);
            Assert.AreEqual(0, FieldBattle.Result(b, r).Evidence.Hits);
            Hit(flag.Id, OpenArc.Port);
            var e = FieldBattle.Result(b, r).Evidence;
            Assert.AreEqual(2, e.Hits);
            Assert.AreEqual("port side", e.ExposedSide);
            Assert.AreEqual(flag.Name, e.ExposedShip);
            Assert.IsNull(e.Weapon);
        }

        [Test]
        public void OnlyConfirmedReactorDestructionTakesPriority()
        {
            var b = Ambush(out var flag, out var ahead, out var astern);
            var r = RunRules.NewRun(5, ContentLoader.Load());
            b.Hit(astern, Gun("Cannon", 2), flag);
            b.Log.Add(new OpenEvent { Kind = OpenEventKind.Overheat, ShipId = flag.Id, Amount = 2 });
            b.Outcome = OpenOutcome.Defeat;
            Assert.AreEqual("Cannon", FieldBattle.Result(b, r).Evidence.Weapon);
            flag.Hull = 0;
            b.Log.Add(new OpenEvent { Kind = OpenEventKind.Destroyed, ShipId = flag.Id, Loss = OpenLoss.Overheat });
            Assert.AreEqual(flag.Name, FieldBattle.Result(b, r).Evidence.ReactorShip);
            b.Outcome = OpenOutcome.Victory;
            Assert.AreEqual(default(LossEvidence), FieldBattle.Result(b, r).Evidence);
        }

        [TestCase(1)]
        [TestCase(3)]
        public void OnlyWithdrawalAtAGateEndsTheRun(int tier)
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(5, c);
            var enc = c.Encounters.First(e => e.Tier == tier && (tier != 3 || e.Boss != ""));
            r.PendingEncounter = enc.Id;
            r.Phase = RunPhase.Battle;
            RunRules.FinishBattle(r, c, new BattleResult { Outcome = BattleOutcome.Withdrawal, Turns = 12,
                Ordinals = r.Ordinals, Hull = r.Ships.Select(s => s.Hull).ToArray() });
            Assert.AreEqual(tier == 3 ? RunPhase.Over : RunPhase.Map, r.Phase);
            Assert.AreEqual(tier == 3 ? RunResult.Outpaced : RunResult.Ongoing, r.Result);
            var saved = RunJson.FromJson(RunJson.ToJson(r)).LastDefeat;
            Assert.AreEqual(tier == 3 ? enc.Name : "", saved.Encounter);
            Assert.AreEqual(tier == 3 ? enc.Boss : "", saved.Boss);
            Assert.AreEqual(tier == 3 ? 12 : 0, saved.Turn);
        }

        [Test]
        public void ADefeatRecordsLastDefeatOnTheRun()
        {
            var c = ContentLoader.Load(ContentLoader.Ascendancy);
            var r = RunRules.NewRun(5, c);
            var enc = c.Encounters.First(e => e.Tier == 1);
            r.PendingEncounter = enc.Id;
            r.Phase = RunPhase.Battle;
            var res = new BattleResult { Outcome = BattleOutcome.Defeat, Turns = 7, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => 0).ToArray() };
            RunRules.FinishBattle(r, c, res);
            Assert.AreEqual(RunResult.Defeat, r.Result);
            Assert.AreEqual(enc.Name, r.LastDefeat.Encounter);
            Assert.AreEqual(r.Sector, r.LastDefeat.Sector);
            Assert.AreEqual(7, r.LastDefeat.Turn);
        }

        [Test]
        public void ABetterScoreIsTheFactionsNewBest()
        {
            var p = new Profile();
            RunState Over(int sector, string faction) => new RunState { Sector = sector, Faction = faction, Phase = RunPhase.Over, Result = RunResult.Defeat };
            var first = Over(2, "concord");
            Unlocks.Record(first, new RunContent(), p);
            Assert.IsFalse(first.NewBest, "nothing to beat on the first run");
            Assert.AreEqual(RunRules.Score(first), p.Best("concord"));
            var better = Over(3, "concord");
            Unlocks.Record(better, new RunContent(), p);
            Assert.IsTrue(better.NewBest);
            Assert.AreEqual(RunRules.Score(better), p.Best("concord"));
            var worse = Over(1, "concord");
            Unlocks.Record(worse, new RunContent(), p);
            Assert.IsFalse(worse.NewBest);
            Assert.AreEqual(RunRules.Score(better), p.Best("concord"), "a worse run leaves the best alone");
            Assert.AreEqual(-1, p.Best("ascendancy"), "each faction keeps its own");
        }
    }
}
