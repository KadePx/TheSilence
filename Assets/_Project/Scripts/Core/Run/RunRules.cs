using System;
using System.Collections.Generic;
using System.Linq;
using Silence.Core.Battle;
using Silence.Core.Hex;
using Silence.Core.Open;
using Silence.Core.Random;

namespace Silence.Core.Run
{
    /// <summary>
    /// The run loop: travel between map nodes, fight, take rewards, answer events, refit at shipyards.
    /// Pure and deterministic like the battle rules: every random choice comes from the RNG position
    /// stored in the <see cref="RunState"/>, so a seed and a list of choices replay the same run.
    /// Each method returns null on success or the reason nothing changed.
    /// </summary>
    public static class RunRules
    {
        public const int FlagshipIndex = 0, EscortIndex = 1;
        /// <summary>Id of the encounter built from the run's nemesis instead of read from data.</summary>
        public const string NemesisEncounterId = "nemesis";

        // ================================================================ rng

        static Pcg32 Rng(RunState r) => Pcg32.FromState(unchecked((ulong)r.RngState), unchecked((ulong)r.RngIncrement));

        static void Keep(RunState r, Pcg32 rng)
        {
            r.RngState = unchecked((long)rng.State);
            r.RngIncrement = unchecked((long)rng.Increment);
        }

        // ================================================================ new run

        public static RunState NewRun(long seed, RunContent c, string starter = null)
        {
            var cfg = c.Config;
            var r = new RunState
            {
                Seed = seed, Faction = c.Faction.Id, Scrap = cfg.StartScrap, Ordinals = cfg.StartOrdinals, MaxOrdinals = cfg.MaxOrdinals,
                Darts = cfg.StartDarts, MaxDarts = cfg.MaxDarts, BossLayer = cfg.Layers,
                ConcordProgress = cfg.ConcordStart, ChorusProgress = cfg.ChorusStart,
            };
            var rng = new Pcg32(unchecked((ulong)seed), 77UL);

            var flag = UnitLibrary.Get(c.Faction.FlagshipUnit);
            var escort = UnitLibrary.Get(c.Faction.EscortUnit);
            r.Ships.Add(new ShipState { Unit = c.Faction.FlagshipUnit, Name = flag.Name, Hull = flag.Hull, MaxHull = flag.Hull });
            r.Ships.Add(new ShipState { Unit = c.Faction.EscortUnit, Name = escort.Name, Hull = escort.Hull, MaxHull = escort.Hull });

            foreach (string id in cfg.StarterModules)
            {
                var m = c.Module(id);
                r.Modules.Add(id);
                foreach (string card in m.Cards) r.Deck.Add(new DeckCard(card, FlagshipIndex));
                r.Flagship.MaxHull += m.Hull;
                r.Flagship.Hull += m.Hull;
            }
            r.Deck.AddRange(cfg.StarterCards);
            // a starter capital other than the faction's own flagship: its hull, its weapons, and maybe no escort
            var start = string.IsNullOrEmpty(starter) ? null : c.Hulls.Find(h => h.Id == starter && h.Starter);
            if (start != null)
            {
                r.Starter = start.Id;
                if (start.Unit != c.Faction.FlagshipUnit || start.Fit.Count > 0)
                {
                    var spec = UnitLibrary.Get(start.Unit);
                    int extra = r.Flagship.MaxHull - flag.Hull; // what the modules add
                    r.Flagship.Unit = start.Unit;
                    r.Flagship.Name = string.IsNullOrEmpty(start.ShipName) ? start.Name : start.ShipName;
                    r.Flagship.MaxHull = r.Flagship.Hull = spec.Hull + extra;
                    r.Flagship.HullId = start.Id;
                    r.Flagship.Fit = start.Hardpoints.Select(_ => -1).ToList();
                }
                if (start.Alone)
                {
                    r.Ships.RemoveAt(1);
                    r.Deck.RemoveAll(d => d.Ship == 1);
                }
            }
            // the fleet's hulls and hold, for a field run (the hex board reads the deck)
            Fleet.Ensure(r, c);
            if (start != null && r.Flagship.HullId == start.Id && start.Fit.Count > 0 && Fleet.Fitted(r).All(f => f.ship != FlagshipIndex))
                for (int k = 0; k < start.Fit.Count && k < start.Hardpoints.Count; k++)
                    if (Fleet.IsItem(start.Fit[k])) Fleet.Give(r, c, start.Fit[k], FlagshipIndex, k);

            r.Approval = c.Faction.StartApproval;
            foreach (string id in c.Faction.StarterOfficers) r.Officers.Add(new OfficerState { Id = c.Officer(id).Id });

            if (c.Nemeses.Count > 0) r.Nemesis = new NemesisState { Id = rng.Pick(c.Nemeses).Id, Alive = true };
            BuildSector(r, c, rng);
            Keep(r, rng);
            r.Journal.Add(c.Faction.OpeningJournal);
            return r;
        }

        /// <summary>Lay out the sector the fleet is entering: a new map, its jump lanes, where the commander waits, its hazards.</summary>
        static void BuildSector(RunState r, RunContent c, Pcg32 rng)
        {
            var cfg = c.Config;
            r.Nodes.Clear();
            r.CurrentNode = -1;
            GenerateMap(r, c, rng);
            DealSpoils(r, c);
            AddJumpLanes(r, cfg, rng);
            if (r.Nemesis.Alive && r.Nemesis.Id != "")
            {
                int before = r.ConcordProgress;
                r.Nemesis.FellBack = false;
                r.Nemesis.Node = -1;
                PlaceNemesis(r, c, rng, 2);
                if (r.Nemesis.FellBack) r.ConcordProgress = before; // a map with no lane for them: no head start for it
            }
            // The Prime's orders for this sector: two are read out, one is taken.
            r.Edict = new EdictState();
            r.EdictChoices.Clear();
            if (c.Edicts.Count > 0)
            {
                var pool = c.Edicts.Where(e => e.Kind != "kill_commander" || r.Nemesis.Hunting).ToList();
                rng.Shuffle(pool);
                r.EdictChoices = pool.Take(2).Select(e => e.Id).ToList();
            }
            // Hazards: some of the fights past the opening are in a storm, a nebula or a dense field, and pay more for it.
            foreach (var n in r.Nodes)
                if ((n.Kind == NodeKind.Battle || n.Kind == NodeKind.Elite) && n.Layer >= 2 && rng.Chance(cfg.HazardChance)) n.Hazard = rng.Pick(Hazards.All);
        }

        // ================================================================ edicts

        /// <summary>Take one of the Edicts read out for this sector. There is no declining both.</summary>
        public static string AcceptEdict(RunState r, RunContent c, int index)
        {
            if (index < 0 || index >= r.EdictChoices.Count) return "no such Edict";
            r.Edict = new EdictState { Id = r.EdictChoices[index] };
            r.EdictChoices.Clear();
            r.Journal.Add($"Edict of the Prime: {c.Edict(r.Edict.Id).Name}.");
            return null;
        }

        /// <summary>How the Edict in force stands, for the screen: "6 of 10 Ordinals expended", "Broken", "So far obeyed".</summary>
        public static string EdictProgress(RunState r, RunContent c)
        {
            if (string.IsNullOrEmpty(r.Edict.Id)) return "";
            var e = c.Edict(r.Edict.Id);
            if (r.Edict.Verdict == 1) return "Obeyed";
            if (r.Edict.Verdict == 2 || r.Edict.Failed) return "Broken";
            switch (e.Kind)
            {
                case "expend": return $"{Math.Min(r.Edict.Progress, e.Amount)} of {e.Amount} Ordinals expended";
                case "austerity": return $"{r.Edict.Progress} of {e.Amount} yard services used";
                case "win_elite": return r.Edict.Progress > 0 ? "Done" : "No elite beaten yet";
                case "kill_commander": return CommanderDead(r) ? "Done" : "The commander lives";
                case "arrive_first": return ConcordAhead(r) ? $"The {c.Faction.RivalName} is ahead" : "You are ahead";
                default: return "So far obeyed";
            }
        }

        /// <summary>This sector's commander has been destroyed (not dodged, not driven off).</summary>
        static bool CommanderDead(RunState r) => !string.IsNullOrEmpty(r.Nemesis.Id) && !r.Nemesis.Alive;

        /// <summary>Would the Edict be judged obeyed if the fleet reached the gate now?</summary>
        public static bool EdictObeyed(RunState r, RunContent c)
        {
            if (string.IsNullOrEmpty(r.Edict.Id) || r.Edict.Failed) return false;
            var e = c.Edict(r.Edict.Id);
            switch (e.Kind)
            {
                case "expend": return r.Edict.Progress >= e.Amount;
                case "austerity": return r.Edict.Progress <= e.Amount;
                case "win_elite": return r.Edict.Progress > 0;
                case "kill_commander": return CommanderDead(r);
                case "arrive_first": return !ConcordAhead(r);
                default: return true; // no_standoff, keep_escort: obeyed unless broken
            }
        }

        /// <summary>The gate is reached: the Edict is judged, and paid for either way.</summary>
        static void JudgeEdict(RunState r, RunContent c)
        {
            if (!r.Edict.InForce) return;
            var e = c.Edict(r.Edict.Id);
            if (EdictObeyed(r, c))
            {
                r.Edict.Verdict = 1;
                r.Scrap += e.RewardScrap;
                if (e.RewardMaxOrdinals > 0)
                {
                    r.MaxOrdinals += e.RewardMaxOrdinals;
                    r.Ordinals = r.MaxOrdinals;
                }
                if (e.RewardHull > 0)
                {
                    r.Flagship.MaxHull += e.RewardHull;
                    r.Flagship.Hull += e.RewardHull;
                }
                if (e.RewardRelic)
                {
                    var pool = RelicPool(r, c);
                    if (pool.Count > 0) GainRelic(r, c, pool[(int)(((ulong)r.Seed + (ulong)r.Sector * 17UL + (ulong)r.Relics.Count) % (ulong)pool.Count)].Id);
                }
                r.Journal.Add($"The Edict was obeyed: {e.Name}. Lumen is pleased, in the way that it is.");
            }
            else
            {
                r.Edict.Verdict = 2;
                r.Ordinals = Math.Max(0, r.Ordinals - c.Config.EdictPenaltyOrdinals);
                if (!r.Field) r.Deck.Add(new DeckCard("inquisitor_aboard", -1)); // junk: a field run collects none
                r.Journal.Add($"The Edict was broken: {e.Name}. An Inquisitor has come aboard to find out why.");
            }
        }

        /// <summary>What obeying the Edict earns, in a line.</summary>
        public static string EdictReward(RunContent c, EdictDef e)
        {
            var parts = new List<string>();
            if (e.RewardScrap > 0) parts.Add($"+{e.RewardScrap} scrap");
            if (e.RewardMaxOrdinals > 0) parts.Add($"+{e.RewardMaxOrdinals} maximum Ordinals, vats refilled");
            if (e.RewardHull > 0) parts.Add($"flagship +{e.RewardHull} max hull");
            if (e.RewardRelic) parts.Add("a relic");
            return string.Join(", ", parts);
        }

        // ================================================================ between sectors

        /// <summary>
        /// The gate has fallen and there is another sector beyond it. The fleet is patched up in the gate's own yards,
        /// the race carries over as a lead (nobody is more than a node and a half ahead or behind), and there is one
        /// thing worth taking from the wreck of the gate fleet.
        /// </summary>
        static void ClearSector(RunState r, RunContent c, Pcg32 rng)
        {
            var cfg = c.Config;
            foreach (var ship in r.Ships.Where(x => x.Alive)) ship.Hull += (ship.MaxHull - ship.Hull) * cfg.SectorRepairPercent / 100;
            foreach (var o in r.Officers) o.Wounded = false;
            r.Deck.RemoveAll(d => d.Ship < 0);
            // The gate's yards are yours for a day: a lost escort is replaced, the hangar and the crew are made up.
            if (r.Escort != null && !r.Escort.Alive)
            {
                r.Escort.Alive = true;
                r.Escort.Hull = r.Escort.MaxHull;
            }
            r.Darts = r.MaxDarts;
            r.Ordinals = r.MaxOrdinals;
            // one for what the fleet flies, a temptation that brings its own gun, and one more
            r.SectorRelicArms = new List<string>();
            r.SectorRelics = RelicOffer(r, c, rng, 3, r.Field ? r.SectorRelicArms : null);
            while (r.SectorRelicArms.Count < r.SectorRelics.Count) r.SectorRelicArms.Add("");
            // past the first gate the Silence makes an offer of its own: the third relic is a cursed one
            var cursed = c.Relics.Where(x => x.Cursed && !r.Relics.Contains(x.Id) && (r.Field || !x.FieldOnly)).ToList();
            if (r.Sector >= 2 && cursed.Count > 0)
            {
                string offer = rng.Pick(cursed).Id;
                if (r.SectorRelics.Count >= 3) { r.SectorRelics[2] = offer; r.SectorRelicArms[2] = ""; }
                else { r.SectorRelics.Add(offer); r.SectorRelicArms.Add(""); }
            }
            r.Reward.Active = false;
            r.Shop.Active = false;
            r.Phase = RunPhase.SectorClear;
        }

        /// <summary>Take one of the relics on offer between sectors (-1 for none) and jump into the next sector.</summary>
        public static string EnterNextSector(RunState r, RunContent c, int relicIndex)
        {
            if (r.Phase != RunPhase.SectorClear) return "the gate is not open";
            if (relicIndex >= r.SectorRelics.Count) return "no such relic";
            if (relicIndex < 0 && r.SectorRelics.Count > 0) return "take something from the wreck first";
            if (relicIndex >= 0)
            {
                GainRelic(r, c, r.SectorRelics[relicIndex]);
                // a temptation brings its gun: fitted where there is room for it, otherwise loose in the hold
                string arms = r.SectorRelicArms != null && relicIndex < r.SectorRelicArms.Count ? r.SectorRelicArms[relicIndex] : "";
                if (r.Field && Fleet.IsItem(arms))
                {
                    Fleet.Add(r, c, arms, FlagshipIndex);
                    r.Journal.Add($"{c.Relic(r.SectorRelics[relicIndex]).Name} brought its own gun: {ArmsLabel(arms)}.");
                }
            }
            r.SectorRelics.Clear();
            r.SectorRelicArms?.Clear();

            var rng = Rng(r);
            // a gate that opens straight onto another fight: no new sector, no yard, the next battle is now
            var gate = c.Encounters.Find(e => e.Id == r.LastGate);
            if (gate != null && gate.Then != "" && Math.Max(1, gate.Sector) == r.Sector)
            {
                r.PendingEncounter = gate.Then;
                r.PendingHazard = "";
                r.PendingRewardPercent = 100;
                r.Journal.Add($"{c.Encounter(gate.Then).Name}.");
                r.Phase = RunPhase.Battle;
                Keep(r, rng);
                return null;
            }
            int Lead(int progress) => Math.Max(-15, Math.Min(15, progress - r.PlayerProgress));
            int rival = Lead(r.ConcordProgress), third = Lead(r.ChorusProgress);
            r.Sector++;
            r.PlayerProgress = 0;
            r.ConcordProgress = Math.Max(0, rival);
            r.ChorusProgress = Math.Max(0, third);
            r.VennEnraged = false;
            // Hollow Crown: the flagship pays for it at every gate
            if (HasPerk(r, c, "hollow_crown") && r.Flagship.Alive)
            {
                r.Flagship.MaxHull = Math.Max(8, r.Flagship.MaxHull - HollowCrownCost);
                r.Flagship.Hull = Math.Min(r.Flagship.Hull, r.Flagship.MaxHull);
                r.Journal.Add($"The Hollow Crown took {HollowCrownCost} hull from the flagship for good.");
            }
            r.RivalPassed = r.ThirdPassed = false;
            // A dead commander is replaced by another who has heard what happened; a live one is back on your trail.
            if (!r.Nemesis.Alive && c.Nemeses.Count > 1)
            {
                var others = c.Nemeses.Where(n => n.Id != r.Nemesis.Id).ToList();
                r.Nemesis = new NemesisState { Id = rng.Pick(others).Id, Alive = true };
            }
            BuildSector(r, c, rng);
            Keep(r, rng);
            r.Journal.Add($"{c.Faction.SectorInfo(r.Sector).Name}.");
            r.Phase = RunPhase.Map;
            return null;
        }

        // ================================================================ map

