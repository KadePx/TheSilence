using System;
using System.Collections.Generic;
using Silence.Core.Hex;

namespace Silence.Core.Run
{
    /// <summary>One enemy placed on the board at the start of an encounter.</summary>
    public sealed class EncounterUnit
    {
        public string Unit;
        public int Col, Row;
        public HexDirection Facing = HexDirection.W;
        public int Speed;
    }

    /// <summary>A fight: who is there, the terrain, and what it pays.</summary>
    public sealed class EncounterDef
    {
        public string Id;
        public string Name;
        /// <summary>0 opening, 1 standard, 2 elite, 3 boss, 4 only from events.</summary>
        public int Tier;
        /// <summary>For a gate fight: the sector whose gate it is (0 or 1 = the first).</summary>
        public int Sector;
        public string Intro = "";
        /// <summary>What the enemy's lead captain says as the fight opens, and who says it; empty: no hail. "{flagship}" is your flagship's name.</summary>
        public string Taunt = "", Speaker = "";
        /// <summary>One line of what was found afterwards, shown with the salvage.</summary>
        public string Aftermath = "";
        public List<EncounterUnit> Units = new List<EncounterUnit>();
        /// <summary>Fixed terrain as (col, row, asteroid?) triples.</summary>
        public List<(int col, int row, bool asteroid)> Terrain = new List<(int, int, bool)>();
        /// <summary>Extra asteroids and debris scattered in the middle columns from the battle seed.</summary>
        public int ScatterAsteroids, ScatterDebris;
        public int Scrap;
        public int TurnLimit;
        /// <summary>How the enemy comes on (<see cref="FieldBattle.Setups"/>): "line" (the default), "pincer", "flank" or "crossing".</summary>
        public string Setup = "line";
        /// <summary>Units added when the Concord fleet reached the gate first or Venn is enraged.</summary>
        public List<EncounterUnit> Reinforcements = new List<EncounterUnit>();
        /// <summary>A boss of its own (<see cref="Open.Bosses"/>) that joins the units on the field; empty for none. The units are its escorts.</summary>
        public string Boss = "";
        /// <summary>For a boss: who holds this gate, in place of the sector's own gate-holder.</summary>
        public string BossName = "", BossShip = "", BossPortrait = "", BossHail = "";
        /// <summary>A relic taken from it when it is beaten; empty for none.</summary>
        public string Trophy = "";
        /// <summary>For a boss that holds the last gate: how the run ends, in place of the sector's own endings.</summary>
        public string WinAhead = "", WinBehind = "";
        /// <summary>A gate fight that leads straight into another (the Last Door into the Silence): that fight's id.</summary>
        public string Then = "";
    }

    public enum OutcomeKind
    {
        Scrap, Ordinals, HullFlagship, HullAll, MaxHullFlagship, Darts,
        AddCard, AddJunk, RemoveJunk, RivalsAdvance, EnrageBoss, StartBattle,
        Approval, GainOfficer, HealOfficers, GainRelic,
        /// <summary>A ship joins the fleet: the hull in Id (empty: one the yards sell in this sector), at Amount percent of its hull (0: whole).</summary>
        GainShip,
    }

    public sealed class EventOutcome
    {
        public OutcomeKind Kind;
        public int Amount;
        /// <summary>Card, junk or encounter id.</summary>
        public string Id = "";
        /// <summary>Ship a gained card belongs to: 0 flagship, 1 escort.</summary>
        public int Ship;
    }

    public sealed class EventChoice
    {
        public string Label = "";
        /// <summary>Short tag shown beside the label ("Expend 4 Ordinals", "Risk").</summary>
        public string Tag = "";
        public string Result = "";
        public List<EventOutcome> Outcomes = new List<EventOutcome>();
    }

    public sealed class EventDef
    {
        public string Id;
        public string Title;
        public string Art = "";
        public string Body = "";
        /// <summary>Who speaks first when you arrive, their portrait (none: a voice on the comms) and the line. Empty: none.</summary>
        public string Speaker = "", Portrait = "", Greeting = "";
        public List<EventChoice> Choices = new List<EventChoice>();
    }

