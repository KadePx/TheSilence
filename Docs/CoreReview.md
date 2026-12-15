# Core gameplay review

Written 2026-12-14. Six reviewers (combat engagement, run structure, onboarding, fun and drama, marketability, systems cleanup)
read the code and docs. Their ideas were merged, then reviewed by three critics (design skeptic, code auditor, player and market).
The list was revised, then a final skeptic checked it against the code. 12 agents, 3 review cycles. Key claims were re-checked
by hand: enemies fire one gun a turn (`OpenAi.FireGuns`), crits roll a d6 that mostly adds unused junk (`OpenBattle.Critical`),
gates revive only the escort slot (`RunRules.ClearSector`), and the Chorus unlocks on the first win (`MenuScreen.cs:151`).

## Baseline (field bot runs, 40 per faction, 2026-12-14)

| Faction | Won | Lost | Outpaced | Turns a battle | Most losses at |
| --- | --- | --- | --- | --- | --- |
| Ascendancy | 10 | 30 | 0 | 6.1 | The Anthem 8, Marshal Venn 5 |
| Concord | 27 | 11 | 2 | 7.1 | Inquisitor at the Gate 5 |
| Chorus | 24 | 16 | 0 | 5.6 | Vat-Master Ioun Rell 4 |

## Verdict

The core is not locked yet. It is close, and the gap is specific. The game's main verb is where you end a move and which way you face, and today that verb is both under-rewarded and misreported. Enemies fire only their single best gun (OpenAi.cs:186-190), so a second arc on you costs nothing extra. Their AI still positions to bring every gun to bear (Rate :116). When you dodge, the declared intent line keeps pointing at the old target while the shot quietly goes elsewhere. One misclick costs a turn's position with no take-back. And the default faction wins 10 of 40 bot runs. Lock the core with one 'positioning is fair and readable' pass, in this order: R3 undo, then R1 with the secondary-gun knob rather than a global damage cut (a global cut would halve the many one-gun capitals), then R2's honest line and forecast, then R4 so crits do something you can aim for, then R8's race clock on screen. That is about 8 days. Then tune The Anthem and Marshal Venn directly, because boss fights cause most Ascendancy losses and R1 leaves boss fights alone. For marketing, the strongest hooks are R13 (the Silence wears your dead ships), R12 part 1 (a commander hunts the ship that hurt it) and R5 (a telegraphed lane that hits its own side too). Each produces a moment people screenshot or clip, and all three sit on systems that already exist. Hold Threat Levels and the gate repair cut until the three factions win within a few runs of each other.

## Plan

