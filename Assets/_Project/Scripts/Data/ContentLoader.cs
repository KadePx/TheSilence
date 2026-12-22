using System;
using System.Collections.Generic;
using Silence.Core.Hex;
using Silence.Core.Run;
using UnityEngine;

namespace Silence.Data
{
    /// <summary>
    /// Loads the run content (encounters, events, modules, reward pool, tuning numbers) from the JSON files
    /// in Data/Resources/Content and turns it into the plain definitions Core works with.
    /// Cards and unit templates are still code in Core (their effects and AI are code); everything a
    /// designer tunes between runs is in these files.
    /// </summary>
    public static class ContentLoader
    {
        public const string Ascendancy = "ascendancy", Concord = "concord", Chorus = "chorus";
        public static readonly string[] Factions = { Ascendancy, Concord, Chorus };

        static readonly Dictionary<string, RunContent> cached = new Dictionary<string, RunContent>();

        public static RunContent Load(bool reload = false) => Load(Ascendancy, reload);

        /// <summary>
        /// A faction's whole run: its fleet, cards on offer, the enemies on its route, events, commanders and relics.
        /// The Ascendancy's files have no prefix; every other faction's are prefixed with its id (concord_run.json).
        /// </summary>
        public static RunContent Load(string faction, bool reload = false)
        {
            if (string.IsNullOrEmpty(faction)) faction = Ascendancy;
            if (!reload && cached.TryGetValue(faction, out var have)) return have;
            string prefix = faction == Ascendancy ? "Content/" : $"Content/{faction}_";
            var content = new RunContent();
            ReadRun(Text(prefix + "run"), content);
            ReadEncounters(Text(prefix + "encounters"), content);
            ReadEvents(Text(prefix + "events"), content);
            ReadNemeses(Text(prefix + "nemeses"), content);
            cached[faction] = content;
            return content;
        }

        /// <summary>Forget the loaded content so the next <see cref="Load"/> reads the files again.</summary>
        public static void Invalidate() => cached.Clear();

        static string Text(string path)
        {
            var asset = Resources.Load<TextAsset>(path);
            if (asset == null) throw new InvalidOperationException($"missing content file Resources/{path}.json");
            return asset.text;
        }

        // ---------------------------------------------------------------- run.json

        [Serializable] class CardDto { public string card; public int ship; }

        [Serializable]
        class ConfigDto
        {
            public int startScrap, startOrdinals, maxOrdinals, startDarts, maxDarts, flagshipBaseHeatCap, layers;
            public int removeCardCost, minDeckSize;
            public int repairCostPerHull, removeJunkCost, moduleCost, rebuildEscortCost, upgradeCost, dartCost, ordinalCost, ordinalsPerPurchase;
            public int rewardCards, ordinalsPerVictory, fieldRepair, playerStartCol, enemyAdvance, concordRate, chorusRate, rivalSpread, concordStart, chorusStart;
            public int withdrawalDelay, longBattleTurns, longBattleDelay, shipyardDelayPerPurchase;
            public int flagshipRebuildOrdinals, flagshipRebuildMaxHullLoss;
            public int jumpLanes, jumpHullCost, mineLead, mineDamage, nemesisSlow, nemesisDodgeDelay, nemesisFleePercent, nemesisRankHull;
            public int hailEdictDamage, hailEdictScrapPercent, hailBoardTurns, sabotageCost, sabotageAmount, healOfficerCost, hazardChance, hazardScrapPercent, eventsPerSector, edictPenaltyOrdinals, sectors, sectorHullPercent, sectorDamage, deepHullPercent, deepDamage, deepBossHullPercent, deepBossDamagePercent, sectorRepairPercent, fieldEnemyDamagePercent, fieldEnemyHullPercent, chorusEnemyDamagePercent, chorusEnemyHullPercent, fieldRarePercent, rareBounty, fieldSecondaryGunPercent, fieldEliteDamagePercent;
            public string[] slots;
            public string[] starterModules;
            public int[] fleetCaps;
            public int prizeHullPercent, synapseReach, regrowAfterFight;
            public int fieldPatchPercent, rankHull, rankDamage;
            public int[] spoilWeights;
            public int spoilSalvagePercent, skipScrap, skipScrapPerSector;
            public int[] rankFights;
            public CardDto[] starterCards;
        }

