# Tooltip and rules-text audit

Kade's ask: every tooltip clear and direct. Two passes, both against the field game's code (the hex battle is ignored):
the glossary (`Gloss` terms in `View/Tips.cs`) and everything else. Line numbers are as of `2d3421f`; other branches
merged the same night move them, so search for the quoted text.

## Done: the glossary

Rewritten in `View/Tips.cs`: race, jump, mines, hull, officer, relic, elite, hazard, expend, guard, marked, crit,
shields, synapse, evading, command, actions, heat, speed. New term: **Rests** (ability and order cooldowns; "REST 2" on a
slot means ready again in 2 turns). Factual fixes among them:

- race: rivals move 0.8 to 1 node a jump, and also gain on long battles (past 12 turns, +0.4), stand-offs (+1) and
  slipping past the commander (+0.3); the gate is reinforced when the rival is level with you, not only ahead.
- jump: 4 hull a ship. elite: one more salvage pick and a captured hull, not "one more ability".
- relic: gates offer three. officer: Concord only; wounds land when the battle ends; gates and events heal too.
- hazard: dense field rock blocks moves, nothing can be run into. expend: always optional.
- guard: fires after the enemy has moved, at an enemy in arc and range (not "the first to enter").
- marked: craft follow only this turn's mark. shields: none come back in an ion storm or while Ionised.
- synapse: within 12 spans of your own flagship; enemies have none.

## Code bugs found (not wording)

- Officer Nessa Idowu (+1 craft damage) does nothing on the field: `FieldBattle.cs` never applies `CraftBonus`.
- A rare ship killed in a gate fight pays no bounty: the gate win returns before the bounty (`RunRules.cs` ~1060-1075).
- The nemesis "craft" refit (their darts do 1 less) is never applied on the field.
- `OpenBattle.Junk` is filled on crits but never read.
- The Breaker's Yard prototype adds every fleet order twice (`OpenContent.cs` ~326): now shows duplicate order slots.

## To apply: everything else


Scope: `View/OpenScreen.cs`, other `View/*.cs` (not the hex battle, not the `Terms` array), `Meta/*.cs`,
`Core/Open/OpenContent.cs`, `Core/Run/FieldBattle.cs`, `Data/Resources/Content/*.json`.
Paths below are relative to `Assets/_Project/Scripts/` unless they start with `Data/`.

Canonical words used in the proposals (from the glossary): **side** = where a hit lands, shields and armor live on
sides; **arc** = where a weapon can fire. **span**, **action**, **command**, **rests**, **hull**, **shields**,
**armor**, **heat**, **scrap**.

## Factually wrong

