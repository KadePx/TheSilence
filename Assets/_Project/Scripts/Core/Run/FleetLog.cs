using System;
using System.Collections.Generic;
using System.Linq;
using Silence.Core.Open;

namespace Silence.Core.Run
{
    /// <summary>One ship the Fleet Log can show: a hull as the field draws it, or its rare variant.</summary>
    public sealed class LogEntry
    {
        public string Art, Name, Faction, Class, Text;
        public bool Rare;
        /// <summary>"Gate boss" or "Rival" for a commander's own ship; empty for a line hull.</summary>
        public string Role = "";
    }

    /// <summary>
    /// The Fleet Log: every ship the field draws, and the rare variants an enemy fleet sometimes fields. A ship is in the
    /// profile's log once it has been in a battle you fought, on either side. A rare variant is a recoloured hull with a
    /// quarter more hull and one trait of its fleet's; destroying one in a won battle pays a bounty in scrap.
    /// </summary>
    public static class FleetLog
    {
        public const string RareSuffix = "_rare";

        public static readonly LogEntry[] Entries =
        {
            Ship("asc_battleship", "Sentence-class battleship", "Ascendancy", "Battleship", "Three spinal lances and a hull built to outlast a fleet."),
            Ship("asc_cruiser", "Sentence-class lance cruiser", "Ascendancy", "Cruiser", "The line cruiser: one great lance down the keel."),
            Ship("asc_blade", "Blade", "Ascendancy", "Escort", "A needle hull with one flank battery, meant to die for the line."),
            Ship("asc_escort", "Needle", "Ascendancy", "Escort", "A lance skirmisher: fast, thin-skinned, quick to find a flank."),
            Ship("con_longpromise", "Long Promise", "Concord", "Carrier", "The Concord's trimaran: a mass driver on the centre hull."),
            Ship("con_frigate", "Line frigate", "Concord", "Frigate", "The Concord's line ship: guns all round."),
            Ship("con_outrider", "Outrider", "Concord", "Frigate", "Two hulls and a gun deck between them."),
            Ship("con_skiff", "Skiff", "Concord", "Escort", "One hull and an outrigger: cheap, quick, easy to replace."),
            Ship("cho_cantor", "The First Cantor", "Chorus", "Cruiser", "The Chorus's synapse hub, ringed in violet resin."),
            Ship("cho_brood", "Brood Cantor", "Chorus", "Carrier", "A long ceramic hull that carries motes for the line."),
            Ship("cho_chorister", "Chorister", "Chorus", "Frigate", "A chain of bells along a bone-white spine."),
            Ship("asc_edict", "Edict-class broadside cruiser", "Ascendancy", "Cruiser", "Gun ports down both flanks: it fights side-on."),
            Ship("asc_penance", "Penance-class ordnance cruiser", "Ascendancy", "Cruiser", "A deck of open missile tubes behind a blunt prow."),
            Ship("asc_verdict", "Verdict-class frigate", "Ascendancy", "Frigate", "A slim hull with one lance under the keel."),
            Ship("asc_bastion", "Bastion-class destroyer", "Ascendancy", "Destroyer", "Overlapping prow plates and a turret pair: it holds a line."),
            Ship("con_quorum", "Quorum council cruiser", "Concord", "Cruiser", "A trimaran built round a domed council hall."),
            Ship("con_freetrader", "Free Trader", "Concord", "Carrier", "A merchant hull stacked with cargo, its hold turned to a hangar."),
            Ship("cho_dirge", "Dirge Cantor", "Chorus", "Cruiser", "Layered resin armor and acid guns at the prow."),
            Ship("cho_bile", "Bile Cantor", "Chorus", "Cruiser", "A long spine built round one bile lance."),
            Boss("asc_hand", "Hand of the Prime", "Ascendancy", "Carrier", "Gate boss", "The Prime's own super-carrier: flight decks down both flanks and a crown of fins over the bridge."),
            Boss("asc_tally", "Final Tally", "Ascendancy", "Frigate", "Rival", "Inquisitor-Adjunct Seraphine Vael's frigate, built round one long Audit Lance."),
            Boss("asc_cleanhand", "Clean Hand", "Ascendancy", "Frigate", "Rival", "Lictor-Captain Dorn Achter's frigate: fast, twin prongs, guns only forward."),
            Boss("asc_tithe", "Tithe of Nine", "Ascendancy", "Carrier", "Rival", "Vat-Master Ioun Rell's vat-ship: rows of glowing vats and bays of darts."),
            Boss("con_commoncause", "Common Cause", "Concord", "Cruiser", "Gate boss", "A gun-ring cruiser the Council voted into being."),
            Boss("con_ledger", "Quiet Ledger", "Concord", "Frigate", "Rival", "Captain Ilse Marrow's survey frigate and its long Survey Driver."),
            Boss("con_openhand", "Open Hand", "Concord", "Carrier", "Rival", "Wing-Speaker Tobiah Rask's tender, its decks full of gunships."),
            Boss("con_menders", "Mender's Oath", "Concord", "Carrier", "Rival", "Engineer-Prime Dessa Koyl's yard ship: a thick prow plate and crane arms."),
            Rare("asc_battleship", "Gilded Sentence", "Ascendancy", "Battleship"),
            Rare("asc_cruiser", "Gilded lance cruiser", "Ascendancy", "Cruiser"),
            Rare("asc_blade", "Gilded Blade", "Ascendancy", "Escort"),
            Rare("asc_escort", "Gilded Needle", "Ascendancy", "Escort"),
            Rare("con_longpromise", "Red Banner Promise", "Concord", "Carrier"),
            Rare("con_frigate", "Red Banner frigate", "Concord", "Frigate"),
            Rare("con_skiff", "Red Banner skiff", "Concord", "Escort"),
        };

