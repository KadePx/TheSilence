using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The answers the shipyard screen asks Core for: which ships can take an item, where it goes, what an upgrade changes.</summary>
    public class ShipyardTests
    {
        static RunState AtYard(RunContent c, long seed = 7)
        {
            var r = RunRules.NewRun(seed, c);
            r.Field = true;
            var yard = r.Nodes.First(n => n.Kind == NodeKind.Shipyard);
            r.CurrentNode = r.Nodes.First(n => n.Next.Contains(yard.Id)).Id;
            Assert.IsNull(RunRules.Travel(r, c, yard.Id));
            Assert.AreEqual(RunPhase.Shipyard, r.Phase);
            return r;
        }

        /// <summary>The flagship's large hardpoint and what is on it (both starting flagships carry a large weapon).</summary>
        static (int socket, int item) Large(RunState r, RunContent c)
        {
            int k = Fleet.HullOf(c, r.Flagship).Hardpoints.IndexOf(Fleet.Large);
            Assert.GreaterOrEqual(k, 0, "the flagship has a large hardpoint");
            return (k, r.Flagship.Fit[k]);
        }

        [Test]
        public void EachShipHasRoomForAnItemFreeOnlyBySwappingOrNotAtAll([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var r = AtYard(c);
            var (k, lance) = Large(r, c);
            Assert.GreaterOrEqual(lance, 0, "a large weapon is fitted from the start");

            Assert.AreEqual(Fleet.Room.Swap, Fleet.RoomFor(r, c, 0, Fleet.Large), "the one large hardpoint is taken");
            Assert.AreEqual(Fleet.Room.None, Fleet.RoomFor(r, c, 1, Fleet.Large), "the escort has no large hardpoint");
            var places = Fleet.Places(r, c, "lance_volley");
            Assert.AreEqual(1, places.Count);
            Assert.AreEqual((0, k, lance), places[0], "the only place sends the old weapon to the hold");

            Assert.IsNull(Fleet.Unmount(r, 0, k));
            Assert.AreEqual(Fleet.Room.Free, Fleet.RoomFor(r, c, 0, Fleet.Large));
            Assert.AreEqual((0, k, -1), Fleet.Places(r, c, "lance_volley")[0]);

            r.Flagship.Alive = false;
            Assert.AreEqual(Fleet.Room.None, Fleet.RoomFor(r, c, 0, Fleet.Small), "a lost ship takes nothing");
            Assert.IsFalse(Fleet.Places(r, c, "lance_volley").Any());
        }

        [Test]
        public void AFreeHardpointIsOfferedOnceAndTheSmallestThatFits()
        {
            var c = ContentLoader.Load();
            var r = AtYard(c);
            var hull = Fleet.HullOf(c, r.Flagship);
            for (int k = 0; k < r.Flagship.Fit.Count; k++) Fleet.Unmount(r, 0, k);
            var mine = Fleet.Places(r, c, "seeker_salvo").Where(p => p.ship == 0).ToList();
            Assert.AreEqual(1, mine.Count, "one choice for a ship with room");
            Assert.AreEqual(Fleet.Small, hull.Hardpoints[mine[0].socket], "a small weapon goes on the small hardpoint first");
        }

        [Test]
        public void BuyingAWeaponPutsItOnTheChosenHardpointAndTheOldOneInTheHold([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var r = AtYard(c);
            var (k, old) = Large(r, c);
            r.Shop.Picks.Insert(0, new RewardPick { Kind = "card", Id = "lance_volley", Ship = 0 });
            r.Shop.PickPrices.Insert(0, 40);
            r.Scrap = 30;
            Assert.IsNotNull(RunRules.CheckBuyPick(r, c, 0), "short of scrap");
            r.Scrap = 500;
            Assert.IsNotNull(RunRules.CheckBuyPick(r, c, 0, 1), "the escort has no large hardpoint");
            Assert.IsNull(RunRules.CheckBuyPick(r, c, 0, 0, k));

            Assert.IsNull(RunRules.BuyPick(r, c, 0, 0, k));
            Assert.AreEqual(460, r.Scrap);
            var now = Fleet.Item(r, r.Flagship.Fit[k]);
            Assert.AreEqual("lance_volley", now.Card);
            Assert.AreNotEqual(old, now.Id, "the new one is on the hardpoint");
            Assert.IsTrue(Fleet.Loose(r).Any(i => i.Id == old), "the old one waits in the hold");
        }

        [Test]
        public void AWeaponNoShipCanCarryIsNotSold()
        {
            var c = ContentLoader.Load();
            var r = AtYard(c);
            r.Shop.Picks.Insert(0, new RewardPick { Kind = "card", Id = "lance_volley", Ship = 0 });
            r.Shop.PickPrices.Insert(0, 40);
            r.Scrap = 500;
            r.Flagship.Alive = false;
            StringAssert.Contains("large", RunRules.CheckBuyPick(r, c, 0));
            Assert.IsNotNull(RunRules.BuyPick(r, c, 0));
            Assert.AreEqual(500, r.Scrap, "nothing paid");
        }

        [Test]
        public void AnUpgradeSaysWhatChangesBeforeAndAfter()
        {
            var c = ContentLoader.Load();
            var r = AtYard(c);
            var (_, lance) = Large(r, c);
            var item = Fleet.Item(r, lance);
            int dmg = Fleet.Ability(item).Weapon.Damage;
            var step = RunRules.UpgradeStep(r, new RewardPick { Kind = "upgrade", Id = item.Card, Ship = 0, Item = item.Id, Upgrade = "damage" });
            Assert.IsTrue(step.HasValue);
            Assert.AreEqual(("Damage", dmg.ToString(), (dmg + 1).ToString()), step.Value);
            var range = RunRules.UpgradeStep(r, new RewardPick { Kind = "upgrade", Id = item.Card, Ship = 0, Item = item.Id, Upgrade = "range" });
            Assert.AreEqual(int.Parse(range.Value.before) + 2, int.Parse(range.Value.after), "two spans more");
            Assert.IsNull(RunRules.UpgradeStep(r, new RewardPick { Kind = "card", Id = item.Card }));
            Assert.IsEmpty(item.Upgrades, "looking changes nothing");
        }

        [Test]
        public void ANewHullComparesWithTheShipsOfTheFleet([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var r = AtYard(c);
            foreach (var hull in c.Hulls.Where(h => h.Sale))
            {
                var s = RunRules.HullStats(hull);
                Assert.AreEqual(UnitLibrary.Get(hull.Unit).Hull, s.hull, hull.Id);
                Assert.AreEqual(2, s.actions, "a new ship is never the flagship");
                Assert.GreaterOrEqual(s.speed, 2);
            }
            Assert.AreEqual(3, RunRules.ShipStats(r, c, 0).actions, "the flagship has an action more");
            Assert.AreEqual(r.Flagship.MaxHull, RunRules.ShipStats(r, c, 0).hull);
            Assert.AreEqual(2, RunRules.ShipStats(r, c, 1).actions);
        }
    }
}