| Location | Current | Proposed | Evidence |
|---|---|---|---|
| `View/OpenScreen.cs:3612` (Help) | "Fleet orders. Three a turn from the fleet's orders deck, paid with command: Concentrate Fire, Hold the Line, Rally, Overcharge, Emergency Burn." | "Fleet orders. Paid with command, 3 a turn. Every order the fleet has is on the bar each turn and rests after use. Every fleet has Concentrate Fire, Hold the Line, Rally and Emergency Burn; others are won." | Orders are no longer dealt: `Core/Open/OpenBattle.cs:344` ("every one is there every turn ... rests after use"), `:842` (`card.Wait = card.Cooldown + 1`). Overcharge is not a standing order: `Core/Run/FieldBattle.cs:579` |
| `Meta/MapHangar.cs:454` (Fleet orders tip) | "Dealt each turn and paid with command. Concentrate fire, hold the line, rally and an emergency burn are always in the deck." | "Every order is ready each turn, paid with command, and rests after use. Concentrate Fire, Hold the Line, Rally and Emergency Burn are always there." | Same as above; `Core/Run/FieldBattle.cs:579` |
| `Meta/MapFleet.cs:68` (orders note) | "Dealt each turn and paid with command. Concentrate fire, hold the line, rally and an emergency burn are always in the deck." | Same as the row above. | Same as above |
| `View/OpenScreen.cs:3620` (Help, Breaches/marks/flak) | "...a picket whose flak takes one of your salvoes a turn and hits your craft within 5 spans." | "...a picket whose flak takes one of your salvoes a turn and hits your craft within 4 spans." | `Core/Run/FieldBattle.cs:177` (`picket.FlakReach = 4 * OpenMath.Span`) |
| `View/OpenScreen.cs:3615` (Help, Missiles) | "...flies 10 spans each time your turn ends until it hits." | "...flies its speed, 8 to 12 spans, each time your turn ends until it hits (the card says how far)." | Seeker Salvo `Speed = 12000` (`Core/Open/OpenContent.cs:181`), Cluster Torpedo `Speed = 8000` (`:188`), enemy torpedoes 8000 (`Core/Run/FieldBattle.cs:378`) |
| `View/OpenScreen.cs:3611` (Help, Actions) | "...and 2 actions a turn (Long Promise 3)." | "...and 2 actions a turn (the flagship 3)." | Any faction's flagship gets 3: `Core/Run/FieldBattle.cs:94`. The Long Promise is only the Concord's |
| `Core/Open/OpenContent.cs:248` Vent Plasma, and `Core/Run/FieldBattle.cs:529`, `:679` | "Remove 3 Heat." | "Remove 3 Heat and put out any fire on this ship." | Vent also clears Burning: `Core/Open/OpenBattle.cs:967` |
| `Core/Open/OpenContent.cs:254` Patch Crews, and `Core/Run/FieldBattle.cs:531`, `:680`, `:681` | "Mend 4 hull on every ship of yours within 8 spans. Rests two turns." | "Mend 4 hull on this ship and every ship of yours within 8 spans, put out their fires and close their breaches. Rests 2 turns." | Repair also sets `Burning = 0` and clears `Breached`: `Core/Open/OpenBattle.cs:982-983` |
| `Core/Open/OpenContent.cs:133`, `:140`, `:154` (Ion Cannon, Ion Lance, Storm Coil) and `Core/Run/FieldBattle.cs:546` | "No hull damage: takes 6 shields off the side it hits, and the target is Ionised 2." | "No hull damage. Strips up to 6 shields from the side it hits; if it strips any, the target is Ionised 2." | Ionised only when shields were taken: `Core/Open/OpenBattle.cs:1510` (`r.Absorbed > 0 ? ... : 0`); strip is capped by the shields there: `:1450` |
| `Data/.../nemeses.json:254+` (and `concord_`, `chorus_`) relic Ash Seals | "Burning and Ionised set on your ships are 1 smaller." | "Burning, Ionised and Corroded set on your ships are 1 smaller." | The ward also cuts acid: `Core/Open/OpenBattle.cs:1504` (`weapon.Stacks - ward` for Acid) |
| `Data/.../concord_run.json` officer Nessa Idowu (also `chorus_run.json`) | "Your gunships deal +1 with every attack." | Either apply it on the field, or say "Hex battles only" (bug, not wording). | Field battle never reads `CraftBonus`: applied only in hex builder `Core/Run/RunRules.cs:701`; `FieldBattle.cs` applies `ShieldBonus` (105), `WeaponBonus` (239), `RepairBonus` (240), `FirstTurnDraw` (74) only |
| `Data/.../run.json` module Armored Plating | "Layered ceramic over the drive. Hull +8, max Speed -1, Hold the Line." | "Layered ceramic over the drive. Hull +8, speed -2 spans. Hold the Line." | Field doubles module speed: `Core/Run/FieldBattle.cs:101` (`s.MaxSpeed += m.MaxSpeed * 2`) |
| `Data/.../concord_run.json` module Salvage Plating | "Hull +8, Speed -1" | "Hull +8, speed -2 spans. Hold the Line." | Same, `Core/Run/FieldBattle.cs:101` |
| `Data/.../concord_run.json` module Ion Projector | "Strips shields, slows repairs" | "Strips shields and stops them coming back. Ion Cannon." | Ionised stops shield regen, not repairs: `Core/Open/OpenBattle.cs:1265`; hull repair is untouched (`:978-988`) |
| `Data/.../events.json` black_market choice 3 `tag` | "+30 scrap" | "Sell 2 darts: +30 scrap" (or delete the field, see Events) | Outcomes are `Darts -2, Scrap 30`. The tag is not shown in game (the summary is built from outcomes, `Meta/MapDialogs.cs:201-205`), so this is dead but wrong data |
| `View/OpenScreen.cs:3222` (critical flash) | "Critical on {ship}." (when not an engine hit) | "Critical on {ship}: its {side} armor is breached, 0 until repaired." (only when it had armor there and was not breached; else keep "Critical on {ship}.") | A critical breaches the side: `Core/Open/OpenBattle.cs:1347-1351`. The flash says nothing about it |
| `Meta/MapScreen.cs:203-204` (module tip, every new run is a field run) | "Gives the deck: X, Y.\n\nA shipyard can refit this slot with another module: the old one's cards leave the deck and the new one's join it." | Field: "Gives: X, Y.\n\nA shipyard can refit this slot: the old module's abilities leave the ship, the new one's join it." (keep the old text for `!run.Field`) | Field runs have no deck; the yard text already branches: `Meta/MapDialogs.cs:411` |

