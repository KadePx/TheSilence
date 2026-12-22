using System;
using System.Collections.Generic;

namespace Silence.Core.Open
{
    /// <summary>
    /// A relic or a veteran's perk did something in the fight. For the view, which shows its icon where it happened.
    /// Nothing in the rules reads it: it is kept apart from <see cref="OpenBattle.Log"/>, so the log, the playback's
    /// grouping and the victory report are the same with or without it.
    /// </summary>
    public struct OpenActivation
    {
        /// <summary>Index in <see cref="OpenBattle.Log"/> of the event it belongs to (-1: before the first).</summary>
        public int At;
        /// <summary>What acted: a relic's own key ("tungsten_cores"), one of <see cref="ActKey"/>, or a perk's id ("opening_salvo").</summary>
        public string Key;
        /// <summary>The ship it is shown on: the one that gained by it, or the one it was done to.</summary>
        public int ShipId;
        /// <summary>How much: damage added, damage stopped, stacks, command, whatever the key counts. 0: nothing to count.</summary>
        public int Amount;
        /// <summary>It kept something off a ship of yours.</summary>
        public bool Prevented;
    }

    /// <summary>Keys for relics whose effect is a plain number, not a rule of its own.</summary>
    public static class ActKey
    {
        public const string PlasmaStacks = "plasma_stacks", IonStacks = "ion_stacks", BurningBonus = "burning_bonus", IonisedBonus = "ionised_bonus",
            Focus = "focus", PointBlank = "point_blank", LanceNoLong = "lance_no_long", SteadyReach = "steady_reach", Evading = "evading",
            StatusWard = "status_ward", IonMarks = "ion_marks", BurnSpread = "burn_spread", HeatCap = "heat_cap", Shields = "shields",
            Mend = "mend", LowHullArmor = "low_hull_armor", FirstCommand = "first_turn_command";
        /// <summary>The perks a veteran can show in a fight, under their own ids.</summary>
        public const string OpeningSalvo = "opening_salvo", HardenedShields = "hardened_shields", ReadyCrew = "ready_crew";
    }

    /// <summary>A relic the fleet has with it, as a battle needs to know it: what to call it, what it looks like and which activations are its own.</summary>
    public sealed class OpenKeepsake
    {
        public string Id, Name, Icon, Text;
        /// <summary>What it adds to the flagship's heat cap and to its shields on every side.</summary>
        public int HeatCap, Shields;
        public readonly List<string> Keys = new List<string>();
    }

    public sealed partial class OpenBattle
    {
        /// <summary>Everything your relics and veterans have done so far, in the order of the log. Only the view reads it.</summary>
        public readonly List<OpenActivation> Activations = new List<OpenActivation>();
        /// <summary>The relics the fleet carries into this fight.</summary>
        public readonly List<OpenKeepsake> Keepsakes = new List<OpenKeepsake>();

        /// <summary>Note that a relic or perk acted, at an event of the log (the last one when none is named).</summary>
        internal void Activate(string key, OpenShip at, int amount = 0, bool prevented = false, int log = int.MinValue)
        {
            if (at == null) return;
            if (log == int.MinValue) log = Log.Count - 1;
            else if (log < 0) return; // the shot it would have been part of never landed
            // kept in the log's order: a few are only known once what came after them is over
            int i = Activations.Count;
            while (i > 0 && Activations[i - 1].At > log) i--;
            Activations.Insert(i, new OpenActivation { At = log, Key = key, ShipId = at.Id, Amount = amount, Prevented = prevented });
        }

        /// <summary>The first event of a kind that a ship brought about, from a place in the log on; -1 if there is none.</summary>
        int EventFrom(int start, OpenEventKind kind, int shipId)
        {
            for (int i = Math.Max(0, start); i < Log.Count; i++)
                if (Log[i].Kind == kind && Log[i].ShipId == shipId) return i;
            return -1;
        }

        readonly List<(string Key, OpenShip At, int Amount, bool Prevented)> inHit = new List<(string, OpenShip, int, bool)>();

