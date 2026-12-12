# UI review, December 2026

Scope: every screen I could open on `iso-prototype` at 1920x1080, Ascendancy run, seed 11. Screenshots are in
`ArtSource/Screenshots/UiReview/` (untracked). Nothing in the game was changed for this review.

Not seen, so not judged: the map with no dialog over it (a new run always opens the Edict), the starter picker,
the perk choice, the relic choice with relics in it, the Council with motions, arrival scenes, tooltips, the
field coach and tutorial, and the hex screens (off the menu).

## The verdict in five lines

1. The game has one look, and it is the generic one: near-black navy, a single thin cyan outline round everything,
   cyan capitals on buttons. It is tidy and consistent. It is also what any space game's "holo HUD" looks like.
2. The most distinctive things the game owns are barely used: the blackletter title face, the brass, the
   Ascendancy's pale ceramic and gold, and its voice ("logged, numbered and filed").
3. There is no hierarchy. A panel, a card, a button, a tab, a clickable row and a read-only row are the same
   rectangle with the same outline. Nothing says "this is the main action".
4. Text is small and runs too wide. Body lines reach 110 to 150 characters; the key run numbers (scrap, crew) are
   the smallest things on the map.
5. Battle is the strongest screen and suits the glass. The menus, the dock and the story screens are where the
   look goes flat.

## A direction: instruments and documents

Keep the glass, and give it a job. Split the UI into two materials by what the thing *is* in the fiction.

| Material | Used for | Look |
| --- | --- | --- |
| Instrument (glass) | Battle table, sector map, hangar, shipyard | What you have now: dark glass, thin line, numbers in Mono |
| Document | Edict, event, hail, briefing, sector cleared, reward, endings | Opaque plate from the steel and brass kit, blackletter heading, a seal or stamp, body text in a narrow column |

Why this fits: the Ascendancy is a bureaucratic theocracy. It issues edicts, files losses and numbers its crew.
Words that come from someone should look issued. Readouts should look measured. The kit for both already exists
(`ui_plate`, `ui_header`, `ui_chip` beside the glass panes), so this is a re-assignment, not new art.

Then three rules on top:

- **Faction owns the accent.** Cyan is the Gloss colour for shields, and it is also every border and every button.
  Give the frame colour to the faction: Ascendancy pale gold on ceramic white, Concord its amber and navy, Chorus
  violet and teal. Cyan goes back to meaning shields only.
- **Blackletter for every proper name.** Sector names, edict titles, the commander's name, endings. Today it shows
  on the title, the briefing and the endings, and "Sector II - The Kessane Drift" gets plain capitals.
- **One primary button per screen.** Filled brass (or faction colour), dark text. Everything else stays outlined.

## Patterns across the whole game

### Negative

- **Same outline for everything.** In the battle prompt, the read-only enemy rows look exactly like the clickable
  choice rows in an event. In the reward and the edict, the cards are the choice but have no button, while the
  two real buttons under the reward are the *lesser* options.
- **No primary action.** Simulate and Engage, Take nothing and Patch up, Main menu and New run: equal weight
  every time.
- **Kickers on every popup.** `Ui.PopHeader` puts a small brass capital line over each title. "From Lumen - by the
  hand of the Prime" earns it. "Event", "Battle", "Shipyard" over "Drydock" and "After action" do not.
- **Capitals everywhere.** Headings, buttons, labels, tags, names. With one weight of one face, capitals are the
  only emphasis, so nothing is emphasised.
- **Too many text sizes and colours inside one card.** A reward card has five sizes and six colours in 200 px.
- **Long lines.** Briefing and sector text run about 110 characters; Battle Rules about 150. Comfortable is 60 to 75.
- **Dialogs sit on a half-covered HUD.** The top bar and fleet plates stay lit and get cut off ("FLEET AND HO").
  Either dim the HUD fully or keep dialogs clear of it.
- **Dead space.** Hangar's right 40%, fleet list's lower half, the shipyard's lower third, the event result, the
  hail's quote box. Popups size to content; the full-screen pages do not.
- **Two tab conventions.** Shipyard tabs fill brass when active. Fleet Log tabs dim the active one.
- **Button sizes drift.** Menu has two heights in one stack. "Leave dock" is a small label in a big button.
  Battle's Ranges, Help and Quit are a third of End Turn's height.
- **Cards are a third material.** The riveted steel card frame with murky brown art windows matches neither the
  glass nor the clean ship sprites.
- **Stale words.** Strike a Card says "remove it from the deck". Settings says "synthesized placeholders".