**Progress:** R3 (take back moves) done 2026-12-14: `OpenBattle.UndoMove`, `CanUndo`, `UndoShip`; Backspace, Ctrl+Z and a Back button beside Done; tests in `UndoMoveTests`.
R1 step 1 (every gun that bears fires) done 2026-12-14: `OpenAi.FireGuns` fires each gun hardest first, `OpenAi.OneGun` keeps bosses, parts, Echoes and Feral ships to one; the callout lists every gun; `fieldSecondaryGunPercent` 50 and enemy damage cut to 85% (178/131 Ascendancy, 131 Concord, 165 Chorus). Bot runs, 40 each: Ascendancy 13, Concord 24, Chorus 23 (before: 10, 27, 24). Removing the first gate's reinforcement was tried and reverted: it is the race penalty. Step 2 (side-aware helm) waits for play.
R2 (honest intent line and forecast) done 2026-12-14: `OpenAi.Volley` is the one gun choice for the real turn and for `OpenAi.Forecast`, which works out the enemy's turn without changing anything (snapshot and restore); `OpenAi.Slipped` is true when the declared target is clear of every gun. On screen: the red lines and callouts show the forecast; a grey line and SLIPPED when a ship gets clear; hovering End turn puts the hull and shield loss under each of your ships (ABOUT while a boss acts or a salvo is in flight); a move under the pointer says UNDER N GUNS or CLEAR OF THEIR GUNS. Tests in `ForecastTests`, including one that checks the forecast against a real enemy turn.
R4 (crits and the redline) done 2026-12-14: `OpenBattle.Critical` rolls no die; `CritOutcome` says what the side decides (breach, engines from astern down to half speed, or the hardest gun bearing there out for a turn, two if the side was already breached; bosses and parts never lose a gun). `OpenBattle.Junk` is gone; `RunRules` still adds a battle result's junk, because the hex battle fills it. Your knocked-out gun says KNOCKED OUT in its slot. The hit preview names the crit (CRIT: ENGINES, CRIT: LANCE OUT). Ending a turn 1 to 3 over the heat cap gives 1 Burning a point (REDLINE); strain at 4 over is unchanged. The bot scores a crit on engines or a gun +5. Tests in `CritTests`.
R8 (race clock and commander lines) done 2026-12-14: `OpenBattle.RaceTurn`, `RaceDelay`, `WithdrawalDelay` and `IsGate` come from the run file through `FieldBattle.Build`. Beside the turn: pink 'WIN BY TURN 12 OR RIVALS GAIN 0.4 NODE' from turn 11, 'RAN LONG' after it, red 'THE GATE CLOSES IN N TURNS' (or 'BOTH FLEETS DISENGAGE') in the last four, with the rule on hover. Each nemesis has `barkHurt` and `barkDeath` in its nemeses file; `OpenEventKind.Comms` plays them in a strip above the hint, typed in (whole under Reduce motion). Not done: the race line on the end screen. Tests in `RaceClockTests`.
Chorus at Sector 2 done 2026-12-14: `Unlocks.ChorusOpen` (any win, or `faction_chorus` in the profile, added when a counted run reached Sector 2); the run that opens it says so on its end screen. Runs counted before this change do not open it. Tests in `ChorusUnlockTests`.
Ascendancy boss tuning done 2026-12-14 (numbers only, both in the Ascendancy's own files): Marshal Venn's escort is a skiff, not a frigate (`encounters.json`; the skiff reinforcement for the race stays), and `deepBossHullPercent` 35 to 20 in `run.json`, so the Anthem and Assembly are 20% tougher than base, not 35%, and the Last Door and the Silence 40%, not 70%. Before these losses were Venn 5, the Last Door 4, the Silence 3, the Anthem 1. Bot runs, 40 each: Ascendancy 14 to 21, Concord 20, Chorus 23 (unchanged: their files were not touched).
R13 (the Silence wears your run) done 2026-12-14: `ShipState.LostOrder` (nodes visited at the loss); `FieldBattle.Fallen` fills `OpenBoss.Fallen` with up to two lost escorts, latest first, each with the guns fitted when it went down, topped up from the run file's `rivalEchoes` when the rival got there first. At round 1 the Silence spawns those first ('Echo of the Needle', 'IT WEARS THE NEEDLE'; rival ones 'Echo of the Concord 1', said once as 'THE CONCORD'S DEAD'), then the smallest living ships; a lost ship's Echo has half its hull capped at the larger of the two smallest living halves (`Bosses.FallenCap`), and keeps single-gun fire. Destroyed, it says LAID TO REST and the journal reads 'The Needle was laid to rest at the Last Door.' (`BattleResult.LaidToRest`). The Silence's intro has a `{fallen}` token ('It wears the Needle and the Pin.'). Gloss term Echo. Tests in `SilenceEchoTests`. Silence sim, 30 bot fights per case, the same four-ship fleet at triple hull, ahead of the rival: 0 lost vs 2 more lost escorts, Ascendancy 27 vs 26, Concord 16 vs 17, Chorus 6 vs 13 (those lost escorts carried no fitted guns, so their Echoes had only point guns); Echo hull the same with or without losses (the cap holds). Behind the rival with none lost: 19, 15, 1 (the Waking is off there too).
R12 part 1 (the commander hunts its quarry) done 2026-12-14: `OpenBattle.CommanderDamageBySlot` tallies the commander's hull damage by the shooter's run slot (guns and salvoes, not craft); `BattleResult.CommanderQuarry`; `ResolveNemesis` sets `NemesisState.QuarrySlot`/`QuarryName` when it lives (a meeting where no ship hurt it keeps the old quarry); `RunRules.Quarry` is that ship while it is afloat; `FieldBattle.Build` sets the commander's `OpenShip.HuntsId`; `BestShot` adds `OpenAi.QuarryBias` 12 (three hull points at Hull x4, per the Final check), so the declared intent and the forecast show it. Tests check it both ways, against a control with no quarry: 2 hull worse at the quarry it still aims there, 4 worse it takes the other shot. On screen: 'HUNTED' in pink after the ship's name on the table and on its fleet plate, the plate's tip naming the commander; Gloss term Hunted (it skips "Hunted by", so the map's race-bar stamp keeps its red); the hail dossier says who is hunted. Hail: `RunRules.HailLine` (moved from MapNemesis) fills {scar} and {quarry}, and appends the commander's new `hailQuarry` line (all 9 written) while the quarry lives. Tests in `QuarryTests`. Not run: the bot sims (only nemesis rematches change); if the hunted ship dies too often in play, drop the bias to 8. Part 2 (grudges across runs) not started.
R5 (the signature charge) done 2026-12-14: the lead's signature (`FieldBattle.Signature`) is now scaled by damagePercent and `OpenWeapon.Charged`: it never fires as a gun (BestShot, Rate, Ideal, Slipped and the Feral pick skip it). `OpenBattle.Charges` (new `OpenCharge.cs`, called after `Bosses.Plan`): from turn 2, a ready lead (`ChargeWait` 0, not stunned, Overheated or with the weapon knocked out) with a ship of yours in the lane ahead of it (its Range, 2 spans wide) paints an `OpenTelegraph` lane (`To`, `Width`, `Damage` = twice the weapon), holds still and keeps its heading (`OpenShip.Charging`), then waits two turns. In the enemy turn it fires before its other guns: every non-craft ship in the lane, either side, takes the hit (ion goes past shields and strips them, plus Ionised; plasma Burning; acid Corroded, by the weapon's stacks); a Tethered ship of yours takes half; stunned, Overheated or knocked out first, 'CHARGE LOST'. The forecast counts it (`Threat.Lane`; a planned move says IN THE LANE); `OpenBot.Steer` takes 3000 (three guns) off a spot in a live lane. On screen: a violet band with 'PLASMA BATTERY CHARGING: 10 TO ALL IN THE LANE' at its middle, CHARGING / CHARGE LOST floaters, the band flaring when it fires, the rule in the hint line. Gloss term Charge. Tests in `ChargeTests`. The bot dodges almost every lane (in 144 elite and gate fights it took 4 lane hits; the enemy took 35, mostly Ascendancy pickets in their own lead's lane), so without the per-turn signature shot these fights got easier (20 bot runs: Ascendancy 15 to 18, Concord 9 to 15, Chorus 12 to 16). Made up with a new run-file knob, `fieldEliteDamagePercent` (every enemy gun in a fight with a signature charge: Ascendancy 150, Concord 130, Chorus 130). Bot runs, 40 each: Ascendancy 22, Concord 23, Chorus 25 (all in the 18-26 band); the Inquisitor at the Gate is Concord's top killer at 9 of 17 lost (it was 5); if it plays too hard, leave gates (tier 3) out of the knob or drop Concord's to 120.
R6 (encounter setups and a closer start) done 2026-12-14: your line starts at x -13000/-14500 (`FieldBattle.StartX`, `StartBackX`), and a plain line puts the enemy's nearest column 25 spans ahead of your flagship (`LineGap`; a boss's escorts keep their old station behind it). `EncounterDef.Setup` ("line", "pincer", "flank", "crossing"; `setup` in the encounters files) and `FieldBattle.Deploy`: a pincer splits the enemy by row to both edges, x -2 to +6 spans, each facing your flagship; a flank puts them all on one edge beside your line (x -14 to -4), facing you, so your broadsides take them; a crossing is a column at x +2 heading across your bows with the encounter's first ship (the convoy) leading. Which edge and which way come from the seed on stream 101. `SetupFor`: bosses and nemeses always come in a line, and no ambush in Sector 1 (a flank there is a line). Tagged 6-7 of 17 tier 1-2 fights per faction (Hunter Squadron, Skiff Wolfpack, Blade Pack, Executioners: pincer; Repair Convoy, Tithe Fleet, Vat Convoy: crossing; Grave Wolves, Torpedo Run, Reclaimers, Purge Detail: flank). On screen: the opening hint says it in red ('AMBUSH: THEY COME FROM THE SOUTH FLANK. Turn and face before they close.'), again after the hail. Tests in `EncounterSetupTests`. Bot runs, 40 each: Ascendancy 22 (5.6 to 4.6 turns a battle), Concord 27 (7.1 to 5.2), Chorus 24 (5.6 to 4.9). Concord is one over the band; Tithe Fleet (a crossing) now kills 4 Concord and 3 Chorus runs: if it plays too hard, make it a line or move the column to x +5000.
R11 (relic offers that fit, and a gate temptation) done 2026-12-15: `RelicDef.Needs` (any one of a comma list: a family, missile, mine, craft, a damage type, 'ionising', or a hull role) on 23 relics across the three nemeses files. `RunRules.RelicOffer` serves the elite offer and the gate: slot 1 always does something for the fleet (`Serves`, from `FleetKinds`: fitted items on living ships, loose items, hull roles; a relic built for what you fly is `BuildRelicWeight` 3 times likelier than a general one, standing in for rarity); at a gate on a field run slot 2 is a temptation for a family you do not fly, with a reward-pool weapon of it beside it (`RunState.SectorRelicArms`), fitted by `Fleet.Add` where there is a free hardpoint (flagship first) or loose in the hold, and journalled; slot 3 is random, and still the cursed offer past Sector 1. `RelicPool` now leaves out relics for anything the faction can never fly (`ReachableKinds`), which also cleans the Edict's and events' relic rewards. On screen: 'Fits your Rail Gun' (brass) or 'Comes with: Rail Gun (M)' (cyan) under the relic card, plus 'No free M hardpoint' when no ship has room; Gloss terms 'Fits your' and 'Temptation'. RunBot still takes slot 1, so the bot sims never take the free weapon. Tests in `RelicOfferTests`. Bot runs, 40 each: Ascendancy 23, Concord 28, Chorus 25 (before: 22, 27, 24); gate scrap not trimmed, since the bot never takes the temptation. The Chorus starts with acid only and no relic is built for acid, so its fitting slot is mostly general relics. Not checked on screen.
R10 (spoils on the map) done 2026-12-15: `MapNode.Spoil` ('arms', 'upgrade', 'salvage') on every battle node, dealt by `RunRules.DealSpoils` in `BuildSector` from a stream of its own (`Pcg32(seed * 1000003 + sector, 103)`), so maps, fights and the run's generator are unchanged; odds `spoilWeights` [40, 40, 20] in each run file, and a layer with two or more battles never has one spoil at all of them. `SpoilAt` hides it at elites, gates, the commander's node and anything else; the reward reads the node the fight was won on (`RewardOffer.Spoil`), so event and hail fights pay none. `FieldPicks` no longer offers a module refit (yards still sell them); Arms puts two new guns first (families the fleet flies, then other guns), Upgrade two upgrades to one fitted gun (`MarkPath`), Salvage one pick fewer and `spoilSalvagePercent` 60 more scrap; the slot after is as before (a new ability, then upgrades). Turning a field reward down pays `SkipScrap` = `skipScrap` 8 + `skipScrapPerSector` 4 a sector (12 in Sector 1), button 'Strip for 12 scrap'. RunBot: +20 route score for a battle whose spoil fits (`SpoilFits`: a free hardpoint for Arms, a gun with two marks left for Upgrade), and after an Arms fight it takes a new gun that has a free hardpoint. On screen: a small dark chip at each unvisited battle node's lower right (a gun card's picture for Arms, a green double chevron for Upgrade, the scrap heap for Salvage; the red gunsight was not used, it is the commander's mark), its tip and the node line say what it pays; the salvage popup's kicker says 'Spoils: Arms'. Gloss term Spoils. Tests in `SpoilTests`; `FieldRewardTests` now expects no module pick. ui_scan_map: nothing new. Bot runs, 40 each: Ascendancy 27, Concord 27, Chorus 25 (after R11: 23, 28, 25); Ascendancy and Concord are one over the band. If that holds in play, trim `spoilSalvagePercent` or the Arms weight first, or follow the plan's own risk note (Arms fights draw one tier higher).
R7 (faster enemy turns, a Log, a defeat that names its killer) done 2026-12-15: `Destroyed` carries the killer in `TargetId` (the launcher for a salvo, `OpenShip.BurnedBy` for a fire: set by plasma, splash, detonation, a charge lane and the spread relics; a redline fire is the ship's own); `OpenBattle.TheirTurnsFrom` marks where each enemy turn starts in the log. New `Core/Open/OpenNarration.cs`: `Describe` ('Lancer: Heavy Laser at Vigil, port side: 3 shields, 2 armor, 4 hull (focus +1)', crits by effect, wrecks by killer, burns, collisions, bursts, shoves, salvoes, the event's text as the fallback), `Lines` (turn and half-round, repeats counted), and `OpenDebrief.Of` (the enemy ship and weapon that took the most hull, hull by side, `BareArcPercent`: hull that met no armor, lances not counted). `RunState.LastDefeat` (encounter, sector, turn) set before `End`; `Profile.Bests`/`Best(faction)`, raised in `Unlocks.Record`, `RunState.NewBest` when an earlier best was beaten. On screen: Settings 'Enemy turns 1x/2x/3x' (`SettingsPanel.EnemySpeed`; unset: 2x once the field tutorial is seen, 1x before it or with Reduce motion on); `Time.timeScale` is set only during the enemy's half of playback, 4x while Space is held (read before the busy return), back to 1 on the next turn, at the end of playback, on Begin and in OnDisable, and never touched while something else (the autopilot) owns it or the tutorial is up; the real-time hit-stops are skipped under fast play, the shove and tether draws run on scaled time, and floaters and commander lines stay on real time so they read the same at any speed. 'Log' button beside Help (key L, also on the lost-fight panel): newest half-round first ('Turn 3 - theirs' in red, '- yours' in brass), lines through Gloss, 20 rows a page with Older/Newer. Lost fight: 'Most of it came from the Concord tender's Broadside: 13 hull.' and, past 40%, '57% came through sides with no armor left.' Run-over sheet: 'Lost at Repair Convoy, Sector 1, turn 16' and 'Best for the Concord' in brass beside the score. Help's Controls page says L and Space. Tests in `LogAndDebriefTests`. Checked on screen: 2x during their turn and back to 1, the Log, the debrief, the run-over line. Not run: the bot sims (no rule changes). Records page and Replay seed wait for R9.
Band retune done 2026-12-15 (numbers only): after R10 and R11 the field sim read Ascendancy 27, Concord 27, Chorus 25 wins of 40; `fieldEnemyDamagePercent` goes 178 to 186 (`run.json`) and 131 to 137 (`concord_run.json`). Field sim after: Ascendancy 24, Concord 23, Chorus 25, all inside 18-26. The Concord's top loss is still The Inquisitor at the Gate (9).