        static LogEntry Ship(string art, string name, string faction, string cls, string text)
            => new LogEntry { Art = art, Name = name, Faction = faction, Class = cls, Text = text };

        static LogEntry Boss(string art, string name, string faction, string cls, string role, string text)
            => new LogEntry { Art = art, Name = name, Faction = faction, Class = cls, Role = role, Text = text };

        static LogEntry Rare(string art, string name, string faction, string cls) => new LogEntry
        {
            Art = art + RareSuffix, Name = name, Faction = faction, Class = cls, Rare = true,
            Text = (faction == "Ascendancy" ? "Gilded: +2 armor on every side" : "Red Banner: carries Banner guns as well")
                + ", and a quarter more hull. Rare. Destroy it in a won battle for a bounty in scrap.",
        };

        /// <summary>The hull a sprite key draws, without its rare suffix.</summary>
        public static string BaseArt(string art)
            => art != null && art.EndsWith(RareSuffix, StringComparison.Ordinal) ? art.Substring(0, art.Length - RareSuffix.Length) : art ?? "";

        public static LogEntry Entry(string art) => Entries.FirstOrDefault(e => e.Art == art);

        /// <summary>Whether this hull has a rare variant an enemy fleet can field.</summary>
        public static bool HasRare(string art) => Entries.Any(e => e.Rare && e.Art == art + RareSuffix);

        /// <summary>
        /// Turn an enemy ship into its rare variant: the recoloured art, its variant name, a quarter more hull and its
        /// fleet's trait. Ascendancy hulls are Gilded (+2 armor on every side); Concord hulls fly a Red Banner (Banner
        /// guns: <paramref name="bannerDamage"/> dmg, fore and sides, 3 range).
        /// </summary>
        public static void MakeRare(OpenShip s, int bannerDamage)
        {
            var e = Entry(s.Art + RareSuffix);
            if (e == null) return;
            s.Rare = true;
            s.Name = e.Name;
            s.Art = e.Art;
            s.MaxHull = s.Hull = s.MaxHull + Math.Max(1, s.MaxHull / 4);
            if (e.Faction == "Ascendancy")
                for (int i = 0; i < 4; i++) s.Armor[i] += 2;
            else
                s.Weapons.Add(new OpenWeapon { Name = "Banner guns", Fore = true, Sides = true, Range = 3 * FieldBattle.RangeSpan, Damage = Math.Max(1, bannerDamage) });
        }

        /// <summary>
        /// Whether a ship counts for the log: not craft, not an Echo, and not a part of one of the great bosses, which
        /// borrow a commander's hull for their picture and are not that commander.
        /// </summary>
        static bool Counts(OpenBattle b, OpenShip s)
            => !s.IsCraft && !s.Echo && s.CoreId < 0 && (b.Boss == null || s.Id != b.Boss.CoreId) && Entry(s.Art) != null;

        /// <summary>Put every ship in this battle in the profile's log. Returns the sprite keys seen for the first time.</summary>
        public static List<string> See(Profile p, OpenBattle b)
        {
            var added = new List<string>();
            foreach (var s in b.Ships)
            {
                if (!Counts(b, s) || p.Seen.Contains(s.Art)) continue;
                p.Seen.Add(s.Art);
                p.NewInLog.Add(s.Art);
                added.Add(s.Art);
            }
            return added;
        }

        /// <summary>
        /// A finished fight: log what joined it late, and count the enemy ships destroyed in it. True when the profile
        /// changed. Call it once a fight.
        /// </summary>
        public static bool Finish(Profile p, OpenBattle b)
        {
            bool changed = See(p, b).Count > 0;
            foreach (var s in b.Ships)
            {
                if (s.Side != OpenSide.Enemy || s.Alive || s.Escaped || !Counts(b, s)) continue;
                var tally = p.Destroyed.Find(x => x.Art == s.Art);
                if (tally == null) p.Destroyed.Add(tally = new ShipTally { Art = s.Art });
                tally.Count++;
                changed = true;
            }
            return changed;
        }

        /// <summary>The log has shown this fleet's new ships: they are not new any more. Returns the ones that were.</summary>
        public static List<string> TakeNew(Profile p, string faction)
        {
            var shown = p.NewInLog.Where(art => Entry(art)?.Faction == faction).ToList();
            p.NewInLog.RemoveAll(shown.Contains);
            return shown;
        }
    }
}
