using System;
using System.Collections.Generic;

namespace Silence.Core.Open
{
    /// <summary>Something a boss has declared it will do on its next turn, drawn on the table a turn ahead: a ring and a line of text.</summary>
    public sealed class OpenTelegraph
    {
        public Vec Pos;
        public int Radius;
        public string Text = "";
    }

    /// <summary>
    /// A boss fight's state: which ship is its core, which phase it is in, and its own counters. What each kind of
    /// boss does is code in <see cref="Bosses"/>, keyed by <see cref="Kind"/>.
    /// </summary>
    public sealed class OpenBoss
    {
        public string Kind = "";
        public string Name = "";
        public int CoreId = -1;
        /// <summary>0 at first; it goes up as the core's hull falls past each of the boss's thresholds.</summary>
        public int Phase;
        /// <summary>Rounds the fight has run (your turns begun).</summary>
        public int Clock;
        /// <summary>What it has declared for its next turn ("" for nothing), by the boss's own key.</summary>
        public string Intent = "";
        /// <summary>The Undertow: how far the Well drags every ship each round, in plane units.</summary>
        public int Pull;
    }

    /// <summary>
    /// The boss framework. A boss is a core ship, any number of parts that ride with it (each a ship with its own
    /// hull, <see cref="OpenShip.CoreId"/>), phases by the core's hull, a rule for the whole table each round, and
    /// moves declared a turn ahead (<see cref="OpenBattle.Telegraphs"/>). The battle calls in here at fixed points;
    /// everything is whole numbers and goes through the battle's own rules (hits, shoves), so it replays from the seed.
    /// </summary>
    public static class Bosses
    {
        public const int S = OpenMath.Span;

        // ---- The Undertow: numbers
        public const int WellPull = 3 * S, WellPullDeep = 5 * S, WellReach = 4 * S, WellDamage = 3;
        public const int PulseEvery = 3, PulseReach = 10 * S, PulsePush = 8 * S;
        /// <summary>Rocks stop being dragged in this close to the lens, so the well does not wall itself up.</summary>
        public const int RockShelf = 7 * S;

        /// <summary>Is there a boss of this kind in code?</summary>
        public static bool Known(string kind) => kind == "undertow";

        /// <summary>
        /// Put a boss on the table: its core (and parts), scaled by the run's tuning for enemy hull and damage
        /// (percent). The battle's other enemy ships are its escorts.
        /// </summary>
        public static OpenBoss Build(OpenBattle b, string kind, int hullPercent = 100, int damagePercent = 100)
        {
            if (!Known(kind)) throw new ArgumentException($"unknown boss '{kind}'");
            var boss = new OpenBoss { Kind = kind };
            switch (kind)
            {
                case "undertow":
                {
                    boss.Name = "The Undertow";
                    boss.Pull = WellPull;
                    var core = new OpenShip
                    {
                        Name = "The Undertow", Art = "con_menders", Side = OpenSide.Enemy, IsCommander = false, Anchored = true,
                        MaxSpeed = 0, Agility = 0, Radius = 2200, Hull = 40 * hullPercent / 100, MaxHull = 40 * hullPercent / 100,
                        Shields = 4, MaxShields = 4, Armor = new[] { 2, 2, 2, 2 }, HeatCap = 12,
                    };
                    core.Weapons.Add(new OpenWeapon { Name = "Lens beam", Fore = true, Sides = true, Aft = true, Range = 16 * S, Damage = Math.Max(1, 3 * damagePercent / 100), Type = OpenDamage.Lance, Source = "other" });
                    b.Add(core, 12000, 0, 180, 0);
                    boss.CoreId = core.Id;
                    // its escorts are Weights: nothing shoves them, and the Well does not move them
                    foreach (var s in b.Ships)
                        if (s.Side == OpenSide.Enemy && !s.IsCraft && s != core)
                        {
                            s.Anchored = true;
                            s.Name = "Weight";
                        }
                    Renumber(b, "Weight");
                    break;
                }
            }
            b.Boss = boss;
            return boss;
        }

        static void Renumber(OpenBattle b, string name)
        {
            int n = 0;
            foreach (var s in b.Ships) if (s.Name == name) n++;
            if (n < 2) return;
            int k = 1;
            foreach (var s in b.Ships) if (s.Name == name) s.Name = name + " " + k++;
        }

        public static OpenShip Core(OpenBattle b) => b.Boss == null ? null : b.Get(b.Boss.CoreId);

        /// <summary>The start of a round (your turn begins): the boss's rule for the whole table.</summary>
        public static void RoundStart(OpenBattle b)
        {
            var boss = b.Boss;
            var core = Core(b);
            if (boss == null || core == null || !core.Alive) return;
            boss.Clock++;
            switch (boss.Kind)
            {
                case "undertow":
                    if (boss.Clock > 1) Well(b, boss, core);
                    // in the deep phase the lens can only be hit through the gap in its ring, which moves a side a round
                    if (boss.Phase >= 1) core.GapArc = (core.GapArc + 1) % 4;
                    break;
            }
        }

