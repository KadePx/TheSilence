using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Hex;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>M3: the race changes routing (jump lanes, mines, sabotage), the nemesis comes back changed, relics.</summary>
    public class NemesisTests
    {
        RunContent c;

        [SetUp]
        public void Load() => c = ContentLoader.Load();

        int Reply(string id) => c.HailReplies.FindIndex(x => x.Id == id);

        static bool Leads(RunState r, int from, int target)
        {
            if (from == target) return true;
            var n = r.Node(from);
            return n.Next.Concat(n.Jumps).Any(next => Leads(r, next, target));
        }

        /// <summary>Walk to a node, winning every fight on the way at once. Stops the moment the node is entered.</summary>
        bool WalkTo(RunState r, int target)
        {
            for (int guard = 0; guard < 80 && r.Phase != RunPhase.Over; guard++)
            {
                switch (r.Phase)
                {
                    case RunPhase.Map:
                    {
                        if (r.CurrentNode == target) return true;
                        var next = RunRules.Choices(r).OrderBy(n => RunRules.IsJump(r, n.Id) ? 1 : 0).FirstOrDefault(n => Leads(r, n.Id, target));
                        if (next == null) return false;
                        Assert.IsNull(RunRules.Travel(r, c, next.Id));
                        if (next.Id == target) return true;
                        break;
                    }
                    case RunPhase.Hail:
                        Assert.IsNull(RunRules.ChooseHail(r, c, Reply("silence")));
                        break;
                    case RunPhase.Battle:
                    {
                        TestRuns.Win(r, c);
                        break;
                    }
                    case RunPhase.Reward:
                        if (r.Reward.RelicChoices.Count > 0) RunRules.ChooseRelic(r, c, 0);
                        RunRules.TakeFieldReward(r, c, -1);
                        break;
                    case RunPhase.Event:
                    {
                        var ev = c.Event(r.EventId);
                        for (int i = ev.Choices.Count - 1; i >= 0 && r.Phase == RunPhase.Event; i--) RunRules.ChooseEvent(r, c, i);
                        break;
                    }
                    case RunPhase.EventResult:
                        RunRules.CloseEvent(r);
                        break;
                    case RunPhase.Shipyard:
                        RunRules.LeaveShipyard(r, c);
                        break;
                }
            }
            return false;
        }

        /// <summary>A run standing in front of its nemesis, hail open.</summary>
        RunState AtHail(long firstSeed = 1)
        {
            for (long seed = firstSeed; seed < firstSeed + 50; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                if (r.Nemesis.Node < 0) continue;
                if (WalkTo(r, r.Nemesis.Node) && r.Phase == RunPhase.Hail) return r;
            }
            Assert.Fail("no run reached its nemesis");
            return null;
        }

        void Fight(RunState r, string reply = "silence")
        {
            Assert.IsNull(RunRules.ChooseHail(r, c, Reply(reply)));
            Assert.AreEqual(RunPhase.Battle, r.Phase);
        }

        /// <summary>The commander's fight ends: killed, broken off, or (neither) still on the table.</summary>
        void End(RunState r, BattleOutcome outcome, bool killed = false, bool escaped = false, string hurtBy = null)
        {
            var res = new BattleResult
            {
                Outcome = outcome, Turns = 4, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => s.Hull).ToArray(),
                CommanderPresent = true, CommanderKilled = killed, CommanderEscaped = escaped, CommanderHull = killed ? 0 : 5,
            };
            if (hurtBy != null) res.CommanderDamage[hurtBy] = 4;
            RunRules.FinishBattle(r, c, res);
        }

        // ---------------------------------------------------------------- content

        [Test]
        public void CommandersRepliesAndRelicsLoadAndResolve()
        {
            Assert.AreEqual(3, c.Nemeses.Count);
            Assert.AreEqual(5, c.HailReplies.Count);
            foreach (var n in c.Nemeses)
            {
                Assert.AreEqual(UnitKind.Capital, UnitLibrary.Get(n.Ship).Kind, n.Id);
                Assert.IsTrue(c.Relic(n.Trophy).Trophy, n.Id);
                foreach (var rank in n.Escorts)
                {
                    Assert.IsTrue(rank.Any(u => UnitLibrary.Get(u.Unit).Kind == UnitKind.Capital), $"{n.Id}: every rank needs a capital escort so a commander who breaks off does not end the fight alone");
                    foreach (var u in rank) Assert.AreNotEqual(n.Ship, u.Unit);
                }
                foreach (string line in new[] { n.HailFirst, n.HailEscaped, n.HailStandoff, n.HailFinal }) Assert.IsNotEmpty(line, n.Id);
            }
            foreach (var reply in c.HailReplies) Assert.IsNotEmpty(RunRules.HailEffect(c, reply));
            foreach (string id in ContentLoader.Factions)
                foreach (var n in ContentLoader.Load(id).Nemeses)
                    foreach (var reply in ContentLoader.Load(id).HailReplies)
                        Assert.IsNotEmpty(n.Retorts[reply.Effect], $"{n.Id} has no answer to {reply.Id}");
            Assert.IsTrue(c.Relics.Count(x => !x.Trophy) >= 5);
            Assert.AreEqual(c.Relics.Count, c.Relics.Select(x => x.Id).Distinct().Count());
        }

        // ---------------------------------------------------------------- the race

        [Test]
        public void JumpLanesSkipExactlyOneLayer()
        {
            for (long seed = 1; seed <= 40; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                var jumps = r.Nodes.SelectMany(n => n.Jumps.Select(j => (from: n, to: r.Node(j)))).ToList();
                Assert.LessOrEqual(jumps.Count, c.Config.JumpLanes, $"seed {seed}");
                foreach (var (from, to) in jumps)
                {
                    Assert.AreEqual(from.Layer + 2, to.Layer, $"seed {seed}");
                    Assert.Less(to.Layer, r.BossLayer, $"seed {seed}: a jump lane never lands on the gate");
                }
            }
        }

        RunState AtJumpLane(out int target)
        {
            for (long seed = 1; seed < 80; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                var from = r.Nodes.FirstOrDefault(n => n.Jumps.Count > 0);
                if (from == null || !WalkTo(r, from.Id)) continue;
                // Finish whatever the node itself opened.
                for (int guard = 0; guard < 10 && r.Phase != RunPhase.Map && r.Phase != RunPhase.Over; guard++) WalkTo(r, -1);
                if (r.Phase != RunPhase.Map || r.CurrentNode != from.Id) continue;
                target = from.Jumps[0];
                return r;
            }
            Assert.Fail("no run reached a jump lane");
            target = -1;
            return null;
        }

        [Test]
        public void AJumpLaneGainsANodeOnTheRivalsAndCostsHull()
        {
            var r = AtJumpLane(out int target);
            foreach (var s in r.Ships) s.Hull = s.MaxHull;
            Assert.IsTrue(RunRules.IsJump(r, target));
            Assert.IsTrue(RunRules.Choices(r).Any(n => n.Id == target));
            int progress = r.PlayerProgress, concord = r.ConcordProgress;
            Assert.IsNull(RunRules.Travel(r, c, target));
            Assert.AreEqual(progress + 20, r.PlayerProgress);
            Assert.LessOrEqual(r.ConcordProgress - concord, c.Config.ConcordRate + c.Config.RivalSpread + 2 * c.Config.NemesisDodgeDelay, "one jump of the rivals' time, plus at most a commander slipping past and falling back");
            foreach (var s in r.Ships) Assert.AreEqual(s.MaxHull - c.Config.JumpHullCost, s.Hull, s.Name);
            Assert.IsNotEmpty(r.TravelNote);
        }

        [Test]
        public void OldGateCodesMakeJumpLanesFree()
        {
            var r = AtJumpLane(out int target);
            foreach (var s in r.Ships) s.Hull = s.MaxHull;
            RunRules.GainRelic(r, c, "gate_codes");
            Assert.AreEqual(0, RunRules.JumpCost(r, c));
            Assert.IsNull(RunRules.Travel(r, c, target));
            foreach (var s in r.Ships) Assert.AreEqual(s.MaxHull, s.Hull, s.Name);
        }

        [Test]
        public void AJumpLaneNeverKillsAShip()
        {
            var r = AtJumpLane(out int target);
            r.Flagship.Hull = 2;
            Assert.IsNull(RunRules.Travel(r, c, target));
            Assert.AreEqual(1, r.Flagship.Hull);
            Assert.IsTrue(r.Flagship.Alive);
        }

        [Test]
        public void LanesAreMinedWhileTheConcordLeadsByANode()
        {
            var r = RunRules.NewRun(3, c);
            Assert.IsFalse(RunRules.LanesMined(r, c), "nothing is mined before the first jump");
            WalkTo(r, RunRules.Choices(r)[0].Id);
            WalkTo(r, -1);
            Assert.AreEqual(RunPhase.Map, r.Phase);
            foreach (var s in r.Ships) s.Hull = s.MaxHull;

            r.ConcordProgress = r.PlayerProgress + c.Config.MineLead - 1;
            Assert.IsFalse(RunRules.LanesMined(r, c));
            r.ConcordProgress = r.PlayerProgress + c.Config.MineLead;
            Assert.IsTrue(RunRules.LanesMined(r, c));

            var next = RunRules.Choices(r).First(n => !RunRules.IsJump(r, n.Id));
            Assert.IsNull(RunRules.Travel(r, c, next.Id));
            foreach (var s in r.Ships) Assert.AreEqual(s.MaxHull - c.Config.MineDamage, s.Hull, s.Name);
            StringAssert.Contains("mines", r.TravelNote);

            // The Lost Compass reads the minefield: the lanes are clear to this fleet.
            r.Phase = RunPhase.Map;
            r.ConcordProgress = r.PlayerProgress + c.Config.MineLead + 20;
            Assert.IsTrue(RunRules.LanesMined(r, c));
            RunRules.GainRelic(r, c, "lost_compass");
            Assert.IsFalse(RunRules.LanesMined(r, c));
        }

        [Test]
        public void FalseBeaconsSetTheRivalsBackOncePerYard()
        {
            var r = RunRules.NewRun(2, c);
            var yard = r.Nodes.First(n => n.Kind == NodeKind.Shipyard);
            Assert.IsTrue(WalkTo(r, yard.Id));
            Assert.AreEqual(RunPhase.Shipyard, r.Phase);
            r.Scrap = 100;
            r.ConcordProgress = 60;
            r.ChorusProgress = 5;
            Assert.IsNull(RunRules.Sabotage(r, c));
            Assert.AreEqual(60 - c.Config.SabotageAmount, r.ConcordProgress);
            Assert.AreEqual(0, r.ChorusProgress, "progress never goes below the start");
            Assert.AreEqual(100 - c.Config.SabotageCost, r.Scrap);
            Assert.AreEqual(0, r.Shop.Purchases, "seeding beacons takes no dock time");
            Assert.IsNotNull(RunRules.Sabotage(r, c));
            Assert.AreEqual(100 - c.Config.SabotageCost, r.Scrap);
        }

        // ---------------------------------------------------------------- the nemesis

        [Test]
        public void EveryRunHasACommanderWaitingOnABattleNodeAhead()
        {
            var seen = new HashSet<string>();
            for (long seed = 1; seed <= 60; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                Assert.IsTrue(r.Nemesis.Hunting, $"seed {seed}");
                seen.Add(r.Nemesis.Id);
                if (r.Nemesis.FellBack) continue;
                var node = r.Node(r.Nemesis.Node);
                Assert.AreEqual(NodeKind.Nemesis, node.Kind, $"seed {seed}");
                Assert.GreaterOrEqual(node.Layer, 2, $"seed {seed}: the opening is left alone");
                Assert.LessOrEqual(node.Layer, r.BossLayer - 2, $"seed {seed}");
                Assert.AreEqual(1, r.Nodes.Count(n => n.Kind == NodeKind.Nemesis), $"seed {seed}");
            }
            Assert.AreEqual(3, seen.Count, "every commander turns up across sixty seeds");
        }

        [Test]
        public void ReachingTheCommanderOpensAHailAndTheReplyStartsTheFight()
        {
            var r = AtHail();
            Assert.AreEqual(RunPhase.Hail, r.Phase);
            Assert.IsNotNull(RunRules.ChooseHail(r, c, 99));
            Fight(r);
            Assert.AreEqual(RunRules.NemesisEncounterId, r.PendingEncounter);
        }

        [Test]
        public void TheCommanderOpensTheFightWithTheirAnswerToYourHail()
        {
            var r = AtHail();
            Fight(r, "fire");
            var def = c.Nemesis(r.Nemesis.Id);
            var enc = RunRules.PendingEncounterDef(r, c);
            Assert.AreEqual(def.Retorts["fire"], enc.Taunt);
            StringAssert.StartsWith(def.Name, enc.Speaker);
        }

        [Test]
        public void KillingTheCommanderOutrightTakesTheirTrophyAndBlindsTheConcord()
        {
            var r = AtHail();
            var def = c.Nemesis(r.Nemesis.Id);
            Fight(r);
            r.ConcordProgress = 50;
            End(r, BattleOutcome.Victory, killed: true);
            Assert.IsFalse(r.Nemesis.Alive);
            Assert.IsFalse(r.Nemesis.Hunting);
            Assert.AreEqual(NemesisOutcome.Killed, r.Nemesis.LastOutcome);
            Assert.AreEqual(50 - c.Config.NemesisSlow, r.ConcordProgress);
            Assert.Contains(def.Trophy, r.Relics);
            Assert.AreEqual(def.Trophy, r.Reward.Relic);
            Assert.AreEqual(0, r.Nodes.Count(n => n.Kind == NodeKind.Nemesis && !n.Visited));
        }

        [Test]
        public void AStandOffAlsoBringsTheCommanderBack()
        {
            var r = AtHail();
            Fight(r);
            int concord = r.ConcordProgress;
            End(r, BattleOutcome.Withdrawal);
            Assert.AreEqual(NemesisOutcome.Standoff, r.Nemesis.LastOutcome);
            Assert.AreEqual(2, r.Nemesis.Rank);
            Assert.AreEqual(concord + c.Config.WithdrawalDelay, r.ConcordProgress);
            Assert.AreEqual(RunPhase.Map, r.Phase);
        }

        [Test]
        public void ATauntIsOnlyForOldAcquaintancesAndMakesThemStayAndHitHarder()
        {
            var r = AtHail();
            Assert.IsNotNull(RunRules.ChooseHail(r, c, Reply("taunt")), "no history yet");
            Assert.AreEqual(RunPhase.Hail, r.Phase);
            r.Nemesis.Meetings = 1;
            r.Nemesis.Rank = 2;
            Fight(r, "taunt");
            Assert.AreEqual(c.Nemesis(r.Nemesis.Id).Retorts["taunt"], RunRules.PendingEncounterDef(r, c).Taunt);
        }

        [Test]
        public void OpenFireBuysACommandAndMaxesTheGrudge()
        {
            var r = AtHail();
            Fight(r, "fire");
            Assert.AreEqual(3, r.Nemesis.Grudge);
            End(r, BattleOutcome.Victory, escaped: true);
            Assert.AreEqual(3, r.Nemesis.Rank, "a grudge of 3 skips straight to rank III");
        }

        [Test]
        public void TheEdictEnragesThemAndPaysMore()
        {
            var r = AtHail();
            Fight(r, "edict");
            Assert.AreEqual(c.Config.HailEdictScrapPercent, r.PendingRewardPercent);
            Assert.AreEqual(c.Nemesis(r.Nemesis.Id).Retorts["edict"], RunRules.PendingEncounterDef(r, c).Taunt, "they answer what you said");
        }

        [Test]
        public void BoardingTheRelayCostsOrdinalsAndSilencesTheEscorts()
        {
            var r = AtHail();
            r.Ordinals = 3;
            Assert.IsNotNull(RunRules.ChooseHail(r, c, Reply("board")));
            Assert.AreEqual(RunPhase.Hail, r.Phase);
            r.Ordinals = 10;
            Fight(r, "board");
            Assert.AreEqual(6, r.Ordinals);
        }

        [Test]
        public void SlippingPastTheCommanderMovesThemAheadAndTellsTheConcord()
        {
            for (long seed = 1; seed < 80; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                if (r.Nemesis.Node < 0) continue;
                var his = r.Node(r.Nemesis.Node);
                var other = r.Nodes.FirstOrDefault(n => n.Layer == his.Layer && n.Id != his.Id);
                if (other == null) continue;
                // Stop one node short, then step past him by hand so the cost of that one jump can be read.
                var before = r.Nodes.FirstOrDefault(n => n.Layer == his.Layer - 1 && n.Next.Contains(other.Id));
                if (before == null || !WalkTo(r, before.Id)) continue;
                for (int guard = 0; guard < 10 && r.Phase != RunPhase.Map && r.Phase != RunPhase.Over; guard++) WalkTo(r, -1);
                if (r.Phase != RunPhase.Map || !r.Nemesis.Hunting || r.Nemesis.Node != his.Id) continue;

                int concord = r.ConcordProgress;
                Assert.IsNull(RunRules.Travel(r, c, other.Id));
                Assert.AreEqual(NemesisOutcome.Dodged, r.Nemesis.LastOutcome);
                Assert.AreNotEqual(his.Id, r.Nemesis.Node);
                Assert.AreEqual(NodeKind.Battle, his.Kind, "the lane he left is an ordinary fight again");
                Assert.AreEqual(1, r.Nemesis.Rank, "dodging does not make him stronger");
                Assert.GreaterOrEqual(r.ConcordProgress - concord, c.Config.ConcordRate + c.Config.NemesisDodgeDelay);
                Assert.IsTrue(r.Nemesis.FellBack || r.Node(r.Nemesis.Node).Layer >= other.Layer + 2);
                return;
            }
            Assert.Fail("no run let the fleet slip past its nemesis");
        }

        [Test]
        public void ACommanderWithNoLaneLeftFallsBackAndTheConcordGainsGround()
        {
            var r = AtHail();
            // Every fight further on is taken away, so there is nowhere left to wait.
            foreach (var n in r.Nodes.Where(n => n.Layer > r.Current.Layer && (n.Kind == NodeKind.Battle || n.Kind == NodeKind.Elite))) n.Kind = NodeKind.Event;
            Fight(r);
            int concord = r.ConcordProgress;
            End(r, BattleOutcome.Victory, escaped: true);
            Assert.IsTrue(r.Nemesis.FellBack);
            Assert.IsFalse(r.Nemesis.Hunting);
            Assert.IsTrue(r.Nemesis.Alive);
            Assert.AreEqual(-1, r.Nemesis.Node);
            Assert.AreEqual(concord + c.Config.NemesisDodgeDelay, r.ConcordProgress);
        }

        // ---------------------------------------------------------------- battle rules behind it

        // ---------------------------------------------------------------- relics

        [Test]
        public void ReefChartsSlowBothRivalsOnEveryJump()
        {
            var a = RunRules.NewRun(9, c);
            var b = RunRules.NewRun(9, c);
            RunRules.GainRelic(b, c, "reef_charts");
            int first = RunRules.Choices(a)[0].Id;
            RunRules.Travel(a, c, first);
            RunRules.Travel(b, c, first);
            Assert.AreEqual(a.ConcordProgress - 1, b.ConcordProgress);
            Assert.AreEqual(a.ChorusProgress - 1, b.ChorusProgress);
        }

        // ---------------------------------------------------------------- hazards

        RunState AtHazard(string hazard)
        {
            var r = RunRules.NewRun(5, c);
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            if (r.Phase != RunPhase.Battle) { r.PendingEncounter = c.Encounters.First(e => e.Tier == 1).Id; r.Phase = RunPhase.Battle; }
            r.PendingHazard = hazard;
            return r;
        }

        [Test]
        public void SomeFightsPastTheOpeningAreInAHazardAndPayMore()
        {
            int hazards = 0, fights = 0;
            var kinds = new HashSet<string>();
            for (long seed = 1; seed <= 40; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                foreach (var n in r.Nodes)
                {
                    if (n.Hazard == "") continue;
                    Assert.IsTrue(n.Kind == NodeKind.Battle || n.Kind == NodeKind.Elite || n.Kind == NodeKind.Nemesis, $"seed {seed}");
                    Assert.GreaterOrEqual(n.Layer, 2, $"seed {seed}: the opening is clear space");
                    Assert.IsNotEmpty(Hazards.Name(n.Hazard));
                    Assert.IsNotEmpty(Hazards.Text(n.Hazard));
                    kinds.Add(n.Hazard);
                    hazards++;
                }
                fights += r.Nodes.Count(n => (n.Kind == NodeKind.Battle || n.Kind == NodeKind.Elite) && n.Layer >= 2);
            }
            Assert.AreEqual(Hazards.All.Length, kinds.Count);
            Assert.That(hazards * 100 / fights, Is.InRange(12, 40));

            // a hazard fight the walk reaches as the node's own fight (not a hail or an ambush on the way)
            bool checkedOne = false;
            for (long seed = 3; seed <= 30 && !checkedOne; seed++)
            {
                var at = RunRules.NewRun(seed, c);
                var node = at.Nodes.First(n => n.Hazard != "" && n.Kind != NodeKind.Nemesis);
                if (!WalkTo(at, node.Id) || at.CurrentNode != node.Id || at.Phase != RunPhase.Battle || at.PendingHazard == "") continue;
                Assert.AreEqual(node.Hazard, at.PendingHazard);
                Assert.AreEqual(c.Config.HazardScrapPercent, at.PendingRewardPercent);
                checkedOne = true;
            }
            Assert.IsTrue(checkedOne, "some seed walks into a hazard fight");
        }

        // ---------------------------------------------------------------- sectors

        /// <summary>A run standing in the gate's yards after the first gate has fallen.</summary>
        RunState AtSectorClear(RunContent f, long seed = 3, bool killNemesis = false)
        {
            var r = RunRules.NewRun(seed, f);
            r.Phase = RunPhase.Battle;
            r.CurrentNode = r.Nodes.First(n => n.Kind == NodeKind.Boss).Id;
            r.PendingEncounter = r.Current.Encounter;
            if (killNemesis) r.Nemesis.Alive = false;
            TestRuns.Win(r, f);
            return r;
        }

        [Test]
        public void TheFirstGateOpensOntoASecondSectorNotTheEnd()
        {
            foreach (string id in ContentLoader.Factions)
            {
                var f = ContentLoader.Load(id);
                Assert.AreEqual(4, f.Config.Sectors, id);
                var info = f.Faction.SectorInfo(2);
                foreach (string text in new[] { info.Name, info.MapArt, info.BattleArt, info.BossName, info.BossHail, info.Arrival, info.WinAhead, info.WinBehind, info.Outpaced })
                    Assert.IsNotEmpty(text, id);
                Assert.AreNotEqual(f.Faction.SectorInfo(1).Name, info.Name);

                var r = RunRules.NewRun(3, f);
                r.Flagship.Hull = 5;
                r.Escort.Alive = false;
                r.Darts = 0;
                r.Deck.Add(new DeckCard("fire_on_deck", -1));
                r.Phase = RunPhase.Battle;
                r.CurrentNode = r.Nodes.First(n => n.Kind == NodeKind.Boss).Id;
                r.PendingEncounter = r.Current.Encounter;
                TestRuns.Win(r, f);

                Assert.AreEqual(RunResult.Ongoing, r.Result, id);
                Assert.AreEqual(RunPhase.SectorClear, r.Phase, id);
                Assert.AreEqual(r.Flagship.MaxHull, r.Flagship.Hull, "mended in the gate's yards");
                Assert.IsTrue(r.Escort.Alive, "a lost escort is replaced");
                Assert.AreEqual(r.MaxDarts, r.Darts);
                Assert.AreEqual(0, r.JunkCount());
                Assert.AreEqual(3, r.SectorRelics.Count);
                Assert.IsNotNull(RunRules.EnterNextSector(r, f, -1), "something has to be taken");
                Assert.IsNotNull(RunRules.EnterNextSector(r, f, 5));
                string pick = r.SectorRelics[1];
                Assert.IsNull(RunRules.EnterNextSector(r, f, 1));

                Assert.Contains(pick, r.Relics);
                Assert.AreEqual(2, r.Sector);
                Assert.AreEqual(RunPhase.Map, r.Phase);
                Assert.AreEqual(-1, r.CurrentNode);
                Assert.AreEqual(0, r.PlayerProgress);
                Assert.That(r.ConcordProgress, Is.InRange(0, 15));
                Assert.IsTrue(r.Nodes.All(n => !n.Visited));
                Assert.AreEqual(3, RunRules.Choices(r).Count);
                var gate = r.Nodes.Single(n => n.Kind == NodeKind.Boss);
                Assert.AreEqual(2, f.Encounter(gate.Encounter).Sector, "the second sector has its own gate fight");
                Assert.AreEqual(RunJson.ToJson(r), RunJson.ToJson(RunJson.FromJson(RunJson.ToJson(r))));
            }
        }

        [Test]
        public void TheSecondSectorDrawsTheEventsTheFirstDidNot()
        {
            var r = AtSectorClear(c);
            var first = new HashSet<string>(r.Nodes.Where(n => n.Kind == NodeKind.Event).Select(n => n.Event));
            Assert.IsNull(RunRules.EnterNextSector(r, c, 0));
            var second = r.Nodes.Where(n => n.Kind == NodeKind.Event).Select(n => n.Event).ToList();
            int unseen = c.Events.Count - first.Count;
            Assert.GreaterOrEqual(second.Count(e => !first.Contains(e)), System.Math.Min(unseen, second.Count), "new events come before repeats");
        }

        [Test]
        public void ACommanderWhoGotAwayIsWaitingInTheNextSectorAndADeadOneIsReplaced()
        {
            var r = AtSectorClear(c);
            string id = r.Nemesis.Id;
            r.Nemesis.Rank = 2;
            r.Nemesis.FellBack = true;
            r.Nemesis.Scars.Add("a burn the length of the prow");
            Assert.IsNull(RunRules.EnterNextSector(r, c, 0));
            Assert.AreEqual(id, r.Nemesis.Id);
            Assert.AreEqual(2, r.Nemesis.Rank, "they kept what they learned");
            Assert.AreEqual(1, r.Nemesis.Scars.Count);
            Assert.IsTrue(r.Nemesis.Hunting || r.Nemesis.FellBack);
            if (r.Nemesis.Hunting) Assert.AreEqual(NodeKind.Nemesis, r.Node(r.Nemesis.Node).Kind);

            var widowed = AtSectorClear(c, 3, killNemesis: true);
            string dead = widowed.Nemesis.Id;
            Assert.IsNull(RunRules.EnterNextSector(widowed, c, 0));
            Assert.AreNotEqual(dead, widowed.Nemesis.Id, "another commander takes up the hunt");
            Assert.IsTrue(widowed.Nemesis.Alive);
            Assert.AreEqual(1, widowed.Nemesis.Rank);
        }

        // ---------------------------------------------------------------- story

        [Test]
        public void TheBriefingIsShownOnceAndBeingOvertakenIsRemarkedOnOnce()
        {
            foreach (string id in ContentLoader.Factions)
            {
                var f = ContentLoader.Load(id);
                Assert.Greater(f.Faction.Briefing.Length, 200, id);
                Assert.IsNotEmpty(f.Faction.RivalPasses, id);
                Assert.IsNotEmpty(f.Faction.ThirdPasses, id);
                foreach (var n in f.Nemeses) Assert.IsNotEmpty(n.Epitaph, n.Id);

                var r = RunRules.NewRun(4, f);
                Assert.IsFalse(r.BriefingSeen);
                RunRules.DismissBriefing(r);
                Assert.IsTrue(RunJson.FromJson(RunJson.ToJson(r)).BriefingSeen);

                RunRules.Travel(r, f, RunRules.Choices(r)[0].Id);
                r.Phase = RunPhase.Map;
                r.ConcordProgress = r.PlayerProgress + 30;
                r.ChorusProgress = r.PlayerProgress + 30;
                RunRules.Travel(r, f, RunRules.Choices(r)[0].Id);
                Assert.IsTrue(r.RivalPassed && r.ThirdPassed);
                Assert.Contains(f.Faction.RivalPasses, r.Journal);
                Assert.Contains(f.Faction.ThirdPasses, r.Journal);
                int lines = r.Journal.Count(l => l == f.Faction.RivalPasses);
                r.Phase = RunPhase.Map;
                RunRules.Travel(r, f, RunRules.Choices(r)[0].Id);
                Assert.AreEqual(lines, r.Journal.Count(l => l == f.Faction.RivalPasses), "said once");
            }
        }

        [Test]
        public void AnEventCanHandOverARelic()
        {
            foreach (string id in ContentLoader.Factions)
            {
                var f = ContentLoader.Load(id);
                var ev = f.Event("black_market");
                int buy = ev.Choices.FindIndex(x => x.Outcomes.Any(o => o.Kind == OutcomeKind.GainRelic));
                var r = RunRules.NewRun(2, f);
                r.Phase = RunPhase.Event;
                r.EventId = ev.Id;
                r.Scrap = 10;
                Assert.IsNotNull(RunRules.ChooseEvent(r, f, buy), "it is not free");
                r.Scrap = 60;
                Assert.IsNull(RunRules.ChooseEvent(r, f, buy));
                Assert.AreEqual(1, r.Relics.Count);
                Assert.IsFalse(f.Relic(r.Relics[0]).Trophy);
                StringAssert.Contains(f.Relic(r.Relics[0]).Name, r.EventResult);
                Assert.GreaterOrEqual(f.Events.Count, 9, id);
            }
        }

        // ---------------------------------------------------------------- saves and whole runs

        [Test]
        public void TheNemesisRelicsAndJumpLanesSurviveASave()
        {
            var r = AtHail();
            Fight(r);
            End(r, BattleOutcome.Victory, escaped: true, hurtBy: "craft");
            RunRules.GainRelic(r, c, "tithe_ledger");

            var loaded = RunJson.FromJson(RunJson.ToJson(r));
            Assert.AreEqual(r.Nemesis.Id, loaded.Nemesis.Id);
            Assert.AreEqual(r.Nemesis.Rank, loaded.Nemesis.Rank);
            Assert.AreEqual(r.Nemesis.Node, loaded.Nemesis.Node);
            Assert.AreEqual("craft", loaded.Nemesis.Adaptation);
            CollectionAssert.AreEqual(r.Nemesis.Scars, loaded.Nemesis.Scars);
            CollectionAssert.AreEqual(r.Relics, loaded.Relics);
            CollectionAssert.AreEqual(r.Nodes.SelectMany(n => n.Jumps).ToList(), loaded.Nodes.SelectMany(n => n.Jumps).ToList());
            Assert.AreEqual(RunJson.ToJson(r), RunJson.ToJson(loaded));
        }

        [Test]
        public void BotRunsMeetTheirNemesisAndStillEnd()
        {
            int met = 0, killed = 0, returned = 0;
            for (long seed = 1; seed <= 12; seed++)
            {
                var r = RunBot.Play(seed, c);
                Assert.AreEqual(RunPhase.Over, r.Phase, $"seed {seed}");
                if (r.Nemesis.Meetings > 0) met++;
                if (r.Nemesis.LastOutcome == NemesisOutcome.Killed) killed++;
                if (r.Nemesis.Rank > 1) returned++;
            }
            Assert.Greater(met, 3, "the bot should run into its nemesis in a fair share of runs");
            Assert.Greater(killed + returned, 0);
        }
    }
}
