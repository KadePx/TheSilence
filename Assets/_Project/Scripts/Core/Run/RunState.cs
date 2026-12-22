using System;
using System.Collections.Generic;

namespace Silence.Core.Run
{
    public enum RunPhase { Map = 0, Battle = 1, Reward = 2, Event = 3, EventResult = 4, Shipyard = 5, Over = 6, Hail = 7, SectorClear = 8 }

    public enum RunResult { Ongoing = 0, Victory = 1, Defeat = 2, Outpaced = 3 }

    public enum NodeKind { Battle = 0, Elite = 1, Event = 2, Shipyard = 3, Boss = 4, Nemesis = 5 }

    public enum NemesisOutcome { None = 0, Escaped = 1, Standoff = 2, Killed = 3, Dodged = 4 }

    /// <summary>A capital ship between battles. Index 0 in <see cref="RunState.Ships"/> is the flagship, 1 the escort.</summary>
    [Serializable]
    public sealed class ShipState
    {
        public string Unit = "";
        public string Name = "";
        public int Hull;
        public int MaxHull;
        public bool Alive = true;
        /// <summary>Field runs: the hull it is (<see cref="HullDef"/>), and the item fitted to each hardpoint (-1: empty).</summary>
        public string HullId = "";
        public List<int> Fit = new List<int>();
        /// <summary>Won fights it has come through alive. Its rank follows from this (<see cref="Veterancy.Rank"/>).</summary>
        public int Fights;
        /// <summary>Veteran perks it has taken (<see cref="Veterancy"/> ids), one per rank past I.</summary>
        public List<string> Perks = new List<string>();
        /// <summary>A rank earned and its perk not yet chosen: the ids on offer. Empty: nothing to choose.</summary>
        public List<string> PerkChoices = new List<string>();
        /// <summary>When it was lost: <see cref="RunState.NodesVisited"/> at the fight that destroyed it (0 while it is alive, or lost in a save from before).</summary>
        public int LostOrder;
    }

    /// <summary>A card in the run deck: the card id and the ship that provides it (-1 for junk).</summary>
    [Serializable]
    public struct DeckCard
    {
        public string Card;
        public int Ship;

        public DeckCard(string card, int ship)
        {
            Card = card;
            Ship = ship;
        }
    }

    [Serializable]
    public sealed class MapNode
    {
        public int Id;
        public int Layer;
        /// <summary>Vertical position on the map, 0 (top) to 3.</summary>
        public int Lane;
        public NodeKind Kind;
        /// <summary>Encounter id for battle, elite and boss nodes.</summary>
        public string Encounter = "";
        /// <summary>Event id for event nodes.</summary>
        public string Event = "";
        public List<int> Next = new List<int>();
        /// <summary>Jump lanes: nodes two layers on that can be reached from here at a cost in hull.</summary>
        public List<int> Jumps = new List<int>();
        /// <summary>Hazard a fight here is fought in: "ion_storm", "asteroid_field", "nebula" or empty.</summary>
        public string Hazard = "";
        /// <summary>What a won fight here pays besides scrap, on a battle node: "arms", "upgrade" or "salvage" (<see cref="RunRules.Spoils"/>).
        /// Empty elsewhere; read it through <see cref="RunRules.SpoilAt"/>, which hides it while the commander waits on the node.</summary>
        public string Spoil = "";
        public bool Visited;
    }

    /// <summary>One thing a won field battle offers: a module refit, an upgrade to a ship's weapon, or a card (an order or a new ability).</summary>
    [Serializable]
    public sealed class RewardPick
    {
        /// <summary>"module", "upgrade" or "card".</summary>
        public string Kind = "";
        /// <summary>The module id, or the card id.</summary>
        public string Id = "";
        /// <summary>The ship the card belongs to (an upgrade, a card).</summary>
        public int Ship;
        /// <summary>For an upgrade: "damage", "range", "cool" or "stacks".</summary>
        public string Upgrade = "";
        /// <summary>For an upgrade on a field run: the item in the hold it improves.</summary>
        public int Item = -1;
        /// <summary>For a ship: how much of its hull it joins with, in percent (a prize comes in damaged).</summary>
        public int HullPercent = 100;
    }

