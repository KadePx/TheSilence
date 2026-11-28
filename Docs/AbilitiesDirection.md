# The Silence: Ships With Abilities Instead of Cards (Exploration)

Kade's question (2026-11-28): with the gridless holo-table battles, are cards still the right move? What if ships worked
like an X-COM squad: each with actions and move points, abilities that come from what it has equipped, and the
roguelike run kept as the progression? This note explores that idea. Nothing here is decided.

Mock-up: `ArtSource/Screenshots/mock_squad_command.png` (composer `ArtSource/MockBattle/compose_squad_command.py`):
the holo table with an X-COM style command bar in place of the card hand: the selected ship (rank, hull, heat,
shields, action points, fittings, officer), its abilities with action-point costs, heat and a cooldown, a fleet strip to
switch ships, the Concord's Council Vote, and option B's small fleet-orders hand.

## The idea in one paragraph

Each ship is a unit you command directly. Every turn it gets its helm (free, as now: momentum, arcs, drift) and two
**action points**. Its **abilities** come from the **modules** fitted in its slots: a Spinal Lance gives *Lance
Volley*, a Shield Projector gives *Ring Shield*. Abilities cost action points and heat, and the strong ones have
cooldowns. The run stays a roguelike: you fight across the sector map, and the rewards are **modules, upgrades, ship
ranks and new ships** instead of cards. Each faction plays differently through what it spends and what it can do as a
fleet.

## Why it fits where the battles are going

- **It answers "which ship is this card for?"** at the root. Select a ship and you see what *that ship* can do.
- **Large-scale command suits a squad.** Six ships on a big table read like an X-COM squad; a shared hand of eight
  cards drawn from six ships fights against that.
- **The pieces already exist.** Every card in the game comes from a module, and modules fit in slots with tiers. The
  Concord has officers and council motions; the Ascendancy has Ordinals, edicts and darts. Those become ship loadouts,
  crew and fleet powers almost one for one.
- **Attachment.** X-COM's pull is caring about named soldiers. Named ships that gain ranks, carry scars and can be lost
  for good fit a grimdark fleet run (the game already has named hulls and nemesis grudges).

## What we would lose, honestly

- **The hand puzzle.** Slay the Spire's tension is drawing five cards and making the best of them. Abilities are always
  there, so turns become more about positioning and timing than about luck of the draw.
- **Deck-building as the run's spine.** Thinning a deck, chasing synergies and junk cards (Hull Breach, Fire on Deck)
  would need a new home: modules, perks and damage that stays on the ship.
- **A known structure.** Card roguelikes have a proven reward loop. Loadout roguelikes (FTL, Into the Breach,
  Battle Brothers) work too, but rewards have to be more varied to keep a run fresh.

## Two ways to do it

| | A. Squad only | B. Squad plus fleet orders (recommended to try first) |
| --- | --- | --- |
| Ships | Action points, abilities from modules, cooldowns | Same |
| Cards | None | A small **fleet orders** hand: 3 a turn from a faction deck of 10 to 15 (Edicts, Council motions, tricks like *Emergency Burn*, *Concentrate Fire*), paid in Command |
| Run rewards | Modules, upgrades, perks, ships | Same, plus the occasional order card |
| Keeps | Clarity | Clarity, and some of the draw tension and deck-building that made the game a card roguelike |

Option B puts cards where they make sense, at the fleet level, so no card ever belongs to one ship. Option A is the
purer X-COM. Both share everything below.

## A turn

1. **Your phase.** Pick ships in any order. For each: set the helm (drag its course, as now) and spend up to 2 action
   points on abilities. Option B: also play fleet orders with the fleet's Command.
2. **Guard.** A ship that ends with action points left can put them on **Guard**: fire at the first enemy that enters
   its arc during the enemy's move, or shoot down incoming missiles (point defence). This is X-COM's overwatch, and it
   pairs well with momentum: you can predict where enemies will be.
3. **Your fleet moves** along the courses you set (the whole fleet together).
4. **The enemy phase.** As now: each enemy does what its intent showed, then moves. Missiles fly.

**Dice or no dice?** X-COM's to-hit percentages create tension but also the infamous 95% miss. The game today is
deterministic (no to-hit roll), which keeps it readable and replayable from a seed. Recommendation: **no to-hit
rolls**; positioning gives the tension instead: cover and line of sight, armor by arc (flanking an enemy's unarmoured
stern), shields that must be stripped first, enemy intents you can dodge, and missiles you can outrun or screen. Crits
can stay seeded and rare.

## A ship as a unit

| | Escort | Line ship | Cruiser / flagship | Carrier / support |
| --- | --- | --- | --- | --- |
| Action points | 2 | 2 | 2 (+1 as flagship) | 2 |
| Slots | 2 | 3 | 4 | 4 |
| Agility | 135 | 90 | 90 | 90 |
| Role | Screen, flank, finish | Line of battle | Heavy guns, command | Wings, repairs, missiles |

- **Modules** (what is fitted) give abilities and stats. Tiers Mk I to Mk III at the shipyard improve numbers, and at
  Mk III often add a rider (*Lance Volley Mk III: ignores half of shields*).
- **Ranks.** A ship that survives fights gains a rank (Green, Blooded, Veteran, Elite). Each rank offers a choice of two
  perks (*Gun Crew Drills: first weapon each turn costs 1 less heat* or *Damage Control Teams: Brace also mends 2 hull*).