        static void GenerateMap(RunState r, RunContent c, Pcg32 rng)
        {
            int last = r.BossLayer;
            var layers = new List<List<MapNode>>();
            var events = c.Events.Select(e => e.Id).ToList();
            rng.Shuffle(events);
            // Only some of the written events turn up in any one sector: the rest are for another run.
            // A later sector draws on the events the fleet has not met yet, before any it has.
            events = events.Where(e => !r.SeenEvents.Contains(e)).Concat(events.Where(e => r.SeenEvents.Contains(e))).ToList();
            // The rest wait in reserve: one is dealt only to break up a long run of fights.
            var reserve = events.ToList();
            int dealt = c.Config.EventsPerSector > 0 ? Math.Min(c.Config.EventsPerSector, events.Count) : events.Count;
            int nextEvent = 0;

            for (int layer = 0; layer <= last; layer++)
            {
                int count = layer == last ? 1 : layer == last - 1 ? 2 : layer == 0 ? 3 : rng.Range(2, 5);
                var nodes = new List<MapNode>();
                for (int i = 0; i < count; i++)
                {
                    var n = new MapNode { Id = r.Nodes.Count, Layer = layer, Lane = count == 1 ? 15 : i * 30 / (count - 1) };
                    n.Kind = layer == last ? NodeKind.Boss : layer == last - 1 ? NodeKind.Shipyard : NodeKind.Battle;
                    r.Nodes.Add(n);
                    nodes.Add(n);
                }
                layers.Add(nodes);
            }
            Link(layers, rng);

            // Kinds are dealt layer by layer along the links, so every route is a mix, not just every layer.
            var parents = r.Nodes.ToDictionary(n => n.Id, n => new List<MapNode>());
            foreach (var n in r.Nodes) foreach (int id in n.Next) parents[id].Add(n);
            // The yards the map promises come first: one halfway across, so a mauled fleet has somewhere to go,
            // and one a third of the way, so a fleet can grow early.
            var promised = new HashSet<int>();
            foreach (int L in new[] { last / 2, Math.Max(2, last / 3) })
                if (L > 0 && L < last - 1 && !layers[L].Any(n => promised.Contains(n.Id)))
                    promised.Add(layers[L][rng.NextInt(layers[L].Count)].Id);
            var fights = new Dictionary<int, int>();
            var unknowns = new Dictionary<int, int>();
            void Count(MapNode n)
            {
                fights[n.Id] = IsFight(n.Kind) ? 1 + parents[n.Id].Select(p => fights[p.Id]).DefaultIfEmpty(0).Max() : 0;
                unknowns[n.Id] = n.Kind == NodeKind.Event ? 1 + parents[n.Id].Select(p => unknowns[p.Id]).DefaultIfEmpty(0).Max() : 0;
            }
            foreach (var n in layers[0]) Count(n);

            // What a node may be, given what leads into it, with the odds of each.
            List<(NodeKind kind, int weight)> Options(MapNode n, List<MapNode> row, bool forChoice = false)
            {
                var into = parents[n.Id];
                bool fightsFull = into.Any(p => fights[p.Id] >= MaxFightsInARow);
                bool unknownsFull = into.Any(p => unknowns[p.Id] >= MaxEventsInARow);
                // Past the sector's share of events, one more is dealt only to break a run of fights or to give a layer a choice.
                bool eventLeft = nextEvent < dealt || ((fightsFull || forChoice) && nextEvent < reserve.Count);
                var options = new List<(NodeKind, int)>();
                if (!fightsFull) options.Add((NodeKind.Battle, 46));
                // Where a full run of fights meets a full run of unknowns, one unknown too many beats one fight too many.
                if ((!unknownsFull || fightsFull) && eventLeft) options.Add((NodeKind.Event, 30));
                if (!fightsFull && n.Layer >= 3 && !into.Any(p => p.Kind == NodeKind.Elite)) options.Add((NodeKind.Elite, 10));
                if (n.Layer >= 2 && n.Layer <= last - 3 && !row.Any(x => x != n && x.Kind == NodeKind.Shipyard)
                    && !into.Any(p => p.Kind == NodeKind.Shipyard) && !n.Next.Any(id => promised.Contains(id)))
                    options.Add((NodeKind.Shipyard, 14));
                return options;
            }
            void Deal(MapNode n, List<(NodeKind kind, int weight)> options)
            {
                if (n.Kind == NodeKind.Event) { nextEvent--; reserve.Remove(n.Event); reserve.Insert(nextEvent, n.Event); }
                n.Event = "";
                                if (options.Count == 0) { n.Kind = NodeKind.Battle; return; }
                int roll = rng.NextInt(options.Sum(o => o.weight)), pick = 0;
                while (roll >= options[pick].weight) roll -= options[pick++].weight;
                n.Kind = options[pick].kind;
                if (n.Kind == NodeKind.Event) n.Event = reserve[nextEvent++];
            }

            for (int layer = 1; layer <= last - 2; layer++)
            {
                var row = layers[layer];
                foreach (var n in row) n.Kind = NodeKind.Battle;
                foreach (var n in row)
                {
                    if (promised.Contains(n.Id)) n.Kind = NodeKind.Shipyard;
                    else Deal(n, Options(n, row));
                }
                // A layer is never all one thing: it has to be a choice.
                if (row.Count > 1 && row.All(n => n.Kind == row[0].Kind))
                {
                    var free = row.Where(n => !promised.Contains(n.Id)).ToList();
                    rng.Shuffle(free);
                    foreach (var n in free)
                    {
                        var other = Options(n, row, true).Where(o => o.kind != n.Kind).ToList();
                        if (other.Count == 0) continue;
                        Deal(n, other);
                        break;
                    }
                }
                foreach (var n in row) Count(n);
            }

            foreach (var n in r.Nodes)
                if (n.Kind == NodeKind.Event && !r.SeenEvents.Contains(n.Event)) r.SeenEvents.Add(n.Event);

            foreach (var n in r.Nodes)
            {
                switch (n.Kind)
                {
                    case NodeKind.Battle:
                        n.Encounter = PickEncounter(c, rng, n.Layer <= 1 ? 0 : 1, r.Sector);
                        break;
                    case NodeKind.Elite:
                        n.Encounter = PickEncounter(c, rng, 2, r.Sector);
                        break;
                    case NodeKind.Boss:
                        n.Encounter = PickGate(c, rng, r.Sector);
                        break;
                }
            }
        }

        // ---------------------------------------------------------------- spoils

        /// <summary>What a battle node can pay besides scrap, in the order of <see cref="RunConfig.SpoilWeights"/>.</summary>
        public static readonly string[] Spoils = { "arms", "upgrade", "salvage" };

        /// <summary>
        /// Every battle node gets a spoil: Arms, Upgrade or Salvage, at the run file's odds. They come from a stream of
        /// their own (the seed and the sector), so the map, its fights and everything after are what they were without them.
        /// A layer with more than one battle never offers the same spoil at all of them.
        /// </summary>
        static void DealSpoils(RunState r, RunContent c)
        {
            var w = c.Config.SpoilWeights;
            foreach (var n in r.Nodes) n.Spoil = "";
            if (w == null || w.Count < Spoils.Length || w.Take(Spoils.Length).Sum(x => Math.Max(0, x)) <= 0) return;
            var rng = new Pcg32(unchecked((ulong)r.Seed * 1000003UL + (ulong)r.Sector), 103UL);
            string Roll(string not)
            {
                int total = 0;
                for (int i = 0; i < Spoils.Length; i++) if (Spoils[i] != not) total += Math.Max(0, w[i]);
                if (total <= 0) return not;
                int roll = rng.NextInt(total);
                for (int i = 0; i < Spoils.Length; i++)
                {
                    if (Spoils[i] == not) continue;
                    roll -= Math.Max(0, w[i]);
                    if (roll < 0) return Spoils[i];
                }
                return not;
            }
            foreach (var row in r.Nodes.Where(n => n.Kind == NodeKind.Battle).GroupBy(n => n.Layer).OrderBy(g => g.Key))
            {
                var fights = row.OrderBy(n => n.Id).ToList();
                foreach (var n in fights) n.Spoil = Roll(null);
                // a choice of lanes is a choice of spoils
                if (fights.Count > 1 && fights.All(n => n.Spoil == fights[0].Spoil))
                {
                    var n = fights[rng.NextInt(fights.Count)];
                    n.Spoil = Roll(n.Spoil);
                }
            }
        }

        /// <summary>The spoil a fight at this node pays: a battle node's own; nothing at an elite, a gate, the commander's lane or anything else.</summary>
        public static string SpoilAt(MapNode n) => n != null && n.Kind == NodeKind.Battle ? n.Spoil ?? "" : "";

        /// <summary>The spoil's name, for the map: "Arms".</summary>
        public static string SpoilName(string spoil) => string.IsNullOrEmpty(spoil) ? "" : char.ToUpperInvariant(spoil[0]) + spoil.Substring(1);

        /// <summary>What a spoil pays, in words: "two new guns to choose from".</summary>
        public static string SpoilText(RunContent c, string spoil)
        {
            switch (spoil)
            {
                case "arms": return "two new guns to choose from, of the families you fly first";
                case "upgrade": return "two marks for one of your guns to choose from";
                case "salvage": return $"one pick fewer, and {c.Config.SpoilSalvagePercent}% more {c.Faction.ScrapName}";
                default: return "";
            }
        }

        /// <summary>Whether a spoil does something for this fleet: Arms with a free hardpoint for a gun, Upgrade with a gun that can take two more marks.</summary>
        public static bool SpoilFits(RunState r, RunContent c, string spoil)
        {
            switch (spoil)
            {
                case "arms":
                    for (int s = 0; s < r.Ships.Count; s++)
                        foreach (string size in new[] { Fleet.Small, Fleet.Medium, Fleet.Large })
                            if (Fleet.RoomFor(r, c, s, size) == Fleet.Room.Free) return true;
                    return false;
                case "upgrade": return MarkPath(r).Count > 0;
                default: return false;
            }
        }

        /// <summary>What turning a field reward down pays: the wrecks stripped for scrap.</summary>
        public static int SkipScrap(RunState r, RunContent c) => c.Config.SkipScrap + c.Config.SkipScrapPerSector * Math.Max(1, r.Sector);

        /// <summary>
        /// The fitted items with at least two upgrades left to choose between, guns first: an Upgrade spoil offers two
        /// of one of them. Each group is that item's options.
        /// </summary>
        static List<List<RewardPick>> MarkPath(RunState r)
        {
            if (!r.Field || r.Hold.Count == 0) return new List<List<RewardPick>>();
            var groups = UpgradeOptions(r).GroupBy(u => u.Item).Select(g => g.ToList()).Where(g => g.Count >= 2).ToList();
            bool Gun(List<RewardPick> g) => g.Any(u => u.Upgrade == "damage" || u.Upgrade == "range" || u.Upgrade == "stacks");
            var guns = groups.Where(Gun).ToList();
            return guns.Count > 0 ? guns : groups;
        }

        /// <summary>Most fights (battle, elite, nemesis) a route may hold back to back.</summary>
        public const int MaxFightsInARow = 3;
        /// <summary>Most unknowns (events) a route may hold back to back; one more only where a full run of fights joins it.</summary>
        public const int MaxEventsInARow = 2;

        static bool IsFight(NodeKind k) => k == NodeKind.Battle || k == NodeKind.Elite || k == NodeKind.Nemesis;

        /// <summary>Joins each layer to the next without crossing lines; every node is reached and leads on.</summary>
        static void Link(List<List<MapNode>> layers, Pcg32 rng)
        {
            for (int layer = 0; layer < layers.Count - 1; layer++)
            {
                var a = layers[layer];
                var b = layers[layer + 1];
                var primary = new int[a.Count];
                for (int i = 0; i < a.Count; i++)
                {
                    primary[i] = a.Count == 1 ? 0 : (i * (b.Count - 1) * 2 + (a.Count - 1)) / ((a.Count - 1) * 2);
                    a[i].Next.Add(b[primary[i]].Id);
                }
                for (int j = 0; j < b.Count; j++)
                {
                    if (a.Any(n => n.Next.Contains(b[j].Id))) continue;
                    int i = b.Count == 1 ? 0 : (j * (a.Count - 1) * 2 + (b.Count - 1)) / ((b.Count - 1) * 2);
                    a[i].Next.Add(b[j].Id);
                }
                for (int i = 0; i < a.Count; i++)
                {
                    int extra = primary[i] + 1;
                    bool crosses = i + 1 < a.Count && primary[i + 1] < extra;
                    if (extra < b.Count && !crosses && !a[i].Next.Contains(b[extra].Id) && rng.Chance(50)) a[i].Next.Add(b[extra].Id);
                }
                foreach (var n in a) n.Next.Sort();
            }
        }

        /// <summary>
        /// A few risky jump lanes that skip a layer: two nodes of progress for one jump's worth of the rivals'
        /// time, paid for in hull (and in the node you never visit).
        /// </summary>
        static void AddJumpLanes(RunState r, RunConfig cfg, Pcg32 rng)
        {
            var sources = r.Nodes.Where(n => n.Layer >= 1 && n.Layer <= r.BossLayer - 4).ToList();
            rng.Shuffle(sources);
            int made = 0;
            var usedLayers = new HashSet<int>();
            foreach (var from in sources)
            {
                if (made >= cfg.JumpLanes) break;
                if (usedLayers.Contains(from.Layer)) continue;
                var targets = r.Nodes.Where(n => n.Layer == from.Layer + 2 && Math.Abs(n.Lane - from.Lane) <= 15).ToList();
                if (targets.Count == 0) continue;
                from.Jumps.Add(rng.Pick(targets).Id);
                usedLayers.Add(from.Layer);
                made++;
            }
        }

        /// <summary>Nodes that can still be reached from where the fleet is (everything, before the first jump).</summary>
        static HashSet<int> Ahead(RunState r)
        {
            var seen = new HashSet<int>();
            var open = new Queue<int>();
            if (r.CurrentNode < 0)
                foreach (var n in r.Nodes.Where(n => n.Layer == 0)) open.Enqueue(n.Id);
            else open.Enqueue(r.CurrentNode);
            while (open.Count > 0)
            {
                int id = open.Dequeue();
                if (!seen.Add(id)) continue;
                foreach (int next in r.Nodes[id].Next) open.Enqueue(next);
                foreach (int next in r.Nodes[id].Jumps) open.Enqueue(next);
            }
            return seen;
        }

        /// <summary>
        /// Put the hunting commander on a battle node at <paramref name="minLayer"/> or the nearest layer after it
        /// that the fleet can still reach. With no lane left before the yard at the gate they fall back to the Concord
        /// main fleet with what they have learned, and the Concord gains ground for it.
        /// </summary>
        static void PlaceNemesis(RunState r, RunContent c, Pcg32 rng, int minLayer)
        {
            var n = r.Nemesis;
            var old = r.Node(n.Node);
            if (old != null && !old.Visited && old.Kind == NodeKind.Nemesis) old.Kind = n.NodeWas;
            n.Node = -1;
            var ahead = Ahead(r);
            // Battle nodes two layers on or later first; failing that the very next layer, then an elite's lane.
            int first = Math.Max(1, minLayer), last = r.BossLayer - 2;
            var layers = Enumerable.Range(first, Math.Max(0, last - first + 1)).ToList();
            if (first - 1 >= 1 && first - 1 <= last && (r.Current == null || first - 1 > r.Current.Layer)) layers.Add(first - 1);
            foreach (var kind in new[] { NodeKind.Battle, NodeKind.Elite })
            foreach (int layer in layers)
            {
                var spots = r.Nodes.Where(x => x.Layer == layer && x.Kind == kind && !x.Visited && x.Id != r.CurrentNode && ahead.Contains(x.Id)).ToList();
                if (spots.Count == 0) continue;
                var spot = rng.Pick(spots);
                n.NodeWas = spot.Kind;
                spot.Kind = NodeKind.Nemesis;
                n.Node = spot.Id;
                return;
            }
            n.FellBack = true;
            r.ConcordProgress += c.Config.NemesisDodgeDelay;
            r.Journal.Add($"{c.Nemesis(n.Id).Name} has gone back to the Concord main fleet, and told it where you are.");
        }

        /// <summary>The gate fight of a sector: the one written for it, or failing that any gate fight.</summary>
        static string PickGate(RunContent c, Pcg32 rng, int sector)
        {
            // a fight another gate leads into (the Silence, behind the Last Door) never holds a gate of its own
            bool Follows(EncounterDef e) => c.Encounters.Any(x => x.Then == e.Id);
            var pool = c.Encounters.Where(e => e.Tier == 3 && Math.Max(1, e.Sector) == sector && !Follows(e)).ToList();
            if (pool.Count == 0) pool = c.Encounters.Where(e => e.Tier == 3 && !Follows(e)).ToList();
            return rng.Pick(pool).Id;
        }