    /// <summary>An upgrade a ship's weapon carries for the rest of the run (field battles).</summary>
    [Serializable]
    public sealed class AbilityUpgrade
    {
        public int Ship;
        public string Card = "";
        /// <summary>"damage" (+1), "range" (+2 spans), "cool" (1 less Heat) or "stacks" (+1 Burning or Ionised).</summary>
        public string Kind = "";
    }

    /// <summary>What a won battle offers: scrap (already banked) and one card out of a few.</summary>
    [Serializable]
    public sealed class RewardOffer
    {
        public bool Active;
        public int Scrap;
        public int Ordinals;
        public List<DeckCard> Cards = new List<DeckCard>();
        /// <summary>On a field run, in place of <see cref="Cards"/>: take one.</summary>
        public List<RewardPick> Picks = new List<RewardPick>();
        public string Note = "";
        // Optional, bound to this offer only. Older saves and full result screens have no recap.
        public string Highlight = "", Breakdown = "";
        /// <summary>What the crews mended after the fight, for the salvage screen ("Sixth Verdict +4 hull"); empty: nothing.</summary>
        public string Patch = "";
        /// <summary>A relic that came with the victory (already in <see cref="RunState.Relics"/>), or empty.</summary>
        public string Relic = "";
        /// <summary>Relics to choose one of before anything else is taken (an elite's hold). Empty once chosen.</summary>
        public List<string> RelicChoices = new List<string>();
        /// <summary>The spoil of the node this fight was won on (field runs; empty: none).</summary>
        public string Spoil = "";
    }

    /// <summary>The Edict in force this sector and how it stands.</summary>
    [Serializable]
    public sealed class EdictState
    {
        public string Id = "";
        /// <summary>Counted toward the order (Ordinals expended, yard services bought, elites won).</summary>
        public int Progress;
        /// <summary>Broken past mending (a stand-off under No Quarter, the escort lost).</summary>
        public bool Failed;
        /// <summary>Judged at the gate: 0 not yet, 1 obeyed, 2 failed.</summary>
        public int Verdict;

        public bool InForce => !string.IsNullOrEmpty(Id) && Verdict == 0;
    }

    /// <summary>An officer aboard the flagship. Wounded officers give nothing until a yard or a Council motion sees to them.</summary>
    [Serializable]
    public sealed class OfficerState
    {
        public string Id = "";
        public bool Wounded;
    }

    /// <summary>One observation from the final fight. A default value means no reliable attribution.</summary>
    [Serializable]
    public struct LossEvidence
    {
        public string ReactorShip;
        public string ExposedShip, ExposedSide;
        public int Hits;
        public string Attacker, Weapon;
        public int HullDamage;
        public bool Missile;
    }

    /// <summary>The encounter that destroyed the fleet or held the gate.</summary>
    [Serializable]
    public sealed class DefeatRecord
    {
        public string Encounter = "";
        public int Sector, Turn;
        public string Boss = "";
        public LossEvidence Evidence;
    }

    /// <summary>
    /// The rival commander hunting this run. Each meeting they survive leaves a mark: a rank, a grudge,
    /// a scar from whatever hurt them most and a refit against it.
    /// </summary>
    [Serializable]
    public sealed class NemesisState
    {
        public string Id = "";
        public bool Alive;
        /// <summary>1 to 3. At rank 3 the commander no longer breaks off.</summary>
        public int Rank = 1;
        /// <summary>0 to 3. Rises with every meeting; at 3 the next return is at rank 3.</summary>
        public int Grudge;
        public int Meetings;
        /// <summary>Map node where the commander waits, or -1.</summary>
        public int Node = -1;
        /// <summary>What that node was before the commander took it, to put back when they move on.</summary>
        public NodeKind NodeWas = NodeKind.Battle;
        /// <summary>No lane left to wait on in this sector: the commander has gone back to the Concord main fleet.</summary>
        public bool FellBack;
        /// <summary>What the ship was refitted against after the last meeting: "lance", "guns", "craft", "other" or empty.</summary>
        public string Adaptation = "";
        public List<string> Scars = new List<string>();
        public NemesisOutcome LastOutcome;
        /// <summary>The ship of yours that hurt the commander most when you last met: its index in <c>RunState.Ships</c> (-1: none yet), and its name.</summary>
        public int QuarrySlot = -1;
        public string QuarryName = "";

