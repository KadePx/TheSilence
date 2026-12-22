# CLAUDE.md

Guidance for Claude Code working in this repository.

## Project

The Silence Calls: a grimdark space roguelike (Slay the Spire structure, fleet management, turn-based combat on
an open field with abilities from ship modules). Unity 6 LTS, Universal 2D, pixel art. Solo developer. Design docs in `Docs/`;
`Docs/GameSpecification.md` is the source of truth for rules, `Docs/UnitySetupPlan.md` for architecture and
the sprint plan.

The title is **The Silence Calls** (renamed 2026-12-13: another game called The Silence is on Steam). The thing in the
story is still "the Silence", so story text keeps that name; only the title changes. The Unity product name, the repository
and the `Silence.*` namespaces stay as they are: the product name decides where saves are kept.

## Architecture rules

- `Silence.Core` is pure, deterministic C#: no `UnityEngine`, no `System.Random`, no floats in rules, no
  `DateTime`, no static mutable state. All randomness goes through `Silence.Core.Random.Pcg32` held in the
  battle or run state, so battles and whole runs can be replayed from a seed and a list of actions.
- Core has three parts: `Core/Open` (one fight), `Core/Battle` (the card and unit templates fights are built from) and `Core/Run` (the run loop: map, travel, rewards, events,
  shipyard, in `RunRules`; the saved state is `RunState`). The run rules live in Core, not Meta, so tests
  and balance sims can play whole runs headless (`RunBot`).
- `Core/Open` is the battle the game plays: no grid (`OpenBattle`; screen `View/OpenScreen`; `Core/Run/FieldBattle`
  builds one from a run). Same rules as the rest of Core: whole numbers only, `Pcg32`, events for the view.
- The hex battle is gone from the code (removed 2026-12-15); the `grid-final` tag is the game as it was on the grid.
  `Core/Battle` keeps what the field reads: card and unit templates, effects as data, `Terrain` and `BattleOutcome`.
- The view never mutates state. It sends an action to Core; Core applies it and emits events; the view
  animates those events. The same holds for the map: every click is a `RunRules` call.
- Dependencies flow Core <- Data <- View <- Meta <- Editor. Meta uses View's UI kit (`Ui`, `Skin`,
  `CardView`) and hands battles to the Battle scene through `BattleLauncher`. Tests reference Core and Data only.
