# Content expansion plan: art quality, new ships, weapons, relics and bosses

Dec 8, 2026 · draft for review. Builds on `FleetExpansionPlan.md` (hull classes, the 45-hull pool, the hold),
`FieldPixelPlan.md` (one pixel size) and `CombatPassPlan.md` (damage types, statuses). Where those already decide
something, this plan does not repeat it; it adds to it. Every name is a placeholder.

## Summary

1. **Fix what looks wrong first.** 18 of the 27 field hulls need redrawing: the four chunky Concord ships, all five
   Chorus ships (old creature look), two plain grey Ascendancy hulls, and seven drawn at the wrong pixel size.
2. **Fill what is missing.** Craft have one facing each, there are 3 effect sheets for 7 damage types, 2 battle
   backdrops, 5 status icons for 11 statuses.
3. **Add variety by role, not by count.** 5 new ship roles (Monitor, Interdictor, Tug, Brander, Siege); each faction
   gets 4 of them, for 9 new hulls. 4 new weapon families with 12 weapons, 9 new missiles, 16 pieces of equipment,
   44 relics (36 new plus 8 boss trophies).
4. **Nine bosses with their own ships,** six of them from powers that are not the three factions: salvagers, gravity
   monks, a mirror machine, two Antecessor guardians, and the Silence itself.
5. **Budget:** about 3,600 PixelLab generations with buffer. PixelLab is now Tier 2 (4,800 a cycle, next refill
   Dec 26), so the art fits in two cycles. Code is about 14 to 18 sessions.

## 1. Where things stand

| Area | In the game | Notes |
| --- | --- | --- |
| Field hulls | 27 (12 Ascendancy, 10 Concord, 5 Chorus) + 5 rare recolours | 16 facings each (8 drawn, 8 rotsprite) |
| Hull definitions | 10 / 10 / 9 in the run files | Several share art (`captured_*`, `bud_*`) |
| Planned hulls without art | 18 of the 45 in `FleetExpansionPlan` | |
| Craft | 4 sprites, one facing each (dart 32, missile 16, gunship 32, torpedo 24) | Rotated in code, so they smear |
| Weapons on the field | 20 (`OpenContent`) | Damage types: Kinetic, Lance, Plasma, Ion, Acid |
| Statuses | Burning, Ionised, Marked, Breached, Evading, Corroded, Hushed, Snared, Feral, Overheated | 5 status icons |
| Relics | 24 shared + 3 trophies per rival | All whole-number hooks in `OpenPerks` or `RunRules` |
| Gate bosses | Venn, Dray (Common Cause), the Inquisitor (Ninth Sentence), Thale (Hand of the Prime) | All are faction hulls |
| Nemeses | 3 per rival faction | Faction hulls with portraits |
| Effects | 3 sheets (explosion, hit, shield) | |
| Backdrops | 2 battle, 2 star map; 4 rocks, 2 debris | |
| Run length | 2 sectors | The spec wants 3 sectors plus the Approach |

## 2. Art quality: what to redo

Judged from the east facing of every hull side by side: `ArtSource/Screenshots/ContentPlan/redo_audit.png` (red =
redraw, amber = redraw at native size, unmarked = keep).

### Priority A: wrong today

| Hulls | Problem | Fix |
| --- | --- | --- |
| con_skiff, con_outrider, con_frigate, con_longpromise (+3 rares) | Drawn small and scaled up: chunky pixels next to everything else | Redraw at their real size (FieldPixelPlan table) in the style of Quorum and Open Hand |
| cho_cantor, cho_brood, cho_chorister, cho_dirge, cho_bile | The old creature look (fins, fish tails, bone cages); Bile is on a 151 px canvas | Redraw in the Chorus look below |
| asc_bastion, asc_penance | Plain grey blocks: no ceramic, no gold seams, no cyan; read as generic sci-fi | Redraw in the Ascendancy recipe |
| asc_battleship, asc_hand, con_commoncause, asc_verdict, asc_blade, asc_escort (+rares) | Fine art at the wrong scale (`ClassScale` 0.7 to 1.3) | FieldPixelPlan redraw at native size |

18 hulls. Rares are recolours (free, local).

### Priority B: missing or thin

1. **Craft:** 8 drawn facings each (16 with rotsprite) at native size; add Chorus craft (Mote, Leech) and one
   sprite per missile type (section 6). 14 sprites.
2. **Effects:** one sheet per weapon family and status, three tiers (CombatPassPlan step 4): muzzle flash, tracer,
   lance charge and beam, plasma bolt, ion arc, acid splash, missile trail, flak burst, mine, blast ring, kill
   break-up, and loops for Burning, Ionised, Corroded, Tethered, Jammed on the hull. About 20 sheets.
3. **Status icons** for Corroded, Hushed, Snared, Feral, Overheated and the new statuses. 12 px, one batch.
4. **Backdrops:** one battle backdrop per sector (3) plus the Approach, and hazard variants (nebula, ion storm,
   minefield, Antecessor ruin, gravity well). New table props: ruin pillars, a station wreck, ice, gas pockets.
5. **Damage on hulls:** procedural, not drawn. A shader pass adds scorch and breach marks by hull percentage and a
   flicker on the struck arc. No PixelLab cost.

### Priority C: later

- Nemesis scar layers (spec: one repaint per grudge level).
- Portraits for every new boss commander; the Chorus speaks as a pattern of light (animated, procedural).
- 15 more event pictures as events are written.

## 3. Art direction

### Shared rules (all ships)

- **Three-quarter view,** the same tilt as today; check every new hull for a visible side before installing.
- **One art pixel = one table pixel.** Size differences are in the art. Escorts ~90 px, frigates ~108, cruisers
  ~128, battleships ~166, bosses built from parts (below).
- **One-pixel detail:** measure one-pixel runs; aim for 60 percent or more. No glow at the bow.
- **Silhouette first:** every hull must read by outline alone at 50 percent zoom. Test: fill the sprite black and put
  all hulls of a fleet side by side; no two should be confusable.
- **Role tells:** weapons that matter are visible. A Monitor has one big gun you can see from any facing; a Tug has
  clamps; a carrier has bay doors; a Brander is mostly warhead.
- **Never:** Star Wars wedges, trooper helmets, X or Y fighters; Warhammer gothic spires, gun-port rows, skulls, ram
  prows; claws, fangs, chitin.

