using System;

namespace Silence.Core.Open
{
    /// <summary>
    /// The signature charge. A ship with a <see cref="OpenWeapon.Charged"/> weapon (an elite's or a gate's lead, or a
    /// commander) holds still for a turn and paints a lane straight ahead of it, as long as the weapon reaches. When the
    /// enemy's turn comes it fires down the lane before its other guns: every ship whose base is in it takes the hit,
    /// yours and its own alike. Stunned, Overheated or with the weapon knocked out in between, the charge is lost.
    /// </summary>
    public sealed partial class OpenBattle
    {
        /// <summary>The first turn a lane can be painted, how wide it is, and how many of your turns pass before the next.</summary>
        public const int ChargeFrom = 2, LaneWidth = 2 * OpenMath.Span, ChargeEvery = 2;
        /// <summary>A lane hits for this many times the weapon's damage.</summary>
        public const int ChargeMultiplier = 2;

        /// <summary>The lane this ship would paint with this weapon from where it sits now.</summary>
        public static OpenTelegraph Lane(OpenShip s, OpenWeapon w)
        {
            int damage = Math.Max(1, w.Damage * ChargeMultiplier);
            return new OpenTelegraph
            {
                ShipId = s.Id, Pos = s.Pos, To = OpenMath.Step(s.Pos, s.Heading, s.Radius + w.Range), Width = LaneWidth, Damage = damage, Weapon = w,
                Radius = s.Radius, Text = $"{w.Name.ToUpperInvariant()} CHARGING: {damage} TO ALL IN THE LANE",
            };
        }

        /// <summary>Is a base of this size at this point in the lane? The charging ship itself never is.</summary>
        public static bool InLane(OpenTelegraph lane, Vec pos, int radius)
            => lane != null && lane.Width > 0 && OpenMath.SegmentHits(lane.Pos, lane.To, pos, radius + lane.Width / 2);

        public static bool InLane(OpenTelegraph lane, OpenShip s)
            => s.Id != lane.ShipId && InLane(lane, s.Pos, s.Radius);

        /// <summary>The lane this ship has declared this turn; null if none.</summary>
        public OpenTelegraph LaneOf(OpenShip s) => Telegraphs.Find(t => t.Width > 0 && t.ShipId == s.Id);

        /// <summary>
        /// As your turn begins, after the boss's plan: each ship with a charged weapon that is ready, able to act and has a
        /// ship of yours ahead in reach declares its lane, holds where it is and keeps its heading.
        /// </summary>
        public void Charges()
        {
            foreach (var s in Ships.ToArray())
            {
                if (!s.Alive || s.Side != OpenSide.Enemy || s.IsCraft) continue;
                var w = s.Weapons.Find(x => x.Charged);
                if (w == null) continue;
                if (s.ChargeWait > 0) s.ChargeWait--;
                if (Turn < ChargeFrom || s.ChargeWait > 0 || s.CoreId >= 0 || s.StunnedThroughTurn >= Turn || Overheated(s) || w.Disabled > 0) continue;
                var lane = Lane(s, w);
                bool prey = false;
                foreach (var t in Ships.ToArray())
                    if (t.Alive && t.Side == OpenSide.Player && !t.IsCraft && InLane(lane, t)) prey = true;
                if (!prey) continue;
                Telegraphs.Add(lane);
                s.Charging = true;
                s.ChargeWait = ChargeEvery;
                s.IntentPos = s.Pos;
                s.IntentMoves = false;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = lane.Damage, Text = "CHARGING" });
            }
        }

        /// <summary>A lane that will not be fired: it goes from the table, and the table says so.</summary>
        void LoseCharge(OpenShip s)
        {
            var lane = LaneOf(s);
            if (lane == null) return;
            Telegraphs.Remove(lane);
            Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Text = "CHARGE LOST" });
        }

        /// <summary>The damage a lane does to one ship in it: a Tethered ship of yours, held off the line, takes half.</summary>
        public static int LaneDamage(OpenTelegraph lane, OpenShip t) => t.Side == OpenSide.Player && t.Tethered > 0 ? lane.Damage / 2 : lane.Damage;

        /// <summary>Fire this ship's declared lane, if it has one: every ship in it, either side, but craft and the ship itself.</summary>
        void FireCharge(OpenShip s)
        {
            var lane = LaneOf(s);
            if (lane == null) return;
            var w = lane.Weapon;
            if (w == null || w.Disabled > 0) { LoseCharge(s); return; }
            Telegraphs.Remove(lane);
            Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = lane.Width, From = lane.Pos, To = lane.To, Type = w.Type, Text = w.Name.ToUpperInvariant() + " FIRES" });
            foreach (var t in Ships.ToArray())
            {
                if (!t.Alive || t.IsCraft || !InLane(lane, t)) continue;
                int before = Log.Count;
                bool ion = w.Type == OpenDamage.Ion;
                // ion goes straight through the shields, and leaves none behind
                Hit(lane.Pos, s.Id, LaneDamage(lane, t), w.Name, t, false, w.Source, ion);
                for (int i = before; i < Log.Count; i++)
                    if (Log[i].Kind == OpenEventKind.Fired && Log[i].TargetId == t.Id)
                    {
                        var e = Log[i];
                        e.Type = w.Type;
                        e.Style = "lane";
                        Log[i] = e;
                        break;
                    }
                if (!t.Alive) continue;
                int stacks = ion || w.Type == OpenDamage.Plasma || w.Type == OpenDamage.Acid ? Warded(t, w.Stacks) : 0;
                if (ion)
                {
                    t.Shields = 0;
                    t.Ionised += stacks;
                    if (stacks > 0) Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = t.Id, TargetId = -1, Amount = t.Ionised, Text = $"IONISED {t.Ionised}" });
                }
                else if (w.Type == OpenDamage.Plasma && stacks > 0)
                {
                    t.Burning += stacks;
                    t.BurnedBy = s.Id;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = t.Id, TargetId = -1, Amount = t.Burning, Text = $"BURNING {t.Burning}" });
                }
                else if (w.Type == OpenDamage.Acid && stacks > 0)
                {
                    t.Corroded += stacks;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = t.Id, TargetId = -1, Amount = t.Corroded, Text = $"CORRODED {t.Corroded}" });
                }
                if (Outcome != OpenOutcome.Ongoing) return;
            }
        }
    }
}