## View/OpenScreen.cs

| Location | Current text | Proposed text | Why |
|---|---|---|---|
| 1958 Move tip | "Click inside the ring round the ship to move it there now, in a straight line, or press there and drag to pick which way it faces as well. It may move more than once until it has gone {N} spans. It ends facing the way it went and can turn up to {F} deg from that: drag, click which way, click the ship again, or press A and D. The amber rings are how far each Burn its actions can pay for would take it; Hard About and Come About let it turn further." | "Click in the ring to move there; drag to set the facing too. {N} spans this turn, in as many moves as you like. It can then turn up to {F} deg (A and D). Amber rings: how far each Burn would take it." | too long (5 clauses) |
| 1979 Shields tip | "Each side of the ship has its own shields. A hit takes them off the side that faces the shooter, and each side gets 1 back a turn. On the table they are the cyan arcs round the base: one line per point." | "Each side has its own shields. A hit takes them off the side facing the shooter. Each side gets 1 back at the start of your turn. Cyan lines round the base, one per point." | says when; shorter |
| 1980 Armor tip | "After shields, the armor of the side that is hit takes that much off the damage, every hit. Brace and Hold the Line add to every side until your next turn." | "After shields, the armor of the side hit takes that much off every hit. Lances ignore it. Brace and Hold the Line add to every side until your next turn." | missing lance rule |
| 2006 Mine how-it-works | "The mine drops behind the ship, the way it faces away from. Craft are too small to set it off. Flak sweeps it." | "Dropped astern. Craft do not set it off. Flak destroys it." | unclear phrasing |
| 2016 Guard how-it-works | "Ends this ship's turn. In the enemy's move it fires at the first enemy to enter its arcs, and meets salvos." | "Ends this ship's turn. Until your next turn it fires once: at the first enemy that moves into its arc and range, or at a salvo aimed at it." | "meets salvos" vague; says when; "once" |
| 2020 Turn how-it-works | "Steer the course first: the ship turns toward it, on the spot, as far as this allows. The fan then turns with it." | "Use it before or after moving: the fan of headings this ship can face widens this turn." | unclear; reads like the old helm/course model |
| 2022-2023 Burn/Brake how-it-works | "Hover it to see where it takes the ship." | "The white ring shows how far the ship could move with it." | vague |
| 2097 / 2128 advice | "on guard: it fires at the first enemy that moves into its arcs." | "on guard: it fires at the first enemy that moves into its arc, or shoots down a salvo aimed at it." | incomplete; matches Guard card |
| 2115-2116 target hint | "... Esc to cancel." | "... Esc to put it back." | inconsistent with 2113 and 2077 ("Esc puts it back") |
| 2120 enemy hint | "{Name}: {d} dmg, {arc}, range {r}." per weapon | Add per weapon type: " Ignores armor." for lances, " Burning {n} past shields." for plasma, " Strips shields, Ionised {n}." for ion; missiles: " Flies {speed} spans a turn." | unclear: the hint omits what makes the gun dangerous |
| 1678 EnemyPlate | "Moves {N} spans a turn" | "Speed {N} spans" | glossary term is Speed |
| 1679 EnemyPlate weapons | "{Name}: {d} dmg, {arc}, range {r}" | add " ignores armor" for lances (as above) | unclear |
| 3164 hit flash | "...: -{n} hull, shields took {a}, armor took {b}" | "...: -{n} hull ({a} to shields, {b} to armor)" | shorter; optional |
| 3236 break-off flash | "{ship} breaks off with {n} hull left. They will be back." | keep, but add the rank: "...They will be back at rank {r+1}." | optional; says what it means |
| 3610 Help intro | "Ships stand on round bases anywhere on the field and face one of eight headings." | keep | (checked: `OpenMath.HeadingStep = 45`) |
| 3613 Help, Moving | (6 sentences) | "Moving. The ring round each ship is how far it can still move this turn: its speed in spans. Click inside it and the ship goes there in a straight line, as many times as the ring allows. Wrecks, enemy ships and the edge block it; it passes your own ships but cannot stop on them. Amber rings: how far each Burn would take it. Click out there to burn (Shift-click: no question)." | too long |
| 3618 Help, The enemy | "...it goes there whatever you do, then turns to face." | "...it goes there whatever you do (unless Hushed or Snared), then turns to face." | incomplete for Chorus runs |
| 3621 Help, Ordnance | "A Mine ... hits every ship near it." | "A Mine ... does its damage to every ship within 3 spans, yours too." | vague where a number exists |
| 3629 Ask before burns tip | "A move past the ring needs a Burn first. On: you are asked each time. Off: it burns without asking. Shift-click always burns without asking." | keep | fine |
| 3432 prototype dialog / `OpenContent.BreakersYard` | `AddOrder` is called twice per order (`Core/Open/OpenContent.cs:326`) | add each order once | with always-ready orders the prototype shows two identical buttons per order |