### The Ascendancy

Kept as is: pale ceramic `#eef1f6` over dark grey machinery, gold seams, icy cyan lances, prongs and crescent fins,
low flat profile. Add one rule for variety: **every class gets one signature shape** so they are not all the same
knife. Escorts are single prongs; frigates are forks; cruisers are crescents; battleships are paired crescents
joined by a spine; carriers have a ring (the vat).

### The Concord

Navy and ivory, copper and amber, multi-hull trimarans and catamarans built by different species. Variety rule:
**each species builds differently**, so a Concord fleet looks assembled, not mass-produced. Three hull languages:

| Builders | Shapes | Used for |
| --- | --- | --- |
| Human yards | Riveted navy hulls, ivory plating, round engine bells | Line ships, frigates |
| Kessane | Long outrigger catamarans, copper fins, lantern masts | Skirmishers, scouts |
| Drum-builders | Rotating drum sections, amber windows, banners | Capitals, carriers, the Council Ark |

### The Chorus

Alien-built ships, not creatures (Dec 5). Bone-white ceramic and dark violet glassy resin, asymmetric curves,
ribbed vanes and fin-sails, translucent violet panels lit teal from inside, teal light along seams. Pink ichor, no
fire. Carry over the one thing Kade liked from the 3D trial: **the Fork's flat, square-cut prongs** (2, 3 or 5 by
size, never pointed). So: escorts are two-prong forks, frigates three, capitals five, with resin vanes between.

### New powers (bosses and their escorts)

| Power | Palette | Shape language | Never |
| --- | --- | --- | --- |
| Magpie Moot (salvagers) | Rust, hazard yellow stripes, plates in the other factions' colours | Welded mismatched sections, cranes, grapples, cargo cages | Junk-pile clutter that hides the silhouette |
| Order of the Anchor (gravity monks) | Deep green-black hull, sodium-yellow lights, mirrored lens | Concentric rings, one great lens, heavy and still | Saucers |
| The Mirrorwork (feral replicators) | Mirror chrome, prism edges (thin rainbow rim), black inside | Octahedra and faceted shards, perfect geometry | Crystals that look organic |
| Antecessor guardians | Basalt-black stone-metal, pale gold inlay; inlay glows white when woken | Monolithic polyhedra, rings of slabs, very few parts | Gothic arches, pyramids with eyes |
| The Silence | Negative space: void black with a thin white rim; stars show through | Shapes that are holes in the backdrop | Anything with a face |

### Prompt bases (PixelLab, `create_8_direction_object` at native size)

- **Ascendancy:** *"Ascendancy warship, side three-quarter view, pixel art: low flat hull of pale white ceramic
  plates over dark grey machinery, thin gold seams, icy cyan lance emitters and engine glow, crescent fins and
  forward prongs; clean, sleek, precise; no spires, no windows, no wedge shape."* + per-hull line.
- **Concord:** *"Concord warship ... navy hulls with ivory plating, copper fittings and amber lights, [catamaran /
  trimaran / drum] layout, built by several species, practical and worn."* + builders line.
- **Chorus:** the base in `FleetExpansionPlan` + *"flat square-cut prongs at the front, [2/3/5] of them."*
- **New powers:** the palette and shape columns above, plus *"pixel art space ship, three-quarter view, dark
  background, one-pixel detail, readable silhouette."*

Every generation logged in `ArtSource/pixellab-log.csv`.

## 4. New ship roles and hulls

The six classes stay. These are **roles** inside a class: a trait and a kit that make a ship play differently.

| Role | Class | What it does on the table | Trait (whole numbers) |
| --- | --- | --- | --- |
| **Monitor** | Destroyer | A gun platform: slow, hard to turn, one gun that matters | Hardpoints 1 S + 1 L instead of 1 S + 2 M; the large weapon +2 damage; turns at most 2 of 16 facings a turn |
| **Interdictor** | Frigate | Controls movement | Tractor projector built in (section 7); enemies within 6 spans move 2 spans less |
| **Tug** | Escort | Moves things | Tows a friend, a wreck or a rock up to 4 spans with its own move (cover you can place) |
| **Brander** | Escort | A fire ship | Detonate: destroys itself, 8 damage to every ship within 3 spans (friend or foe), Burning 3 |
| **Siege** | Destroyer | Indirect fire | Its artillery arcs over rocks and wrecks (no line of sight), but cannot fire within 10 spans |

Hulls for the roles (art cost in section 11):

| Role | Ascendancy | Concord | Chorus |
| --- | --- | --- | --- |
| Monitor | **Sentence-Bearer** (spinal lance on a short crescent) | **Long Gun** (mass driver on a Kessane catamaran) | — (the Bile Lance already fills it) |
| Interdictor | **Cordon** (two prongs with a tractor ring between) | **Harbourmaster** (drum hull with a gravity net) | **Tremolo** (planned; gets the trait) |
| Tug | — | **Tender-Tug** (clamps, copper arms) | **Ostinato** (planned; tendrils become tow lines) |
| Brander | **Penitent Pyre** (Ordinal-crewed fire ship: costs 2 Ordinals) | — | **Thrall** (planned craft promoted to a hull) |
| Siege | **Long Verdict** (mortar vanes) | **Bombard** (converted hauler with a mortar well) | **Overtone** (planned; spores arc over cover) |

9 new hulls with art (8 above plus the Thrall, promoted from a craft), and 3 planned Chorus hulls that gain a
role. Each faction gets 4 of the 5 roles, and the one it lacks says something about it:
the Ascendancy has no Tug (it does not move what it can break), the Concord no Brander (it does not spend crews),
the Chorus no Monitor (one mind does not need one big gun).

## 5. Weapons

### What exists

Kinetic (Deck Guns, Broadside, Mass Driver, Outrider Guns), Lance (Prow lance, Great lance), Plasma (Projector,
Battery, Fire Salvo), Ion (Cannon, Lance, Storm Coil), Acid (Spit, Maw, Bile Lance), Ordnance (Missile Salvo, Seeker
Salvo, Cluster Torpedo, Mine), Tendril (Harpoon), Spores (Spore Pod). Damage 2 to 10, guns 12 to 16 spans, lances
20 to 26, missiles 30 to 38.

### Four new families

