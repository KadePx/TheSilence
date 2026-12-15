using System;
using System.Collections.Generic;
using System.Text;

namespace Silence.Core.Open
{
    /// <summary>One line of the battle's Log: the round it happened in, whose half of it, and what happened.</summary>
    public struct OpenLogLine
    {
        public int Turn;
        /// <summary>The enemy's half of the round (false: yours).</summary>
        public bool Theirs;
        public string Text;
    }

    /// <summary>
    /// The battle's events in plain sentences, for the Log: who fired what at whom, through which side, and what the
    /// shields, the armor and the hull took. Anything it has no sentence for falls back on the event's own text.
    /// </summary>
    public static class OpenNarration
    {
        /// <summary>The side a hit came in on, as the Log says it.</summary>
        public static string SideName(OpenArc arc)
            => arc == OpenArc.Fore ? "bow" : arc == OpenArc.Aft ? "stern" : arc == OpenArc.Port ? "port side" : "starboard side";

        static string Name(OpenBattle b, int id) => id >= 0 && id < b.Ships.Count ? b.Ships[id].Name : "something";

        /// <summary>One event as a sentence, or null for one the Log leaves out (ships under way, turns, a salvo's flight).</summary>
        public static string Describe(OpenBattle b, OpenEvent e)
        {
            string who = Name(b, e.ShipId);
            switch (e.Kind)
            {
                case OpenEventKind.Fired:
                {
                    var parts = new List<string>();
                    if (e.Absorbed > 0) parts.Add($"{e.Absorbed} shields");
                    if (e.Armored > 0) parts.Add($"{e.Armored} armor");
                    if (e.Amount > 0) parts.Add($"{e.Amount} hull");
                    string took = parts.Count > 0 ? string.Join(", ", parts) : e.Deflected ? "the ring turns it" : "no damage";
                    var extra = new List<string>();
                    if (e.Band > 0) extra.Add("point blank");
                    else if (e.Band < 0) extra.Add("long range");
                    if (e.Focus > 0) extra.Add($"focus +{e.Focus}");
                    string weapon = string.IsNullOrEmpty(e.Text) ? "a hit" : e.Text;
                    return $"{who}: {weapon} at {Name(b, e.TargetId)}, {SideName(e.Arc)}: {took}" + (extra.Count > 0 ? $" ({string.Join(", ", extra)})" : "");
                }
                case OpenEventKind.Destroyed:
                    return e.TargetId >= 0 ? $"{who} destroyed by {Name(b, e.TargetId)}." : $"{who} destroyed.";
                case OpenEventKind.Burned:
                    return $"{who} burns: {e.Amount} hull.";
                case OpenEventKind.Critical:
                    return $"Critical on {who}: {CritWords(b, e)}.";
                case OpenEventKind.Collision:
                    if (e.Amount > 0) return $"{who} hit {e.Text}: {e.Amount} hull.";
                    return e.Text == "edge of the field" ? $"{who} stopped at the edge of the field." : null;
                case OpenEventKind.Blast:
                {
                    string what = string.IsNullOrEmpty(e.Text) ? "a warhead" : e.Text;
                    return e.ShipId >= 0 ? $"{who}'s {what} bursts." : $"{what} bursts.";
                }
                case OpenEventKind.Moved when e.Text == "SHOVED":
                {
                    int spans = (OpenMath.Dist(e.From, e.To) + OpenMath.Span / 2) / OpenMath.Span;
                    return spans > 0 ? $"{who} shoved {spans} span{(spans == 1 ? "" : "s")}." : $"{who} shoved.";
                }
                case OpenEventKind.Moved when e.Text == "UNDO":
                    return $"{who}'s move taken back.";
                case OpenEventKind.Launched:
                    return $"{who} launches {e.Text} at {Name(b, e.TargetId)}.";
                case OpenEventKind.MineLaid:
                    return $"{who} lays a mine.";
                case OpenEventKind.MissileLost:
                {
                    string r = e.Text ?? "";
                    if (r == "spent") return null;
                    if (r.StartsWith("set off")) return $"{who}'s mine {r}.";
                    if (r == "target gone") return $"{who}'s salvo is adrift: its target is gone.";
                    if (r.StartsWith("shot down") || r.StartsWith("hunted down") || r.StartsWith("drawn off")) return $"{who}'s salvo {r}.";
                    return $"{who}'s salvo is lost on {r}.";
                }
                case OpenEventKind.Shields:
                    return $"{who} raises shields: +{e.Amount}.";
                case OpenEventKind.Vented:
                    return $"{who} vents {e.Amount} heat.";
                case OpenEventKind.Overheat:
                    return $"{who}: reactor strain, {e.Amount} hull.";
                case OpenEventKind.Escaped:
                    return $"{who} breaks off with {e.Amount} hull.";
                case OpenEventKind.Spawned:
                    return e.ShipId >= 0 && e.ShipId < b.Ships.Count && b.Ships[e.ShipId].IsCraft ? $"{who} launched." : $"{who} arrives.";
                case OpenEventKind.Comms:
                    return string.IsNullOrEmpty(e.Text) ? null : $"{who}: \"{e.Text}\"";
                case OpenEventKind.TurnStarted:
                case OpenEventKind.Moved:
                case OpenEventKind.MissileMoved:
                case OpenEventKind.Turned:
                case OpenEventKind.Pivoted:
                case OpenEventKind.Speed:
                case OpenEventKind.Intent:
                case OpenEventKind.Over:
                    return null;
                default:
                    if (string.IsNullOrEmpty(e.Text)) return null;
                    return e.ShipId >= 0 ? $"{who}: {Plain(e.Text)}." : Plain(e.Text) + ".";
            }
        }