## Core/Open/OpenContent.cs

| Location | Current text | Proposed text | Why |
|---|---|---|---|
| 81 Retro Burn | "Speed -2 past the helm's limit." | "Slow by 2 more this turn." (or delete: no field card maps to it) | unclear; helm language is from the drift model |
| 87 Hard About | "Turn up to 90 deg further this turn: with most hulls, face any way. Once a turn." | "Turn up to 90 deg further this turn. Once a turn." | "most hulls" vague; the fan shows it |
| 99 Brace (also `FieldBattle.cs:530`) | "+2 armor on every arc until your next turn." | "+2 armor on every side until your next turn." | inconsistent term (arc = weapon arc) |
| 105 Guard | "Spend the actions left: fire the heaviest gun that has not fired this turn at the first enemy that moves into its arc, or shoot down a salvo aimed at this ship." | "Spend all actions left. Until your next turn, once: your heaviest unfired gun fires at the first enemy that moves into its arc, or the ship shoots down a salvo aimed at it." | says when and "once" |
| 126, 147 Plasma Projector / Battery, 203/210/217 Acid | "Past its shields, the target is Burning 2." | "If any damage gets past its shields, the target is Burning 2." | "Past its shields" reads as a range |
| 133/140/154 ion | see Factually wrong | | |
| 161, 175, 182, 189 missiles | "Flies 10 a turn" / "flies 12 a turn" / "Flies 8 a turn" | "Flies 10 spans a turn" etc. | unit missing |
| 236 Spore Pod | "Burst a spore cloud 6 spans across on an enemy within 12 spans. For 2 turns no gun sees into, out of or through it, and every ship in it is Corroded 1 at the start of each of your turns. +1 Heat. Rests 2 turns." | "A spore cloud 6 spans across on an enemy within 12 spans, for 2 turns: no gun fires into, out of or through it, and every ship in it, yours too, is Corroded 1 as your turn begins. +1 Heat. Rests 2 turns." | your ships are hit too (`OpenBattle.cs:1284` has no side check); shorter |
| 242 Ring Shield (also `FieldBattle.cs:528`, `:678`) | "+3 shields until your next turn. Rests a turn." | "+3 shields on every side until your next turn. Rests a turn." | which side is unclear |
| 248 Vent Plasma | see Factually wrong | | |
| 254 Patch Crews | see Factually wrong; also "Rests two turns" | "Rests 2 turns" | inconsistent with every other card ("Rests 2 turns") |
| 265 Concentrate Fire | "An enemy is Marked 4: each of the next 4 hits on it does 1 more. Your craft fly at it this turn. Rests a turn." | keep | clear, correct |
| 271 Flak Lattice | "Flak: 3 dmg to every enemy craft within 6 spans, and every salvo there is shot down. +1 Heat. Rests a turn." | "3 dmg to every enemy craft within 6 spans; every enemy salvo and mine there is destroyed. +1 Heat. Rests a turn." | mines are swept too (`OpenBattle.cs:432`: all `Missiles`, mines included) |
| 277 Hold the Line | "Every ship of yours: +2 armor on every arc until your next turn." | "Every ship of yours: +2 armor on every side until your next turn." | arc vs side |
| 289 Overcharge | "One ship of yours: its next weapon does +3." | "One ship of yours: the next weapon it fires does +3, this fight." | says when (bonus carries over turns: not reset in `BeginPlayerTurn`, `OpenBattle.cs:1131-1152`) |
| 9-10 class summary (not shown in game) | "the fleet has a small deck of orders" | "the fleet's orders, always ready, paid with command" | stale comment; same at `OpenBattle.cs` EndTurn summary "a new hand is drawn" |

