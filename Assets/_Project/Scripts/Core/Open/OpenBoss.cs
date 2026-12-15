using System;
using System.Collections.Generic;

namespace Silence.Core.Open
{
    /// <summary>
    /// Something declared a turn ahead, drawn on the table: a boss's ring and a line of text, or (<see cref="Width"/>
    /// above 0) a charged lane from <see cref="Pos"/> to <see cref="To"/> that hits every ship in it.
    /// </summary>
    public sealed class OpenTelegraph
    {
        public Vec Pos;
        public int Radius;
        public string Text = "";
        /// <summary>The ship it is about, when it is about one (the ring follows that ship); -1 for a place. A lane: the ship that charges it.</summary>
        public int ShipId = -1;
        /// <summary>A lane: where it ends, how wide it is (0: a ring), what it does to each ship in it, and the weapon it fires.</summary>
        public Vec To;
        public int Width, Damage;
        public OpenWeapon Weapon;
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
        /// <summary>Gallows Reach: its crane and prow sections (ship ids; -1 for none).</summary>
        public int CraneId = -1, ProwId = -1;
        /// <summary>Gallows Reach: the ship and the weapon its crane has declared it will take.</summary>
        public int GrappleShip = -1;
        public OpenCard GrappleCard;
        /// <summary>Counters and marks of the later bosses: a second clock, a target, whether it is awake or muted.</summary>
        public int Count, TargetId = -1, Until;
        public bool Awake, Waking;
        public Vec Spot;
        public OpenRock Rock;
        /// <summary>The run's tuning the boss was built with, for what it makes later in the fight.</summary>
        public int HullPercent = 100, DamagePercent = 100;
        /// <summary>The Quarry Engine: the rocks it will throw and where each lands. The Silence: where its fields will fall.</summary>
        public List<OpenThrow> Throws = new List<OpenThrow>();
        public List<Vec> Fields = new List<Vec>();
        /// <summary>Gallows Reach: what the crane has taken, and the copy the hulk fires back.</summary>
        public List<OpenStolen> Stolen = new List<OpenStolen>();
        /// <summary>
        /// The Silence: what it wears first, most recent loss first. Each is a pattern, never on the table: a ship your
        /// run lost (<see cref="OpenShip.Role"/> "fallen:" and its name, its guns as abilities) or the rival's (role
        /// "rival", its guns as weapons, named for the rival). Filled by the run; empty, its first Echoes are your
        /// two smallest ships as before.
        /// </summary>
        public List<OpenShip> Fallen = new List<OpenShip>();
    }

    /// <summary>A rock the Quarry Engine has picked up, and where it will come down.</summary>
    public sealed class OpenThrow
    {
        public OpenRock Rock;
        public Vec At;
    }

    /// <summary>A weapon torn off one of your ships: whose it was, the ability it was, and the gun the thief mounted.</summary>
    public sealed class OpenStolen
    {
        public int ShipId;
        public OpenCard Card;
        public OpenWeapon Mounted;
    }

    /// <summary>
    /// The boss framework. A boss is a core ship, any number of parts that ride with it (each a ship with its own
    /// hull, <see cref="OpenShip.CoreId"/>), phases by the core's hull, a rule for the whole table each round, and
    /// moves declared a turn ahead (<see cref="OpenBattle.Telegraphs"/>). The battle calls in here at fixed points;
    /// everything is whole numbers and goes through the battle's own rules (hits, shoves), so it replays from the seed.
    /// </summary>
    public static partial class Bosses
    {
        public const int S = OpenMath.Span;

        // ---- The Undertow: numbers
        public const int WellPull = 3 * S, WellPullDeep = 5 * S, WellReach = 4 * S, WellDamage = 3;
        public const int PulseEvery = 3, PulseReach = 10 * S, PulsePush = 8 * S;
        /// <summary>Rocks stop being dragged in this close to the lens, so the well does not wall itself up.</summary>
        public const int RockShelf = 7 * S;

