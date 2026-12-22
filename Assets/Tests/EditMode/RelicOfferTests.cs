using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Random;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>R11: relic offers that fit the fleet, and a gate's temptation that brings its own gun.</summary>
    public class RelicOfferTests
    {
        static RunState FieldRun(RunContent c, long seed)
        {
            var r = RunRules.NewRun(seed, c);
            Fleet.Ensure(r, c);
            return r;
        }

        static RunState AtGate(RunContent c, long seed)
        {
            var r = FieldRun(c, seed);
            r.PendingEncounter = c.Encounters.First(e => e.Tier == 3 && System.Math.Max(1, e.Sector) == 1 && e.Then == "" && !c.Encounters.Any(x => x.Then == e.Id)).Id;
            r.Phase = RunPhase.Battle;
            RunRules.FinishBattle(r, c, new BattleResult { Outcome = BattleOutcome.Victory, Turns = 9, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => s.Hull).ToArray() });
            Assert.AreEqual(RunPhase.SectorClear, r.Phase);
            return r;
        }

        [Test]
        public void TheFirstRelicOfferedAlwaysServesTheFleet([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var weapons = c.Rewards.Select(x => x.Card).Where(Fleet.IsItem).Distinct().ToList();
            int built = 0;
            for (long seed = 1; seed <= 100; seed++)
            {
                var r = FieldRun(c, seed);
                // vary the fleet: a weapon from the pool on some runs, a relic or two already taken on others
                var vary = new Pcg32((ulong)seed, 7);
                if (seed % 2 == 0) Fleet.Add(r, c, vary.Pick(weapons), RunRules.FlagshipIndex);
                if (seed % 3 == 0) RunRules.GainRelic(r, c, vary.Pick(RunRules.RelicPool(r, c)).Id);
                var offer = RunRules.RelicOffer(r, c, new Pcg32((ulong)seed, 3), 2);
                Assert.AreEqual(2, offer.Count);
                Assert.AreNotEqual(offer[0], offer[1]);
                var first = c.Relic(offer[0]);
                Assert.IsTrue(RunRules.Serves(r, c, first), $"seed {seed}: {first.Id} needs {first.Needs}, the fleet flies {string.Join(",", RunRules.FleetKinds(r, c))}");
                if (first.Needs != "")
                {
                    built++;
                    Assert.IsNotNull(RunRules.ServedBy(r, c, first), "the offer can name what it fits");
                }
            }
            // the Chorus starts with acid only and no relic is built for acid, so its fitting slot is mostly general relics
            Assert.Greater(built, 5, "relics built for what the fleet flies come up in the first slot");
            Assert.Less(built, 95, "but not every time");
        }

        [Test]
        public void ARelicForAFamilyTheFleetLacksDoesNotServeIt()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c, 3);
            var kinds = RunRules.FleetKinds(r, c);
            Assert.IsFalse(kinds.Contains("rail"), "the Ascendancy starts with no rail gun");
            Assert.IsFalse(RunRules.Serves(r, c, c.Relic("tungsten_cores")));
            Assert.IsTrue(RunRules.Serves(r, c, c.Relic("tithe_ledger")), "a relic with no needs suits any fleet");
            Fleet.Add(r, c, "rail_gun", RunRules.FlagshipIndex);
            Assert.IsTrue(RunRules.Serves(r, c, c.Relic("tungsten_cores")));
            Assert.AreEqual("Rail Gun", RunRules.ServedBy(r, c, c.Relic("tungsten_cores")));
        }

        [Test]
        public void AGateTemptationBringsAWeaponOfItsFamilyToTheHold([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            int seen = 0;
            for (long seed = 1; seed <= 20; seed++)
            {
                var r = AtGate(c, seed);
                Assert.AreEqual(3, r.SectorRelics.Count);
                Assert.AreEqual(r.SectorRelics.Count, r.SectorRelicArms.Count);
                Assert.IsTrue(RunRules.Serves(r, c, c.Relic(r.SectorRelics[0])), "the first relic at a gate fits too");
                Assert.AreEqual("", r.SectorRelicArms[0]);
                Assert.AreEqual("", r.SectorRelicArms[2]);
                string gun = r.SectorRelicArms[1];
                if (gun == "") continue;
                seen++;
                var tempt = c.Relic(r.SectorRelics[1]);
                Assert.IsFalse(RunRules.Serves(r, c, tempt), $"{tempt.Id} is for something the fleet does not fly");
                Assert.IsFalse(Fleet.Has(r, gun), "the fleet does not own the weapon yet");
                var kinds = RunRules.KindsOf(FieldBattle.Version(PaperCards.Get(gun)));
                Assert.IsTrue(RunRules.NeedsOf(tempt).Any(kinds.Contains), $"{gun} is of a family {tempt.Id} needs");
                Assert.IsTrue(c.Rewards.Any(x => x.Card == gun), "it comes from the reward pool");

                int hold = r.Hold.Count;
                Assert.IsNull(RunRules.EnterNextSector(r, c, 1));
                Assert.Contains(tempt.Id, r.Relics);
                Assert.AreEqual(hold + 1, r.Hold.Count);
                Assert.IsTrue(Fleet.Has(r, gun));
                Assert.IsTrue(RunRules.Serves(r, c, tempt), "now the relic has something to work on");
                Assert.IsEmpty(r.SectorRelicArms);
            }
            Assert.Greater(seen, 10, "most gates offer a temptation");
        }

        [Test]
        public void TakingTheFittingRelicAtAGateBringsNoWeapon()
        {
            var c = ContentLoader.Load();
            var r = AtGate(c, 4);
            int hold = r.Hold.Count;
            Assert.IsNull(RunRules.EnterNextSector(r, c, 0));
            Assert.AreEqual(hold, r.Hold.Count);
        }

        [Test]
        public void AnEliteOfferHasNoTemptation([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var elite = c.Encounters.First(e => e.Tier == 2);
            for (long seed = 1; seed <= 10; seed++)
            {
                var r = FieldRun(c, seed);
                r.PendingEncounter = elite.Id;
                r.Phase = RunPhase.Battle;
                RunRules.FinishBattle(r, c, new BattleResult { Outcome = BattleOutcome.Victory, Turns = 5, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => s.Hull).ToArray() });
                Assert.AreEqual(2, r.Reward.RelicChoices.Count);
                Assert.IsTrue(RunRules.Serves(r, c, c.Relic(r.Reward.RelicChoices[0])));
                Assert.IsEmpty(r.SectorRelicArms, "only a gate brings a gun");
                int hold = r.Hold.Count;
                Assert.IsNull(RunRules.ChooseRelic(r, c, seed % 2 == 0 ? 0 : 1));
                Assert.AreEqual(hold, r.Hold.Count, "an elite's relic comes alone");
            }
        }

        [Test]
        public void TheSameSeedOffersTheSameRelics()
        {
            var c = ContentLoader.Load("concord");
            var a = AtGate(c, 11);
            var b = AtGate(c, 11);
            CollectionAssert.AreEqual(a.SectorRelics, b.SectorRelics);
            CollectionAssert.AreEqual(a.SectorRelicArms, b.SectorRelicArms);
        }

        static readonly Regex FamilyWord = new Regex(@"\b(rail|plasma|ion|lances?|thermal|arc|graviton|missiles?|rockets?|craft|fire ships?|kinetic|tug's|tugs?|mines|bursts)\b", RegexOptions.IgnoreCase);
        static readonly string[] Known = { "rail", "arc", "graviton", "thermal", "missile", "mine", "lance", "plasma", "ion", "acid", "kinetic", "ionising", "craft", "brander", "tug" };

        [Test]
        public void EveryRelicWhosePerkNamesAFamilyHasNeeds([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var reachable = RunRules.ReachableKinds(c);
            var fresh = FieldRun(c, 1);
            var pool = RunRules.RelicPool(fresh, c);

            foreach (var x in c.Relics.Where(x => !x.Trophy && !x.Cursed))
            {
                var needs = RunRules.NeedsOf(x);
                if (FamilyWord.IsMatch(x.Text)) Assert.IsNotEmpty(needs, $"{faction} {x.Id}: '{x.Text}' names a weapon family; give it needs");
                foreach (string n in needs) CollectionAssert.Contains(Known, n, $"{x.Id}: unknown need '{n}'");
                // a relic built for something this faction can never fly is never offered
                if (needs.Count > 0 && !needs.Any(reachable.Contains)) Assert.IsFalse(pool.Contains(x), $"{faction} {x.Id}: nothing this faction flies is {x.Needs}");
                else if (!fresh.Relics.Contains(x.Id)) Assert.IsTrue(pool.Contains(x), $"{faction} {x.Id} is on offer");
            }
        }

        [Test]
        public void EveryRelicAndPerkHasItsOwnDrawnIcon([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var relics = ContentLoader.Load(faction).Relics;
            CollectionAssert.AllItemsAreUnique(relics.Select(r => r.Icon), "two relics share a picture");
            foreach (var r in relics)
                Assert.IsNotNull(ArtLibrary.Instance.Sprite(r.Icon), $"{r.Id} has no {r.Icon}: draw it, then Silence > Rebuild Art Library");
            foreach (var p in Veterancy.All)
                Assert.IsNotNull(ArtLibrary.Instance.Sprite("perk_" + p.Id), p.Id);
        }
    }
}