| Family | Rule | Status it uses | Build it starts |
| --- | --- | --- | --- |
| **Rail** (kinetic penetrator) | Hits the first ship in line, then the next one behind it within 6 spans at half damage (rounded down) | Breached | The line-breaker fleet: line enemies up and punch through |
| **Arc** (chain lightning) | Hits the target, then jumps to the nearest other enemy within 5 spans for 1 less, up to 2 jumps | Ionised | The swarm-killer: strong against craft and packs |
| **Graviton** | Little damage; pushes or pulls the target 3 spans along the line of fire (it can be shoved into rocks: 2 damage per rock it hits) | Tethered | The positional fleet: with Interdictors and Tugs |
| **Thermal** (heat lance) | No hull damage; adds Heat to the target. A ship pushed past its heat cap is Overheated (exists) | Overheated | The heat fleet: turns the enemy's own heat against it |

### New weapons (12)

| Weapon | Size | Family | Numbers |
| --- | --- | --- | --- |
| Rail Gun | M | Rail | 6 dmg, 18 spans, fore; pierce 6 spans at half |
| Spinal Rail | L | Rail | 10 dmg, 24 spans, fore; pierce at half; Breached on a bare arc |
| Arc Projector | S | Arc | 3 dmg, 10 spans, fore and sides; 2 jumps |
| Storm Lattice | M | Arc | 4 dmg, 12 spans, every arc; 2 jumps; Ionised 1 on each |
| Graviton Lance | M | Graviton | 2 dmg, 16 spans, fore; push or pull 3 spans (player picks) |
| Tractor Beam | S | Graviton | 0 dmg, 10 spans; Tethered 2 (section 8) |
| Calefactor | M | Thermal | +3 Heat, 14 spans, fore and sides |
| Sun Lance | L | Thermal | +5 Heat and 4 lance dmg, 22 spans, fore; heat cap +1 on the firer |
| Autocannon | S | Kinetic | Two shots of 2, 12 spans (two hits for focus fire and Marked) |
| Flechette Battery | M | Kinetic | 3 dmg to every enemy ship and craft in its arc within 8 spans |
| Plasma Siege Gun | L | Plasma | 4 dmg, Burning 2 to every ship within 2 spans of the target (already planned) |
| Ion Torrent | L | Ion | Ionised 3, strips 4 shields on every side (already planned) |

Chorus versions use its own words: **Synapse Arc** (Arc), **Undertow Tendril** (Graviton pull, Snared), **Fever
Spore** (Thermal cloud: +1 Heat a turn to every ship in it). Faction lean: Ascendancy rail and thermal; Concord
arc and graviton; Chorus its own three.

## 6. Missiles and ordnance

All missiles keep the existing rules: they fly a set speed each turn, rocks and wrecks stop them (seekers steer),
Flak and Guard stop them. New ones (one sprite each, 16 to 24 px):

| Missile | Size | Numbers | What it is for |
| --- | --- | --- | --- |
| **Swarm Rockets** | S | 6 rockets of 1 dmg; flak stops them one at a time | Beats Guard and point defence by numbers |
| **Hunter-Killer** | S | Seeks enemy craft and missiles: 3 dmg, destroys a missile it meets | Anti-ordnance |
| **Breaching Torpedo** | M | 5 dmg; the arc it hits is Breached | Opens a target for kinetics |
| **Ion Torpedo** | M | No dmg; burst 4 spans: Ionised 3, strips 2 shields on every side | Opens shields fleet-wide |
| **Lance Torpedo** | S | Fast (14 spans a turn), 4 dmg, ignores armor | Reaches in one turn |
| **Decoy Drone** | S | Launches a decoy beside the firer: for 2 turns enemy salvos aimed within 6 spans of it go to the decoy | Defence |
| **Gravity Bomb** | M | Burst 5 spans: pulls every ship 2 spans toward the centre, then 2 dmg | Combo with Cluster Torpedo and Plasma Siege Gun |
| **Boarding Torpedo** | M | Ascendancy only, 2 Ordinals: on a hit, one enemy weapon cannot fire for 2 turns | Shuts down a boss gun |
| **Mine Spread** | M | Lays 3 small mines in a row astern (3 dmg each, trigger 1.5 spans) | Area denial |

Plus the already planned **Heavy Torpedo** (slow, 10 dmg). Counters on the enemy side matter as much: every new
missile has an answer (Flak, Guard, Hunter-Killer, Decoy, point defence), so a missile fleet is a choice, not a win.

## 7. Equipment (systems)

One system hardpoint per hull, two on cruisers and up (`FleetExpansionPlan`). Planned already: Ring Shield, Armor
Plating, Radiator, Repair Drones, Sensor Mast, and the Chorus five. New:

| Equipment | Effect |
| --- | --- |
| **Point Defence** | Shoots down the first missile that ends a turn within 6 spans of this ship, each turn |
| **Reactive Armor** | The first hit on each arc each turn does 3 less |
| **Ablative Plating** | +8 hull that is lost first and never repaired in a fight; refills between fights |
| **Afterburners** | +3 ring on any turn; each use +2 Heat |
| **Heat Sink** | Vent clears 3 more Heat; immune to Thermal for the first hit each fight |
| **Shield Capacitor** | Shields not used in a turn carry over, up to +2 per arc |
| **Damage Control** | Clears Burning, Breached or Corroded on this ship once a turn, free |
| **Targeting Computer** | No long-range penalty; point blank +1 more |
| **Jammer** | Enemies more than 12 spans away cannot target this ship with guns; seekers aimed at it lose seeking |
| **Cold Running** | While at 0 Heat, this ship cannot be targeted beyond 15 spans |
| **Tractor Projector** | Gives the Tractor Beam ability (section 5) |
| **Command Relay** | +1 command on any turn this ship is within 8 spans of the flagship |
| **Magazine** | Missile and mine launchers on this ship reload 1 turn faster |
| **Hangar Extension** | +2 craft in the bay |
| Faction: **Ordinal Barracks** (Asc) | +3 maximum Ordinals |
| Faction: **Wardroom** (Con) | +1 officer slot on this ship |

## 8. New statuses

Each needs a `Gloss` term, an icon and a hull overlay. Colours follow the families `Gloss` already uses for
statuses (Danger red for what hurts or pins a ship, Hazard violet for what takes control away), so no new colour.

