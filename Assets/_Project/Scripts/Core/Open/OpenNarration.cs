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
                    if (e.Absorbed > 0) parts.Add(e.Absorbed == 1 ? "1 shield" : $"{e.Absorbed} shields");
                    if (e.PlateBlocked > 0) parts.Add($"{e.PlateBlocked} armor");
                    if (e.Armored > e.PlateBlocked) parts.Add($"{e.Armored - e.PlateBlocked} blocked by other defences");
                    if (e.Amount > 0) parts.Add($"{e.Amount} hull");
                    string took = parts.Count > 0 ? string.Join(", ", parts) : e.Deflected ? "the ring turns it" : "no damage";
                    var extra = new List<string>();
                    if (e.Band > 0) extra.Add("point blank");
                    else if (e.Band < 0) extra.Add("long range");
                    if (e.Focus > 0) extra.Add($"focus +{e.Focus}");
                    string weapon = string.IsNullOrEmpty(e.Text) ? "a hit" : e.Text;
                    string attack = weapon == who ? who : $"{who}: {weapon}";
                    return $"{attack} at {Name(b, e.TargetId)}, {SideName(e.Arc)}: {took}" + (extra.Count > 0 ? $" ({string.Join(", ", extra)})" : "");
                }
                case OpenEventKind.CrewPaid:
                    string cost = e.RequiredCrew == 0 ? "Expend" : e.ExpendCrew == 0 ? "required"
                        : $"{e.RequiredCrew} required, {e.ExpendCrew} Expend";
                    return $"{who} spent {e.Amount} {b.CrewName} on {e.Text} ({cost}). {e.RemainingCrew} left.";
                case OpenEventKind.Destroyed:
                    return LossLine(b, e);
                case OpenEventKind.Boost when e.CriticalMarker:
                    return null;
                case OpenEventKind.Boost when e.Effect == OpenEffect.Breach:
                    return $"{who}: {SideName(e.Arc)} plating breached.";
                case OpenEventKind.Burned:
                    return $"{who} burns: {e.Amount} hull.";
                case OpenEventKind.Critical:
                    return $"Critical on {who}: {CritWords(e)}.";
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

        static string CritWords(OpenEvent e)
        {
            if (e.Effect == OpenEffect.Breach) return $"{SideName(e.Arc)} plating breached";
            if (e.Effect == OpenEffect.Engine) return "engines hit, a span less speed";
            if (e.Effect == OpenEffect.Weapon) return $"{e.DisabledGun} knocked out";
            return "nothing left there to break";
        }

        public static string LossLine(OpenBattle b, OpenEvent loss)
        {
            string who = Name(b, loss.ShipId);
            var source = b.Get(loss.TargetId);
            switch (loss.Loss)
            {
                case OpenLoss.Scuttled: return $"{who} went down with its parent.";
                case OpenLoss.Detonation: return $"{who} detonated.";
                case OpenLoss.Overheat: return $"{who} was lost to reactor strain.";
                case OpenLoss.Burning: return source == null ? $"{who} burned up." : $"{who} burned up in a fire set by {source.Name}.";
                case OpenLoss.Collision: return $"{who} was lost to impact damage.";
                case OpenLoss.Hit:
                    if (source != null && OpenFightReport.LinkedHit(b, loss, b.Log.Count, out _))
                        return $"{who} destroyed by {source.Name}.";
                    break;
            }
            return $"{who} destroyed.";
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
                string text = Describe(b, e);
                if (text == null) continue;
                if (e.Kind != OpenEventKind.CrewPaid && text == last && lines.Count > 0 && lines[lines.Count - 1].Turn == turn && lines[lines.Count - 1].Theirs == theirs)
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

    /// <summary>Read-only battle facts shared by the closing card and the detailed tally.
    /// Fired uses attacker/victim IDs. Consequences use the victim's ID and a one-based source hit.</summary>
    public sealed class OpenFightReport
    {
        public int Kills, Enemies, Dealt, Stripped, Crits, Taken, Lost, Fleet, Best, TopDamage, Paid;
        public string BestBy = "", TopShip = "", Moment = "";
        public int FinisherId = -1, VictimId = -1;
        public string Weapon = "";
        public OpenLoss Cause;

        public static bool LinkedHit(OpenBattle b, OpenEvent effect, int before, out OpenEvent hit)
        {
            hit = default;
            if (effect.Kind != OpenEventKind.Destroyed && effect.Kind != OpenEventKind.Critical && effect.Kind != OpenEventKind.Boost) return false;
            if (effect.HitRef <= 0 || effect.HitRef > before || effect.HitRef > b.Log.Count) return false;
            hit = b.Log[effect.HitRef - 1];
            if (hit.Kind != OpenEventKind.Fired || hit.TargetId != effect.ShipId || b.Get(hit.TargetId) == null || b.Get(hit.ShipId) == null) return false;
            if (effect.Kind != OpenEventKind.Destroyed) return true;
            return effect.Loss == OpenLoss.Hit && hit.Amount > 0 && hit.ShipId == effect.TargetId && hit.ShipId != hit.TargetId;
        }

        public static string EffectText(OpenEvent e)
        {
            switch (e.Effect)
            {
                case OpenEffect.Breach: return $"{OpenNarration.SideName(e.Arc)} breached";
                case OpenEffect.Engine: return "engines damaged";
                case OpenEffect.Weapon: return $"{e.DisabledGun} disabled";
                default: return "";
            }
        }

        public static OpenFightReport Of(OpenBattle b)
        {
            var report = new OpenFightReport();
            var damage = new int[b.Ships.Count];
            foreach (var s in b.Ships)
                if (!s.IsCraft)
                {
                    if (s.Side == OpenSide.Player) report.Fleet++;
                    else report.Enemies++;
                }
            var defeated = b.Outcome == OpenOutcome.Defeat ? OpenSide.Player : OpenSide.Enemy;
            int lastRemoval = -1, system = -1, biggest = -1;
            for (int i = 0; i < b.Log.Count; i++)
            {
                var e = b.Log[i];
                var who = b.Get(e.ShipId);
                if (who == null) continue;
                switch (e.Kind)
                {
                    case OpenEventKind.CrewPaid:
                        if (who.Side == OpenSide.Player) report.Paid += e.Amount;
                        break;
                    case OpenEventKind.Fired:
                        var victim = b.Get(e.TargetId);
                        if (victim == null || who.Side == victim.Side) break;
                        if (victim.Side == defeated && e.Amount > 0 && (biggest < 0 || e.Amount > b.Log[biggest].Amount)) biggest = i;
                        if (who.Side == OpenSide.Enemy) { report.Taken += e.Amount; break; }
                        report.Dealt += e.Amount;
                        report.Stripped += e.Absorbed;
                        if (e.Amount > report.Best) { report.Best = e.Amount; report.BestBy = who.Name; }
                        damage[who.Id] += e.Amount;
                        if (damage[who.Id] > report.TopDamage) { report.TopDamage = damage[who.Id]; report.TopShip = who.Name; }
                        break;
                    case OpenEventKind.Critical:
                    case OpenEventKind.Boost:
                        if (e.CriticalMarker || !LinkedHit(b, e, i, out var shot) || b.Get(shot.ShipId).Side == who.Side) break;
                        if (who.Side == OpenSide.Enemy && e.Kind == OpenEventKind.Critical) report.Crits++;
                        if (who.Side == defeated && !who.IsCraft && e.Effect != OpenEffect.None) system = i;
                        break;
                    case OpenEventKind.Destroyed:
                    case OpenEventKind.Escaped:
                        if (who.IsCraft) break;
                        // A boss core can take several attached parts down with it. Those are
                        // consequences of the core's loss, never additional kills or finishers.
                        if (e.Loss == OpenLoss.Scuttled && lastRemoval >= 0 && who.CoreId == b.Log[lastRemoval].ShipId) break;
                        if (who.Side == defeated) lastRemoval = i;
                        if (e.Kind == OpenEventKind.Escaped || e.Loss == OpenLoss.Scuttled) break;
                        if (who.Side == OpenSide.Enemy) report.Kills++;
                        else report.Lost++;
                        break;
                }
            }
            // Only the final non-craft removal can explain the outcome. An escape or a part vanishing
            // must never promote an unrelated earlier shot to the winning blow.
            if (lastRemoval >= 0 && (b.Outcome == OpenOutcome.Victory || b.Outcome == OpenOutcome.Defeat))
            {
                var loss = b.Log[lastRemoval];
                report.VictimId = loss.ShipId;
                report.Cause = loss.Loss;
                if (loss.Kind == OpenEventKind.Escaped)
                    report.Moment = OpenNarration.Describe(b, loss);
                else if (LinkedHit(b, loss, lastRemoval, out var hit) && b.Get(hit.ShipId).Side != defeated)
                {
                    report.FinisherId = hit.ShipId;
                    report.Weapon = hit.Text ?? "";
                    report.Moment = $"{b.Get(hit.ShipId).Name} finished {b.Get(loss.ShipId).Name}.";
                }
                else if (loss.Loss != OpenLoss.Scuttled && loss.Loss != OpenLoss.Unknown && loss.Loss != OpenLoss.Hit)
                    report.Moment = OpenNarration.LossLine(b, loss);
            }
            if (report.Moment == "" && system >= 0)
            {
                var effect = b.Log[system];
                var shot = b.Log[effect.HitRef - 1];
                report.Moment = $"{b.Get(shot.ShipId).Name} hit {b.Get(effect.ShipId).Name} ({EffectText(effect)}).";
            }
            if (report.Moment == "" && biggest >= 0)
            {
                var shot = b.Log[biggest];
                report.Moment = $"{b.Get(shot.ShipId).Name} dealt {shot.Amount} hull to {b.Get(shot.TargetId).Name}.";
            }
            return report;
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