        static string PickEncounter(RunContent c, Pcg32 rng, int tier, int sector = 1)
        {
            // Fights written for this sector first; a sector with none of its own at this tier borrows the first sector's.
            // From the third sector on: its own fights, and the second sector's (made tougher in the fight itself).
            var pool = c.Encounters.Where(e => e.Tier == tier && (Math.Max(1, e.Sector) == sector || (sector >= 3 && e.Sector == 2))).ToList();
            if (pool.Count == 0) pool = c.Encounters.Where(e => e.Tier == tier && e.Sector <= 1).ToList();
            if (pool.Count == 0) pool = c.Encounters.Where(e => e.Tier <= 1).ToList();
            return rng.Pick(pool).Id;
        }

        /// <summary>Nodes the player may travel to now: the first layer at the start, otherwise the current node's links.</summary>
        public static List<MapNode> Choices(RunState r)
        {
            if (r.Phase != RunPhase.Map) return new List<MapNode>();
            if (r.CurrentNode < 0) return r.Nodes.Where(n => n.Layer == 0).ToList();
            return r.Current.Next.Concat(r.Current.Jumps.Where(j => !r.Current.Next.Contains(j))).Select(r.Node).ToList();
        }

        /// <summary>True when going to this node from here means taking a jump lane.</summary>
        public static bool IsJump(RunState r, int nodeId) => r.Current != null && r.Current.Jumps.Contains(nodeId) && !r.Current.Next.Contains(nodeId);

        /// <summary>Hull each ship pays to take a jump lane.</summary>
        public static int JumpCost(RunState r, RunContent c) => r.Relics.Any(id => c.Relic(id).FreeJumps) ? 0 : c.Config.JumpHullCost;

        /// <summary>
        /// The Concord is far enough ahead to have mined the lanes behind it: every ordinary jump costs each
        /// ship hull until the fleet catches up. Jump lanes are not mined.
        /// </summary>
        public static bool LanesMined(RunState r, RunContent c)
            => r.CurrentNode >= 0 && c.Config.MineDamage > 0 && r.ConcordProgress - r.PlayerProgress >= c.Config.MineLead
               && !r.Relics.Any(id => c.Relic(id).MineProof);

        internal static int RelicSum(RunState r, RunContent c, Func<RelicDef, int> value) => r.Relics.Sum(id => value(c.Relic(id)));

        /// <summary>Relics this run can still be offered: no commander's trophy, none already held, and one that only works on the open field only in a field run.</summary>
        /// <summary>The gate fight of this sector as the map has it; null if there is none.</summary>
        public static EncounterDef Gate(RunState r, RunContent c)
        {
            var node = r.Nodes.Find(n => n.Kind == NodeKind.Boss);
            return node == null ? null : c.Encounters.Find(e => e.Id == node.Encounter);
        }

        /// <summary>Does the fleet hold a relic with this rule of its own?</summary>
        /// <summary>Max hull the Hollow Crown takes from the flagship each time the fleet enters a new sector.</summary>
        public const int HollowCrownCost = 4;

        public static bool HasPerk(RunState r, RunContent c, string key) => r.Relics.Any(id => c.Relic(id).Perk == key);

        /// <summary>
        /// The relics that can still be offered: not a trophy or cursed, not owned, not a field relic on a hex run, and
        /// not one built for something this faction can never fly (an ion relic for a fleet with no ion guns).
        /// </summary>
        public static List<RelicDef> RelicPool(RunState r, RunContent c)
        {
            var reach = ReachableKinds(c);
            return c.Relics.Where(x => !x.Trophy && !x.Cursed && !r.Relics.Contains(x.Id) && (r.Field || !x.FieldOnly)
                && (NeedsOf(x).Count == 0 || NeedsOf(x).Any(reach.Contains))).ToList();
        }

        /// <summary>Every weapon kind and hull role a faction could ever fly: its reward pool, its refits, and its hulls' fits and roles.</summary>
        public static HashSet<string> ReachableKinds(RunContent c)
        {
            var kinds = new HashSet<string>();
            var cards = c.Rewards.Select(x => x.Card).Concat(c.Hulls.SelectMany(h => h.Fit)).Concat(c.Modules.SelectMany(m => m.Cards));
            foreach (string card in cards.Distinct())
                if (FieldBattle.Works(card)) kinds.UnionWith(KindsOf(FieldBattle.Version(PaperCards.Get(card))));
            foreach (var h in c.Hulls)
                if (!string.IsNullOrEmpty(h.Role)) kinds.Add(h.Role);
            return kinds;
        }

        /// <summary>How much likelier a relic built for something the fleet flies is to fill the fitting slot than one that suits any fleet.</summary>
        public const int BuildRelicWeight = 3;

        /// <summary>A relic's <see cref="RelicDef.Needs"/>, one entry each (empty when it suits any fleet).</summary>
        public static List<string> NeedsOf(RelicDef x) =>
            string.IsNullOrEmpty(x.Needs) ? new List<string>() : x.Needs.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();

        /// <summary>
        /// What an ability counts as for a relic's needs: its family, missile, mine, craft, its damage type if it does
        /// damage, and "ionising" if it leaves a ship Ionised (an ion gun, or an ion torpedo that does no damage).
        /// </summary>
        public static List<string> KindsOf(OpenCard a)
        {
            var kinds = new List<string>();
            if (a == null) return kinds;
            if (a.Kind == OpenKind.Launch) kinds.Add("craft");
            var w = a.Weapon;
            if (w == null) return kinds;
            if (!string.IsNullOrEmpty(w.Family)) kinds.Add(w.Family);
            if (w.Missile) kinds.Add("missile");
            if (w.Mine && w.Decoy == 0) kinds.Add("mine");
            if (!w.NoDamage) kinds.Add(w.Type.ToString().ToLowerInvariant());
            if ((w.Type == OpenDamage.Ion && !w.NoDamage) || w.Ionise > 0) kinds.Add("ionising");
            return kinds;
        }

        /// <summary>
        /// Every weapon kind and hull role the living fleet has: what it carries fitted or loose in the hold (on a
        /// run from before the hold, its living ships' cards), and its hulls' roles.
        /// </summary>
        public static HashSet<string> FleetKinds(RunState r, RunContent c)
        {
            var kinds = new HashSet<string>();
            foreach (var (_, item) in FleetGear(r, c)) kinds.UnionWith(KindsOf(Fleet.Ability(item)));
            if (r.Hold.Count == 0)
                foreach (var d in r.Deck)
                    if (d.Ship >= 0 && d.Ship < r.Ships.Count && r.Ships[d.Ship].Alive && FieldBattle.Works(d.Card))
                        kinds.UnionWith(KindsOf(FieldBattle.Version(PaperCards.Get(d.Card))));
            foreach (var ship in r.Ships)
                if (ship.Alive && !string.IsNullOrEmpty(Fleet.HullOf(c, ship).Role)) kinds.Add(Fleet.HullOf(c, ship).Role);
            return kinds;
        }

        /// <summary>What the living ships carry, then what is loose in the hold.</summary>
        static IEnumerable<(int ship, ItemState item)> FleetGear(RunState r, RunContent c)
        {
            foreach (var (ship, _, item) in Fleet.Fitted(r)) yield return (ship, item);
            foreach (var item in Fleet.Loose(r)) yield return (-1, item);
        }

        /// <summary>Whether a relic does something for this fleet: it needs nothing, or the fleet flies one of the things it needs.</summary>
        public static bool Serves(RunState r, RunContent c, RelicDef x) => Serves(x, FleetKinds(r, c));

        static bool Serves(RelicDef x, HashSet<string> kinds)
        {
            var needs = NeedsOf(x);
            return needs.Count == 0 || needs.Any(kinds.Contains);
        }

        /// <summary>The name of the first thing in the fleet a relic with needs is built for ("Rail Gun", a fire ship's hull), or null.</summary>
        public static string ServedBy(RunState r, RunContent c, RelicDef x)
        {
            var needs = NeedsOf(x);
            if (needs.Count == 0) return null;
            foreach (var (_, item) in FleetGear(r, c))
            {
                var a = Fleet.Ability(item);
                if (KindsOf(a).Any(needs.Contains)) return a.Name;
            }
            foreach (var ship in r.Ships)
            {
                var hull = ship.Alive ? Fleet.HullOf(c, ship) : null;
                if (hull != null && needs.Contains(hull.Role)) return hull.Name;
            }
            return null;
        }

        /// <summary>A weapon a temptation brings, as the offer names it: "Rail Gun (M)".</summary>
        public static string ArmsLabel(string card) => $"{FieldBattle.Version(PaperCards.Get(card)).Name} ({Fleet.SizeOf(card)})";

        /// <summary>Whether some living ship has a free hardpoint this card would fit.</summary>
        public static bool RoomForArms(RunState r, RunContent c, string card)
        {
            string size = Fleet.SizeOf(card);
            for (int s = 0; s < r.Ships.Count; s++)
                if (Fleet.RoomFor(r, c, s, size) == Fleet.Room.Free) return true;
            return false;
        }

        /// <summary>
        /// The weapon a temptation brings: one from the reward pool, of the first family it needs that the pool has,
        /// that the fleet does not own, one that fits a free hardpoint first. Null when the pool has none.
        /// </summary>
        static string TemptationArms(RunState r, RunContent c, Pcg32 rng, RelicDef x)
        {
            foreach (string need in NeedsOf(x))
            {
                var guns = c.Rewards.Where(g => Available(r, g) && Fleet.IsItem(g.Card) && !Fleet.Has(r, g.Card)
                        && KindsOf(FieldBattle.Version(PaperCards.Get(g.Card))).Contains(need))
                    .Select(g => g.Card).Distinct().ToList();
                if (guns.Count == 0) continue;
                var room = guns.Where(g => RoomForArms(r, c, g)).ToList();
                return rng.Pick(room.Count > 0 ? room : guns);
            }
            return null;
        }

        /// <summary>
        /// Relics on offer after an elite or at a gate. The first always does something for the fleet (one built for
        /// what it flies is <see cref="BuildRelicWeight"/> times likelier than one that suits any fleet). With
        /// <paramref name="arms"/> (a gate, on a field run) the second is a temptation: a relic for a family the fleet
        /// does not fly, which brings a weapon of that family (its card goes in <paramref name="arms"/>, beside it;
        /// "" for the rest). The rest are drawn from the pool as before.
        /// </summary>
        public static List<string> RelicOffer(RunState r, RunContent c, Pcg32 rng, int count, List<string> arms = null)
        {
            var pool = RelicPool(r, c);
            rng.Shuffle(pool);
            var kinds = FleetKinds(r, c);
            var offer = new List<string>();
            arms?.Clear();
            int Weight(RelicDef x) => NeedsOf(x).Count > 0 ? BuildRelicWeight : 1;
            var fits = pool.Where(x => Serves(x, kinds)).ToList();
            if (count > 0 && fits.Count > 0)
            {
                int roll = rng.NextInt(fits.Sum(Weight));
                foreach (var x in fits)
                {
                    roll -= Weight(x);
                    if (roll >= 0) continue;
                    offer.Add(x.Id);
                    arms?.Add("");
                    pool.Remove(x);
                    break;
                }
            }
            if (arms != null && offer.Count < count)
                foreach (var x in pool)
                {
                    if (NeedsOf(x).Count == 0 || Serves(x, kinds)) continue;
                    string gun = TemptationArms(r, c, rng, x);
                    if (gun == null) continue;
                    offer.Add(x.Id);
                    arms.Add(gun);
                    pool.Remove(x);
                    break;
                }
            while (offer.Count < count && pool.Count > 0)
            {
                offer.Add(pool[0].Id);
                arms?.Add("");
                pool.RemoveAt(0);
            }
            return offer;
        }

        /// <summary>Add a relic and apply what it changes at once (hull, hangar space).</summary>
        public static void GainRelic(RunState r, RunContent c, string id)
        {
            var relic = c.Relic(id);
            r.Relics.Add(id);
            if (relic.FlagshipHull != 0)
            {
                r.Flagship.MaxHull += relic.FlagshipHull;
                r.Flagship.Hull = Math.Max(1, r.Flagship.Hull + relic.FlagshipHull);
            }
            if (relic.MaxDarts != 0)
            {
                r.MaxDarts += relic.MaxDarts;
                r.Darts = Math.Max(0, r.Darts + relic.MaxDarts);
            }
            r.Journal.Add($"Relic: {relic.Name}.");
        }

        /// <summary>The fight that is pending: one from data, or the nemesis as they are now.</summary>
        public static EncounterDef PendingEncounterDef(RunState r, RunContent c)
            => r.PendingEncounter == NemesisEncounterId ? NemesisEncounter(r, c) : c.Encounter(r.PendingEncounter);

        public static string Travel(RunState r, RunContent c, int nodeId)
        {
            if (r.Phase != RunPhase.Map) return "finish what is in front of you first";
            if (r.EdictChoices.Count > 0) AcceptEdict(r, c, 0); // an Edict not chosen is chosen for you
            var node = Choices(r).Find(n => n.Id == nodeId);
            if (node == null) return "that node is not connected to your position";

            var rng = Rng(r);
            var cfg = c.Config;
            bool jump = IsJump(r, nodeId);
            bool mined = !jump && LanesMined(r, c);
            int layers = r.Current == null ? 1 : Math.Max(1, node.Layer - r.Current.Layer);
            r.TravelNote = "";
            // Smuggler's Lane: the first jump lane of each sector costs nothing and the rivals do not gain on it
            bool smuggled = jump && HasPerk(r, c, "smugglers_lane") && r.SmugglerSector != r.Sector;
            if (smuggled)
            {
                r.SmugglerSector = r.Sector;
                r.TravelNote = "The smugglers' lane: no hull lost, and nobody saw the fleet go by";
                r.Journal.Add("Took the smugglers' lane.");
            }
            else if (jump)
            {
                int cost = JumpCost(r, c);
                foreach (var s in r.Ships.Where(s => s.Alive)) ChangeHull(s, -cost);
                r.TravelNote = cost > 0 ? $"The jump lane shook the fleet: every ship lost {cost} hull, and a node was skipped" : "The old codes held: the jump lane cost nothing";
                r.Journal.Add("Took a jump lane.");
            }
            else if (mined)
            {
                foreach (var s in r.Ships.Where(s => s.Alive)) ChangeHull(s, -cfg.MineDamage);
                r.TravelNote = $"Concord mines in the lane: every ship lost {cfg.MineDamage} hull";
            }
            r.CurrentNode = node.Id;
            node.Visited = true;
            r.NodesVisited++;
            r.PlayerProgress += 10 * layers;
            int pace = RelicSum(r, c, x => x.RivalRate);
            int rivalStep = Math.Max(0, cfg.ConcordRate + pace + rng.NextInt(cfg.RivalSpread + 1)), thirdStep = Math.Max(0, cfg.ChorusRate + pace + rng.NextInt(cfg.RivalSpread + 1));
            if (!smuggled)
            {
                r.ConcordProgress += rivalStep;
                r.ChorusProgress += thirdStep;
            }

            // Story beats, once each: the rival's fleet, then the third fleet, getting ahead of you.
            if (!r.RivalPassed && r.ConcordProgress > r.PlayerProgress && r.NodesVisited > 1)
            {
                r.RivalPassed = true;
                if (c.Faction.RivalPasses != "") r.Journal.Add(c.Faction.RivalPasses);
            }
            if (!r.ThirdPassed && r.ChorusProgress > r.PlayerProgress && r.NodesVisited > 1)
            {
                r.ThirdPassed = true;
                if (c.Faction.ThirdPasses != "") r.Journal.Add(c.Faction.ThirdPasses);
            }

            // Slipping past the commander: they move to a lane further on, and their scouts report your course.
            var nem = r.Nemesis;
            if (nem.Hunting && nem.Node >= 0 && nem.Node != node.Id && r.Nodes[nem.Node].Layer <= node.Layer)
            {
                nem.LastOutcome = NemesisOutcome.Dodged;
                r.ConcordProgress += cfg.NemesisDodgeDelay;
                PlaceNemesis(r, c, rng, node.Layer + 2);
                r.Journal.Add($"{c.Nemesis(nem.Id).Name} was left behind, and has moved to cut you off.");
            }

            if (node.Kind == NodeKind.Boss) JudgeEdict(r, c);

            switch (node.Kind)
            {
                case NodeKind.Battle:
                case NodeKind.Elite:
                case NodeKind.Boss:
                    r.PendingEncounter = node.Encounter;
                    r.PendingHazard = node.Hazard ?? "";
                    r.PendingRewardPercent = r.PendingHazard != "" ? cfg.HazardScrapPercent : 100;
                    r.Phase = RunPhase.Battle;
                    break;
                case NodeKind.Nemesis:
                    r.PendingHazard = "";
                    r.PendingHail = "";
                    r.Phase = RunPhase.Hail;
                    break;
                case NodeKind.Event:
                    r.EventId = node.Event;
                    r.EventResult = "";
                    r.Phase = RunPhase.Event;
                    break;
                case NodeKind.Shipyard:
                    OpenShop(r, c, rng);
                    r.Phase = RunPhase.Shipyard;
                    break;
            }
            Keep(r, rng);
            return null;
        }