## Core/Run/FieldBattle.cs

| Location | Current text | Proposed text | Why |
|---|---|---|---|
| 524 PlainText rests | " Rests two turns." | " Rests 2 turns." | inconsistent with `OpenContent.Rests` and `GunText` |
| 528 Shields | "+{n} shields until your next turn." | "+{n} shields on every side until your next turn." | unclear |
| 529 Vent | "Remove {n} Heat." | "Remove {n} Heat and put out any fire on this ship." | see Factually wrong |
| 530 Brace | "...armor on every arc..." | "...armor on every side..." | term |
| 531 Repair | "Mend {n} hull on this ship and every ship of yours within {r} spans." | "...within {r} spans, and put out their fires and close their breaches." | incomplete |
| 532 Flak | "...every salvo there is shot down." | "...every enemy salvo and mine there is destroyed." | incomplete |
| 544-547 GunText ion | see Factually wrong | | |
| 547, 549 plasma/acid | "Past its shields, the target is ..." | "If any damage gets past its shields, the target is ..." | unclear |
| 553, 695 missile | "Flies {s} a turn" | "Flies {s} spans a turn" | unit |
| 556, 667 expend | "Expend {n} Ordinals: ..." | "Expend {n} {CrewName}: ..." | hard-coded faction word (only Ascendancy cards expend today, so low priority) |
| 680 RepairEffect | "Mend {n} hull on this ship and any ship of yours within 3 spans. Rests two turns." | "Mend {n} hull on this ship and every ship of yours within 3 spans. Rests 2 turns." | "any" reads as one ship; code mends all (`OpenBattle.cs:978`) |
| 681 RepairFleetEffect | "...Rests two turns." | "...Rests 2 turns." (plus fires/breaches) | term |
| 674 Launch | "Launch {n} craft from the hangar beside this ship (at most 4 out). They fly at the nearest enemy, or the marked one, when the turn ends." | "Launch {n} craft beside this ship (4 out at most). When the turn ends they attack the marked enemy, or the nearest." | shorter; marked first, which is the rule |

## View/FieldCoach.cs

| Location | Current text | Proposed text | Why |
|---|---|---|---|
| 49 | "...Guns bear by facing, and most ships have no armor aft." | "...Guns fire into arcs set by the facing, and most ships are weakest aft." | several player hulls have 1 aft armor (`OpenContent.cs:19`, `:26`) |
| 67 | "...Actions you did not spend can go on Guard first." | keep | fine |

## Meta/MapHangar.cs

| Location | Current text | Proposed text | Why |
|---|---|---|---|
| 172 Shields | "{n} in each arc. They take a hit before the hull does, and come back each turn." | "{n} on each side. They take damage before armor and hull; each side gets 1 back a turn." | arc vs side; "come back" vague (1 per turn) |
| 175 Speed | "How far the ship can move in a turn." | "Spans the ship can move each turn: the size of its move ring." | missing unit |
| 178 Armor | "Taken off each hit on the hull, by the side it lands on. Keep the strong side toward the guns." | "Takes that much off every hit past the shields, on the side hit. Lances ignore it. Keep the strong side toward the guns." | missing lance rule |
| 251, 444 (also `MapFleet.cs:191`) | "... Up to Mk III; shipyards and salvage sell upgrades." | "... Up to Mk III; buy upgrades at shipyards or take them from salvage." | salvage does not sell |
| 454 | see Factually wrong | | |
| 460 order row | "{cost} CMD" | "{cost} COMMAND" | abbreviation for a glossary word |