    /// <summary>A flagship module: the cards it adds to the deck and what it changes on the hull.</summary>
    public sealed class ModuleDef
    {
        public string Id;
        public string Slot;
        public string Name;
        public string Text = "";
        public List<string> Cards = new List<string>();
        public int Hull, HeatCap, MaxSpeed, Shields, ArmorFore;
        /// <summary>Its cards only do what they say on the open field, so only a field run's shipyard sells it.</summary>
        public bool FieldOnly;
    }

    /// <summary>A hull a ship of the fleet can be: its unit (stats and art), its hardpoints, and the manoeuvres it comes with.</summary>
    public sealed class HullDef
    {
        public string Id = "";
        public string Name = "";
        /// <summary>What a ship of this hull is called in the fleet (short, for the panels); the hull's name if empty.</summary>
        public string ShipName = "";
        public string Unit = "";
        /// <summary>Its own field art (an iso sprite key), where it looks different from its unit; empty: the unit's.</summary>
        public string Art = "";
        /// <summary>Escort, Frigate, Destroyer, Cruiser, Battleship or Carrier.</summary>
        public string Class = "";
        /// <summary>A role inside the class, with a trait of its own: "monitor", "interdictor", "tug", "brander" or "siege"; empty for none.</summary>
        public string Role = "";
        public string Text = "";
        /// <summary>"S", "M", "L" or "X" (a system), in the order the fleet screen shows them.</summary>
        public List<string> Hardpoints = new List<string>();
        /// <summary>Its own manoeuvre cards (every hull can also burn, brace and guard).</summary>
        public List<string> Maneuvers = new List<string>();
        /// <summary>Can begin a run.</summary>
        public bool Starter;
        /// <summary>What unlocks it, in words; empty when it is open from the start.</summary>
        public string Unlock = "";
        /// <summary>The goal that unlocks it (<see cref="Unlocks.Met"/>); empty: open from the first run.</summary>
        public string Goal = "";
        /// <summary>As a starter, it begins the run alone, with no escort.</summary>
        public bool Alone;
        /// <summary>Its speed on the field in spans, where it differs from its unit's (0: the unit's).</summary>
        public int Speed;
        /// <summary>What it comes with: one card per hardpoint, in order (empty: nothing there).</summary>
        public List<string> Fit = new List<string>();
        /// <summary>Shipyards sell it (at <see cref="Price"/> scrap, from <see cref="MinSector"/> on).</summary>
        public bool Sale;
        public int Price;
        /// <summary>A beaten elite or gate fleet can leave one behind to take as a prize.</summary>
        public bool Prize;
        public int MinSector = 1;
    }

    public sealed class RewardCard
    {
        public string Card;
        public int Ship;
        /// <summary>Only offered while the flagship has this module fitted. Empty: always.</summary>
        public string RequiresModule = "";
        public int Weight = 10;
        public int Price = 45;
    }

    /// <summary>Hazards a battle can be fought in. What each does is code in <see cref="RunRules.BuildBattle"/>.</summary>
    public static class Hazards
    {
        public static readonly string[] All = { "ion_storm", "asteroid_field", "nebula" };

        public static string Name(string id)
        {
            switch (id)
            {
                case "ion_storm": return "Ion storm";
                case "asteroid_field": return "Dense field";
                case "nebula": return "Nebula";
                default: return "";
            }
        }

        public static string Text(string id)
        {
            switch (id)
            {
                case "ion_storm": return "Nobody's shields regenerate. What you strip stays stripped, and so does what they strip from you.";
                case "asteroid_field": return "Twice the rock. Drift carefully and use it to break their lines of fire.";
                case "nebula": return "Every weapon on both sides reaches 1 hex less.";
                default: return "";
            }
        }
    }

