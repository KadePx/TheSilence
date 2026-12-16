using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Silence.View
{
    /// <summary>
    /// The game's vocabulary: every rules word has one colour and one explanation, wherever it is written.
    /// <see cref="Mark"/> finds those words in a piece of text, colours them and makes them hoverable;
    /// <see cref="TipLayer"/> shows the explanation while the pointer is on one.
    /// The colours: green is hull, red is damage and danger, orange is heat, cyan is shields, brass is scrap,
    /// pink is the race (time), gold is relics, violet is hazards.
    /// </summary>
    public static class Gloss
    {
        public sealed class Term
        {
            public string Id, Colour, Title, Text;
            /// <summary>Regex alternatives, without anchors. Matched on word boundaries.</summary>
            public string Pattern;
            /// <summary>Only matched exactly as written (for words that are also ordinary English).</summary>
            public bool CaseSensitive;
        }

        /// <summary>Set by the screens so explanations can name names.</summary>
        public static string Rival = "rival", Crew = "Ordinals", Craft = "darts";
        /// <summary>The run's art prefix ("cho_"): a faction's own picture of a shared card wins over the common one.</summary>
        public static string ArtPrefix = "";

        public const string Race = "f08ab0", Hull = "8cc47a", Danger = "e0664e", Heat = "f0a040", Shield = "7fdcf2", Scrap = "c9a24a",
            CrewColour = "9fc0ff", Relic = "ffc46a", Hazard = "b48cf0", Junk = "c9785a", Approval = "d0864a", Command = "e8c870", Plain = "eef1f6",
            Actions = "a0b4ff";

        // Longer phrases first: the first alternative that matches wins.
        static readonly Term[] Terms =
        {
            new Term { Id = "race", Colour = Race, Title = "The race", Pattern = @"costs time: rivals gain \d+(?:\.\d+)? nodes?|rivals (?:gain|lose|fall back) \d+(?:\.\d+)? nodes?|(?:both )?rival fleets (?:lose|fall back) \d+(?:\.\d+)? nodes?|\d+(?:\.\d+)? nodes?|rival fleets?|rivals?|the race|costs time|dock time|nodes? ahead|nodes? behind",
                Text = "Each jump moves you 1 node toward the gate. Each rival moves 0.8 to 1 node a jump, so you pull ahead only slowly.\n\nRivals also gain 0.4 node when a battle lasts past 12 turns, a full node on a stand-off, 0.3 when you slip past the commander hunting you, and a little for each shipyard service or event that costs time. The track along the top of the map shows where everyone is.\n\nIf the {rival} gets a full node ahead it mines the lanes: every ordinary jump then costs each ship 2 hull. If it is level with you or ahead when you reach the gate, the gate's guard is reinforced." },
            new Term { Id = "jump", Colour = Shield, Title = "Jump lane", Pattern = @"jump lanes?",
                Text = "A dotted cyan lane that skips a node: you gain two nodes for one jump of the rivals' time. Every ship takes 4 hull for the rough passage, and you never see the skipped node. Jump lanes are never mined." },
            new Term { Id = "mines", Colour = Danger, Title = "Mined lanes", Pattern = @"mined lanes?|lanes mined|mined|mines",
                Text = "While the {rival} leads by a full node, every ordinary jump costs each ship 2 hull. To clear it, catch up: take a jump lane, seed false beacons at a shipyard, or stop losing time." },
            new Term { Id = "maxhull", Colour = Hull, Title = "Maximum hull", Pattern = @"max(?:imum)? hull",
                Text = "The most hull a ship can have. Raising it adds that much hull now; lowering it is permanent." },
            new Term { Id = "patch", Colour = Hull, Title = "Patch", Pattern = @"free patch|[Cc]rews patched(?: the fleet)?|PATCHED",
                Text = "After every won fight the crews mend a share of each surviving ship's missing hull for free: a quarter of it, at least 1. Some relics mend more. Field repairs and shipyards mend the rest." },
            new Term { Id = "veteran", Colour = Command, Title = "Veteran", Pattern = @"[Vv]eteran(?:s| I{1,3}\b)?|VETERAN(?: I{1,3}\b)?",
                Text = "Every won fight a ship comes through alive counts toward its rank: Veteran II after 4, Veteran III after 8. Each rank adds 2 max hull and 1 damage to each of its weapons, and the crew picks one perk for that ship. A lost escort's rank goes down with it." },
            new Term { Id = "perk", Colour = Command, Title = "Veteran perk", Pattern = @"Fleet-Footed|Hardened Shields|Opening Salvo|Ready Crew|perks?", CaseSensitive = true,
                Text = "What a veteran ship's crew has learned, picked at Veteran II and III. Fleet-Footed: 2 spans more move. Hardened Shields: 1 more shield on every arc. Opening Salvo: its first shot each fight deals 3 more. Ready Crew: 1 action more on the first turn of each fight." },
            new Term { Id = "mends", Colour = Hull, Title = "Mends", Pattern = @"mends \d+ hull|MENDS \d+",
                Text = "The ship seals its own breaches: that much hull back at the start of your turn." },
            new Term { Id = "junkcard", Colour = Junk, Title = "Junk", Pattern = @"Fire on Deck|Hull Breach|Jammed Mount|junk cards?|junk",
                Text = "Dead cards from the old deck. Field battles never add any, so a field run has none to strip." },
            new Term { Id = "hull", Colour = Hull, Title = "Hull", Pattern = @"hull points?|hull",
                Text = "A ship's health. At 0 the ship is destroyed and its abilities go with it. Damage stays between battles: each won fight patches some of it for free; mend the rest at a shipyard, by patching up after a fight, or with a Repair ability." },
            new Term { Id = "salvage", Colour = Scrap, Title = "Salvage", Pattern = @"salvage",
                Text = "The scrap a won battle pays. Hazards and some replies raise it." },
            new Term { Id = "scrap", Colour = Scrap, Title = "Scrap", Pattern = @"scrap",
                Text = "The fleet's currency. Won in battles and events; spent at shipyards on repairs, abilities, ships, refits and services." },
            new Term { Id = "biomass", Colour = Scrap, Title = "Biomass", Pattern = @"biomass", CaseSensitive = false,
                Text = "What the Chorus grows from, taken from what it breaks in battles and events. Spent at a Spawning Ground on regrowth, new organs and new organisms." },
            new Term { Id = "spawning", Colour = Scrap, Title = "Spawning Ground", Pattern = @"Spawning Grounds?",
                Text = "The Chorus's dock: regrow hull, grow organs and bud organisms, paid in biomass. Every service costs time, as at a shipyard." },
            new Term { Id = "spawn", Colour = CrewColour, Title = "Spawn", Pattern = @"Spawn\b",
                Text = "The Chorus's loose living matter. Some abilities Expend it for a stronger effect. A little regrows after each victory; a Spawning Ground grows more." },
            new Term { Id = "ordinals", Colour = CrewColour, Title = "Ordinals", Pattern = @"Ordinals?",
                Text = "The Ascendancy's crew, grown to be spent. Some abilities Expend them for a stronger effect. At 0, every fleet order costs 1 more command. A few come back after each victory; shipyards decant more." },
            new Term { Id = "crew", Colour = CrewColour, Title = "Crew", Pattern = @"crew", CaseSensitive = false,
                Text = "The fleet's hands. Some abilities Expend them for a stronger effect. At 0, every fleet order costs 1 more command. A few sign on after each victory; shipyards have more." },
            new Term { Id = "craft", Colour = Plain, Title = "Small craft", Pattern = @"gunships?|darts?|small craft|craft",
                Text = "Launched from the hangar by an ability, at most 4 out at once. When your turn ends they fly at the marked enemy, or the nearest, and attack. Craft lost in battle stay lost; shipyards load more." },
            new Term { Id = "approval", Colour = Approval, Title = "Council approval", Pattern = @"approval",
                Text = "0 to 6. A clean win earns 1, an elite 2. A win that costs a ship earns none; a stand-off loses 1. Spend it on Council motions between jumps (the Council button under your fleet)." },
            new Term { Id = "officer", Colour = "ebe0c6", Title = "Officers", Pattern = @"officers?",
                Text = "Concord only. Named crew aboard the flagship, each giving a standing bonus. When a battle ends, each critical hit the flagship took wounds one officer; losing the flagship wounds them all. A wounded officer gives nothing until healed: at a shipyard sickbay, by a Council motion, by some events, or by clearing a gate." },
            new Term { Id = "relic", Colour = Relic, Title = "Relic", Pattern = @"relics?|trophy",
                Text = "Kept for the rest of the run; each one changes a rule. Winning an elite fight offers two and you take one; clearing a gate offers three; killing the commander who hunts you gives their trophy. The first relic offered always does something for the fleet you fly. Hover a relic under your fleet to read it." },
            new Term { Id = "fits", Colour = Scrap, Title = "Fits your fleet", Pattern = @"Fits your",
                Text = "This relic is built for something the fleet flies, named here: a weapon family, missiles, mines, craft or a hull's role. The first relic an elite or a gate offers always does something for the fleet you have." },
            new Term { Id = "temptation", Colour = Shield, Title = "Temptation", Pattern = @"Comes with:|[Tt]emptations?",
                Text = "A gate's second relic is built for a weapon the fleet does not fly, and brings one: take it and the weapon is fitted to a ship with a free hardpoint it fits, or goes loose in the hold to fit at the fleet screen. A start on a new build." },
            new Term { Id = "spoils", Colour = Scrap, Title = "Spoils", Pattern = @"\bspoils\b|strip the wrecks|strip for",
                Text = "What a battle node pays besides scrap, marked on the map before you choose your lane. Arms: two new guns to choose from, of the families the fleet flies first. Upgrade: two marks for one of your guns. Salvage: one pick fewer and more scrap. Elites, gates and the commander carry their own. Turn a reward down and the wrecks are stripped for scrap instead." },
            new Term { Id = "rare", Colour = Relic, Title = "Rare ship", Pattern = @"rare( ships?| variants?)?|Gilded|Red Banner|bounty",
                Text = "About one enemy ship in twenty is a rare, recoloured variant with a quarter more hull: Gilded (+2 armor on every side) or flying a Red Banner (extra Banner guns). Destroy it in a won battle for a bounty of 30 scrap. Every ship you meet goes in the Fleet Log on the main menu." },
            new Term { Id = "hazard", Colour = Hazard, Title = "Hazard", Pattern = @"ion storm|nebula|dense field|hazards?",
                Text = "Some fights are in bad space, and pay more salvage. Ion storm: no ship's shields come back. Nebula: a shot from or into a cloud reaches 3 spans less. Dense field: more rock and wreckage, which block moves and lines of fire." },
            new Term { Id = "nemesis", Colour = Danger, Title = "The commander hunting you", Pattern = @"nemesis|commander|grudge|rank III|rank II|rank I\b|breaks? off|broke off",
                Text = "One rival commander hunts each run. Below rank III their ship breaks off when it is badly hurt, after the enemy has acted, and comes back a rank higher and refitted against whatever hurt it most. Kill it in one turn from above that line, or taunt a returning commander into staying. Rank III fights to the end." },
            new Term { Id = "hunted", Colour = Race, Title = "Hunted", Pattern = @"Hunted(?! by)|HUNTED(?! BY)", CaseSensitive = true,
                Text = "The commander hunting you remembers the ship of yours that hurt it most when you last met. Next time its guns favour that ship: a shot at it wins over a shot elsewhere unless the other would take about 3 more hull. Use it as bait, or keep it back." },
            new Term { Id = "edict", Colour = "fff0b8", Title = "Edict of the Prime", Pattern = @"Edicts? of the Prime|Edicts?|Inquisitor Aboard|Inquisitors?",
                Text = "An order from the Prime for this sector, judged when you reach the gate. Two are read out and you take one. Obeyed, it pays what it promised. Broken, an Inquisitor comes aboard and audits the crew: Ordinals are taken." },
            new Term { Id = "elite", Colour = Danger, Title = "Elite", Pattern = @"elite",
                Text = "A harder fight. Winning it adds one more pick to the salvage, a captured hull if your fleet has room, and two relics to choose between." },
            new Term { Id = "heat", Colour = Heat, Title = "Heat", Pattern = @"heat cap|Heat|heat", CaseSensitive = true,
                Text = "Builds on a ship each time it uses an ability, and drains a little at the start of each turn. End your turn over the heat cap and the ship redlines: 1 Burning for each point over. 4 or more over and the reactor strains instead: 6 hull, straight through shields and armor, and the heat falls back to the cap." },
            new Term { Id = "shields", Colour = Shield, Title = "Shields", Pattern = @"shields?",
                Text = "Take damage first, on the side that is hit. Each side has its own, and each gets 1 back every turn, except in an ion storm or while the ship is Ionised." },
            new Term { Id = "armor", Colour = "a9b0c0", Title = "Armor", Pattern = @"armou?r",
                Text = "Takes a fixed amount off every hit that gets past the shields, on the side that is hit. Lances ignore it." },
            new Term { Id = "actions", Colour = Actions, Title = "Actions", Pattern = @"\d actions?|actions? left|the actions|action points?|AP", CaseSensitive = true,
                Text = "What a ship spends on its abilities each turn: 2, or 3 on the flagship. Whatever is left can go on Guard." },
            new Term { Id = "guard", Colour = Actions, Title = "Guard", Pattern = @"Guard|on guard|ON GUARD", CaseSensitive = true,
                Text = "A ship's leftover actions, held back. After the enemy has moved, each guarding ship fires at an enemy in its arc and range, or shoots down a salvo aimed at it." },
            new Term { Id = "command", Colour = Command, Title = "Command", Pattern = @"\d command|more command|command next turn|command on turn", CaseSensitive = true,
                Text = "What fleet orders cost. You get 3 each turn; what you do not spend is lost. Every order you have is there each turn, and rests after you give it." },
            new Term { Id = "expend", Colour = CrewColour, Title = "Expend", Pattern = @"Expend", CaseSensitive = true,
                Text = "An optional extra cost, paid in crew when you fire. Weapons that offer it hit harder, or past shields, if you pay." },
            new Term { Id = "damage", Colour = Danger, Title = "Damage", Pattern = @"dmg|damage",
                Text = "Lands on the side of the target that faces the attacker: shields first, then armor takes its share, and the rest comes off hull. 5 or more hull in one hit is a critical." },
            new Term { Id = "crit", Colour = Danger, Title = "Critical hit", Pattern = @"critical hits?|crits?",
                Text = "5 or more hull in one hit. No dice: the side it lands on decides. Plating still whole there is breached. Otherwise a hit from astern hits the engines (a span less speed for the rest of the fight, never below half), and a hit on any other side knocks out the hardest gun that bears there for a turn (two if that side was already breached). Bosses never lose a gun this way. A Concord flagship's critical hits wound an officer when the battle ends." },
            new Term { Id = "arc", Colour = Plain, Title = "Arcs", Pattern = @"fore arc|aft arc|port or starboard arc|port or starboard|side arcs?|any arc|every arc|arcs?",
                Text = "Each ship has four arcs: fore (ahead), aft (behind), port and starboard (the flanks). A weapon reaches only targets inside its arc, and a hit lands on the side of the target that faces the attacker. Turn to bring guns to bear, or to show a fresh shield." },
            new Term { Id = "range", Colour = Plain, Title = "Range", Pattern = @"range",
                Text = "Measured in spans, from the ship that fires to the edge of the target. Rocks and wrecks block the line of fire; missiles need none to launch, but a rock or wreck in their path stops them." },
            new Term { Id = "burning", Colour = Heat, Title = "Burning", Pattern = @"Burning( \d+)?|BURNING( \d+)?|FIRE \d+", CaseSensitive = true,
                Text = "On fire. At the start of each of its turns the ship loses that much hull, straight through shields and armor, and the fire burns 1 lower. More plasma adds to it. Vent Plasma or a repair puts it out." },
            new Term { Id = "ionised", Colour = Shield, Title = "Ionised", Pattern = @"Ionised( \d+)?|IONISED( \d+)?|ION \d+", CaseSensitive = true,
                Text = "Its shields do not come back. An ionised enemy's guns do 1 less; an ionised ship of yours has an action fewer that turn. It fades by 1 at the start of each of its turns. Only an elite's lead ship, a gate's or a nemesis carries ion or plasma against you." },
            new Term { Id = "band", Colour = Danger, Title = "Range bands", Pattern = @"point blank|POINT BLANK|long range|LONG RANGE", CaseSensitive = true,
                Text = "A gun inside a third of its range is at point blank and does +2. Past two thirds it is at long range and does 1 less. Missiles and craft have no bands." },
            new Term { Id = "focus", Colour = Danger, Title = "Focus fire", Pattern = @"[Ff]ocus fire|FOCUS FIRE", CaseSensitive = true,
                Text = "Every hit on a ship after the first in one turn does +1. It starts afresh each turn, for both fleets." },
            new Term { Id = "breached", Colour = Danger, Title = "Breached", Pattern = @"[Bb]reached|BREACHED|ARMOR BREACHED", CaseSensitive = true,
                Text = "A critical hit opens the plating on the side it came through: that side's armor counts as 0 until the ship is repaired. Bracing and evading still count." },
            new Term { Id = "marked", Colour = Danger, Title = "Marked", Pattern = @"Marked( \d+)?|MARKED( \d+)?", CaseSensitive = true,
                Text = "Each of the next so many hits on a Marked ship does 1 more. Marks stack and stay until they are used up. Your craft fly at the ship you marked this turn." },
            new Term { Id = "corroded", Colour = Danger, Title = "Corroded", Pattern = @"Corroded( \d+)?|CORRODED( \d+)?", CaseSensitive = true,
                Text = "Chorus acid eats plating: each stack takes 1 armor off every side, for the rest of the fight. Acid the shields stop does not corrode." },
            new Term { Id = "hushed", Colour = Hazard, Title = "Hushed", Pattern = @"Hushed|HUSHED", CaseSensitive = true,
                Text = "The Chorus sang to it. A hushed ship holds still through its next turn: it fires, but it does not move." },
            new Term { Id = "snared", Colour = Danger, Title = "Snared", Pattern = @"Snared|SNARED", CaseSensitive = true,
                Text = "A Chorus tendril has hold of it. On its next turn a snared ship moves at most half its ring; an enemy's dotted track shortens to show it." },
            new Term { Id = "overheated", Colour = Heat, Title = "Overheated", Pattern = @"Overheated|OVERHEATED", CaseSensitive = true,
                Text = "An enemy ship whose Heat has reached its heat cap. On its next turn it holds fire and vents all of it. An enemy's cap is a sixth of its hull, from 4 to 10, and it sheds 1 Heat a turn. Your own ships strain instead: 4 or more over the cap at the end of your turn costs 6 hull." },
            new Term { Id = "tethered", Colour = Danger, Title = "Tethered", Pattern = @"Tethered( \d+)?|TETHERED( \d+)?", CaseSensitive = true,
                Text = "A line holds it to the ship that caught it. For that many of its turns it cannot end a move further from that ship than the line is long: how far apart they were when it was caught, plus 1 span a turn. It can always move nearer. The line parts if the ship holding it is destroyed." },
            new Term { Id = "jammed", Colour = Hazard, Title = "Jammed", Pattern = @"Jammed( \d+)?|JAMMED( \d+)?", CaseSensitive = true,
                Text = "Its guns reach 3 spans less for each stack, never less than 1 span. Missiles are not affected. Drops by 1 at the end of each of its turns." },
            new Term { Id = "silenced", Colour = Hazard, Title = "Silenced", Pattern = @"Silenced|SILENCED", CaseSensitive = true,
                Text = "For its next turn a Silenced ship can only move and fire: no other abilities, no Guard. While your flagship is Silenced the fleet gives no orders." },
            new Term { Id = "echo", Colour = Hazard, Title = "Echo", Pattern = @"Echoes|Echo|ECHOES|ECHO|LAID TO REST|laid to rest", CaseSensitive = true,
                Text = "The Silence's copies of ships, fighting for it with their guns and half their hull. Its first two wear the ships your run has lost, the latest first, never with more hull than half your second smallest ship's. Lose fewer than two with the {rival} there first, and it wears the {rival}'s dead. The rest copy your two smallest ships. Destroy the Echo of a lost ship and it is laid to rest." },
            new Term { Id = "charge", Colour = Hazard, Title = "Charge", Pattern = @"CHARGING|CHARGE LOST|[Ss]ignature charges?|charged lanes?|IN THE LANE", CaseSensitive = true,
                Text = "An elite's lead ship, a gate's or a commander's carries a signature weapon it charges instead of firing. From the second turn, when one of your ships is ahead of it, it holds still and paints a violet lane as far as the weapon reaches. When you end your turn it fires down the lane before its other guns: every ship in it takes the hit, its own fleet too. Ion goes through shields and strips them, plasma sets fires, acid corrodes. Get clear, or put their ships in the way. A Tethered ship of yours takes half. Stunned, Overheated or with the weapon knocked out first, the charge is lost. It charges again two turns later." },
            new Term { Id = "shoved", Colour = Danger, Title = "Shoved", Pattern = @"[Ss]hoved?|SHOVED|[Ss]hoves", CaseSensitive = true,
                Text = "Pushed or pulled in a straight line, at once. It stops short of the edge, a rock or a ship in its way. Shoved into a rock it takes 2 damage, straight through shields and armor." },
            new Term { Id = "spores", Colour = Hazard, Title = "Spore cloud", Pattern = @"spore cloud|SPORE CLOUD", CaseSensitive = false,
                Text = "A Spore Pod's green cloud, 6 spans across, for 2 turns. No gun sees into, out of or through it; missiles fly through. Every ship in it, yours too, is Corroded 1 at the start of each of your turns." },
            new Term { Id = "synapse", Colour = Shield, Title = "Synapse", Pattern = @"[Ss]ynapse|SYNAPSE", CaseSensitive = true,
                Text = "Your Chorus ships within 12 spans of the Cantor (your flagship) are one mind: each hit they land does 1 more, and each regrows 1 hull as your turn begins. Outside it they go Feral. An enemy Cantor's synapse (the teal ring round it) does the same for its ships, in their turn; destroy the Cantor and it ends." },
            new Term { Id = "feral", Colour = Hazard, Title = "Feral", Pattern = @"Feral|FERAL", CaseSensitive = true,
                Text = "A Chorus ship that begins your turn outside synapse. It has 1 action more that turn, but its guns fire at the nearest enemy they can hit: you do not pick the target. An enemy's Feral ship has lost its synapse and fires at the nearest of your ships it can hit: put a tough ship nearest." },
            new Term { Id = "seeker", Colour = Danger, Title = "Seeker", Pattern = @"Seekers?|SEEKERS?", CaseSensitive = true,
                Text = "A salvo that steers round wrecks and rocks, and takes the nearest enemy ship if its own target is gone. Flak and a ship on guard still stop it." },
            new Term { Id = "bursts", Colour = Danger, Title = "Bursts", Pattern = @"Bursts|BURST", CaseSensitive = true,
                Text = "The warhead goes off where it lands: every other ship close by is hit too, yours as well as theirs. Good against escorts and craft that bunch up." },
            new Term { Id = "mine", Colour = Danger, Title = "Mine", Pattern = @"[Mm]ines?|MINE( LAID)?", CaseSensitive = true,
                Text = "Laid astern and left there. It goes off when an enemy ship's move passes close, and hits every ship near it, yours too. Craft do not set it off; flak sweeps it." },
            new Term { Id = "flak", Colour = Danger, Title = "Flak", Pattern = @"Flak|FLAK", CaseSensitive = true,
                Text = "Hits every enemy craft near the ship and shoots down every salvo there." },
            new Term { Id = "rests", Colour = Plain, Title = "Rests", Pattern = @"[Rr]ests? (?:a|\d+) turns?|REST \d+|rests", CaseSensitive = true,
                Text = "After it is used, an ability or order cannot be used again for that many turns. REST 2 on its slot means it is ready again in 2 turns." },
            new Term { Id = "evading", Colour = Plain, Title = "Evading", Pattern = @"[Ee]vading|EVADING", CaseSensitive = true,
                Text = "A ship that moved its full ring this turn has +1 armor on every side until your next turn. A ship that did not move at all is steady instead: its guns reach 1 span further." },
            new Term { Id = "speed", Colour = Shield, Title = "Speed", Pattern = @"Speed|helm", CaseSensitive = true,
                Text = "How far a ship can move in a turn, in spans: the radius of its move ring. Click inside the ring to move, then click which way to face. A Snared ship's ring is halved." },
        };

        static readonly Dictionary<string, Term> ById = new Dictionary<string, Term>();
        static Regex anyCase, exactCase;

        static void Build()
        {
            if (anyCase != null) return;
            var loose = new StringBuilder();
            var strict = new StringBuilder();
            for (int i = 0; i < Terms.Length; i++)
            {
                var t = Terms[i];
                ById[t.Id] = t;
                // Case-sensitive terms are written in their own inline-case group so the rest can ignore case.
                string group = $"(?<t{i}>{(t.CaseSensitive ? "(?-i:" + t.Pattern + ")" : t.Pattern)})";
                (strict.Length > 0 ? strict.Append('|') : strict).Append(group);
                // In capitals (stamps) everything is matched whatever its case.
                (loose.Length > 0 ? loose.Append('|') : loose).Append($"(?<t{i}>{t.Pattern})");
            }
            exactCase = new Regex(@"(?<![\w>])(?:" + strict + @")(?![\w<])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            anyCase = new Regex(@"(?<![\w>])(?:" + loose + @")(?![\w<])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        public static Term Find(string id)
        {
            Build();
            return id != null && ById.TryGetValue(id, out var t) ? t : null;
        }

        /// <summary>What a term means, with the names of this run filled in.</summary>
        public static string Explain(Term t) => t.Text.Replace("{rival}", Rival).Replace("{crew}", Crew).Replace("{craft}", Craft);

        /// <summary>The rules words that appear in a text, in the order they are met, each once.</summary>
        public static List<Term> TermsIn(string text)
        {
            Build();
            var found = new List<Term>();
            foreach (Match m in exactCase.Matches(Tag.Replace(text ?? "", "")))
                for (int i = 0; i < Terms.Length; i++)
                    if (m.Groups["t" + i].Success && !found.Contains(Terms[i])) found.Add(Terms[i]);
            return found;
        }

        /// <summary>The first sentence of a term's explanation: enough for a list of several.</summary>
        public static string Short(Term t)
        {
            string text = Explain(t);
            int stop = text.IndexOf(". ", StringComparison.Ordinal);
            if (stop >= 0 && stop < 30)
            {
                int second = text.IndexOf(". ", stop + 2, StringComparison.Ordinal);
                stop = second >= 0 ? second : text.Length - 1;
            }
            int line = text.IndexOf('\n');
            if (line >= 0 && (stop < 0 || line < stop)) stop = line - 1;
            return stop > 0 ? text.Substring(0, stop + 1) : text;
        }

        /// <summary>Every rules word in a text, each with a one-line explanation: the tooltip for a card or a relic.</summary>
        public static string Legend(string text, int max = 6)
        {
            var sb = new StringBuilder();
            int n = 0;
            foreach (var t in TermsIn(text))
            {
                if (n++ >= max) break;
                if (sb.Length > 0) sb.Append("\n");
                sb.Append($"<color=#{t.Colour}>{t.Title.ToUpperInvariant()}</color>  {Short(t)}");
            }
            return sb.ToString();
        }

        static readonly Regex Tag = new Regex(@"<[^>]+>", RegexOptions.CultureInvariant);

        /// <summary>
        /// Colour every rules word in the text and, with <paramref name="links"/>, make each one hoverable.
        /// Existing rich-text tags are left alone. <paramref name="capitals"/>: the text is all capitals (a stamp),
        /// so case can't tell a rules word from an ordinary one.
        /// </summary>
        public static string Mark(string text, bool links = true, bool capitals = false)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("<link=", StringComparison.Ordinal) >= 0) return text;
            Build();
            var rx = capitals ? anyCase : exactCase;
            var sb = new StringBuilder(text.Length + 64);
            int at = 0;
            foreach (Match tag in Tag.Matches(text))
            {
                sb.Append(MarkPlain(text.Substring(at, tag.Index - at), rx, links));
                sb.Append(tag.Value);
                at = tag.Index + tag.Length;
            }
            sb.Append(MarkPlain(text.Substring(at), rx, links));
            return sb.ToString();
        }

        /// <summary>
        /// Rules text the way a card writes it: every rules word coloured (and hoverable with <paramref name="links"/>),
        /// and every number outside them in the command colour, so "+2" and "3 more" stand out. Relics, and anything
        /// else that changes a rule, are written through this.
        /// </summary>
        public static string Rules(string text, bool links = true) => Numbers(Mark(text, links));

        /// <summary>The colour of a number an offer changes (<see cref="Silence.Core.Run.StatChange.Stat"/>): damage red, heat orange, shields cyan, hull green.</summary>
        public static string StatColour(string stat)
        {
            switch (stat)
            {
                case "damage": case "flak": case "blast": case "corroded": return Danger;
                case "strip": case "shields": case "ionised": return Shield;
                case "heat": case "vent": case "burning": return Heat;
                case "repair": case "maxhull": return Hull;
                case "armor": return "a9b0c0";
                case "command": return Command;
                default: return Plain;
            }
        }

        /// <summary>"dmg 9 to 11", the old number dim and the new one in its stat's colour. Set it with Ui.Body so the word is glossed.</summary>
        public static string Change(Silence.Core.Run.StatChange s)
            => $"{s.Label} <color=#8a90a0>{s.Number(s.Before)}</color> to <color=#{StatColour(s.Stat)}>{s.Number(s.After)}</color>";

        static readonly Regex Number = new Regex(@"(?<![\w.])[+-]?\d+(?:\.\d+)?(?![\w])", RegexOptions.CultureInvariant);

        /// <summary>Colour the numbers that are not already inside a colour (a rules word like "Burning 2" keeps its own).</summary>
        public static string Numbers(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new StringBuilder(text.Length + 64);
            int at = 0, depth = 0;
            foreach (Match tag in Tag.Matches(text))
            {
                string plain = text.Substring(at, tag.Index - at);
                sb.Append(depth > 0 ? plain : Number.Replace(plain, m => $"<color=#{Command}>{m.Value}</color>"));
                sb.Append(tag.Value);
                if (tag.Value.StartsWith("<color", StringComparison.Ordinal)) depth++;
                else if (tag.Value.StartsWith("</color", StringComparison.Ordinal)) depth = Math.Max(0, depth - 1);
                at = tag.Index + tag.Length;
            }
            string rest = text.Substring(at);
            sb.Append(depth > 0 ? rest : Number.Replace(rest, m => $"<color=#{Command}>{m.Value}</color>"));
            return sb.ToString();
        }

        static string MarkPlain(string plain, Regex rx, bool links)
        {
            if (plain.Length == 0) return plain;
            return rx.Replace(plain, m =>
            {
                for (int i = 0; i < Terms.Length; i++)
                {
                    if (!m.Groups["t" + i].Success) continue;
                    var t = Terms[i];
                    string coloured = $"<color=#{t.Colour}>{m.Value}</color>";
                    return links ? $"<link=\"{t.Id}\">{coloured}</link>" : coloured;
                }
                return m.Value;
            });
        }
    }

    /// <summary>Marks a text whose rules words can be hovered. Added by <see cref="Ui"/> when it glosses a label.</summary>
    public sealed class GlossText : MonoBehaviour
    {
        public static readonly List<GlossText> Active = new List<GlossText>();
        public TextMeshProUGUI Text;

        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);
    }

    /// <summary>A tooltip for a thing that is not a word: an icon, a bar, a node, a button.</summary>
    public sealed class TipSource : MonoBehaviour
    {
        public string Title = "", Colour = Gloss.Command;
        public Func<string> Body;
    }

    public static class Tip
    {
        /// <summary>Give a graphic a tooltip. The graphic starts catching the pointer; clicks still reach a button beneath it.</summary>
        public static void On(UnityEngine.UI.Graphic g, string title, Func<string> body, string colour = Gloss.Command)
        {
            if (g == null) return;
            g.raycastTarget = true;
            var src = g.TryGetComponent<TipSource>(out var have) ? have : g.gameObject.AddComponent<TipSource>();
            src.Title = title;
            src.Body = body;
            src.Colour = colour;
            TipLayer.Ensure();
        }

        public static void On(UnityEngine.UI.Graphic g, string title, string body, string colour = Gloss.Command) => On(g, title, () => body, colour);

        /// <summary>A relic's tooltip, the same wherever a relic is shown: what it does, numbers picked out, and the rules words in it explained.</summary>
        public static void Relic(UnityEngine.UI.Graphic g, Silence.Core.Run.RelicDef relic) => On(g, relic.Name, () => RelicText(relic), Gloss.Relic);

        public static string RelicText(Silence.Core.Run.RelicDef relic)
        {
            string legend = Gloss.Legend(relic.Text);
            return Gloss.Numbers(relic.Text) + (relic.Trophy ? "\n\nA trophy, taken from the commander who hunted you." : "") + (legend != "" ? "\n\n" + legend : "");
        }
    }

    /// <summary>
    /// Draws the one tooltip on screen, above everything. Each frame it looks for a <see cref="TipSource"/> under
    /// the pointer, then for a hoverable rules word in any glossed text that is not covered by a dialog.
    /// </summary>
    public sealed class TipLayer : MonoBehaviour
    {
        const float Width = 460f, Pad = 16f;
        static TipLayer instance;
        /// <summary>For play-test scripts: look here instead of at the mouse.</summary>
        public static Vector2? PointerOverride;

        RectTransform root, panel;
        TextMeshProUGUI title, body;
        string shown = "";
        readonly List<RaycastResult> hits = new List<RaycastResult>();

        public static void Ensure()
        {
            if (instance != null) return;
            var canvas = Ui.Canvas("Tips", 1000);
            canvas.GetComponent<PixelScaler>().Fills = true; // it draws nothing of its own to cover, and lies over every screen
            DontDestroyOnLoad(canvas.gameObject);
            Destroy(canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>()); // a tooltip never takes the pointer
            instance = canvas.gameObject.AddComponent<TipLayer>();
            instance.root = Ui.Root(canvas);
            var img = Ui.Panel(instance.root, "Tip", 0, 0, Width, 100);
            img.raycastTarget = false;
            // near-solid: the text behind a tooltip must not show through its own
            var c = img.color;
            if (c.a < 0.96f) img.color = new Color(c.r, c.g, c.b, 0.96f);
            instance.panel = img.rectTransform;
            instance.title = Ui.Label(img.transform, "", Skin.Stencil, 12, Skin.BrassLight, Pad, 12, Width - Pad * 2, 14);
            instance.body = Ui.Label(img.transform, "", Skin.Body, 16, Skin.Text, Pad, 34, Width - Pad * 2, 600);
            instance.body.lineSpacing = 10f;
            instance.panel.gameObject.SetActive(false);
        }

        PointerEventData probe;
        EventSystem probeSystem;

        void Update()
        {
            var mouse = Mouse.current;
            if ((mouse == null && PointerOverride == null) || EventSystem.current == null)
            {
                Hide();
                return;
            }
            Vector2 at = PointerOverride ?? mouse.position.ReadValue();
            hits.Clear();
            // one pointer record kept for good: this runs every frame
            if (probe == null || probeSystem != EventSystem.current)
            {
                probeSystem = EventSystem.current;
                probe = new PointerEventData(probeSystem);
            }
            probe.position = at;
            EventSystem.current.RaycastAll(probe, hits);
            var top = hits.Count > 0 ? hits[0].gameObject.transform : null;

            // 1. A thing with its own tooltip, or a parent of the thing under the pointer that has one.
            for (var t = top; t != null; t = t.parent)
            {
                var src = t.GetComponent<TipSource>();
                if (src == null) continue;
                // a rules word written on the thing (a relic's text on its plate) says what it means, before the thing does
                if (WordUnder(src.transform, at)) return;
                string text = src.Body != null ? src.Body() : "";
                if (!string.IsNullOrEmpty(text) || !string.IsNullOrEmpty(src.Title))
                {
                    Show("src:" + src.Title + text, src.Title, src.Colour, text, at);
                    return;
                }
                break;
            }

            // 2. A rules word in a text that is not underneath whatever the pointer is really on.
            var cover = Layer(top);
            foreach (var g in GlossText.Active)
            {
                if (g == null || g.Text == null || !g.Text.isActiveAndEnabled) continue;
                if (cover != null && g.Text.transform.root == cover.root && !g.Text.transform.IsChildOf(cover))
                {
                    var own = Layer(g.Text.transform);
                    if (own == null || own.parent != cover.parent || own.GetSiblingIndex() < cover.GetSiblingIndex()) continue;
                }
                int link;
                // a text being rebuilt (typed in, or just changed) can have stale link info for a frame
                try { link = TMP_TextUtilities.FindIntersectingLink(g.Text, at, null); }
                catch (System.IndexOutOfRangeException) { continue; }
                if (link < 0 || link >= g.Text.textInfo.linkCount) continue;
                var term = Gloss.Find(g.Text.textInfo.linkInfo[link].GetLinkID());
                if (term == null) continue;
                Show("term:" + term.Id, term.Title, term.Colour, Gloss.Explain(term), at);
                return;
            }
            Hide();
        }

        /// <summary>Show the rules word under the pointer in a glossed text inside <paramref name="owner"/>, if there is one.</summary>
        bool WordUnder(Transform owner, Vector2 at)
        {
            foreach (var g in GlossText.Active)
            {
                if (g == null || g.Text == null || !g.Text.isActiveAndEnabled || !g.Text.transform.IsChildOf(owner)) continue;
                int link;
                try { link = TMP_TextUtilities.FindIntersectingLink(g.Text, at, null); }
                catch (System.IndexOutOfRangeException) { continue; }
                if (link < 0 || link >= g.Text.textInfo.linkCount) continue;
                var term = Gloss.Find(g.Text.textInfo.linkInfo[link].GetLinkID());
                if (term == null) continue;
                Show("term:" + term.Id, term.Title, term.Colour, Gloss.Explain(term), at);
                return true;
            }
            return false;
        }

        /// <summary>The screen layer a thing belongs to: the ancestor that sits directly under a canvas root.</summary>
        static Transform Layer(Transform t)
        {
            for (; t != null && t.parent != null; t = t.parent)
                if (t.parent.name == "Root") return t;
            return null;
        }

        void Show(string key, string heading, string colour, string text, Vector2 screen)
        {
            if (key != shown)
            {
                shown = key;
                title.text = $"<color=#{colour}>{heading.ToUpperInvariant()}</color>";
                // The explanation is itself colour-coded, without links: a tooltip has no tooltips.
                body.text = Gloss.Mark(text, false);
                // a long title wraps: the text starts under its last line
                float w = Width - Pad * 2;
                float th = Mathf.Max(14f, Mathf.Ceil(title.GetPreferredValues(title.text, w, 0).y));
                title.rectTransform.sizeDelta = new Vector2(w, th);
                float top = 12 + th + 8;
                body.rectTransform.anchoredPosition = new Vector2(Pad, -top);
                float bh = Mathf.Ceil(body.GetPreferredValues(body.text, w, 0).y);
                body.rectTransform.sizeDelta = new Vector2(w, Mathf.Max(bh, 16f));
                float h = (string.IsNullOrEmpty(text) ? 12 + th + 4 : top + bh) + 14;
                panel.sizeDelta = new Vector2(Width, h);
                panel.gameObject.SetActive(true);
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var local);
            // Root-local has its origin at the centre, y up; the kit places from the top-left, y down.
            float x = local.x + Ui.RefW / 2f + 22, y = Ui.RefH / 2f - local.y + 26;
            float ex = Ui.ExtraX, ey = Ui.ExtraY; // a screen that fills a wide monitor has things to explain out there too
            if (x + Width > Ui.RefW + ex - 8) x = local.x + Ui.RefW / 2f - Width - 18;
            if (y + panel.sizeDelta.y > Ui.RefH + ey - 8) y = Ui.RefH + ey - 8 - panel.sizeDelta.y;
            panel.anchoredPosition = new Vector2(Mathf.Round(Mathf.Max(8 - ex, x)), -Mathf.Round(Mathf.Max(8 - ey, y)));
        }

        void Hide()
        {
            if (shown.Length == 0) return;
            shown = "";
            panel.gameObject.SetActive(false);
        }
    }
}