- Content: cards and unit templates are code in Core (`PaperCards`, `PaperUnits`, and `ConcordCards`, `ConcordUnits`
  for the Concord's fleet and the Ascendancy as an enemy; their effects and AI are code). Encounters, events, modules, the reward pool, nemesis commanders, hail replies, relics and run tuning are JSON in
  `Assets/_Project/Data/Resources/Content/`, loaded by `Silence.Data.ContentLoader`. Each playable faction has its
  own four files (`run`, `encounters`, `events`, `nemeses`; the Concord's are prefixed `concord_`) and its own
  `RunContent`; `RunState.Faction` says which one a run uses. Names, voice and what differs between factions are in
  the `faction` block of its run file, not in code.
- Screens build their UI in code at runtime (no scene wiring). Scenes hold only a camera and a light; a
  `RuntimeInitializeOnLoadMethod` adds the right screen object by scene name.
- Sprites, fonts and sounds are looked up by name through `ArtLibrary` (`Resources/ArtLibrary.asset`).
  After adding art or audio run **Silence > Rebuild Art Library**; after adding a font, **Silence > Bake Fonts**.
- C# 9 (Unity's language level).

## Facings and arcs

- `Core/Hex` is left from the grid: encounters still place ships by `(col, row)` and the six facings
  `E, NE, NW, W, SW, SE` = screen angles `0, -60, -120, 180, 120, 60` with y down.
- Arcs: Fore within 30° of facing, Aft within 30° of the reverse, Port = ship's left, Starboard = right.
  A point exactly on 30° or 150° is in both arcs and the defender chooses (`Arcs.Of` returns both flags).

## Commands

- There is no .NET SDK on the dev machine and no `DotnetTests/` project: run tests through Unity.
- All EditMode tests, short summary: menu **Silence > Run Tests (summary)**, result in `Temp/test-summary.txt`.
  `Silence.Editor.TestSummary.RunOnly("FleetLogTests", ...)` runs only the named classes, for a quick check while working.
- All tests in batch mode (editor closed): `Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml`
- Rotate a sprite to a hex facing: `python Tools/rotsprite.py in.png out.png 60 <canvas>` (canvas = 1.25x the sprite; -60 for SE)
- Regenerate the placeholder sound effects: `python Tools/make_sfx.py`
- Regenerate the placeholder music loops: `python -P Tools/make_music.py` (four seamless WAV loops; `Music.Play(name)`)
- In Play Mode: F9 lets the bot play the current battle turn, F10 toggles the autopilot (whole runs).

- Balance numbers: evaluate `Tools/sim/field_sim.cs` in the editor (Unity pipeline `script_eval` with `file`, and a
  `--timeout` of 1800: it takes about 15 minutes). 40 bot runs per faction; the field's enemy tuning is
  `fieldEnemyDamagePercent` and `fieldEnemyHullPercent` in each run file. Writes `Temp/fieldsim-out.txt`.
  The bot is weak, so read trends, not absolutes.
- Race and nemesis numbers: `Tools/sim/race_nemesis_sim.cs` the same way (200 bot runs; nemesis fights by commander,
  jump lanes taken, mined lanes, where runs are lost). Writes `Temp/m3sim.txt`. Put `concord` in
  `Temp/sim-faction.txt` first to run it for the Concord.
- Text margins: in Play Mode on the Map scene after `Game.NewRun(seed, faction)`, evaluate `Tools/ui/ui_scan_map.cs`
  (opens every map dialog and lists labels tight to or crossing their frame, wrapped button labels and overlapping
  text). `Tools/ui/ui_scan_screen.cs` scans whatever screen is open (name in `%TEMP%/scanname.txt`; `menu` also opens
  the menu's pages, the Fleet Log empty and full, and every dossier). Results in `Temp/ui-scan.txt`.

## Art

- Every PixelLab generation is logged in `ArtSource/pixellab-log.csv` (job ID, candidate index, seed).
- Naming: `<faction>_<unit>_<facing>[_<variant>].png`, faction prefixes `asc`, `con`, `cho`; normal maps end `_n`.
- Faction palettes and prompts are in `Docs/FleetAndAssetPlan.md`.
- Art and audio are in Git LFS; keep PNGs out of `Docs/` (screenshots go in `ArtSource/Screenshots/`).
- Effect sheets from the PixelLab VFX workbench are square cells in rows; their layout JSON is in `ArtSource/`.

## Interface

- The UI is pixel art on the same grid as the sprites. The whole 1920x1080 layout scales by one factor, `Ui.Scale`:
  by default the exact fit for the screen (`Ui.FitScale`, "Fill screen" in Settings: 1.33x at 1440p, 2 at 4K), or
  a whole number only ("Pixel-perfect", `Ui.PixelScale`). Whatever is left over is letterboxed. Use `Ui.Scale`
  for anything that converts screen pixels to layout pixels; never scale a single card, plate or label on its own.
  The field battle fills any screen (`OpenScreen.Frame`, `Ui.ExtraX`/`ExtraY`); elsewhere the bars show the backdrop, dimmed
  (`PixelScaler.Dress`).
- Fonts are pixel fonts in `Assets/_Project/Fonts/Pixel`, baked as 1-bit bitmaps (16 px native): Pixel Operator
  (CC0) for headings (Bold), body (regular) and numbers (Mono), and the PixelLab Logo font (32 px) for the title.
  `Skin.AltFont = false` switches back to the older PixelLab fonts. `Ui.Label` snaps any requested size to a whole
  multiple of the native size (`Skin.Snap`; the heading font draws one step up, so 16 and 24 come out at 32).
  Pixel Operator covers printable ASCII plus the degree sign and a few typographic marks.
- Windows, boxes and buttons are the drawn kit (`Ui.DrawnKit`, on): riveted gunmetal plates from PixelLab
  (`Assets/_Project/Art/UI/Kit/ui2_*.png`, cut from the sheets in `ArtSource/UiKit` by `cut_kit.py`), 9-sliced in `Skin`.
  Each plate has a lit strip drawn apart from it, in the faction colour (`Ui.Tone`). Build panes with `Ui.Plate` (a window;
  inside a window or when small, a slab), `Ui.Well`, `Ui.Panel`, `Ui.Btn`, or on the battle screen `Ui.KitPane`; never draw an
  outline by hand. `Ui.Accent` marks a pane as picked (strip and metal take the colour), `Ui.Tint` gives the metal a cast
  (enemy red), `Ui.Strip` sets a strip's colour (a ship's state), `Skin.Select` is the frame for picked, hovered and ready things. Keep text 8 px clear of a pane's left edge.
  Rows that only show something stay flat, with no frame. With the art missing everything falls back to glass with a line.
- Bars, chips and sockets still come from the older kit in the same folder.
  Cards use `Art/UI/Cards/card_frame.png` (220x298) at 1:1.
- Every rules word has one colour and one explanation, in `Gloss` (`View/Tips.cs`). `Ui.Body` and `Ui.Stamp` colour
  those words and make them hoverable on their own; a label whose text is set later uses `Ui.Glossed` and
  `Gloss.Mark`. Icons, rows and buttons get `Tip.On(graphic, title, body)`. A new mechanic needs a `Gloss` term.
  What a relic or perk does in a fight is noted by Core (`OpenBattle.Activate`, `OpenActivation`) and shown by
  `View/OpenRelics.cs`; a new relic with an effect in battle needs its key there and in `RelicDef.Keepsake`.
  Green is hull, red damage and danger, orange heat, cyan shields, brass scrap, pink the race, gold relics, violet hazards.
- Play-test scripts set `Game.SaveFile = "silence_playtest.json"` first, so they never overwrite a real run.
- Popups share one shape (`Ui.PopHeader`, `Ui.PopClose`, `Ui.PopFooter`): kicker and title top left, the way out without
  acting (Back, Close, Cancel, Done, Leave) top right, actions bottom right with the main one last, and the popup only as
  tall as its content. Button labels stay on one line inside 14 px padding (`Ui.FitButtonLabel`).
- Popups answer the keyboard: `Ui.PopClose` takes Escape and `Ui.PopFooter`'s main button takes Enter; a numbered choice
  takes its digit (`Ui.Hotkey`). Comfort switches live in `SettingsPanel` (`Shake`, `Flash`, `ReduceMotion`): anything that
  shakes, flashes, or moves for show asks the one that fits. Nothing flashes faster than three times a second. Text the
  player has to read is `Skin.Dim` or brighter; `Skin.Faint` is for decoration.
- Keep screens quiet: nothing sits on screen permanently unless the player needs it every turn. Rules text goes
  behind Help, the battle log behind Log, detail on hover.

## Workflow

- Short feature branches, merged to `main` when they play. Every rule change gets a test.