        [Serializable]
        class ModuleDto
        {
            public string id, slot, name, text;
            public string[] cards;
            public int hull, heatCap, maxSpeed, shields, armorFore;
            public bool fieldOnly;
        }

        [Serializable] class OfficerDto { public string id, name, role, text; public int repairBonus, weaponBonus, craftBonus, firstTurnDraw, crewPerVictory, shieldBonus; }
        [Serializable] class MotionDto { public string id, name, text; public int cost, hull, scrap, craft, rivalsBack, crew; public bool officer, healOfficers; }

        [Serializable]
        class HullDto
        {
            public string id, name, shipName, unit, @class, text, unlock, goal, art, role;
            public string[] hardpoints, maneuvers, fit;
            public bool starter, sale, prize, alone;
            public int price, minSector, speed;
        }

        [Serializable] class RewardDto { public string card; public int ship; public string requiresModule; public int weight; public int price; }

        [Serializable]
        class FactionDto
        {
            public string yardKeeper, yardPortrait, yardArt, yardSold, yardMended; public string[] yardLines;
            public string id, name, blurb, flagshipUnit, escortUnit, craftUnit, enemyCraftUnit, crewName, craftName, rivalName, thirdName, scrapName, yardName, yardTitle, leaveYard, crewVerb;
            public string briefing, rivalPasses, thirdPasses;
            public string sectorName, openingJournal, bossName, bossShip, bossPortrait, bossHail, bossHailEnraged;
            public string winAhead, winBehind, winThirdAhead, outpaced, lostAhead, lostBehind;
            public bool hasCouncil;
            public int startApproval, maxApproval, maxOfficers;
            public string[] starterOfficers, rivalEchoes;
            public SectorDto[] laterSectors;
        }

        [Serializable] class SectorDto { public string name, mapArt, battleArt, bossName, bossShip, bossPortrait, bossHail, bossHailEnraged, arrival, winAhead, winBehind, outpaced; }

        [Serializable]
        class EdictDto
        {
            public string id, name, decree, text, kind;
            public int amount, rewardScrap, rewardMaxOrdinals, rewardHull;
            public bool rewardRelic;
        }

        [Serializable] class RunDto { public EdictDto[] edicts; public FactionDto faction; public ConfigDto config; public ModuleDto[] modules; public HullDto[] hulls; public RewardDto[] rewards; public OfficerDto[] officers; public MotionDto[] motions; }