### Positive, keep

- Gloss colours for rules words are consistent and readable.
- Popups have one shape and the exit is always top right.
- Event and briefing art in a framed well reads well.
- Number keys on choice rows are real information.
- The pixel grid holds almost everywhere (exception under Hangar).

### Minor pattern changes

1. Kicker only when it adds a fact (who sent it, which step). Otherwise drop it.
2. Sentence case for body labels and button text below the primary; capitals only for instrument readouts.
3. Three text roles and no others: 16 body, 32 heading, 48 or 64 blackletter display.
4. Text columns capped at about 640 px for 16 px type.
5. Clickable rows get a hover fill and a key number; read-only rows lose their outline.

## Screen by screen

### Main menu
- Negative: the button box sits on the ring gate, the best art in the game. Six stacked buttons of near-equal
  weight is the default menu. The seed field hangs below the box, low contrast, half lost in the art.
- Positive: title and tagline are strong.
- Rebuild: take the box away. Left column, no panel: Continue and New run as large text, the rest as small links,
  seed beside New run. The gate and the three fleets get the screen.

```
 The Silence                         .
 it was broadcast to everyone      (gate art, clear)
 at once                             .

 > Continue run
   New run   seed 548206 [new]
   practice  fleet log  settings  quit
```

### Faction picker
- Negative: "Locked - win a run to hear it" is tiny red text jammed into the picture frame's corner, and the locked
  card is as bright as the others. No visible way to choose (the whole card is the button). A large gap between the
  description and "Fitted". Body text is small for the most important choice in the run.
- Positive: three ships side by side sell the factions.
- Change: tint each card in its faction colour, grey the locked one and centre the lock line, add a "Take command"
  primary at the foot of each.

### Fleet log
- Negative: "NOT YET MET" appears eleven times, larger than the names of ships you have met. Known names come in two
  sizes. The right third is empty. Active tab is the dim one.
- Positive: silhouettes, and the brass and red frames for rares and commanders.
- Change: unknown entries show the silhouette and class only, no words. One name size. Fill the width.

### Settings
- Negative: three rows in a large box; value numbers are tiny; a developer note is in player text. Shake, flashes and
  "ask before burns" live in Battle Rules instead of here.
- Change: all toggles here, reachable from the map and battle Menu.

### Briefing
- Negative: the three "how it works" boxes are the stock three-feature row, with small text in wide boxes.
- Positive: art plus blackletter title is the game at its best.
- Change: make it a document. One column of text beside the art, the three rules as three short lines.

### Sector map (seen only behind dialogs)
- Negative: scrap, crew and darts are the smallest, dimmest text on screen. "Level" on the race track is in a
  different face and colour from everything near it. The hint bar is a full-width strip for one sentence.
- Positive: brass hex nodes and the planet backdrops.
- Change: resources at heading size in their Gloss colours. Needs a proper look with no dialog open.

### Edict
- Negative: two cards with no visible action. "Leaving without choosing takes the first" is a faint footnote for a
  real consequence.
- Positive: Order, Obeyed, Broken is clear and coloured correctly.
- Rebuild: the first screen to move to the document look. Sealed plate, blackletter title, a seal that breaks on
  choice.

### Hangar
- Negative: the ship is drawn rotated off the pixel grid, with thin anti-aliased leader lines and rings, so it
  breaks the one-pixel-size rule. The right 40% is empty. Two empty hardpoint rows read like disabled buttons.
- Positive: hardpoints pinned to the hull is the most original idea in the UI.
- Rebuild: merge List view into it. Use the right side for the selected module's full text and what else fits
  the slot. Draw the ship at a true facing and the lines on the grid.

### Fleet list view
- Negative: a second screen for the same job, half empty, with "To hold" in small type on wide buttons.
- Change: remove once the hangar shows module text.

### Strike a card
- Negative: steel card frames next to glass; art windows are dark brown and hard to read; "deck" language from the
  hex game.
- Change: if cards stay, give them the document plate and brighter art windows. Check this screen still belongs in a
  field run.

### Event and event result
- Negative: the result leaves two thirds of the pane empty with Continue far from the text. Outcome tokens are
  joined by slashes in three colours.
- Positive: art, title, numbered choices.
- Change: document look. Result text takes the choices' place, same pane size, no jump.

### Shipyard
- Negative: the scrap icon repeats on every row, larger than the price beside it. Buy and Fit buttons outweigh the
  item names. The Services tab leaves a column with one line in it. A price you cannot afford turns red but the
  button barely changes.