        /// <summary>True when the Concord fleet is at or past the player's position (it reaches the gate first).</summary>
        public static bool ConcordAhead(RunState r) => r.ConcordProgress >= r.PlayerProgress;

        public static bool ChorusAhead(RunState r) => r.ChorusProgress >= r.PlayerProgress;

        /// <summary>Length of the race track in tenths of a node: the boss node's position.</summary>
        public static int TrackLength(RunState r) => (r.BossLayer + 1) * 10;

        // ================================================================ battles

        public static ulong BattleSeed(RunState r) => unchecked((ulong)r.Seed * 6364136223846793005UL + (ulong)(r.CurrentNode + 1) * 7919UL + (ulong)r.BattleNumber * 104729UL);

        /// <summary>Build the pending battle from the fleet's current state. Not started; nothing in the run changes.</summary>
        public static Battle.Battle BuildBattle(RunState r, RunContent c)
        {
            if (r.Phase != RunPhase.Battle) throw new InvalidOperationException("no battle is pending");
            var enc = PendingEncounterDef(r, c);
            var cfg = c.Config;
            ulong seed = BattleSeed(r);
            var b = new Battle.Battle(seed) { Title = enc.Name, Ordinals = r.Ordinals, DartsInHangar = r.Darts };
            if (enc.TurnLimit > 0) b.TurnLimit = enc.TurnLimit;
            b.CrewName = c.Faction.CrewName;
            b.Backdrop = c.Faction.SectorInfo(r.Sector).BattleArt;
            string hazard = enc.Tier <= 2 ? r.PendingHazard ?? "" : "";
            b.Hazard = Hazards.Name(hazard);
            b.HazardText = Hazards.Text(hazard);
            if (b.Hazard != "") b.Title = $"{enc.Name} - {b.Hazard}";
            b.NoShieldRegen = hazard == "ion_storm";
            b.RangePenalty = hazard == "nebula" ? 1 : 0;
            b.DartSpec = UnitLibrary.Get(c.Faction.CraftUnit);
            b.GunshipSpec = UnitLibrary.Get(c.Faction.EnemyCraftUnit);
            b.FirstTurnCommand = RelicSum(r, c, x => x.FirstTurnCommand);
            var fit = r.Flagship.Alive ? r.Officers.Where(o => !o.Wounded).Select(o => c.Officer(o.Id)).ToList() : new List<OfficerDef>();
            b.RepairBonus = fit.Sum(o => o.RepairBonus);
            b.FlagshipWeaponBonus = fit.Sum(o => o.WeaponBonus);
            b.CraftDamageBonus = fit.Sum(o => o.CraftBonus);
            b.FirstTurnDraw = fit.Sum(o => o.FirstTurnDraw);

            var units = Roster(r, c, enc);
            var nem = r.Nemesis;
            bool nemesisFight = enc.Id == NemesisEncounterId;
            string commanderShip = nemesisFight ? c.Nemesis(nem.Id).Ship : null;

            // The fleets start already closing, so the first turn is a fight and not an approach.
            int playerCol = Math.Max(0, Math.Min(b.Board.Width - 5, cfg.PlayerStartCol));
            // Slow heavies (carriers, tenders, the boss) hold the back line; their escorts and craft come forward.
            int EnemyCol(EncounterUnit u)
            {
                var spec = UnitLibrary.Get(u.Unit);
                bool holds = spec.Kind == UnitKind.Capital && spec.MaxSpeed <= 1;
                return holds ? u.Col : Math.Max(playerCol + 3, u.Col - cfg.EnemyAdvance);
            }

            var taken = new HashSet<HexCoord> { HexCoord.FromOffset(playerCol, 2), HexCoord.FromOffset(playerCol, 4) };
            foreach (var u in units) taken.Add(HexCoord.FromOffset(EnemyCol(u), u.Row));
            foreach (var (col, row, asteroid) in enc.Terrain)
            {
                if (taken.Contains(HexCoord.FromOffset(col, row))) continue; // a ship is there: ships win
                b.Board.Set(col, row, asteroid ? Terrain.Asteroid : Terrain.Debris);
                taken.Add(HexCoord.FromOffset(col, row));
            }
            var terrainRng = new Pcg32(seed, 91UL);
            Scatter(b, terrainRng, taken, enc.ScatterAsteroids + (hazard == "asteroid_field" ? 4 : 0), Terrain.Asteroid);
            Scatter(b, terrainRng, taken, enc.ScatterDebris + (hazard == "asteroid_field" ? 2 : 0), Terrain.Debris);

            var ids = new int[r.Ships.Count];
            for (int i = 0; i < r.Ships.Count; i++)
            {
                ids[i] = -1;
                var ship = r.Ships[i];
                if (!ship.Alive) continue;
                var spec = UnitLibrary.Get(ship.Unit);
                spec.Hull = ship.MaxHull;
                if (i == FlagshipIndex)
                {
                    spec.HeatCap = cfg.FlagshipBaseHeatCap;
                    foreach (string id in r.Modules)
                    {
                        var m = c.Module(id);
                        spec.HeatCap += m.HeatCap;
                        spec.MaxSpeed += m.MaxSpeed;
                        spec.Shields += m.Shields;
                        spec.Armor[ArcIndex.Fore] += m.ArmorFore;
                    }
                    spec.HeatCap += RelicSum(r, c, x => x.HeatCap);
                    spec.Shields += RelicSum(r, c, x => x.Shields) + fit.Sum(o => o.ShieldBonus);
                    spec.MaxSpeed = Math.Max(1, spec.MaxSpeed);
                }
                var unit = b.AddUnit(spec, Side.Player, playerCol, i == FlagshipIndex ? 2 : 4, HexDirection.E, 1, i == FlagshipIndex);
                unit.Hull = Math.Max(1, Math.Min(ship.Hull, ship.MaxHull));
                ids[i] = unit.Id;
            }

            // Deeper in, the line ships are better found: more hull, and outside the gate fights every hit lands harder.
            int deeper = Math.Max(0, r.Sector - 1);
            if (enc.Tier != 3) b.EnemyDamageBonus += deeper * cfg.SectorDamage;
            foreach (var u in units)
            {
                var spec = UnitLibrary.Get(u.Unit);
                bool commander = u.Unit == commanderShip;
                // (The commander grows by rank, not by sector, and the gate fights are written for their sector.)
                if (enc.Tier != 3 && !commander && spec.Kind == UnitKind.Capital) spec.Hull += spec.Hull * deeper * cfg.SectorHullPercent / 100;
                if (commander)
                {
                    spec.Hull += (nem.Rank - 1) * cfg.NemesisRankHull;
                    if (nem.Adaptation == "guns")
                    {
                        spec.Armor[ArcIndex.Port] += 2;
                        spec.Armor[ArcIndex.Starboard] += 2;
                    }
                    else if (nem.Adaptation == "other") spec.Hull += 6;
                }
                var unit = b.AddUnit(spec, Side.Enemy, EnemyCol(u), u.Row, u.Facing, u.Speed);
                if (commander)
                {
                    unit.IsCommander = true;
                    unit.LanceWard = nem.Adaptation == "lance" ? 3 : 0;
                    unit.CraftWard = nem.Adaptation == "craft" ? 1 : 0;
                    if (nemesisFight && nem.Rank < 3 && r.PendingHail != "taunt") unit.FleesAtHull = Math.Max(1, unit.MaxHull * cfg.NemesisFleePercent / 100);
                }
                else if (nemesisFight && r.PendingHail == "board") unit.StunnedThroughTurn = cfg.HailBoardTurns;
            }
            if (nemesisFight)
            {
                var speaker = c.Nemesis(nem.Id);
                if (speaker.Retorts.TryGetValue(string.IsNullOrEmpty(r.PendingHail) ? "silence" : r.PendingHail, out string retort) && retort != "")
                {
                    b.OpeningLine = retort;
                    b.OpeningSpeaker = speaker.Name.Split(' ').Last();
                }
                if (r.PendingHail == "edict")
                {
                    b.EnemyDamageBonus += cfg.HailEdictDamage;
                    b.EnemyFocusFlagship = true;
                }
                else if (r.PendingHail == "fire") b.FirstTurnCommand++;
                else if (r.PendingHail == "taunt") b.EnemyDamageBonus += cfg.HailTauntDamage;
            }

            foreach (var card in r.Deck)
            {
                if (card.Ship < 0) b.AddCard(PaperCards.Get(card.Card), -1);
                else if (card.Ship < ids.Length && ids[card.Ship] >= 0) b.AddCard(PaperCards.Get(card.Card), ids[card.Ship]);
            }
            return b;
        }

        /// <summary>Every enemy in the pending fight as it stands now: the listed units and, at the gate, any reinforcements.</summary>
        public static List<EncounterUnit> Roster(RunState r, RunContent c, EncounterDef enc)
        {
            var units = new List<EncounterUnit>(enc.Units);
            if (enc.Tier == 3 && (ConcordAhead(r) || r.VennEnraged)) units.AddRange(enc.Reinforcements);
            return units;
        }

        /// <summary>The nemesis fight as it would be now: the commander's ship and the escorts their rank brings.</summary>
        public static EncounterDef NemesisEncounter(RunState r, RunContent c)
        {
            var def = c.Nemesis(r.Nemesis.Id);
            int rank = Math.Max(1, Math.Min(3, r.Nemesis.Rank));
            var enc = new EncounterDef
            {
                Id = NemesisEncounterId, Name = def.Name, Tier = 5, Intro = def.Tactic, Scrap = def.Scrap + 8 * (rank - 1),
                TurnLimit = 25, ScatterAsteroids = 2, ScatterDebris = 1,
            };
            // the commander opens the fight with their answer to what you said on the map (or to your silence)
            if (def.Retorts.TryGetValue(string.IsNullOrEmpty(r.PendingHail) ? "silence" : r.PendingHail, out string retort) && retort != "")
            {
                enc.Taunt = retort;
                enc.Speaker = def.Title != "" ? $"{def.Name}, {def.Title}" : def.Name;
            }
            enc.Units.Add(new EncounterUnit { Unit = def.Ship, Col = 8, Row = 3, Facing = HexDirection.W, Speed = 1 });
            enc.Units.AddRange(def.Escorts[rank - 1]);
            return enc;
        }

        /// <summary>Why a hail reply can't be given (it costs Ordinals the fleet does not have), or null.</summary>
        public static string CanReply(RunState r, HailReply reply)
            => reply.RequiresHistory && r.Nemesis.Meetings == 0 ? "you have no history with them yet"
                : r.Ordinals < reply.Ordinals ? $"needs {reply.Ordinals} crew" : r.Approval < reply.Approval ? $"needs {reply.Approval} approval" : null;

        /// <summary>Answer the commander's hail. The reply shapes the battle that follows at once.</summary>
        public static string ChooseHail(RunState r, RunContent c, int replyIndex)
        {
            if (r.Phase != RunPhase.Hail) return "nobody is hailing";
            if (replyIndex < 0 || replyIndex >= c.HailReplies.Count) return "no such reply";
            var reply = c.HailReplies[replyIndex];
            string blocked = CanReply(r, reply);
            if (blocked != null) return blocked;
            r.Ordinals -= reply.Ordinals;
            r.Approval -= reply.Approval;
            r.PendingHail = reply.Effect;
            if (reply.Effect == "fire") r.Nemesis.Grudge = 3;
            r.PendingEncounter = NemesisEncounterId;
            r.PendingRewardPercent = reply.Effect == "edict" ? c.Config.HailEdictScrapPercent : 100;
            r.Journal.Add($"{c.Nemesis(r.Nemesis.Id).Name} hailed. Reply: {reply.Tag}.");
            r.Phase = RunPhase.Battle;
            return null;
        }

        /// <summary>What a reply does, in numbers taken from the config so the text can't drift from the rules.</summary>
        public static string HailEffect(RunContent c, HailReply reply)
        {
            var cfg = c.Config;
            string price = reply.Approval > 0 ? $"Spend {reply.Approval} approval" : $"Expend {reply.Ordinals} {c.Faction.CrewName}";
            switch (reply.Effect)
            {
                case "edict": return $"Enraged: every enemy attack deals +{cfg.HailEdictDamage} and all of it is aimed at the flagship. Salvage x{cfg.HailEdictScrapPercent / 100}.{cfg.HailEdictScrapPercent % 100 / 10}";
                case "fire": return "+1 command on turn 1. Their grudge goes to 3: if they get away they return at rank III";
                case "taunt": return $"They will not break off this time, and their attacks deal +{cfg.HailTauntDamage}. Finish it here";
                case "board": return $"{price}: their escorts get no orders for the first {cfg.HailBoardTurns} turns";
                default: return "No effect";
            }
        }

        static readonly string[] DamageSources = { "lance", "guns", "craft", "other" };

        /// <summary>The mark left by whatever hurt the commander most.</summary>
        public static string ScarText(string source)
        {
            switch (source)
            {
                case "lance": return "a burn the length of the prow";
                case "guns": return "one flank's batteries slagged by broadsides";
                case "craft": return "a hangar deck gutted by darts";
                case "other": return "three decks sealed after the boarding";
                default: return "";
            }
        }

        /// <summary>What the refit against that source does, for the dossier.</summary>
        public static string AdaptationText(string source)
        {
            switch (source)
            {
                case "lance": return "Baffles: every lance or mass driver hit deals 3 less";
                case "guns": return "Flank plating: +2 armor port and starboard";
                case "craft": return "Point defence: darts deal 1 less";
                case "other": return "Sealed decks: +6 hull";
                default: return "";
            }
        }

        /// <summary>The ship the commander hunts (R12): the one that hurt it most when you last met, while it is still afloat; else null.</summary>
        public static ShipState Quarry(RunState r)
        {
            var n = r.Nemesis;
            if (n == null || n.QuarrySlot < 0 || n.QuarrySlot >= r.Ships.Count) return null;
            var ship = r.Ships[n.QuarrySlot];
            return ship.Alive && ship.Name == n.QuarryName ? ship : null;
        }

        /// <summary>
        /// What the commander says in the hail, chosen by what happened last time, with {scar} filled in. While it hunts a
        /// ship of yours its quarry line follows, with {quarry} as that ship's name.
        /// </summary>
        public static string HailLine(RunState r, NemesisDef def)
        {
            var n = r.Nemesis;
            string line = n.Meetings == 0 ? def.HailFirst
                : n.Rank >= 3 ? def.HailFinal
                : n.LastOutcome == NemesisOutcome.Standoff ? def.HailStandoff
                : def.HailEscaped;
            var quarry = Quarry(r);
            if (quarry != null && def.HailQuarry != "") line += " " + def.HailQuarry;
            string scar = n.Scars.Count > 0 ? n.Scars[n.Scars.Count - 1] : "a week in dock";
            return line.Replace("{scar}", scar).Replace("{quarry}", quarry != null ? quarry.Name : "your fleet");
        }