        static void ReadRun(string json, RunContent content)
        {
            var dto = JsonUtility.FromJson<RunDto>(json);
            var f = dto.faction;
            content.Faction = new FactionDef
            {
                YardKeeper = f.yardKeeper ?? "", YardPortrait = f.yardPortrait ?? "", YardLines = new List<string>(f.yardLines ?? new string[0]),
                YardArt = string.IsNullOrEmpty(f.yardArt) ? "shipyard_bg" : f.yardArt, YardSold = string.IsNullOrEmpty(f.yardSold) ? "Sold" : f.yardSold,
                YardMended = string.IsNullOrEmpty(f.yardMended) ? "Repaired" : f.yardMended,
                Id = f.id, Name = f.name, Blurb = f.blurb ?? "", FlagshipUnit = f.flagshipUnit, EscortUnit = f.escortUnit, CraftUnit = f.craftUnit,
                EnemyCraftUnit = f.enemyCraftUnit, CrewName = f.crewName, CraftName = f.craftName, RivalName = f.rivalName, ThirdName = f.thirdName,
                ScrapName = string.IsNullOrEmpty(f.scrapName) ? "scrap" : f.scrapName, YardName = string.IsNullOrEmpty(f.yardName) ? "Shipyard" : f.yardName,
                YardTitle = string.IsNullOrEmpty(f.yardTitle) ? "Drydock" : f.yardTitle, LeaveYard = string.IsNullOrEmpty(f.leaveYard) ? "Leave dock" : f.leaveYard,
                CrewVerb = string.IsNullOrEmpty(f.crewVerb) ? "Decant" : f.crewVerb,
                SectorName = f.sectorName ?? "", OpeningJournal = f.openingJournal ?? "",
                Briefing = f.briefing ?? "", RivalPasses = f.rivalPasses ?? "", ThirdPasses = f.thirdPasses ?? "", BossName = f.bossName ?? "", BossShip = f.bossShip ?? "",
                BossPortrait = f.bossPortrait ?? "", BossHail = f.bossHail ?? "", BossHailEnraged = f.bossHailEnraged ?? "",
                WinAhead = f.winAhead ?? "", WinBehind = f.winBehind ?? "", WinThirdAhead = f.winThirdAhead ?? "", Outpaced = f.outpaced ?? "",
                LostAhead = f.lostAhead ?? "", LostBehind = f.lostBehind ?? "",
                HasCouncil = f.hasCouncil, StartApproval = f.startApproval, MaxApproval = f.maxApproval > 0 ? f.maxApproval : 6,
                MaxOfficers = f.maxOfficers > 0 ? f.maxOfficers : 4, StarterOfficers = new List<string>(f.starterOfficers ?? new string[0]),
                RivalEchoes = new List<string>(f.rivalEchoes ?? new string[0]),
            };
            foreach (var s in f.laterSectors ?? new SectorDto[0])
                content.Faction.LaterSectors.Add(new SectorDef
                {
                    Name = s.name ?? "", MapArt = s.mapArt ?? "", BattleArt = s.battleArt ?? "", BossName = s.bossName ?? "", BossShip = s.bossShip ?? "",
                    BossPortrait = s.bossPortrait ?? "", BossHail = s.bossHail ?? "", BossHailEnraged = s.bossHailEnraged ?? "", Arrival = s.arrival ?? "",
                    WinAhead = s.winAhead ?? "", WinBehind = s.winBehind ?? "", Outpaced = s.outpaced ?? "",
                });
            foreach (var o in dto.officers ?? new OfficerDto[0])
                content.Officers.Add(new OfficerDef
                {
                    Id = o.id, Name = o.name, Role = o.role ?? "", Text = o.text ?? "", RepairBonus = o.repairBonus, WeaponBonus = o.weaponBonus,
                    CraftBonus = o.craftBonus, FirstTurnDraw = o.firstTurnDraw, CrewPerVictory = o.crewPerVictory, ShieldBonus = o.shieldBonus,
                });
            foreach (var e in dto.edicts ?? new EdictDto[0])
                content.Edicts.Add(new EdictDef
                {
                    Id = e.id, Name = e.name, Decree = e.decree ?? "", Text = e.text ?? "", Kind = e.kind ?? "", Amount = e.amount,
                    RewardScrap = e.rewardScrap, RewardMaxOrdinals = e.rewardMaxOrdinals, RewardHull = e.rewardHull, RewardRelic = e.rewardRelic,
                });
            foreach (var m in dto.motions ?? new MotionDto[0])
                content.Motions.Add(new MotionDef
                {
                    Id = m.id, Name = m.name, Text = m.text ?? "", Cost = m.cost, Hull = m.hull, Scrap = m.scrap, Craft = m.craft, Officer = m.officer,
                    HealOfficers = m.healOfficers, RivalsBack = m.rivalsBack, Crew = m.crew,
                });
            var c = dto.config;
            content.Config = new RunConfig
            {
                StartScrap = c.startScrap, StartOrdinals = c.startOrdinals, MaxOrdinals = c.maxOrdinals, StartDarts = c.startDarts, MaxDarts = c.maxDarts,
                FlagshipBaseHeatCap = c.flagshipBaseHeatCap, Layers = c.layers,
                RemoveCardCost = c.removeCardCost > 0 ? c.removeCardCost : 30, MinDeckSize = c.minDeckSize > 0 ? c.minDeckSize : 8,
                RepairCostPerHull = c.repairCostPerHull, RemoveJunkCost = c.removeJunkCost, ModuleCost = c.moduleCost, RebuildEscortCost = c.rebuildEscortCost, UpgradeCost = c.upgradeCost > 0 ? c.upgradeCost : 40,
                DartCost = c.dartCost, OrdinalCost = c.ordinalCost, OrdinalsPerPurchase = c.ordinalsPerPurchase,
                RewardCards = c.rewardCards, OrdinalsPerVictory = c.ordinalsPerVictory, FieldRepair = c.fieldRepair, PlayerStartCol = c.playerStartCol, EnemyAdvance = c.enemyAdvance,
                ConcordRate = c.concordRate, ChorusRate = c.chorusRate, RivalSpread = c.rivalSpread, ConcordStart = c.concordStart, ChorusStart = c.chorusStart,
                WithdrawalDelay = c.withdrawalDelay, LongBattleTurns = c.longBattleTurns, LongBattleDelay = c.longBattleDelay,
                ShipyardDelayPerPurchase = c.shipyardDelayPerPurchase,
                FlagshipRebuildOrdinals = c.flagshipRebuildOrdinals, FlagshipRebuildMaxHullLoss = c.flagshipRebuildMaxHullLoss,
                JumpLanes = c.jumpLanes, JumpHullCost = c.jumpHullCost, MineLead = c.mineLead, MineDamage = c.mineDamage,
                NemesisSlow = c.nemesisSlow, NemesisDodgeDelay = c.nemesisDodgeDelay, NemesisFleePercent = c.nemesisFleePercent, NemesisRankHull = c.nemesisRankHull,
                HailEdictDamage = c.hailEdictDamage, HailEdictScrapPercent = c.hailEdictScrapPercent, HailBoardTurns = c.hailBoardTurns,
                SabotageCost = c.sabotageCost, SabotageAmount = c.sabotageAmount, HealOfficerCost = c.healOfficerCost > 0 ? c.healOfficerCost : 15,
                HazardChance = c.hazardChance, HazardScrapPercent = c.hazardScrapPercent > 0 ? c.hazardScrapPercent : 130, EventsPerSector = c.eventsPerSector, EdictPenaltyOrdinals = c.edictPenaltyOrdinals > 0 ? c.edictPenaltyOrdinals : 4,
                Sectors = Math.Max(1, c.sectors), SectorHullPercent = c.sectorHullPercent, SectorDamage = c.sectorDamage,
                DeepHullPercent = c.deepHullPercent, DeepDamage = c.deepDamage,
                DeepBossHullPercent = c.deepBossHullPercent, DeepBossDamagePercent = c.deepBossDamagePercent,
                FieldEnemyDamagePercent = c.fieldEnemyDamagePercent > 0 ? c.fieldEnemyDamagePercent : 100,
                FieldSecondaryGunPercent = c.fieldSecondaryGunPercent > 0 ? c.fieldSecondaryGunPercent : 100,
                FieldEliteDamagePercent = c.fieldEliteDamagePercent > 0 ? c.fieldEliteDamagePercent : 100,
                FieldEnemyHullPercent = c.fieldEnemyHullPercent > 0 ? c.fieldEnemyHullPercent : 100,
                ChorusEnemyDamagePercent = c.chorusEnemyDamagePercent,
                ChorusEnemyHullPercent = c.chorusEnemyHullPercent,
                FieldRarePercent = c.fieldRarePercent > 0 ? c.fieldRarePercent : 5,
                RareBounty = c.rareBounty > 0 ? c.rareBounty : 30,
                SectorRepairPercent = c.sectorRepairPercent > 0 ? c.sectorRepairPercent : 60,
                SpoilWeights = c.spoilWeights != null && c.spoilWeights.Length == 3 ? new List<int>(c.spoilWeights) : new List<int> { 40, 40, 20 },
                SpoilSalvagePercent = c.spoilSalvagePercent > 0 ? c.spoilSalvagePercent : 60,
                SkipScrap = c.skipScrap > 0 ? c.skipScrap : 8,
                SkipScrapPerSector = c.skipScrapPerSector > 0 ? c.skipScrapPerSector : 4,
                Slots = new List<string>(c.slots), StarterModules = new List<string>(c.starterModules),
                FleetCaps = c.fleetCaps != null && c.fleetCaps.Length > 0 ? new List<int>(c.fleetCaps) : new List<int> { 3, 5, 6 },
                PrizeHullPercent = c.prizeHullPercent > 0 ? c.prizeHullPercent : 50,
                SynapseReach = c.synapseReach, RegrowAfterFight = c.regrowAfterFight,
                FieldPatchPercent = c.fieldPatchPercent,
                RankFights = c.rankFights != null && c.rankFights.Length > 0 ? new List<int>(c.rankFights) : new List<int> { 4, 8 },
                RankHull = c.rankHull > 0 ? c.rankHull : 2, RankDamage = c.rankDamage > 0 ? c.rankDamage : 1,
            };
            foreach (var s in c.starterCards) content.Config.StarterCards.Add(new DeckCard(s.card, s.ship));
            foreach (var m in dto.modules)
                content.Modules.Add(new ModuleDef
                {
                    Id = m.id, Slot = m.slot, Name = m.name, Text = m.text, Cards = new List<string>(m.cards),
                    Hull = m.hull, HeatCap = m.heatCap, MaxSpeed = m.maxSpeed, Shields = m.shields, ArmorFore = m.armorFore, FieldOnly = m.fieldOnly,
                });
            if (dto.hulls != null)
                foreach (var h in dto.hulls)
                    content.Hulls.Add(new HullDef
                    {
                        Id = h.id, Name = h.name ?? h.id, ShipName = string.IsNullOrEmpty(h.shipName) ? (h.name ?? h.id) : h.shipName, Unit = h.unit ?? "", Art = h.art ?? "", Class = h.@class ?? "", Text = h.text ?? "", Unlock = h.unlock ?? "",
                        Hardpoints = new List<string>(h.hardpoints ?? new string[0]), Maneuvers = new List<string>(h.maneuvers ?? new string[0]), Starter = h.starter,
                        Goal = h.goal ?? "", Alone = h.alone, Speed = h.speed, Role = h.role ?? "",
                        Fit = new List<string>(h.fit ?? new string[0]), Sale = h.sale, Prize = h.prize, Price = h.price, MinSector = Math.Max(1, h.minSector),
                    });
            foreach (var r in dto.rewards)
                content.Rewards.Add(new RewardCard { Card = r.card, Ship = r.ship, RequiresModule = r.requiresModule ?? "", Weight = r.weight, Price = r.price });
        }

