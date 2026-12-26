# The Silence Calls: hand-off

State of the game on 2026-12-26, for whoever picks it up next (a person or a new Claude session). Rules for working
in the code are in `CLAUDE.md`; this doc says what exists, where it stands, and what is next.

## 1. The game in one paragraph

A grimdark space roguelike with a Slay the Spire structure. You command a fleet that grows to six ships plus small craft
across a sector map: fight, take salvage, answer events, refit at shipyards, race rival factions and beat a boss at each
gate. Fights are turn-based on an open field (no grid): ships move freely, face one of eight headings, and fire abilities
that come from their fitted modules, with arcs (fore, aft, port, starboard), shields per side and heat. Three playable
factions: the **Ascendancy** (pale ceramic and gold empire), the **Concord** (patched alliance of colonies) and the
**Chorus** (alien-built ships). The thing at the end of the story is the Silence.

## 2. Where things are

| What | Where |
| --- | --- |
| Project | Unity 6 LTS (6000.6.10f1), Universal 2D; art and audio in Git LFS |
| Branch | `main`; `iso-prototype` was merged into it on 2026-12-26. Short feature branches, merged back when they play |
| Remotes | `origin` (push here, ask first) and `hub` (never push) |
| Rules of the game | `Docs/GameSpecification.md`; its combat and card chapters still describe the hex version, so for battles read the in-game Help |
| Architecture and sprint plan | `Docs/UnitySetupPlan.md` |
| Working rules for code | `CLAUDE.md` |
| Ships: what they do | `Docs/ShipRoster.md` |
| Ships: how they look (art prompts) | `Docs/ShipArtBrief.md` |
| Combat plan and play feedback | `Docs/CombatPassPlan.md` |
| Content expansion state | `Docs/ContentExpansionPlan.md`, section 14 |
| Fleet and asset plan, faction palettes | `Docs/FleetAndAssetPlan.md`, `Docs/FleetExpansionPlan.md` |
| Art still to make, and what is already drawn | `Docs/PixelLabPlan.md` |
| UI reviews | `Docs/UiReview.md`, `Docs/TooltipAudit.md` |
| Art generation log | `ArtSource/pixellab-log.csv` |

## 3. Code layout

- `Scripts/Core` (pure C#, deterministic, `Pcg32` only, no floats in rules):
  - `Open/`: the field battle (`OpenBattle`), the only battle the game plays.
  - `Battle/`: card and unit templates (`PaperCards`, `PaperUnits`, `ConcordCards`, `ConcordUnits`), effects as data.
  - `Run/`: the run loop (`RunRules`, `RunState`, `FieldBattle`, `RunBot`).
  - `Hex/`: only facings and placement left from the grid.
- `Scripts/Data`: JSON loader (`ContentLoader`) and `ArtLibrary`.
- `Scripts/View`: UI kit (`Ui`, `Skin`, `Tips`, `CardView`) and the battle screen `OpenScreen`.
- `Scripts/Meta`: `Game` (session, save), menu, map and all its dialogs, autopilot.
- `Editor`: art library rebuild, font bake, test summary, `PlayFromBoot`.
- Content JSON: `Data/Resources/Content/`, four files per faction (`run`, `encounters`, `events`, `nemeses`;
  Concord prefixed `concord_`, Chorus `chorus_`).
- 83 scripts in the game and 51 test files.

The hex battle was deleted on 2026-12-15 (commit 9378747); tag `grid-final` holds the game as it was on the grid.

## 4. What works

- Full runs for all three factions: four sectors, map, events, shipyards, hangar, council, edicts, nemesis commanders,
  a race with rival factions, bosses at the gates, endings.
- Field combat with free movement, arcs, shields, heat and redline, small craft, terrain, hazards, varied openings
  (pincer, ambush, convoy).
- Rewards: spoils shown before routing (Arms, Upgrade, Salvage), relics that fit the fleet.
- Enemy turns speed up (1x to 3x, Space for 4x), a plain-language battle Log (L), a cause of loss after a defeat.
- Ship art: 16 directions for 32 ships, so that turns look smooth (Codex studio set, commit 3b0e90f; old drawings in `ArtSource/ShipsBeforeCodex`).
- New since 2026-12-17: an opening film; animated travel, events and rewards; a look and sounds of its own for each faction; a
  yard with the ships in berths; relics and perks that show when they act; a Fleet Log with a dossier for each commander; a
  picture for every event and an icon for every weapon and system; a first build for testers.
- Balance, 200 bot runs a faction (2026-12-22; the bot is weak, so read trends): Ascendancy 68% won, Concord 56%, Chorus 73%.
  The hardest point is the Concord's first gate, where the Inquisitor ended 57 of its 200 runs.
- Tests: 695 pass, 1 skipped (2026-12-26, on a clean copy of `main`).

## 5. Not in git

Never commit `UniversalRP.asset`, `UniversalRenderPipelineGlobalSettings.asset` or `UnityConnectSettings.asset`: the editor and
the builds rewrite them, and nobody chose those values.

Only on Kade's PC:

- `ArtSource/NewShips/picks/`: 33 drawings of ships and bosses.
- `ArtSource/GenRef/`: references and prompts, and in `picked/` the 11 new ships Kade chose (Needle, Sentence-Bearer, Cordon,
  Penitent Pyre, Reliquary, Tender-Tug, Bombard, Council Ark, Tremolo, Thrall, Requiem). Its `pixellab_queue.md` is replaced by
  `Docs/PixelLabPlan.md`.
- Screenshots, trailer material and tabled experiments in `ArtSource/` and `Tools/`.

## 6. What is left

- **First testers:** the build was made on 2026-12-25. Rebuild it if the game changes before it goes out.
- **Ships and bosses:** they are drawn, so do not generate them again. `Docs/PixelLabPlan.md` says which can go into the game as
  they are, which have to be turned to 16 directions first, and the two that have no drawing.
- **Other art:** portraits, backdrops and small craft, in the stages of the same plan. Sounds and music are placeholders.
- **Design:** the look of the Silence is still open (stage 4 of the same plan). What was left out of the content expansion, and
  why, is at the end of `Docs/ContentExpansionPlan.md`.
- **Game specification:** its combat and card chapters still describe the hex version.
- **Steam:** the title is The Silence Calls (renamed because another game is called The Silence); store page and
  Steamworks are not started.

## 7. Rules to keep

- Nothing may read as Star Wars. The Ascendancy is pale ceramic, gold seams and cyan, never gothic or Warhammer.
  The Chorus are alien-built ships, not creatures.
- The view never changes state: it sends an action to Core and animates the events.
- Every rule change gets a test. Play-tests use `Game.SaveFile = "silence_playtest.json"`.
- UI: pixel kit only (`Ui.Plate`, `Ui.Btn` and the rest), one global scale, quiet screens, every rules word in `Gloss`.
- Ask before every push; never force-push; never stash, reset or switch branches under someone else's work.

## 8. Tools and accounts

- PixelLab (Tier 1: 2,000 generations a month, no sounds or music): 1,800 left until 2027-01-26.
- No .NET SDK on the machine: tests run inside Unity. Balance sims: `Tools/sim/field_sim.cs` (about 15 minutes).
- F9 lets the bot play a turn and F10 the whole run, in the editor and in development builds.
- Tabled experiments, not in the game: local 3D generation (`Tools/gen3d`) and voxel ships (`Tools/vox`, only on
  Kade's PC).