    /// <summary>A passive rule change carried for the rest of the run. All effects are plain numbers.</summary>
    public sealed class RelicDef
    {
        public string Id;
        public string Name;
        public string Text = "";
        /// <summary>Optional starting choice for this faction. Zero keeps it in the normal relic pool only.</summary>
        public int AccoladeRank;
        public string AccoladeHint = "";
        /// <summary>Taken from a named commander; never in the elite pool.</summary>
        public bool Trophy;
        /// <summary>Silence-touched: strong, with a cost. Never in the ordinary pool: offered at a gate past the first, and at Relic Sites.</summary>
        public bool Cursed;
        public int FirstTurnCommand, MaxDarts, FlagshipHull, HeatCap, Shields;
        /// <summary>Tenths of a node per jump added to both rivals' pace (negative slows them).</summary>
        public int RivalRate;
        /// <summary>Percent added to battle scrap.</summary>
        public int ScrapPercent;
        public int OrdinalsPerVictory, FieldRepair;
        /// <summary>Percent added to the free patch after every won field fight.</summary>
        public int PatchPercent;
        /// <summary>Scrap off each point of hull a yard repairs (never below 1 a point).</summary>
        public int YardRepairDiscount;
        /// <summary>Field: each ship of yours mends this much hull at the start of each of your turns after the first.</summary>
        public int MendPerTurn;
        /// <summary>Field: a ship of yours below half its hull has this much more armor on every side.</summary>
        public int LowHullArmor;
        public bool FreeJumps;
        /// <summary>Mined lanes cost this fleet nothing.</summary>
        public bool MineProof;
        /// <summary>Sprite name of its icon.</summary>
        public string Icon = "";
        /// <summary>Works only in battles on the open field, so only a field run is offered it. The numbers below are <see cref="Open.OpenPerks"/>.</summary>
        public bool FieldOnly;
        public int PlasmaStacks, IonStacks, BurningBonus, IonisedBonus, Focus, PointBlank, SteadyReach, Evading, StatusWard, IonMarks, BurnSpread;
        public bool LanceNoLong;
        /// <summary>A relic whose effect is a rule of its own: the key the rules look for (<see cref="Open.OpenPerks.Has"/>, <see cref="RunRules.HasPerk"/>); empty for none.</summary>
        public string Perk = "";
        /// <summary>
        /// What the fleet has to fly for it to do anything, any one of a comma-separated list: a weapon family or kind
        /// ("rail", "arc", "graviton", "thermal", "missile", "mine", "lance", "plasma", "ion", "acid", "kinetic", "craft") or a
        /// hull role ("brander", "tug"). Empty: it always does something (<see cref="RunRules.Serves"/>).
        /// </summary>
        public string Needs = "";

        /// <summary>The relic as a battle knows it, with the keys of everything it can be seen doing there (<see cref="Open.OpenActivation.Key"/>).</summary>
        public Open.OpenKeepsake Keepsake()
        {
            var k = new Open.OpenKeepsake { Id = Id, Name = Name, Icon = Icon, Text = Text, HeatCap = HeatCap, Shields = Shields };
            void Key(bool has, string key) { if (has) k.Keys.Add(key); }
            Key(Perk != "", Perk);
            Key(FirstTurnCommand > 0, Open.ActKey.FirstCommand);
            Key(HeatCap > 0, Open.ActKey.HeatCap);
            Key(Shields > 0, Open.ActKey.Shields);
            Key(MendPerTurn > 0, Open.ActKey.Mend);
            Key(LowHullArmor > 0, Open.ActKey.LowHullArmor);
            Key(PlasmaStacks > 0, Open.ActKey.PlasmaStacks);
            Key(IonStacks > 0, Open.ActKey.IonStacks);
            Key(BurningBonus > 0, Open.ActKey.BurningBonus);
            Key(IonisedBonus > 0, Open.ActKey.IonisedBonus);
            Key(Focus > 0, Open.ActKey.Focus);
            Key(PointBlank > 0, Open.ActKey.PointBlank);
            Key(LanceNoLong, Open.ActKey.LanceNoLong);
            Key(SteadyReach > 0, Open.ActKey.SteadyReach);
            Key(Evading > 0, Open.ActKey.Evading);
            Key(StatusWard > 0, Open.ActKey.StatusWard);
            Key(IonMarks > 0, Open.ActKey.IonMarks);
            Key(BurnSpread > 0, Open.ActKey.BurnSpread);
            return k;
        }
    }