| Status | Rule | Gloss colour |
| --- | --- | --- |
| **Tethered N** | Cannot end a move more than N spans further from the ship that tethered it; drops by 1 a turn | Danger (like Snared) |
| **Jammed N** | Its guns reach N x 3 spans less; drops by 1 a turn | Hazard (like Hushed) |
| **Silenced** | Bosses only (the Silence): no orders, no abilities but move and fire, for 1 turn | Hazard |
| **Shoved** | Not a status: an instant push, shown as a streak. Shoved into a rock: 2 dmg | Danger |

Heat (orange) becomes an enemy-facing mechanic through Thermal weapons; Overheated already exists.

## 9. Relics (36 new, plus 8 boss trophies)

Today's 24 relics lean on Burning, Ionised, focus fire and range bands. The new ones give every build a spine and
add two new kinds: **cursed** relics (strong with a cost) and **boss trophies**. All whole numbers.

### Build relics (24)

| Build | Relic | Effect |
| --- | --- | --- |
| Rail | **Tungsten Cores** | Rail pierce does full damage, not half |
| Rail | **Plumb Line** | +2 damage to a ship hit while it is lined up behind another |
| Arc | **Copper Halo** | Arc weapons jump 1 more time |
| Arc | **Ground Fault** | An arc jump onto a craft destroys it |
| Graviton | **Lodestone** | Pushes and pulls move 2 spans further |
| Graviton | **Shatter Point** | A ship shoved into a rock takes 4, not 2 |
| Thermal | **Kindling Doctrine** | An enemy that goes Overheated also becomes Burning 2 |
| Thermal | **Feverglass** | Your Thermal weapons add 1 more Heat |
| Missile | **Wide Racks** | Swarm Rockets fire 2 more rockets |
| Missile | **Fuse Discipline** | Your bursts do not hurt your own ships |
| Missile | **Paper Trail** | Your missiles that are shot down give +1 command next turn |
| Lance | **Cold Optics** | Your first lance shot each fight does +4 |
| Kinetic | **Shell Hoist** | Kinetic hits on Breached arcs do +2 |
| Craft | **Flight Deck Chits** | Craft launched this turn may act at once |
| Craft | **Mother's Lantern** | Your craft within 6 spans of the carrier have +1 damage |
| Brawler | **Grapnel Teeth** | Your ships within 4 spans of an enemy have +1 armor on every arc |
| Positional | **Tow Charts** | Tugs tow 2 spans further and may tow enemy wrecks they touch |
| Brander | **Martyr's Fuse** | Brander detonations reach 1 span further and set Burning 5 |
| Wide fleet | **Quorum Bell** | +1 command for each ship past your third, on the first turn |
| Tall fleet | **Lone Star** | While the flagship is your only ship, it has +2 actions |
| Defence | **Patient Hull** | A ship that did not fire this turn regains 2 shields on every arc |
| Heat | **Bleed Valves** | Venting also deals 1 damage to every enemy within 3 spans per 2 Heat vented |
| Status | **Contagion Logic** | When a ship with any status is destroyed, its statuses pass to the nearest enemy within 4 spans |
| Status | **Ledger of Wounds** | Each different status on an enemy gives your hits on it +1 (max +3) |

### Map and economy relics (6)

| Relic | Effect |
| --- | --- |
| **Prize Court Seal** | Prize hulls join at 75 percent hull, not half |
| **Smuggler's Lane** | One jump lane each sector costs nothing and does not move the rivals |
| **Black Book** | Black Market prices -25 percent |
| **Spare Keel** | The first ship you lose in a run returns after the fight at 1 hull |
| **Rival's Dispatch** | See both rivals' next two moves on the race track |
| **Grave Map** | Each sector, one wreck field on the map becomes a free salvage node |

### Cursed relics (Silence-touched; 6, offered only at Relic Sites and by the Silence)

| Relic | Gain | Cost |
| --- | --- | --- |
| **Hollow Crown** | +1 action on the flagship | The flagship loses 4 max hull each sector |
| **The Quiet Engine** | Your ships never gain Heat from abilities | Shields regenerate 1 less on every arc |
| **Unwritten Order** | +2 command every turn | One random order in hand is Silenced each turn |
| **Second Shadow** | Each fight starts with an Echo of your flagship on your side (half hull) | The Silence boss gains one more phase |
| **Hungry Map** | Every node gives double scrap | The rivals move 1 node faster each sector |
| **Last Light** | Your flagship cannot drop below 1 hull once per fight | Max hull of every other ship -25 percent |

### Boss trophies (8): listed with each boss below. The Last Door gives none; the Silence ends the run.

## 10. Bosses

Nine bosses, each with its own ships. They follow three rules:

1. **One signature rule per boss** that changes how you fight, readable in one sentence.
2. **Telegraphed:** every big move shows as an intent one turn ahead (the existing intent icons, plus a ring or line
   on the table).
3. **Built from parts:** big bosses are several linked pieces, each a ship in Core with its own hull. This beats one
   huge sprite twice: parts can be destroyed one by one (tactics), and each part is drawn at normal sizes (128 to
   176 px), so no 256 px drawing is needed and the one-pixel rule holds.

### Where they appear

| Fight | Pool | Notes |
| --- | --- | --- |
| Sector 1 gate | Rival flagships (today: Venn, Dray, Inquisitor, Thale) | Unchanged |
| Sector 2 gate | Gallows Reach, The Undertow, Parhelion | One per run by seed |
| Sector 3 gate | The rival super-flagship: Lumen Tribunal, The Assembly or The Anthem | The rival you are racing |
| Sector 3 optional | The Quarry Engine | A super-elite node you may hunt for a cursed relic choice |
| The Approach | The Last Door, then the Silence | Two fights back to back, no shipyard between |

### 10.1 Gallows Reach (the Magpie Moot)

*Salvagers who strip the dead of every fleet and sell the parts back to the living.*
Commander: **Matron Ysolde Crane**, who speaks in prices.

- **Ship:** a long welded hulk (176 px) of mismatched sections: a white ceramic prow, a navy drum, a violet resin
  keel, cranes along the spine. Two escorts: **Pickers** (frigates with grapple arms).
- **Signature: Strip.** Its Grapple Crane (12 spans, 3 dmg) tears a weapon off the ship it hits: that weapon cannot
  fire for the rest of the fight, and Gallows Reach mounts it and fires it back at you from its next turn. Destroy
  the crane section to get every stolen weapon back at once.