        /// <summary>After a fight the commander was in: dead and looted, or away and changed by it.</summary>
        static void ResolveNemesis(RunState r, RunContent c, BattleResult b, Pcg32 rng)
        {
            var n = r.Nemesis;
            var def = c.Nemesis(n.Id);
            if (!b.CommanderPresent) return;
            n.Meetings++;
            if (b.CommanderKilled)
            {
                n.Alive = false;
                n.Node = -1;
                n.LastOutcome = NemesisOutcome.Killed;
                r.ConcordProgress = Math.Max(0, r.ConcordProgress - c.Config.NemesisSlow);
                r.Journal.Add($"{def.Name} is dead. {def.Epitaph}".Trim());
                if (!string.IsNullOrEmpty(def.Trophy) && !r.Relics.Contains(def.Trophy))
                {
                    GainRelic(r, c, def.Trophy);
                    r.Reward.Relic = def.Trophy;
                }
                return;
            }
            n.LastOutcome = b.CommanderEscaped ? NemesisOutcome.Escaped : NemesisOutcome.Standoff;
            n.Grudge = Math.Min(3, n.Grudge + 1);
            string worst = "";
            int most = 0;
            foreach (string source in DamageSources)
                if (b.CommanderDamage.TryGetValue(source, out int dealt) && dealt > most) { most = dealt; worst = source; }
            if (worst != "")
            {
                n.Adaptation = worst;
                n.Scars.Add(ScarText(worst));
            }
            n.Rank = n.Grudge >= 3 ? 3 : Math.Min(3, n.Rank + 1);
            // the ship that hurt it most is the one it comes back for
            if (b.CommanderQuarry >= 0 && b.CommanderQuarry < r.Ships.Count)
            {
                n.QuarrySlot = b.CommanderQuarry;
                n.QuarryName = r.Ships[b.CommanderQuarry].Name;
            }
            PlaceNemesis(r, c, rng, r.Current.Layer + 2);
            r.Journal.Add(b.CommanderEscaped
                ? $"{def.Name} broke off with {b.CommanderHull} hull left. They will be back, refitted."
                : $"{def.Name} held you to a stand-off. They will be back.");
        }

        static void Scatter(Battle.Battle b, Pcg32 rng, HashSet<HexCoord> taken, int count, Terrain terrain)
        {
            for (int n = 0, tries = 0; n < count && tries < 60; tries++)
            {
                var h = HexCoord.FromOffset(rng.Range(2, 7), rng.Range(0, b.Board.Height));
                if (taken.Contains(h)) continue;
                b.Board.Set(h, terrain);
                taken.Add(h);
                n++;
            }
        }

        /// <summary>Carry a finished hex battle back into the run.</summary>
        public static void FinishBattle(RunState r, RunContent c, Battle.Battle b)
        {
            if (b.Outcome == BattleOutcome.Ongoing) throw new InvalidOperationException("the battle is not over");
            FinishBattle(r, c, BattleResult.From(b, r.Ships.Count));
        }

        /// <summary>Carry a finished battle back into the run: damage, losses, junk, Ordinals, darts, then the reward or the end.</summary>
        public static void FinishBattle(RunState r, RunContent c, BattleResult b)
        {
            if (r.Phase != RunPhase.Battle) throw new InvalidOperationException("no battle is pending");
            if (b.Outcome == BattleOutcome.Ongoing) throw new InvalidOperationException("the battle is not over");
            var cfg = c.Config;
            var enc = PendingEncounterDef(r, c);
            bool nemesisFight = enc.Id == NemesisEncounterId;
            var rng = Rng(r);
            r.Reward = new RewardOffer();
            r.BattleNumber++;
            r.TurnsFought += b.Turns;
            if (r.Edict.InForce)
            {
                string order = c.Edict(r.Edict.Id).Kind;
                bool wasFailed = r.Edict.Failed;
                if (order == "expend") r.Edict.Progress += b.OrdinalsExpended;
                if (order == "no_standoff" && b.Outcome == BattleOutcome.Withdrawal) r.Edict.Failed = true;
                if (order == "win_elite" && b.Outcome == BattleOutcome.Victory && enc.Tier == 2) r.Edict.Progress++;
                if (order == "keep_escort" && b.EscortLost) r.Edict.Failed = true;
                // Say so at once: the player should not learn at the gate that it was lost six nodes back.
                if (r.Edict.Failed && !wasFailed) r.Journal.Add($"The Edict cannot now be obeyed: {c.Edict(r.Edict.Id).Name}. An Inquisitor waits at the gate.");
            }
            r.Ordinals = Math.Max(0, b.Ordinals);
            if (b.Darts >= 0) r.Darts = Math.Min(r.MaxDarts, b.Darts);

            for (int i = 0; i < r.Ships.Count; i++)
            {
                var ship = r.Ships[i];
                if (!ship.Alive || !b.Fought(i)) continue;
                ship.Hull = b.Hull[i];
                if (b.Lost(i) && i != FlagshipIndex && !r.SpareKeelUsed && HasPerk(r, c, "spare_keel"))
                {
                    // Spare Keel: the first ship lost in a run is put back together, barely
                    r.SpareKeelUsed = true;
                    ship.Hull = 1;
                    r.Journal.Add($"{ship.Name} was lost, and rebuilt on the spare keel.");
                }
                else if (b.Lost(i))
                {
                    ship.Alive = false;
                    ship.LostOrder = r.NodesVisited;
                }
            }
            // the Silence's Echoes of ships this run lost, destroyed again
            foreach (string name in b.LaidToRest) r.Journal.Add($"The {name} was laid to rest at the Last Door.");

            // Officers: every critical hit on the flagship puts one in the sickbay; losing the flagship puts them all there.
            if (b.Fought(FlagshipIndex) && r.Officers.Count > 0)
            {
                int hurt = b.Lost(FlagshipIndex) ? r.Officers.Count : b.FlagshipCrits;
                for (int i = 0; i < hurt; i++)
                {
                    var well = r.Officers.Where(o => !o.Wounded).ToList();
                    if (well.Count == 0) break;
                    var hit = rng.Pick(well);
                    hit.Wounded = true;
                    r.Journal.Add($"{c.Officer(hit.Id).Name} was wounded.");
                }
            }
            bool lostShip = b.AnyLost;

            // Junk left in the deck stays with the fleet; junk that was exhausted (a fire put out) is gone.
            r.Deck.RemoveAll(d => d.Ship < 0);
            foreach (string junk in b.Junk) r.Deck.Add(new DeckCard(junk, -1));

            if (b.Turns > cfg.LongBattleTurns)
            {
                r.ConcordProgress += cfg.LongBattleDelay;
                r.ChorusProgress += cfg.LongBattleDelay;
            }

            if (b.Outcome == BattleOutcome.Defeat)
            {
                r.Journal.Add($"{enc.Name}: the fleet was destroyed on turn {b.Turns}.");
                r.LastDefeat = new DefeatRecord { Encounter = enc.Name, Sector = r.Sector, Turn = b.Turns };
                End(r, RunResult.Defeat);
                Keep(r, rng);
                return;
            }

            if (b.Outcome == BattleOutcome.Withdrawal)
            {
                if (enc.Tier == 3)
                {
                    r.Journal.Add($"{enc.Name}: the gate held. The rivals passed while you fought.");
                    End(r, RunResult.Outpaced);
                }
                else
                {
                    r.ConcordProgress += cfg.WithdrawalDelay;
                    r.ChorusProgress += cfg.WithdrawalDelay;
                    if (c.Faction.HasCouncil) r.Approval = Math.Max(0, r.Approval - 1);
                    r.Journal.Add($"{enc.Name}: both fleets disengaged after {b.Turns} turns. Time lost, nothing gained.");
                    if (nemesisFight) ResolveNemesis(r, c, b, rng);
                    RecoverFlagship(r, c);
                    r.Phase = RunPhase.Map;
                }
                Keep(r, rng);
                return;
            }

            r.BattlesWon++;
            for (int i = 1; i < r.Ships.Count; i++)
                if (b.Lost(i)) r.Journal.Add($"{enc.Name}: the {r.Ships[i].Name} was lost.");
            RecoverFlagship(r, c);
            if (r.Field)
            {
                // the crews patch what they can for free, and the ships that came through count the fight toward their rank
                r.Reward.Patch = Patch(r, c);
                if (r.Reward.Patch != "") r.Journal.Add(r.Reward.Patch);
                r.Journal.AddRange(Veterancy.CountFight(r, c, b, rng));
            }

            if (enc.Tier == 3)
            {
                r.Journal.Add($"{enc.Name}: the gate is open after {b.Turns} turns.");
                if (b.Salvage > 0)
                {
                    r.Scrap += b.Salvage;
                    r.Journal.Add($"{enc.Name}: {b.Salvage} scrap picked out of the wreckage during the fight.");
                }
                if (enc.Trophy != "" && !r.Relics.Contains(enc.Trophy))
                {
                    GainRelic(r, c, enc.Trophy);
                    r.Journal.Add($"Taken from the wreck: {c.Relic(enc.Trophy).Name}.");
                }
                r.LastGate = enc.Id;
                // the hex game is as it was: two sectors. The field's run goes on to the third and the Approach.
                int sectors = r.Field ? cfg.Sectors : Math.Min(2, cfg.Sectors);
                if ((r.Field && enc.Then != "") || r.Sector < sectors) ClearSector(r, c, rng);
                else End(r, RunResult.Victory);
                Keep(r, rng);
                return;
            }

            // the node's spoil: only an ordinary fight on a battle node of a field run has one
            string spoil = r.Field && enc.Tier <= 1 && !nemesisFight ? SpoilAt(r.Current) : "";
            int scrap = (enc.Scrap + rng.NextInt(9)) * (r.PendingRewardPercent + RelicSum(r, c, x => x.ScrapPercent) + (spoil == "salvage" ? cfg.SpoilSalvagePercent : 0)) / 100;
            int perVictory = cfg.OrdinalsPerVictory + RelicSum(r, c, x => x.OrdinalsPerVictory) + r.Officers.Where(o => !o.Wounded).Sum(o => c.Officer(o.Id).CrewPerVictory);
            int ordinals = Math.Min(perVictory, r.MaxOrdinals - r.Ordinals);
            // The Council watches results: a clean win earns approval, a win that cost a ship earns none.
            if (c.Faction.HasCouncil && !lostShip) r.Approval = Math.Min(c.Faction.MaxApproval, r.Approval + (enc.Tier == 2 ? 2 : 1));
            // a rare variant destroyed pays a bounty
            int bounty = b.RareKills * cfg.RareBounty;
            if (bounty > 0)
            {
                scrap += bounty;
                r.Journal.Add($"{enc.Name}: a bounty of {bounty} scrap for the rare {(b.RareKills == 1 ? "ship" : "ships")} destroyed.");
            }
            if (b.Salvage > 0)
            {
                scrap += b.Salvage;
                r.Journal.Add($"{enc.Name}: {b.Salvage} scrap picked out of the wreckage during the fight.");
            }
            r.Scrap += scrap;
            if (enc.Trophy != "" && !r.Relics.Contains(enc.Trophy))
            {
                // a boss that holds no gate still leaves its trophy
                GainRelic(r, c, enc.Trophy);
                r.Journal.Add($"Taken from the wreck: {c.Relic(enc.Trophy).Name}.");
            }
            r.Ordinals += Math.Max(0, ordinals);
            if (nemesisFight) ResolveNemesis(r, c, b, rng);
            bool killed = nemesisFight && !r.Nemesis.Alive;
            if (enc.Tier == 2)
            {
                r.ElitesWon++;
                // An elite carries something worth taking: one relic from the pool, never a commander's trophy.
                // Two are offered and one is taken, so two runs through the same elite need not come out the same.
                // The first always does something for the fleet; the second is any.
                r.Reward.RelicChoices = RelicOffer(r, c, rng, 2);
            }
            if (cfg.RegrowAfterFight > 0)
                foreach (var s in r.Ships.Where(s => s.Alive))
                    s.Hull = Math.Min(s.MaxHull, s.Hull + cfg.RegrowAfterFight);
            r.Reward.Active = true;
            r.Reward.Scrap = scrap;
            r.Reward.Ordinals = Math.Max(0, ordinals);
            int offered = cfg.RewardCards + (enc.Tier == 2 || killed ? 1 : 0);
            // on the field a second copy of a card is nothing: the fleet is offered refits and upgrades instead
            r.Reward.Cards = r.Field ? new List<DeckCard>() : PickCards(r, c, rng, offered).Select(x => new DeckCard(x.Card, x.Ship)).ToList();
            r.Reward.Spoil = spoil;
            r.Reward.Picks = r.Field ? FieldPicks(r, c, rng, offered, enc.Tier >= 2 || nemesisFight, spoil) : new List<RewardPick>();
            r.Reward.Note = nemesisFight && !killed ? $"{enc.Name} got away. Their escorts did not."
                : killed ? $"{enc.Name} is dead. {c.Nemesis(r.Nemesis.Id).Epitaph}".Trim() : $"{enc.Name} won in {b.Turns} turns. {enc.Aftermath}".Trim();
            if (bounty > 0) r.Reward.Note += $" Bounty for the rare {(b.RareKills == 1 ? "ship" : "ships")}: {bounty} scrap.";
            r.Journal.Add($"{enc.Name}: won in {b.Turns} turns.");
            r.Phase = RunPhase.Reward;
            Keep(r, rng);
        }

        /// <summary>Percent of its missing hull each ship mends for free after a won field fight.</summary>
        public static int PatchPercent(RunState r, RunContent c) => Math.Max(0, c.Config.FieldPatchPercent + RelicSum(r, c, x => x.PatchPercent));

        /// <summary>What the free patch would mend on this ship: its share of the missing hull, rounded down, at least 1 when it is damaged.</summary>
        public static int PatchAmount(RunState r, RunContent c, ShipState s)
        {
            int missing = s.MaxHull - s.Hull, pct = PatchPercent(r, c);
            if (!s.Alive || missing <= 0 || pct <= 0) return 0;
            return Math.Min(missing, Math.Max(1, missing * pct / 100));
        }

        /// <summary>The free patch after a won field fight, on every living ship. Returns the line for the salvage screen (empty: nothing mended).</summary>
        static string Patch(RunState r, RunContent c)
        {
            var parts = new List<string>();
            foreach (var s in r.Ships)
            {
                int mend = PatchAmount(r, c, s);
                if (mend <= 0) continue;
                s.Hull += mend;
                parts.Add($"{s.Name} +{mend} hull");
            }
            return parts.Count == 0 ? "" : "Crews patched the fleet: " + string.Join(", ", parts) + ".";
        }

        /// <summary>
        /// The flagship rule: if it was lost but the battle was survived, it is rebuilt at a high cost
        /// (Ordinals and permanent hull) and comes back at half strength.
        /// </summary>
        static void RecoverFlagship(RunState r, RunContent c)
        {
            var cfg = c.Config;
            var flag = r.Flagship;
            if (flag.Alive) return;
            flag.Alive = true;
            flag.MaxHull = Math.Max(10, flag.MaxHull - cfg.FlagshipRebuildMaxHullLoss);
            flag.Hull = flag.MaxHull / 2;
            int paid = Math.Min(r.Ordinals, cfg.FlagshipRebuildOrdinals);
            r.Ordinals -= paid;
            r.Journal.Add($"The {flag.Name} was rebuilt from her wreck: {paid} {c.Faction.CrewName} spent, {cfg.FlagshipRebuildMaxHullLoss} hull lost for good.");
        }

        static void End(RunState r, RunResult result)
        {
            r.Result = result;
            r.Phase = RunPhase.Over;
            r.Reward.Active = false;
            r.Shop.Active = false;
        }

        static List<RewardCard> PickCards(RunState r, RunContent c, Pcg32 rng, int count)
        {
            var pool = c.Rewards.Where(x => Available(r, x)).ToList();
            var picked = new List<RewardCard>();
            while (picked.Count < count && pool.Count > 0)
            {
                int total = pool.Sum(x => Math.Max(1, x.Weight));
                int roll = rng.NextInt(total);
                foreach (var x in pool)
                {
                    roll -= Math.Max(1, x.Weight);
                    if (roll >= 0) continue;
                    picked.Add(x);
                    pool.Remove(x);
                    break;
                }
            }
            return picked;
        }

        static bool Available(RunState r, RewardCard x)
        {
            if (x.Ship >= 0 && x.Ship < r.Ships.Count && !r.Ships[x.Ship].Alive) return false;
            if (r.Field && !FieldBattle.Works(x.Card)) return false; // a card with no field version would do nothing there
            return string.IsNullOrEmpty(x.RequiresModule) || r.Modules.Contains(x.RequiresModule);
        }

        // ---------------------------------------------------------------- rewards on a field run

        public static readonly string[] UpgradeKinds = { "damage", "range", "cool", "stacks", "amount", "reach", "quick" };

