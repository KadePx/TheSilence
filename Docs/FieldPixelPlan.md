# Field pixel plan: one pixel size for every ship

Status: **planned, deferred** until the PixelLab budget resets. Gameplay work comes first.

## The problem

Every field sprite (`Art/Ships/IsoDemo/iso_*`) is drawn on the same 136 px canvas at one art pixel per pixel. The
field battle then resizes hulls by class (`ClassScale` in `View/OpenScreen.cs`): a Blade draws at 0.7x and a
battleship at 1.3x. So ships next to each other have different pixel sizes, and fractional scales drop or double
rows unevenly (the Blade looks grainy next to the Twelfth Edict). The whole layout is also scaled by `Ui.Scale`,
which is fractional in "Fill screen" (1.33x at 1440p), so even matched art has uneven pixels.

## The rule

One art pixel = one table pixel for every ship, rock, wreck and effect. The table is enlarged only by whole
numbers. Ship size differences live in the art, never in code.

## Work

### A. Art (needs PixelLab)

Hulls drawn at 1.0 today are already right and stay as they are: Edict, Penance, Cruiser, Long Promise, Cantor,
Brood, Tally, Clean Hand, Tithe, Ledger, Open Hand, Menders, Quorum, Free Trader, Dirge, Bile (16 hulls).

Redraw these 11 at their real size (target = 128 x today's scale; canvas gives a few px of margin):

| Hull | Today | Ship size | Canvas |
|---|---|---|---|
| asc_battleship (+rare), asc_hand | 1.3x | ~166 px | 176 |
| con_commoncause | 1.15x | ~148 px | 156 |
| asc_bastion | 0.9x | ~116 px | 124 |
| con_frigate (+rare), con_outrider, cho_chorister, asc_verdict | 0.85x | ~108 px | 116 |
| asc_blade (+rare), asc_escort (+rare), con_skiff (+rare) | 0.7x | ~90 px | 96 |

Pipeline per hull, same as the current art (see `ArtSource/pixellab-log.csv`):

1. `create_1_direction_object` at the new size, with today's east facing as the reference.
2. `expand_object_to_8_directions` from the chosen frame.
3. Fix-ups on bad facings (`edit_image` / inpaint).
4. Local, free: mirrored east, the 8 in-between facings with `Tools/rotsprite.py`, rare variants by recolour.
5. Log every run in `pixellab-log.csv`.

**PixelLab runs, over-estimated:**

| Step | Runs per hull | x 11 hulls |
|---|---|---|
| Concept at new size (2 packs) | 2 | 22 |
| 8-direction expand (1 + 2 retries) | 3 | 33 |
| Fix-ups on bad facings | 4 | 44 |
| Rare variant, if a recolour is not good enough | 1 (5 hulls) | 5 |
| Pilot: Blade at 96 px first, to check small ships keep their detail | | 4 |
| **Subtotal** | | **108** |
| Buffer (+25%) | | 27 |
| **Plan for** | | **~135 runs** |

Check `get_balance` before starting, and price one `expand_object_to_8_directions` run on the pilot: the log
records its cost only as "credits". Expected real use is about half of this (~60 runs).

Pilot first: redo the Blade alone, put it next to the Edict in a fight, and confirm the look before the other 10.

### B. Code (free, about half a day)

1. Delete `ClassScale`. Sprites, ghosts (move preview) and brackets use the sprite's own size at 1.0.
2. Draw the field at native pixel size into a low-resolution render texture, then enlarge by a whole number to
   fill the screen. Where the screen does not divide evenly, use sharp scaling (whole-number scale plus a 1 px
   blended edge) so pixels stay square. The 1x/2x zoom already fits.
3. Same rule for rocks, wrecks, effects, rings and brackets: authored at native size, never resized by a fraction.
4. A test or editor check that fails if any field sprite draws at a non-whole scale, or if any sprite's
   pixels are bigger than one art pixel (upscaled art).

B1 must land with A (otherwise the small ships draw at full size). B2 to B4 can be done on their own at any time.

## Order when the budget resets

1. Pilot: Blade at 96 px (about 4 runs). Review it in a fight.
2. Remaining 10 hulls, smallest class first.
3. B1 with the art. Then B2 to B4.
4. Play-test at 1080p, 1440p and 4K, Fill screen and Pixel-perfect.