        // ---------------------------------------------------------------- encounters.json

        [Serializable] class UnitDto { public string unit; public int col, row, speed; public string facing; }
        [Serializable] class TerrainDto { public int col, row; public bool asteroid; }

        [Serializable]
        class EncounterDto
        {
            public string id, name, intro, aftermath, taunt, speaker;
            public string boss, bossName, bossShip, bossPortrait, bossHail, trophy, winAhead, winBehind, then, setup;
            public int sector;
            public int tier, scrap, turnLimit, scatterAsteroids, scatterDebris;
            public UnitDto[] units;
            public TerrainDto[] terrain;
            public UnitDto[] reinforcements;
        }

        [Serializable] class EncountersDto { public EncounterDto[] encounters; }

        static EncounterUnit Unit(UnitDto u) => new EncounterUnit
        {
            Unit = u.unit, Col = u.col, Row = u.row, Speed = u.speed,
            Facing = string.IsNullOrEmpty(u.facing) ? HexDirection.W : (HexDirection)Enum.Parse(typeof(HexDirection), u.facing),
        };

        static void ReadEncounters(string json, RunContent content)
        {
            foreach (var e in JsonUtility.FromJson<EncountersDto>(json).encounters)
            {
                var def = new EncounterDef
                {
                    Id = e.id, Name = e.name, Intro = e.intro ?? "", Taunt = e.taunt ?? "", Speaker = e.speaker ?? "", Aftermath = e.aftermath ?? "", Sector = e.sector, Tier = e.tier, Scrap = e.scrap, TurnLimit = e.turnLimit,
                    ScatterAsteroids = e.scatterAsteroids, ScatterDebris = e.scatterDebris,
                    Boss = e.boss ?? "", BossName = e.bossName ?? "", BossShip = e.bossShip ?? "", BossPortrait = e.bossPortrait ?? "", BossHail = e.bossHail ?? "",
                    Trophy = e.trophy ?? "", WinAhead = e.winAhead ?? "", WinBehind = e.winBehind ?? "", Then = e.then ?? "",
                    Setup = string.IsNullOrEmpty(e.setup) ? "line" : e.setup,
                };
                foreach (var u in e.units ?? new UnitDto[0]) def.Units.Add(Unit(u));
                foreach (var u in e.reinforcements ?? new UnitDto[0]) def.Reinforcements.Add(Unit(u));
                foreach (var t in e.terrain ?? new TerrainDto[0]) def.Terrain.Add((t.col, t.row, t.asteroid));
                content.Encounters.Add(def);
            }
        }