- Positive: the fleet panel with slot chips on the right.
- Change: price as a brass number, one scrap icon at the top. Unaffordable rows dim whole. Rows fill the height.

### Hail
- Negative: the quote box is half empty; five identical rows.
- Positive: portrait and the larger quote type. Best character moment in the UI.
- Change: commander's name in blackletter; a comms frame in the commander's faction colour.

### Battle prompt
- Negative: Simulate equals Engage.
- Change: Engage primary.

### Reward
- Negative: the three cards are the choice but carry no action; type inside each is chaotic.
- Change: three roles per card (tag, name, effect). Cards get the hover and key number; "Take nothing" becomes a
  text link.

### Sector cleared
- Negative: plain capitals where the briefing used blackletter; long lines.
- Change: match the briefing.

### Battle
- Negative:
  - The ability bar is eight small tiles with two-line labels in very small type.
  - Four group underlines (red, blue, cyan, orange) are not Gloss colours; orange already means heat.
  - The ship's stat block bottom left is a tiny table.
  - "2 ships can still act - Tab" and "Enter ends the turn" sit on screen permanently, against the quiet rule.
  - Burn rings stack up to five dashed ellipses round the ship.
  - The enemy roster repeats what is on the field.
- Positive: plates, selection brackets, the table itself. Glass belongs here.
- Rebuild the bottom bar:

```
 [ship]  hull ====  heat ==   | 1 Lance  2 Broadside  3 Hard about  4 Burn ... |  orders  | END TURN
         shields 4/4/4/4      |   bigger tiles, one line of name, no group colours        |
```

### Battle rules (Help)
- Negative: fourteen paragraphs, 150-character lines, no headings that stand out. It is a wall, and four settings are
  hidden in its corners.
- Rebuild: a paged reference with a topic list on the left, one topic per page, and the Gloss terms linked.

### Battle result and run over
- Negative: both are the stock "small label, big number" grid. The run-over sheet repeats the title.
- Positive: the verdict slam-in on the battle result.
- Change: the run-over sheet as a filed report: the fleet's fate as lines of text in the faction's voice, score last.

### Ending scenes (new, uncommitted)
- Not judged. The version I captured (a still picture, title and story) was replaced while this review was being
  written by animated endings in `Meta/MapEnding.cs` (`ending_eye`, `ending_gate`). I have not seen those on screen.
- What was wrong with the still version, in case it carries over: story text far too small under a large picture,
  and a plain line for a frame.

## Suggested order

1. Primary button, clickable row and read-only row styles (small, touches every screen).
2. Type roles and line length.
3. Faction accent in place of global cyan.
4. Document look on Edict, Event, Hail, Briefing, Sector cleared, endings.
5. Rebuilds: battle bar, Help, main menu, hangar.

## What was done (same day)

Kit (`View/Ui.cs`): a faction tone in place of fixed cyan (`Ui.Tone`, `Ui.SetTone`), a filled primary button
(`Ui.Primary`, the last button of `Ui.PopFooter`), read-only rows without an outline, one tab style (`Ui.Tab`),
a visible action on choice cards (`Ui.CardAction`), blackletter titles for proper names (`PopHeader(named: true)`),
and the document plate (`Ui.Document`, `OpenDialog(doc: true)`).

Screens: main menu without the centre box; faction cards in their own colours; Fleet Log without "Not yet met";
one Settings popup shared by menu, map (new Menu popup) and battle; Battle Rules as fourteen pages; briefing,
edict, event, hail, boss prompt, sector cleared and run-over as documents; larger resource numbers on the map;
shipyard prices as brass numbers with blocked rows dimmed; the hangar lists what the ship does and replaces the
list view; one colour for the battle bar's groups; the End Turn key moved to its tooltip; redundant kickers cut.

A correction to the review: the hangar's ship is a real 16-facing sprite, not a rotated one. Only the leader
lines and rings are off the pixel grid.

Not done:
- Body text size. The body font is a 16 px bitmap and only grows in whole steps (32), so it stays 16.
- Capitals on headings and buttons (the heading face has no lower-case look that holds at this size).
- The battle bar's tile size, the ship stat block, burn rings and the enemy roster.
- Cards (the steel frame) and Strike a Card: hex-game screens.
- The hail in the commander's own colour; a seal on documents (needs art).
- The animated endings in `MapEnding.cs` (another session's work, not looked at).
- Concord and Chorus runs were not looked at on screen in their tones, beyond the faction cards.
