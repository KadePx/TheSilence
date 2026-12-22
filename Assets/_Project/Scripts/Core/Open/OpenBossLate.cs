using System;
using System.Collections.Generic;

namespace Silence.Core.Open
{
    /// <summary>
    /// The later bosses, on the same framework as the first two: Parhelion (Sector 2), the three rival flagships of
    /// Sector 3 (the Lumen Tribunal, the Assembly, the Anthem), the Quarry Engine, and the Approach's two: the Last
    /// Door and the Silence. Each is a core, its parts, and what it does at the framework's fixed points.
    /// </summary>
    public static partial class Bosses
    {
        // ---- numbers
        public const int RefractReach = 6 * S, ShardHull = 8, SplinterHull = 3, MaxShards = 4, BuildEvery = 2, RefractFullRounds = 2;
        public const int JudgeLance = 4, SpinalLance = 6, HeraldMute = 2;
        public const int VoteGun = 3, ShelterShields = 2, ShelterCap = 6, VoteCraft = 4;
        public const int AnthemSynapse = 14 * S, AnthemSynapseShed = 8 * S, SongEvery = 3, SongReach = 8 * S, ShedChoristers = 4, ShardReach = 6 * S;
        public const int ThrowReach = 20 * S, ThrowDamage = 6, ThrowBurst = 2 * S;
        public const int DoorWakes = 3, SlabRing = 2700;
        public const int FieldRadius = 3 * S, SealMarks = 6, SundogDamage = 2;

        static bool LateKnown(string kind)
            => kind == "parhelion" || kind == "tribunal" || kind == "assembly" || kind == "anthem" || kind == "quarry" || kind == "last_door" || kind == "silence";

        static int Pct(int value, int percent) => Math.Max(1, value * percent / 100);