    /// <summary>One way to answer a commander's hail. The effect is code, keyed by <see cref="Id"/>.</summary>
    public sealed class HailReply
    {
        public string Id;
        /// <summary>What it does, by code key: "edict" (enrage them), "fire" (first strike), "board" (silence the escorts) or "silence".</summary>
        public string Effect = "silence";
        public string Label = "";
        public string Tag = "";
        /// <summary>Crew expended to give this reply, or Council approval spent.</summary>
        public int Ordinals, Approval;
        /// <summary>Only on offer once you and the commander have met before.</summary>
        public bool RequiresHistory;
    }

    /// <summary>A named rival commander: ship, escorts by rank, and what they say.</summary>
    public sealed class NemesisDef
    {
        public string Id;
        public string Name;
        public string Title = "";
        /// <summary>Unit id of the commander's own ship.</summary>
        public string Ship;
        public string Portrait = "";
        public string Trait = "";
        public string Tactic = "";
        /// <summary>Escorts at rank 1, 2 and 3.</summary>
        public List<EncounterUnit>[] Escorts = { new List<EncounterUnit>(), new List<EncounterUnit>(), new List<EncounterUnit>() };
        /// <summary>Hail lines: first meeting, after escaping you, after a stand-off, and at rank 3.</summary>
        public string HailFirst = "", HailEscaped = "", HailStandoff = "", HailFinal = "";
        /// <summary>Said after the hail while the commander hunts a ship of yours ({quarry} is its name).</summary>
        public string HailQuarry = "";
        /// <summary>What they say back to each kind of reply ("edict", "fire", "board", "silence"), as the fight opens.</summary>
        public Dictionary<string, string> Retorts = new Dictionary<string, string>();
        /// <summary>What is said over the wreck.</summary>
        public string Epitaph = "";
        /// <summary>Said in the fight: once when the commander first falls below half its hull, and as it dies.</summary>
        public string BarkHurt = "", BarkDeath = "";
        /// <summary>Relic id taken from the wreck.</summary>
        public string Trophy = "";
        public int Scrap;
    }

