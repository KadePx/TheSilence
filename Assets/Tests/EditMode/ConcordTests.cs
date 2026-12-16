using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Hex;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>M3: the Concord as a playable side. Its content, its cards, its officers and its Council.</summary>
    public class ConcordTests
    {
        RunContent c;

        [SetUp]
        public void Load() => c = ContentLoader.Load(ContentLoader.Concord);

        RunState AtFirstBattle(long seed = 5)
        {
            var r = RunRules.NewRun(seed, c);
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            Assert.AreEqual(RunPhase.Battle, r.Phase);
            return r;
        }

        // ---------------------------------------------------------------- content

        [Test]
        public void EveryFactionLoadsAndEveryReferenceResolves()
        {
            foreach (string id in ContentLoader.Factions)
            {
                var f = ContentLoader.Load(id);
                Assert.AreEqual(id, f.Faction.Id);
                Assert.AreEqual(UnitKind.Capital, UnitLibrary.Get(f.Faction.FlagshipUnit).Kind, id);
                Assert.AreEqual(UnitKind.Capital, UnitLibrary.Get(f.Faction.EscortUnit).Kind, id);
                Assert.AreEqual(UnitKind.Craft, UnitLibrary.Get(f.Faction.CraftUnit).Kind, id);
                Assert.AreEqual(UnitKind.Craft, UnitLibrary.Get(f.Faction.EnemyCraftUnit).Kind, id);
                foreach (string text in new[] { f.Faction.Name, f.Faction.Blurb, f.Faction.SectorName, f.Faction.OpeningJournal, f.Faction.BossName, f.Faction.BossHail,
                             f.Faction.WinAhead, f.Faction.WinBehind, f.Faction.Outpaced, f.Faction.LostAhead, f.Faction.LostBehind })
                    Assert.IsNotEmpty(text, id);

                Assert.AreEqual(f.Config.Slots.Count, f.Config.StarterModules.Count, id);
                foreach (var m in f.Modules)
                {
                    Assert.Contains(m.Slot, f.Config.Slots, $"{id}: {m.Id}");
                    foreach (string card in m.Cards) Assert.IsNotNull(PaperCards.Get(card));
                }
                foreach (string slot in f.Config.Slots) Assert.GreaterOrEqual(f.Modules.Count(m => m.Slot == slot), 2, $"{id}: {slot} needs something to refit to");
                foreach (var card in f.Config.StarterCards) Assert.IsNotNull(PaperCards.Get(card.Card));
                foreach (var x in f.Rewards)
                {
                    Assert.IsNotNull(PaperCards.Get(x.Card));
                    if (x.RequiresModule != "") Assert.IsNotNull(f.Module(x.RequiresModule));
                }
                foreach (var e in f.Encounters)
                    foreach (var u in e.Units.Concat(e.Reinforcements)) Assert.IsNotNull(UnitLibrary.Get(u.Unit), $"{id}: {e.Id}");
                for (int tier = 0; tier <= 3; tier++) Assert.IsTrue(f.Encounters.Any(e => e.Tier == tier), $"{id}: tier {tier}");
                Assert.GreaterOrEqual(f.Events.Count, 5, id);
                foreach (var ev in f.Events)
                    foreach (var ch in ev.Choices)
                    foreach (var o in ch.Outcomes)
                    {
                        if (o.Kind == OutcomeKind.AddCard || o.Kind == OutcomeKind.AddJunk) Assert.IsNotNull(PaperCards.Get(o.Id), $"{id}: {ev.Id}");
                        if (o.Kind == OutcomeKind.StartBattle) Assert.IsNotNull(f.Encounter(o.Id), $"{id}: {ev.Id}");
                        if (o.Kind == OutcomeKind.Approval || o.Kind == OutcomeKind.GainOfficer || o.Kind == OutcomeKind.HealOfficers)
                            Assert.IsTrue(f.Faction.HasCouncil, $"{id}: {ev.Id} uses a Council outcome");
                    }
                Assert.AreEqual(3, f.Nemeses.Count, id);
                foreach (var n in f.Nemeses)
                {
                    Assert.IsNotNull(UnitLibrary.Get(n.Ship), n.Id);
                    Assert.IsTrue(f.Relic(n.Trophy).Trophy, n.Id);
                    foreach (var rank in n.Escorts)
                        foreach (var u in rank) Assert.IsNotNull(UnitLibrary.Get(u.Unit), n.Id);
                }
                CollectionAssert.AreEquivalent(new[] { "edict", "fire", "board", "taunt", "silence" }, f.HailReplies.Select(h => h.Effect).ToList(), id);
                foreach (string officer in f.Faction.StarterOfficers) Assert.IsNotNull(f.Officer(officer));
                if (f.Faction.HasCouncil)
                {
                    Assert.Greater(f.Motions.Count, 3, id);
                    Assert.Greater(f.Officers.Count, f.Faction.MaxOfficers, $"{id}: more officers than berths, so there is a choice");
                }
            }
        }

        [Test]
        public void AConcordRunStartsWithItsOwnFleetDeckOfficersAndApproval()
        {
            var r = RunRules.NewRun(11, c);
            Assert.AreEqual("concord", r.Faction);
            Assert.AreEqual("Long Promise", r.Flagship.Name);
            Assert.AreEqual("Outrider", r.Escort.Name);
            Assert.AreEqual(c.Faction.StartApproval, r.Approval);
            CollectionAssert.AreEqual(c.Faction.StarterOfficers, r.Officers.Select(o => o.Id).ToList());
            Assert.IsTrue(r.Deck.Any(d => d.Card == "mass_driver"));
            Assert.IsFalse(r.Deck.Any(d => d.Card == "lance_volley"));
            Assert.IsTrue(r.Deck.All(d => PaperCards.Get(d.Card).ExpendCost == 0), "the Concord does not spend its crew");
            Assert.IsTrue(r.Nemesis.Hunting);
            Assert.IsNotNull(c.Nemesis(r.Nemesis.Id));

            var asc = RunRules.NewRun(11, ContentLoader.Load());
            Assert.AreEqual("ascendancy", asc.Faction);
            Assert.AreEqual(0, asc.Officers.Count);
            Assert.AreEqual(0, asc.Approval);
        }

        // ---------------------------------------------------------------- cards

        // ---------------------------------------------------------------- officers

        // ---------------------------------------------------------------- the Council

        [Test]
        public void MotionsSpendApprovalAndDoWhatTheySay()
        {
            var r = RunRules.NewRun(8, c);
            int Motion(string id) => c.Motions.FindIndex(m => m.Id == id);
            r.Approval = 0;
            Assert.IsNotNull(RunRules.CallVote(r, c, Motion("requisition")), "no approval, no vote");

            r.Approval = c.Faction.MaxApproval;
            int scrap = r.Scrap;
            Assert.IsNull(RunRules.CallVote(r, c, Motion("requisition")));
            Assert.AreEqual(scrap + c.Motions[Motion("requisition")].Scrap, r.Scrap);
            Assert.AreEqual(c.Faction.MaxApproval - 1, r.Approval);

            Assert.IsNotNull(RunRules.CallVote(r, c, Motion("emergency_repairs")), "nothing to mend");
            r.Flagship.Hull -= 10;
            Assert.IsNull(RunRules.CallVote(r, c, Motion("emergency_repairs")));
            Assert.AreEqual(r.Flagship.MaxHull - 4, r.Flagship.Hull);

            Assert.IsNotNull(RunRules.CallVote(r, c, Motion("sickbay")), "nobody is wounded");
            r.Officers[0].Wounded = true;
            Assert.IsNull(RunRules.CallVote(r, c, Motion("sickbay")));
            Assert.IsFalse(r.Officers[0].Wounded);

            r.Approval = c.Faction.MaxApproval;
            r.ConcordProgress = 30;
            Assert.IsNull(RunRules.CallVote(r, c, Motion("run_dark")));
            Assert.AreEqual(22, r.ConcordProgress);

            int officers = r.Officers.Count;
            Assert.IsNull(RunRules.CallVote(r, c, Motion("commission")));
            Assert.AreEqual(officers + 1, r.Officers.Count);
            Assert.AreEqual(r.Officers.Count, r.Officers.Select(o => o.Id).Distinct().Count());
            while (r.Officers.Count < c.Faction.MaxOfficers)
            {
                r.Approval = c.Faction.MaxApproval;
                Assert.IsNull(RunRules.CallVote(r, c, Motion("commission")));
            }
            r.Approval = c.Faction.MaxApproval;
            Assert.IsNotNull(RunRules.CallVote(r, c, Motion("commission")), "every berth is taken");

            r.Phase = RunPhase.Reward;
            Assert.IsNotNull(RunRules.CallVote(r, c, Motion("requisition")), "the Council sits only between jumps");
            Assert.IsNotNull(RunRules.CallVote(RunRules.NewRun(1, ContentLoader.Load()), ContentLoader.Load(), 0), "the Ascendancy does not vote");
        }

        [Test]
        public void ConcordEventsCanAllBeAnsweredAndCouncilOutcomesApply()
        {
            foreach (var ev in c.Events)
            {
                for (int i = 0; i < ev.Choices.Count; i++)
                {
                    var r = RunRules.NewRun(2, c);
                    r.Scrap = 100;
                    r.Approval = 3;
                    r.Officers[0].Wounded = true;
                    r.Phase = RunPhase.Event;
                    r.EventId = ev.Id;
                    Assert.IsNull(RunRules.ChooseEvent(r, c, i), $"{ev.Id} choice {i}");
                    Assert.IsTrue(r.Phase == RunPhase.EventResult || r.Phase == RunPhase.Battle, ev.Id);
                    int delta = ev.Choices[i].Outcomes.Where(o => o.Kind == OutcomeKind.Approval).Sum(o => o.Amount);
                    Assert.AreEqual(3 + delta, r.Approval, $"{ev.Id} choice {i}");
                    if (ev.Choices[i].Outcomes.Any(o => o.Kind == OutcomeKind.HealOfficers)) Assert.IsFalse(r.Officers[0].Wounded);
                }
            }
        }

        // ---------------------------------------------------------------- saves and whole runs

        [Test]
        public void ConcordBotRunsAlwaysEndAndAreNeitherHopelessNorFree()
        {
            int won = 0, lost = 0;
            const int runs = 24;
            for (long seed = 1; seed <= runs; seed++)
            {
                var r = RunBot.Play(seed, c);
                Assert.AreEqual(RunPhase.Over, r.Phase, $"seed {seed}");
                Assert.AreEqual("concord", r.Faction);
                if (r.Result == RunResult.Victory) won++;
                if (r.Result == RunResult.Defeat) lost++;
            }
            Assert.That(won, Is.InRange(runs / 5, runs * 4 / 5), "Concord bot wins");
            Assert.Greater(lost, 0, "the Ascendancy should be able to kill a careless fleet");
        }
    }
}