        static void Say(OpenBattle b, OpenShip core, string text)
            => b.Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = core.Id, TargetId = -1, Amount = 1, Text = "BOSS  " + text });

        static OpenShip Part(OpenBattle b, OpenShip core, string name, string art, int ox, int oy, int hull, int radius, string role)
        {
            var p = new OpenShip
            {
                Name = name, Art = art, Side = OpenSide.Enemy, Anchored = true, CoreId = core.Id, PartOffset = new Vec(ox, oy), Role = role,
                MaxSpeed = 0, Agility = 0, Radius = radius, Hull = hull, MaxHull = hull, HeatCap = 8,
            };
            return b.Add(p, core.Pos.X + ox, core.Pos.Y + oy, 180, 0);
        }

        static OpenWeapon Beam(string name, int damage, int range, bool lance = true, bool foreOnly = false)
            => new OpenWeapon { Name = name, Fore = true, Sides = !foreOnly, Aft = !foreOnly, Range = range, Damage = damage, Type = lance ? OpenDamage.Lance : OpenDamage.Kinetic, Source = "other" };

        static List<OpenShip> Escorts(OpenBattle b, OpenShip core)
        {
            var list = new List<OpenShip>();
            foreach (var s in b.Ships.ToArray())
                if (s.Side == OpenSide.Enemy && !s.IsCraft && s.CoreId < 0 && s != core) list.Add(s);
            return list;
        }

        static List<OpenShip> Yours(OpenBattle b, Vec from)
        {
            var list = new List<OpenShip>();
            foreach (var s in b.Ships.ToArray())
                if (s.Alive && s.Side == OpenSide.Player && !s.IsCraft) list.Add(s);
            list.Sort((x, y) => OpenMath.Dist(x.Pos, from) != OpenMath.Dist(y.Pos, from) ? OpenMath.Dist(x.Pos, from).CompareTo(OpenMath.Dist(y.Pos, from)) : x.Id.CompareTo(y.Id));
            return list;
        }

        static int Living(OpenBattle b, string role)
        {
            int n = 0;
            foreach (var s in b.Ships.ToArray()) if (s.Alive && s.Role.StartsWith(role)) n++;
            return n;
        }

        /// <summary>A point near <paramref name="around"/> clear of every ship and rock, trying a ring of bearings; the centre if none is.</summary>
        static Vec ClearSpot(OpenBattle b, Vec around, int distance, int radius, int firstBearing = 180)
        {
            for (int k = 0; k < 12; k++)
            {
                var at = OpenMath.Step(around, firstBearing + (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * 30, distance);
                if (Math.Abs(at.X) > b.HalfWidth - radius - 500 || Math.Abs(at.Y) > b.HalfHeight - radius - 500) continue;
                bool clear = true;
                foreach (var s in b.Ships.ToArray())
                    if (s.Alive && !s.IsCraft && OpenMath.Dist(at, s.Pos) < s.Radius + radius + 400) clear = false;
                foreach (var r in b.Rocks)
                    if (OpenMath.Dist(at, r.Pos) < r.Radius + radius + 300) clear = false;
                if (clear) return at;
            }
            return around;
        }

        static OpenShip Arrive(OpenBattle b, OpenShip ship, Vec at, OpenShip from)
        {
            b.Add(ship, at.X, at.Y, 180, 0);
            b.Log.Add(new OpenEvent { Kind = OpenEventKind.Spawned, ShipId = ship.Id, TargetId = from.Id, From = from.Pos, To = at });
            return ship;
        }

        // ================================================================ build

        static void BuildLate(OpenBattle b, OpenBoss boss, int hp, int dp)
        {
            OpenShip Core(string name, string art, int hull, int radius, int shields, int[] armor, bool moves)
            {
                var c = new OpenShip
                {
                    Name = name, Art = art, Side = OpenSide.Enemy, Anchored = !moves, MaxSpeed = moves ? 2 : 0, Agility = moves ? 90 : 0, Radius = radius,
                    Hull = Pct(hull, hp), MaxHull = Pct(hull, hp), Shields = shields, MaxShields = shields, Armor = armor, HeatCap = 12,
                };
                b.Add(c, 13000, 0, 180, 0);
                boss.CoreId = c.Id;
                boss.Name = name;
                return c;
            }
            switch (boss.Kind)
            {
                case "parhelion":
                {
                    var escorts = Escorts(b, null);
                    var core = Core("Parhelion", "con_openhand", 36, 1500, 3, new[] { 1, 1, 1, 1 }, true);
                    core.Mirror = true;
                    core.Weapons.Add(Beam("Prism beam", Pct(4, dp), 14 * S));
                    foreach (var s in escorts) MakeShard(boss, s);
                    Renumber(b, "Shard");
                    break;
                }
                case "tribunal":
                {
                    var escorts = Escorts(b, null);
                    var core = Core("Lumen Tribunal", "asc_hand", 44, 2000, 4, new[] { 3, 2, 2, 1 }, false);
                    core.Launches = 1;
                    core.LaunchEvery = 1;
                    Part(b, core, "Herald Spire", "asc_escort", 600, -3000, Pct(12, hp), 800, "spire");
                    foreach (var s in escorts)
                    {
                        s.Name = "Judge";
                        s.Role = "judge";
                        s.Anchored = true;
                        s.MaxSpeed = 0;
                        s.Agility = 0;
                        s.Hull = s.MaxHull = Pct(18, hp);
                        s.Weapons.Clear();
                        s.Launches = 0;
                    }
                    Renumber(b, "Judge");
                    break;
                }
                case "assembly":
                {
                    var core = Core("The Assembly", "con_commoncause", 30, 1800, 5, new[] { 2, 2, 2, 2 }, false);
                    core.Role = "hall";
                    string[] names = { "Guns", "Shields", "Hangar", "Yard", "Lantern", "Engines" };
                    string[] motion = { "broadside", "shelter", "launch", "broadside", "shelter", "launch" };
                    for (int i = 0; i < 6; i++)
                    {
                        var at = OpenMath.Step(new Vec(0, 0), 30 + i * 60, 3300);
                        Part(b, core, names[i], i % 2 == 0 ? "con_skiff" : "con_frigate", at.X, at.Y, Pct(12, hp), 700, "vote:" + motion[i]);
                    }
                    break;
                }
                case "anthem":
                {
                    var core = Core("The Anthem", "cho_cantor", 46, 1800, 3, new[] { 2, 2, 2, 2 }, true);
                    core.SynapseReach = AnthemSynapse;
                    core.Weapons.Add(Beam("Anthem's voice", Pct(4, dp), 13 * S, false));
                    break;
                }
                case "quarry":
                {
                    var core = Core("The Quarry Engine", "asc_tally", 50, 2000, 0, new[] { 3, 3, 3, 2 }, false);
                    core.Weapons.Add(Beam("Cutting beam", Pct(4, dp), 6 * S));
                    Part(b, core, "Cutting arm", "asc_escort", -1200, -2900, Pct(16, hp), 800, "arm");
                    Part(b, core, "Cutting arm", "asc_escort", -1200, 2900, Pct(16, hp), 800, "arm");
                    Renumber(b, "Cutting arm");
                    break;
                }
                case "last_door":
                {
                    var core = Core("The Last Door", "con_menders", 40, 1600, 0, new[] { 2, 2, 2, 2 }, false);
                    for (int i = 0; i < 3; i++)
                    {
                        var at = OpenMath.Step(new Vec(0, 0), 180 + i * 90, SlabRing);
                        var slab = Part(b, core, "Slab", "asc_escort", at.X, at.Y, Pct(14, hp), 800, "slab" + i);
                        slab.Armor = new[] { 3, 3, 3, 3 };
                        var lance = Beam("Sentinel lance", Pct(4, dp), 14 * S);
                        lance.Disabled = 999; // dormant
                        slab.Weapons.Add(lance);
                    }
                    Renumber(b, "Slab");
                    break;
                }
                case "silence":
                {
                    // Second Shadow's cost: a Silence that has seen your shadow is a third again as deep
                    var core = Core("The Silence", "asc_tithe", b.Perks.Has("second_shadow") ? 80 : 60, 2000, 0, new[] { 2, 2, 2, 2 }, false);
                    for (int i = 0; i < 2; i++)
                    {
                        var hand = Part(b, core, "Hand", "asc_escort", -2600, i == 0 ? -2600 : 2600, Pct(20, hp), 800, "hand");
                        hand.Weapons.Add(Beam("Unmaking lance", Pct(5, dp), 15 * S));
                        Part(b, core, "Eye", "con_skiff", 800, i == 0 ? -3400 : 3400, Pct(14, hp), 700, "eye");
                    }
                    Renumber(b, "Hand");
                    Renumber(b, "Eye");
                    break;
                }
            }
        }

        static void MakeShard(OpenBoss boss, OpenShip s)
        {
            s.Name = "Shard";
            s.Mirror = true;
            s.Radius = 600;
            s.Hull = s.MaxHull = Pct(ShardHull, boss.HullPercent);
            s.Shields = s.MaxShields = 0;
            for (int i = 0; i < 4; i++) { s.ShieldArcs[i] = 0; s.Armor[i] = 0; }
            s.MaxSpeed = 6;
            s.Agility = 135;
            s.Launches = 0;
            s.Weapons.Clear();
            s.Weapons.Add(Beam("Shard beam", Pct(2, boss.DamagePercent), 10 * S));
        }

        // ================================================================ round start

        static void RoundStartLate(OpenBattle b, OpenBoss boss, OpenShip core)
        {
            switch (boss.Kind)
            {
                case "last_door":
                {
                    if (!boss.Awake)
                    {
                        bool shot = false;
                        foreach (var s in b.Ships.ToArray()) if (s.Side == OpenSide.Enemy && !s.IsCraft && s.Hull < s.MaxHull) shot = true;
                        if (boss.Clock < DoorWakes && !shot) break;
                        boss.Awake = true;
                        foreach (var s in b.Ships.ToArray())
                            if (s.Role.StartsWith("slab")) foreach (var w in s.Weapons) w.Disabled = 0;
                        Say(b, core, "THE DOOR WAKES");
                        break;
                    }
                    boss.Count += boss.Phase >= 1 ? 2 : 1;
                    foreach (var s in b.Ships.ToArray())
                    {
                        if (!s.Alive || !s.Role.StartsWith("slab")) continue;
                        var off = OpenMath.Step(new Vec(0, 0), core.Heading + SlabArc(boss, s) * 90, SlabRing);
                        var to = new Vec(core.Pos.X + off.X, core.Pos.Y + off.Y);
                        b.Log.Add(new OpenEvent { Kind = OpenEventKind.Moved, ShipId = s.Id, TargetId = -1, From = s.Pos, To = to, Path = new[] { s.Pos, to } });
                        s.PartOffset = off;
                        s.Pos = to;
                    }
                    break;
                }
                case "silence":
                    if (boss.Clock == 1)
                    {
                        // its first Echoes: the ships your run lost (or the rival's, if it got here first), then your two smallest
                        var mine = Yours(b, core.Pos);
                        mine.Sort((x, y) => x.MaxHull != y.MaxHull ? x.MaxHull.CompareTo(y.MaxHull) : x.Id.CompareTo(y.Id));
                        int made = 0;
                        bool rivalSaid = false;
                        foreach (var dead in boss.Fallen)
                        {
                            if (made >= 2) break;
                            if (dead.Role != "rival") Say(b, core, "IT WEARS THE " + dead.Name.ToUpperInvariant());
                            else if (!rivalSaid) Say(b, core, "IT WEARS THE " + dead.Name.ToUpperInvariant() + "'S DEAD");
                            rivalSaid |= dead.Role == "rival";
                            Echo(b, core, dead, FallenCap(mine, dead));
                            made++;
                        }
                        if (rivalSaid) Renumber(b, "Echo of the " + boss.Fallen.Find(f => f.Role == "rival").Name);
                        for (int i = 0; made < 2 && i < mine.Count; i++, made++) Echo(b, core, mine[i]);
                    }
                    break;
            }
        }

        /// <summary>Which side of the core a slab stands on now (0 fore, 1 starboard, 2 aft, 3 port).</summary>
        static int SlabArc(OpenBoss boss, OpenShip slab) => (slab.Role[4] - '0' + boss.Count) % 4;

        /// <summary>
        /// The most hull an Echo of a lost ship may have: half the lost ship's, but never more than the larger of the
        /// two Echoes your smallest living ships would make, so a lost battleship is no harder than the Echoes before R13.
        /// </summary>
        public static int FallenCap(List<OpenShip> smallestFirst, OpenShip dead)
        {
            int half = Math.Max(1, dead.MaxHull / 2);
            if (smallestFirst.Count == 0) return half;
            int cap = Math.Max(1, smallestFirst[Math.Min(1, smallestFirst.Count - 1)].MaxHull / 2);
            return Math.Min(half, cap);
        }

        /// <summary>
        /// The Silence's copy of a ship: its guns, half its hull (or <paramref name="hull"/>), on the other side. A ship
        /// of yours on the table, a ship your run lost, or one of the rival's (see <see cref="OpenBoss.Fallen"/>).
        /// </summary>
        static OpenShip Echo(OpenBattle b, OpenShip core, OpenShip of, int hull = -1)
        {
            bool worn = of.Role.StartsWith("fallen:") || of.Role == "rival";
            if (hull <= 0) hull = Math.Max(1, of.MaxHull / 2);
            var e = new OpenShip
            {
                Name = (worn ? "Echo of the " : "Echo of ") + of.Name, Art = of.Art, Side = OpenSide.Enemy, Echo = true, MaxSpeed = Math.Max(2, of.MaxSpeed), Agility = Math.Max(45, of.Agility),
                Radius = of.Radius, Hull = hull, MaxHull = hull, Role = worn ? of.Role : "",
            };
            // a rival's ship carries its guns as weapons, as any enemy does
            if (of.Side == OpenSide.Enemy)
                foreach (var w0 in of.Weapons)
                {
                    if (w0.NoDamage || w0.Mine) continue;
                    var w = w0.Clone();
                    w.Source = "other";
                    w.Disabled = 0;
                    if (w.Missile && w.Reload <= 0) w.Reload = 2;
                    e.Weapons.Add(w);
                }
            foreach (var a in of.Abilities)
            {
                if (a.Kind != OpenKind.Fire || a.Weapon == null || a.Weapon.NoDamage || a.Weapon.Mine) continue;
                var w = a.Weapon.Clone();
                w.Name = a.Name;
                w.Source = "other";
                w.Disabled = 0;
                if (w.Missile && w.Reload <= 0) w.Reload = 2;
                e.Weapons.Add(w);
            }
            if (e.Weapons.Count == 0) e.Weapons.Add(Beam("Point guns", 2, 9 * S, false));
            return Arrive(b, e, ClearSpot(b, core.Pos, core.Radius + 5 * S, e.Radius), core);
        }

        // ================================================================ plan

        static void PlanLate(OpenBattle b, OpenBoss boss, OpenShip core)
        {
            switch (boss.Kind)
            {
                case "parhelion":
                {
                    boss.Rock = null;
                    int shards = 0;
                    foreach (var s in b.Ships.ToArray()) if (s.Alive && s.Mirror && s != core) shards++;
                    if (boss.Clock % BuildEvery != 0 || shards >= MaxShards) break;
                    foreach (var r in b.Rocks)
                        if (r.Scrap == 0 && (boss.Rock == null || OpenMath.Dist(r.Pos, core.Pos) < OpenMath.Dist(boss.Rock.Pos, core.Pos))) boss.Rock = r;
                    if (boss.Rock == null) break;
                    boss.Intent = "build";
                    b.Telegraphs.Add(new OpenTelegraph { Pos = boss.Rock.Pos, Radius = boss.Rock.Radius + 800, Text = "BUILDS A SHARD FROM THIS ROCK" });
                    break;
                }
                case "tribunal":
                {
                    boss.Intent = "go";
                    boss.TargetId = -1;
                    int judges = Living(b, "judge");
                    if (judges == 0 || boss.Clock <= boss.Until) break;
                    OpenShip prey = null;
                    foreach (var s in Yours(b, core.Pos))
                        if (prey == null || s.Hull < prey.Hull) prey = s;
                    if (prey == null) break;
                    boss.TargetId = prey.Id;
                    b.Telegraphs.Add(new OpenTelegraph { ShipId = prey.Id, Pos = prey.Pos, Radius = prey.Radius + 700, Text = $"SENTENCED: {judges} LANCE{(judges > 1 ? "S" : "")}" });
                    break;
                }
                case "assembly":
                {
                    boss.Intent = "go";
                    string won = Tally(b, boss, out int broadside, out int shelter, out int launch);
                    b.Telegraphs.Add(new OpenTelegraph { Pos = core.Pos, Radius = core.Radius + 4200, Text = $"VOTE: BROADSIDE {broadside}  SHELTER {shelter}  LAUNCH {launch} - {won.ToUpperInvariant()} PASSES" });
                    break;
                }
                case "anthem":
                    if (boss.Clock % SongEvery != 0) break;
                    boss.Intent = "song";
                    b.Telegraphs.Add(new OpenTelegraph { Pos = core.Pos, Radius = SongReach + core.Radius, Text = "THE SONG: SILENCES SHIPS INSIDE" });
                    break;
                case "quarry":
                {
                    boss.Throws.Clear();
                    int arms = Living(b, "arm");
                    var rocks = new List<OpenRock>();
                    foreach (var r in b.Rocks) if (r.Scrap == 0 && OpenMath.Dist(r.Pos, core.Pos) <= ThrowReach + core.Radius) rocks.Add(r);
                    rocks.Sort((x, y) => OpenMath.Dist(x.Pos, core.Pos).CompareTo(OpenMath.Dist(y.Pos, core.Pos)));
                    var prey = Yours(b, core.Pos);
                    for (int i = 0; i < arms && i < rocks.Count && prey.Count > 0; i++)
                    {
                        var at = prey[i % prey.Count].Pos;
                        if (i >= prey.Count) at = new Vec(at.X, at.Y + 3 * S);
                        boss.Throws.Add(new OpenThrow { Rock = rocks[i], At = at });
                        b.Telegraphs.Add(new OpenTelegraph { Pos = at, Radius = ThrowBurst, Text = $"ROCK THROW: {Pct(ThrowDamage, boss.DamagePercent)}" });
                    }
                    if (boss.Throws.Count > 0) boss.Intent = "throw";
                    break;
                }
                case "silence":
                {
                    boss.Intent = "go";
                    boss.Fields.Clear();
                    if (boss.Phase < 1 || boss.Waking) break;
                    int eyes = Living(b, "eye");
                    var prey = Yours(b, core.Pos);
                    for (int i = 0; i < eyes && i < prey.Count; i++)
                    {
                        boss.Fields.Add(prey[i].Pos);
                        b.Telegraphs.Add(new OpenTelegraph { Pos = prey[i].Pos, Radius = FieldRadius, Text = "SILENCE FIELD" });
                    }
                    break;
                }
            }
        }

        /// <summary>The Assembly's vote: one for each living section, and the Hall's, which changes each round. Ties go Broadside, Shelter, Launch.</summary>
        public static string Tally(OpenBattle b, OpenBoss boss, out int broadside, out int shelter, out int launch)
        {
            broadside = shelter = launch = 0;
            foreach (var s in b.Ships.ToArray())
            {
                if (!s.Alive || !s.Role.StartsWith("vote:")) continue;
                if (s.Role == "vote:broadside") broadside++; else if (s.Role == "vote:shelter") shelter++; else launch++;
            }
            int hall = boss.Clock % 3;
            if (hall == 1) broadside++; else if (hall == 2) shelter++; else launch++;
            return broadside >= shelter && broadside >= launch ? "broadside" : shelter >= launch ? "shelter" : "launch";
        }

        // ================================================================ act

        static void ActLate(OpenBattle b, OpenBoss boss, OpenShip core)
        {
            switch (boss.Kind)
            {
                case "parhelion":
                    if (boss.Intent != "build" || boss.Rock == null || !b.Rocks.Contains(boss.Rock)) break;
                    b.Rocks.Remove(boss.Rock);
                    var shard = new OpenShip { Art = "asc_escort", Side = OpenSide.Enemy };
                    MakeShard(boss, shard);
                    Arrive(b, shard, boss.Rock.Pos, core);
                    boss.Rock = null;
                    break;
                case "tribunal":
                {
                    var prey = b.Get(boss.TargetId);
                    boss.TargetId = -1;
                    if (prey == null || !prey.Alive) break;
                    var lance = Beam("Judgment lance", Pct(JudgeLance, boss.DamagePercent), 18 * S, true, true);
                    foreach (var j in b.Ships.ToArray())
                    {
                        if (!j.Alive || j.Role != "judge" || !prey.Alive) continue;
                        if (b.Check(j, lance, prey) == Shot.Clear) b.Hit(j, lance, prey);
                        else b.Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = j.Id, TargetId = -1, Text = "NO LINE" });
                    }
                    break;
                }
                case "assembly":
                {
                    string won = Tally(b, boss, out _, out _, out _);
                    Say(b, core, "THE MOTION PASSES: " + won.ToUpperInvariant());
                    var sections = new List<OpenShip>();
                    foreach (var s in b.Ships.ToArray()) if (s.Alive && (s == core || s.CoreId == core.Id)) sections.Add(s);
                    if (won == "broadside")
                    {
                        var gun = Beam("Assembly guns", Pct(VoteGun, boss.DamagePercent), 14 * S, false);
                        foreach (var s in sections)
                        {
                            foreach (var t in Yours(b, s.Pos))
                                if (b.Check(s, gun, t) == Shot.Clear) { b.Hit(s, gun, t); break; }
                            if (b.Outcome != OpenOutcome.Ongoing) return;
                        }
                    }
                    else if (won == "shelter")
                    {
                        foreach (var s in sections)
                        {
                            // shields over what the section was built with, up to the cap, and they stay
                            s.ShieldOver = Math.Max(s.ShieldOver, Math.Min(ShelterCap - s.MaxShields, s.ShieldOver + ShelterShields));
                            for (int i = 0; i < 4; i++) s.ShieldArcs[i] = Math.Min(s.MaxShields + s.ShieldOver, s.ShieldArcs[i] + ShelterShields);
                        }
                        b.Log.Add(new OpenEvent { Kind = OpenEventKind.Shields, ShipId = core.Id, TargetId = -1, Amount = ShelterShields });
                    }
                    else
                    {
                        var craft = b.EnemyCraft ?? new OpenShip { Name = "Gunship", Radius = 500, MaxHull = 3, Move = 4 * S, Weapons = { new OpenWeapon { Name = "Gunship", Range = OpenBattle.CraftReach, Damage = Pct(2, boss.DamagePercent) } } };
                        for (int i = 0; i < VoteCraft; i++) b.Spawn(core, craft);
                    }
                    break;
                }
                case "anthem":
                    if (boss.Intent != "song") break;
                    b.Log.Add(new OpenEvent { Kind = OpenEventKind.Blast, ShipId = core.Id, TargetId = -1, Amount = SongReach + core.Radius, From = core.Pos, To = core.Pos, Text = "The Song", Style = "pulse" });
                    foreach (var s in Yours(b, core.Pos))
                        if (OpenMath.Dist(s.Pos, core.Pos) - s.Radius - core.Radius <= SongReach) b.Silence(s, 1);
                    break;
                case "quarry":
                {
                    var rock = Beam("Thrown rock", Pct(ThrowDamage, boss.DamagePercent), 200 * S, false);
                    foreach (var t in boss.Throws)
                    {
                        if (!b.Rocks.Contains(t.Rock)) continue;
                        b.Rocks.Remove(t.Rock);
                        b.Log.Add(new OpenEvent { Kind = OpenEventKind.Blast, ShipId = core.Id, TargetId = -1, Amount = ThrowBurst, From = core.Pos, To = t.At, Text = "Rock Throw", Style = "cluster" });
                        bool clear = true;
                        foreach (var s in b.Ships.ToArray())
                        {
                            if (!s.Alive || s.IsCraft) continue;
                            if (s.Side == OpenSide.Player && OpenMath.Dist(s.Pos, t.At) - s.Radius <= ThrowBurst) b.Hit(core, rock, s);
                            if (s.Alive && OpenMath.Dist(s.Pos, t.At) < s.Radius + 700 + 300) clear = false;
                        }
                        if (b.Outcome != OpenOutcome.Ongoing) return;
                        if (clear) b.Rocks.Add(new OpenRock { Name = "Debris", Art = "iso_wreck", Pos = t.At, Radius = 700 });
                    }
                    boss.Throws.Clear();
                    break;
                }
                case "silence":
                    foreach (var at in boss.Fields)
                        foreach (var s in Yours(b, at))
                            if (OpenMath.Dist(s.Pos, at) - s.Radius <= FieldRadius) b.Silence(s, 1);
                    boss.Fields.Clear();
                    if (boss.Phase >= 2 && b.Orders.Count > 0)
                    {
                        // the Mouth is open: an order is unmade, for the rest of the fight
                        var gone = b.Orders[b.Orders.Count - 1];
                        b.Orders.RemoveAt(b.Orders.Count - 1);
                        Say(b, core, "UNMAKES " + gone.Name.ToUpperInvariant());
                    }
                    break;
            }
        }

        // ================================================================ phases

        static void CheckPhaseLate(OpenBattle b, OpenBoss boss, OpenShip core)
        {
            switch (boss.Kind)
            {
                case "parhelion":
                    if (boss.Phase == 0 && core.Hull * 3 <= core.MaxHull)
                    {
                        boss.Phase = 1;
                        boss.Until = boss.Clock + RefractFullRounds;
                        Say(b, core, "REFRACT AT FULL STRENGTH");
                    }
                    break;
                case "tribunal":
                    if (boss.Phase == 0 && Living(b, "judge") == 0)
                    {
                        boss.Phase = 1;
                        core.Weapons.Add(Beam("Spinal lance", Pct(SpinalLance, boss.DamagePercent), 18 * S));
                        b.Telegraphs.Clear();
                        Say(b, core, "THE TRIBUNAL TURNS ITS OWN LANCE");
                    }
                    break;
                case "anthem":
                    if (boss.Phase == 0 && core.Hull * 2 <= core.MaxHull)
                    {
                        boss.Phase = 1;
                        core.SynapseReach = AnthemSynapseShed;
                        Say(b, core, "THE ANTHEM SHEDS ITS VANES");
                        for (int i = 0; i < ShedChoristers; i++)
                        {
                            var c = new OpenShip
                            {
                                Name = "Chorister", Art = "cho_chorister", Side = OpenSide.Enemy, MaxSpeed = 6, Agility = 135, Radius = 750,
                                Hull = Pct(10, boss.HullPercent), MaxHull = Pct(10, boss.HullPercent),
                            };
                            c.Weapons.Add(Beam("Acid spit", Pct(3, boss.DamagePercent), 13 * S, false));
                            // thrown clear of the shrunken synapse: they arrive Feral
                            Arrive(b, c, ClearSpot(b, core.Pos, AnthemSynapseShed + 2 * S, c.Radius, 180 + i * 90), core);
                        }
                    }
                    break;
                case "last_door":
                    if (boss.Phase == 0 && Living(b, "slab") <= 1)
                    {
                        boss.Phase = 1;
                        core.Weapons.Add(Beam("Threshold beam", Pct(6, boss.DamagePercent), 16 * S));
                        Say(b, core, "THE RING SPINS FASTER");
                    }
                    break;
                case "silence":
                {
                    int phase = boss.Waking
                        ? (core.Hull * 2 <= core.MaxHull ? 2 : 0)
                        : core.Hull * 3 <= core.MaxHull ? 2 : core.Hull * 3 <= core.MaxHull * 2 ? 1 : 0;
                    if (phase <= boss.Phase) break;
                    if (boss.Phase < 1 && phase >= 1 && !boss.Waking)
                    {
                        Say(b, core, "THE EYES OPEN");
                        OpenShip strongest = null;
                        foreach (var s in Yours(b, core.Pos))
                            if (strongest == null || s.MaxHull > strongest.MaxHull) strongest = s;
                        if (strongest != null) Echo(b, core, strongest);
                    }
                    if (phase >= 2) Say(b, core, "THE MOUTH OPENS");
                    boss.Phase = phase;
                    break;
                }
            }
        }

        static void DestroyedLate(OpenBattle b, OpenBoss boss, OpenShip ship)
        {
            var core = Core(b);
            switch (boss.Kind)
            {
                case "parhelion":
                    if (ship.Mirror && ship.Id != boss.CoreId)
                    {
                        // a Shard breaks into two Splinters: craft, so flak and small guns clear them
                        var splinter = new OpenShip { Name = "Splinter", Radius = 400, MaxHull = SplinterHull, Move = 4 * S };
                        splinter.Weapons.Add(new OpenWeapon { Name = "Splinter", Range = OpenBattle.CraftReach, Damage = Pct(1, boss.DamagePercent) });
                        b.Spawn(ship, splinter);
                        b.Spawn(ship, splinter);
                    }
                    break;
                case "tribunal":
                    if (ship.Role == "spire" && core != null && core.Alive)
                    {
                        boss.Until = boss.Clock + HeraldMute;
                        boss.TargetId = -1;
                        b.Telegraphs.Clear();
                        Say(b, core, "THE HERALD FALLS SILENT");
                    }
                    if (ship.Id == boss.CoreId)
                        foreach (var j in b.Ships.ToArray())
                            if (j.Alive && j.Role == "judge") b.Scuttle(j);
                    break;
                case "assembly":
                    if (ship.Id != boss.CoreId) break;
                    // the Speaker is gone: whatever is left strikes its colours
                    foreach (var s in b.Ships.ToArray())
                    {
                        if (!s.Alive || s.Side != OpenSide.Enemy || s.IsCraft || s.CoreId == ship.Id) continue;
                        s.Escaped = true;
                        b.Log.Add(new OpenEvent { Kind = OpenEventKind.Escaped, ShipId = s.Id, TargetId = -1, Amount = s.Hull, From = s.Pos, To = s.Pos });
                    }
                    break;
                case "silence":
                    // an Echo of a ship your run lost, destroyed again: it is laid to rest
                    if (ship.Echo && ship.Role.StartsWith("fallen:"))
                        b.Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = ship.Id, TargetId = -1, Amount = 1, Text = "LAID TO REST" });
                    if (ship.Id != boss.CoreId) break;
                    foreach (var e in b.Ships.ToArray())
                        if (e.Alive && e.Echo) b.Scuttle(e);
                    break;
            }
        }

        // ================================================================ hooks in a hit

        /// <summary>The Last Door: is this side of the core behind a standing slab?</summary>
        public static bool Covered(OpenBattle b, OpenShip target, int arc)
        {
            var boss = b.Boss;
            if (boss == null || boss.Kind != "last_door" || target.Id != boss.CoreId) return false;
            foreach (var s in b.Ships.ToArray())
                if (s.Alive && s.Role.StartsWith("slab") && SlabArc(boss, s) == arc) return true;
            return false;
        }

        /// <summary>Speaker's Gavel: the first enemy shot at your flagship in a fight is struck out.</summary>
        public static bool Gavel(OpenBattle b, OpenShip shooter, OpenShip target)
        {
            if (b.Perks.GavelUsed || !b.Perks.Has("speakers_gavel") || shooter == null || shooter.Side != OpenSide.Enemy || target.Side != OpenSide.Player || !target.Flagship) return false;
            b.Perks.GavelUsed = true;
            b.Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = -1, Amount = 1, Text = "GAVEL  SHOT STRUCK OUT" });
            return true;
        }

        /// <summary>
        /// What a hit's hull damage becomes before it lands. One Body: a Chorus ship in the Anthem's synapse passes half
        /// (rounded up) to the Anthem. Anthem Shard: your ships near your flagship take 1 less.
        /// </summary>
        public static int Share(OpenBattle b, OpenShip target, int hull)
        {
            if (hull <= 0 || target.IsCraft) return hull;
            if (target.Side == OpenSide.Player)
            {
                if (target.Flagship && hull >= target.Hull && !b.Perks.LastLightUsed && b.Perks.Has("last_light"))
                {
                    // Last Light: once a fight, the blow that would end the flagship leaves it at 1
                    b.Perks.LastLightUsed = true;
                    b.Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = -1, Amount = 1, Text = "LAST LIGHT  HOLDS AT 1" });
                    return target.Hull - 1;
                }
                if (!b.Perks.Has("anthem_shard")) return hull;
                OpenShip flag = null;
                foreach (var s in b.Ships.ToArray()) if (s.Alive && s.Side == OpenSide.Player && s.Flagship) flag = s;
                return flag != null && OpenMath.Dist(target.Pos, flag.Pos) <= ShardReach ? hull - 1 : hull;
            }
            int passed = AnthemShare(b, target, hull);
            if (passed > 0) b.Crush(Core(b), passed, "One Body");
            return hull - passed;
        }

        // The forecast must account for One Body without applying a hit to the Anthem.
        internal static int AnthemShare(OpenBattle b, OpenShip target, int hull)
        {
            if (hull <= 0 || target.IsCraft || target.Side != OpenSide.Enemy || b.Boss?.Kind != "anthem") return 0;
            var core = Core(b);
            if (core == null || !core.Alive || target == core || OpenMath.Dist(target.Pos, core.Pos) > core.SynapseReach) return 0;
            return (hull + 1) / 2;
        }

        /// <summary>After a hit has landed: Refract, and the trophies that answer a hit of yours.</summary>
        public static void Struck(OpenBattle b, OpenShip shooter, OpenShip target, OpenWeapon weapon, int dealt)
        {
            bool mine = shooter != null && shooter.Side == OpenSide.Player && !shooter.IsCraft;
            bool lance = weapon != null && weapon.Type == OpenDamage.Lance;
            var boss = b.Boss;
            if (boss != null && boss.Kind == "parhelion" && target.Mirror && lance && dealt > 0)
            {
                // Refract: half of it (all of it, for two rounds, once Parhelion is nearly done) goes on to the nearest other ship
                int on = boss.Phase >= 1 && boss.Clock <= boss.Until ? dealt : dealt / 2;
                var other = NearestOther(b, target, RefractReach, null);
                if (other != null && on > 0) b.Crush(other, on, "refracted light");
            }
            if (!mine || target.Side != OpenSide.Enemy) return;
            if (lance && dealt > 0 && b.Perks.Has("sundog_prism"))
            {
                var other = NearestOther(b, target, RefractReach, OpenSide.Enemy);
                if (other != null)
                {
                    int light = b.Log.Count;
                    b.Crush(other, SundogDamage, "the Sundog Prism");
                    b.Activate("sundog_prism", other, SundogDamage, false, light);
                }
            }
            if (!b.Perks.SealUsed && b.Perks.Has("ninth_seal") && target.Alive && !target.IsCraft)
            {
                b.Perks.SealUsed = true;
                target.Marked = Math.Max(target.Marked, SealMarks);
                b.Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = -1, Amount = SealMarks, Text = $"SENTENCED  MARKED {SealMarks}" });
                b.Activate("ninth_seal", target, SealMarks);
            }
        }

        static OpenShip NearestOther(OpenBattle b, OpenShip from, int reach, OpenSide? side)
        {
            OpenShip best = null;
            foreach (var s in b.Ships.ToArray())
            {
                if (!s.Alive || s == from || s.IsCraft || (side.HasValue && s.Side != side.Value)) continue;
                int d = OpenMath.Dist(s.Pos, from.Pos);
                if (d - s.Radius - from.Radius > reach) continue;
                if (best == null || d < OpenMath.Dist(best.Pos, from.Pos)) best = s;
            }
            return best;
        }

        // ================================================================ words

        static string ShortLate(OpenBattle b, OpenBoss boss)
        {
            switch (boss.Kind)
            {
                case "parhelion": return boss.Phase >= 1 && boss.Clock <= boss.Until ? "Lance hits on its mirrors bounce at full strength for now." : "Lance hits on its mirrors bounce half to the nearest other ship. Use guns.";
                case "tribunal": return boss.Phase >= 1 ? "The Judges are gone: its own Spinal lance fires every turn." : "Its Judges all fire at the ship it sentences. Leave their fore arcs, or kill a Judge.";
                case "assembly": return "It does what its sections vote for. Kill a section to swing the vote; kill the Hall to end it.";
                case "anthem": return boss.Phase >= 1 ? "Its synapse is 8 spans now, and its new Choristers are Feral." : "Half of every hit on a Chorus ship in its synapse goes to the Anthem.";
                case "quarry": return "Each arm throws a rock a turn where it shows. Kill the arms, or leave the rings.";
                case "last_door": return !boss.Awake ? "Dormant until it is shot at, or the third round." : boss.Phase >= 1 ? "The ring turns two places a round now, and the core has a beam." : "The core can be hit only through the side with no slab; the ring turns a place a round.";
                case "silence": return boss.Phase >= 2 ? "The Mouth is open: it unmakes an order every turn. Kill it." : boss.Phase >= 1 ? "Its Eyes paint Silence fields a turn ahead. Leave the rings." : boss.Fallen.Count > 0 ? "Its first Echoes wear the dead, with their guns. Then your own ships, at half hull." : "Its Echoes are your own ships at half hull, with your guns.";
            }
            return "";
        }

        static string DescribeLate(OpenBattle b, OpenBoss boss)
        {
            switch (boss.Kind)
            {
                case "parhelion":
                    return $"Refract: a lance hit on any mirror sends half its damage on to the nearest other ship within {RefractReach / S} spans, yours or its own. A destroyed Shard breaks into 2 Splinters. "
                         + $"Every {BuildEvery} rounds it builds a Shard from the rock it marks. At a third of its hull Refract is full damage for {RefractFullRounds} rounds.";
                case "tribunal":
                    return "Sentence: each round it names one of your ships, and on its turn every Judge fires a lance at it down its fore arc. "
                         + $"Destroy the Herald Spire to stop the sentences for {HeraldMute} rounds. With every Judge gone the Tribunal fires its own Spinal lance.";
                case "assembly":
                    return $"The Vote: each round its living sections vote, and the ring shows the count. Broadside: every section fires. Shelter: +{ShelterShields} shields to every section. Launch: {VoteCraft} gunships. "
                         + "Destroy sections to change what passes. Destroy the Hall and the rest surrender.";
                case "anthem":
                    return $"One Body: half of every hit on a Chorus ship within its synapse ({b.Get(boss.CoreId).SynapseReach / S} spans) lands on the Anthem instead. "
                         + $"Every {SongEvery} rounds its Song leaves ships within {SongReach / S} spans Silenced. At half hull it sheds {ShedChoristers} Choristers and its synapse shrinks.";
                case "quarry":
                    return $"Quarrying: each arm picks up a rock within {ThrowReach / S} spans and throws it where its ring shows: {Pct(ThrowDamage, boss.DamagePercent)} to your ships within {ThrowBurst / S} spans, and debris is left there. With both arms gone it only has its short Cutting beam.";
                case "last_door":
                    return "The Door: its slabs stand on three sides of the core and turn one place a round. The core takes hits only on a side with no slab. Destroy slabs to open more sides; with one left the ring turns twice as fast and the core fires a beam.";
                case "silence":
                    return (boss.Fallen.Count > 0 ? "Echoes: first the ships lost before you got here, with their guns, then copies of your own. Each has half the hull, never more than your second smallest ship's half. " : "Echoes: copies of your ships with your guns and half the hull. ")
                         + "Its Hands fire lances. At two thirds its Eyes paint Silence fields a turn ahead; at one third the Mouth unmakes an order every turn. Destroy the Mouth and everything else goes with it.";
            }
            return "";
        }
    }
}