**Lock the core (about 8 days, in this order):** R3, R1 with R2(a), R2(b), R4, R8 clock. Also open the Chorus at Sector 2
(one hour, from R9). Then tune The Anthem and Marshal Venn directly.

**Make it marketable (about 5 days):** R13, R12 part 1, R5. Each creates a moment worth a screenshot or a clip.

**Then:** R6, R11, R10, R7. **Later:** R14, R9 (Threat Levels) once the three factions win within a few runs of each other.

## Ranked list

| # | Id | Tier | Score | Idea | Days |
| --- | --- | --- | --- | --- | --- |
| 1 | R3 | must | 9 | Take back moves until the fleet acts | 1 |
| 2 | R1 | must | 9 | Every gun that bears fires (step 1), with boss tuning split off and all three factions brought into one band | 2.5 |
| 3 | R2 | must | 9 | The intent line tells the truth, and a planned move shows its exposure | 2.5 |
| 4 | R4 | must | 8 | Crits and heat you can read: aimable crits, no hidden die, and a redline that burns | 1.5 |
| 5 | R8 | must | 8 | The race clock on the battle screen, and a commander who talks back | 1.5 |
| 6 | R13 | should | 8 | The Silence wears your run: Echoes of the ships you lost, or of the rival who got there first | 1.5 |
| 7 | R6 | should | 7 | Encounter setups and a closer start: no more dead first turn | 1.5 |
| 8 | R11 | should | 7 | Relic offers that fit: one for your build, and at gates a temptation that brings its gun | 1.5 |
| 9 | R10 | should | 7 | Spoils on the map: each fight shows what it pays before you route | 2 |
| 10 | R5 | should | 7 | Elite signature charge: a telegraphed lane that hits both sides | 2 |
| 11 | R7 | should | 7 | Faster enemy turns, a Log, and a defeat that names its killer | 2.5 |
| 12 | R12 | should | 6 | The commander remembers: a grudge that outlives the run, and a quarry it hunts by name | 2.5 |
| 13 | R14 | later | 6 | Damage that carries past the gate, and any lost ship can be rebuilt | 1.5 |
| 14 | R9 | later | 6 | Threat Levels 1-5 per faction, with the Chorus opened sooner | 3 |

## Each idea

### R3. Take back moves until the fleet acts

**Pitch:** A misclick costs nothing: Backspace or Ctrl+Z slides the ship back, as many moves as you made this turn, until any ship fires.

**Problem:** Click-to-move commits on one click, and with free facing, drag-to-face and Shift-click burns, stray clicks are easy and each one costs a turn's position. There is no undo anywhere, and nothing reacts to your moves until End turn, so a take-back would leak no information.

**Evidence:**
- Core/Open/OpenBattle.cs:979-1001 MoveTo uses no Rng; sets Pos, MoveLeft, MovedThisTurn, StartHeading, calls SetHeading (emits Turned, :1883), then Collect and CheckMines
- Core/Open/OpenBattle.cs:1628-1635 enemy plans fixed at turn start
- Core/Open/OpenBattle.cs:770 Steady depends on MovedThisTurn
- grep 'undo' over Core/Open and View/OpenScreen.cs: none

**Implementation:** Core/Open/OpenBattle.cs: `List<MoveRecord> undo` with {ShipId, Pos, MoveLeft, MovedThisTurn, StartHeading, Heading, FaceBonus, Evading, LogCount}. MoveTo pushes a record first. After the move, if Collect or CheckMines added any event whose Kind is not Moved or Turned, the whole list is cleared (compare kinds, not counts). A later Face() on the same ship updates the top record's end state rather than clearing. Any Use, Play, Burn or EndTurn clears the list. `public string UndoMove()` pops the top record, restores the fields (heading through SetHeading so the view animates it) and appends a Moved event with Text 'UNDO' and the reversed path. View/OpenScreen.cs: Backspace and Ctrl+Z (Z is zoom), plus a 'Back' HoloBtn beside 'Done' on the ship card, shown only while undo is non-empty; Tip: 'Take back the last move. Gone once any ship fires, or if the move picked something up or set off a mine.' If R2 is in, the forecast just recomputes. Tests (OpenRulesTests): UndoRestoresPositionRingFacingAndSteady; UndoWalksBackMovesOfTwoShipsInOrder; UndoIsGoneAfterAnyShipFires; AMoveThatSetsOffAMineCannotBeUndone; AFaceAfterAMoveIsUndoneWithIt; UndoLeavesEnemyIntentsUntouched.

**In play:** "I meant to drag-face the cruiser and sent it four spans into open space. Backspace, it slid back, and I did it properly."

**Risk:** Low. Burns are excluded rather than refunded, so heat never needs reversing.

**Final check:** Checked: MoveTo (OpenBattle.cs:979-1001) uses no Rng and nothing reacts to your moves until End turn, so take-back leaks no information. Backspace is free; Z is zoom (OpenScreen.cs:2745). Clearing the undo list when Collect or a mine adds a non-Moved/Turned event is the right guard. Best value per day on the list. Do it first.

### R1. Every gun that bears fires (step 1), with boss tuning split off and all three factions brought into one band

**Pitch:** Standing in two enemy arcs now costs more than standing in one, so where you end a move and which way you face matter every turn. The retune also lifts the Ascendancy out of its 10-in-40 hole.

**Problem:** Each enemy fires only its single best gun (OpenAi.FireGuns: one BestShot, one Hit, return). FieldBattle.Weapons splits enemy damage on the assumption that every gun fires, and the run files then inflate it to 155-210% to make up the difference. A broadside plus a fore arc therefore costs no more than one arc, and the bigger single hits cross the crit line more often. Rate already scores a spot at 600 per gun that bears, so the helm positions for guns that never fire. The fresh field_sim shows Ascendancy 10/40, Concord 27/40, Chorus 24/40, and the Ascendancy is the default faction.

**Evidence:**
- Assets/_Project/Scripts/Core/Open/OpenAi.cs:176-191 FireGuns: one BestShot(IntentTargetId), falls back to BestShot(-1), one b.Hit, return (re-read)
- Assets/_Project/Scripts/Core/Open/OpenAi.cs:108-125 Rate: shots += 600 + w.Damage*10 for every non-missile gun that bears
- Assets/_Project/Scripts/Core/Run/FieldBattle.cs:457-479 Weapons(): 'every gun can fire each turn, so each gun hits for its share'
- Assets/_Project/Scripts/Core/Run/FieldBattle.cs:74 damagePercent from FieldEnemyDamagePercent/ChorusEnemyDamagePercent; :163 applied per gun; :184 the same damagePercent passed to Bosses.Build
- run.json fieldEnemyDamagePercent 210 / chorusEnemyDamagePercent 155; concord_run.json 155; chorus_run.json 195
- OpenBattle.cs:1486 every non-craft enemy, boss cores, parts and Echoes included, fires through OpenAi.Fire (feasibility critic; Echo flag at OpenBattle.cs:230, CoreId at :220)
- Temp/fieldsim-out.txt: ascendancy won 10/40 (lost at The Anthem 8, Marshal Venn 5), concord 27/40, chorus 24/40
- View/OpenScreen.cs:4030 Help says 'each enemy fires once'

**Implementation:** Core/Open/OpenAi.cs: (1) Add a `public static List<(OpenWeapon W, OpenShip T)> ChooseShots(OpenBattle b, OpenShip ship)` that the forecast (R2) will share. For a ship where `ship.Feral`, or `ship.Echo`, or `b.Boss != null && (ship.Id == b.Boss.CoreId || ship.CoreId >= 0)`, it returns today's single shot unchanged (FeralShot, or BestShot(intent) then BestShot(-1)), so bosses and Echoes keep their tuning. For every other ship it walks the non-missile weapons with Disabled==0: the declared gun first (the one Plan chose), then the rest by Damage high to low, each at IntentTargetId if Check is Clear, otherwise at BestShot(b, ship, -1, only: w). Add an `OpenWeapon onlyWeapon = null` parameter to BestShot. Resolve each in order so focus fire builds as it will on the table. FireGuns becomes a loop of b.Hit over ChooseShots, stopping if the shooter dies. (2) OpenAi.Plan: IntentText lists every gun that bears from the current spot, 'LANCE 4 + BROADSIDE 3' (the callout at OpenScreen.cs:1050 already prints IntentText). (3) Help :4030: 'Each enemy fires every gun that bears.' Content: add `fieldBossDamagePercent` to each run file, set to today's value (210/155/195, chorus 155), and pass that to Bosses.Build at FieldBattle.cs:184 so boss fights do not move. Then one field_sim pass on fieldEnemyDamagePercent (start 210->115, 155->95, 195->110, chorus 155->90), with the target band 18-26/40 for every faction rather than 'within 3 of today'; if the Ascendancy is still below 18, tune The Anthem and Marshal Venn on their own. Step 2 (only after Kade has played step 1): a side-aware helm in Rate using a cheap per-target lookup (Armor[arc], Breached, Shields) precomputed once per Spot call, not a Resolve per spot. Tests (OpenAiTests): AnEnemyFiresEveryGunThatBears (two Fired events from one ship in one EndTurn); AnEnemyOutOfItsBroadsideArcFiresOnlyItsLance; TheDeclaredGunFiresFirst; ABossCoreStillFiresOneGun; AnEchoStillFiresOneGun; FieldBossDamageIsReadFromItsOwnSetting.

