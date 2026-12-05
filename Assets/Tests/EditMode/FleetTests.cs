using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The fleet on a field run: hulls with hardpoints, and a hold of weapons and systems fitted to them.</summary>
    public class FleetTests
    {
        static RunState FieldRun(RunContent c, long seed = 3)
        {
            var r = RunRules.NewRun(seed, c);
            r.Field = true;
            return r;
        }

        [Test]
        public void ANewRunGivesEachShipAHullWithItsWeaponsFitted([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var r = FieldRun(c);
            Assert.AreEqual(faction == "concord" ? "long_promise" : "sentence", r.Flagship.HullId);
            Assert.AreEqual(faction == "concord" ? "skiff" : "blade", r.Escort.HullId);
            Assert.IsEmpty(Fleet.Loose(r), "everything the starting fleet has is fitted");
            foreach (var (ship, socket, item) in Fleet.Fitted(r))
                Assert.IsTrue(Fleet.Fits(Fleet.SizeOf(item.Card), Fleet.HullOf(c, r.Ships[ship]).Hardpoints[socket]), item.Card);
            Assert.IsFalse(r.Hold.Any(i => i.Card == "burn" || i.Card == "hard_about" || i.Card == "come_about" || i.Card == "brace"), "manoeuvres belong to the hull");
            Assert.IsFalse(r.Hold.Any(i => FieldBattle.Order(Silence.Core.Battle.PaperCards.Get(i.Card)) != null), "orders stay in the deck");
            Assert.IsTrue(Fleet.Fitted(r).Any(f => f.ship == 1 && f.item.Card == "seeker_salvo"), "the escort's seeker salvo");
            Assert.AreEqual(r.Hold.Count, r.Hold.Select(i => i.Id).Distinct().Count());
        }

        [Test]
        public void SizesDecideWhatFitsWhere()
        {
            Assert.IsTrue(Fleet.Fits(Fleet.Small, Fleet.Large));
            Assert.IsTrue(Fleet.Fits(Fleet.Medium, Fleet.Medium));
            Assert.IsFalse(Fleet.Fits(Fleet.Large, Fleet.Medium));
            Assert.IsFalse(Fleet.Fits(Fleet.Small, Fleet.System));
            Assert.IsFalse(Fleet.Fits(Fleet.System, Fleet.Large));
            Assert.AreEqual(Fleet.Large, Fleet.SizeOf("lance_volley"));
            Assert.AreEqual(Fleet.Medium, Fleet.SizeOf("broadside_battery"));
            Assert.AreEqual(Fleet.Small, Fleet.SizeOf("seeker_salvo"));
            Assert.AreEqual(Fleet.System, Fleet.SizeOf("vent_plasma"));
            Assert.IsNull(Fleet.SizeOf("hard_about"));
            Assert.IsNull(Fleet.SizeOf("hull_breach"), "junk is no item");
        }

        [Test]
        public void TheBattleGivesAShipWhatIsFittedToItAndNothingFromTheHold()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            var lance = Fleet.Fitted(r).First(f => f.item.Card == "lance_volley");
            var b = FieldBattle.Build(r, c);
            Assert.IsTrue(b.Ships[0].Abilities.Any(a => a.Name == "Lance Volley"));
            Assert.IsTrue(b.Ships[0].Abilities.Any(a => a.Name == "Hard About"), "the hull's own manoeuvre");
            Assert.IsTrue(b.Ships[0].Abilities.Any(a => a.Kind == OpenKind.Guard));

            Assert.IsNull(Fleet.Unmount(r, lance.ship, lance.socket));
            Assert.AreEqual(1, Fleet.Loose(r).Count);
            b = FieldBattle.Build(r, c);
            Assert.IsFalse(b.Ships[0].Abilities.Any(a => a.Name == "Lance Volley"), "in the hold it does nothing");

            // the escort has no large hardpoint; the flagship takes it back
            Assert.IsNotNull(Fleet.Mount(r, c, lance.item.Id, 1, 0));
            Assert.IsNull(Fleet.Mount(r, c, lance.item.Id, 0, lance.socket));
            Assert.IsEmpty(Fleet.Loose(r));
            Assert.IsTrue(FieldBattle.Build(r, c).Ships[0].Abilities.Any(a => a.Name == "Lance Volley"));
        }

        [Test]
        public void MountingOverAFittedItemSendsItToTheHold()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            var guns = Fleet.Fitted(r).First(f => f.ship == 1 && f.item.Card == "escort_guns");
            var seeker = Fleet.Fitted(r).First(f => f.ship == 1 && f.item.Card == "seeker_salvo");
            var extra = Fleet.Add(r, c, "plasma_projector", 1);
            Assert.AreNotEqual(1, Fleet.Where(r, extra.Id).ship, "the escort's small hardpoints are full");
            Assert.IsNull(Fleet.Mount(r, c, extra.Id, 1, guns.socket));
            Assert.AreEqual((1, guns.socket), Fleet.Where(r, extra.Id));
            Assert.AreEqual(-1, Fleet.Where(r, guns.item.Id).ship, "the guns went back to the hold");
            Assert.AreEqual(1, Fleet.Where(r, seeker.item.Id).ship);
        }

        [Test]
        public void UpgradesLiveOnTheItemUpToMkThree()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            var lance = Fleet.Fitted(r).First(f => f.item.Card == "lance_volley").item;
            int before = Fleet.Ability(lance).Weapon.Damage;
            var opts = RunRules.UpgradeOptions(r).Where(o => o.Item == lance.Id).ToList();
            Assert.IsTrue(opts.Any(o => o.Upgrade == "damage") && opts.Any(o => o.Upgrade == "range"));
            lance.Upgrades.Add("damage");
            Assert.AreEqual("Mk II", Fleet.Mark(lance));
            Assert.AreEqual(before + 1, Fleet.Ability(lance).Weapon.Damage);
            lance.Upgrades.Add("range");
            Assert.AreEqual("Mk III", Fleet.Mark(lance));
            Assert.IsFalse(RunRules.UpgradeOptions(r).Any(o => o.Item == lance.Id), "Mk III takes no more");

            // the upgrade follows the item to another ship
            Assert.IsNull(Fleet.Unmount(r, 0, Fleet.Where(r, lance.Id).socket));
            Assert.AreEqual(before + 1, Fleet.Ability(lance).Weapon.Damage);
        }

        [Test]
        public void ARewardAbilityJoinsTheHoldAndIsFittedWhereThereIsRoom()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            r.Phase = RunPhase.Reward;
            r.Reward.Active = true;
            r.Reward.Picks.Add(new RewardPick { Kind = "card", Id = "flak_lattice", Ship = 1 });
            int deck = r.Deck.Count;
            Assert.IsNull(RunRules.TakeFieldReward(r, c, 0));
            Assert.AreEqual(deck, r.Deck.Count, "not a deck card on the field");
            var flak = r.Hold.Single(i => i.Card == "flak_lattice");
            Assert.AreEqual(1, Fleet.Where(r, flak.Id).ship, "the escort's system hardpoint");
        }

        [Test]
        public void AnOldSaveGetsHullsAndItsUpgradesMoveOntoItems()
        {
            var c = ContentLoader.Load();
            var r = FieldRun(c);
            foreach (var s in r.Ships) { s.HullId = ""; s.Fit.Clear(); }
            r.Hold.Clear();
            r.NextItem = 0;
            r.Upgrades.Add(new AbilityUpgrade { Ship = 0, Card = "lance_volley", Kind = "damage" });
            var json = RunJson.ToJson(r);
            var back = RunJson.FromJson(json);
            Fleet.Ensure(back, c);
            Assert.AreEqual("sentence", back.Flagship.HullId);
            var lance = back.Hold.Single(i => i.Card == "lance_volley");
            CollectionAssert.AreEqual(new[] { "damage" }, lance.Upgrades);
            var again = RunJson.FromJson(RunJson.ToJson(back));
            Assert.AreEqual(back.Hold.Count, again.Hold.Count, "the hold survives a save");
            CollectionAssert.AreEqual(back.Flagship.Fit, again.Flagship.Fit);
        }
    }
}
