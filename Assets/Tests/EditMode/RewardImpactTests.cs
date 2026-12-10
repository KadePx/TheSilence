using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>An offer said in numbers (<see cref="RewardImpact"/>): each kind of upgrade, a refit and an order give the right before and after.</summary>
    public class RewardImpactTests
    {
        static RunState FieldRun(RunContent c)
        {
            var r = RunRules.NewRun(5, c);
            r.Field = true;
            Fleet.Ensure(r, c);
            return r;
        }

        /// <summary>A loose item of this card in the hold, upgraded already by <paramref name="taken"/>.</summary>
        static ItemState Item(RunState r, string card, params string[] taken)
        {
            var item = new ItemState { Id = r.NextItem++, Card = card };
            item.Upgrades.AddRange(taken);
            r.Hold.Add(item);
            return item;
        }

        static StatChange Only(RunState r, RunContent c, ItemState item, string upgrade, int ship = 0)
        {
            var impact = RewardImpact.Of(r, c, new RewardPick { Kind = "upgrade", Id = item.Card, Ship = ship, Item = item.Id, Upgrade = upgrade });
            Assert.AreEqual(ship, impact.Ship);
            Assert.AreEqual(r.Ships[ship].Name, impact.ShipName, "the plate names the ship that gains it");
            Assert.AreEqual(1, impact.Lines.Count);
            var line = impact.Lines[0];
            Assert.AreEqual(line.From, line.To, "an upgrade keeps the ability's name");
            Assert.AreEqual(1, line.Changes.Count, $"{item.Card} {upgrade}: {string.Join(", ", line.Changes)}");
            return line.Changes[0];
        }

        [Test]
        public void ADamageUpgradeAddsOneDamage()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            var gun = Item(r, "plasma_projector");
            var s = Only(r, c, gun, "damage");
            Assert.AreEqual(("damage", 3, 4), (s.Stat, s.Before, s.After));
            Assert.AreEqual("dmg 3 to 4", s.ToString());
            // on top of an upgrade already taken
            var twice = Item(r, "plasma_projector", "damage");
            s = Only(r, c, twice, "range");
            Assert.AreEqual(("range", 10000, 12000), (s.Stat, s.Before, s.After));
            Assert.AreEqual("range 10 to 12", s.ToString());
        }

        [Test]
        public void AnIonGunsDamageIsTheShieldsItTakesOff()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            var s = Only(r, c, Item(r, "ion_cannon"), "damage");
            Assert.AreEqual(("strip", 6, 8), (s.Stat, s.Before, s.After));
            s = Only(r, c, Item(r, "ion_cannon"), "stacks");
            Assert.AreEqual(("ionised", 2, 3), (s.Stat, s.Before, s.After));
        }

        [Test]
        public void StacksHeatShieldsRepairReachAndRestEachChangeTheirOwnNumber()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            var s = Only(r, c, Item(r, "plasma_projector"), "stacks");
            Assert.AreEqual(("burning", 2, 3), (s.Stat, s.Before, s.After));
            s = Only(r, c, Item(r, "plasma_projector"), "cool");
            Assert.AreEqual(("heat", 2, 1), (s.Stat, s.Before, s.After));
            Assert.AreEqual("Heat 2 to 1", s.ToString());
            s = Only(r, c, Item(r, "ring_shield"), "amount");
            Assert.AreEqual(("shields", 3, 4), (s.Stat, s.Before, s.After));
            s = Only(r, c, Item(r, "patch_crews"), "amount");
            Assert.AreEqual(("repair", 4, 5), (s.Stat, s.Before, s.After));
            s = Only(r, c, Item(r, "patch_crews"), "reach");
            Assert.AreEqual(("reach", 8000, 10000), (s.Stat, s.Before, s.After));
            s = Only(r, c, Item(r, "patch_crews"), "quick");
            Assert.AreEqual(("rest", 2, 1), (s.Stat, s.Before, s.After));
            s = Only(r, c, Item(r, "vent_plasma"), "amount");
            Assert.AreEqual(("vent", 3, 4), (s.Stat, s.Before, s.After));
            s = Only(r, c, Item(r, "flak_lattice"), "amount");
            Assert.AreEqual(("flak", 3, 4), (s.Stat, s.Before, s.After));
        }

        [Test]
        public void EveryUpgradeOfferedChangesExactlyTheNumberItNames([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var r = FieldRun(c);
            var offers = RunRules.UpgradeOptions(r);
            Assert.IsNotEmpty(offers);
            foreach (var p in offers)
            {
                var impact = RewardImpact.Of(r, c, p);
                Assert.AreEqual(1, impact.Lines.Count, $"{p.Id} {p.Upgrade}");
                Assert.AreEqual(1, impact.Lines[0].Changes.Count, $"{p.Id} {p.Upgrade}: {string.Join(", ", impact.Lines[0].Changes)}");
                var s = impact.Lines[0].Changes[0];
                Assert.AreNotEqual(s.Before, s.After);
                Assert.AreEqual(r.Ships[p.Ship].Name, impact.ShipName);
            }
        }

        [Test]
        public void ARefitComparesTheWeaponsItSwaps([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var r = FieldRun(c);
            int swaps = 0;
            for (int slot = 0; slot < c.Config.Slots.Count && slot < r.Modules.Count; slot++)
            {
                var old = c.Module(r.Modules[slot]);
                foreach (var m in c.Modules.Where(m => m.Slot == c.Config.Slots[slot] && m.Id != old.Id))
                {
                    var impact = RewardImpact.Of(r, c, new RewardPick { Kind = "module", Id = m.Id, Ship = RunRules.FlagshipIndex });
                    Assert.AreEqual(RunRules.FlagshipIndex, impact.Ship);
                    Assert.AreEqual(r.Flagship.Name, impact.ShipName);
                    foreach (var line in impact.Lines.Where(l => l.From != l.To))
                    {
                        var before = old.Cards.Select(id => FieldBattle.Version(PaperCards.Get(id))).FirstOrDefault(a => a != null && a.Name == line.From);
                        var after = m.Cards.Select(id => FieldBattle.Version(PaperCards.Get(id))).FirstOrDefault(a => a != null && a.Name == line.To);
                        if (line.From != "") Assert.IsNotNull(before, $"{line.From} comes off with {old.Id}");
                        if (line.To != "") Assert.IsNotNull(after, $"{line.To} comes with {m.Id}");
                        foreach (var s in line.Changes)
                        {
                            Assert.AreEqual(RewardImpact.Stats(before).Find(x => x.Stat == s.Stat)?.After ?? 0, s.Before, $"{m.Id}: {s}");
                            Assert.AreEqual(RewardImpact.Stats(after).Find(x => x.Stat == s.Stat)?.After ?? 0, s.After, $"{m.Id}: {s}");
                        }
                        if (line.From != "" && line.To != "") swaps++;
                    }
                    var hull = impact.Lines.SelectMany(l => l.Changes).FirstOrDefault(s => s.Stat == "maxhull");
                    if (m.Hull != old.Hull)
                    {
                        Assert.IsNotNull(hull, $"{m.Id} changes the flagship's hull");
                        Assert.AreEqual((r.Flagship.MaxHull, r.Flagship.MaxHull + m.Hull - old.Hull), (hull.Before, hull.After));
                    }
                    else Assert.IsNull(hull);
                }
            }
            Assert.Greater(swaps, 0, "some refit swaps one weapon for another");
        }

        [Test]
        public void TwoWeaponsAreComparedNumberByNumber()
        {
            var lance = OpenContent.IonCannon();
            var plasma = OpenContent.PlasmaProjector();
            var changes = RewardImpact.Compare(lance, plasma);
            Assert.AreEqual((6, 0), Pair(changes, "strip"));
            Assert.AreEqual((0, 3), Pair(changes, "damage"));
            Assert.AreEqual((16000, 10000), Pair(changes, "range"));
            Assert.AreEqual((2, 0), Pair(changes, "ionised"));
            Assert.AreEqual((0, 2), Pair(changes, "burning"));
            Assert.AreEqual((1, 2), Pair(changes, "heat"));
            Assert.IsEmpty(RewardImpact.Compare(plasma, OpenContent.PlasmaProjector()), "the same weapon changes nothing");
        }

        static (int, int) Pair(System.Collections.Generic.List<StatChange> changes, string stat)
        {
            var s = changes.Find(x => x.Stat == stat);
            Assert.IsNotNull(s, stat);
            return (s.Before, s.After);
        }

        [Test]
        public void ASecondCopyOfAnOrderRestsLessThenCostsLess()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            r.Deck.RemoveAll(d => FieldBattle.Order(PaperCards.Get(d.Card))?.Name == "Concentrate Fire");
            var pick = new RewardPick { Kind = "card", Id = "spotter_data", Ship = 0 };
            var impact = RewardImpact.Of(r, c, pick);
            Assert.AreEqual(-1, impact.Ship, "an order is the whole fleet's");
            var s = impact.Lines.Single().Changes.Single();
            Assert.AreEqual(("rest", 1, 0), (s.Stat, s.Before, s.After));
            // with that copy taken, the next one costs a command less
            r.Deck.Add(new DeckCard("spotter_data", 0));
            s = RewardImpact.Of(r, c, pick).Lines.Single().Changes.Single();
            Assert.AreEqual(("command", 1, 0), (s.Stat, s.Before, s.After));
        }

        [Test]
        public void ANewAbilityOrAPrizeShipHasNothingToCompare()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            Assert.IsEmpty(RewardImpact.Of(r, c, new RewardPick { Kind = "card", Id = "ion_cannon", Ship = 0 }).Lines);
            Assert.IsEmpty(RewardImpact.Of(r, c, new RewardPick { Kind = "ship", Id = c.Hulls[0].Id, Ship = -1 }).Lines);
        }

        [Test]
        public void SpansAreWrittenWithOneDecimalWhenNotWhole()
        {
            Assert.AreEqual("range 10.5 to 12.5", new StatChange { Label = "range", Before = 10500, After = 12500, Scale = 1000 }.ToString());
        }
    }
}
