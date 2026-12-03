# Combat pass plan

Written 2026-12-03 from Kade's play notes. Field battle only (`Core/Open`, `View/OpenScreen`). Nothing here is started.
Work top to bottom; each step ends with tests passing and a look on screen.

## Where the code stands

- Click-to-move is in (ring, move, face). The rotation fix is written but not yet seen on screen.
- All 286 tests pass. Nothing since `33db637` is committed.
- Enemies still fly by the old drift rules.

## Step 1. Quick fixes from play (about 1 hour)

1. **Ship switches away too early.** Cause found: `OpenScreen.AdvanceIfDone` moves on when `Waiting(ship)` is false, and
   `Waiting` only counts "has an action and a gun with a target". So after one shot with no second target it leaves,
   though the ship can still move, burn or shield. Fix: stay on a ship while it has actions or move left; switch only
   when both are spent, or on Done or Tab. Test in `OpenBattleTests` is not possible (view rule), so check on screen.
2. **See the rotation fix on screen** (turns swing through the 16 facings; models show the facing you picked).
3. **Commit** what is there, in three commits: 16 facings, field-run fixes, click-to-move.

## Step 2. Longer ranges (about 1.5 hours)

Kade: fights always end up too close for space; movement speed is good.

- Today: guns 6 to 7.5 spans, lances 10.5 to 13.5, missiles 26 to 30. A ship moves 3 to 8 a turn, so every gun is
  inside one move.
- Change: guns about 12 to 15, lances 20 to 26, missiles stay (they already cross the table). In code:
  `FieldBattle.RangeSpan` 2250 to about 4500 for run battles, and the ranges in `OpenContent` for the skirmish.
- Start distances grow with it (`FieldBattle.Build` places the enemy 15 spans off; try 24), and the table if needed
  (36 by 22 half-size today).
- Then: rerun `field_sim`, retune `fieldEnemyDamagePercent` and `fieldEnemyHullPercent`, check the bot still closes.
- Risk: longer range with free facing makes arcs matter less. If so, range bands answer it (step 5).

## Step 3. Battle console redesign (about 3 hours) — game-ui-ux

Be aggressive. The ability bar is one row in the order abilities were granted; with 10 it overflows and chips overlap.

1. **Group abilities by type**, each group under its own small heading and colour (the colours `Gloss` already owns):
   Weapons (red), Movement (blue), Defence (cyan and green), Systems (orange: vent, repair, launch). Fleet orders stay
   their own group on the right.
2. **Weapons show their state at a glance**: ready and in arc (lit), ready but no target (dim, says why in a word),
   fired this turn (struck through). A count over the group: "2 OF 3 READY".
3. **Two rows when a ship has more than six**, or smaller slots; never overflow.
4. **Number keys follow the groups** (1 to 4 weapons first), shown on the slots.
5. **Ship card**: drop what moved to the ring (speed text), keep hull, heat, shields by side, actions, move left.
6. **Fleet panel**: each ship shows a pip per unfired weapon and its actions, so "who still has shots" reads from the
   corner of the eye.
7. Check at 1080p, 1440p and 4K (`Ui.PixelScale`), and with the longest ability names.

## Step 4. Feel and animation (about 4 hours) — game-feel, with unity-animation's note

Ships are sprites moved by code, so this is coroutines and sprite sheets, not Unity's Animator.
Three tiers so the whole fight stays in proportion: small (move, turn, shield tick), medium (a hit), large (a kill, a crit).

1. **Moves**: ease out and settle instead of constant speed; engine flare from the stern while moving, longer with a
   Burn; a wake that fades.
2. **Firing**: each weapon type its own shot. Guns: tracer bursts. Lance: a charge-up glow, then a beam that holds a
   beat. Missiles: a smoke trail and an arcing flight. Muzzle flash on the firing arc.
3. **Hits**: flash on the struck ship, sparks on the side that was hit, a number that pops and settles, a short
   hit-stop (about 0.06 s) and a small shake scaled to damage. Shield hits ripple the arc that took it instead.