        // ---------------------------------------------------------------- nemeses.json

        [Serializable] class ReplyDto { public string id, label, tag, effect; public int ordinals, approval; public bool requiresHistory; }

        [Serializable]
        class NemesisDto
        {
            public string id, name, title, ship, portrait, trait, tactic, hailFirst, hailEscaped, hailStandoff, hailFinal, hailQuarry, trophy, epitaph, barkHurt, barkDeath, retortEdict, retortFire, retortBoard, retortSilence, retortTaunt;
            public int scrap;
            public UnitDto[] rank1, rank2, rank3;
        }

        [Serializable]
        class RelicDto
        {
            public string id, name, text, icon, perk, needs;
            public int accoladeRank;
            public string accoladeHint;
            public bool trophy, freeJumps, mineProof, cursed;
            public int firstTurnCommand, maxDarts, flagshipHull, heatCap, shields, rivalRate, scrapPercent, ordinalsPerVictory, fieldRepair;
            public int patchPercent, yardRepairDiscount, mendPerTurn, lowHullArmor;
            public bool fieldOnly, lanceNoLong;
            public int plasmaStacks, ionStacks, burningBonus, ionisedBonus, focus, pointBlank, steadyReach, evading, statusWard, ionMarks, burnSpread;
        }

        [Serializable] class NemesesDto { public ReplyDto[] hailReplies; public NemesisDto[] nemeses; public RelicDto[] relics; }