        /// <summary>What the relics have in a hit that is about to land. Worked out before it changes anything; noted by <see cref="HitLanded"/>.</summary>
        void WeighHit(Vec fromPos, OpenShip shooter, OpenShip target, OpenWeapon weapon, bool missile, HitResult r)
        {
            inHit.Clear();
            if (r.Deflected || (weapon != null && weapon.NoDamage)) return;
            int arc = (int)OpenMath.ArcOf(target.Pos, target.Heading, fromPos);
            if (shooter != null && shooter.Side == OpenSide.Player && !shooter.IsCraft && target.Side == OpenSide.Enemy)
            {
                void Adds(string key, int amount) => inHit.Add((key, target, amount, false));
                if (RangeBands && weapon != null)
                {
                    if (r.Band > 0 && Perks.PointBlank > 0) Adds(ActKey.PointBlank, Perks.PointBlank);
                    if (r.Band < 0 && Perks.LanceNoLong && weapon.Type == OpenDamage.Lance && !shooter.NoLongPenalty) Adds(ActKey.LanceNoLong, LongPenalty);
                }
                if (r.Focus > 0 && Perks.Focus > 0) Adds(ActKey.Focus, Perks.Focus);
                if (target.Burning > 0 && Perks.BurningBonus > 0) Adds(ActKey.BurningBonus, Perks.BurningBonus);
                if (target.Ionised > 0 && Perks.IonisedBonus > 0) Adds(ActKey.IonisedBonus, Perks.IonisedBonus);
                if (weapon != null)
                {
                    if (weapon.Type == OpenDamage.Kinetic && target.Breached[arc] && Perks.Has("shell_hoist")) Adds("shell_hoist", 2);
                    int wounds = Perks.Has("ledger_of_wounds") ? Math.Min(3, StatusCount(target)) : 0;
                    if (wounds > 0) Adds("ledger_of_wounds", wounds);
                    // a shot only the steadier guns could make
                    if (!missile && !chaining && !weapon.Missile && Perks.SteadyReach > 0 && Momentum && shooter.MovedThisTurn == 0
                        && OpenMath.Dist(fromPos, target.Pos) - target.Radius > Math.Max(OpenMath.Span, Reach(weapon, fromPos, target.Pos) + Steady(shooter) - Perks.SteadyReach))
                        Adds(ActKey.SteadyReach, 0);
                }
                return;
            }
            if (target.Side != OpenSide.Player || target.IsCraft) return;
            void Stops(string key, int amount) { if (amount > 0) inHit.Add((key, target, amount, true)); }
            if (r.Armored > 0)
            {
                // how much less the plating would have stopped without each of them
                int teeth = Teeth(target);
                int all = PlateOn(target, arc) + target.BraceArmor + target.Evading + target.LastDitch + teeth;
                int Part(int part) => r.Armored - Math.Min(r.Armored, all - part);
                Stops(ActKey.Evading, Part(Math.Min(target.Evading, Perks.Evading)));
                Stops(ActKey.LowHullArmor, Part(target.LastDitch));
                Stops("grapnel_teeth", Part(teeth));
            }
            int more = target.ShieldsFromRelics + target.ShieldsFromPerk;
            if (more > 0 && r.Absorbed > 0 && (weapon == null || weapon.Type != OpenDamage.Ion))
            {
                // the shields a ship has beyond its own: they count once the hit has gone through all the rest on that side
                int own = Math.Max(0, target.MaxShields - more), level = target.ShieldArcs[arc];
                int up = Math.Max(0, Math.Min(more, level - own));
                int held = r.Absorbed - Math.Min(r.Absorbed, level - up);
                Stops(ActKey.Shields, Math.Min(held, target.ShieldsFromRelics));
                Stops(ActKey.HardenedShields, held - Math.Min(held, target.ShieldsFromRelics));
            }
        }

        /// <summary>The hit weighed last has landed: note what the relics had in it, on its event.</summary>
        void HitLanded(int log)
        {
            foreach (var p in inHit) Activate(p.Key, p.At, p.Amount, p.Prevented, log);
            inHit.Clear();
        }

        /// <summary>The armor on a side of a ship that is still whole and not eaten by acid.</summary>
        static int PlateOn(OpenShip s, int arc) => s.Breached[arc] ? 0 : Math.Max(0, s.Armor[arc] - s.Corroded);

        /// <summary>Grapnel Teeth: a ship of yours in a brawl, an enemy ship within 4 spans, has 1 more armor.</summary>
        int Teeth(OpenShip s) => s.Side == OpenSide.Player && !s.IsCraft && Perks.Has("grapnel_teeth")
            && Ships.Exists(o => o.Alive && o.Side == OpenSide.Enemy && !o.IsCraft && OpenMath.Dist(o.Pos, s.Pos) - o.Radius - s.Radius <= 4 * OpenMath.Span) ? 1 : 0;

        /// <summary>For the ship card: the armor Grapnel Teeth gives a ship where it is now.</summary>
        public int TeethOf(OpenShip s) => Teeth(s);

        /// <summary>The stacks of a status that take hold on a ship: Ash Seals keep some off yours.</summary>
        int Warded(OpenShip t, int stacks)
        {
            int ward = t.Side == OpenSide.Player ? Perks.StatusWard : 0;
            if (ward > 0 && stacks > 0 && !t.IsCraft) Activate(ActKey.StatusWard, t, Math.Min(ward, stacks), true);
            return Math.Max(0, stacks - ward);
        }

        bool loneStarShown;

        /// <summary>Your turn has begun: what the relics and a Ready Crew gave you for it.</summary>
        void TurnActivations(int ships, int salvoesLost)
        {
            var flag = Flag();
            if (Turn == 1 && Perks.FirstTurnCommand > 0) Activate(ActKey.FirstCommand, flag, Perks.FirstTurnCommand);
            if (Turn == 1 && ships > 3 && Perks.Has("quorum_bell")) Activate("quorum_bell", flag, ships - 3);
            if (salvoesLost > 0) Activate("paper_trail", flag, salvoesLost);
            if (flag != null && ships == 1 && !loneStarShown && Perks.Has("lone_star"))
            {
                loneStarShown = true;
                Activate("lone_star", flag, 2);
            }
            if (Turn == 1)
                foreach (var s in Live(OpenSide.Player))
                    if (s.FirstTurnAP > 0) Activate(ActKey.ReadyCrew, s, s.FirstTurnAP);
        }
    }
}