## Meta/MapFleet.cs

| Location | Current text | Proposed text | Why |
|---|---|---|---|
| 68 | see Factually wrong | | |
| 191 | see MapHangar 251 | | |

## Meta/MapScreen.cs

| Location | Current text | Proposed text | Why |
|---|---|---|---|
| 203-204 module tip | see Factually wrong | | |
| 306 Event | "Something in the dark. A choice, not a fight - usually." | "A choice. Some choices start a fight." | vague |
| 307 Shipyard | "... Every service costs time." | "... Each service bought: rivals gain {delay} node." | number exists (`shipyardDelayPerPurchase`) |
| 330 Boss | "...Running out the clock here loses the race." | "...Fail to win in {TurnLimit} turns and the rivals pass you: the run ends." | vague; rule is `RunRules.cs:1034-1039` |
| 393 jump note | "...every ship loses {n} hull, the rivals move once." | keep | fine |

## Meta/MapDialogs.cs

| Location | Current text | Proposed text | Why |
|---|---|---|---|
| 222 event summary | "Expend {n} {crew}" | "Lose {n} {crew}" | inconsistent term: Expend is the battle cost on an ability |
| 239 | "Removes up to {n} junk cards" | (hide in field runs) | field runs have no junk |
| 333 | "Takes no dock time." | "Costs no time." | one word per concept (time) |

## Meta/MapStory.cs

| Location | Current text | Proposed text | Why |
|---|---|---|---|
| 38 Race | "...Fall a node behind and they mine the lanes." | "...Fall a full node behind the {rival} and it mines the lanes: {n} hull a ship per jump." | only the rival mines (`RunRules.cs:549`); number exists |
| 39 Hunted | "...Their ship breaks off when it is hurt, and comes back knowing how you fight." | "...Their ship breaks off at {flee}% hull and comes back a rank higher, refitted against you." | vague; number exists (`nemesisFleePercent` 40) |

## Meta/MapCouncil.cs, MapEdict.cs, MapNemesis.cs, MenuScreen.cs

| Location | Current text | Proposed text | Why |
|---|---|---|---|
| `MapCouncil.cs:37` | "...A critical hit on the flagship wounds one officer." | "...Each critical hit on the flagship wounds one officer; losing it wounds all." | incomplete (`RunRules.cs:1004`) |
| `MenuScreen.cs:334` Scale | "Fill screen draws everything as large as the screen allows, so text is bigger on screens between 1080p and 4K, with slightly uneven pixels. Pixel-perfect keeps every pixel even, which can leave everything smaller." | "Fill screen: as large as the screen allows, pixels slightly uneven. Pixel-perfect: every pixel even, everything may be smaller." | too long |

## Data: relics (`nemeses.json`, `concord_nemeses.json`, `chorus_nemeses.json`)

| Relic | Current text | Proposed text | Why |
|---|---|---|---|
| Reef Charts | "Both rival fleets move a little slower on every jump." | "Both rival fleets gain 0.1 node less on every jump." | vague (`rivalRate -1`, units of 0.1 node: `RunRules.cs:609-611`) |
| Ash Seals | see Factually wrong | | |
| Aegis Lattice (also officer Sunniva Vance) | "Flagship shields +1 on every arc." | "Flagship shields +1 on every side." | arc vs side |
| Gunnery Tables | "Your focus fire does 1 more." | "Your focus fire does 1 more: +2 on each hit after the first on a ship in a turn." | unclear |
| Boarding Sights | "Your guns do 1 more at point blank." | "Your guns do 1 more at point blank (+3 in all)." | optional clarity |
| Pyre Charge | "When a Burning enemy is destroyed, enemies within 3 spans are Burning 2." | "When a Burning enemy is destroyed, every enemy within 3 spans of it gains Burning 2." | "are" reads as a set value; code adds (`OpenBattle.cs:1690`) |
| Spotting Arc | "Your ion hits leave the target Marked 1: the next hit on it does 1 more." | keep | correct |
| Rask's Recall Beacon / Rell's Vat Key | "The hangar holds 2 more darts / gunships." | keep | fine |