- **Parts:** prow (guns), crane (the grapple; 14 hull), keel (the core).
- **Phases:** at half hull it scuttles cargo: 4 drifting crates (debris that blocks fire) appear round it, each
  worth +5 scrap if a ship of yours touches one.
- **Tells:** the crane's intent names the weapon it will take.
- **Tests:** whether your fleet has more than one way to deal damage.
- **Trophy: Crane's Tally.** Once per fight, one of your weapons steals: its first hit disables an enemy weapon for
  2 turns.
- **Art:** 1 hulk + 1 crane part + 1 escort, rust and hazard yellow; prompt from section 3.

### 10.2 The Undertow (Order of the Anchor)

*Monks who hold a dead star's gravity in a lens, and believe every fleet that comes this way is falling.*
Commander: **Abbot Ferrant**, calm, never raises his voice.

- **Ship:** concentric rings round one mirrored lens (160 px), sodium-yellow lights. Escorts: **Weights** (slow
  frigates that are hard to move).
- **Signature: the Well.** At the start of every round every ship on the table, friend and foe, slides 3 spans
  toward the Undertow, and so do rocks and wrecks. Ships that end inside 4 spans of it take 3 damage.
- **Lens Pulse** (every third turn, shown a turn ahead as a ring): pushes everything within 10 spans out 8 spans.
  Ships shoved into rocks take 2.
- **Phases:** at half hull the pull becomes 5 spans, and the lens can be hit only from its open side: a rotating gap
  in its shield ring (moves one arc a turn, shown on the table).
- **Tests:** movement and positioning; graviton and tug builds shine.
- **Trophy: Anchor Stone.** Your ships cannot be pushed, pulled or Tethered.
- **Art:** 1 ring ship + 1 escort; the shield ring is an effect sheet.

### 10.3 Parhelion (the Mirrorwork)

*An Antecessor replicator gone wild, building copies of itself out of light and asteroids.*
No commander: it speaks only as reflected copies of your own hails.

- **Ship:** a mirror-chrome octahedron (144 px) with prism edges, attended by **Shards** (small octahedra, 40 px).
- **Signature: Refract.** Lance and beam hits on any Mirrorwork ship bounce: half the damage (rounded down) goes to
  the nearest other ship within 6 spans, which can be your own.
- **Split:** a Shard that is destroyed splits into two Splinters (24 px, 3 hull). Splinters do not split. Kinetic
  and Arc weapons are good here; Flechette and Flak clear Splinters.
- **Build:** every second turn Parhelion turns a rock into a new Shard (shown a turn ahead). Rocks are its
  ammunition: Tugs can drag them away, Gravity Bombs can clear them.
- **Phases:** at a third of its hull it folds into a ring of six mirrors round the table edge and Refract becomes
  full damage for 2 turns.
- **Tests:** lance-heavy fleets must adapt; rewards Arc, Flechette and Rail.
- **Trophy: Sundog Prism.** Your lance hits also deal 2 to the nearest other enemy within 6 spans.
- **Art:** 3 sprites (Parhelion, Shard, Splinter). Octahedra are symmetric: draw fewer facings and rotate.

### 10.4 The Lumen Tribunal (Ascendancy super-flagship)