        public bool Hunting => Alive && !FellBack && !string.IsNullOrEmpty(Id);
    }

    /// <summary>What a shipyard has on offer this visit.</summary>
    [Serializable]
    public sealed class ShopState
    {
        public bool Active;
        public List<DeckCard> Cards = new List<DeckCard>();
        public List<int> CardPrices = new List<int>();
        /// <summary>Module ids offered as a refit, at most one per slot.</summary>
        public List<string> Modules = new List<string>();
        /// <summary>On a field run the yard sells what a won battle offers: new abilities, orders and upgrades, each at its price.</summary>
        public List<RewardPick> Picks = new List<RewardPick>();
        public List<int> PickPrices = new List<int>();
        public int Purchases;
        /// <summary>False beacons have been seeded from this yard (once per visit).</summary>
        public bool Sabotaged;
    }

    /// <summary>
    /// Everything about a run that is saved at each map node: seed and RNG position, fleet, deck, map,
    /// race positions and whatever is pending (a reward to take, an event to answer, a shipyard visit).
    /// Plain serializable data; the rules that change it are in <see cref="RunRules"/>.
    /// </summary>
    [Serializable]
    public sealed class RunState
    {
        public int Version = 1;
        /// <summary>Faction id: which content the run is played with.</summary>
        public string Faction = "ascendancy";
        /// <summary>Which sector the fleet is in, from 1.</summary>
        public int Sector = 1;
        /// <summary>Events already placed on an earlier sector's map, so the next sector draws the others first.</summary>
        public List<string> SeenEvents = new List<string>();
        /// <summary>Relics on offer between sectors (take one).</summary>
        public List<string> SectorRelics = new List<string>();
        /// <summary>Beside each relic on offer between sectors, the weapon it brings to the hold (a temptation's), or "".</summary>
        public List<string> SectorRelicArms = new List<string>();
        public long Seed;
        /// <summary>How many of <see cref="Relics"/> have been seen to take their place on the map's shelf. -1: a run saved before this was counted.</summary>
        public int RelicsShown = -1;
        /// <summary>The Spare Keel relic has brought a lost ship back: it does so once a run.</summary>
        public bool SpareKeelUsed;
        /// <summary>The last gate fight won (an encounter id), for the ending.</summary>
        public string LastGate = "";
        public long RngState;
        public long RngIncrement;

        public RunPhase Phase;
        public RunResult Result;

        public int Scrap;
        public int Ordinals;
        public int MaxOrdinals;
        /// <summary>Darts aboard the flagship. Losses carry over; shipyards sell replacements.</summary>
        public int Darts;
        public int MaxDarts;

        public List<ShipState> Ships = new List<ShipState>();
        /// <summary>The flagship's fitted module ids, one per slot in slot order.</summary>
        public List<string> Modules = new List<string>();
        public List<DeckCard> Deck = new List<DeckCard>();

        public List<MapNode> Nodes = new List<MapNode>();
        public int CurrentNode = -1;
        public int BossLayer;

        /// <summary>Race positions in tenths of a node. The player's is 10 per node travelled.</summary>
        public int PlayerProgress;
        public int ConcordProgress;
        public int ChorusProgress;
        /// <summary>Set by events: the sector boss brings an extra escort.</summary>
        public bool VennEnraged;

