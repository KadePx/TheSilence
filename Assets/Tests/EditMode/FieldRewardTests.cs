using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>What a won battle offers on a field run: a refit, upgrades to the fleet's weapons, an order or a new ability.</summary>
    public class FieldRewardTests
    {
        static RunState Won(RunContent c, long seed = 5)
        {
            var r = RunRules.NewRun(seed, c);
            r.Field = true;
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            var b = FieldBattle.Build(r, c);
            b.Start();
            foreach (var e in b.Ships.Where(s => s.Side == OpenSide.Enemy)) e.Hull = 0;
            b.EndTurn();
            RunRules.FinishBattle(r, c, FieldBattle.Result(b, r));
            Assert.AreEqual(RunPhase.Reward, r.Phase);
            return r;
        }

        [Test]
        public void AFieldVictoryOffersARefitACardAndAnUpgrade([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            for (long seed = 1; seed <= 12; seed++)
            {
                var r = Won(c, seed);
                var picks = r.Reward.Picks;
                Assert.IsEmpty(r.Reward.Cards, "no hex card rewards on the field");
                Assert.AreEqual(c.Config.RewardCards, picks.Count, $"seed {seed}");
                Assert.AreEqual(1, picks.Count(p => p.Kind == "module"));
                Assert.GreaterOrEqual(picks.Count(p => p.Kind == "upgrade"), 1);
                foreach (var p in picks)
                {
                    var (title, where, text) = RunRules.Describe(r, c, p);
                    Assert.IsNotEmpty(title);
                    Assert.IsNotEmpty(where);
                    Assert.IsNotEmpty(text);
                    if (p.Kind == "module") Assert.IsFalse(r.Modules.Contains(p.Id), "never the module already fitted");
                    if (p.Kind == "card") Assert.IsTrue(FieldBattle.Works(p.Id), $"{p.Id} does nothing on the field");
                    if (p.Kind == "card" && FieldBattle.Order(Silence.Core.Battle.PaperCards.Get(p.Id)) == null)
                        Assert.IsFalse(r.Deck.Any(d => d.Card == p.Id && d.Ship == p.Ship), "a second copy of an ability would be nothing");
                }
                var up = picks.Where(p => p.Kind == "upgrade").ToList();
                Assert.AreEqual(up.Count, up.Select(p => (p.Id, p.Ship)).Distinct().Count(), "one upgrade to a weapon at a time");
            }
        }

        [Test]
        public void AnUpgradeChangesTheWeaponInEveryFightAfter()
        {
            var c = ContentLoader.Load();
            var r = Won(c);
            var before = FieldBattle.Version(r, new DeckCard("lance_volley", 0));
            r.Reward.Picks.Clear();
            foreach (string kind in new[] { "damage", "range", "cool" })
                r.Reward.Picks.Add(new RewardPick { Kind = "upgrade", Id = "lance_volley", Ship = 0, Upgrade = kind });
            Assert.IsNotNull(RunRules.TakeFieldReward(r, c, 5));
            Assert.IsNull(RunRules.TakeFieldReward(r, c, 0));
            Assert.AreEqual(RunPhase.Map, r.Phase);
            Assert.IsNotNull(RunRules.TakeFieldReward(r, c, 0), "only once");
            r.Upgrades.Add(new AbilityUpgrade { Ship = 0, Card = "lance_volley", Kind = "range" });
            r.Upgrades.Add(new AbilityUpgrade { Ship = 0, Card = "lance_volley", Kind = "cool" });
            var after = FieldBattle.Version(r, new DeckCard("lance_volley", 0));
            Assert.AreEqual(before.Weapon.Damage + 1, after.Weapon.Damage);
            Assert.AreEqual(before.Weapon.Range + 2 * OpenMath.Span, after.Weapon.Range);
            Assert.AreEqual(before.Heat - 1, after.Heat);
            StringAssert.StartsWith($"{after.Weapon.Damage} dmg", after.Text, "the text says what it does now");
            StringAssert.Contains("Ignores armor", after.Text);
            Assert.AreEqual(before.Weapon.Damage, FieldBattle.Version(r, new DeckCard("lance_volley", 1)).Weapon.Damage, "only that ship's gun");
            // and the next battle is fought with it
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            if (r.Phase != RunPhase.Battle) return;
            var flag = FieldBattle.Build(r, c).Ships.First(s => s.Flagship);
            Assert.AreEqual(after.Weapon.Range, flag.Abilities.Single(a => a.Name == "Lance Volley").Weapon.Range);
        }

        [Test]
        public void AnUpgradeIsNotOfferedTwiceAndOnlyWhereItFits()
        {
            var c = ContentLoader.Load();
            var r = Won(c);
            var all = RunRules.UpgradeOptions(r);
            Assert.IsTrue(all.Any(p => p.Id == "lance_volley" && p.Upgrade == "damage"));
            Assert.IsFalse(all.Any(p => p.Upgrade == "stacks"), "nothing in the starting fleet burns or ionises");
            Assert.IsFalse(all.Any(p => FieldBattle.Version(r, new DeckCard(p.Id, p.Ship)).Kind != OpenKind.Fire), "only weapons");
            r.Upgrades.Add(new AbilityUpgrade { Ship = 0, Card = "lance_volley", Kind = "damage" });
            Assert.IsFalse(RunRules.UpgradeOptions(r).Any(p => p.Id == "lance_volley" && p.Ship == 0 && p.Upgrade == "damage"));
            r.Deck.Add(new DeckCard("ion_lance", 0));
            Assert.IsTrue(RunRules.UpgradeOptions(r).Any(p => p.Id == "ion_lance" && p.Upgrade == "stacks"));
            r.Upgrades.Add(new AbilityUpgrade { Ship = 0, Card = "ion_lance", Kind = "stacks" });
            var ion = FieldBattle.Version(r, new DeckCard("ion_lance", 0));
            Assert.AreEqual(3, ion.Weapon.Stacks);
            StringAssert.Contains("Ionised 3", ion.Text);
            r.Ships[1].Alive = false;
            Assert.IsFalse(RunRules.UpgradeOptions(r).Any(p => p.Ship == 1), "nothing for a ship that is gone");
        }

        [Test]
        public void ARefitTakenAsAReward_SwapsTheModuleForFree()
        {
            var c = ContentLoader.Load();
            var r = Won(c);
            int scrap = r.Scrap;
            int at = r.Reward.Picks.FindIndex(p => p.Kind == "module");
            var m = c.Module(r.Reward.Picks[at].Id);
            int slot = c.Config.Slots.IndexOf(m.Slot);
            var old = c.Module(r.Modules[slot]);
            Assert.IsNull(RunRules.TakeFieldReward(r, c, at));
            Assert.AreEqual(m.Id, r.Modules[slot]);
            Assert.AreEqual(scrap, r.Scrap, "a refit from salvage costs nothing");
            foreach (string card in m.Cards) Assert.IsTrue(r.Deck.Any(d => d.Card == card && d.Ship == 0), card);
            foreach (string card in old.Cards.Where(x => !m.Cards.Contains(x)))
                Assert.IsFalse(r.Deck.Any(d => d.Card == card && d.Ship == 0), "the old module's " + card + " went with it");
        }

        [Test]
        public void ACardPickJoinsTheDeckAndTakingNothingIsAllowed()
        {
            var c = ContentLoader.Load();
            var r = Won(c);
            int at = r.Reward.Picks.FindIndex(p => p.Kind == "card");
            if (at >= 0)
            {
                var p = r.Reward.Picks[at];
                int had = r.Deck.Count(d => d.Card == p.Id && d.Ship == p.Ship);
                Assert.IsNull(RunRules.TakeFieldReward(r, c, at));
                Assert.AreEqual(had + 1, r.Deck.Count(d => d.Card == p.Id && d.Ship == p.Ship));
            }
            var none = Won(c, 6);
            Assert.IsNull(RunRules.TakeFieldReward(none, c, -1));
            Assert.AreEqual(RunPhase.Map, none.Phase);
            Assert.IsEmpty(none.Upgrades);
        }
    }
}