*The Prime's court afloat. It does not fight; it passes sentence.*
Commander: **the Ninth Voice**, an Ordinal who speaks for the Prime (Kade's Ordinal brief applies to the portrait).

- **Ship:** a great crescent (core, 176 px) and **three Judges** (128 px crescents) that hold station round it.
- **Signature: Sentence.** Each turn the Tribunal names one of your ships (shown in red). Next turn all three
  Judges fire their lances at it. Break the sentence: destroy a Judge (each lost Judge removes a third of the
  volley), put the ship out of their arcs, or kill the core's Herald Spire part, which stops sentencing for 2 turns.
- **Ordinal Darts:** relaunched every turn (as today's darts).
- **Phases:** when every Judge is gone the core turns to face you and fires its spinal lance every turn.
- **Tests:** target priority and arcs.
- **Trophy: The Ninth Voice's Seal.** Once per fight, name an enemy: all your ships do +2 to it next turn.
- **Art:** core + Judge + Herald Spire part.

### 10.5 The Assembly (Concord super-flagship)

*Seven hulls lashed together into a floating parliament. It argues while it fights.*
Commander: **Speaker Halloran Vey** and the seven delegations.

- **Ship:** seven sections round a drum hall (each 96 to 128 px, linked by cables): Guns, Shields, Hangar, Yard,
  Engines, Lantern, the Hall.
- **Signature: the Vote.** Each turn the sections vote on one of three motions (shown with counts): Broadside (every
  gun fires), Shelter (shields +2 on every arc of every section), or Launch (4 gunships). Each living section has one
  vote, and each favours one motion. Killing sections changes what the Assembly can pass. You can read the next
  vote and pick which section to kill to swing it.
- **The Hall** holds the Speaker: destroying it ends the fight even if sections remain (they surrender).
  Its shields are the highest; Shelter makes it near untouchable.
- **Tests:** reading the board and planning two turns ahead.
- **Trophy: Speaker's Gavel.** Once per fight, cancel one enemy intent.
- **Art:** 7 section sprites, all Concord drum language, plus a cable effect.

### 10.6 The Anthem (Chorus hive-queen)

*The Chorus's voice at its loudest. Every ship in its synapse is part of it.*
No portrait: a pattern of light that pulses with the song.

- **Ship:** a five-prong Chorus capital (176 px), with a ring of resin vanes; **Motes** and **Choristers** escort.
- **Signature: One Body.** Damage to any Chorus ship in its synapse (14 spans) is split: half to the ship, half
  (rounded up) to the Anthem. Kill the escorts and you hurt the queen; ignore them and they shield her.
- **Song:** every third turn, every one of your ships within 8 spans is Hushed (an action less).
- **Phases:** at half hull it sheds its vanes (4 new Choristers, Feral). The synapse shrinks to 8 spans.
- **Needs:** the Chorus as an enemy (today it is only a player faction). Its enemy encounters come with this boss.
- **Trophy: Anthem Shard.** Your ships within 6 spans of your flagship take 1 less damage from every hit.
- **Art:** 1 capital (the redrawn Chorus language) + vane effect.

### 10.7 The Quarry Engine (Antecessor miner)

*A mining machine older than any fleet, still cutting the reef into pieces for builders who died ages ago.*

- **Ship:** a basalt-black hulk with pale gold inlay and two great cutting arms (176 px core + 2 arm parts).
- **Signature: Quarrying.** Its cutting beams cut rocks into debris and throw them: **Rock Throw** (any rock within
  10 spans, 6 dmg, leaves debris where it lands). The table changes every turn; cover is ammunition.
- **Arms:** each arm has its own hull; with both gone it can no longer throw, only ram.
- **Optional fight:** a super-elite node in Sector 3. Win: pick one of three cursed relics, or a free Spinal Rail.
- **Trophy: Quarry Key.** At the start of each fight, remove up to 2 rocks from the table, or add 2.
- **Art:** core + arm; reuses the Antecessor language of the Last Door.

### 10.8 The Last Door (Antecessor guardian)

*A ring of slabs at the Silence's threshold. It was built to keep something in.*

- **Ship:** eight basalt slabs (96 px each) orbiting a dark core. Dormant until the first shot or the third turn,
  whichever comes first: then the gold inlay lights white.
- **Signature: the Door.** The slabs turn round the core 1 position a turn. The core can be hit only through the
  gap where a slab is missing, and only from that side. Killing slabs widens the gap.
- **Sentinels:** each turn, the two slabs nearest your fleet fire a 4-damage lance.
- **Phases:** with four slabs gone the ring spins twice as fast and the core fires a beam along the gap.
- **Tests:** patience and positioning; rewards Siege (fires over slabs) and Graviton (shoves slabs).
- **Trophy: none.** The Silence follows at once. Winning gives a full repair and one relic choice before it.
- **Art:** slab + core (two sprites), very symmetric.

### 10.9 The Silence (final)

*It is not a ship. It is where the stars stop.* (The spec's twist: it lured the Antecessors here and killed them.)

- **Body:** five **Hollows**, parts of negative space (void black, white rim, the backdrop's stars show through):
  the Mouth (core), two Hands, two Eyes. Hollows are drawn as masks on the backdrop, so they cost almost nothing to
  draw: the look is a shader.
- **Signature: Echoes.** Each phase the Silence makes copies of your own ships, drawn in its negative style (your
  sprites through the same shader), with your weapons at half hull. Your build is the fight.
- **Silence fields:** the Eyes paint a 6-span zone a turn ahead; ships in it are Silenced next turn.
- **Phases:**
  1. Echoes of your two smallest ships; the Hands strike with lances.
  2. The Eyes open: Silence fields; Echo of your strongest ship.
  3. The Mouth opens: every turn it unmakes one order in your hand for the rest of the fight. Kill the Mouth.
- **Race variants:** arrive first and it is waking (phases 1 and 3 only). Arrive second and the leading rival's
  fleet is already fighting it: their ships are on the table as a third side that shoots whoever is nearest; win
  and you take the Silence past both. Cursed relic Second Shadow adds a phase.
- **Art:** almost all shader and recolour; a pilot shot decides the look. PixelLab only for the Hollows' rim shapes
  (5 small sheets).

## 11. Production budget

PixelLab Tier 2: 4,800 generations a cycle, next refill **Dec 26**; 5 a day bonus after that runs out. Per-hull
figure: 25 generations for 8 drawn facings with retries (the other 8 are rotsprite), per `FleetExpansionPlan`.

| Work | Count | Each | Generations |
| --- | --- | --- | --- |
| Redraws, Priority A | 18 hulls | 25 | 450 |
| Planned hulls without art | 18 hulls | 25 | 450 |
| New role hulls | 9 hulls | 25 | 225 |
| Boss parts and escorts | ~28 sprites | 25 | 700 |
| Craft and missiles | 14 small sprites | 12 | 170 |
| Effect sheets (VFX workbench) | 20 | 8 | 160 |
| Backdrops and table props | 9 backdrops, 20 props | | 150 |
| Icons (relics 44, weapons and missiles 22, equipment 16, statuses 8) | ~90 | batches | 120 |
| Portraits (6 commanders, scar layers) | 12 | 4 | 50 |
| Event pictures | 15 | 4 | 60 |
| Sound effects (Tier 2 has them) | ~40 | 2 | 80 |
| **Subtotal** | | | **2,615** |
| Buffer +35% (retries, rejects, Kade's redos) | | | 915 |
| **Plan for** | | | **~3,500** |

Two cycles, so Kade can review between waves:

- **Cycle 1 (Dec 26 to Jan 26), ~2,000:** pilots first (the Blade at 96 px; one Chorus ship in the new look; one
  Magpie section), review, then every Priority A redraw, craft, effect sheets, Sector 2 bosses, status icons.
- **Cycle 2, ~1,500:** planned and role hulls, the Sector 3 and Approach bosses, backdrops, relic icons, portraits.

Keep about 500 of each cycle unspent until the last week, for redos.

## 12. Code phases

Each phase ends with tests passing (every rule change gets a test) and a `field_sim` run for both factions.

| Phase | What | Sessions |
| --- | --- | --- |
| 1 | Statuses: Tethered, Jammed, Silenced; Shoved pushes and rock damage; `Gloss` terms and icons | 1 |
| 2 | Weapon families: Rail pierce, Arc jumps, Graviton push and pull, Thermal heat; the 12 weapons; enemy AI uses them. Thermal needs every enemy hull to have a heat cap and the AI to vent | 2 |
| 3 | Missiles: the 9 new ones; Point Defence and Decoy | 1–2 |
| 4 | Equipment: 16 systems as hold items | 1 |
| 5 | Ship roles: the 5 role traits; the 9 hulls on placeholder art | 1–2 |
| 6 | Relics: 30 build and map relics, 6 cursed (Relic Sites), hooks in `OpenPerks` and `RunRules` | 1–2 |
| 7 | Boss framework: linked parts, phases by hull, table-wide rules (pull, rotating gaps), scripted intents | 2 |
| 8 | Bosses, one per session after the framework: Sector 2 three first | 5–6 |
| 9 | Run length: Sector 3 and the Approach; the Chorus as an enemy for the Anthem | 2 |
| 10 | Art drop-in waves as cycles land; the Silence shader | 1–2 |

Phases 1 to 6 can run before any art (placeholders and recolours). Bosses wait on phase 7 and, for the look, on
cycle 1.

## 13. Decisions for Kade

1. **Run length:** go to 3 sectors plus the Approach (the spec), or keep 2 and put the new bosses in a pool per
   sector?
2. **Cursed relics:** in, or keep relics simple?
3. **The Silence's look:** negative-space shader (cheap, strange) or drawn hollows like the rest?
4. **The Chorus as an enemy** (needed for the Anthem): yes, or swap the Anthem for another neutral boss?
5. **Pilots first:** OK to spend ~60 generations on Dec 26 on three pilots before the big wave?

## 14. Progress (Dec 10, 2026)

Code phases 1 to 6 are done on `iso-prototype`, all on placeholder art (existing icons and sprites). 560 EditMode
tests pass. Bot win rates over 40 field runs: Ascendancy 23, Concord 25, Chorus 24.

| Phase | Commit | What is in |
| --- | --- | --- |
| 1 | `5322dfc` | Tethered, Jammed, Silenced, Shove (2 dmg into a rock) |
| 2 | `d5ec7ac` | Rail, Arc, Graviton, Thermal; 12 weapons plus the Chorus's three; enemy heat (an enemy at its cap holds fire and vents); one ship of an elite, gate or commander fleet carries a family gun |
| 3 | `2b1981b` | Swarm Rockets, Hunter-Killer, Breaching, Ion, Lance, Boarding and Heavy torpedoes, Gravity Bomb, Mine Spread, Decoy Drone, Point Defence |
| 4 | `251b1e2` | 13 systems: Reactive Armor, Ablative Plating, Afterburners, Heat Sink, Shield Capacitor, Damage Control, Targeting Computer, Jammer, Cold Running, Tractor Projector, Command Relay, Magazine, Hangar Extension |
| 5 | `7e603f2` | Roles: monitor, interdictor, tug, brander, siege; 12 hulls for sale (4 a faction) |
| 6 | `1b68f08` | 23 build relics, Prize Court Seal, Spare Keel |

Where the code differs from the plan above:

- **Tethered:** the line is as long as the two ships were apart when it caught, plus 1 span a turn of the tether.
- **Enemy heat:** an enemy's cap is a sixth of its hull (4 to 10); at the cap it holds fire for a turn and vents all.
- **Tug:** the tow cable shoves enemy ships 4 spans (push or pull). Towing friends, wrecks and rocks is not built.
- **Ablative Plating** is +8 hull at the start of each fight (a Repair in the fight can mend it).
- **Damage Control** is automatic at the start of the ship's turn, not a button.
- **Sun Lance** does not raise the firer's heat cap.
- **Enemy tuning** went up to hold the balance: Ascendancy run 210/188 (was 200/180), Concord run 155/138 (was 145/130).

Not built:

- Systems: Ordinal Barracks, Wardroom (they change the run, not the fight).
- Relics: Flight Deck Chits (craft already act the turn they launch), Smuggler's Lane, Black Book, Rival's Dispatch,
  Grave Map, and all six cursed relics (decision 2 below is still open, and there are no Relic Sites yet).
- All art: new weapons, systems, relics and hulls borrow existing icons and sprites; the new statuses borrow the
  snare and hush chips.

Decision 1 is made (Dec 10): **3 sectors plus the Approach.** The run stays at 2 sectors in the data until the
bosses for Sector 3 and the Approach exist, so the extra sectors are not filled with repeated gate fights.

| Phase | Commit | What is in |
| --- | --- | --- |
| Feel | `099d49b` | Feedback for shoves, tethers, heat, fire ships and chained shots |
| 7 | `ce7dd20` | Boss framework in `Core/Open/OpenBoss.cs`: phases by hull, moves declared a turn ahead (`Telegraphs`), a rule for the whole table each round, parts that ride with a core, a shield ring with one open side, anchored ships. First boss: **the Undertow**, one of the Sector 2 gate fights (the other is the faction's own gate-holder) |

The Undertow as built: 40 hull and a 3-damage lens beam before the run's enemy tuning; the Well from round 2; the
pulse every third round; at half hull the pull is 5 and the ring opens on one side, moving a side a round. Its
trophy, Anchor Stone, is in. It borrows the Menders' Oath sprite and has no portrait.

Decision 4 is made (Dec 10): **the Chorus is an enemy.** It is built, ahead of the Anthem:

- **Ships** (`ChorusUnits`, ids `cho_foe_*`): Chorister, Lesser Cantor, Dirge Cantor, Bile Cantor, Brood Cantor and
  motes, on the Chorus sprites already drawn.
- **Synapse on the enemy's side:** a Lesser Cantor's synapse reaches 9 spans (a teal ring on the table). Its ships
  inside it hit for 1 more and regrow 1 hull a turn, by the same rule as a Chorus player's. Outside it a ship is
  Feral: no bonus, and it fires at the nearest of your ships it can hit, whatever that is. Destroy the Cantor and
  there is no synapse and no Feral. (A first version let a Feral enemy fire twice; the bot lost every such fight.)
- **Hard fights:** the lead ship's signature is an Acid maw (Corroded 1, or 2 at a gate); the third ship carries a
  Synapse arc or an Undertow tendril.
- **Fights:** seven in each of the Ascendancy's and the Concord's encounter files (`cho_*`), about a third of the
  easy, standard and elite fights in both sectors. Fleets without a Cantor are plain ships.
- **Tuning:** the Ascendancy's run file has `chorusEnemyDamagePercent` and `chorusEnemyHullPercent` (155 and 138),
  because its usual enemy needs a bigger multiplier than Chorus ships do. Each Chorus fight sits inside the range of
  the other fights of its kind for the bot; 40-run sims: Ascendancy 24, Concord 23, Chorus 24 wins.
- **Not built:** the Anthem itself (Sector 3), Chorus rare variants, a Chorus rival commander, hex-board AI of its own.

**Gallows Reach is built** (phase 8, first of two): the third Sector 2 gate fight, `gallows` in `OpenBoss.cs`.

- **Shape:** a moored keel (40 hull before tuning, the core) with two parts that die with it, a Prow battery (16) and
  the Grapple crane (14), and the encounter's two escorts as Pickers, whose Grapple arms Tether for a turn.
- **Strip:** every second round the crane names a weapon and the ship it is on, with its 12-span reach drawn as a
  ring. If that ship is still inside on the enemy's turn it takes 3 and loses the weapon; the keel mounts a copy
  (at most 6 damage) and may fire it. Destroy the crane and every weapon comes home. It never takes the fleet's last gun.
- **Half hull:** 4 cargo crates appear round it. They block fire like wrecks; a ship of yours that ends a move within
  2 spans of one takes it for 5 scrap, paid on a win (`OpenBattle.Salvage`).
- **Trophy:** Crane's Tally. Once per fight, your first hit on an enemy ship takes its hardest gun for 2 turns.
- **Differs from the plan:** it is moored, not moving (parts keep a fixed offset, so a turning core would leave them
  behind); the Pickers' Tether is what holds you inside the ring. The crane takes a weapon every second round, not
  every round. It borrows the Quiet Ledger, an escort and a skiff sprite and has no portrait.

**Phases 8 and 9 are done in code** (Dec 10, commit `06ddc1d` and the one after): every boss in section 10 is
built, on placeholder art, and the run is three sectors and the Approach. The later bosses are in
`Core/Open/OpenBossLate.cs`.

| Boss | Where | As built |
| --- | --- | --- |
| Parhelion | Sector 2 gate pool | Refract (a lance hit bounces half to the nearest other ship within 6 spans), Shards split into 2 Splinters (craft), a Shard built from the marked rock every 2 rounds (at most 4), full Refract for 2 rounds at a third of its hull. Trophy: Sundog Prism |
| Lumen Tribunal | Sector 3 gate (Concord and Chorus runs) | Names a ship each round (your weakest); every Judge fires a lance down its fore arc at it. Herald Spire: no sentences for 2 rounds. No Judges left: the core gets a Spinal lance. Darts every turn. Trophy: the Ninth Voice's Seal |
| The Assembly | Sector 3 gate (Ascendancy and Chorus runs) | Six sections and the Hall vote each round (count shown); Broadside, Shelter (+2 shields that stay, to 6) or Launch (4 craft). The vote is counted again when it is taken, so a section killed that turn swings it. Hall dead: the rest surrender. Trophy: Speaker's Gavel |
| The Anthem | Sector 3 gate (Ascendancy and Concord runs) | One Body (half of a hit on a Chorus ship in its 14-span synapse goes to the Anthem), the Song every 3 rounds (Silenced within 8 spans), 4 Feral Choristers and an 8-span synapse at half hull. Trophy: Anthem Shard |
| Quarry Engine | One of Sector 3's elite fights | Each arm throws a rock within 10 spans a round where its ring shows (6 damage within 2 spans, debris left). Trophy: Quarry Key |
| The Last Door | The Approach's gate | Dormant until shot or round 3. Three slabs on four sides, turning a place a round; the core is hit only where no slab stands. One slab left: two places a round and a core beam. Winning opens the sector-clear screen (repair and a relic), then the Silence at once |
| The Silence | After the Last Door | Echoes of your two smallest ships at the start (your guns, half hull); Hands with lances; at two thirds the Eyes paint Silence fields and an Echo of your strongest ship joins; at one third the Mouth unmakes an order a turn. Reached ahead of the rival it is waking: no Eyes phase, the Mouth opens at half |

Where these differ from section 10:

- **Trophies that needed a button are automatic:** the Seal marks the first enemy you hit (Marked 6), the Gavel
  strikes out the first enemy shot at your flagship, Crane's Tally takes a gun on your first hit, Quarry Key clears
  the 2 rocks nearest your flagship.
- **The Tribunal, the Assembly, the Quarry Engine, the Door and the Silence do not move** (parts keep a fixed offset).
  Parhelion and the Anthem do.
- **Parhelion's ring of six mirrors** is not built; its last phase is the full-strength Refract only.
- **The Song Silences** (move and fire only) instead of taking an action.
- **The Last Door** has three slabs on four sides, not eight in a ring; all living slabs fire once awake.
- **The Quarry Engine** gives its trophy and an elite's reward, not a cursed-relic choice (decision 2 is open).
- **The Silence's third side** (the rival's fleet already fighting it when you arrive second) is not built, and it
  has no shader: it borrows ship sprites like the rest.
- **Run length:** `sectors` is 4 in each run file. Sector 3's ordinary fights are Sector 2's, tougher by
  `deepHullPercent` and `deepDamage` a sector; bosses past Sector 2 are tougher by `deepBossHullPercent` and
  `deepBossDamagePercent` (35 and 15), because without it the bot that reached Sector 3 never lost again. The hex
  game still ends at the second gate. Bot wins over 20 full field runs: Ascendancy 9, Concord 5, Chorus 10.
- **Also built from the open lists:** Smuggler's Lane; an officer's craft bonus and a commander's point-defence
  refit now work on the field; the Breaker's Yard prototype no longer lists each order twice.

Decision 2 is made (Dec 11): **cursed relics are in.** All six are built (`RelicDef.Cursed`, never in the ordinary
pool):

| Relic | Gain | Cost | As built |
| --- | --- | --- | --- |
| Hollow Crown | +1 action on the flagship | 4 max hull each new sector | Floor of 8 max hull |
| The Quiet Engine | No Heat from abilities | Shields regenerate 1 less on every arc | Heat from enemy weapons and clouds still lands |
| Unwritten Order | +2 command every turn | One ready order, at random, cannot be given that turn | |
| Second Shadow | An Echo of your flagship fights for you (its guns, half its hull, 2 actions) | The Silence has a third more hull | The plan's "one more phase" became hull |
| Hungry Map | Double scrap from fights | Rivals gain 1 tenth of a node more a jump | Data only (`scrapPercent`, `rivalRate`) |
| Last Light | Once a fight the flagship is left at 1 hull | Every other ship has 25 percent less max hull in fights | |

Where they come from: the third relic offered at every gate past the first is a cursed one, and two **Relic Site**
events (`relic_site_crown`, `relic_site_light`) each name two with a way to leave. The Quarry Engine still gives its
trophy, not a cursed choice.

Play-tested on screen (Dec 11): every boss forced through its later phase with no errors, the cursed offer at a
gate, a Relic Site, and Second Shadow on the table. One fix came of it: the Quarry Engine reaches rocks 20 spans
away (at 10 it found none to throw in a real fight).

Still not built, and why:

- Black Book (there is no Black Market), Rival's Dispatch and Grave Map
  (map screens of their own), Ordinal Barracks and Wardroom (run-level items), Tug towing of friends and rocks.
- A Chorus rival commander and Chorus rare variants; sector art, portraits and sprites for everything in this section.