        static void ReadNemeses(string json, RunContent content)
        {
            var dto = JsonUtility.FromJson<NemesesDto>(json);
            foreach (var h in dto.hailReplies ?? new ReplyDto[0])
                content.HailReplies.Add(new HailReply { Id = h.id, Effect = string.IsNullOrEmpty(h.effect) ? h.id : h.effect, Label = h.label, Tag = h.tag ?? "", Ordinals = h.ordinals, Approval = h.approval, RequiresHistory = h.requiresHistory });
            foreach (var n in dto.nemeses ?? new NemesisDto[0])
            {
                var def = new NemesisDef
                {
                    Id = n.id, Name = n.name, Title = n.title ?? "", Ship = n.ship, Portrait = n.portrait ?? "", Trait = n.trait ?? "", Tactic = n.tactic ?? "",
                    HailFirst = n.hailFirst ?? "", HailEscaped = n.hailEscaped ?? "", HailStandoff = n.hailStandoff ?? "", HailFinal = n.hailFinal ?? "", HailQuarry = n.hailQuarry ?? "", Epitaph = n.epitaph ?? "", BarkHurt = n.barkHurt ?? "", BarkDeath = n.barkDeath ?? "",
                    Trophy = n.trophy ?? "", Scrap = n.scrap,
                };
                def.Retorts["edict"] = n.retortEdict ?? "";
                def.Retorts["fire"] = n.retortFire ?? "";
                def.Retorts["board"] = n.retortBoard ?? "";
                def.Retorts["silence"] = n.retortSilence ?? "";
                def.Retorts["taunt"] = n.retortTaunt ?? "";
                var ranks = new[] { n.rank1, n.rank2, n.rank3 };
                for (int i = 0; i < 3; i++)
                    foreach (var u in ranks[i] ?? new UnitDto[0]) def.Escorts[i].Add(Unit(u));
                content.Nemeses.Add(def);
            }
            foreach (var x in dto.relics ?? new RelicDto[0])
                content.Relics.Add(new RelicDef
                {
                    Id = x.id, Name = x.name, Text = x.text ?? "", Trophy = x.trophy, Cursed = x.cursed, FreeJumps = x.freeJumps, MineProof = x.mineProof,
                    AccoladeRank = x.accoladeRank, AccoladeHint = x.accoladeHint ?? "",
                    Icon = string.IsNullOrEmpty(x.icon) ? "relic_" + x.id : x.icon, Perk = x.perk ?? "", Needs = x.needs ?? "",
                    FirstTurnCommand = x.firstTurnCommand, MaxDarts = x.maxDarts, FlagshipHull = x.flagshipHull, HeatCap = x.heatCap, Shields = x.shields,
                    RivalRate = x.rivalRate, ScrapPercent = x.scrapPercent, OrdinalsPerVictory = x.ordinalsPerVictory, FieldRepair = x.fieldRepair,
                    PatchPercent = x.patchPercent, YardRepairDiscount = x.yardRepairDiscount, MendPerTurn = x.mendPerTurn, LowHullArmor = x.lowHullArmor,
                    FieldOnly = x.fieldOnly, LanceNoLong = x.lanceNoLong, PlasmaStacks = x.plasmaStacks, IonStacks = x.ionStacks,
                    BurningBonus = x.burningBonus, IonisedBonus = x.ionisedBonus, Focus = x.focus, PointBlank = x.pointBlank,
                    SteadyReach = x.steadyReach, Evading = x.evading, StatusWard = x.statusWard, IonMarks = x.ionMarks, BurnSpread = x.burnSpread,
                });
        }

