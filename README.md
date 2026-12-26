# The Silence Calls

A grimdark space roguelike for PC. Every receiver on the frontier hears the same thing at the same moment: four seconds of
nothing, shaped like a voice. Three civilisations set out to reach whatever sent it. You command one of their fleets.

- **The run:** three sectors and the Approach, each a branching map. Fight, take salvage, answer events, refit at shipyards
  and beat the boss that holds each gate, while two rival fleets race you to the Silence.
- **The fleets:** three to play, each with its own ships, events and commanders. The Ascendancy spends its crews to hit
  harder, the Concord puts its choices to a vote, and the Chorus regrows and feeds on what it breaks.
- **The battles:** turn-based on an open field, with no grid. Your fleet grows to six ships and their small craft. A ship's
  abilities come from the modules fitted to it; firing arcs, shields on every side and heat decide the rest.

**Status:** playable from start to finish with all three fleets. The sounds and music are placeholders. It is not released
yet; Steam is the plan.

**Made with** Unity 6 LTS (Universal 2D). The pixel art comes from PixelLab and Codex for now, with commissioned art later.

## Playing it

1. Install [Git LFS](https://git-lfs.com) before you clone: the art and audio are stored with it.
2. Open the project in Unity 6 (6000.6.10f1) and press Play. It starts from the beginning whatever scene is open.
3. **New run** starts a run with the fleet you choose. It is saved after every step on the map, and **Continue run** picks it
   up again. **Practice** is a single battle that does not touch your run.

In battle:

| Input | What it does |
| --- | --- |
| Click inside a ship's ring | Move there |
| A and D | Turn the ship (or press on a spot and drag, to move and face in one go) |
| 1 to 9, then 0 | Use an ability; weapons then need a target |
| R | Show where the guns reach |
| Tab, F | Go to the next ship; finish with this one |
| Backspace | Take back the last move |
| Enter | End the turn |
| Space | Centre on your ship; hold it during the enemy's turn for 4x speed |
| L | Open the battle log |

The rest of the controls, and all the rules, are behind **Help** on the battle screen. In the editor and in development
builds, F9 lets the bot play your turn and F10 lets it play whole runs.

**Tests:** menu **Silence > Run Tests (summary)** writes a short result to `Temp/test-summary.txt`. Unity's own Test Runner
(EditMode) works too.

## Where things are

| Path | What |
| --- | --- |
| `Assets/_Project/Scripts/Core` | The rules, in plain C# without Unity, so any battle or run can be replayed from its seed: `Open` (battles), `Run` (map, rewards, events, shipyard), `Battle` (weapon and ship templates) |
| `Assets/_Project/Scripts/Data` | Loads the content files and finds art by name |
| `Assets/_Project/Scripts/View` | The interface kit and the battle screen |
| `Assets/_Project/Scripts/Meta` | Menu, map and its windows, saving, autopilot |
| `Assets/_Project/Editor` | Editor tools: art library, font baking, test summary |
| `Assets/_Project/Data/Resources/Content` | Encounters, events, commanders, modules, rewards and tuning: four JSON files per fleet |
| `Assets/_Project/Art` | Sprites; the battle ships are in `Ships/IsoDemo`, drawn in 16 directions |
| `Assets/Tests/EditMode` | Tests for the rules and the content |
| `ArtSource` | Source art, earlier versions and `pixellab-log.csv`, the record of what was generated |
| `Tools` | Scripts for icons and placeholder sound, balance runs (`sim`) and interface checks (`ui`) |

## Docs

- [Hand-off](Docs/Handoff.md): where the game stands and what is left. Start here.
- [Game specification](Docs/GameSpecification.md): setting, fleets and run structure. Its combat and card chapters still
  describe the first version, played with cards on a hex grid.
- [Unity setup plan](Docs/UnitySetupPlan.md): the architecture.
- [Content expansion plan](Docs/ContentExpansionPlan.md): weapons, relics, bosses and what is still missing.
- [Ship roster](Docs/ShipRoster.md) and [ship art brief](Docs/ShipArtBrief.md): what every ship does and how it looks.
- [PixelLab plan](Docs/PixelLabPlan.md): the art still to make, and what is already drawn.
- [CLAUDE.md](CLAUDE.md): working rules for the code.
