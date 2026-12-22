using System.Linq;
using NUnit.Framework;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>Starter capitals: dealt from the open ones, each starts the run its own way, and goals unlock more.</summary>
    public class StarterTests
    {
        [Test]
        public void EachFactionHasStartersSomeOpenAndTheRestWithAGoal([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var starters = Unlocks.Starters(c);
            Assert.GreaterOrEqual(starters.Count, 4);
            Assert.GreaterOrEqual(starters.Count(h => h.Goal == ""), 2, "two open from the first run");
            foreach (var h in starters.Where(h => h.Goal != ""))
            {
                Assert.IsNotEmpty(h.Unlock, h.Id + " says what unlocks it");
                Assert.IsFalse(Unlocks.Met(h.Goal, RunRules.NewRun(1, c)), h.Id + ": a fresh run has not met it");
            }
        }

        [Test]
        public void ThreeAreDealtFromTheOpenOnesAndTheSeedDecides()
        {
            var c = ContentLoader.Load();
            var fresh = new Profile();
            var dealt = Unlocks.Deal(c, fresh, 42);
            Assert.IsTrue(dealt.All(h => Unlocks.IsOpen(h, fresh)));
            Assert.AreEqual(Unlocks.Starters(c).Count(h => h.Goal == ""), dealt.Count, "fewer than three open: all of them");
            var all = new Profile();
            all.Unlocked.AddRange(Unlocks.Starters(c).Select(h => h.Id));
            var three = Unlocks.Deal(c, all, 42);
            Assert.AreEqual(3, three.Count);
            CollectionAssert.AreEqual(three.Select(h => h.Id), Unlocks.Deal(c, all, 42).Select(h => h.Id), "the same seed deals the same");
            bool differs = Enumerable.Range(1, 6).Any(k => !Unlocks.Deal(c, all, 42, k).Select(h => h.Id).SequenceEqual(three.Select(h => h.Id)));
            Assert.IsTrue(differs, "a reroll can deal something else");
        }

        [Test]
        public void AStarterBeginsTheRunWithItsHullAndWeapons([Values("edict", "penance")] string id)
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(5, c, id);
            var hull = c.Hulls.Single(h => h.Id == id);
            Assert.AreEqual(id, r.Starter);
            Assert.AreEqual(id, r.Flagship.HullId);
            Assert.AreEqual(hull.ShipName, r.Flagship.Name);
            Assert.AreEqual(2, r.Ships.Count, "with the escort");
            var cards = Fleet.Fitted(r).Where(f => f.ship == 0).Select(f => f.item.Card).ToList();
            CollectionAssert.AreEquivalent(hull.Fit.Where(x => x != ""), cards);
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            if (r.Phase != RunPhase.Battle) return;
            var flag = FieldBattle.Build(r, c).Ships.First(s => s.Flagship);
            foreach (string card in hull.Fit.Where(x => x != ""))
                Assert.IsTrue(flag.Abilities.Any(a => a.Name == FieldBattle.Version(Silence.Core.Battle.PaperCards.Get(card)).Name), card);
        }

        [Test]
        public void TheFactionsOwnFlagshipStartsAsBefore()
        {
            var c = ContentLoader.Load();
            var plain = RunRules.NewRun(5, c);
            var chosen = RunRules.NewRun(5, c, "sentence");
            Assert.AreEqual(plain.Flagship.Name, chosen.Flagship.Name);
            CollectionAssert.AreEquivalent(plain.Hold.Select(i => i.Card), chosen.Hold.Select(i => i.Card));
            Assert.AreEqual("sentence", chosen.Starter);
        }

        [Test]
        public void AStarterMarkedAloneBeginsWithNoEscort()
        {
            var c = ContentLoader.Load();
            var hull = c.Hulls.Single(h => h.Id == "ninth_sentence");
            bool was = hull.Alone;
            try
            {
                hull.Alone = true;
                var r = RunRules.NewRun(5, c, "ninth_sentence");
                Assert.AreEqual(1, r.Ships.Count);
                Assert.AreEqual("ninth_sentence", r.Flagship.HullId);
                Assert.Greater(r.Flagship.MaxHull, 40);
                Assert.IsFalse(r.Deck.Any(d => d.Ship == 1), "nothing left over from the escort");
                Assert.AreEqual(hull.Fit.Count(x => x != ""), Fleet.Fitted(r).Count());
                for (int step = 0; step < 40 && r.Phase != RunPhase.Over; step++) RunBot.Step(r, c);
            }
            finally { hull.Alone = was; }
        }

        [Test]
        public void AHullsOwnSpeedReplacesItsUnits()
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(5, c, "ninth_sentence");
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            if (r.Phase != RunPhase.Battle) return;
            var flag = FieldBattle.Build(r, c).Ships.First(s => s.Flagship);
            Assert.AreEqual(c.Hulls.Single(h => h.Id == "ninth_sentence").Speed, flag.MaxSpeed - c.Config.StarterModules.Sum(m => c.Module(m).MaxSpeed * 2));
        }

        [Test]
        public void AFinishedRunUnlocksWhatItEarnedOnce()
        {
            var c = ContentLoader.Load();
            var p = new Profile();
            var r = RunRules.NewRun(5, c);
            r.Phase = RunPhase.Over;
            r.Result = RunResult.Defeat;
            r.ElitesWon = 1;
            var opened = Unlocks.Record(r, c, p);
            CollectionAssert.AreEqual(new[] { "penance" }, opened.Select(h => h.Id), "an elite was won; the run was lost");
            Assert.AreEqual(1, p.Runs);
            Assert.AreEqual(0, p.Wins);
            Assert.IsEmpty(Unlocks.Record(r, c, p), "counted once");
            Assert.AreEqual(1, p.Runs);
            Assert.IsTrue(Unlocks.IsOpen(c.Hulls.Single(h => h.Id == "penance"), p));

            var won = RunRules.NewRun(6, c);
            won.Phase = RunPhase.Over;
            won.Result = RunResult.Victory;
            CollectionAssert.Contains(Unlocks.Record(won, c, p).Select(h => h.Id).ToList(), "ninth_sentence");
            Assert.AreEqual(1, p.Wins);
            var unfinished = RunRules.NewRun(7, c);
            Assert.IsEmpty(Unlocks.Record(unfinished, c, p), "only a finished run counts");
        }

        [Test]
        public void ReportOffersOnlyKnownLockedGoalsAndPersistsEachNewUnlockOnce()
        {
            var c = ContentLoader.Load();
            var p = new Profile();
            var r = RunRules.NewRun(5, c);
            var goal = Unlocks.NextGoal(r, c, p);
            Assert.AreEqual("elite", goal.Goal);
            r.Phase = RunPhase.Over;
            r.Result = RunResult.Defeat;
            r.Sector = 2;
            r.ElitesWon = 1;
            r.OpenedHulls = null;
            Unlocks.Record(r, c, p);
            var saved = RunJson.FromJson(RunJson.ToJson(r));
            Assert.IsTrue(saved.OpenedChorus);
            CollectionAssert.AreEqual(new[] { goal.Id }, saved.OpenedHulls);
            Assert.IsEmpty(Unlocks.Record(saved, c, p));
            Assert.AreEqual(1, p.Runs);
            Assert.AreEqual(2, p.Unlocked.Count);
            Assert.AreEqual("win", Unlocks.NextGoal(saved, c, p).Goal);
            p.Unlocked.AddRange(Unlocks.Starters(c).Select(h => h.Id));
            Assert.IsNull(Unlocks.NextGoal(saved, c, p));
            var unknown = new RunContent();
            unknown.Hulls.Add(new HullDef { Id = "test", Goal = "unknown", Unlock = "Unknown", Starter = true });
            Assert.IsNull(Unlocks.NextGoal(saved, unknown, p));
        }

        [Test]
        public void TheProfileSurvivesASave()
        {
            var p = new Profile { Runs = 3, Wins = 1 };
            p.Unlocked.Add("penance");
            var back = UnityEngine.JsonUtility.FromJson<Profile>(UnityEngine.JsonUtility.ToJson(p));
            CollectionAssert.AreEqual(p.Unlocked, back.Unlocked);
            Assert.AreEqual(3, back.Runs);
        }
    }
}