**In play:** "The callout said LANCE 4 + BROADSIDE 3 at my flagship. I slid it aft, out of the broadside's wedge, and only took the lance."

**Risk:** Balance moves everywhere at once until the retune lands; fights with three or more gunships get deadlier per turn. The boss and Echo exception keeps late-game tuning still. Profile F10 autopilot after the change. Ship together with R2, because more guns firing with no forecast reads as unfair.

**Final check:** Claim confirmed (OpenAi.cs:186-190 fires one shot; Rate at :116 scores 600 for every gun that bears). One error in the retune: only capitals fire (FieldBattle.cs:374, anything else is craft), and about half the capitals have only one gun label, e.g. ConcordContent.cs:163 'Fore guns', :187 'Short lance', and :192/:210 where both steps share a label. Cutting fieldEnemyDamagePercent from 210 to 115 would nearly halve those ships' only gun. Keep the current percent. Add one knob, `fieldSecondaryGunPercent` (start around 50), applied after FieldBattle.cs:163 to every gun except the hardest-hitting one on ships with 2+ non-missile guns, and tune that knob alone. The Ascendancy's losses are The Anthem (8) and Marshal Venn (5), which are boss fights the exception leaves alone, so those need direct tuning whatever R1 does. Ship with R2(a).

### R2. The intent line tells the truth, and a planned move shows its exposure

**Pitch:** When you dodge out of a gun's arc the line turns grey and says SLIPPED; while you hover End turn or drag a move ghost, each threatened ship shows the hull it is about to lose and from whom.

**Problem:** Enemies declare a target once, at the start of your turn. If you move out of that gun's arc, FireGuns quietly falls back to BestShot(-1) and shoots another ship, but the dashed line still points at the old one. The dodge works and the screen says it didn't, and the new victim gets no warning. Enemy arcs draw only for the hovered enemy, so the cost of a spot means hovering each enemy in turn. Your own shots get a full preview; enemy shots get none, though they are exactly predictable because enemies fire from where they stand before moving.

**Evidence:**
- Assets/_Project/Scripts/Core/Open/OpenAi.cs:186-187 silent fallback to BestShot(-1) (re-read)
- Core/Open/OpenBattle.cs:1628-1635 Plan/PlanMove only in BeginPlayerTurn; Replan only after shoves and tethers (:1057, :1114)
- View/OpenScreen.cs:1040-1051 intent line drawn from IntentTargetId, never re-checked; :1010-1014 arcs only for the hovered enemy
- Core/Open/OpenBattle.cs:1456-1486 the fire loop skips only StunnedThroughTurn and Overheated; Hushed is checked only in the move loop (:1494), so Hushed enemies still fire
- Core/Open/OpenBattle.cs:1433-1440 Patient Hull regen and :1453 Bosses.Act run before guns fire

**Implementation:** Two parts, shippable separately. (a) The honest line, no dependency (0.5 day): after every player MoveTo/Face, the View calls a new `OpenAi.Slipped(b, enemy)` = the declared gun no longer Checks Clear on IntentTargetId. If so, the old line turns grey-dotted with 'SLIPPED' and a solid line goes to whatever ChooseShots (R1) now picks. (b) The forecast (2 days, on R1's ChooseShots; without R1, ChooseShots wraps today's single shot): `public static List<Forecast> OpenAi.Forecast(OpenBattle b, int whatIfShip = -1, Vec whatIfPos = default, int whatIfHeading = 0)`, Forecast = {ShooterId, TargetId, WeaponName, HitResult R, bool Retargeted, bool Approx}. Inside try/finally it saves each ship's HitsTaken, Evading, Shields, Pos and Heading; applies Evading as EndTurn would (:1450), Patient Hull regen, and the what-if move; then for each enemy that is alive, not craft, not StunnedThroughTurn >= Turn and not Overheated, uses Feral = b.IsFeral(s), runs ChooseShots and Resolve, bumping HitsTaken so focus stacks; restores everything. Approx = a live boss in the fight, or the shooter is burning enough to die before it fires; the tooltip then says 'about'. Missiles in flight that will land this enemy turn show as a separate 'SALVO 2' marker on their target, so a '-0' is never shown under an incoming salvo. View: shown only while End turn is hovered or a move ghost is up, so nothing stays on screen: a red '-7' and cyan '-3 SH' chip over each threatened ship's hull bar (Tip.On lists shooter, gun and side); under the ghost 'UNDER 2 GUNS -9' (red) or 'CLEAR OF THEIR GUNS' (Skin.Good), recomputed only when the hovered point changes. Gloss term 'Exposure'. Tests (EnemyAiTests): SlippedIsTrueWhenTheTargetLeavesTheArc; ForecastChangesNothing (snapshot every ship field before and after); ForecastMatchesTheEnemyTurn (fixed seed, no boss, no missiles, no burning: per-ship totals equal the Fired amounts); MovingOutOfArcRetargetsTheForecast; AHushedEnemyStillAppearsInTheForecast; AnIncomingSalvoIsMarked.

**In play:** "I slid the Vigil two spans left and the red -9 over it went out, but the Warden lit up '-6, SLIPPED from Vigil'. So I turned the Warden's fore armour toward that cruiser before ending the turn."

**Risk:** A forecast that drifts from the real turn is worse than none; the shared ChooseShots and the match test are the guard. Crits are not forecast (R4 makes them deterministic, so a 'CRIT' tag can be added later).

**Final check:** Part (a) is a real truth bug: FireGuns silently retargets. Fix the definition first. FireGuns tries every gun at the declared target (BestShot(intent) over all weapons), so Slipped must mean 'no gun bears on IntentTargetId', not 'the declared gun no longer bears'. After R1 a partial slip shows per gun. For part (b), snapshot or deep-copy Hull, Breached and Armor as well, not only HitsTaken, Evading, Shields, Pos and Heading. Otherwise a shot that kills or breaches in the forecast won't carry over to the next shooter, and ForecastMatchesTheEnemyTurn will fail on focus-fire kills. Ship (a) with R1. Ship (b) right after.

### R4. Crits and heat you can read: aimable crits, no hidden die, and a redline that burns

**Pitch:** A big hit always does something you can see and aim for (breach the side, then knock out the gun there or the engines from astern), and pushing a ship past its heat cap for one more shot sets it on fire by the amount you went over.

**Problem:** Crits: a 5+ hull hit breaches the side and rolls a d6; only a 6 does anything. Rolls 1-5 add junk cards the field never draws (yours) or print 'CRITICAL' (theirs), so the loudest moments change nothing and the arcs play no part. Heat: on your ships 1-3 over the cap shown is free and only +4 strains, while enemies hold fire at the cap; 'TOO HOT' appears only as a refusal reason, so the cap you see is not the rule.

**Evidence:**
- Core/Open/OpenBattle.cs:1851-1875 Critical(): breach then Rng.Range(1,7); :1870 Junk.Add on 1-5
- Core/Open/OpenBattle.cs:535-536 Junk list; FieldBattle.cs:353 junk never drawn on the field
- Core/Open/OpenBattle.cs:541 CritThreshold 5, StrainMargin 4; :147-148 OpenWeapon.Disabled, cleared in WearOff (:1505)
- Core/Run/FieldBattle.cs:356 FlagshipCrits counts Critical events; RunRules.cs:1063-1073 wounds an officer per flagship crit
- Core/Open/OpenBattle.cs:1822-1834 CheckHeat: 'a little over the cap costs nothing yet'; :1780 Overheated enemy-only
- View/OpenScreen.cs:2047 'TOO HOT' is inside Short(), the refusal label; :1531 enemy heat chip reuses st_fire

**Implementation:** Crits (OpenBattle.Critical(s, arc), no Rng): (a) side has armour and is not breached: ARMOR BREACHED, as today. (b) otherwise, arc == Aft: ENGINE HIT, MaxSpeed -1, floor max(1, BaseSpeed/2) (add BaseSpeed to OpenShip, set at build). (c) otherwise: GUN KNOCKED OUT on the hardest-hitting non-missile gun whose arc covers that side, if it is not already disabled. Enemy: Disabled = 1 (skips its next fire; if it was the declared gun, call Replan so the callout updates). Yours: that gun's Fire ability gets Wait = 1 (2 only if the side was already breached before this hit). Boss cores and boss parts take (a) and (b) but never (c). Every case still emits a Critical event so FlagshipCrits and officer wounds are unchanged. Delete the Junk list, OpenContent.Retro/OpenKind.Brake and the unused HelmTurn/Min/Max (OpenBattle.cs:940-950) in the same commit. The hit preview adds 'CRIT: BREACHES PORT' / 'CRIT: ENGINES' / 'CRIT: LANCE OUT' when Resolve says hull >= 5. Heat (CheckHeat): for a ship of yours with HeatCap < Heat < HeatCap + StrainMargin, Burning += (Heat - HeatCap) through the same StatusWard path other burns use, logged 'REDLINE  BURNING N'; strain at +4 stays; enemies keep hold-fire. View: heat segments past the cap draw in danger red; the ability slot (not Short()) shows 'REDLINE: BURNING 2' when Heat + ability.Heat > HeatCap; the enemy heat chip gets a recoloured gauge icon instead of st_fire. Gloss: rewrite 'Critical' with the three rules; one 'Heat' term covering cap, redline and strain. OpenBot: prefers a shot that would land (b) or (c) by +5 score so the sims see the rule. Tests: AFirstCritBreachesTheSide; ACritIntoABreachedBroadsideKnocksOutItsGun; ACritIntoABareAftHitsTheEngines; ABossCoreIsNeverGunKnockedOut; AFlagshipCritStillWoundsAnOfficer; ACritNeverDrawsFromTheRng; OverTheHeatCapSetsTheShipOnFire (cap 6, heat 8: Burning 2); AtTheCapThereIsNoFire; StrainStillTakesSixAtFourOver.