        /// <summary>
        /// Can this ability take that upgrade at all. A weapon: damage, range (a salvo has none to add), stacks if it
        /// leaves any. Shields, vents, repairs, bracing and flak: 1 more of what they give; repairs and flak reach
        /// further; a long rest gets shorter. Anything that makes Heat can make 1 less. Orders are not upgraded.
        /// </summary>
        public static bool UpgradeFits(OpenCard a, string kind)
        {
            if (a == null) return false;
            bool gun = a.Kind == OpenKind.Fire && a.Weapon != null;
            bool mine = a.Kind == OpenKind.Mine && a.Weapon != null && a.Weapon.Decoy == 0;
            bool gives = a.Kind == OpenKind.Shields || a.Kind == OpenKind.Vent || a.Kind == OpenKind.Repair || a.Kind == OpenKind.Brace || a.Kind == OpenKind.Flak;
            switch (kind)
            {
                case "damage": return (gun && !a.Weapon.NoDamage) || mine;
                case "range": return gun && !a.Weapon.Missile;
                case "cool": return a.Heat > 0 && (gun || gives || mine || a.Kind == OpenKind.Burn);
                case "stacks": return gun && a.Weapon.Stacks > 0;
                case "amount": return gives;
                case "reach": return a.Kind == OpenKind.Repair || a.Kind == OpenKind.Flak;
                case "quick": return (gives || mine) && a.Cooldown >= 2;
                default: return false;
            }
        }

        /// <summary>How many living ships the fleet may have in this sector.</summary>
        public static int FleetCap(RunState r, RunContent c)
        {
            var caps = c.Config.FleetCaps;
            return caps.Count == 0 ? 6 : caps[Math.Max(0, Math.Min(caps.Count - 1, r.Sector - 1))];
        }

        public static int LiveShips(RunState r) => r.Ships.Count(s => s.Alive);

        /// <summary>
        /// A new ship joins the fleet: the hull's unit, at this much of its hull, with what the hull comes with fitted.
        /// Null on success, otherwise why not (the fleet is at its cap; nothing changes).
        /// </summary>
        public static string AddShip(RunState r, RunContent c, string hullId, int hullPercent = 100)
        {
            var hull = c.Hulls.Find(h => h.Id == hullId);
            if (hull == null) return "no such hull";
            if (LiveShips(r) >= FleetCap(r, c)) return $"the fleet is at its cap of {FleetCap(r, c)} ships for this sector";
            Fleet.Ensure(r, c);
            var spec = UnitLibrary.Get(hull.Unit);
            string baseName = string.IsNullOrEmpty(hull.ShipName) ? hull.Name : hull.ShipName;
            string name = baseName;
            for (int n = 2; r.Ships.Any(s => s.Name == name); n++) name = $"{baseName} {Roman(n)}";
            int max = Math.Max(1, spec.Hull);
            var ship = new ShipState
            {
                Unit = hull.Unit, Name = name, MaxHull = max, Hull = Math.Max(1, max * Math.Max(1, Math.Min(100, hullPercent)) / 100),
                HullId = hull.Id, Fit = hull.Hardpoints.Select(_ => -1).ToList(),
            };
            r.Ships.Add(ship);
            int index = r.Ships.Count - 1;
            for (int k = 0; k < hull.Fit.Count && k < hull.Hardpoints.Count; k++)
                if (Fleet.IsItem(hull.Fit[k])) Fleet.Give(r, c, hull.Fit[k], index, k);
            r.Journal.Add($"{name} joined the fleet.");
            return null;
        }