        /// <summary>Council approval (factions that vote): earned by winning, spent on motions.</summary>
        public int Approval;
        public List<OfficerState> Officers = new List<OfficerState>();
        public EdictState Edict = new EdictState();
        /// <summary>Edicts read out at the start of a sector; one has to be taken before the first jump.</summary>
        public List<string> EdictChoices = new List<string>();
        public NemesisState Nemesis = new NemesisState();
        /// <summary>Relic ids held. Their effects are numbers in the relic definitions.</summary>
        public List<string> Relics = new List<string>();
        /// <summary>Weapon upgrades taken as rewards on a field run before the hold (each now lives on its item).</summary>
        public List<AbilityUpgrade> Upgrades = new List<AbilityUpgrade>();
        /// <summary>Field runs: every weapon and system the fleet owns, fitted or loose (<see cref="Fleet"/>).</summary>
        public List<ItemState> Hold = new List<ItemState>();
        public int NextItem;
        /// <summary>The reply given to the commander's hail, applied to the pending battle.</summary>
        public string PendingHail = "";
        /// <summary>What the last jump cost or ran into (mines, a rough lane), for the map to show once.</summary>
        public string TravelNote = "";
        /// <summary>Hazard of the pending battle (the node's own fight only).</summary>
        public string PendingHazard = "";
        /// <summary>The opening briefing has been read.</summary>
        public bool BriefingSeen;
        // Authored lines completed in this run. A fresh run, even of the same seed, starts empty.
        public List<string> Greetings = new List<string>();
        /// <summary>Story beats that fire once: the rival's fleet and the third fleet overtaking you.</summary>
        public bool RivalPassed, ThirdPassed;
        /// <summary>Smuggler's Lane: the sector in which its one free jump was last taken (0: never).</summary>
        public int SmugglerSector;

        public RewardOffer Reward = new RewardOffer();
        public ShopState Shop = new ShopState();
        public string EventId = "";
        public string EventResult = "";
        /// <summary>Encounter to fight when <see cref="Phase"/> is Battle.</summary>
        public string PendingEncounter = "";
        /// <summary>Scrap multiplier in percent for the pending battle (events can raise it).</summary>
        public int PendingRewardPercent = 100;
        public int BattleNumber;

        public int BattlesWon;
        /// <summary>Elite fights won: an unlock goal.</summary>
        public int ElitesWon;
        /// <summary>The starter capital the run began with (a hull id; empty: the faction's own flagship).</summary>
        public string Starter = "";
        /// <summary>Starting relic already issued, or empty for standard supplies.</summary>
        public string Accolade = "";
        /// <summary>Frozen on completion so reopening the report shows the same rank change.</summary>
        public int RenownGained, RenownAfter;
        /// <summary>The finished run has been counted on the profile (<see cref="Unlocks.Record"/>).</summary>
        public bool Recorded;
        /// <summary>Counting this run opened the Chorus as a fleet to command (<see cref="Unlocks.ChorusOpen"/>).</summary>
        public bool OpenedChorus;
        /// <summary>Hull ids opened on this run only, for the report after a reload.</summary>
        public List<string> OpenedHulls = new List<string>();
        /// <summary>Counting this run beat the faction's best score on the profile (<see cref="Profile.Best"/>).</summary>
        public bool NewBest;
        /// <summary>Where a lost run ended, including a withdrawal at a gate.</summary>
        public DefeatRecord LastDefeat = new DefeatRecord();
        public int TurnsFought;
        public int NodesVisited;
        public List<string> Journal = new List<string>();

        public ShipState Flagship => Ships.Count > 0 ? Ships[0] : null;
        public ShipState Escort => Ships.Count > 1 ? Ships[1] : null;
        public MapNode Node(int id) => id >= 0 && id < Nodes.Count ? Nodes[id] : null;
        public MapNode Current => Node(CurrentNode);

        public int JunkCount()
        {
            int n = 0;
            foreach (var c in Deck)
                if (c.Ship < 0) n++;
            return n;
        }
    }
}