        static string CritWords(OpenBattle b, OpenEvent e)
        {
            string t = e.Text ?? "";
            if (t == "ARMOR BREACHED") return e.Amount >= 0 ? $"{SideName((OpenArc)e.Amount)} plating breached" : "plating breached";
            if (t == "ENGINE HIT") return "engines hit, a span less speed";
            if (t == "CRITICAL" || t == "") return "nothing left there to break";
            if (t.EndsWith(" OUT") && e.ShipId >= 0 && e.ShipId < b.Ships.Count)
                foreach (var w in b.Ships[e.ShipId].Weapons)
                    if (w.Name.ToUpperInvariant() + " OUT" == t) return $"{w.Name} knocked out";
            return Plain(t);
        }

        /// <summary>A floater's capitals as words: "DAMAGE CONTROL  FIRE OUT" is "damage control, fire out".</summary>
        public static string Plain(string text)
        {
            if (text.StartsWith("BOSS  ")) text = text.Substring(6);
            var sb = new StringBuilder();
            string[] pieces = text.Split(new[] { "  " }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < pieces.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(pieces[i].Trim().ToLowerInvariant());
            }
            return sb.ToString();
        }

        /// <summary>
        /// The whole battle as Log lines, oldest first, each with its round and whose half of it. The same line twice
        /// running (a swarm leaving its racks) is said once with a count.
        /// </summary>
        public static List<OpenLogLine> Lines(OpenBattle b)
        {
            var lines = new List<OpenLogLine>();
            int turn = 1, repeat = 1;
            bool theirs = false;
            string last = null;
            for (int i = 0; i < b.Log.Count; i++)
            {
                if (b.TheirTurnsFrom.Contains(i)) theirs = true;
                var e = b.Log[i];
                if (e.Kind == OpenEventKind.TurnStarted)
                {
                    turn = Math.Max(1, e.Amount);
                    theirs = false;
                    last = null;
                    continue;
                }
                // a crit that breaches says so itself: the floater that goes with it is not said twice
                if (e.Kind == OpenEventKind.Boost && e.Text == "ARMOR BREACHED" && i + 1 < b.Log.Count
                    && b.Log[i + 1].Kind == OpenEventKind.Critical && b.Log[i + 1].ShipId == e.ShipId && b.Log[i + 1].Text == "ARMOR BREACHED") continue;
                string text = Describe(b, e);
                if (text == null) continue;
                if (text == last && lines.Count > 0 && lines[lines.Count - 1].Turn == turn && lines[lines.Count - 1].Theirs == theirs)
                {
                    repeat++;
                    var prev = lines[lines.Count - 1];
                    prev.Text = $"{text} (x{repeat})";
                    lines[lines.Count - 1] = prev;
                    continue;
                }
                repeat = 1;
                last = text;
                lines.Add(new OpenLogLine { Turn = turn, Theirs = theirs, Text = text });
            }
            return lines;
        }
    }

    /// <summary>
    /// Why a fight was lost, read from the Log: the enemy ship and weapon that took the most of your hull, and how much
    /// came in through sides with no armor left. Whole numbers only.
    /// </summary>
    public sealed class OpenDebrief
    {
        /// <summary>The enemy ship and weapon that did the most hull to your fleet (KillerId -1: nothing hit you).</summary>
        public int KillerId = -1;
        public string KillerShip = "", KillerWeapon = "";
        public int KillerHull;
        /// <summary>Hull your fleet lost to enemy hits, all told and by the side it came in on (<see cref="OpenArc"/> order).</summary>
        public int Hull;
        public int[] HullByArc = new int[4];
        /// <summary>Of <see cref="Hull"/>, the part that came through a side with no armor left (bare, breached or eaten away; a lance does not count, it ignores armor anyway), in percent.</summary>
        public int BareHull, BareArcPercent;

        public static OpenDebrief Of(OpenBattle b)
        {
            var d = new OpenDebrief();
            var by = new Dictionary<(int, string), int>();
            var order = new List<(int, string)>();
            foreach (var e in b.Log)
            {
                if (e.Kind != OpenEventKind.Fired || e.Amount <= 0) continue;
                if (e.ShipId < 0 || e.ShipId >= b.Ships.Count || e.TargetId < 0 || e.TargetId >= b.Ships.Count) continue;
                if (b.Ships[e.ShipId].Side != OpenSide.Enemy || b.Ships[e.TargetId].Side != OpenSide.Player) continue;
                d.Hull += e.Amount;
                d.HullByArc[(int)e.Arc] += e.Amount;
                if (e.Armored == 0 && e.Type != OpenDamage.Lance) d.BareHull += e.Amount;
                var key = (e.ShipId, e.Text ?? "");
                if (!by.ContainsKey(key)) { by[key] = 0; order.Add(key); }
                by[key] += e.Amount;
            }
            foreach (var key in order)
                if (by[key] > d.KillerHull)
                {
                    d.KillerHull = by[key];
                    d.KillerId = key.Item1;
                    d.KillerWeapon = key.Item2;
                }
            if (d.KillerId >= 0) d.KillerShip = b.Ships[d.KillerId].Name;
            d.BareArcPercent = d.Hull > 0 ? d.BareHull * 100 / d.Hull : 0;
            return d;
        }
    }
}
