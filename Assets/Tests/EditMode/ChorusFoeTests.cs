using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The Chorus as an enemy: its fleets in the other factions' runs, and its synapse on the enemy's side of the table.</summary>
    public class ChorusFoeTests
    {
        static OpenShip Organism(string name, int hull = 20) => new OpenShip
        {
            Name = name, Art = "cho_chorister", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 600, Hull = hull, MaxHull = hull, Agility = 0,
        };

        static OpenWeapon Spit(int damage = 3) => new OpenWeapon { Name = "Acid spit", Fore = true, Sides = true, Aft = true, Range = 60000, Damage = damage };

        /// <summary>Your flagship with no shields or armor, an enemy Chorister with one gun 8 spans off, and a Cantor near it or far from it.</summary>
        static OpenBattle Choir(out OpenShip flag, out OpenShip chorister, out OpenShip cantor, bool inSynapse)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), -8000, 0, 0, 0);
            flag.MaxShields = flag.Shields = 0;
            for (int i = 0; i < 4; i++) { flag.ShieldArcs[i] = 0; flag.Armor[i] = 0; }
            chorister = b.Add(Organism("Chorister"), 0, 0, 180, 0);
            chorister.Weapons.Add(Spit());
            cantor = b.Add(Organism("Lesser Cantor", 30), inSynapse ? 5000 : 40000, inSynapse ? 5000 : 0, 180, 0);
            cantor.SynapseReach = ChorusUnits.FoeSynapse * OpenMath.Span;
            return b;
        }

        [Test]
        public void AnEnemyShipInItsCantorsSynapseHitsForOneMoreAndRegrows()
        {
            var b = Choir(out var flag, out var chorister, out var cantor, true);
            b.Start();
            Assert.IsTrue(b.InSynapse(chorister));
            Assert.IsFalse(b.IsFeral(chorister));
            int inRing = b.Resolve(chorister.Pos, chorister, 3, flag, "other", false, chorister.Weapons[0]).Hull;
            cantor.Hull = 0;
            int alone = b.Resolve(chorister.Pos, chorister, 3, flag, "other", false, chorister.Weapons[0]).Hull;
            Assert.AreEqual(alone + b.SynapseBonus, inRing, "the synapse is worth 1 a hit");

            b = Choir(out flag, out chorister, out cantor, true);
            chorister.Hull = 10;
            b.Start();
            b.EndTurn();
            Assert.AreEqual(11, chorister.Hull, "it regrows 1 in its own turn");
            Assert.AreEqual(1, b.Log.Count(e => e.Kind == OpenEventKind.Fired && e.ShipId == chorister.Id), "and fires once, as any enemy does");
        }

        [Test]
        public void AnEnemyShipOutsideTheSynapseIsFeralAndFiresAtTheNearest()
        {
            var b = Choir(out var flag, out var chorister, out var cantor, false);
            // a second ship of yours, further off and far weaker: a thinking enemy would finish it, a Feral one cannot choose
            var far = b.Add(OpenContent.Escort("Blade"), -16000, 0, 0, 0);
            far.Hull = 1;
            chorister.Hull = 10;
            b.Start();
            Assert.IsTrue(b.IsFeral(chorister), "its Cantor lives, and is out of reach");
            StringAssert.StartsWith("FERAL", chorister.IntentText, "it says so a turn ahead");
            Assert.AreEqual(flag.Id, chorister.IntentTargetId);
            b.EndTurn();
            var shots = b.Log.Where(e => e.Kind == OpenEventKind.Fired && e.ShipId == chorister.Id).ToList();
            Assert.AreEqual(1, shots.Count);
            Assert.AreEqual(flag.Id, shots[0].TargetId, "at the nearest, not the one it could finish");
            Assert.IsTrue(far.Alive);
            Assert.AreEqual(10, chorister.Hull, "no regrowth outside the ring");
        }

        [Test]
        public void WithTheCantorDeadItsShipsAreNeitherInSynapseNorFeral()
        {
            var b = Choir(out var flag, out var chorister, out var cantor, false);
            cantor.Hull = 0;
            b.Start();
            Assert.IsFalse(b.HasSynapse(OpenSide.Enemy));
            Assert.IsFalse(b.IsFeral(chorister));
            Assert.IsFalse(b.InSynapse(chorister));
            b.EndTurn();
            Assert.AreEqual(1, b.Log.Count(e => e.Kind == OpenEventKind.Fired && e.ShipId == chorister.Id), "only ships now: one shot");
        }

        [Test]
        public void AChorusFleetBudsMotesAndSpitsAcidWhoeverMeetsIt()
        {
            foreach (string faction in new[] { "ascendancy", "concord" })
            {
                var c = ContentLoader.Load(faction);
                var fights = c.Encounters.Where(e => e.Id.StartsWith("cho_")).ToList();
                Assert.AreEqual(7, fights.Count, faction);
                Assert.IsTrue(fights.Any(e => e.Tier == 0 && e.Sector <= 1) && fights.Any(e => e.Tier == 1 && e.Sector <= 1) && fights.Any(e => e.Tier == 2 && e.Sector <= 1), "every kind of fight in the first sector");
                Assert.IsTrue(fights.Any(e => e.Tier == 0 && e.Sector == 2) && fights.Any(e => e.Tier == 1 && e.Sector == 2) && fights.Any(e => e.Tier == 2 && e.Sector == 2), "and the second");
                foreach (var e in fights)
                {
                    Assert.AreEqual("chorus", FieldBattle.FleetOf(c, e, faction), e.Id);
                    Assert.AreEqual("cho_foe_mote", FieldBattle.EnemyCraftFor(c, e), e.Id);
                    Assert.AreEqual("The Chorus", e.Speaker, e.Id);
                }
                // the faction's own enemy is what it was
                var own = c.Encounters.First(e => e.Tier == 2 && !e.Id.StartsWith("cho_"));
                Assert.AreEqual(faction == "concord" ? "ascendancy" : "concord", FieldBattle.FleetOf(c, own, faction));
                Assert.AreEqual(c.Faction.EnemyCraftUnit, FieldBattle.EnemyCraftFor(c, own));
            }
            var acid = FieldBattle.Signature("chorus", 2, false);
            Assert.AreEqual(OpenDamage.Acid, acid.Type);
            Assert.AreEqual(1, acid.Stacks);
            Assert.AreEqual(2, FieldBattle.Signature("chorus", 3, false).Stacks);
            Assert.IsNull(FieldBattle.Signature("chorus", 1, false), "an ordinary choir corrodes nothing");

            // a Chorus fleet is tuned on its own in a run whose usual enemy needs a bigger hand
            var asc = ContentLoader.Load("ascendancy");
            Assert.Greater(asc.Config.ChorusEnemyHullPercent, 0);
            Assert.Less(asc.Config.ChorusEnemyHullPercent, asc.Config.FieldEnemyHullPercent);
            var r = RunRules.NewRun(6, asc);
            r.Field = true;
            r.PendingEncounter = "cho_strays";
            r.Phase = RunPhase.Battle;
            var chorister = FieldBattle.Build(r, asc).Ships.First(s => s.Side == OpenSide.Enemy && !s.IsCraft);
            Assert.AreEqual(ChorusUnits.FoeChorister.Hull * asc.Config.ChorusEnemyHullPercent / 100, chorister.MaxHull);
            Assert.AreEqual("arc", FieldBattle.FamilyGun("chorus", true).Family);
            Assert.IsTrue(FieldBattle.FamilyGun("chorus", false).PullOnly, "the tendril drags toward it");
        }

        [Test]
        public void EveryChorusFightBuildsWithItsCantorsSynapseAndTheBotCanFinishIt()
        {
            foreach (string faction in new[] { "ascendancy", "concord" })
            {
                var c = ContentLoader.Load(faction);
                foreach (var enc in c.Encounters.Where(e => e.Id.StartsWith("cho_")))
                {
                    var r = RunRules.NewRun(6, c);
                    r.Field = true;
                    r.Sector = System.Math.Max(1, enc.Sector);
                    r.PendingEncounter = enc.Id;
                    r.Phase = RunPhase.Battle;
                    var b = FieldBattle.Build(r, c);
                    var foes = b.Ships.Where(s => s.Side == OpenSide.Enemy && !s.IsCraft).ToList();
                    Assert.IsTrue(foes.All(s => s.Art.StartsWith("cho_")), enc.Id + ": drawn as Chorus ships");
                    bool cantor = enc.Units.Any(u => u.Unit == "cho_foe_cantor");
                    Assert.AreEqual(cantor ? 1 : 0, foes.Count(s => s.SynapseReach > 0), enc.Id);
                    if (cantor) Assert.AreEqual(ChorusUnits.FoeSynapse * OpenMath.Span, foes.First(s => s.SynapseReach > 0).SynapseReach);
                    if (cantor) Assert.IsTrue(foes.All(s => b.InSynapse(s)), enc.Id + ": a choir starts the fight as one mind");
                    if (enc.Tier == 2) Assert.IsTrue(foes.Any(s => s.Weapons.Any(w => w.Type == OpenDamage.Acid)), enc.Id + ": an elite's lead ship spits acid");
                    else Assert.IsFalse(foes.Any(s => s.Weapons.Any(w => w.Type == OpenDamage.Acid)), enc.Id);
                    Assert.AreEqual("Mote", b.EnemyCraft.Name, enc.Id);
                    b.Start();
                    for (int t = 0; t < 60 && b.Outcome == OpenOutcome.Ongoing; t++) OpenBot.PlayTurn(b);
                    Assert.AreNotEqual(OpenOutcome.Ongoing, b.Outcome, enc.Id + ": the bot's fight ends");
                }
            }
        }
    }
}