        static string Roman(int n) => n switch { 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", 8 => "VIII", _ => n.ToString() };

        /// <summary>The hull an event gives: the one it names, or one the yards sell in this sector, chosen from the seed and the node.</summary>
        public static HullDef EventHull(RunState r, RunContent c, string id)
        {
            if (!string.IsNullOrEmpty(id)) return c.Hulls.Find(h => h.Id == id);
            var sale = SaleHulls(r, c);
            return sale.Count == 0 ? null : sale[(int)(((ulong)r.Seed + (ulong)r.NodesVisited * 7UL) % (ulong)sale.Count)];
        }

        /// <summary>Hulls a beaten fleet can leave behind as a prize, or a yard can sell, in this sector.</summary>
        public static List<HullDef> PrizeHulls(RunState r, RunContent c) => c.Hulls.Where(h => h.Prize && h.MinSector <= r.Sector).ToList();
        public static List<HullDef> SaleHulls(RunState r, RunContent c) => c.Hulls.Where(h => h.Sale && h.MinSector <= r.Sector).ToList();

        /// <summary>Every upgrade the fleet could still take: one of each kind for each weapon a living ship carries.</summary>
        public static List<RewardPick> UpgradeOptions(RunState r)
        {
            var list = new List<RewardPick>();
            if (r.Field && r.Hold.Count > 0)
            {
                // on a field run: the weapons and systems the living ships carry, up to Mk III each
                foreach (var (ship, _, item) in Fleet.Fitted(r))
                {
                    if (item.Upgrades.Count >= Fleet.MaxUpgrades) continue;
                    var a = Fleet.Ability(item, false);
                    foreach (string kind in UpgradeKinds)
                        if (UpgradeFits(a, kind) && !item.Upgrades.Contains(kind))
                            list.Add(new RewardPick { Kind = "upgrade", Id = item.Card, Ship = ship, Item = item.Id, Upgrade = kind });
                }
                return list;
            }
            var seen = new HashSet<(string, int)>();
            foreach (var d in r.Deck)
            {
                if (d.Ship < 0 || d.Ship >= r.Ships.Count || !r.Ships[d.Ship].Alive || !seen.Add((d.Card, d.Ship))) continue;
                var a = FieldBattle.Version(r, d, false);
                foreach (string kind in UpgradeKinds)
                    if (UpgradeFits(a, kind) && !r.Upgrades.Any(u => u.Ship == d.Ship && u.Card == d.Card && u.Kind == kind))
                        list.Add(new RewardPick { Kind = "upgrade", Id = d.Card, Ship = d.Ship, Upgrade = kind });
            }
            return list;
        }

        /// <summary>
        /// What a won field battle offers: an order or an ability no ship has yet from the reward pool, and upgrades to
        /// the weapons the fleet carries for the rest (one to each). No module refits: those are the yards' business.
        /// A battle node's <paramref name="spoil"/> shapes it: Arms puts two new abilities first (guns of the families
        /// the fleet flies before others), Upgrade two upgrades to one fitted gun, Salvage offers one pick fewer
        /// (its scrap is paid in <see cref="FinishBattle"/>). The slot after those is as it always was.
        /// </summary>
        static List<RewardPick> FieldPicks(RunState r, RunContent c, Pcg32 rng, int count, bool prize = false, string spoil = "")
        {
            Fleet.Ensure(r, c);
            var picks = new List<RewardPick>();
            // a beaten elite, gate or commander's fleet leaves a hull behind: take it as a prize, if the fleet has room
            var prizes = PrizeHulls(r, c);
            if (prize && prizes.Count > 0 && LiveShips(r) < FleetCap(r, c))
                picks.Add(new RewardPick { Kind = "ship", Id = rng.Pick(prizes).Id, Ship = -1, HullPercent = HasPerk(r, c, "prize_court_seal") ? Math.Max(75, c.Config.PrizeHullPercent) : c.Config.PrizeHullPercent });
            var drawn = PickCards(r, c, rng, c.Rewards.Count);
            bool IsOrder(RewardCard x) => FieldBattle.Order(PaperCards.Get(x.Card)) != null;
            bool IsNew(RewardCard x) => !IsOrder(x) && (Fleet.IsItem(x.Card) ? !Fleet.Has(r, x.Card) : !r.Deck.Any(d => d.Card == x.Card && d.Ship == x.Ship));
            int want = spoil == "salvage" ? Math.Max(1, count - 1) : count;
            if (spoil == "arms")
            {
                // two new abilities: guns of a family the fleet flies, then other guns, then anything new
                var kinds = FleetKinds(r, c);
                string FamilyOf(RewardCard x) => FieldBattle.Version(PaperCards.Get(x.Card))?.Weapon?.Family ?? "";
                bool IsGun(RewardCard x) => FieldBattle.Version(PaperCards.Get(x.Card))?.Weapon != null;
                var news = drawn.Where(IsNew).GroupBy(x => x.Card).Select(g => g.First()).ToList();
                var ordered = news.Where(x => IsGun(x) && FamilyOf(x) != "" && kinds.Contains(FamilyOf(x)))
                    .Concat(news.Where(x => IsGun(x) && !(FamilyOf(x) != "" && kinds.Contains(FamilyOf(x)))))
                    .Concat(news.Where(x => !IsGun(x)));
                foreach (var x in ordered.Take(2)) picks.Add(new RewardPick { Kind = "card", Id = x.Card, Ship = x.Ship });
            }
            else if (spoil == "upgrade")
            {
                // two marks along one gun's path
                var paths = MarkPath(r);
                if (paths.Count > 0)
                {
                    var path = Shuffled(paths[rng.NextInt(paths.Count)], rng);
                    picks.AddRange(path.Take(2));
                }
            }
            // A new ability first; a fleet order only once there is no ability left that the fleet does not have.
            if (!picks.Any(p => p.Kind == "card") && picks.Count < want)
            {
                var card = drawn.FirstOrDefault(IsNew) ?? drawn.FirstOrDefault(IsOrder);
                if (card != null) picks.Add(new RewardPick { Kind = "card", Id = card.Card, Ship = card.Ship });
            }
            var upgrades = Shuffled(UpgradeOptions(r), rng);
            // one upgrade to an ability at a time, so the choice is between abilities
            foreach (var u in upgrades)
            {
                if (picks.Count >= want) break;
                if (!picks.Any(p => p.Kind == "upgrade" && p.Id == u.Id && p.Ship == u.Ship && p.Item == u.Item)) picks.Add(u);
            }
            return picks;
        }

        /// <summary>The upgrades in the order they are offered: shuffled, but with one to a weapon first, so there is always a gun to improve.</summary>
        static List<RewardPick> Shuffled(List<RewardPick> upgrades, Pcg32 rng)
        {
            rng.Shuffle(upgrades);
            int gun = upgrades.FindIndex(u => u.Upgrade == "damage" || u.Upgrade == "range" || u.Upgrade == "stacks");
            if (gun > 0)
            {
                var first = upgrades[gun];
                upgrades.RemoveAt(gun);
                upgrades.Insert(0, first);
            }
            return upgrades;
        }

        /// <summary>A pick's name, where it goes, and what it does, for the reward screen.</summary>
        public static (string title, string where, string text) Describe(RunState r, RunContent c, RewardPick p)
        {
            string ship = p.Ship >= 0 && p.Ship < r.Ships.Count ? r.Ships[p.Ship].Name : "The fleet";
            switch (p.Kind)
            {
                case "ship":
                {
                    var hull = c.Hulls.Find(h => h.Id == p.Id);
                    var spec = UnitLibrary.Get(hull.Unit);
                    var arms = hull.Fit.Where(Fleet.IsItem).Select(x => FieldBattle.Version(PaperCards.Get(x)).Name).ToList();
                    string joins = p.HullPercent < 100 ? $"Joins at {Math.Max(1, spec.Hull * p.HullPercent / 100)} of {spec.Hull} hull. " : $"{spec.Hull} hull. ";
                    return (hull.Name, $"{hull.Class} - fleet {LiveShips(r)} of {FleetCap(r, c)}",
                        $"{hull.Text} {joins}Comes with {(arms.Count == 0 ? "nothing fitted" : string.Join(", ", arms))}; {hull.Hardpoints.Count} hardpoints.");
                }
                case "module":
                {
                    var m = c.Module(p.Id);
                    int slot = c.Config.Slots.IndexOf(m.Slot);
                    string old = slot >= 0 && slot < r.Modules.Count ? c.Module(r.Modules[slot]).Name : "";
                    return (m.Name, $"{m.Slot} refit, in place of {old}", m.Text);
                }
                case "upgrade":
                {
                    var def = PaperCards.Get(p.Id);
                    var held = p.Item >= 0 ? Fleet.Item(r, p.Item) : null;
                    var now = held != null ? Fleet.Ability(held) : FieldBattle.Version(r, new DeckCard(p.Id, p.Ship));
                    if (held != null) ship = $"{ship}, {Fleet.Mark(held)} to {(held.Upgrades.Count + 1 >= 2 ? "Mk III" : "Mk II")}";
                    string what;
                    switch (p.Upgrade)
                    {
                        case "damage": what = now.Weapon.Type == OpenDamage.Ion ? "Strips 2 more shields" : "+1 damage"; break;
                        case "range": what = "+2 range"; break;
                        case "cool": what = "1 less Heat"; break;
                        case "stacks": what = now.Weapon.Type == OpenDamage.Ion ? "+1 Ionised" : "+1 Burning"; break;
                        case "reach": what = "Reaches 2 spans further"; break;
                        case "quick": what = "Rests 1 turn less"; break;
                        default:
                            what = now.Kind == OpenKind.Shields ? "+1 shields" : now.Kind == OpenKind.Vent ? "Removes 1 more Heat"
                                : now.Kind == OpenKind.Repair ? "Mends 1 more hull" : now.Kind == OpenKind.Brace ? "+1 armor" : "+1 flak damage";
                            break;
                    }
                    return (now.Name ?? def.Name, ship, $"{what}, for the rest of the run. Now: {now.Text}");
                }
                default:
                {
                    var def = PaperCards.Get(p.Id);
                    var order = FieldBattle.OrderIfTaken(r, def, out bool isNew);
                    if (order != null)
                        return (order.Name, isNew ? "New fleet order" : "Fleet order, upgraded",
                            isNew ? order.Text : $"The fleet has it already: this makes it better. Now: {order.Text} {(order.Cost == 0 ? "Free." : $"Costs {order.Cost} command.")}");
                    var v = FieldBattle.Version(def);
                    return (v.Name, $"New ability: {ship}", v.Text);
                }
            }
        }

        /// <summary>A pick takes effect: the module is fitted, the upgrade recorded, the ability or order joins the fleet.</summary>
        static string ApplyPick(RunState r, RunContent c, RewardPick p)
        {
            switch (p.Kind)
            {
                case "ship":
                    return AddShip(r, c, p.Id, p.HullPercent);
                case "module":
                {
                    var m = c.Module(p.Id);
                    int slot = c.Config.Slots.IndexOf(m.Slot);
                    if (slot < 0 || slot >= r.Modules.Count) return "no such slot";
                    Refit(r, c, m, slot); // on a field run this also swaps the gear in the hold
                    break;
                }
                case "upgrade":
                {
                    var held = p.Item >= 0 ? Fleet.Item(r, p.Item) : null;
                    if (held != null)
                    {
                        if (held.Upgrades.Count >= Fleet.MaxUpgrades) return "it is already Mk III";
                        r.Journal.Add($"Upgraded: {Describe(r, c, p).title}.");
                        held.Upgrades.Add(p.Upgrade);
                    }
                    else
                    {
                        r.Upgrades.Add(new AbilityUpgrade { Ship = p.Ship, Card = p.Id, Kind = p.Upgrade });
                        r.Journal.Add($"Upgraded: {Describe(r, c, p).title}.");
                    }
                    break;
                }
                default:
                    if (r.Field && Fleet.IsItem(p.Id)) Fleet.Add(r, c, p.Id, p.Ship);
                    else r.Deck.Add(new DeckCard(p.Id, p.Ship));
                    break;
            }
            return null;
        }

        /// <summary>Take one of the picks a won field battle offers, or -1 for none.</summary>
        public static string TakeFieldReward(RunState r, RunContent c, int index)
        {
            if (r.Phase != RunPhase.Reward || !r.Reward.Active) return "no reward is waiting";
            if (r.Reward.RelicChoices.Count > 0) return "choose a relic first";
            if (index >= r.Reward.Picks.Count) return "no such pick";
            if (index >= 0)
            {
                string err = ApplyPick(r, c, r.Reward.Picks[index]);
                if (err != null) return err;
            }
            else if (r.Field)
            {
                // nothing taken: the wrecks are stripped for what they are worth instead
                int strip = SkipScrap(r, c);
                r.Scrap += strip;
                r.Journal.Add($"Stripped the wrecks for {strip} {c.Faction.ScrapName}.");
            }
            r.Reward.Picks.Clear();
            r.Reward.Active = false;
            r.Phase = RunPhase.Map;
            return null;
        }

        /// <summary>Take one of the relics an elite was carrying. It has to be done before the rest of the reward.</summary>
        public static string ChooseRelic(RunState r, RunContent c, int index)
        {
            if (r.Phase != RunPhase.Reward || !r.Reward.Active) return "no reward is waiting";
            if (index < 0 || index >= r.Reward.RelicChoices.Count) return "no such relic";
            string id = r.Reward.RelicChoices[index];
            GainRelic(r, c, id);
            r.Reward.Relic = id;
            r.Reward.RelicChoices.Clear();
            return null;
        }

        /// <summary>The briefing has been read. Changes nothing else.</summary>
        public static void DismissBriefing(RunState r) => r.BriefingSeen = true;

        /// <summary>Take one of the offered cards, or -1 to take none.</summary>
        public static string TakeReward(RunState r, int cardIndex)
        {
            if (r.Phase != RunPhase.Reward || !r.Reward.Active) return "no reward is waiting";
            if (r.Reward.RelicChoices.Count > 0) return "choose a relic first";
            if (cardIndex >= r.Reward.Cards.Count) return "no such card";
            if (cardIndex >= 0) r.Deck.Add(r.Reward.Cards[cardIndex]);
            r.Reward.Picks.Clear();
            r.Reward.Active = false;
            r.Phase = RunPhase.Map;
            return null;
        }

        public static int FieldRepairAmount(RunState r, RunContent c) => c.Config.FieldRepair + RelicSum(r, c, x => x.FieldRepair);

        /// <summary>Instead of a card: spend the lull on field repairs to every surviving ship.</summary>
        public static string TakeFieldRepair(RunState r, RunContent c)
        {
            if (r.Phase != RunPhase.Reward || !r.Reward.Active) return "no reward is waiting";
            if (r.Reward.RelicChoices.Count > 0) return "choose a relic first";
            int hull = FieldRepairAmount(r, c);
            foreach (var s in r.Ships)
                if (s.Alive) s.Hull = Math.Min(s.MaxHull, s.Hull + hull);
            r.Reward.Picks.Clear();
            r.Reward.Active = false;
            r.Phase = RunPhase.Map;
            return null;
        }

        // ================================================================ events

        /// <summary>Why a choice can't be taken (it costs more than the fleet has), or null.</summary>
        public static string CanChoose(RunState r, EventChoice choice)
        {
            foreach (var o in choice.Outcomes)
            {
                if (o.Kind == OutcomeKind.Scrap && r.Scrap + o.Amount < 0) return $"needs {-o.Amount} scrap";
                if (o.Kind == OutcomeKind.Ordinals && r.Ordinals + o.Amount < 0) return $"needs {-o.Amount} crew";
                if (o.Kind == OutcomeKind.Approval && r.Approval + o.Amount < 0) return $"needs {-o.Amount} approval";
                if (o.Kind == OutcomeKind.Darts && r.Darts + o.Amount < 0) return $"needs {-o.Amount} craft aboard";
            }
            return null;
        }

        public static string ChooseEvent(RunState r, RunContent c, int choiceIndex)
        {
            if (r.Phase != RunPhase.Event) return "no event is waiting";
            var ev = c.Event(r.EventId);
            if (choiceIndex < 0 || choiceIndex >= ev.Choices.Count) return "no such choice";
            var choice = ev.Choices[choiceIndex];
            string blocked = CanChoose(r, choice);
            if (blocked != null) return blocked;

            var effects = new List<string>();
            string battle = null;
            foreach (var o in choice.Outcomes)
            {
                switch (o.Kind)
                {
                    case OutcomeKind.Scrap:
                        r.Scrap += o.Amount;
                        effects.Add($"{Signed(o.Amount)} scrap");
                        break;
                    case OutcomeKind.Ordinals:
                    {
                        int before = r.Ordinals;
                        r.Ordinals = Math.Max(0, Math.Min(r.MaxOrdinals, r.Ordinals + o.Amount));
                        effects.Add($"{Signed(r.Ordinals - before)} {c.Faction.CrewName}");
                        break;
                    }
                    case OutcomeKind.HullFlagship:
                        effects.Add($"{r.Flagship.Name} {Signed(ChangeHull(r.Flagship, o.Amount))} hull");
                        break;
                    case OutcomeKind.HullAll:
                        foreach (var s in r.Ships.Where(s => s.Alive)) effects.Add($"{s.Name} {Signed(ChangeHull(s, o.Amount))} hull");
                        break;
                    case OutcomeKind.MaxHullFlagship:
                        r.Flagship.MaxHull = Math.Max(10, r.Flagship.MaxHull + o.Amount);
                        r.Flagship.Hull = Math.Min(r.Flagship.MaxHull, r.Flagship.Hull + Math.Max(0, o.Amount));
                        effects.Add($"{r.Flagship.Name} {Signed(o.Amount)} maximum hull");
                        break;
                    case OutcomeKind.Darts:
                    {
                        int before = r.Darts;
                        r.Darts = Math.Max(0, Math.Min(r.MaxDarts, r.Darts + o.Amount));
                        effects.Add($"{Signed(r.Darts - before)} darts");
                        break;
                    }
                    case OutcomeKind.AddCard:
                        if (o.Ship < r.Ships.Count && r.Ships[o.Ship].Alive)
                        {
                            // on the field a weapon or system goes into the hold; an order into the deck
                            if (r.Field && Fleet.IsItem(o.Id)) Fleet.Add(r, c, o.Id, o.Ship);
                            else r.Deck.Add(new DeckCard(o.Id, o.Ship));
                            effects.Add($"gained {PaperCards.Get(o.Id).Name}");
                        }
                        break;
                    case OutcomeKind.GainShip:
                    {
                        var hull = EventHull(r, c, o.Id);
                        string err = hull == null ? "no hull" : AddShip(r, c, hull.Id, o.Amount > 0 ? o.Amount : 100);
                        if (err == null) effects.Add($"{r.Ships[r.Ships.Count - 1].Name} joins the fleet");
                        else
                        {
                            // no room: it is stripped for what it is worth instead
                            r.Scrap += 40;
                            effects.Add("no room in the fleet, so it is stripped: +40 scrap");
                        }
                        break;
                    }
                    case OutcomeKind.AddJunk:
                        if (r.Field) break; // junk is never drawn on the field, so a field run collects none
                        for (int i = 0; i < Math.Max(1, o.Amount); i++) r.Deck.Add(new DeckCard(o.Id, -1));
                        effects.Add($"{PaperCards.Get(o.Id).Name} added to the deck");
                        break;
                    case OutcomeKind.RemoveJunk:
                    {
                        int removed = 0;
                        for (int i = 0; i < Math.Max(1, o.Amount); i++)
                        {
                            int at = r.Deck.FindIndex(d => d.Ship < 0);
                            if (at < 0) break;
                            r.Deck.RemoveAt(at);
                            removed++;
                        }
                        effects.Add($"{removed} junk card{(removed == 1 ? "" : "s")} removed");
                        break;
                    }
                    case OutcomeKind.RivalsAdvance:
                        r.ConcordProgress += o.Amount;
                        r.ChorusProgress += o.Amount;
                        effects.Add(o.Amount > 0 ? "the rivals gain ground" : "the rivals lose ground");
                        break;
                    case OutcomeKind.Approval:
                    {
                        int before = r.Approval;
                        r.Approval = Math.Max(0, Math.Min(c.Faction.MaxApproval, r.Approval + o.Amount));
                        effects.Add($"{Signed(r.Approval - before)} approval");
                        break;
                    }
                    case OutcomeKind.GainOfficer:
                    {
                        string name = CommissionOfficer(r, c);
                        if (name != null) effects.Add($"{name} came aboard");
                        break;
                    }
                    case OutcomeKind.HealOfficers:
                        foreach (var officer in r.Officers) officer.Wounded = false;
                        effects.Add("every officer is back on duty");
                        break;
                    case OutcomeKind.EnrageBoss:
                        r.VennEnraged = true;
                        effects.Add("the gate fleet will be reinforced");
                        break;
                    case OutcomeKind.GainRelic:
                    {
                        if (!string.IsNullOrEmpty(o.Id))
                        {
                            // a named relic (a Relic Site's): taken once
                            if (!r.Relics.Contains(o.Id)) { GainRelic(r, c, o.Id); effects.Add($"relic: {c.Relic(o.Id).Name} ({c.Relic(o.Id).Text.TrimEnd('.')})"); }
                            break;
                        }
                        var pool = RelicPool(r, c);
                        if (pool.Count == 0) break;
                        var relic = pool[(int)(((ulong)r.Seed + (ulong)r.NodesVisited * 13UL + (ulong)r.Relics.Count * 5UL) % (ulong)pool.Count)];
                        GainRelic(r, c, relic.Id);
                        effects.Add($"relic: {relic.Name} ({relic.Text.TrimEnd('.')})");
                        break;
                    }
                    case OutcomeKind.StartBattle:
                        r.PendingHazard = "";
                        battle = o.Id;
                        r.PendingRewardPercent = o.Amount > 0 ? o.Amount : 100;
                        break;
                }
            }

            r.EventResult = choice.Result + (effects.Count > 0 ? "\n\n" + Capital(string.Join(", ", effects)) + "." : "");
            r.Journal.Add($"{ev.Title}: {choice.Label}");
            if (battle != null)
            {
                r.PendingEncounter = battle;
                r.Phase = RunPhase.Battle;
            }
            else r.Phase = RunPhase.EventResult;
            return null;
        }

        public static string CloseEvent(RunState r)
        {
            if (r.Phase != RunPhase.EventResult) return "no event result is showing";
            r.Phase = RunPhase.Map;
            return null;
        }

        static int ChangeHull(ShipState s, int amount)
        {
            int before = s.Hull;
            s.Hull = Math.Max(1, Math.Min(s.MaxHull, s.Hull + amount));
            return s.Hull - before;
        }

        static string Signed(int v) => v >= 0 ? "+" + v : v.ToString();

        static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        // ================================================================ shipyard

        static void OpenShop(RunState r, RunContent c, Pcg32 rng)
        {
            var shop = new ShopState { Active = true };
            if (r.Field)
            {
                // the yard sells what a won battle offers: two abilities or orders the fleet lacks, and two upgrades
                Fleet.Ensure(r, c);
                foreach (var x in PickCards(r, c, rng, c.Rewards.Count)
                    .Where(x => FieldBattle.Order(PaperCards.Get(x.Card)) != null || (Fleet.IsItem(x.Card) ? !Fleet.Has(r, x.Card) : !r.Deck.Any(d => d.Card == x.Card && d.Ship == x.Ship))).Take(2))
                {
                    shop.Picks.Add(new RewardPick { Kind = "card", Id = x.Card, Ship = x.Ship });
                    shop.PickPrices.Add(x.Price);
                }
                // and one hull, while the fleet has room for it
                var hulls = SaleHulls(r, c);
                rng.Shuffle(hulls);
                if (LiveShips(r) < FleetCap(r, c))
                    foreach (var hull in hulls.Take(2))
                    {
                        shop.Picks.Add(new RewardPick { Kind = "ship", Id = hull.Id, Ship = -1 });
                        shop.PickPrices.Add(hull.Price);
                    }
                foreach (var u in Shuffled(UpgradeOptions(r), rng))
                {
                    if (shop.Picks.Count(p => p.Kind != "ship") >= 4) break;
                    if (shop.Picks.Any(p => p.Kind == "upgrade" && p.Id == u.Id && p.Ship == u.Ship && p.Item == u.Item)) continue;
                    shop.Picks.Add(u);
                    shop.PickPrices.Add(c.Config.UpgradeCost);
                }
            }
            else
                foreach (var x in PickCards(r, c, rng, 3))
                {
                    shop.Cards.Add(new DeckCard(x.Card, x.Ship));
                    shop.CardPrices.Add(x.Price);
                }
            for (int slot = 0; slot < c.Config.Slots.Count && slot < r.Modules.Count; slot++)
            {
                var options = c.Modules.Where(m => m.Slot == c.Config.Slots[slot] && m.Id != r.Modules[slot] && (r.Field ? WorksOnField(m) : !m.FieldOnly)).ToList();
                if (options.Count > 0) shop.Modules.Add(rng.Pick(options).Id);
            }
            r.Shop = shop;
        }

        static string Pay(RunState r, int cost)
        {
            if (r.Phase != RunPhase.Shipyard || !r.Shop.Active) return "not at a shipyard";
            if (r.Scrap < cost) return $"needs {cost} scrap";
            r.Scrap -= cost;
            r.Shop.Purchases++;
            return null;
        }

        public static int RepairCost(RunState r, RunContent c, int ship)
            => ship < r.Ships.Count && r.Ships[ship].Alive ? (r.Ships[ship].MaxHull - r.Ships[ship].Hull) * RepairCostPerHull(r, c) : 0;

        /// <summary>What a yard charges a point of hull, less what the relics take off (never below 1 while it charges at all).</summary>
        public static int RepairCostPerHull(RunState r, RunContent c)
        {
            int per = c.Config.RepairCostPerHull;
            return per <= 0 ? per : Math.Max(1, per - RelicSum(r, c, x => x.YardRepairDiscount));
        }

        /// <summary>Repair a ship as far as the scrap goes.</summary>
        public static string Repair(RunState r, RunContent c, int ship)
        {
            if (r.Phase != RunPhase.Shipyard) return "not at a shipyard";
            if (ship < 0 || ship >= r.Ships.Count || !r.Ships[ship].Alive) return "no such ship";
            var s = r.Ships[ship];
            int per = RepairCostPerHull(r, c);
            int hull = Math.Min(s.MaxHull - s.Hull, per > 0 ? r.Scrap / per : s.MaxHull);
            if (s.MaxHull == s.Hull) return $"{s.Name} is not damaged";
            if (hull <= 0) return $"needs {per} scrap per hull point";
            string err = Pay(r, hull * per);
            if (err != null) return err;
            s.Hull += hull;
            return null;
        }

        public static string RemoveJunk(RunState r, RunContent c)
        {
            if (r.JunkCount() == 0) return "no junk in the deck";
            string err = Pay(r, c.Config.RemoveJunkCost);
            if (err != null) return err;
            r.Deck.RemoveAt(r.Deck.FindIndex(d => d.Ship < 0));
            return null;
        }

        /// <summary>
        /// Strike one chosen card from the deck for good: a thinner deck draws its best cards more often.
        /// Junk has its own cheaper service; the deck can't go below <see cref="RunConfig.MinDeckSize"/>.
        /// </summary>
        public static string CheckRemoveCard(RunState r, RunContent c, int deckIndex)
        {
            if (r.Phase != RunPhase.Shipyard || !r.Shop.Active) return "not at a shipyard";
            if (deckIndex < 0 || deckIndex >= r.Deck.Count) return "no such card";
            if (r.Deck[deckIndex].Ship < 0) return "junk is stripped out by its own service";
            if (r.Deck.Count(d => d.Ship >= 0) <= c.Config.MinDeckSize) return $"the deck can't go below {c.Config.MinDeckSize} cards";
            if (r.Scrap < c.Config.RemoveCardCost) return $"needs {c.Config.RemoveCardCost} scrap";
            return null;
        }

        public static string RemoveCard(RunState r, RunContent c, int deckIndex)
        {
            string err = CheckRemoveCard(r, c, deckIndex) ?? Pay(r, c.Config.RemoveCardCost);
            if (err != null) return err;
            r.Journal.Add($"Struck {PaperCards.Get(r.Deck[deckIndex].Card).Name} from the deck.");
            r.Deck.RemoveAt(deckIndex);
            return null;
        }

        public static string BuyCard(RunState r, int index)
        {
            if (r.Phase != RunPhase.Shipyard) return "not at a shipyard";
            if (index < 0 || index >= r.Shop.Cards.Count) return "no such card";
            string err = Pay(r, r.Shop.CardPrices[index]);
            if (err != null) return err;
            r.Deck.Add(r.Shop.Cards[index]);
            r.Shop.Cards.RemoveAt(index);
            r.Shop.CardPrices.RemoveAt(index);
            return null;
        }

        /// <summary>
        /// Why one of the yard's picks can't be bought now, or null: the fleet is at its cap (a ship), no living ship
        /// has a hardpoint the weapon or system fits, the ship chosen for it can't take it, or the scrap is short.
        /// </summary>
        public static string CheckBuyPick(RunState r, RunContent c, int index, int ship = -1, int socket = -1)
        {
            if (r.Phase != RunPhase.Shipyard || !r.Shop.Active) return "not at a shipyard";
            if (index < 0 || index >= r.Shop.Picks.Count) return "nothing like that on offer";
            var p = r.Shop.Picks[index];
            if (p.Kind == "ship" && LiveShips(r) >= FleetCap(r, c)) return $"the fleet is at its cap of {FleetCap(r, c)} ships for this sector";
            string size = p.Kind == "card" && r.Field ? Fleet.SizeOf(p.Id) : null;
            if (size != null)
            {
                string what = size == Fleet.System ? "a system hardpoint" : $"a {Fleet.SizeName(size).ToLowerInvariant()} weapon hardpoint{(size == Fleet.Large ? "" : " or larger")}";
                if (Fleet.Places(r, c, p.Id).Count == 0) return $"no ship in the fleet has {what}";
                if (ship >= 0)
                {
                    if (Fleet.RoomFor(r, c, ship, size) == Fleet.Room.None) return $"{(ship < r.Ships.Count ? r.Ships[ship].Name : "that ship")} has no {what.Substring(2)}";
                    if (socket >= 0 && !Fleet.SocketsFor(r, c, ship, size).Contains(socket)) return "it does not fit that hardpoint";
                }
            }
            if (r.Scrap < r.Shop.PickPrices[index]) return $"needs {r.Shop.PickPrices[index]} scrap";
            return null;
        }

        /// <summary>
        /// Buy one of the abilities, orders, upgrades or ships a yard sells on a field run. A weapon or system goes on
        /// the hardpoint chosen (<paramref name="ship"/>, <paramref name="socket"/>: what was there goes to the hold),
        /// or with none chosen, on the first ship with room for it.
        /// </summary>
        public static string BuyPick(RunState r, RunContent c, int index, int ship = -1, int socket = -1)
        {
            string err = CheckBuyPick(r, c, index, ship, socket) ?? Pay(r, r.Shop.PickPrices[index]);
            if (err != null) return err;
            var p = r.Shop.Picks[index];
            if (ship >= 0 && p.Kind == "card" && r.Field && Fleet.IsItem(p.Id))
            {
                var item = Fleet.Add(r, c, p.Id, ship);
                if (socket < 0) socket = Fleet.Places(r, c, p.Id).Where(x => x.ship == ship).Select(x => x.socket).DefaultIfEmpty(-1).First();
                if (socket >= 0 && Fleet.Where(r, item.Id) != (ship, socket)) Fleet.Mount(r, c, item.Id, ship, socket);
            }
            else ApplyPick(r, c, p);
            r.Shop.Picks.RemoveAt(index);
            r.Shop.PickPrices.RemoveAt(index);
            return null;
        }

        /// <summary>Why a refit can't be bought now, or null.</summary>
        public static string CheckFitModule(RunState r, RunContent c, string moduleId)
        {
            if (r.Phase != RunPhase.Shipyard || !r.Shop.Active) return "not at a shipyard";
            if (!r.Shop.Modules.Contains(moduleId)) return "that module is not on offer";
            if (!r.Flagship.Alive) return "the flagship is lost";
            if (r.Scrap < c.Config.ModuleCost) return $"needs {c.Config.ModuleCost} scrap";
            return null;
        }

        /// <summary>
        /// What an upgrade changes, as one number before and after: ("Damage", "4", "5"), ("Rests", "2 turns", "1 turn").
        /// Null when the pick is not an upgrade or the ability can't take it.
        /// </summary>
        public static (string stat, string before, string after)? UpgradeStep(RunState r, RewardPick p)
        {
            if (p == null || p.Kind != "upgrade") return null;
            var held = p.Item >= 0 ? Fleet.Item(r, p.Item) : null;
            var before = held != null ? Fleet.Ability(held) : FieldBattle.Version(r, new DeckCard(p.Id, p.Ship));
            var after = held != null ? Fleet.Ability(held) : FieldBattle.Version(r, new DeckCard(p.Id, p.Ship));
            if (before == null || !UpgradeFits(before, p.Upgrade)) return null;
            FieldBattle.Upgrade(after, new[] { p.Upgrade });
            string InSpans(int v) => (v / OpenMath.Span).ToString();
            string Turns(int v) => v == 1 ? "1 turn" : $"{v} turns";
            switch (p.Upgrade)
            {
                case "damage": return before.Weapon.Type == OpenDamage.Ion ? ("Strips", before.Weapon.Damage.ToString(), after.Weapon.Damage.ToString()) : ("Damage", before.Weapon.Damage.ToString(), after.Weapon.Damage.ToString());
                case "range": return ("Range", InSpans(before.Weapon.Range), InSpans(after.Weapon.Range));
                case "cool": return ("Heat", before.Heat.ToString(), after.Heat.ToString());
                case "stacks": return (before.Weapon.Type == OpenDamage.Ion ? "Ionised" : "Burning", before.Weapon.Stacks.ToString(), after.Weapon.Stacks.ToString());
                case "reach": return ("Reach", InSpans(before.Reach), InSpans(after.Reach));
                case "quick": return ("Rests", Turns(before.Cooldown), Turns(after.Cooldown));
                default:
                    string stat = before.Kind == OpenKind.Shields ? "Shields" : before.Kind == OpenKind.Vent ? "Vents" : before.Kind == OpenKind.Repair ? "Mends"
                        : before.Kind == OpenKind.Brace ? "Armor" : "Flak";
                    return (stat, before.Amount.ToString(), after.Amount.ToString());
            }
        }

        /// <summary>What a hull brings to the field, for comparing ships: hull, speed in spans, actions a turn, shields.</summary>
        public static (int hull, int speed, int actions, int shields) HullStats(HullDef hull)
        {
            var spec = UnitLibrary.Get(hull.Unit);
            return (Math.Max(1, spec.Hull), hull.Speed > 0 ? hull.Speed : Math.Max(2, spec.MaxSpeed * 2), 2, spec.Shields);
        }

        /// <summary>The same for a ship of the fleet as it is: its own hull, and the flagship's modules and extra action.</summary>
        public static (int hull, int speed, int actions, int shields) ShipStats(RunState r, RunContent c, int ship)
        {
            var s = r.Ships[ship];
            var hull = Fleet.HullOf(c, s);
            var spec = UnitLibrary.Get(s.Unit);
            int speed = hull.Speed > 0 ? hull.Speed : Math.Max(2, spec.MaxSpeed * 2), actions = 2, shields = spec.Shields;
            if (ship == FlagshipIndex)
            {
                actions = 3;
                foreach (string id in r.Modules)
                {
                    var m = c.Module(id);
                    speed += m.MaxSpeed * 2;
                    shields += m.Shields;
                }
                speed = Math.Max(2, speed);
            }
            return (s.MaxHull, speed, actions, shields);
        }

        /// <summary>Refit a flagship slot with an offered module: its cards replace the old module's cards.</summary>
        public static string FitModule(RunState r, RunContent c, string moduleId)
        {
            if (r.Phase != RunPhase.Shipyard) return "not at a shipyard";
            if (!r.Shop.Modules.Contains(moduleId)) return "that module is not on offer";
            var m = c.Module(moduleId);
            int slot = c.Config.Slots.IndexOf(m.Slot);
            if (slot < 0 || slot >= r.Modules.Count) return "no such slot";
            string err = Pay(r, c.Config.ModuleCost);
            if (err != null) return err;

            var old = Refit(r, c, m, slot);
            r.Shop.Modules.Remove(moduleId);
            r.Shop.Modules.Add(old.Id);
            return null;
        }

        /// <summary>True if every card the module gives has a field version, so a field run can use all of it.</summary>
        public static bool WorksOnField(ModuleDef m) => m.Cards.All(id => FieldBattle.Version(PaperCards.Get(id)) != null);

        /// <summary>Put a module in a flagship slot: its cards replace the old module's, and the hull follows. Returns what came out.</summary>
        static ModuleDef Refit(RunState r, RunContent c, ModuleDef m, int slot)
        {
            var old = c.Module(r.Modules[slot]);
            // on the field a ship fights with the gear on its hardpoints, not its cards: the old module's weapons and
            // systems leave the hold and the new one's come aboard, fitted to the flagship where there is room
            if (r.Field) Fleet.Ensure(r, c);
            foreach (string card in old.Cards)
            {
                int at = r.Deck.FindIndex(d => d.Ship == FlagshipIndex && d.Card == card);
                if (at >= 0) r.Deck.RemoveAt(at);
            }
            // two copies of a card are one ability on the field, so one item per card; gear both modules carry stays
            // where it is, with its upgrades
            if (r.Field)
                foreach (string card in old.Cards.Distinct().Except(m.Cards).Where(Fleet.IsItem)) Fleet.Remove(r, card, FlagshipIndex);
            foreach (string card in m.Cards) r.Deck.Add(new DeckCard(card, FlagshipIndex));
            if (r.Field)
                foreach (string card in m.Cards.Distinct().Except(old.Cards).Where(Fleet.IsItem)) Fleet.Add(r, c, card, FlagshipIndex);
            var flag = r.Flagship;
            flag.MaxHull += m.Hull - old.Hull;
            flag.Hull = Math.Max(1, Math.Min(flag.MaxHull, flag.Hull + Math.Max(0, m.Hull - old.Hull)));
            r.Modules[slot] = m.Id;
            r.Journal.Add($"Refit: {old.Name} replaced by {m.Name}.");
            return old;
        }

        public static string RebuildEscort(RunState r, RunContent c)
        {
            if (r.Escort == null || r.Escort.Alive) return "the escort is not lost";
            string err = Pay(r, c.Config.RebuildEscortCost);
            if (err != null) return err;
            r.Escort.Alive = true;
            // a new ship and a new crew: the old one's rank went down with it
            r.Escort.MaxHull -= (Veterancy.Rank(c, r.Escort) - 1) * c.Config.RankHull;
            r.Escort.Fights = 0;
            r.Escort.Perks.Clear();
            r.Escort.PerkChoices.Clear();
            r.Escort.Hull = r.Escort.MaxHull;
            r.Journal.Add($"A new {r.Escort.Name} joined the fleet.");
            return null;
        }

        public static string BuyDart(RunState r, RunContent c)
        {
            if (r.Darts >= r.MaxDarts) return "the hangar is full";
            string err = Pay(r, c.Config.DartCost);
            if (err != null) return err;
            r.Shop.Purchases--; // loading a dart takes no yard time
            r.Darts++;
            return null;
        }

        public static string BuyOrdinals(RunState r, RunContent c)
        {
            if (r.Ordinals >= r.MaxOrdinals) return "the vats are full";
            string err = Pay(r, c.Config.OrdinalCost * c.Config.OrdinalsPerPurchase);
            if (err != null) return err;
            r.Ordinals = Math.Min(r.MaxOrdinals, r.Ordinals + c.Config.OrdinalsPerPurchase);
            return null;
        }

        // ================================================================ officers and the Council

        /// <summary>Bring aboard an officer the fleet does not have yet, if there is a berth. Returns their name, or null.</summary>
        static string CommissionOfficer(RunState r, RunContent c)
        {
            if (r.Officers.Count >= c.Faction.MaxOfficers) return null;
            var pool = c.Officers.Where(o => r.Officers.All(have => have.Id != o.Id)).ToList();
            if (pool.Count == 0) return null;
            // Chosen from the run seed and the roster so far, so a vote and an event on the same node do not conflict over the run RNG.
            var pick = pool[(int)(((ulong)r.Seed + (ulong)r.Officers.Count * 31UL + (ulong)r.NodesVisited * 7UL) % (ulong)pool.Count)];
            r.Officers.Add(new OfficerState { Id = pick.Id });
            r.Journal.Add($"{pick.Name}, {pick.Role}, came aboard.");
            return pick.Name;
        }

        /// <summary>Why the Council can't be asked for this now, or null.</summary>
        public static string CanCallVote(RunState r, RunContent c, MotionDef m)
        {
            if (!c.Faction.HasCouncil) return "this fleet answers to nobody's vote";
            if (r.Phase != RunPhase.Map) return "the Council sits between jumps";
            if (r.Approval < m.Cost) return $"needs {m.Cost} approval";
            if (m.Officer && r.Officers.Count >= c.Faction.MaxOfficers) return "every officer's berth is taken";
            if (m.Officer && c.Officers.All(o => r.Officers.Any(have => have.Id == o.Id))) return "nobody is left to commission";
            if (m.HealOfficers && r.Officers.All(o => !o.Wounded)) return "no officer is wounded";
            if (m.Hull > 0 && r.Ships.All(s => !s.Alive || s.Hull >= s.MaxHull)) return "no ship is damaged";
            if (m.Craft > 0 && r.Darts >= r.MaxDarts) return "the hangar is full";
            if (m.Crew > 0 && r.Ordinals >= r.MaxOrdinals) return "the crew is at strength";
            return null;
        }

        /// <summary>Put a motion to the Council: approval is spent and the fleet gets what it voted for at once.</summary>
        public static string CallVote(RunState r, RunContent c, int motionIndex)
        {
            if (motionIndex < 0 || motionIndex >= c.Motions.Count) return "no such motion";
            var m = c.Motions[motionIndex];
            string blocked = CanCallVote(r, c, m);
            if (blocked != null) return blocked;
            r.Approval -= m.Cost;
            if (m.Hull > 0)
                foreach (var s in r.Ships.Where(s => s.Alive)) s.Hull = Math.Min(s.MaxHull, s.Hull + m.Hull);
            r.Scrap += m.Scrap;
            if (m.Craft > 0) r.Darts = Math.Min(r.MaxDarts, r.Darts + m.Craft);
            if (m.Crew > 0) r.Ordinals = Math.Min(r.MaxOrdinals, r.Ordinals + m.Crew);
            if (m.RivalsBack > 0)
            {
                r.ConcordProgress = Math.Max(0, r.ConcordProgress - m.RivalsBack);
                r.ChorusProgress = Math.Max(0, r.ChorusProgress - m.RivalsBack);
            }
            if (m.HealOfficers)
                foreach (var officer in r.Officers) officer.Wounded = false;
            if (m.Officer) CommissionOfficer(r, c);
            r.Journal.Add($"The Council voted: {m.Name}.");
            return null;
        }

        /// <summary>Shipyard sickbay: one wounded officer back on duty.</summary>
        public static string HealOfficer(RunState r, RunContent c)
        {
            var patient = r.Officers.Find(x => x.Wounded);
            if (patient == null) return "no officer is wounded";
            string err = Pay(r, c.Config.HealOfficerCost);
            if (err != null) return err;
            patient.Wounded = false;
            return null;
        }

        /// <summary>Seed false beacons from the yard's relays: both rivals lose ground. Once per visit, no dock time.</summary>
        public static string Sabotage(RunState r, RunContent c)
        {
            if (r.Phase != RunPhase.Shipyard || !r.Shop.Active) return "not at a shipyard";
            if (r.Shop.Sabotaged) return "the beacons are already seeded";
            string err = Pay(r, c.Config.SabotageCost);
            if (err != null) return err;
            r.Shop.Purchases--;
            r.Shop.Sabotaged = true;
            r.ConcordProgress = Math.Max(0, r.ConcordProgress - c.Config.SabotageAmount);
            r.ChorusProgress = Math.Max(0, r.ChorusProgress - c.Config.SabotageAmount);
            r.Journal.Add("False beacons seeded. The rivals are chasing echoes.");
            return null;
        }

        /// <summary>Leave the yard. Every service bought cost time: the rivals advance for each.</summary>
        public static string LeaveShipyard(RunState r, RunContent c)
        {
            if (r.Phase != RunPhase.Shipyard) return "not at a shipyard";
            if (r.Edict.InForce && c.Edict(r.Edict.Id).Kind == "austerity") r.Edict.Progress += r.Shop.Purchases;
            int delay = r.Shop.Purchases * c.Config.ShipyardDelayPerPurchase;
            r.ConcordProgress += delay;
            r.ChorusProgress += delay;
            r.Shop.Active = false;
            r.Phase = RunPhase.Map;
            return null;
        }

        // ================================================================ score

        public static int Score(RunState r)
        {
            int score = r.BattlesWon * 50 + r.NodesVisited * 10 + r.Scrap + r.Relics.Count * 25 + (r.Sector - 1) * 300;
            if (r.Nemesis.LastOutcome == NemesisOutcome.Killed) score += 100;
            if (r.Result == RunResult.Victory)
            {
                score += 500 + r.Ships.Where(s => s.Alive).Sum(s => s.Hull) * 5 + r.Ordinals * 3;
                if (!ConcordAhead(r)) score += 150;
                if (!ChorusAhead(r)) score += 100;
            }
            return score;
        }
    }
}