- **Crew.** Concord officers are seated on a ship and give it a perk; Ascendancy ships carry Ordinal companies (below).
- **Scars.** Heavy damage leaves lasting damage on a ship until repaired: a jammed mount, a breached deck. This is where
  today's junk cards go.
- **Loss is real.** A destroyed ship is gone, with its rank and fittings. New hulls come from the shipyard or as
  rewards. Losing the flagship still ends the run.

## Abilities from today's modules (examples)

| Module (slot) | Abilities | Notes |
| --- | --- | --- |
| Spinal Lance (Prow) | **Lance Volley** (2 AP, 3 heat, cooldown 1): 12 dmg, fore, range 5 | Ascendancy may Expend 3 Ordinals: +6, ignores shields |
| Macro Batteries (Broadside) | **Broadside** (1 AP, 1 heat): 5 dmg, side arcs, range 3 | Can be used twice a turn |
| Flak Arrays (Broadside) | **Flak Lattice** (1 AP): destroy 3 craft or missiles nearby; Guard shoots down missiles | Counters enemy salvos |
| Radiator Stack (Dorsal) | **Vent Plasma** (1 AP): −7 heat; passive heat cap +4 | |
| Waymind Crown (Dorsal) | **Waymind Targeting** (1 AP): next shot ignores armor; **Scry** (free, once a battle): see every intent for two turns | |
| Dart Hangar (Aft) | **Launch Darts** (1 AP): deploy 3 darts as small units under your command | Darts get their own small action bar |
| Mass Driver (Bow) | **Mass Driver** (2 AP, 2 heat): 12 dmg, fore, range 7, pushes the target | |
| Shield Projector (Drum) | **Ring Shield** (1 AP, cooldown 2): +6 shields every arc | |
| Missile Racks (Outriggers) | **Missile Salvo** (1 AP, cooldown 1): range 30, flies 10 a turn | Already in the prototype |
| Grapple Bow (Bow) | **Grapple** (1 AP): pull an enemy within 3 alongside; **Tow** (1 AP): move an ally | Strong positioning tools |
| Drone Bay (Aft) | **Patch Crews** (2 AP): mend 4 hull on every ship within 6 | |
| Hull (every ship) | **Burn** (1 AP, 1 heat): +1 speed past the helm and 2 spans now; **Brace** (1 AP): +4 armor until next turn; **Guard** | |

## Faction identity

**The Ascendancy** (fanatic, disposable crews, heat and lances)
- **Ordinals** are a fleet resource you *spend*: any ability marked Expend gets stronger for a cost in Ordinals
  (*Decimation Order*: spend 3 Ordinals, every ship gains 1 AP this turn). Ships lose Ordinals when hit hard; run out
  and costs go up.
- **Edicts** are fleet orders that last the battle, chosen before it (*Precision Edict*: the marked target takes +4 from
  every hit).
- **Darts** are deployable small units: cheap, numerous, expendable.

**The Concord** (a collective of species, councils, repair and carriers)
- **Council Vote:** at the start of each turn the council offers two motions; you pick one for the fleet (*Emergency
  repairs*, *All guns to the flagship's target*). Motions you keep picking get stronger; the ones you never pick, the
  council starts to resent.
- **Officers** are named crew seated on ships for perks; they can move between ships (*Rotate Crews*). An officer on a
  lost ship can be rescued or lost.
- **Wings and repair:** carriers launch gunship wings; drone bays mend; grapples and tows reposition the fleet.

**The Chorus** (a hive, when it becomes playable)
- **Synapse links:** linked ships share action points.
- **Mutation:** abilities change with use (a weapon fired often grows stronger and hotter).
- **Spawning:** brood ships put motes on the field that swarm and screen.

## The run with this system

- **After a fight:** pick one of three: a module, an upgrade, a perk, a crew member, or (rarely) a new ship. Scrap from
  wrecks pays for the shipyard.
- **Shipyard:** fit and swap modules, upgrade tiers, repair scars, buy or retire hulls.
- **Events:** the existing events can give modules, crew and scars instead of cards.
- **Nemeses and the race:** unchanged; nemesis commanders get named ships with their own abilities.

## What changes in the code

| Area | Change |
| --- | --- |
| Core battle (`Core/Open`) | Replace the deck and hand with per-ship action points, ability definitions (cost, heat, cooldown, effect) and Guard. The helm, momentum, arcs, missiles, line of sight and enemy AI stay. |
| Content | Module JSON grows an `abilities` list instead of `cards`; a hull ability set; ranks and perks as data. Effects reuse today's effect code. |
| Battle screen | Remove the card hand. Add an action bar for the selected ship (the 46 card pictures become ability icons), a fleet strip to pick ships, and AP pips. Option B: a small orders hand beside it. |
| Run | Rewards, shopping and events offer modules, perks, crew and ships instead of cards; ships gain ranks; deck screens become a fleet screen. |
| Bot and sims | The bot gets simpler (no hand to read); the sims re-run. |

The art largely carries over: ships, modules as fittings, card pictures as ability icons.

## Questions to settle

1. Option A (squad only) or B (squad plus a small fleet orders hand)?
2. Squad size: four ships (tighter, faster turns) or six (bigger battles, slower turns)?
3. Two action points per ship, or three?
4. No to-hit dice (recommended), or X-COM style percentages?
5. Prototype first? The quickest test is to replace the hand in the gridless prototype with an action bar for the
   selected ship, using the abilities above, and play one fight.
