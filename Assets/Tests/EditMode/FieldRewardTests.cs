using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>What a won battle offers on a field run: upgrades to the fleet's weapons, an order or a new ability.</summary>
    public class FieldRewardTests
    {
        /// <summary>A won first fight, on a node with no spoil (R10's spoils are tested in SpoilTests), so the reward has its plain shape.</summary>
        static RunState Won(RunContent c, long seed = 5)
        {
            var r = RunRules.NewRun(seed, c);
            r.Field = true;
            RunRules.Choices(r)[0].Spoil = "";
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
        public void AFieldVictoryOffersACardAndAnUpgrade([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            for (long seed = 1; seed <= 12; seed++)
            {
                var r = Won(c, seed);
                var picks = r.Reward.Picks;
                Assert.IsEmpty(r.Reward.Cards, "no hex card rewards on the field");
                Assert.AreEqual(c.Config.RewardCards, picks.Count, $"seed {seed}");
                Assert.AreEqual(0, picks.Count(p => p.Kind == "module"), "no refits from salvage: those are the yards' business");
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
                        Assert.IsFalse(Fleet.IsItem(p.Id) ? Fleet.Has(r, p.Id) : r.Deck.Any(d => d.Card == p.Id && d.Ship == p.Ship), "a second copy of an ability would be nothing");
                }
                var up = picks.Where(p => p.Kind == "upgrade").ToList();
                Assert.IsTrue(up.Any(p => p.Upgrade == "damage" || p.Upgrade == "range" || p.Upgrade == "stacks"), "always one upgrade to a weapon");
                Assert.AreEqual(up.Count, up.Select(p => (p.Id, p.Ship)).Distinct().Count(), "one upgrade to a weapon at a time");
            }
        }

        [Test]
        public void AFleetOrderIsOfferedOnlyWhenNoNewAbilityIsLeft([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            bool IsOrder(string id) => FieldBattle.Order(Silence.Core.Battle.PaperCards.Get(id)) != null;
            for (long seed = 1; seed <= 20; seed++)
            {
                var r = Won(c, seed);
                var card = r.Reward.Picks.Find(p => p.Kind == "card");
                if (card == null || !IsOrder(card.Id)) continue;
                // an order was offered: every ability in the pool that works on the field must already be in the fleet
                foreach (var x in c.Rewards.Where(x => FieldBattle.Works(x.Card) && !IsOrder(x.Card)))
                {
                    if (x.Ship >= 0 && x.Ship < r.Ships.Count && !r.Ships[x.Ship].Alive) continue;
                    if (!string.IsNullOrEmpty(x.RequiresModule) && !r.Modules.Contains(x.RequiresModule)) continue;
                    bool held = Fleet.IsItem(x.Card) ? Fleet.Has(r, x.Card) : r.Deck.Any(d => d.Card == x.Card && d.Ship == x.Ship);
                    Assert.IsTrue(held, $"{faction} seed {seed}: offered the order {card.Id} while {x.Card} was still new");
                }
            }
        }

        [Test]
        public void AnUpgradeChangesTheWeaponInEveryFightAfter()
        {
            var c = ContentLoader.Load();
            var r = Won(c);
            var lance = Fleet.Fitted(r).First(f => f.item.Card == "lance_volley").item;
            var before = Fleet.Ability(lance, false);
            r.Reward.Picks.Clear();
            foreach (string kind in new[] { "damage", "range" })
                r.Reward.Picks.Add(new RewardPick { Kind = "upgrade", Id = "lance_volley", Ship = 0, Item = lance.Id, Upgrade = kind });
            Assert.IsNotNull(RunRules.TakeFieldReward(r, c, 5));
            Assert.IsNull(RunRules.TakeFieldReward(r, c, 0));
            Assert.AreEqual(RunPhase.Map, r.Phase);
            Assert.IsNotNull(RunRules.TakeFieldReward(r, c, 0), "only once");
            CollectionAssert.AreEqual(new[] { "damage" }, lance.Upgrades);
            lance.Upgrades.Add("range");
            var after = Fleet.Ability(lance);
            Assert.AreEqual(before.Weapon.Damage + 1, after.Weapon.Damage);
            Assert.AreEqual(before.Weapon.Range + 2 * OpenMath.Span, after.Weapon.Range);
            StringAssert.StartsWith($"{after.Weapon.Damage} dmg", after.Text, "the text says what it does now");
            StringAssert.Contains("Ignores armor", after.Text);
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
            var lance = Fleet.Fitted(r).First(f => f.item.Card == "lance_volley").item;
            Assert.IsTrue(all.Any(p => p.Item == lance.Id && p.Upgrade == "damage"));
            Assert.IsFalse(all.Any(p => p.Upgrade == "stacks"), "nothing in the starting fleet burns or ionises");
            Assert.IsFalse(all.Any(p => FieldBattle.Order(Silence.Core.Battle.PaperCards.Get(p.Id)) != null), "orders are not upgraded");
            Assert.IsFalse(all.Any(p => (p.Upgrade == "damage" || p.Upgrade == "range") && Fleet.Ability(Fleet.Item(r, p.Item)).Kind != OpenKind.Fire), "damage and range are for weapons");
            lance.Upgrades.Add("damage");
            Assert.IsFalse(RunRules.UpgradeOptions(r).Any(p => p.Item == lance.Id && p.Upgrade == "damage"));
            var ion = Fleet.Add(r, c, "ion_lance", 0);
            Assert.AreEqual(-1, Fleet.Where(r, ion.Id).ship, "no medium hardpoint free: it waits in the hold");
            Assert.IsFalse(RunRules.UpgradeOptions(r).Any(p => p.Item == ion.Id), "only what a ship carries is upgraded");
            Assert.IsNull(Fleet.Mount(r, c, ion.Id, 0, 1));
            Assert.IsTrue(RunRules.UpgradeOptions(r).Any(p => p.Item == ion.Id && p.Upgrade == "stacks"));
            ion.Upgrades.Add("stacks");
            var v = Fleet.Ability(ion);
            Assert.AreEqual(3, v.Weapon.Stacks);
            StringAssert.Contains("Ionised 3", v.Text);
            r.Ships[1].Alive = false;
            Assert.IsFalse(RunRules.UpgradeOptions(r).Any(p => p.Ship == 1), "nothing for a ship that is gone");
        }
        [Test]
        public void ARefitTakenAsAReward_SwapsTheModuleForFree()
        {
            var c = ContentLoader.Load();
            var r = Won(c);
            int scrap = r.Scrap;
            // battles no longer offer refits (R10), but a module pick still fits for free when one is on offer
            var m = c.Modules.First(x => x.Slot == c.Config.Slots[0] && x.Id != r.Modules[0] && RunRules.WorksOnField(x));
            r.Reward.Picks.Insert(0, new RewardPick { Kind = "module", Id = m.Id, Ship = 0 });
            int at = 0;
            int slot = c.Config.Slots.IndexOf(m.Slot);
            var old = c.Module(r.Modules[slot]);
            Assert.IsNull(RunRules.TakeFieldReward(r, c, at));
            Assert.AreEqual(m.Id, r.Modules[slot]);
            Assert.AreEqual(scrap, r.Scrap, "a refit from salvage costs nothing");
            foreach (string card in m.Cards) Assert.IsTrue(r.Deck.Any(d => d.Card == card && d.Ship == 0), card);
            foreach (string card in old.Cards.Where(x => !m.Cards.Contains(x)))
                Assert.IsFalse(r.Deck.Any(d => d.Card == card && d.Ship == 0), "the old module's " + card + " went with it");
            foreach (string card in m.Cards.Where(Fleet.IsItem)) Assert.IsTrue(Fleet.Has(r, card), "the refit's " + card + " joined the hold");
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
                int had = r.Deck.Count(d => d.Card == p.Id && d.Ship == p.Ship) + r.Hold.Count(i => i.Card == p.Id);
                Assert.IsNull(RunRules.TakeFieldReward(r, c, at));
                Assert.AreEqual(had + 1, r.Deck.Count(d => d.Card == p.Id && d.Ship == p.Ship) + r.Hold.Count(i => i.Card == p.Id));
            }
            var none = Won(c, 6);
            Assert.IsNull(RunRules.TakeFieldReward(none, c, -1));
            Assert.AreEqual(RunPhase.Map, none.Phase);
            Assert.IsEmpty(none.Upgrades);
            Assert.IsFalse(none.Hold.Any(i => i.Upgrades.Count > 0));
        }

        [Test]
        public void AbilitiesThatAreNotWeaponsCanBeUpgradedToo()
        {
            var c = ContentLoader.Load();
            var r = Won(c);
            var patch = Fleet.Add(r, c, "patch_crews", 0);
            var flak = Fleet.Add(r, c, "flak_lattice", 0);
            Assert.GreaterOrEqual(Fleet.Where(r, patch.Id).ship, 0);
            Assert.GreaterOrEqual(Fleet.Where(r, flak.Id).ship, 0);
            var options = RunRules.UpgradeOptions(r);
            Assert.IsTrue(options.Any(p => p.Item == patch.Id && p.Upgrade == "amount"));
            Assert.IsTrue(options.Any(p => p.Item == patch.Id && p.Upgrade == "quick"), "a two-turn rest can be shortened");
            Assert.IsTrue(options.Any(p => p.Item == flak.Id && p.Upgrade == "reach"));
            Assert.IsFalse(options.Any(p => p.Item == flak.Id && p.Upgrade == "quick"), "a one-turn rest cannot");
            Assert.IsFalse(options.Any(p => p.Item == patch.Id && p.Upgrade == "damage"), "damage is for weapons");
            foreach (var p in options) Assert.IsNotEmpty(RunRules.Describe(r, c, p).text);
            var before = Fleet.Ability(patch);
            patch.Upgrades.Add("amount");
            patch.Upgrades.Add("reach");
            var after = Fleet.Ability(patch);
            Assert.AreEqual(before.Amount + 1, after.Amount);
            Assert.AreEqual(before.Reach + 2 * OpenMath.Span, after.Reach);
            StringAssert.Contains($"Mend {after.Amount} hull", after.Text);
            StringAssert.Contains($"within {after.Reach / 1000} spans", after.Text);
            Assert.IsFalse(RunRules.UpgradeOptions(r).Any(p => p.Item == patch.Id), "Mk III");
        }
        [Test]
        public void AFieldShipyardSellsAbilitiesAndUpgradesNotHexCards([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var r = RunRules.NewRun(7, c);
            r.Field = true;
            var yard = r.Nodes.First(n => n.Kind == NodeKind.Shipyard);
            r.CurrentNode = r.Nodes.First(n => n.Next.Contains(yard.Id)).Id;
            Assert.IsNull(RunRules.Travel(r, c, yard.Id));
            Assert.AreEqual(RunPhase.Shipyard, r.Phase);
            Assert.IsEmpty(r.Shop.Cards, "no hex cards for sale on the field");
            Assert.AreEqual(4, r.Shop.Picks.Count(p => p.Kind != "ship"), "two abilities or orders and two upgrades, and a hull");
            Assert.AreEqual(r.Shop.Picks.Count, r.Shop.PickPrices.Count);
            Assert.GreaterOrEqual(r.Shop.Picks.Count(p => p.Kind == "upgrade"), 2);
            int up = r.Shop.Picks.FindIndex(p => p.Kind == "upgrade");
            r.Scrap = 10;
            Assert.IsNotNull(RunRules.BuyPick(r, c, up), "not without the scrap");
            r.Scrap = 200;
            Assert.IsNull(RunRules.BuyPick(r, c, up));
            Assert.AreEqual(200 - c.Config.UpgradeCost, r.Scrap);
            Assert.AreEqual(1, r.Hold.Sum(i => i.Upgrades.Count));
            Assert.AreEqual(3, r.Shop.Picks.Count(p => p.Kind != "ship"));
            Assert.AreEqual(1, r.Shop.Purchases, "it takes dock time like any service");
            int card = r.Shop.Picks.FindIndex(p => p.Kind == "card");
            if (card >= 0)
            {
                int deck = r.Deck.Count + r.Hold.Count;
                Assert.IsNull(RunRules.BuyPick(r, c, card));
                Assert.AreEqual(deck + 1, r.Deck.Count + r.Hold.Count, "an order joins the deck, an ability the hold");
            }
        }
    }
}