    /// <summary>Numbers for the run loop. Everything here is a first guess, tuned by the balance sims.</summary>
    public sealed class RunConfig
    {
        public int StartScrap = 30, StartOrdinals = 24, MaxOrdinals = 24, StartDarts = 6, MaxDarts = 6;
        public int FlagshipBaseHeatCap = 8;
        public int Layers = 8;
        public int RemoveCardCost = 30, MinDeckSize = 8;
        public int RepairCostPerHull = 2, RemoveJunkCost = 20, ModuleCost = 50, RebuildEscortCost = 55, UpgradeCost = 40;
        public int DartCost = 5, OrdinalCost = 3, OrdinalsPerPurchase = 4;
        public int RewardCards = 3;
        /// <summary>How many living ships the fleet may have, sector by sector (the last holds after).</summary>
        public List<int> FleetCaps = new List<int> { 3, 5, 6 };
        /// <summary>A prize joins with this much of its hull, in percent.</summary>
        public int PrizeHullPercent = 50;
        /// <summary>The Chorus: the flagship's synapse reaches this many spans (0: no synapse).</summary>
        public int SynapseReach;
        /// <summary>The Chorus: every living ship regrows this much hull after a won fight.</summary>
        public int RegrowAfterFight;
        public int OrdinalsPerVictory = 2;
        /// <summary>Hull each ship regains when the player takes field repairs instead of a reward card.</summary>
        public int FieldRepair = 5;
        /// <summary>
        /// Battles open with the fleets already closing: the player's ships start in this column and every
        /// enemy starts this many columns nearer than its encounter lists, so turn 1 has shots to take.
        /// </summary>
        public int PlayerStartCol = 2, EnemyAdvance = 2;
        /// <summary>Race: tenths of a node each rival advances per node you travel, plus 0..spread.</summary>
        public int ConcordRate = 9, ChorusRate = 8, RivalSpread = 3;
        public int ConcordStart = 6, ChorusStart = 2;
        public int WithdrawalDelay = 10, LongBattleTurns = 10, LongBattleDelay = 4, ShipyardDelayPerPurchase = 2;
        public int FlagshipRebuildOrdinals = 8, FlagshipRebuildMaxHullLoss = 4;
        /// <summary>Jump lanes per sector, and the hull each ship pays to take one.</summary>
        public int JumpLanes = 2, JumpHullCost = 4;
        /// <summary>When the Concord leads by this much (tenths of a node), ordinary lanes are mined: each ship loses MineDamage hull per jump.</summary>
        public int MineLead = 10, MineDamage = 2;
        /// <summary>Killing the commander sets the Concord back this far; slipping past them costs NemesisDodgeDelay.</summary>
        public int NemesisSlow = 15, NemesisDodgeDelay = 3;
        /// <summary>A commander below rank 3 breaks off at this percent of hull; each rank adds NemesisRankHull.</summary>
        public int NemesisFleePercent = 40, NemesisRankHull = 6;
        public int HailEdictDamage = 2, HailEdictScrapPercent = 150, HailBoardTurns = 2;
        /// <summary>A taunted commander does not break off, and their fleet hits this much harder.</summary>
        public int HailTauntDamage = 1;
        /// <summary>Shipyard service: false beacons set both rivals back.</summary>
        public int SabotageCost = 25, SabotageAmount = 8;
        /// <summary>Percent chance that a fight from the third layer on is in a hazard, and what its salvage is multiplied by.</summary>
        public int HazardChance = 25, HazardScrapPercent = 130;
        /// <summary>Field runs: the odds a battle node's spoil is Arms, Upgrade or Salvage (in that order), the extra scrap
        /// in percent a Salvage fight pays, and what turning a reward down pays: SkipScrap plus SkipScrapPerSector a sector.</summary>
        public List<int> SpoilWeights = new List<int> { 40, 40, 20 };
        public int SpoilSalvagePercent = 60, SkipScrap = 8, SkipScrapPerSector = 4;
        /// <summary>How many of the written events one sector draws on (0 = all of them).</summary>
        public int EventsPerSector = 5;
        /// <summary>How many sectors a run crosses. Past the first, enemy capital ships have SectorHullPercent more hull
        /// per sector and every enemy attack outside a gate fight deals SectorDamage more.</summary>
        public int Sectors = 1, SectorHullPercent = 25, SectorDamage = 1;
        /// <summary>From the third sector on, fights borrowed from the second are this much tougher for each sector past it.</summary>
        public int DeepHullPercent, DeepDamage;
        /// <summary>A boss met in the third sector or later has this much more hull and damage (percent) for each sector past the second.</summary>
        public int DeepBossHullPercent, DeepBossDamagePercent;
        /// <summary>Runs on the open field (<see cref="FieldBattle"/>): enemy gun damage and hull, in percent of what the
        /// hex unit converts to.</summary>
        public int FieldEnemyDamagePercent = 100, FieldEnemyHullPercent = 100;
        /// <summary>On the field each enemy fires every gun that bears: what its guns but the hardest hitter deal, as a percent.</summary>
        public int FieldSecondaryGunPercent = 100;
        /// <summary>On the field, a fight whose lead carries a signature charge (an elite, a gate without a boss, a nemesis):
        /// every enemy gun but the charge deals this percent. The charge is dodged more often than not, so these fights
        /// lean on their guns.</summary>
        public int FieldEliteDamagePercent = 100;
        /// <summary>The same two for a fleet of Chorus ships, which is not this faction's usual enemy (0: as the others).</summary>
        public int ChorusEnemyDamagePercent, ChorusEnemyHullPercent;
        /// <summary>Field runs: the chance in percent that an ordinary enemy capital is its rare variant, and the scrap
        /// each one destroyed in a won battle pays (<see cref="FleetLog"/>).</summary>
        public int FieldRarePercent = 5, RareBounty = 30;
        /// <summary>Field runs: percent of its missing hull each surviving ship mends for free after a won fight (rounded down, at least 1).</summary>
        public int FieldPatchPercent;
        /// <summary>Veterancy: won fights survived to reach rank II and III, and what each rank past I adds (max hull, weapon damage).</summary>
        public List<int> RankFights = new List<int> { 4, 8 };
        public int RankHull = 2, RankDamage = 1;
        /// <summary>Percent of missing hull every ship gets back in the gate yards between sectors.</summary>
        public int SectorRepairPercent = 60;
        /// <summary>Failing an Edict: Ordinals taken for the audit, and an Inquisitor comes aboard (a junk card).</summary>
        public int EdictPenaltyOrdinals = 4;
        /// <summary>Shipyard service: the sickbay returns one wounded officer to duty.</summary>
        public int HealOfficerCost = 15;
        public List<string> StarterModules = new List<string>();
        public List<DeckCard> StarterCards = new List<DeckCard>();
        public List<string> Slots = new List<string>();
    }

