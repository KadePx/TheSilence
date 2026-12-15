using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>R10: battle nodes carry a spoil (Arms, Upgrade or Salvage) shown before you route, and turning a reward down pays scrap.</summary>
    public class SpoilTests
    {
        static RunState FieldRun(RunContent c, long seed)
        {
            var r = RunRules.NewRun(seed, c);
            r.Field = true;
            Fleet.Ensure(r, c);
            return r;
        }

        /// <summary>Go to a first-layer battle with the given spoil (set by hand) and win it.</summary>
        static RunState WinWith(RunContent c, long seed, string spoil)
        {
            var r = FieldRun(c, seed);
            var node = RunRules.Choices(r).First(n => n.Kind == NodeKind.Battle);
            node.Spoil = spoil;
            Assert.IsNull(RunRules.Travel(r, c, node.Id));
            Assert.AreEqual(RunPhase.Battle, r.Phase);
            RunRules.FinishBattle(r, c, new BattleResult { Outcome = BattleOutcome.Victory, Turns = 5, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => s.Hull).ToArray() });
            Assert.AreEqual(RunPhase.Reward, r.Phase);
            return r;
        }

        [Test]
        public void EveryBattleNodeHasASpoilAndElitesHaveNone([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var seen = new HashSet<string>();
            for (long seed = 1; seed <= 30; seed++)
            {
                var r = FieldRun(c, seed);
                foreach (var n in r.Nodes)
                {
                    if (n.Kind == NodeKind.Battle)
                    {
                        CollectionAssert.Contains(RunRules.Spoils, RunRules.SpoilAt(n), $"seed {seed} node {n.Id}");
                        seen.Add(n.Spoil);
                    }
                    else if (n.Kind == NodeKind.Nemesis) Assert.AreEqual("", RunRules.SpoilAt(n), "the commander's lane pays what the commander carries");
                    else Assert.AreEqual("", n.Spoil, $"seed {seed}: a {n.Kind} node has no spoil");
                }
            }
            CollectionAssert.AreEquivalent(RunRules.Spoils, seen, "all three come up");
        }

        [Test]
        public void NoLayerOffersOnlyOneSpoil()
        {
            var c = ContentLoader.Load();
            int layers = 0;
            for (long seed = 1; seed <= 60; seed++)
            {
                var r = FieldRun(c, seed);
                foreach (var row in r.Nodes.Where(n => n.Spoil != "").GroupBy(n => n.Layer).Where(g => g.Count() > 1))
                {
                    layers++;
                    Assert.Greater(row.Select(n => n.Spoil).Distinct().Count(), 1, $"seed {seed} layer {row.Key}");
                }
            }
            Assert.Greater(layers, 50, "plenty of layers have two battles or more");
        }

        [Test]
        public void AnArmsSpoilOffersTwoNewAbilities([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            for (long seed = 1; seed <= 15; seed++)
            {
                var r = WinWith(c, seed, "arms");
                var picks = r.Reward.Picks;
                Assert.AreEqual("arms", r.Reward.Spoil);
                Assert.GreaterOrEqual(picks.Count, 3);
                Assert.AreEqual("card", picks[0].Kind, $"seed {seed}");
                Assert.AreEqual("card", picks[1].Kind, $"seed {seed}");
                Assert.AreNotEqual(picks[0].Id, picks[1].Id);
                foreach (var p in picks.Take(2))
                {
                    Assert.IsTrue(Fleet.IsItem(p.Id), $"{p.Id} is an ability, not an order");
                    Assert.IsFalse(Fleet.Has(r, p.Id), $"{p.Id} is new to the fleet");
                    Assert.IsNotNull(FieldBattle.Version(PaperCards.Get(p.Id)).Weapon, $"{p.Id} is a gun");
                }
            }
        }

        [Test]
        public void AnArmsSpoilPutsAGunOfAFamilyTheFleetFliesFirst([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            string Family(string card) => FieldBattle.Version(PaperCards.Get(card))?.Weapon?.Family ?? "";
            var guns = c.Rewards.Select(x => x.Card).Where(Fleet.IsItem).Distinct().Where(g => Family(g) != "").ToList();
            // a family with two guns in the pool: the fleet is given one, and the other should lead the offer
            var pair = guns.SelectMany(a => guns.Where(b => b != a && Family(b) == Family(a)).Select(b => (a, b))).FirstOrDefault();
            if (pair.a == null) Assert.Ignore($"{faction}: no family has two guns in the reward pool");
            int checkedRuns = 0;
            for (long seed = 1; seed <= 10; seed++)
            {
                var r = FieldRun(c, seed);
                if (Fleet.Has(r, pair.b)) continue;
                if (!Fleet.Has(r, pair.a)) Fleet.Add(r, c, pair.a, RunRules.FlagshipIndex);
                var node = RunRules.Choices(r).First(n => n.Kind == NodeKind.Battle);
                node.Spoil = "arms";
                Assert.IsNull(RunRules.Travel(r, c, node.Id));
                RunRules.FinishBattle(r, c, new BattleResult { Outcome = BattleOutcome.Victory, Turns = 5, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => s.Hull).ToArray() });
                var kinds = RunRules.FleetKinds(r, c);
                Assert.IsTrue(kinds.Contains(Family(r.Reward.Picks[0].Id)), $"seed {seed}: {r.Reward.Picks[0].Id} ({Family(r.Reward.Picks[0].Id)}) leads, the fleet flies {string.Join(",", kinds)}");
                checkedRuns++;
            }
            Assert.Greater(checkedRuns, 0);
        }

        [Test]
        public void AnUpgradeSpoilOffersTwoMarksForOneGun([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            for (long seed = 1; seed <= 10; seed++)
            {
                var r = WinWith(c, seed, "upgrade");
                var picks = r.Reward.Picks;
                Assert.AreEqual("upgrade", picks[0].Kind, $"seed {seed}");
                Assert.AreEqual("upgrade", picks[1].Kind, $"seed {seed}");
                Assert.AreEqual(picks[0].Item, picks[1].Item, "both on the same weapon");
                Assert.AreNotEqual(picks[0].Upgrade, picks[1].Upgrade);
                Assert.AreEqual(3, picks.Count, "the third slot is as before");
                Assert.AreEqual("card", picks[2].Kind, "a new ability, so the choice is not only marks");
            }
        }

        [Test]
        public void ASalvageSpoilPaysMoreScrapAndOnePickFewer()
        {
            var c = ContentLoader.Load();
            for (long seed = 1; seed <= 10; seed++)
            {
                var plain = WinWith(c, seed, "");
                var salvage = WinWith(c, seed, "salvage");
                Assert.AreEqual("", plain.Reward.Spoil);
                Assert.AreEqual(plain.Reward.Scrap * (100 + c.Config.SpoilSalvagePercent) / 100, salvage.Reward.Scrap, 1, $"seed {seed}");
                Assert.Greater(salvage.Reward.Scrap, plain.Reward.Scrap);
                Assert.AreEqual(plain.Reward.Picks.Count - 1, salvage.Reward.Picks.Count);
            }
        }

        [Test]
        public void AFieldRewardNeverOffersAModule([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            for (long seed = 1; seed <= 8; seed++)
                foreach (string spoil in RunRules.Spoils.Concat(new[] { "" }))
                {
                    var r = WinWith(c, seed, spoil);
                    Assert.IsFalse(r.Reward.Picks.Any(p => p.Kind == "module"), $"seed {seed} spoil '{spoil}'");
                    Assert.IsNotEmpty(r.Reward.Picks);
                }
            // an elite too
            var e = FieldRun(c, 5);
            e.PendingEncounter = c.Encounters.First(x => x.Tier == 2).Id;
            e.Phase = RunPhase.Battle;
            RunRules.FinishBattle(e, c, new BattleResult { Outcome = BattleOutcome.Victory, Turns = 5, Ordinals = e.Ordinals, Darts = e.Darts, Hull = e.Ships.Select(s => s.Hull).ToArray() });
            Assert.AreEqual("", e.Reward.Spoil, "an elite carries relics, not a spoil");
            Assert.IsFalse(e.Reward.Picks.Any(p => p.Kind == "module"));
        }

        [Test]
        public void SkippingAFieldRewardPaysScrap()
        {
            var c = ContentLoader.Load();
            var r = WinWith(c, 7, "arms");
            int before = r.Scrap;
            int strip = RunRules.SkipScrap(r, c);
            Assert.AreEqual(c.Config.SkipScrap + c.Config.SkipScrapPerSector * r.Sector, strip);
            Assert.Greater(strip, 0);
            Assert.IsNull(RunRules.TakeFieldReward(r, c, -1));
            Assert.AreEqual(before + strip, r.Scrap);
            Assert.AreEqual(RunPhase.Map, r.Phase);

            // taking something pays nothing extra
            var t = WinWith(c, 7, "arms");
            int had = t.Scrap;
            Assert.IsNull(RunRules.TakeFieldReward(t, c, 0));
            Assert.AreEqual(had, t.Scrap);
        }

        [Test]
        public void SpoilsAreTheSameFromTheSameSeed()
        {
            var c = ContentLoader.Load();
            var a = FieldRun(c, 42);
            var b = FieldRun(c, 42);
            CollectionAssert.AreEqual(a.Nodes.Select(n => n.Spoil).ToList(), b.Nodes.Select(n => n.Spoil).ToList());
            bool differs = false;
            for (long seed = 43; seed < 53 && !differs; seed++)
            {
                var o = FieldRun(c, seed);
                differs = !o.Nodes.Select(n => n.Spoil).SequenceEqual(a.Nodes.Select(n => n.Spoil));
            }
            Assert.IsTrue(differs, "another seed deals other spoils");
        }

        [Test]
        public void AddingSpoilsDoesNotChangeTheMapLayout([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var weights = c.Config.SpoilWeights;
            for (long seed = 1; seed <= 10; seed++)
            {
                RunState with, without;
                try
                {
                    c.Config.SpoilWeights = new List<int> { 0, 0, 0 };
                    without = FieldRun(c, seed);
                }
                finally { c.Config.SpoilWeights = weights; }
                with = FieldRun(c, seed);
                Assert.IsTrue(without.Nodes.All(n => n.Spoil == ""), "no odds, no spoils");
                Assert.AreEqual(without.Nodes.Count, with.Nodes.Count);
                for (int i = 0; i < with.Nodes.Count; i++)
                {
                    var x = with.Nodes[i];
                    var y = without.Nodes[i];
                    Assert.AreEqual(y.Kind, x.Kind);
                    Assert.AreEqual(y.Layer, x.Layer);
                    Assert.AreEqual(y.Lane, x.Lane);
                    Assert.AreEqual(y.Encounter, x.Encounter);
                    Assert.AreEqual(y.Event, x.Event);
                    Assert.AreEqual(y.Hazard, x.Hazard);
                    CollectionAssert.AreEqual(y.Next, x.Next);
                    CollectionAssert.AreEqual(y.Jumps, x.Jumps);
                }
                Assert.AreEqual(without.Nemesis.Node, with.Nemesis.Node);
                Assert.AreEqual(without.RngState, with.RngState, "the run's own generator is untouched");
            }
        }

        [Test]
        public void OnlyABattleNodesOwnFightPaysItsSpoil()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c, 11);
            var node = RunRules.Choices(r).First(n => n.Kind == NodeKind.Battle);
            node.Spoil = "salvage";
            Assert.IsNull(RunRules.Travel(r, c, node.Id));
            // a hex run's fight pays no spoil
            r.Field = false;
            RunRules.FinishBattle(r, c, new BattleResult { Outcome = BattleOutcome.Victory, Turns = 5, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => s.Hull).ToArray() });
            Assert.AreEqual("", r.Reward.Spoil);
        }
    }
}
