# Ships as live pixel art (plan)

Decided 2026-12-02: battles show 3D ship models drawn as pixel art while the game runs, the style of the fleet trial
(`Assets/_Project/InkTest/FleetTest.unity`, P key). Everything else (map, menus, cards, events, portraits) stays as it is.

## What the style is

- The battle is drawn small (the screen height / 540: 960x540 at 1080p, 2x) and shown at a whole-number scale, like the
  interface. Pixels never fall between screen pixels.
- One palette for everything: the three faction palettes from `FleetAndAssetPlan.md`, the table and the interface colours.
  It is applied after the glow, so beams, shields and exhaust are pixel art too.
- A one-pixel dark outline outside every ship and rock; a darker pixel where parts meet.
- A flat camera that moves only by whole pixels, so still things stay still.
- Models keep their moving parts: the Drum's ring turns, the Fork's light builds before it fires, exhaust flickers.

## Why it fits the battle screen

`View/OpenScreen` already draws a flat 2:1 isometric view: screen x is (x - y) * KX, screen y is (x + y) * KY, with
KY / KX = 0.5. That is an orthographic camera turned 45 degrees and tilted 30 degrees. Each ship is one sprite placed
from the battle state (`Shown`: position, heading, alive), sorted by depth, with a see-through ghost at the course's end.

So the models can be drawn by a matching camera into one picture, which takes the place of the ship sprites inside
`spriteRoot`. The table, rings, arcs, missiles, callouts and the whole interface stay where they are, above and below it.
Core is untouched; the view still only reads the battle and animates its events.

## Steps

1. **The stage.** A `ShipStage` in View: its own layer and camera, orthographic, yaw 45, pitch 30, scaled from `U` and
   panned from the screen's camera, rendering into a picture shown in `spriteRoot`. The pixel pass, palette and renderer
   move out of InkTest into View and `Art/Shaders`.
2. **Models by name.** `ArtLibrary` gets model entries, looked up by the ship's `Art` the way sprites are now
   (`con_longpromise`, `asc_battleship`, ...), with the sprite as the fallback while a model is missing.
3. **Ships on the stage.** Place, turn and hide models from `Shown`; ghosts as a pale see-through copy; depth order comes
   free. Ships keep their parts from the trial: turrets, turning ring, held light, exhaust.
4. **Shots and hits.** Keep the current beams and flashes first. Then draw weapon fire, shields and hits on the stage so
   they get the palette and the glow.
5. **Panels.** Ship cards and the fleet panels show small pictures of each ship; render those from the models.
6. **The roster.** Models for every ship the battles use. Rodin for busy machinery (Drum, Crescent), by hand for plain
   geometry (the Fork); `Tools/gen3d/refine.py` repaints, thins and bakes them. Escorts get their own designs.
7. **Settings and speed.** A pixel size setting ([ and ] in the trial today), checks at 1080p, 1440p and 4K, and the
   bot run (`F9`, `F10`) to play many battles in the new view.

Steps 1 to 3 give a playable battle in the new style with the three flagships and stand-ins for the rest.

## Open questions

- The current game's art keys name ships the new models replace: the Long Promise trimaran becomes the Drum, the
  Ninth Sentence becomes the Crescent. The names stay; the art changes.
- The Chorus is not in battles yet; the Fork waits for it.
- Rodin models: check the plan's terms allow use in a sold game before shipping them.