    /// <summary>A named officer aboard the flagship: a passive bonus while fit, nothing while wounded.</summary>
    public sealed class OfficerDef
    {
        public string Id;
        public string Name;
        public string Role = "";
        public string Text = "";
        /// <summary>Added to every repair card; to the flagship's weapon cards; to each craft attack.</summary>
        public int RepairBonus, WeaponBonus, CraftBonus;
        public int FirstTurnDraw, CrewPerVictory, ShieldBonus;
    }

    /// <summary>Something the Council can be asked to vote through, paid for in approval.</summary>
    public sealed class MotionDef
    {
        public string Id;
        public string Name;
        public string Text = "";
        public int Cost = 1;
        /// <summary>Hull to every ship, scrap, craft restocked, crew taken on, tenths of a node the rivals lose.</summary>
        public int Hull, Scrap, Craft, Crew, RivalsBack;
        /// <summary>Commission a new officer from those not aboard.</summary>
        public bool Officer;
        public bool HealOfficers;
    }

    /// <summary>
    /// An order from the Prime for one sector. It is always obeyed or failed, never declined: two are read out and
    /// the fleet takes one. It is judged on arriving at the gate.
    /// </summary>
    public sealed class EdictDef
    {
        public string Id;
        public string Name;
        /// <summary>The order as the Prime words it, and what it means in play.</summary>
        public string Decree = "", Text = "";
        /// <summary>"expend" (Ordinals spent in battle), "no_standoff", "kill_commander", "arrive_first",
        /// "austerity" (at most Amount yard services), "win_elite", "keep_escort".</summary>
        public string Kind = "";
        public int Amount;
        /// <summary>On success: scrap, more room in the vats (and they are filled), flagship hull, a relic.</summary>
        public int RewardScrap, RewardMaxOrdinals, RewardHull;
        public bool RewardRelic;
    }

    /// <summary>A sector after the first: its name, its look, who holds its gate and what is said on arriving.</summary>
    public sealed class SectorDef
    {
        public string Name = "", MapArt = "", BattleArt = "";
        public string BossName = "", BossShip = "", BossPortrait = "", BossHail = "", BossHailEnraged = "";
        /// <summary>Shown when the gate before it falls: what was found on the other side.</summary>
        public string Arrival = "";
        /// <summary>Endings for a run that finishes at this sector's gate. Empty: the faction's own.</summary>
        public string WinAhead = "", WinBehind = "", Outpaced = "";
    }