**In play:** "Their battleship's stern was open. I swung the outrider round behind it, the Mass Driver landed 8, ENGINES, and it never caught my flagship again. Next turn I redlined the frigate for one more shot and ate Burning 2 for it."

**Risk:** More gun and engine knockouts both ways; land after R1 so enemy hits are smaller per gun. Removing the d6 shifts later Rng draws in a battle; no saved replays depend on them. Watch battle length and boss win rate in field_sim.

**Final check:** Confirmed: Critical() (OpenBattle.cs:1859-1874) rolls a d6, and rolls 1-5 add junk that RunRules.cs:1079 puts into a deck the field never draws. The loudest moment in a fight does nothing. The crit rework is must. Only delete OpenBattle.Junk and the line at RunRules.cs:1079; the hex junk cards in PaperContent.cs:357-375 stay, because the hex battle is kept. The heat redline is a should inside this item: it is a pure nerf to the player, so play-test it apart from the crits. Land after R1.

### R8. The race clock on the battle screen, and a commander who talks back

**Pitch:** A quiet pink pip warns two turns before a long fight starts costing race ground, a red countdown warns before a gate closes, and a nemesis commander speaks once when bloodied and once when it dies.

**Problem:** Every field fight has a hidden 25-turn limit: reaching it in an ordinary fight is a Withdrawal that pushes both rivals ahead, and in a gate it ends the run Outpaced. Winning past turn 12 also moves both rivals +4. None of this shows on the field screen. All the commander writing lives outside fights; in battle a commander gets a generic 'BREAKS OFF'.

**Evidence:**
- Core/Run/FieldBattle.cs:47 TurnLimit = enc.TurnLimit > 0 ? enc.TurnLimit : 25 on every field fight
- Core/Open/OpenBattle.cs:1533-1537 Turn >= TurnLimit -> Withdrawal
- Core/Run/RunRules.cs:1095-1110 gate Withdrawal -> End(Outpaced); otherwise both rivals += WithdrawalDelay
- Core/Run/RunRules.cs:1081-1085 LongBattleTurns penalty; run.json longBattleTurns 12
- grep TurnLimit/LongBattle in View/OpenScreen.cs: none (re-checked)
- Core/Open/OpenBossLate.cs:27-28 bosses already speak through Boost events

**Implementation:** Core: FieldBattle copies cfg.LongBattleTurns and cfg.LongBattleDelay onto OpenBattle (RaceTurn, RaceDelay) and an IsGate flag. OpenEventKind.Comms {ShipId = speaker, Text}; OpenBattle.Lines (set by FieldBattle from the nemesis def) and a Said set so each line plays once a fight; triggers: 'hurt' in Hit when the commander first drops below half hull, 'death' on its Destroyed. View: from turn RaceTurn-1, a pink pip by the turn readout 'RIVALS GAIN AFTER TURN 12' with Tip '+4 to both rivals if this fight runs past turn 12'; from TurnLimit-4, a red 'GATE CLOSES IN 4' in gates, or 'BOTH FLEETS DISENGAGE IN 4' elsewhere. The end screen adds 'Race: +4 to the rivals' only when it happened. Comms: one strip bottom-left above the hint line, 48 px hail portrait, typed with the hail blip, 3.5 s, whole line under ReduceMotion. Content: barkHurt and barkDeath for each of the 9 commanders in the nemeses files (18 lines, written before coding). Tests: FieldBattleCarriesTheRaceTurnAndTurnLimit; TheCommanderSpeaksOnceWhenItFirstFallsBelowHalf; ItsLastWordsComeWithTheKillingBlow; AFightWithNoLinesEmitsNoComms.

**In play:** "Achter dropped to half and came on comms: 'You aim like a clerk. Again.' Turn 11 the pip went pink, so I burned in close, ate a broadside to finish him, and beat the clock."

**Risk:** Low. Nothing stays on screen until it matters. More barks (flagship low, last ship) only if these land in play.

**Final check:** The clock half is a fairness fix: a gate fight that reaches turn 25 ends the run Outpaced (RunRules.cs:1097-1100), and the field screen shows no turn limit at all. Ship the pink and red pips first (0.5 day). The commander barks are should; write the 18 lines before any code.

### R13. The Silence wears your run: Echoes of the ships you lost, or of the rival who got there first

**Pitch:** The final boss's first Echoes are the ships you lost this run, by name, or the rival's fleet if it reached the Last Door before you, so the last fight replays your story.

**Problem:** The finale is the same whatever happened. The first Echoes are always your two smallest live ships, the race only flips the Waking flag, and lost ships drop out of the story. The content plan's 'arrive second and the rival is already fighting it' was never built.

**Evidence:**
- Core/Open/OpenBossLate.cs:248-254 Echoes of 'your two smallest ships' (live only); :263-281 Echo() copies Fire abilities from a live OpenShip
- Core/Run/FieldBattle.cs:186 race outcome only sets b.Boss.Waking; :272-306 abilities granted from ship.Fit via Fleet.Ability(item)
- Core/Run/RunRules.cs:1059 a lost ship is Alive=false, its ShipState stays in r.Ships; :1118 one journal line
- Docs/ContentExpansionPlan.md 10.9 and section 14: not built

