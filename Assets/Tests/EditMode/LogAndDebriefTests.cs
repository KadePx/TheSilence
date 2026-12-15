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
        public void ADefeatRecordsLastDefeatOnTheRun()
        {
            var c = ContentLoader.Load(ContentLoader.Ascendancy);
            var r = RunRules.NewRun(5, c);
            r.Field = true;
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