        // ---------------------------------------------------------------- events.json

        [Serializable] class OutcomeDto { public string kind; public int amount; public string id; public int ship; }
        [Serializable] class ChoiceDto { public string label, tag, result; public OutcomeDto[] outcomes; }
        [Serializable] class EventDto { public string id, title, art, body, speaker, portrait, greeting; public ChoiceDto[] choices; }
        [Serializable] class EventsDto { public EventDto[] events; }

        static void ReadEvents(string json, RunContent content)
        {
            foreach (var e in JsonUtility.FromJson<EventsDto>(json).events)
            {
                var def = new EventDef { Id = e.id, Title = e.title, Art = e.art ?? "", Body = e.body ?? "", Speaker = e.speaker ?? "", Portrait = e.portrait ?? "", Greeting = e.greeting ?? "" };
                foreach (var ch in e.choices)
                {
                    var choice = new EventChoice { Label = ch.label, Tag = ch.tag ?? "", Result = ch.result ?? "" };
                    foreach (var o in ch.outcomes ?? new OutcomeDto[0])
                        choice.Outcomes.Add(new EventOutcome
                        {
                            Kind = (OutcomeKind)Enum.Parse(typeof(OutcomeKind), o.kind), Amount = o.amount, Id = o.id ?? "", Ship = o.ship,
                        });
                    def.Choices.Add(choice);
                }
                content.Events.Add(def);
            }
        }
    }

    /// <summary>The run save format: the whole <see cref="RunState"/> as JSON.</summary>
    public static class RunJson
    {
        public static string ToJson(RunState run) => JsonUtility.ToJson(run, true);

        public static RunState FromJson(string json)
        {
            var run = JsonUtility.FromJson<RunState>(json);
            if (run == null || run.Ships == null || run.Ships.Count == 0 || run.Nodes == null || run.Nodes.Count == 0)
                throw new FormatException("not a run save");
            return run;
        }
    }
}