        // ---- Gallows Reach: numbers
        /// <summary>The crane's reach and hit, how often it grapples (every this many rounds), and the most a stolen gun does in its hands.</summary>
        public const int CraneReach = 12 * S, CraneDamage = 3, GrappleEvery = 2, StolenDamageCap = 6;
        public const int Crates = 4, CrateScrap = 5, CrateRing = 5 * S;

        /// <summary>Is there a boss of this kind in code?</summary>
        public static bool Known(string kind) => kind == "undertow" || kind == "gallows" || LateKnown(kind);

        /// <summary>
        /// Put a boss on the table: its core (and parts), scaled by the run's tuning for enemy hull and damage
        /// (percent). The battle's other enemy ships are its escorts.
        /// </summary>
        public static OpenBoss Build(OpenBattle b, string kind, int hullPercent = 100, int damagePercent = 100)
        {
            if (!Known(kind)) throw new ArgumentException($"unknown boss '{kind}'");
            var boss = new OpenBoss { Kind = kind, HullPercent = hullPercent, DamagePercent = damagePercent };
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
                    foreach (var s in b.Ships.ToArray())
                        if (s.Side == OpenSide.Enemy && !s.IsCraft && s != core)
                        {
                            s.Anchored = true;
                            s.Name = "Weight";
                        }
                    Renumber(b, "Weight");
                    break;
                }
            }
            BuildLate(b, boss, hullPercent, damagePercent);
            if (kind == "gallows")
            {
                boss.Name = "Gallows Reach";
                // moored among the wrecks it is stripping: the keel is the core, with a prow of guns and the crane along its spine
                var keel = new OpenShip
                {
                    Name = "Gallows Reach", Art = "con_ledger", Side = OpenSide.Enemy, Anchored = true,
                    MaxSpeed = 0, Agility = 0, Radius = 1800, Hull = 40 * hullPercent / 100, MaxHull = 40 * hullPercent / 100,
                    Shields = 3, MaxShields = 3, Armor = new[] { 2, 2, 2, 1 }, HeatCap = 12,
                };
                keel.Weapons.Add(new OpenWeapon { Name = "Keel guns", Sides = true, Aft = true, Range = 12 * S, Damage = Math.Max(1, 3 * damagePercent / 100), Source = "other" });
                b.Add(keel, 12000, 0, 180, 0);
                boss.CoreId = keel.Id;
                var prow = new OpenShip
                {
                    Name = "Prow battery", Art = "asc_escort", Side = OpenSide.Enemy, Anchored = true, CoreId = keel.Id, PartOffset = new Vec(-3200, 0),
                    MaxSpeed = 0, Agility = 0, Radius = 800, Hull = 16 * hullPercent / 100, MaxHull = 16 * hullPercent / 100, Armor = new[] { 2, 1, 1, 0 }, HeatCap = 8,
                };
                prow.Weapons.Add(new OpenWeapon { Name = "Prow guns", Fore = true, Sides = true, Range = 13 * S, Damage = Math.Max(1, 4 * damagePercent / 100), Source = "other" });
                b.Add(prow, keel.Pos.X + prow.PartOffset.X, keel.Pos.Y + prow.PartOffset.Y, 180, 0);
                boss.ProwId = prow.Id;
                var crane = new OpenShip
                {
                    Name = "Grapple crane", Art = "con_skiff", Side = OpenSide.Enemy, Anchored = true, CoreId = keel.Id, PartOffset = new Vec(600, -3000),
                    MaxSpeed = 0, Agility = 0, Radius = 800, Hull = 14 * hullPercent / 100, MaxHull = 14 * hullPercent / 100, HeatCap = 8,
                };
                b.Add(crane, keel.Pos.X + crane.PartOffset.X, keel.Pos.Y + crane.PartOffset.Y, 180, 0);
                boss.CraneId = crane.Id;
                // its escorts are Pickers: their grapple arms hold a ship where the crane can reach it
                foreach (var s in b.Ships.ToArray())
                    if (s.Side == OpenSide.Enemy && !s.IsCraft && s.CoreId < 0 && s != keel)
                    {
                        s.Name = "Picker";
                        s.Weapons.Add(new OpenWeapon { Name = "Grapple arm", Family = "graviton", Fore = true, Sides = true, Range = 8 * S, Damage = 2, Tether = 1, Source = "other" });
                    }
                Renumber(b, "Picker");
            }
            b.Boss = boss;
            return boss;
        }

        static void Renumber(OpenBattle b, string name)
        {
            int n = 0;
            foreach (var s in b.Ships.ToArray()) if (s.Name == name) n++;
            if (n < 2) return;
            int k = 1;
            foreach (var s in b.Ships.ToArray()) if (s.Name == name) s.Name = name + " " + k++;
        }

        public static OpenShip Core(OpenBattle b) => b.Boss == null ? null : b.Get(b.Boss.CoreId);

        /// <summary>The start of a round (your turn begins): the boss's rule for the whole table.</summary>
        public static void RoundStart(OpenBattle b)
        {
            var boss = b.Boss;
            var core = Core(b);
            if (boss == null || core == null || !core.Alive) return;
            boss.Clock++;
            RoundStartLate(b, boss, core);
            switch (boss.Kind)
            {
                case "undertow":
                    if (boss.Clock > 1) Well(b, boss, core);
                    // in the deep phase the lens can only be hit through the gap in its ring, which moves a side a round
                    if (boss.Phase >= 1) core.GapArc = (core.GapArc + 1) % 4;
                    break;
            }
        }

        // ---- Gallows Reach

        /// <summary>Your guns the crane has not taken, across the fleet: it never takes the last one.</summary>
        static int GunsLeft(OpenBattle b)
        {
            int n = 0;
            foreach (var s in b.Ships.ToArray())
                if (s.Alive && s.Side == OpenSide.Player && !s.IsCraft)
                    foreach (var a in s.Abilities)
                        if (a.Kind == OpenKind.Fire && a.Weapon != null && !a.Stolen) n++;
            return n;
        }

        /// <summary>What the crane would take now: from the nearest of your ships with a gun left, its hardest-hitting one.</summary>
        static void PickGrapple(OpenBattle b, OpenBoss boss, OpenShip crane)
        {
            boss.GrappleShip = -1;
            boss.GrappleCard = null;
            if (GunsLeft(b) < 2) return;
            OpenShip prey = null;
            foreach (var s in b.Ships.ToArray())
            {
                if (!s.Alive || s.Side != OpenSide.Player || s.IsCraft || !s.Abilities.Exists(a => a.Kind == OpenKind.Fire && a.Weapon != null && !a.Stolen)) continue;
                if (prey == null || OpenMath.Dist(s.Pos, crane.Pos) < OpenMath.Dist(prey.Pos, crane.Pos)) prey = s;
            }
            if (prey == null) return;
            OpenCard take = null;
            foreach (var a in prey.Abilities)
                if (a.Kind == OpenKind.Fire && a.Weapon != null && !a.Stolen && (take == null || a.Weapon.Damage > take.Weapon.Damage)) take = a;
            boss.GrappleShip = prey.Id;
            boss.GrappleCard = take;
        }

        /// <summary>The crane's throw: 3 damage and the weapon it named, if that ship is still inside its reach.</summary>
        static void Grapple(OpenBattle b, OpenBoss boss, OpenShip core)
        {
            var crane = b.Get(boss.CraneId);
            var prey = b.Get(boss.GrappleShip);
            var card = boss.GrappleCard;
            boss.GrappleShip = -1;
            boss.GrappleCard = null;
            if (crane == null || !crane.Alive || prey == null || !prey.Alive || card == null || card.Stolen) return;
            if (OpenMath.Dist(prey.Pos, crane.Pos) - prey.Radius - crane.Radius > CraneReach)
            {
                b.Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = crane.Id, TargetId = -1, Text = "GRAPPLE FALLS SHORT" });
                return;
            }
            b.Hit(crane, new OpenWeapon { Name = "Grapple crane", Fore = true, Sides = true, Aft = true, Range = CraneReach + prey.Radius + crane.Radius, Damage = CraneDamage, Source = "other" }, prey);
            if (!prey.Alive) return;
            card.Stolen = true;
            var gun = card.Weapon.Clone();
            gun.Name = "Stolen " + card.Name;
            gun.Fore = gun.Sides = gun.Aft = true;
            gun.Damage = Math.Min(gun.Damage, StolenDamageCap);
            gun.Source = "other";
            core.Weapons.Add(gun);
            boss.Stolen.Add(new OpenStolen { ShipId = prey.Id, Card = card, Mounted = gun });
            b.Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = prey.Id, TargetId = crane.Id, Amount = 1, Text = $"STRIPPED  {card.Name.ToUpperInvariant()} TAKEN" });
        }

        /// <summary>The crane is gone (or the hulk with it): every weapon it took goes home.</summary>
        static void GiveBack(OpenBattle b, OpenBoss boss)
        {
            var core = Core(b);
            foreach (var st in boss.Stolen)
            {
                st.Card.Stolen = false;
                core?.Weapons.Remove(st.Mounted);
                var owner = b.Get(st.ShipId);
                if (owner != null && owner.Alive) b.Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = owner.Id, TargetId = -1, Amount = 1, Text = $"{st.Card.Name.ToUpperInvariant()} RETURNED" });
            }
            boss.Stolen.Clear();
            boss.GrappleShip = -1;
            boss.GrappleCard = null;
            b.Telegraphs.Clear();
        }

        /// <summary>Half hull: it scuttles its cargo. Crates round it block fire, and each is scrap for the ship of yours that reaches it.</summary>
        static void ScuttleCargo(OpenBattle b, OpenShip core)
        {
            b.Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = core.Id, TargetId = -1, Amount = 1, Text = "BOSS  SCUTTLES ITS CARGO" });
            int placed = 0;
            for (int a = 135; placed < Crates && a < 135 + 360; a += 30)
            {
                // toward your side of the table first, clear of every ship and rock
                var at = OpenMath.Step(core.Pos, a + 90, core.Radius + CrateRing);
                if (Math.Abs(at.X) > b.HalfWidth - 1500 || Math.Abs(at.Y) > b.HalfHeight - 1500) continue;
                bool clear = true;
                foreach (var s in b.Ships.ToArray())
                    if (s.Alive && !s.IsCraft && OpenMath.Dist(at, s.Pos) < s.Radius + 600 + 800) clear = false;
                foreach (var r in b.Rocks)
                    if (OpenMath.Dist(at, r.Pos) < r.Radius + 600 + 400) clear = false;
                if (!clear) continue;
                b.Rocks.Add(new OpenRock { Name = "Cargo crate", Art = "iso_wreck", Pos = at, Radius = 600, Scrap = CrateScrap });
                placed++;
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
                foreach (var s in b.Ships.ToArray())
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
            PlanLate(b, boss, core);
            switch (boss.Kind)
            {
                case "undertow":
                    if (boss.Clock % PulseEvery == 0)
                    {
                        boss.Intent = "pulse";
                        b.Telegraphs.Add(new OpenTelegraph { Pos = core.Pos, Radius = PulseReach + core.Radius, Text = $"LENS PULSE: PUSHES {PulsePush / S} SPANS" });
                    }
                    break;
                case "gallows":
                {
                    var crane = b.Get(boss.CraneId);
                    if (crane == null || !crane.Alive || boss.Clock % GrappleEvery != 0) break;
                    PickGrapple(b, boss, crane);
                    if (boss.GrappleCard == null) break;
                    boss.Intent = "grapple";
                    b.Telegraphs.Add(new OpenTelegraph { Pos = crane.Pos, Radius = CraneReach + crane.Radius, Text = $"GRAPPLE: TAKES {boss.GrappleCard.Name.ToUpperInvariant()} FROM {b.Get(boss.GrappleShip).Name.ToUpperInvariant()}" });
                    break;
                }
            }
        }

        /// <summary>The boss's own move, as the enemy's turn begins: what it declared.</summary>
        public static void Act(OpenBattle b)
        {
            var boss = b.Boss;
            var core = Core(b);
            if (boss == null || core == null || !core.Alive || boss.Intent == "") return;
            ActLate(b, boss, core);
            switch (boss.Intent)
            {
                case "pulse":
                    b.Log.Add(new OpenEvent { Kind = OpenEventKind.Blast, ShipId = core.Id, TargetId = -1, Amount = PulseReach + core.Radius, From = core.Pos, To = core.Pos, Text = "Lens Pulse", Style = "pulse" });
                    foreach (var s in b.Ships.ToArray())
                        if (s.Alive && !s.IsCraft && s != core && OpenMath.Dist(s.Pos, core.Pos) - s.Radius - core.Radius <= PulseReach) b.Shove(core.Pos, s, PulsePush);
                    break;
                case "grapple":
                    Grapple(b, boss, core);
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
            CheckPhaseLate(b, boss, core);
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
                case "gallows":
                    if (boss.Phase == 0 && core.Hull * 2 <= core.MaxHull)
                    {
                        boss.Phase = 1;
                        ScuttleCargo(b, core);
                    }
                    break;
            }
        }

        /// <summary>A ship has been destroyed: a core takes its parts with it.</summary>
        public static void Destroyed(OpenBattle b, OpenShip ship)
        {
            if (b.Boss == null) return;
            DestroyedLate(b, b.Boss, ship);
            if (ship.Id == b.Boss.CraneId || ship.Id == b.Boss.CoreId) GiveBack(b, b.Boss);
            if (ship.Id != b.Boss.CoreId) return;
            b.Telegraphs.Clear();
            foreach (var p in b.Ships.ToArray())
                if (p.Alive && p.CoreId == ship.Id) b.Scuttle(p);
        }

        /// <summary>The one thing to know right now, short enough for the hint line.</summary>
        public static string Short(OpenBattle b)
        {
            var boss = b.Boss;
            if (boss == null) return "";
            if (LateKnown(boss.Kind)) return ShortLate(b, boss);
            switch (boss.Kind)
            {
                case "undertow":
                    return boss.Phase >= 1
                        ? $"The Well pulls {boss.Pull / S} spans a round now. Only hits through the open side of its ring hurt it."
                        : $"The Well pulls every ship {boss.Pull / S} spans toward the lens each round. Stay more than {WellReach / S} spans out.";
                case "gallows":
                    return boss.Phase >= 1
                        ? $"It has scuttled its cargo: end a move beside a crate for {CrateScrap} scrap."
                        : $"Its crane takes a weapon every {GrappleEvery} rounds. Leave the ring it shows, or destroy the crane.";
            }
            return "";
        }

        /// <summary>One line on what the boss is and does now, for the hint under its name.</summary>
        public static string Describe(OpenBattle b)
        {
            var boss = b.Boss;
            if (boss == null) return "";
            if (LateKnown(boss.Kind)) return DescribeLate(b, boss);
            switch (boss.Kind)
            {
                case "undertow":
                    return $"The Well: as each round begins every ship slides {boss.Pull / S} spans toward it, rocks too; a ship that ends within {WellReach / S} spans takes {WellDamage}, past shields and armor. "
                         + $"Every third turn its Lens Pulse throws everything within {PulseReach / S} spans out {PulsePush / S}. "
                         + (boss.Phase >= 1 ? "Its ring is closed but for one side, which moves round a side each round: only hits through the open side hurt it." : "At half hull the pull deepens and its shield ring closes but for one moving gap.");
                case "gallows":
                    return $"Moored. Every {GrappleEvery} rounds its crane names a weapon and takes it from a ship within {CraneReach / S} spans; the hulk fires it back. "
                         + $"Destroy the crane and every weapon comes home ({boss.Stolen.Count} taken). "
                         + (boss.Phase >= 1 ? $"Its crates are worth {CrateScrap} scrap each to a ship that ends a move beside one." : "At half hull it scuttles cargo you can pick up.");
            }
            return "";
        }
    }
}