4. **Kills**: break-up over half a second, a bigger shake, debris left on the table.
5. **Shields and status**: shields shimmer when raised; a ship on fire, ionised or braced shows it on the model.
6. **Sound** on every one of these (the synthesised set in `Tools/make_sfx.py`).
7. **Settings**: screen shake and flashes can be turned down.
8. Art: effect sheets from the PixelLab VFX workbench (logged in `pixellab-log.csv`); about 12 sheets.

## Step 5. Roguelike depth in combat (about 2 days, in slices) — roguelike

The core design Kade cares about most. Today every weapon is "N damage in an arc at a range"; runs differ by which
cards you hold, not by how they combine. The aim: weapon types that do different things, statuses that stack, and
relics and modules that build on both, so a run becomes "the burn fleet" or "the ion fleet".

### 5a. Weapon types (each a rule, a look and a sound)

| Type | Rule | Leans on |
| --- | --- | --- |
| Kinetic (guns, mass driver) | Full damage to hull, half against shields; armor counts | Breach |
| Lance (beams) | Ignores armor; loses 1 damage per 4 spans past half range | Range bands |
| Plasma | Low damage, adds Burning | Burning |
| Ion | No hull damage; strips shields and adds Ionised | Ionised |
| Missiles | As now; flak and Guard stop them | Marked |
| Flak | Short, hits every craft and salvo in the arc | Craft |

### 5b. Statuses (stacks shown as pips on the ship; all whole numbers, seeded)

- **Burning N**: N hull at the start of its turn, then N drops by 1. Vent or Repair clears it. Stacks.
- **Ionised N**: N fewer shields regenerate and its first action costs 1 more; drops by 1 a turn.
- **Breached (arc)**: that arc's armor is 0 until repaired. From a crit or a kinetic hit on a bare arc.
- **Marked N**: the next N hits on it do +1. Already half there (`MarkedId`, `MarkBonus`); make it per ship and stack.
- **Overheated**: already in (heat past the cap); fold into the same display.

Enemies use them too, so the player has to answer them.

### 5c. Things that stack over a fight

- **Momentum**: a ship that did not move this turn gets +1 range (steady guns); one that moved its full ring gets
  +1 armor on every arc until its next turn. Gives the move choice a cost either way.
- **Focus fire**: each hit on a ship in one turn after the first does +1 (resets at end of turn).
- **Range bands**: point blank (under a third of range) +2 damage, long (past two thirds) -1. Makes the longer ranges
  of step 2 a choice, not just distance.

### 5d. Run layer

- **Relics and modules that key off the above** ("Burning lasts a turn longer", "ion hits also Mark", "first lance
  each fight ignores range falloff"). About 12 new relics, 6 module variants. JSON content plus small hooks.
- **Rewards on a field run offer modules and upgrades, not hex cards** (pivot plan steps 3 and 4), so builds form.
- **Elite and boss ships get one signature status attack each**, so fights differ by enemy, not only by size.

### Order inside step 5

1. Statuses engine and display (Burning, Ionised, Marked) with tests.
2. Weapon types on the existing abilities, with tests; enemy weapons get types.
3. Range bands and focus fire.
4. Relics and modules; rewards.
5. Sims and tuning (`field_sim`), both factions.

## Step 6. Enemies onto click-to-move (about 1 hour) — game-ai

Each enemy picks a spot and a facing the way `OpenBot.Steer` now does; intents show where it will go. Do this before
step 5's tuning, so balance is measured once.

## Decisions wanted from Kade before step 5

1. Range bands and momentum: both, one, or neither?
2. Statuses on the player's ships from ordinary enemies, or only from elites and bosses?
3. Is 12 new relics the right size for a first pass?

## Suggested order

Step 1, then 2, 6, 3, 4, 5. Steps 1 to 3 and 6 fit one day. Step 4 a second day. Step 5 two to three days.