**Implementation:** Core: ShipState.LostOrder (r.NodesVisited at loss), set where Alive=false is set. FieldBattle, when enc.Boss == 'silence': build b.Boss.Fallen from up to 2 dead non-flagship ShipStates, most recent first, each as {Name, Unit, MaxHull, Weapons} where Weapons come from Fleet.Ability(Fleet.Item(r, id)) for each fitted id with Kind == Fire; if fewer than 2 and ConcordAhead(r), top up from a new faction field rivalEchoes (existing unit ids such as con_longpromise, asc_cruiser). OpenBossLate at Clock == 1 spawns Echoes from Fallen first, then the smallest live ships as now; MaxHull = min(fallen MaxHull/2, the larger of the two smallest live halves), so a lost battleship is never a harder Echo than today. Echoes keep single-gun fire (R1's exception). Names 'Echo of the Needle', Say 'IT WEARS THE NEEDLE'; destroying one emits 'LAID TO REST' and journals 'The Needle was laid to rest at the Last Door.' The gate intro takes a {fallen} token. Tests: SilenceEchoesALostShipBeforeTheSmallestLiveOne; ALostShipComesBackCappedAtHalfHull; WithNoLossesTheSilenceEchoesTheTwoSmallestAsBefore; ArrivingSecondTheSilenceWearsTheRivalsShips (all three factions); FallenEchoesAreTheSameFromTheSameSeed.

**In play:** "I lost the Needle at Gallows Reach. At the Last Door the Silence opened up and there she was, 'Echo of the Needle', firing my own lance at me. Killing her felt like a funeral."

**Risk:** Sim the Silence fight with 0 and 2 losses. Lands best with ship names the player chose; renaming can follow later.

**Final check:** The best story moment per day of work: it reuses the Echo spawn and Fleet.Ability. The capped hull keeps difficulty flat. Echoes must keep single-gun fire under R1's exception. Run the Silence sim with 0 and 2 losses before merging.

### R6. Encounter setups and a closer start: no more dead first turn

**Pitch:** Fights open within reach and in different shapes (a line, a pincer from two edges, an ambush on your flank, a convoy crossing), so turn 1 is a decision instead of 'move everything forward'.

**Problem:** Every fight starts with your fleet in a fixed line at x = -18/-19.5 spans facing east and the enemy at +15 to +19.5 facing west, about 33 spans apart. The longest gun reaches 21 and ships move 4-8, so turn 1 is almost always 'close in', in 5.6-7.1-turn fights, and every fight opens in the same shape. Critics preferred this to a full deployment step, which adds a chore to ~15 fights a run.

**Evidence:**
- Core/Run/FieldBattle.cs:132 your ships at -18000/-19500, heading 0; :175 enemies at 15000 + (Col-5)*HexSpan, (Row-3)*5000
- Core/Open/OpenContent.cs:117-119 Mass Driver range 21000; :110-111 Deck Guns 14000
- Temp/fieldsim-out.txt 6.1 / 7.1 / 5.6 turns a battle
- grep 'setup'/'objective' over Content/*.json: none

**Implementation:** Content: EncounterDef gets `string Setup` ('line' default, 'pincer', 'flank', 'crossing') in ContentLoader's DTO; tag about a third of tier-1/2 encounters per faction (pincer for Hunter-type packs, flank for ambush names, crossing for convoys such as the Vat Convoy). Core/Run/FieldBattle.cs: your line moves up to x = -13000/-14500. A new `Deploy(b, enc.Setup, ships)` places enemies: line = today's placement shifted so the closest enemy is about 25 spans off; pincer = enemies split by row, half at y = +HalfHeight-6000 heading 270-ish and half at y = -(HalfHeight-6000), x from -2000 to +6000; flank = all enemies at y = +HalfHeight-5000, x -14000 to -4000, heading toward your line (so your broadsides, not your bows, face them); crossing = enemies in a column at x ~ +2000 heading 90 or 270 with the convoy ships first. Every placement goes through the existing Place() so rocks and Crowded are respected. Turn-1 BeginPlayerTurn runs after placement, so intents are right. View: the battle intro line names the setup ('AMBUSH: THEY COME FROM THE NORTH FLANK'); no new UI step. Tests (FieldRunTests): EachSetupPlacesEveryEnemyInsideTheTableAndClearOfRocks; ALineSetupLeavesAboutTwentyFiveSpans; AFlankSetupPutsEnemiesOnOneSideOfYourLine; SetupsAreTheSameFromTheSameSeed. Then field_sim battle length and win rates before and after.

**In play:** "Hunter Squadron came in from both edges. I pivoted the frigate so its broadside covered the north pair and let the cruiser's fore arc take the south. Turn 1 everyone was already shooting."

**Risk:** Shorter openings make fights a little deadlier; retune alongside R1. Flank ambushes can feel unfair to a stern-heavy fleet; keep them out of tier-1 Sector 1 fights. Revisit full deployment only if play-tests still find turn 1 flat.

**Final check:** The closer start (x -18000 -> -13000, FieldBattle.cs:132, with matching enemy offsets at :175) is close to a one-line change: fold it into the R1 retune pass so it is tuned once. The four setups are should. Keep flank ambushes out of Sector 1.

### R11. Relic offers that fit: one for your build, and at gates a temptation that brings its gun

**Pitch:** Elite and gate relic offers stop handing out dead relics: one always works with what you fly, and at a gate one pulls you toward a new build and brings the weapon to start it.

**Problem:** RelicPool is the whole pool minus owned, trophy, cursed and field-only, shuffled. About half the build relics need a weapon family, so a kinetic-and-lance fleet is offered Tungsten Cores or Feverglass, which do nothing for it. An elite gives 2 picks, so one dead relic halves the reward. Flagged in review2 and still open.

**Evidence:**
- Core/Run/RunRules.cs:597-598 RelicPool filters Trophy, Cursed, owned and FieldOnly only
- Core/Run/RunRules.cs:1180-1185 elite pool.Take(2); :243-251 gate takes 3, slot 3 replaced by a cursed relic from Sector 2
- Core/Run/Content.cs:181 RelicDef has no Needs field
- Core/Run/Fleet.cs:88 Fleet.Item(r, id); :167 Fleet.Give(r, c, card, ship, socket)
- nemeses.json relics: tungsten_cores/plumb_line (rail), kindling_doctrine/feverglass (thermal), cold_optics/long_glass (lance), ember_sights (plasma), grounding_rods (ion), mothers_lantern (craft)

**Implementation:** Content: RelicDef.Needs (rail/arc/graviton/thermal/missile/lance/plasma/ion/craft/brander/acid; empty = always useful) on about 22 relics across the three nemeses files, plus the ContentLoader DTO. Core: RunRules.Serves(r, c, relic) walks every living ship's Fit ids through Fleet.Item, plus r.Hold (weapon Type/Family/Missile; hull Role for brander and craft). RelicOffer(r, c, rng, n): slot 1 from relics that serve the fleet, weighted by rarity so it is not always the same few; elites: slot 2 random as today. Gates: slot 2 is a temptation whose Needs the fleet lacks; taking it also gives one reward-pool weapon of that family to the hold via Fleet.Give with no ship, preferring one that fits a free socket size on a living ship; past Sector 1 slot 3 stays the cursed relic. UI: a glossed stamp on the relic card, 'Fits your rail guns' (brass) or 'Comes with: Coilgun (M)' (cyan), and 'needs an M socket' if nothing can fit it now. RunBot takes the fitting relic first. Tests: TheFirstRelicOfferedAlwaysServesTheFleet (100 seeds); AGateTemptationBringsAWeaponOfItsFamilyToTheHold; AnEliteOfferHasNoTemptation; EveryRelicWhosePerkNamesAFamilyHasNeeds (guards future content).

**In play:** "The gate offers Ember Sights, 'fits your plasma battery', and Feverglass, 'comes with a Heat Projector'. I gamble on thermal, and by Sector 3 their ships are overheating and burning."

**Risk:** The free weapon raises power a little; trim gate scrap if the sims show it. The guard test keeps Needs up to date.

**Final check:** Confirmed: RelicPool (RunRules.cs:597-598) has no fit filter, and elites offer only Take(2) (:1184). The guard test on relic Needs is what keeps this from rotting. Trim gate scrap if the free weapon pushes win rates up.

### R10. Spoils on the map: each fight shows what it pays before you route

**Pitch:** Battle nodes carry a spoil (Arms, Upgrade or Salvage), so picking a lane means picking a build, and skipping a reward pays scrap.

**Problem:** Every normal field fight pays the same three picks in the same order: a flagship module, the first new ability, then upgrades. Battle nodes look alike, so routing weighs only danger and node kind; the player can't go looking for the second rail gun the build needs, and skipping a reward pays nothing.

**Evidence:**
- Core/Run/RunRules.cs:1393-1419 FieldPicks fixed shape (module, ability, upgrades)
- Core/Run/RunState.cs:49-65 MapNode has no reward field
- Meta/MapScreen.cs:407-417 a battle node's tip gives only kind and hazard
- Core/Run/RunRules.cs:1532-1545 TakeFieldReward(-1) gives nothing

**Implementation:** Core: MapNode.Spoil ('arms', 'upgrade', 'salvage'; empty for elites, bosses and the nemesis), dealt in BuildSector from its own Pcg32 stream (seeded like FieldBattle's rare stream at :138) so the existing map rng and seeds stay stable; weights 40/40/20 from run-file values, and no layer gives every choice the same spoil. FieldPicks(..., spoil): Arms = two new abilities in the first two slots, families the fleet already carries first; Upgrade = two upgrades along one fitted weapon's Mk path; Salvage = one pick plus +60% scrap. The third slot is as today. This also drops the module pick from field rewards (the cheap half of retiring flagship modules). TakeFieldReward(-1) on a field run pays skipScrap = 8 + 4*Sector (run-file value), button 'Strip for 16 scrap'. UI: a small spoil glyph under each battle node (reusing the card, chevron and scrap icons) and the node tip adds 'Spoils: Arms, two new guns to choose from'. Gloss term 'Spoils'. RunBot.RouteScore +20 for a spoil that fits its fleet. Tests: EveryBattleNodeHasASpoilAndElitesHaveNone; NoLayerOffersOnlyOneSpoil; AnArmsSpoilOffersTwoNewAbilities; AFieldRewardNeverOffersAModule; SkippingAFieldRewardPaysScrap; SpoilsAreTheSameFromTheSameSeed; AddingSpoilsDoesNotChangeTheMapLayout (same seed, same nodes as before).

**In play:** "I've got Tungsten Cores and one rail gun. The left lane has an Arms fight in a nebula, so I take it for a second rail gun, and I get it."

**Risk:** An always-Arms route could dominate; check pick rates in balance_sim, and if Arms routes beat the others by 5+ wins in 40, Arms fights draw one tier higher.

**Final check:** FieldPicks has a fixed shape (RunRules.cs:1393-1404, module first), so routing never weighs reward. Deal spoils from a separate stream so existing seeds keep their maps. Removing the module pick changes the economy, so watch balance_sim pick rates before merging.

### R5. Elite signature charge: a telegraphed lane that hits both sides

**Pitch:** An elite's lead ship holds still for a turn, paints a violet lane across the table, then fires its signature weapon down it, through anything in the way, its own escorts included.

**Problem:** Elite and boss-less gate fights differ from tier 1 only in stats. The lead's signature (ion lance, plasma battery, acid maw) is added as one more ordinary gun of 3 damage, unscaled, so it is often the lead's weakest gun. The telegraph framework exists but only bosses use it, so elite fights have no dodge decision.

**Evidence:**
- Core/Run/FieldBattle.cs:190 signature only when b.Boss == null; :198 added after the damagePercent pass at :163; :420-431 Signature() 3 damage
- Core/Open/OpenBoss.cs:7-14 OpenTelegraph is a ring only (Pos, Radius, Text, ShipId); Bosses.Plan clears Telegraphs every turn (:324)
- Core/Open/OpenMath.cs:133 SegmentHits(a, b, c, radius) already exists
- Content/*encounters.json: 7 tier-2 encounters per faction, none with a boss; Temp/fieldsim-out.txt: The Inquisitor at the Gate is a top killer for Concord and Chorus

**Implementation:** Core: OpenWeapon gets `bool Charged`, set on the signature in FieldBattle.Build; ChooseShots/BestShot, Plan's IntentText and Rate's gun count all skip Charged weapons. OpenTelegraph gets `Vec To; int Width` (Width 0 = a ring, as now). OpenShip gets `int ChargeWait`. New OpenBattle.Charges(), called at the end of BeginPlayerTurn after Bosses.Plan: if Turn >= 2, the lead is alive, not stunned or Overheated, ChargeWait == 0, and the lane from Pos along Heading (length = weapon Range, width 2 spans) touches a player ship, add a lane telegraph 'ION LANCE CHARGING: 6 TO ALL IN THE LANE', set IntentPos = Pos and lock its heading (a charging lead neither moves nor turns), and set ChargeWait = 2. In EndTurn, before the lead's other guns fire, every non-craft ship on either side whose base the segment touches (SegmentHits with s.Radius + Width/2) takes Hit for 6 (4 at the Concord's Inquisitor gate if the sim says so): ion also strips shields and adds Ionised 2, plasma Burning 3, acid Corroded 2. If the lead was stunned or Hushed into Overheat in between, the lane fizzles with a 'CHARGE LOST' floater, so the telegraph never lies. A Tethered player ship in the lane takes half. View: the telegraph loop (OpenScreen.cs:1073) draws Width > 0 as a hazard-violet quad with the callout at its midpoint; R2's forecast includes lane hits. Gloss term 'Charge'. OpenBot.Steer subtracts 3000 for a spot in a live lane. Separately (one line, do first): scale the signature by damagePercent like the other guns so it is never the weakest. Tests: AChargedLaneHitsEveryShipInItOnBothSides; TheChargingLeadHoldsPositionAndHeading; TheLaneIsNotDeclaredOnTurnOneOrWithNoTargetInIt; AChargedWeaponNeverFiresAsAnOrdinaryGun; ALaneFizzlesIfTheLeadIsStunned; TheLaneTelegraphSurvivesBossPlan.

**In play:** "The Inquisitor painted a violet lane straight through my line. I burned the frigate clear and swung so the lane ran through their own picket. Their lance gutted their own escort."

**Risk:** Without the bot term the sims read elites as much harder. Retest the Concord Inquisitor gate, already the top killer.

**Final check:** Confirmed: the signature is added after the damage pass (FieldBattle.cs:190-198 vs :163), so it is often the lead's weakest gun. Make the one-line damagePercent fix now. Add the lane telegraph after Bosses.Plan has cleared Telegraphs, and land the bot avoidance term in the same commit, or the Inquisitor gate, already the top killer, will look much harder in the sims.

### R7. Faster enemy turns, a Log, and a defeat that names its killer

**Pitch:** Enemy turns play at 2x once you know the game (hold Space for 4x), a Log button lists every hit in plain sentences, and when the fleet dies the end panel says who killed it, with what, and through which side.

**Problem:** The enemy turn is floaters that fade, ~7 turns a fight and ~15 fights a run, with no speed control. The field screen has no log, which breaks the project's own 'battle log behind Log' rule. A defeat ends on 'The fleet was destroyed on turn N' and the player's own damage stats; the fatal encounter goes only to the journal, and Destroyed events carry no killer, so nothing can say why.

**Evidence:**
- CLAUDE.md Interface: 'the battle log behind Log'
- View/OpenScreen.cs:214-217 top-right buttons Quit/Restart/Help/Ranges, no Log; :3570 0.38 s per shot
- Meta/AutoPilot.cs:34-38 already runs playback at a higher Time.timeScale
- Core/Open/OpenBattle.cs:2475 Destroyed has TargetId -1 (no killer); :442-465 OpenEvent carries Arc, Amount, Absorbed, Armored, Focus
- View/OpenScreen.cs:3937-3978 'Fleet lost' verdict and stats, nothing about the source; Core/Run/RunRules.cs:1087-1092 fatal encounter journalled then End()
- Core/Run/Unlocks.cs:10-16 Profile: Unlocked, Seen, Runs, Wins only

**Implementation:** Core: put the killer on Destroyed (TargetId = the firer, or the launcher for missiles, burns credited to whoever set the fire). New `Core/Open/OpenNarration.Describe(OpenBattle, OpenEvent)` -> 'Lancer: Heavy Laser at Vigil, port side: 3 shields, 2 armour, 4 hull (focus +1)', covering Fired, Destroyed, Burned, Critical (R4 effect), Collision, Blast, Moved SHOVED, with Text as the fallback. New `OpenDebrief.Of(b)` -> {KillerShip, KillerWeapon, KillerHull, HullByArc[4], BareArcPercent} from Fired events, whole numbers. RunState.LastDefeat {Encounter, Sector, Turn} set in RunRules' Defeat branch before End(); Profile.Best(faction) score. View, in order: (1) SettingsPanel 'Enemy turns: 1x/2x/3x' (default 1x until the coach is done, then 2x); Time.timeScale = setting during the enemy phase, 4 while Space is held, reset to 1 on TurnStarted, on leaving playback and in OnDisable; Music and Sfx pitch must ignore timeScale; coach and tip cards never show under fast playback. (2) A 'Log' HoloBtn beside Help (key L): PopHeader/PopClose popup, 'Turn N - yours / theirs', newest first, words through Gloss.Mark. (3) On defeat, two Skin.Dim lines above the stats: 'Most of it came from the Inquisitor's Ion Lance: 31 hull.' and, only if BareArcPercent > 40, '58% came through sides with no armour left.' The run-over sheet adds 'Lost at The Inquisitor at the Gate, Sector 2, turn 7' and 'Best for the Concord' in brass when beaten. Records page and Replay seed wait for R9. Tests: DescribeAHitNamesShooterSideAndArmour; DescribeACritNamesItsEffect; ADestroyedEventNamesItsKiller; AMissileKillIsCreditedToItsLauncher; DebriefNamesTheShipThatDidTheMostHull; DebriefCountsHullThroughBareSides; ADefeatRecordsLastDefeatOnTheRun.

**In play:** "I lost the fleet and the panel said 58% came through my stern from the Inquisitor's lance. I hit L on the replay of the last turn and saw exactly where I'd turned my back."

**Risk:** Low. The formatter must keep up with new event kinds; the fallback covers any it misses. One advice rule only, so it never preaches.

**Final check:** Two plan corrections. Part of the playback runs on real time (WaitForSecondsRealtime at OpenScreen.cs:3346, :3450, :3567, :3672, and the unscaledDeltaTime loops), so Time.timeScale won't speed those waits; switch them to scaled time or skip them under fast play. Input returns early while Busy (:2741), and Space is already Centre(helm) (:2746), so hold-for-4x must be read before that return. Fast enemy turns plus the Log button (the CLAUDE.md rule) are about 1 day: do those first. The debrief follows.

### R12. The commander remembers: a grudge that outlives the run, and a quarry it hunts by name

**Pitch:** Inside a run the nemesis aims for the ship that hurt it most, marked HUNTED. Across runs, a commander you met and didn't kill (or who killed you) is waiting in your next run of that faction, wearing its scars and your dead flagship's nameplate.

**Problem:** The nemesis is the game's strongest story engine and resets every run: NewRun picks a random commander, and 'still out there, at rank II' leads nowhere. A defeat in a commander fight returns before ResolveNemesis, so the winner keeps no record. In battle the commander targets like any other ship.

**Evidence:**
- Core/Run/RunRules.cs:90 NewRun: r.Nemesis = new NemesisState { Id = rng.Pick(c.Nemeses).Id }
- Core/Run/RunRules.cs:1087-1093 Defeat calls End() before ResolveNemesis (Withdrawal does resolve, :1108)
- Core/Run/RunRules.cs:964-1000 ResolveNemesis: Grudge, Rank, Adaptation, Scars by damage source; BattleResult.cs:33-34 CommanderDamage keyed by source
- Core/Open/OpenAi.cs:210-232 BestShot score has no per-ship bias beyond a flagship tie-break
- Core/Run/Unlocks.cs:10-16 Profile has no commander record; Docs/GameSpecification.md:101-105 carry-over as a stretch goal

**Implementation:** Part 1, in a run (1 day): OpenBattle.Hit tracks CommanderDamageBySlot (damage the commander took, by the shooter's run slot); BattleResult.CommanderQuarry; NemesisState.QuarrySlot/QuarryName set in ResolveNemesis; FieldBattle sets the commander's OpenShip.HuntsId to that ship. In BestShot, score += 12 when the commander shoots its quarry (less than one hull point of a better shot at x4), so Plan's declared intent shows it. A pink 'HUNTED' tag on that ship's callout with Tip 'Marrow wants this ship: it hurt him most.' Hail token {quarry}. Part 2, across runs (1.5 days): Profile.Grudges List<GrudgeRecord> {Faction, Id, Scars, Adaptation, Trophy, KilledYou} and Settled List<string>. The Defeat branch of a nemesis fight sets KilledYou and Trophy = the flagship's name before End(). Unlocks.Record upserts one record per faction if the nemesis lived with Meetings >= 1, adding the scar 'wears the nameplate of the {Trophy}'; a killed commander goes to Settled. NewRun takes the record as an argument (RunState.GrudgeFrom, so replays stay deterministic) and uses that Id with Scars and Adaptation copied and Rank 1 (no difficulty carry; rank still climbs in-run), Returning = true. Content: hailReturn and hailKilledYou for each of the 9 commanders (18 lines, written first). Settling a returning commander pays +50% scrap. A Skin.Dim line on the faction card: 'Ilse Marrow is waiting.' Play-test scripts and sims must use a separate profile file. Tests: TheQuarryIsTheShipThatDealtTheCommanderMost; TheCommanderPrefersItsQuarryWhenShotsAreEven; TheCommanderStillTakesAFarBetterShotElsewhere; ACommanderWhoEndsTheRunIsRecordedWithTheTrophy; AKilledNemesisIsSettledAndDoesNotReturn; TheNextRunMeetsTheSameCommanderAtRankOne; NewRunWithTheSameProfileAndSeedIsIdentical.

**In play:** "Marrow killed my Sixth Verdict last run. New run, second jump, and the hail opens: 'The Sixth Verdict burned well. I kept the plate.' Every gun of his went for the Blade, the ship that scarred him, so I used her as bait."

**Risk:** A returning commander right after a loss could feel punishing; no rank carry keeps it a story beat. If the HUNTED ship dies too often, drop the bias to +8.

**Final check:** Part 1 (in-run quarry, 1 day) is should. Fix the stated rationale: BestShot scores Hull*4 (OpenAi.cs:222), so +12 is worth three hull points, not less than one. That is acceptable, but test and tune against it. Part 2 (grudges across runs) is later: it needs the Profile schema change shared with R9 and a separate profile file for sims and play-tests.

### R14. Damage that carries past the gate, and any lost ship can be rebuilt

**Pitch:** A gate patches the fleet instead of resetting it, so late-sector yard repairs and careful fights matter, and any ship you lost (not only the old escort slot) can be rebuilt at a yard for a price.

**Problem:** ClearSector restores 100% hull on every ship, heals officers and rebuilds the escort for free, so damage taken in a sector stops mattering at the gate and late yard repairs are wasted. The hex-era escort (Ships[1]) is the only ship that can ever be rebuilt; any later ship in a fleet of up to 6 is 'gone for good', and the 'Nothing Wasted' edict text does not match its rule.

**Evidence:**
- Core/Run/RunRules.cs:229-245 ClearSector restores (MaxHull-Hull)*SectorRepairPercent/100 and revives only r.Escort
- run.json / concord_run.json / chorus_run.json sectorRepairPercent 100; Content.cs:324 code default 60
- Core/Run/RunState.cs:285 Escort => Ships[1]; RunRules.cs:2055-2068 RebuildEscort; Meta/MapShipyard.cs:505-509 'a ship that joined later is gone for good'
- RunBot.cs:149 calls RebuildEscort; edict no_blade_lost text 'Do not lose your escort' vs BattleResult.cs:42 any lost non-flagship

**Implementation:** Content: sectorRepairPercent 100 -> 70 in all three run files (R9's T2 then lowers it to 60... adjust T2 to 50). ClearSector stops reviving the escort for free; darts and Ordinals still refill. Core: replace RebuildEscort with RunRules.RebuildShip(r, c, index) for any dead non-flagship at a yard: cost 55 for a starter escort hull, otherwise the HullDef sale price x60/100 (rebuildPercent in the run file); rank, perks and veterancy are lost, fitted items come back; FleetCap is respected; refused if the ship is alive or the scrap is short. RunBot moves to RebuildShip (most Fights first). Meta/MapShipyard.cs lists one 'Rebuild <name> - 66 scrap' row per dead ship with its hull sprite dimmed. Edict text in the run file: 'Lose no ship in battle before the gate.' Tests: TheGateRepairsSeventyPercentOfWhatIsMissing; TheGateNoLongerRevivesTheEscort; AnyLostShipCanBeRebuiltAtAYard; ARebuildCostsSixtyPercentOfTheHullPrice; ARebuildRespectsTheFleetCap; ARebuiltShipLosesItsRank. Then field_sim: Sector 3-4 losses will rise; ease enemy hull there if a faction drops below 18/40.

**In play:** "Out of the Undertow at 60% I limped into Sector 3 at 88%, so I spent scrap at the first yard instead of a relic, and rebuilt the siege monitor I'd lost for 66."

**Risk:** Harder late runs while the economy settles; 70% is a middle step that can go to 80 if the sims fall hard. A three-way gate order was dropped because Overhaul dominated.

**Final check:** Confirmed: a gate heals 100% of what is missing and revives only Ships[1] (RunRules.cs:232-239). Rebuilding any lost ship is a cheap clean-up and can go in at any time. The 70% gate repair makes runs harder, so it waits until R1 has pulled the Ascendancy up from 10/40. R9's T2 must then drop from 60% to 50%: the list currently says both numbers.

### R9. Threat Levels 1-5 per faction, with the Chorus opened sooner

**Pitch:** Each win at a Threat level opens the next, and each level adds one named rule that bends decisions (faster rivals, half repairs at the gate, mined lanes, a veteran nemesis), so the tenth run is a different problem from the first.

**Problem:** After a faction's two locked starters nothing changes between runs. The spec promises Threat Levels per faction and no code exists. Ascension tiers are the genre's main reason to play on after a first win. The Chorus, the most distinctive faction, stays locked until a full win.

**Evidence:**
- Docs/GameSpecification.md:275-280 'Threat Level 1-20 per faction, each adding a modifier'
- grep Threat/Ascension over Scripts: none
- Core/Run/Unlocks.cs:10-16 Profile has no per-faction record
- Knobs exist: RunRules.cs:660 rival step, :578 MineLead, :90 nemesis rank, sectorRepairPercent 100 in all run files, FieldBattle.cs:74-75 enemy percents
- Meta/MenuScreen.cs:151 Chorus locked while Profile.Wins == 0
- Temp/fieldsim-out.txt Ascendancy 10/40: fix balance (R1) before adding Threat

**Implementation:** Core: RunState.Threat (0 = today), passed through NewRun(seed, c, starter, threat) (update MenuScreen, RunBot, sims and tests). New static Core/Run/Threat.cs with At(r, n), Names[] and one helper per knob, applied where the knob is read, not in content. Cumulative: T1 rivals move one extra tenth of a node per jump. T2 gate repair 60% instead of 100% (attrition carries into the next sector). T3 elite leads charge (R5) every turn instead of every other. T4 lanes mine at half the lead (MineLead/2). T5 the nemesis starts at rank II (and so does not flee). T6-T10 only after play-testing. Score x (100 + 10*Threat)/100. Profile: List<FactionRecord> {Faction, BestThreatWon}, raised in Unlocks.Record on a Victory. UI: on the starter picker a '< Threat 3 >' stepper, capped at BestThreatWon+1 and hidden until the first win, with Tip.On listing the rules in force; a small 'T3' stamp by the race bar with the same tip; the victory dialog says 'Threat 4 opened for the Concord'. Gloss term 'Threat'. Chorus: MenuScreen.cs:151 checks Profile.Unlocked.Contains('faction_chorus'), set by a new Unlocks.Met goal on reaching Sector 2 with any faction or on winning a Chorus-fleet fight. One Profile schema change covers BestThreatWon, Best score (R7) and grudges (R12). Tests (ThreatTests): ThreatZeroChangesNothing (same seed, identical RunState); ThreatOneMovesTheRivalOneMore; ThreatTwoRepairsSixtyPercentAtTheGate; ThreatFiveStartsTheCommanderAtRankTwo; ThreatIsCumulative; WinningAtThreatThreeOpensFour; ReachingSectorTwoOpensTheChorus.

**In play:** "Threat 4 Concord: lanes mine at half a node, and the gate only patched me to 60%. I took the jump lane at 9 hull just to stay ahead."

**Risk:** Five balance points tuned by a weak bot: aim for each level to cost the bot 2-4 wins in 40. Opening the Chorus sooner exposes its balance to more players, so land R1's retune first.

**Final check:** Right for the genre, but stacking five difficulty steps on an unbalanced base, tuned by a weak bot, is premature. T3 depends on R5. The NewRun signature change touches MenuScreen, RunBot, every sim and the tests. Exception, worth doing now: open the Chorus at Sector 2 (MenuScreen.cs:151 currently checks Profile.Wins == 0; Unlocks.Met already has 'sector2'). That is about an hour.

## Considered and dropped

- **C5**: Merged into R4 (crits and heat as one 'rules you can read' pass); the critics agreed it is too small to stand alone.
- **C8**: Trimmed and merged into R7: debrief plus 'Lost at' line share the event reading and killer credit with the Log; Records page and Replay seed deferred until Threat exists.
- **C10**: Deferred: first-sight cards should be written after the status list settles (R4, R5 and any Ionised/Snared change), or they are written twice. Revisit as the last battle item.
- **C14 (dock orders)**: The three-way gate order had a dominant pick (Overhaul) per two critics; kept only the cheap parts (repair 70%, rebuild any ship) as R14.
- **C16**: Cut for scope: killer credit moved into R7 and loss order into R13; naming, renaming, honours and the Memorial are the largest UI surface on the list for a solo developer. Revisit renaming once R13 lands.
- **C19**: Mostly writing (30 events) with a hidden-counter Broadcast thread; lower core-gameplay value per day than the 14 kept. The cheap part (MinSector/MaxSector plus UpgradeFitted/RankUp outcomes) is a good follow-up content drop.
- **C20**: Relic/gun locking shrinks variety for new players (all three critics); the one sharp piece, opening the Chorus on reaching Sector 2 or beating a Chorus fleet, is folded into R9.
- **C21**: Two critics scored it 4 and called it invisible to players with save-migration risk; the cheap half (field rewards stop offering modules) is folded into R10.
- **C22**: Hygiene with three balance effects; the Jammed cut is Kade's call (planned status from 5322dfc). Dead Retro/Brake/helm/Junk code removal folded into R4. Symmetric Ionised and Snared->Tether 1 can ride the R1 retune if Kade wants them.
- **C6 (full deployment step)**: Replaced by R6 (closer start plus encounter setups) on both critics' advice: it fixes the dead turn and adds per-fight variety without an extra step in ~15 fights a run.
- **missing: withdraw from a fight**: Already in the game: OpenOutcome.Withdrawal exists, RunRules.cs:1095-1110 applies a race penalty or Outpaced at a gate. The gap is that its turn limit is invisible, which R8 fixes.
- **missing: golden-seed regression test, OpenBot parity, sim metrics**: Process items rather than player features; folded where they bite (bot terms in R4/R5, boss-damage split and band target in R1). Kade should still add a per-faction fixed-seed FieldBattle test before R1.
- **missing: daily seeded run, session-length audit, hero-clip audit**: Marketing/meta work outside the 'lock the core' brief and not formed to the same standard; the run-length concern is worth measuring after R6 shortens openings.
- **missing: objective fights (hold a beacon, escort, break through)**: Promising but unformed (needs win conditions, AI and UI for each); worth a design pass after R1-R6 settle the base fight.
