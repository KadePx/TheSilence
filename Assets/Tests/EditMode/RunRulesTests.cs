using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>M2: the run loop. Content from data, map, travel, battles in and out, rewards, events, shipyard, saves.</summary>
    public class RunRulesTests
    {
        RunContent c;

        [SetUp]
        public void Load() => c = ContentLoader.Load();

        RunState AtFirstBattle(long seed = 5)
        {
            var r = RunRules.NewRun(seed, c);
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            Assert.AreEqual(RunPhase.Battle, r.Phase);
            return r;
        }

        /// <summary>Walk the map, winning fights instantly, until a node of the wanted kind is entered.</summary>
        RunState Reach(NodeKind kind, long firstSeed = 1)
        {
            for (long seed = firstSeed; seed < firstSeed + 200; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                for (int guard = 0; guard < 60 && r.Phase != RunPhase.Over; guard++)
                {
                    switch (r.Phase)
                    {
                        case RunPhase.Map:
                        {
                            var options = RunRules.Choices(r);
                            var next = options.FirstOrDefault(n => n.Kind == kind) ?? options[0];
                            RunRules.Travel(r, c, next.Id);
                            if (next.Kind == kind) return r;
                            break;
                        }
                        case RunPhase.Battle:
                        {
                            TestRuns.Win(r, c);
                            break;
                        }
                        case RunPhase.Reward: if (r.Reward.RelicChoices.Count > 0) RunRules.ChooseRelic(r, c, 0); RunRules.TakeFieldReward(r, c, -1); break;
                        case RunPhase.Event: RunRules.ChooseEvent(r, c, c.Event(r.EventId).Choices.Count - 1); break;
                        case RunPhase.EventResult: RunRules.CloseEvent(r); break;
                        case RunPhase.Shipyard: RunRules.LeaveShipyard(r, c); break;
                    }
                }
            }
            Assert.Fail($"no run reached a {kind} node");
            return null;
        }

        // ---------------------------------------------------------------- content

        [Test]
        public void ContentLoadsAndEveryReferenceResolves()
        {
            Assert.GreaterOrEqual(c.Events.Count, 5, "M2 asks for 5 written events");
            for (int sector = 1; sector <= c.Config.Sectors; sector++)
                Assert.GreaterOrEqual(c.Encounters.Count(e => e.Tier == 3 && System.Math.Max(1, e.Sector) == sector), 1, $"a gate fight for sector {sector}");
            foreach (int tier in new[] { 0, 1, 2 }) Assert.GreaterOrEqual(c.Encounters.Count(e => e.Tier == tier), 2, $"tier {tier}");

            foreach (var e in c.Encounters)
            {
                if (e.Boss == "") Assert.IsNotEmpty(e.Units, e.Id); // a boss can be the whole fight
                foreach (var u in e.Units.Concat(e.Reinforcements))
                {
                    Assert.DoesNotThrow(() => UnitLibrary.Get(u.Unit), $"{e.Id}: {u.Unit}");
                    Assert.IsTrue(u.Col >= 2 && u.Col <= 8 && u.Row >= 0 && u.Row <= 6, $"{e.Id}: {u.Unit} on the board, clear of the player's edge");
                }
                Assert.AreEqual(e.Units.Count + e.Reinforcements.Count, e.Units.Concat(e.Reinforcements).Select(u => (u.Col, u.Row)).Distinct().Count(), $"{e.Id}: no shared hexes");
            }
            foreach (var m in c.Modules)
            {
                Assert.Contains(m.Slot, c.Config.Slots);
                foreach (string card in m.Cards) Assert.DoesNotThrow(() => PaperCards.Get(card), $"{m.Id}: {card}");
            }
            foreach (string slot in c.Config.Slots) Assert.GreaterOrEqual(c.Modules.Count(m => m.Slot == slot), 2, $"{slot} has a refit option");
            foreach (var x in c.Rewards) Assert.DoesNotThrow(() => PaperCards.Get(x.Card));
            foreach (var x in c.Config.StarterCards) Assert.DoesNotThrow(() => PaperCards.Get(x.Card));
            foreach (var ev in c.Events)
            {
                Assert.GreaterOrEqual(ev.Choices.Count, 2, ev.Id);
                Assert.IsNotEmpty(ev.Body, ev.Id);
                foreach (var o in ev.Choices.SelectMany(ch => ch.Outcomes))
                {
                    if (o.Kind == OutcomeKind.AddCard || o.Kind == OutcomeKind.AddJunk) Assert.DoesNotThrow(() => PaperCards.Get(o.Id), ev.Id);
                    if (o.Kind == OutcomeKind.StartBattle) Assert.DoesNotThrow(() => c.Encounter(o.Id), ev.Id);
                }
                Assert.IsTrue(ev.Choices.Any(ch => RunRules.CanChoose(new RunState(), ch) == null), $"{ev.Id}: a broke fleet can still answer");
            }
        }

        [Test]
        public void NewRunStartsWithTheStarterFleetAndDeck()
        {
            var r = RunRules.NewRun(1, c);
            Assert.AreEqual(2, r.Ships.Count);
            Assert.AreEqual(30, r.Flagship.Hull);
            Assert.AreEqual(14, r.Escort.Hull);
            Assert.AreEqual(4, r.Modules.Count);
            Assert.AreEqual(13, r.Deck.Count);
            Assert.AreEqual(24, r.Ordinals);
            Assert.AreEqual(6, r.Darts);
            Assert.AreEqual(RunPhase.Map, r.Phase);
            Assert.AreEqual(-1, r.CurrentNode);
        }

        // ---------------------------------------------------------------- map

        [Test]
        public void SameSeedSameMap()
        {
            string Shape(RunState r) => string.Join(";", r.Nodes.Select(n => $"{n.Layer}/{n.Lane}/{n.Kind}/{n.Encounter}{n.Event}>{string.Join(",", n.Next)}"));
            Assert.AreEqual(Shape(RunRules.NewRun(42, c)), Shape(RunRules.NewRun(42, c)));
            Assert.AreNotEqual(Shape(RunRules.NewRun(42, c)), Shape(RunRules.NewRun(43, c)));
        }

        [Test]
        public void EveryMapIsABranchingPathToTheBoss()
        {
            for (long seed = 1; seed <= 60; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                int last = r.BossLayer;
                var boss = r.Nodes.Where(n => n.Kind == NodeKind.Boss).ToList();
                Assert.AreEqual(1, boss.Count, $"seed {seed}");
                Assert.AreEqual(last, boss[0].Layer);
                Assert.IsTrue(r.Nodes.Where(n => n.Layer == last - 1).All(n => n.Kind == NodeKind.Shipyard), "a yard before the boss");
                Assert.IsTrue(r.Nodes.Where(n => n.Layer == 0).All(n => n.Kind == NodeKind.Battle), "the run opens with a fight");
                Assert.IsTrue(r.Nodes.Any(n => n.Layer == last / 2 && n.Kind == NodeKind.Shipyard), "a yard halfway");
                Assert.GreaterOrEqual(r.Nodes.Count(n => n.Kind == NodeKind.Event), 1);

                var reached = new HashSet<int>(r.Nodes.Where(n => n.Layer == 0).Select(n => n.Id));
                foreach (var n in r.Nodes.OrderBy(n => n.Layer))
                {
                    Assert.IsTrue(reached.Contains(n.Id), $"seed {seed}: node {n.Id} can be reached");
                    if (n.Kind != NodeKind.Boss) Assert.IsNotEmpty(n.Next, $"seed {seed}: node {n.Id} leads on");
                    foreach (int id in n.Next)
                    {
                        Assert.AreEqual(n.Layer + 1, r.Node(id).Layer);
                        reached.Add(id);
                    }
                }
                for (int layer = 1; layer < last - 1; layer++)
                {
                    var row = r.Nodes.Where(n => n.Layer == layer).ToList();
                    // Different unknowns are a choice too: where every route in already holds a full run of fights,
                    // a layer may be all unknowns.
                    if (row.All(n => n.Kind == NodeKind.Event)) continue;
                    Assert.GreaterOrEqual(row.Select(n => n.Kind).Distinct().Count(), 2, $"seed {seed}: layer {layer} offers a real choice");
                }
            }
        }

        [Test]
        public void EveryRouteIsAMixNotARunOfOneThing()
        {
            bool Fight(NodeKind k) => k == NodeKind.Battle || k == NodeKind.Elite || k == NodeKind.Nemesis;
            foreach (var faction in new[] { ContentLoader.Ascendancy, ContentLoader.Concord, ContentLoader.Chorus })
            {
                var content = ContentLoader.Load(faction);
                for (long seed = 1; seed <= 200; seed++)
                {
                    var r = RunRules.NewRun(seed, content);
                    // Longest run of fights and of unknowns ending at each node, over every route into it.
                    var fights = new Dictionary<int, int>();
                    var unknowns = new Dictionary<int, int>();
                    foreach (var n in r.Nodes.OrderBy(n => n.Layer))
                    {
                        var into = r.Nodes.Where(p => p.Next.Contains(n.Id)).ToList();
                        fights[n.Id] = Fight(n.Kind) ? 1 + into.Select(p => fights[p.Id]).DefaultIfEmpty(0).Max() : 0;
                        unknowns[n.Id] = n.Kind == NodeKind.Event ? 1 + into.Select(p => unknowns[p.Id]).DefaultIfEmpty(0).Max() : 0;
                        string at = $"{faction} seed {seed}, node {n.Id} (layer {n.Layer})";
                        Assert.LessOrEqual(fights[n.Id], RunRules.MaxFightsInARow, $"{at}: too many fights in a row");
                        // One unknown more is allowed only where a route of fights at its limit joins.
                        bool fightsJoin = into.Any(p => fights[p.Id] >= RunRules.MaxFightsInARow);
                        Assert.LessOrEqual(unknowns[n.Id], RunRules.MaxEventsInARow + (fightsJoin ? 1 : 0), $"{at}: too many unknowns in a row");
                        foreach (var p in into)
                        {
                            Assert.IsFalse(p.Kind == NodeKind.Shipyard && n.Kind == NodeKind.Shipyard, $"{at}: a yard straight after a yard");
                            Assert.IsFalse(p.Kind == NodeKind.Elite && n.Kind == NodeKind.Elite, $"{at}: an elite straight after an elite");
                        }
                    }
                    Assert.IsTrue(r.Nodes.Any(n => n.Layer == r.BossLayer / 2 && n.Kind == NodeKind.Shipyard), $"{faction} seed {seed}: a yard halfway");
                    Assert.IsTrue(r.Nodes.Where(n => n.Kind == NodeKind.Event).All(n => !string.IsNullOrEmpty(n.Event)), $"{faction} seed {seed}: every unknown has an event");
                    Assert.AreEqual(r.Nodes.Count(n => n.Kind == NodeKind.Event), r.Nodes.Where(n => n.Kind == NodeKind.Event).Select(n => n.Event).Distinct().Count(), $"{faction} seed {seed}: no event twice");
                }
            }
        }

        [Test]
        public void TheMapOnlyEverGoesForward()
        {
            for (long seed = 1; seed <= 30; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                foreach (var n in r.Nodes)
                    foreach (int id in n.Next) Assert.Greater(r.Node(id).Layer, n.Layer, $"seed {seed}: a link never leads back or sideways");

                // Walk a few nodes: nothing behind or beside the fleet is ever offered or accepted.
                for (int step = 0; step < 4; step++)
                {
                    var options = RunRules.Choices(r);
                    int layer = r.CurrentNode < 0 ? -1 : r.Current.Layer;
                    Assert.IsTrue(options.All(o => o.Layer == layer + (RunRules.IsJump(r, o.Id) ? 2 : 1)), $"seed {seed}: only the next layer is offered, or the one after it by jump lane");
                    foreach (var behind in r.Nodes.Where(n => n.Layer <= layer))
                        Assert.IsNotNull(RunRules.Travel(r, c, behind.Id), $"seed {seed}: node {behind.Id} is behind the fleet");
                    Assert.IsNull(RunRules.Travel(r, c, options[0].Id));
                    r.Phase = RunPhase.Map; // skip whatever the node holds
                }
            }
        }

        [Test]
        public void TravelFollowsLinksAndMovesTheRace()
        {
            var r = RunRules.NewRun(3, c);
            var first = RunRules.Choices(r);
            Assert.AreEqual(3, first.Count);
            Assert.IsNotNull(RunRules.Travel(r, c, r.Nodes.First(n => n.Layer == 2).Id), "can't skip ahead");
            Assert.IsNull(RunRules.Travel(r, c, first[1].Id));
            Assert.AreEqual(10, r.PlayerProgress);
            Assert.That(r.ConcordProgress, Is.InRange(c.Config.ConcordStart + c.Config.ConcordRate, c.Config.ConcordStart + c.Config.ConcordRate + c.Config.RivalSpread));
            Assert.IsTrue(first[1].Visited);
            Assert.IsNotNull(RunRules.Travel(r, c, first[1].Next[0]), "the battle comes first");
        }

        // ---------------------------------------------------------------- battles

        [Test]
        public void SkippingARewardAddsNothing()
        {
            var r = AtFirstBattle();
            TestRuns.Win(r, c);
            int deck = r.Deck.Count;
            Assert.IsNull(RunRules.TakeFieldReward(r, c, -1));
            Assert.AreEqual(deck, r.Deck.Count);
        }

        [Test]
        public void EachEventAppearsAtMostOncePerSector()
        {
            for (long seed = 1; seed <= 40; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                var ids = r.Nodes.Where(n => n.Kind == NodeKind.Event).Select(n => n.Event).ToList();
                Assert.AreEqual(ids.Count, ids.Distinct().Count(), $"seed {seed}");
                Assert.IsTrue(r.Nodes.Where(n => n.Kind == NodeKind.Battle).All(n => !string.IsNullOrEmpty(n.Encounter)));
            }
        }

        [Test]
        public void DefeatEndsTheRun()
        {
            var r = AtFirstBattle();
            TestRuns.Lose(r, c);
            Assert.AreEqual(RunPhase.Over, r.Phase);
            Assert.AreEqual(RunResult.Defeat, r.Result);
            Assert.IsEmpty(RunRules.Choices(r));
        }

        // ---------------------------------------------------------------- events

        [Test]
        public void EventOutcomesChangeTheFleet()
        {
            var r = RunRules.NewRun(1, c);
            r.Phase = RunPhase.Event;
            r.EventId = "derelict";
            Assert.IsNull(RunRules.ChooseEvent(r, c, 0));
            Assert.AreEqual(20, r.Ordinals);
            Assert.IsTrue(r.Deck.Any(d => d.Card == "waymind_targeting"));

            r = RunRules.NewRun(1, c);
            r.Phase = RunPhase.Event;
            r.EventId = "derelict";
            Assert.IsNull(RunRules.ChooseEvent(r, c, 1));
            Assert.AreEqual(25, r.Flagship.Hull);
            Assert.AreEqual(c.Config.StartScrap + 34, r.Scrap);

            r = RunRules.NewRun(1, c);
            r.Phase = RunPhase.Event;
            r.EventId = "convoy";
            int concord = r.ConcordProgress;
            Assert.IsNull(RunRules.ChooseEvent(r, c, 1));
            Assert.Less(r.ConcordProgress, concord);

            r = RunRules.NewRun(1, c);
            r.Phase = RunPhase.Event;
            r.EventId = "convoy";
            Assert.IsNull(RunRules.ChooseEvent(r, c, 0));
            Assert.IsTrue(r.VennEnraged);
        }

        [Test]
        public void AChoiceTheFleetCannotPayForIsRefused()
        {
            var r = RunRules.NewRun(1, c);
            r.Phase = RunPhase.Event;
            r.EventId = "derelict";
            r.Ordinals = 3;
            Assert.IsNotNull(RunRules.ChooseEvent(r, c, 0));
            Assert.AreEqual(RunPhase.Event, r.Phase);
            Assert.AreEqual(3, r.Ordinals);

            r.EventId = "edict";
            r.Scrap = 10;
            Assert.IsNotNull(RunRules.ChooseEvent(r, c, 2));
        }

        // ---------------------------------------------------------------- shipyard

        [Test]
        public void ShipyardRepairsAndEachServiceCostsTime()
        {
            var r = Reach(NodeKind.Shipyard);
            Assert.AreEqual(RunPhase.Shipyard, r.Phase);
            r.Scrap = 200;
            r.Flagship.MaxHull = UnitLibrary.Get(c.Faction.FlagshipUnit).Hull;
            r.Flagship.Hull = 20;
            Assert.AreEqual(20, RunRules.RepairCost(r, c, 0));
            Assert.IsNull(RunRules.Repair(r, c, 0));
            Assert.AreEqual(30, r.Flagship.Hull);
            Assert.AreEqual(180, r.Scrap);
            Assert.IsNotNull(RunRules.Repair(r, c, 0), "nothing left to repair");

            int concord = r.ConcordProgress;
            Assert.IsNull(RunRules.LeaveShipyard(r, c));
            Assert.AreEqual(concord + c.Config.ShipyardDelayPerPurchase, r.ConcordProgress, "one service, one delay");
            Assert.AreEqual(RunPhase.Map, r.Phase);
        }

        [Test]
        public void PartialRepairSpendsWhatThereIs()
        {
            var r = Reach(NodeKind.Shipyard);
            r.Scrap = 7;
            r.Flagship.Hull = 10;
            Assert.IsNull(RunRules.Repair(r, c, 0));
            Assert.AreEqual(13, r.Flagship.Hull);
            Assert.AreEqual(1, r.Scrap);
        }

        [Test]
        public void OnTheFieldARefitSwapsTheModulesGearInTheHold()
        {
            var r = Reach(NodeKind.Shipyard);
            r.Scrap = 500;
            r.Shop.Modules = new List<string> { "lance_battery" };
            Fleet.Ensure(r, c);
            Assert.AreEqual(1, r.Hold.Count(i => i.Card == "lance_volley"), "the spinal lance is one item");
            int shortsBefore = r.Hold.Count(i => i.Card == "short_lance");

            Assert.IsNull(RunRules.FitModule(r, c, "lance_battery"));
            Assert.AreEqual(0, r.Hold.Count(i => i.Card == "lance_volley"), "the old module's gear leaves the hold");
            Assert.AreEqual(shortsBefore + 1, r.Hold.Count(i => i.Card == "short_lance"), "three short lances are one item");
            var added = r.Hold.Last(i => i.Card == "short_lance");
            Assert.AreEqual(RunRules.FlagshipIndex, Fleet.Where(r, added.Id).ship, "fitted to the flagship, where the old gun came off");
        }

        [Test]
        public void OnTheFieldGearBothModulesCarryStaysWithItsUpgrades()
        {
            var r = Reach(NodeKind.Shipyard);
            r.Scrap = 500;
            r.Shop.Modules = new List<string> { "plasma_batteries" };
            Fleet.Ensure(r, c);
            var battery = r.Hold.First(i => i.Card == "broadside_battery");
            battery.Upgrades.Add("range");
            int batteries = r.Hold.Count(i => i.Card == "broadside_battery");

            Assert.IsNull(RunRules.FitModule(r, c, "plasma_batteries"));
            Assert.AreEqual(batteries, r.Hold.Count(i => i.Card == "broadside_battery"));
            Assert.IsTrue(r.Hold.Contains(battery), "the upgraded battery is still aboard");
            Assert.AreEqual(1, r.Hold.Count(i => i.Card == "plasma_battery"));
        }

        [Test]
        public void AModuleTakenAsAFieldRewardBringsItsGearOnce()
        {
            var r = Reach(NodeKind.Shipyard);
            Fleet.Ensure(r, c);
            int shorts = r.Hold.Count(i => i.Card == "short_lance");
            r.Phase = RunPhase.Reward;
            r.Reward.Active = true;
            r.Reward.RelicChoices.Clear();
            r.Reward.Picks.Clear();
            r.Reward.Picks.Add(new RewardPick { Kind = "module", Id = "lance_battery", Ship = RunRules.FlagshipIndex });
            Assert.IsNull(RunRules.TakeFieldReward(r, c, 0));
            Assert.AreEqual(shorts + 1, r.Hold.Count(i => i.Card == "short_lance"));
            Assert.AreEqual(0, r.Hold.Count(i => i.Card == "lance_volley"));
        }

        [Test]
        public void AFieldYardOffersOnlyModulesWhoseAbilitiesWorkOnTheField()
        {
            Assert.IsFalse(RunRules.WorksOnField(c.Module("waymind_crown")), "Scry the Void draws cards");
            Assert.IsTrue(RunRules.WorksOnField(c.Module("lance_battery")));
            for (long seed = 1; seed <= 30; seed++)
            {
                var r = Reach(NodeKind.Shipyard, seed * 7);
                foreach (var id in r.Shop.Modules) Assert.IsTrue(RunRules.WorksOnField(c.Module(id)), id);
            }
        }

        [Test]
        public void ALostEscortCanBeRebuiltAndDartsRestocked()
        {
            var r = Reach(NodeKind.Shipyard);
            r.Scrap = 100;
            Assert.IsNotNull(RunRules.RebuildEscort(r, c));
            r.Escort.Alive = false;
            r.Escort.Hull = 0;
            Assert.IsNull(RunRules.RebuildEscort(r, c));
            Assert.IsTrue(r.Escort.Alive);
            Assert.AreEqual(14, r.Escort.Hull);

            r.Darts = 4;
            Assert.IsNull(RunRules.BuyDart(r, c));
            Assert.IsNull(RunRules.BuyDart(r, c));
            Assert.IsNotNull(RunRules.BuyDart(r, c), "hangar full");
            r.Ordinals = 10;
            Assert.IsNull(RunRules.BuyOrdinals(r, c));
            Assert.AreEqual(10 + c.Config.OrdinalsPerPurchase, r.Ordinals);

            r.Scrap = 0;
            r.Darts = 0;
            Assert.IsNotNull(RunRules.BuyDart(r, c), "no scrap");
        }

        // ---------------------------------------------------------------- save and whole runs

        [Test]
        public void SaveRoundTripsAndTheRunContinuesIdentically()
        {
            var a = RunRules.NewRun(77, c);
            for (int i = 0; i < 7; i++) RunBot.Step(a, c);
            string json = RunJson.ToJson(a);
            var b = RunJson.FromJson(json);
            Assert.AreEqual(json, RunJson.ToJson(b), "nothing lost in the save");

            for (int i = 0; i < 300 && a.Phase != RunPhase.Over; i++) RunBot.Step(a, c);
            for (int i = 0; i < 300 && b.Phase != RunPhase.Over; i++) RunBot.Step(b, c);
            Assert.AreEqual(RunJson.ToJson(a), RunJson.ToJson(b), "the loaded run plays out exactly like the original");
        }

        [Test]
        public void GarbageIsNotASave()
        {
            Assert.Throws<System.FormatException>(() => RunJson.FromJson("{}"));
        }

        [Test]
        public void BotRunsAlwaysEndAndAreNeitherHopelessNorFree()
        {
            int wins = 0, defeats = 0, outpaced = 0;
            const int runs = 60;
            for (long seed = 1; seed <= runs; seed++)
            {
                var r = RunBot.Play(seed, c);
                Assert.AreEqual(RunPhase.Over, r.Phase, $"seed {seed} did not finish");
                if (r.Result == RunResult.Victory) wins++;
                else if (r.Result == RunResult.Defeat) defeats++;
                else outpaced++;
            }
            TestContext.WriteLine($"bot runs: {wins} won, {defeats} lost, {outpaced} outpaced of {runs}");
            Assert.That(wins, Is.InRange(runs * 10 / 100, runs * 75 / 100), "the stand-in bot should win some runs, not most");
        }

        // ---------------------------------------------------------------- core review: striking a card

        [Test]
        public void TheNewHeatCardsAreInTheRewardPool()
        {
            Assert.IsTrue(c.Rewards.Any(x => x.Card == "redline"));
            Assert.IsTrue(c.Rewards.Any(x => x.Card == "thermal_purge"));
        }
    }
}