## Data: modules (`run.json`, `concord_run.json`, `chorus_run.json`)

| Module | Current text | Proposed text | Why |
|---|---|---|---|
| Armored Plating, Salvage Plating, Ion Projector | see Factually wrong | | |
| Synapse Crown (chorus) | "The crown the Chorus sings through. Song Pulse." | "The crown the Chorus sings through. Heat cap +1. Song Pulse." | omits `heatCap 1` |
| Tendril Mass (chorus) | "Membranes that harden when struck. Membrane." | "Membranes that harden when struck. Shields +1. Membrane." | omits `shields 1` |
| Ichor Vesicles (chorus) | "Sacs of ichor that close wounds. Ichor Glands." | "Sacs of ichor that close wounds. Hull +4. Ichor Glands." | omits `hull 4` |
| Concord: Mass Driver, Survey Prow, Gun Ring, Flight Decks, Missile Racks, Drone Bay, Cutting Beam | "Heat cap -1" / "Scans and spotting" / "Hits everything close" / "Gunship wings" / "Heat cap +1" / "Mends the whole fleet" / "Heat cap -1" | Same shape as the Ascendancy ones: stats, then what it gives, e.g. "Heat cap -1. Two Mass Drivers." / "Mends the whole fleet. Patch Crews." | inconsistent with the other factions; tip then lists the cards anyway |
| Plasma Thrower (concord) | "Sets them burning. Short reach" | "Sets them Burning, at short range. Plasma Projector and Deck Guns." | fragment |

## Data: officers (`concord_run.json`, `chorus_run.json`)

| Officer | Current text | Proposed text | Why |
|---|---|---|---|
| Nessa Idowu | see Factually wrong | | |
| Orla Teague | "Every repair mends 2 more hull." | "Every Repair ability mends 2 more hull." | field applies it to Repair abilities only (`FieldBattle.cs:240`) |
| Sunniva Vance | "...on every arc." | "...on every side." | term |

## Data: events (worst few)

The `tag` field on every event choice is never shown: the button and its tooltip are built from the outcomes
(`Meta/MapDialogs.cs:201-206`). Several tags are wrong or incomplete; delete the field or regenerate it.

| Location | Current tag | Outcomes | Why |
|---|---|---|---|
| `events.json` black_market #3 | "+30 scrap" | Darts -2, Scrap +30 | WRONG (dead data) |
| `events.json` derelict #1, `concord_events.json` derelict #1 | "Expend 4 Ordinals" / "Expend 3 crew" | also AddCard | incomplete |
| `*` antecessor_marker #1, black_market #1 | "Expend 3 ..." / "Pay 45 scrap" | also GainRelic | incomplete |
| `concord_events.json` tithe_convoy #1 | "Battle" | also Approval +1 | incomplete |
| `chorus_events.json` (most) | "Biomass, hull", "Motes", "Hull" | have numbers | vague |

## Count per file

| File | Entries (incl. factually wrong) |
|---|---|
| View/OpenScreen.cs | 22 (6 wrong) |
| Core/Open/OpenContent.cs | 17 (3 wrong) |
| Core/Run/FieldBattle.cs | 13 (shares 3 wrong with OpenContent) |
| View/FieldCoach.cs | 1 |
| Meta/MapHangar.cs | 6 (1 wrong) |
| Meta/MapFleet.cs | 2 (1 wrong) |
| Meta/MapScreen.cs | 4 (1 wrong) |
| Meta/MapDialogs.cs | 3 |
| Meta/MapStory.cs | 2 |
| Meta/MapCouncil.cs, MenuScreen.cs | 2 |
| Data relics | 7 (1 wrong) |
| Data modules | 7 (3 wrong) |
| Data officers | 3 (1 wrong) |
| Data events | 5 (1 wrong, dead field) |
| **Total** | **~94** (17 rows in Factually wrong) |
