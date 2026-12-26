# PixelLab plan: December 25, 2026 to January 26, 2027

Allowance: 2,000 generations (Tier 1), next refill January 26, 2027. The account is shared with another project.
Tier 1 cannot make sounds or music. Rewritten December 25, 2026: the first version assumed 4,800 generations and paid for
ships and bosses that were already drawn.

One stage at a time, a look at the results with Kade after each, and the next stage only after that.

| Stage | Dates | What | Generations |
| --- | --- | --- | --- |
| 1 | Done Dec 25 | 16 event pictures, icons for all 43 weapons and systems | 200 spent |
| 2 | Jan 2 to 8 | The ships and bosses already drawn go into the game; two missing ships; small craft | 150 at most |
| 3 | Jan 9 to 15 | 14 portraits | 220 at most |
| 4 | Jan 16 to 25 | 5 backdrops, the Silence | 230 at most |
| | | **Total** | **800 at most** |

That leaves about 1,200 for redos and for the other project.

## Already drawn: do not generate these again

- **Ships and bosses, one angle each:** `ArtSource/NewShips/picks/` (33 pictures, December 12) and `ArtSource/GenRef/picked/`
  (the 11 designs Kade chose on December 15, which come first where both have the ship).
- **Ships in the game, 16 directions:** 32, drawn by Codex at no PixelLab cost. The Needle is one of them (`asc_escort`).
- **Weapon icons:** the two older sheets had 23 spares. Stage 1 used 11; the other 12 are near-copies of icons now in the game.

The `NewShips` and `GenRef` folders are only on Kade's PC, not in git.

Look in these folders and in the PixelLab library (`list_objects`) before generating anything.

## Stage 1: done

- **Event pictures:** no two events of a fleet share a picture now. Two of the 16 took a second try (`the_voice`, `salvage_skiff`).
- **Icons:** every weapon, missile and system in `OpenArsenal.cs` has its own. 32 are new and 11 came from the unused ones.
- `FactionArtTests` fails if an event or a weapon ever borrows a picture again.

## Stage 2: ships and bosses

- **Bosses, 0 generations.** All eight bosses have drawings for their pieces, and they borrow ship sprites in the game today.
  Only Parhelion, its Shards and the Anthem move, so the rest need one angle and can go in as they are.
- **Turning, 0 generations with Codex.** Twelve ships have a drawing but no directions: Sentence-Bearer, Cordon, Penitent Pyre,
  Long Verdict, Tender-Tug, Bombard, Long Gun, Harbourmaster, Tremolo, Thrall, Ostinato, Overtone. So do the three moving
  boss pieces above.
- **Missing designs, about 50:** the Assimilated Blade and the Assimilated lance-cruiser have no drawing anywhere.
- **Weak drawings, about 40, only if Kade wants them redone:** Ostinato and the Anthem.
- **Small craft, about 60:** Ordinal dart, Concord gunship, Mote, Splinter. The battle draws craft as plain markers today, so
  this also needs a small code change.

## Stage 3: portraits, about 200

Four candidates for 10 each: Abbot Ferrant, Matron Ysolde Crane, Parhelion, Speaker Halloran Vey, the Ninth Voice, the Anthem, the
Quarry Engine, the Last Door; and the six officers, whose pictures are drawn by a script today.

## Stage 4: places and the Silence

- **Backdrops, about 190** (688x384, 25 each): star maps for the Glass Reach and the Approach; battle backdrops for the Glass
  Reach, the Approach and the Silence. The battle screen shows `battle_bg_kessane` in every sector, so it needs a small
  code change to use them.
- **The Silence, about 40:** a portrait. Its body, Hand and Eye did not work as drawings, so they are done in code. Kade decides
  its look first.

## Not PixelLab

- **Six battle statuses without an icon** (Corroded, Hushed, Snared, Tethered, Jammed, Silenced): 12x12, drawn by a script like the
  five that have one.
- **Sound and music:** 56 effects and 4 music loops are placeholders. They need PixelLab Tier 2 or another source.

## What worked

- **Event pictures:** `create_image_pro`, 344x192, 10 each. Style image `event_derelict` copying only outline, detail and shading, so
  each picture keeps its own palette, plus the ship's or soldier's own sprite as a reference image.
- **Chorus ships:** say "straight cylinder", "machine" and "not fish", or they grow curved bodies and tails.
- **Icons:** `create_1_direction_object`, 16 on a sheet for 10, one description an icon, two existing icons as style. Leave `size` out.

## Rules

- Check `get_balance` before each batch. Past the allowance, work is billed to credits without asking.
- Log every job in `ArtSource/pixellab-log.csv`.
- If something takes four tries, stop and rethink the prompt or the tool.
- No art for ships or features that are not in the game until stages 2 to 4 are done.