    /// <summary>Who the player is: names, voice and the lines the map and the end screens use. All from data.</summary>
    public sealed class FactionDef
    {
        public string Id = "ascendancy";
        public string Name = "The Ascendancy";
        public string Blurb = "";
        /// <summary>Unit ids of the two starting ships, the craft the hangar launches and the craft enemy carriers launch.</summary>
        public string FlagshipUnit = "flagship", EscortUnit = "escort", CraftUnit = "dart", EnemyCraftUnit = "gunship";
        /// <summary>What the crew pool and the hangar craft are called ("Ordinals", "darts").</summary>
        public string CrewName = "Ordinals", CraftName = "darts";
        /// <summary>What the currency and the dock are called ("scrap", "Shipyard"; the Chorus grows from biomass at a Spawning Ground).</summary>
        public string ScrapName = "scrap", YardName = "Shipyard";
        /// <summary>The dock screen's title, its leave button and the verb for buying crew ("Drydock", "Leave dock", "Decant").</summary>
        public string YardTitle = "Drydock", LeaveYard = "Leave dock", CrewVerb = "Decant";
        /// <summary>Who greets you as you dock, their portrait, and what they might say ("{flagship}" is your flagship's name). Empty: no greeting.</summary>
        public string YardKeeper = "", YardPortrait = "";
        /// <summary>The picture of the yard, and the words stamped over what was bought there and over a hull made whole.</summary>
        public string YardArt = "shipyard_bg", YardSold = "Sold", YardMended = "Repaired";
        public List<string> YardLines = new List<string>();
        /// <summary>The rival on the top race marker (its fleet guards the gate) and the other one.</summary>
        public string RivalName = "Concord", ThirdName = "Chorus";
        /// <summary>Unit ids of the rival's ships the Silence wears when the rival reached it first and too few of yours are lost (R13).</summary>
        public List<string> RivalEchoes = new List<string>();
        public string SectorName = "", OpeningJournal = "";
        /// <summary>The opening briefing, shown once before the first jump.</summary>
        public string Briefing = "";
        /// <summary>One line each for the first time the rival's fleet, and the third fleet, gets ahead of you.</summary>
        public string RivalPasses = "", ThirdPasses = "";
        public string BossName = "", BossShip = "", BossPortrait = "", BossHail = "", BossHailEnraged = "";
        public string WinAhead = "", WinBehind = "", WinThirdAhead = "", Outpaced = "", LostAhead = "", LostBehind = "";
        /// <summary>True for a faction that votes: approval is earned in battle and spent on Council motions.</summary>
        /// <summary>Sectors after the first, in order.</summary>
        public List<SectorDef> LaterSectors = new List<SectorDef>();

        /// <summary>Name, art and gate-holder of a sector (1-based). The first sector's are the faction's own fields.</summary>
        public SectorDef SectorInfo(int sector)
        {
            if (sector >= 2 && sector - 2 < LaterSectors.Count) return LaterSectors[sector - 2];
            return new SectorDef
            {
                Name = SectorName, MapArt = "starmap_bg_sector1", BattleArt = "battle_bg_ionreef", BossName = BossName, BossShip = BossShip,
                BossPortrait = BossPortrait, BossHail = BossHail, BossHailEnraged = BossHailEnraged,
            };
        }

        public bool HasCouncil;
        public int StartApproval, MaxApproval = 6;
        public List<string> StarterOfficers = new List<string>();
        public int MaxOfficers = 4;
    }

    /// <summary>All run content, loaded from data by the Data layer and handed to <see cref="RunRules"/>.</summary>
    public sealed class RunContent
    {
        public FactionDef Faction = new FactionDef();
        public RunConfig Config = new RunConfig();
        public List<EncounterDef> Encounters = new List<EncounterDef>();
        public List<EventDef> Events = new List<EventDef>();
        public List<ModuleDef> Modules = new List<ModuleDef>();
        public List<HullDef> Hulls = new List<HullDef>();
        public List<RewardCard> Rewards = new List<RewardCard>();
        public List<RelicDef> Relics = new List<RelicDef>();
        public List<NemesisDef> Nemeses = new List<NemesisDef>();
        public List<HailReply> HailReplies = new List<HailReply>();
        public List<OfficerDef> Officers = new List<OfficerDef>();
        public List<MotionDef> Motions = new List<MotionDef>();
        public List<EdictDef> Edicts = new List<EdictDef>();

        public EncounterDef Encounter(string id) => Encounters.Find(e => e.Id == id) ?? throw new ArgumentException($"unknown encounter '{id}'");
        public EventDef Event(string id) => Events.Find(e => e.Id == id) ?? throw new ArgumentException($"unknown event '{id}'");
        public EdictDef Edict(string id) => Edicts.Find(x => x.Id == id) ?? throw new ArgumentException($"unknown edict '{id}'");
        public OfficerDef Officer(string id) => Officers.Find(x => x.Id == id) ?? throw new ArgumentException($"unknown officer '{id}'");
        public RelicDef Relic(string id) => Relics.Find(x => x.Id == id) ?? throw new ArgumentException($"unknown relic '{id}'");
        public NemesisDef Nemesis(string id) => Nemeses.Find(x => x.Id == id) ?? throw new ArgumentException($"unknown nemesis '{id}'");
        public ModuleDef Module(string id) => Modules.Find(m => m.Id == id) ?? throw new ArgumentException($"unknown module '{id}'");
    }
}
