using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Hex;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>Edicts of the Prime (the Ascendancy's order for each sector) and the Kessane Drift's own fights.</summary>
    public class EdictTests
    {
        RunContent c;

        [SetUp]
        public void Load() => c = ContentLoader.Load();

        /// <summary>A fresh run under the named Edict, standing at a first-layer fight.</summary>
        RunState Under(string kind, long seed = 4)
        {
            var r = RunRules.NewRun(seed, c);
            r.EdictChoices.Clear();
            r.Edict = new EdictState { Id = c.Edicts.First(e => e.Kind == kind).Id };
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            return r;
        }

        /// <summary>Put the fleet at the gate, which is where an Edict is judged.</summary>
        void ArriveAtGate(RunState r)
        {
            r.Phase = RunPhase.Map;
            var gate = r.Nodes.First(n => n.Kind == NodeKind.Boss);
            r.CurrentNode = r.Nodes.First(n => n.Next.Contains(gate.Id)).Id;
            Assert.IsNull(RunRules.Travel(r, c, gate.Id));
        }

        // ---------------------------------------------------------------- the offer

        [Test]
        public void TheAscendancyIsReadTwoEdictsAndTheConcordNone()
        {
            Assert.GreaterOrEqual(c.Edicts.Count, 6);
            foreach (var e in c.Edicts)
            {
                Assert.IsNotEmpty(e.Decree, e.Id);
                Assert.IsNotEmpty(e.Text, e.Id);
                Assert.IsNotEmpty(RunRules.EdictReward(c, e), $"{e.Id} pays nothing");
                Assert.Contains(e.Kind, new[] { "expend", "no_standoff", "kill_commander", "arrive_first", "austerity", "win_elite", "keep_escort" });
            }
            for (long seed = 1; seed <= 20; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                Assert.AreEqual(2, r.EdictChoices.Count, $"seed {seed}");
                Assert.AreNotEqual(r.EdictChoices[0], r.EdictChoices[1]);
                Assert.IsEmpty(r.Edict.Id);
                if (!r.Nemesis.Hunting) Assert.IsFalse(r.EdictChoices.Any(id => c.Edict(id).Kind == "kill_commander"), "nobody to hunt");
            }
            var concord = RunRules.NewRun(3, ContentLoader.Load(ContentLoader.Concord));
            Assert.AreEqual(0, concord.EdictChoices.Count);
            Assert.IsEmpty(concord.Edict.Id);
        }

        [Test]
        public void AnEdictIsTakenOrItIsChosenForYou()
        {
            var r = RunRules.NewRun(2, c);
            string second = r.EdictChoices[1];
            Assert.IsNotNull(RunRules.AcceptEdict(r, c, 2));
            Assert.IsNull(RunRules.AcceptEdict(r, c, 1));
            Assert.AreEqual(second, r.Edict.Id);
            Assert.AreEqual(0, r.EdictChoices.Count);
            Assert.IsTrue(r.Edict.InForce);

            var hasty = RunRules.NewRun(2, c);
            string first = hasty.EdictChoices[0];
            Assert.IsNull(RunRules.Travel(hasty, c, RunRules.Choices(hasty)[0].Id));
            Assert.AreEqual(first, hasty.Edict.Id, "jumping without choosing takes the first");
        }

        // ---------------------------------------------------------------- each kind

        [Test]
        public void AnAuditOfStoresCountsYardServicesButNotDartsOrBeacons()
        {
            var r = Under("austerity");
            var e = c.Edict(r.Edict.Id);
            r.Phase = RunPhase.Shipyard;
            r.Shop = new ShopState { Active = true };
            r.Scrap = 500;
            r.Flagship.Hull -= 5;
            r.Darts = 0;
            Assert.IsNull(RunRules.Repair(r, c, 0));
            r.Flagship.Hull -= 5;
            Assert.IsNull(RunRules.Repair(r, c, 0));
            Assert.IsNull(RunRules.BuyDart(r, c));
            Assert.IsNull(RunRules.Sabotage(r, c));
            Assert.IsNull(RunRules.LeaveShipyard(r, c));
            Assert.AreEqual(2, r.Edict.Progress);
            Assert.IsTrue(RunRules.EdictObeyed(r, c), $"{e.Amount} are allowed");

            r.Phase = RunPhase.Shipyard;
            r.Shop = new ShopState { Active = true };
            r.Flagship.Hull -= 5;
            Assert.IsNull(RunRules.Repair(r, c, 0));
            RunRules.LeaveShipyard(r, c);
            Assert.IsFalse(RunRules.EdictObeyed(r, c));
        }

        [Test]
        public void EachSectorBringsANewEdictAndTheStateSurvivesASave()
        {
            var r = Under("no_standoff");
            r.Edict.Progress = 3;
            var loaded = RunJson.FromJson(RunJson.ToJson(r));
            Assert.AreEqual(r.Edict.Id, loaded.Edict.Id);
            Assert.AreEqual(3, loaded.Edict.Progress);

            r.Phase = RunPhase.Battle;
            r.CurrentNode = r.Nodes.First(n => n.Kind == NodeKind.Boss).Id;
            r.PendingEncounter = r.Current.Encounter;
            TestRuns.Win(r, c);
            Assert.IsNull(RunRules.EnterNextSector(r, c, 0));
            Assert.AreEqual(2, r.EdictChoices.Count, "a new sector, a new order");
            Assert.IsEmpty(r.Edict.Id);
        }

        // ---------------------------------------------------------------- the Drift's own fights

        [Test]
        public void TheDriftFightsItsOwnBattlesAndTheReefNeverMeetsThem()
        {
            foreach (string id in ContentLoader.Factions)
            {
                var f = ContentLoader.Load(id);
                for (int tier = 0; tier <= 2; tier++)
                    Assert.GreaterOrEqual(f.Encounters.Count(e => e.Tier == tier && e.Sector == 2), 2, $"{id}: the Drift needs fights of its own at tier {tier}");

                for (long seed = 1; seed <= 8; seed++)
                {
                    var r = RunRules.NewRun(seed, f);
                    foreach (var n in r.Nodes.Where(n => n.Kind == NodeKind.Battle || n.Kind == NodeKind.Elite || n.Kind == NodeKind.Nemesis))
                        Assert.LessOrEqual(f.Encounter(n.Encounter).Sector, 1, $"{id} seed {seed}: a Drift fight in the Reef");

                    r.Phase = RunPhase.Battle;
                    r.CurrentNode = r.Nodes.First(n => n.Kind == NodeKind.Boss).Id;
                    r.PendingEncounter = r.Current.Encounter;
                    TestRuns.Win(r, f);
                    Assert.IsNull(RunRules.EnterNextSector(r, f, 0));
                    foreach (var n in r.Nodes.Where(n => n.Kind == NodeKind.Battle || n.Kind == NodeKind.Elite || n.Kind == NodeKind.Nemesis))
                        Assert.AreEqual(2, f.Encounter(n.Encounter).Sector, $"{id} seed {seed}: a Reef fight in the Drift");
                }
            }
        }

    }
}