        /// <summary>The Well: every ship that is not anchored slides toward the lens, rocks too; what ends close to it is crushed a little.</summary>
        static void Well(OpenBattle b, OpenBoss boss, OpenShip core)
        {
            b.Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = core.Id, TargetId = -1, Amount = boss.Pull / S, Text = $"BOSS  THE WELL PULLS {boss.Pull / S} SPANS" });
            foreach (var r in b.Rocks)
            {
                int d = OpenMath.Dist(r.Pos, core.Pos);
                if (d <= RockShelf) continue;
                var to = OpenMath.Toward(r.Pos, core.Pos, Math.Min(boss.Pull, d - RockShelf));
                bool clear = true;
                foreach (var s in b.Ships)
                    if (s.Alive && !s.IsCraft && OpenMath.Dist(to, s.Pos) < s.Radius + r.Radius + 200) clear = false;
                foreach (var o in b.Rocks)
                    if (o != r && OpenMath.Dist(to, o.Pos) < o.Radius + r.Radius) clear = false;
                if (clear) r.Pos = to;
            }
            foreach (var s in b.Ships.ToArray())
            {
                if (!s.Alive || s.IsCraft || s == core) continue;
                b.Shove(core.Pos, s, boss.Pull, true);
                if (!s.Alive || s.Anchored || OpenMath.Dist(s.Pos, core.Pos) - s.Radius - core.Radius > WellReach) continue;
                b.Crush(s, WellDamage, "the Well");
            }
        }

        /// <summary>After the enemy has declared its shots (your turn has begun): what the boss will do on its turn, shown on the table.</summary>
        public static void Plan(OpenBattle b)
        {
            var boss = b.Boss;
            var core = Core(b);
            b.Telegraphs.Clear();
            if (boss == null || core == null || !core.Alive) return;
            boss.Intent = "";
            switch (boss.Kind)
            {
                case "undertow":
                    if (boss.Clock % PulseEvery == 0)
                    {
                        boss.Intent = "pulse";
                        b.Telegraphs.Add(new OpenTelegraph { Pos = core.Pos, Radius = PulseReach + core.Radius, Text = $"LENS PULSE: PUSHES {PulsePush / S} SPANS" });
                    }
                    break;
            }
        }

        /// <summary>The boss's own move, as the enemy's turn begins: what it declared.</summary>
        public static void Act(OpenBattle b)
        {
            var boss = b.Boss;
            var core = Core(b);
            if (boss == null || core == null || !core.Alive || boss.Intent == "") return;
            switch (boss.Intent)
            {
                case "pulse":
                    b.Log.Add(new OpenEvent { Kind = OpenEventKind.Blast, ShipId = core.Id, TargetId = -1, Amount = PulseReach + core.Radius, From = core.Pos, To = core.Pos, Text = "Lens Pulse", Style = "pulse" });
                    foreach (var s in b.Ships.ToArray())
                        if (s.Alive && !s.IsCraft && s != core && OpenMath.Dist(s.Pos, core.Pos) - s.Radius - core.Radius <= PulseReach) b.Shove(core.Pos, s, PulsePush);
                    break;
            }
            boss.Intent = "";
            b.Telegraphs.Clear();
        }

        /// <summary>Has the core's hull fallen past the next threshold? Then the boss changes. Called whenever the battle checks if it is over.</summary>
        public static void CheckPhase(OpenBattle b)
        {
            var boss = b.Boss;
            var core = Core(b);
            if (boss == null || core == null || !core.Alive) return;
            switch (boss.Kind)
            {
                case "undertow":
                    if (boss.Phase == 0 && core.Hull * 2 <= core.MaxHull)
                    {
                        boss.Phase = 1;
                        boss.Pull = WellPullDeep;
                        core.GapArc = (int)OpenArc.Fore;
                        b.Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = core.Id, TargetId = -1, Amount = 1, Text = "BOSS  THE WELL DEEPENS" });
                    }
                    break;
            }
        }

        /// <summary>A ship has been destroyed: a core takes its parts with it.</summary>
        public static void Destroyed(OpenBattle b, OpenShip ship)
        {
            if (b.Boss == null || ship.Id != b.Boss.CoreId) return;
            b.Telegraphs.Clear();
            foreach (var p in b.Ships.ToArray())
                if (p.Alive && p.CoreId == ship.Id) b.Scuttle(p);
        }

        /// <summary>The one thing to know right now, short enough for the hint line.</summary>
        public static string Short(OpenBattle b)
        {
            var boss = b.Boss;
            if (boss == null) return "";
            switch (boss.Kind)
            {
                case "undertow":
                    return boss.Phase >= 1
                        ? $"The Well pulls {boss.Pull / S} spans a round now. Only hits through the open side of its ring hurt it."
                        : $"The Well pulls every ship {boss.Pull / S} spans toward the lens each round. Stay more than {WellReach / S} spans out.";
            }
            return "";
        }

        /// <summary>One line on what the boss is and does now, for the hint under its name.</summary>
        public static string Describe(OpenBattle b)
        {
            var boss = b.Boss;
            if (boss == null) return "";
            switch (boss.Kind)
            {
                case "undertow":
                    return $"The Well: as each round begins every ship slides {boss.Pull / S} spans toward it, rocks too; a ship that ends within {WellReach / S} spans takes {WellDamage}, past shields and armor. "
                         + $"Every third turn its Lens Pulse throws everything within {PulseReach / S} spans out {PulsePush / S}. "
                         + (boss.Phase >= 1 ? "Its ring is closed but for one side, which moves round a side each round: only hits through the open side hurt it." : "At half hull the pull deepens and its shield ring closes but for one moving gap.");
            }
            return "";
        }
    }
}
