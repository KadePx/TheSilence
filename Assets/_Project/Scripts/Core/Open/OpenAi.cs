using System;
using System.Collections.Generic;
using System.Linq;

namespace Silence.Core.Open
{
    /// <summary>
    /// Enemy ships in the open battle. Each fires every gun that bears from where it sits, then moves to the spot it
    /// declared and turns to face. No dice: the same position always gives the same move.
    /// </summary>
    public static class OpenAi
    {
        /// <summary>
        /// The gun shot that would take the most hull, if any gun bears (ties go to the flagship). Then, if its
        /// launchers have reloaded, a missile salvo at the nearest ship in range, the enemy flagship first.
        /// </summary>
        public static bool Fire(OpenBattle b, OpenShip ship)
        {
            b.PicketFlak(ship);
            bool fired = FireGuns(b, ship);
            // a carrier launches its craft when its decks are ready
            if (ship.LaunchWait > 0) ship.LaunchWait--;
            else if (ship.Launches > 0 && b.EnemyCraft != null && b.CraftOut(ship.Side) < OpenBattle.MaxCraftOut)
            {
                for (int i = 0; i < ship.Launches && b.CraftOut(ship.Side) < OpenBattle.MaxCraftOut; i++)
                    if (b.Spawn(ship, b.EnemyCraft) == null) break;
                ship.LaunchWait = ship.LaunchEvery;
                fired = true;
            }
            // a minelayer drops one astern when a ship of yours is close enough to come after it
            if (ship.MineEvery > 0 && ship.MineWeapon != null)
            {
                if (ship.MineWait > 0) ship.MineWait--;
                else
                {
                    var near = Nearest(b, ship);
                    var spot = b.MineSpot(ship);
                    bool crowded = false;
                    foreach (var m in b.Missiles)
                        if (m.Alive && m.Mine && OpenMath.Dist(m.Pos, spot) < 3000) crowded = true;
                    if (near != null && !crowded && OpenMath.Dist(ship.Pos, near.Pos) <= 14000)
                    {
                        b.LayMine(ship, ship.MineWeapon);
                        ship.MineWait = ship.MineEvery - 1;
                        fired = true;
                    }
                }
            }
            if (ship.Reload > 0) ship.Reload--;
            if (ship.Reload > 0) return fired;
            foreach (var w in ship.Weapons)
            {
                if (!w.Missile) continue;
                OpenShip pick = null;
                int bestDist = int.MaxValue;
                foreach (var t in b.Ships.ToArray())
                {
                    if (!t.Alive || t.Side == ship.Side || b.Check(ship, w, t) != Shot.Clear) continue;
                    int d = OpenMath.Dist(ship.Pos, t.Pos) - (t.Flagship ? 100000 : 0);
                    if (d >= bestDist) continue;
                    bestDist = d;
                    pick = t;
                }
                if (pick == null) continue;
                b.Launch(ship, w, pick);
                ship.Reload = w.Reload;
                return true;
            }
            return fired;
        }

        /// <summary>
        /// Declare what this ship will fire at when the enemy's turn comes: the best gun shot from where it is now. It
        /// keeps to that target if any gun still bears on it then (your ships will have moved), else takes the best shot.
        /// </summary>
        public static void Plan(OpenBattle b, OpenShip ship)
        {
            ship.IntentTargetId = -1;
            ship.Feral = b.IsFeral(ship);
            var (w, t) = ship.Feral ? FeralShot(b, ship) : BestShot(b, ship, -1);
            if (w != null)
            {
                ship.IntentTargetId = t.Id;
                ship.IntentText = ship.Feral ? $"FERAL  {w.Name} {w.Damage}" : $"{w.Name} {w.Damage}";
                // the rest of its guns that bear from here, on the same target or the best other one
                if (!OneGun(b, ship))
                    foreach (var other in ship.Weapons)
                        if (other != w && !other.Missile && other.Disabled == 0 && (BestShot(b, ship, t.Id, other).Item1 ?? BestShot(b, ship, -1, other).Item1) != null)
                            ship.IntentText += $" + {other.Name} {other.Damage}";
                b.Spot(ship, t);
                return;
            }
            bool launch = ship.Launches > 0 && ship.LaunchWait == 0;
            bool missile = ship.Reload <= 1 && ship.Weapons.Exists(x => x.Missile);
            ship.IntentText = launch ? "LAUNCHING CRAFT" : missile ? "MISSILES READY" : ship.Feral ? "FERAL" : "CLOSING";
        }

        /// <summary>
        /// Declare where this ship will move once it has fired: the best spot in its ring as things stand now. It
        /// goes there whatever your ships do, so you can plan round it; only the way it faces is chosen on arrival.
        /// </summary>
        public static void PlanMove(OpenBattle b, OpenShip ship)
        {
            var to = Spot(b, ship);
            ship.IntentPos = to;
            ship.IntentMoves = to != ship.Pos;
        }

        /// <summary>
        /// How good it is to sit at a point on a heading: every gun that bears on something counts, most for the
        /// hardest hitter; then a clear line to the nearest of your ships, then being at the range it likes.
        /// </summary>
        static int Rate(OpenBattle b, OpenShip ship, OpenShip target, Vec at, int heading, int ideal)
        {
            int score = -Math.Abs(OpenMath.Dist(at, target.Pos) - ideal) / 10;
            int shots = 0;
            foreach (var w in ship.Weapons)
            {
                if (w.Missile || w.Charged) continue; // a charged weapon fires down its lane, not at what it is turned to
                foreach (var t in b.Ships.ToArray())
                    if (t.Alive && t.Side != ship.Side && !t.IsCraft && b.Check(at, heading, w, t, -OpenBattle.Jam(ship)) == Shot.Clear) { shots += 600 + w.Damage * 10; break; }
            }
            if (shots > 0) score += shots;
            else if (b.Clear(at, target.Pos)) score += 200;
            // a choir keeps round its Cantor when that costs it no gun
            if (ship.SynapseReach == 0)
                foreach (var o in b.Ships.ToArray())
                    if (o.Alive && o.Side == ship.Side && o.SynapseReach > 0 && OpenMath.Dist(o.Pos, at) <= o.SynapseReach) { score += 150; break; }
            return score;
        }

        /// <summary>The best facing at a point, within the ship's turn of the way it came, and how good it is.</summary>
        static (int Heading, int Score) BestFacing(OpenBattle b, OpenShip ship, OpenShip target, Vec at, int from, int ideal)
        {
            int limit = OpenBattle.FaceLimit(ship), bestHeading = from, bestScore = int.MinValue;
            for (int off = -limit; off <= limit; off += OpenMath.HeadingStep)
            {
                if (limit >= 180 && off == limit) break;
                int h = OpenMath.Norm(from + off);
                int score = Rate(b, ship, target, at, h, ideal) - Math.Abs(off) / OpenMath.HeadingStep; // the smaller turn on a tie
                if (score <= bestScore) continue;
                bestScore = score;
                bestHeading = h;
            }
            return (bestHeading, bestScore);
        }

        static int Ideal(OpenShip ship)
        {
            // stand off at well inside its guns' reach, not alongside
            int reach = 0;
            foreach (var w in ship.Weapons)
                if (!w.Missile && !w.Charged) reach = Math.Max(reach, w.Range);
            return Math.Max(ship.Broadsider ? 4000 : 3000, reach * 6 / 10);
        }

        /// <summary>
        /// The best point this ship can reach now: where it is, or one of 16 directions at a third, two thirds or
        /// all of its ring, with a clear straight path. Staying put costs a little, so a ship with no shot keeps closing.
        /// </summary>
        static Vec Spot(OpenBattle b, OpenShip ship)
        {
            var target = Nearest(b, ship);
            if (target == null) return ship.Pos;
            int ideal = Ideal(ship), range = b.Ring(ship);
            var best = ship.Pos;
            int bestScore = BestFacing(b, ship, target, ship.Pos, ship.Heading, ideal).Score - 60;
            for (int ring = 1; ring <= 3; ring++)
                for (int a = 0; a < 360; a += 22)
                {
                    var at = OpenMath.Step(ship.Pos, a, range * ring / 3);
                    if (at == ship.Pos || b.PathTo(ship, ship.Pos, at) != Stop.None) continue;
                    int score = BestFacing(b, ship, target, at, OpenMath.Bearing(ship.Pos, at), ideal).Score;
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = at;
                }
            return best;
        }

        /// <summary>
        /// Ships that fire one gun a turn: a Feral ship, a boss and its parts, and the Silence's Echoes (their numbers
        /// are tuned for one shot). Every other enemy fires each gun that bears.
        /// </summary>
        public static bool OneGun(OpenBattle b, OpenShip ship)
            => ship.Feral || ship.Echo || ship.CoreId >= 0 || (b.Boss != null && ship.Id == b.Boss.CoreId);

        static bool FireGuns(OpenBattle b, OpenShip ship) => Volley(b, ship, (w, t) => b.Hit(ship, w, t));

        /// <summary>
        /// The guns a ship fires in the enemy's turn, in order, each handed to <paramref name="fire"/> (the real turn
        /// hits; the forecast only works out what the hit would do). Returns whether any gun fired.
        /// </summary>
        static bool Volley(OpenBattle b, OpenShip ship, Action<OpenWeapon, OpenShip> fire)
        {
            if (ship.Feral)
            {
                // Feral: no plan and no choice. Its best gun at the nearest ship it can hit.
                var (gun, prey) = FeralShot(b, ship);
                if (gun == null) return false;
                fire(gun, prey);
                return true;
            }
            var (w, t) = BestShot(b, ship, ship.IntentTargetId);
            if (w == null) (w, t) = BestShot(b, ship, -1);
            if (w == null) return false;
            fire(w, t);
            if (OneGun(b, ship)) return true;
            // then the rest of its guns, hardest first: at the declared target while it bears, otherwise the best shot each has
            var rest = new List<OpenWeapon>();
            foreach (var g in ship.Weapons)
                if (g != w && !g.Missile && !g.Charged) rest.Add(g);
            rest.Sort((x, y) => y.Damage != x.Damage ? y.Damage.CompareTo(x.Damage) : ship.Weapons.IndexOf(x).CompareTo(ship.Weapons.IndexOf(y)));
            foreach (var g in rest)
            {
                if (!ship.Alive || b.Outcome != OpenOutcome.Ongoing) break;
                if (g.Disabled > 0) continue;
                var (gw, gt) = BestShot(b, ship, ship.IntentTargetId, g);
                if (gw == null) (gw, gt) = BestShot(b, ship, -1, g);
                if (gw != null) fire(gw, gt);
            }
            return true;
        }

        /// <summary>
        /// Has the ship this enemy declared it would fire at got clear of every gun it has? Then it fires at something
        /// else, or at nothing, and the line it declared is no longer true.
        /// </summary>
        public static bool Slipped(OpenBattle b, OpenShip s)
        {
            if (s.IntentTargetId < 0 || !s.Alive) return false;
            var t = b.Get(s.IntentTargetId);
            if (t == null || !t.Alive) return false;
            foreach (var w in s.Weapons)
                if (!w.Missile && !w.Charged && w.Disabled == 0 && b.Check(s, w, t) == Shot.Clear) return false;
            return true;
        }

        /// <summary>One gun's shot in the coming enemy turn, as the forecast sees it.</summary>
        public struct Threat
        {
            public int ShooterId, TargetId, Hull, Absorbed;
            public string Weapon;
            public int Damage;
            /// <summary>A charged lane, not a gun: it hits everything in it.</summary>
            public bool Lane;
        }

        /// <summary>
        /// What the enemy's guns will do when you end the turn as things stand (or with one of your ships moved to
        /// <paramref name="whatIfPos"/> facing <paramref name="whatIfHeading"/>): each gun's shot, in the order they
        /// fire, by the same choice the real turn makes. Nothing changes. <paramref name="approx"/> is true where the
        /// real turn can differ: a boss acts first, a salvo or craft lands first, or a gun hits more than one ship.
        /// Missiles and craft are not counted.
        /// </summary>
        public static List<Threat> Forecast(OpenBattle b, out bool approx, int whatIfShip = -1, Vec whatIfPos = default, int whatIfHeading = -1)
        {
            var list = new List<Threat>();
            approx = b.Boss != null || b.Missiles.Exists(m => m.Alive && !m.Mine);
            bool spread = false;
            if (b.Outcome != OpenOutcome.Ongoing) return list;
            var ships = b.Ships.ToArray();
            int n = ships.Length;
            var pos = new Vec[n]; var heading = new int[n]; var hull = new int[n]; var hits = new int[n]; var evading = new int[n];
            var marked = new int[n]; var moved = new int[n]; var feral = new bool[n]; var shields = new int[n][]; var reactive = new bool[n][]; var breached = new bool[n][]; var corroded = new int[n];
            for (int i = 0; i < n; i++)
            {
                var s = ships[i];
                pos[i] = s.Pos; heading[i] = s.Heading; hull[i] = s.Hull; hits[i] = s.HitsTaken; evading[i] = s.Evading;
                marked[i] = s.Marked; moved[i] = s.MovedThisTurn; feral[i] = s.Feral;
                shields[i] = (int[])s.ShieldArcs.Clone(); reactive[i] = (bool[])s.ReactiveUsed.Clone(); breached[i] = (bool[])s.Breached.Clone(); corroded[i] = s.Corroded;
            }
            try
            {
                var mover = whatIfShip >= 0 ? b.Get(whatIfShip) : null;
                if (mover != null && mover.Alive)
                {
                    mover.MovedThisTurn += OpenMath.Dist(mover.Pos, whatIfPos);
                    if (whatIfPos != mover.Pos) mover.Heading = OpenMath.Bearing(mover.Pos, whatIfPos);
                    mover.Pos = whatIfPos;
                    if (whatIfHeading >= 0) mover.Heading = OpenMath.Norm(whatIfHeading);
                }
                // as the turn ends: Patient Hull, focus fire afresh, and a whole ring moved is Evading
                foreach (var s in ships)
                {
                    if (s.Side == OpenSide.Player && !s.IsCraft && s.Alive && b.Perks.Has("patient_hull") && !s.FiredThisTurn && s.MaxShields > 0)
                        for (int i = 0; i < 4; i++) s.ShieldArcs[i] = Math.Max(s.ShieldArcs[i], Math.Min(s.MaxShields + s.ShieldOver, s.ShieldArcs[i] + 2));
                    s.HitsTaken = 0;
                    if (s.Side == OpenSide.Player && !s.IsCraft) s.Evading = b.Momentum && s.MovedThisTurn > 0 && s.MovedThisTurn >= OpenBattle.FullRing(s) - OpenMath.Span / 2 ? 1 + b.Perks.Evading : 0;
                }
                foreach (var s in ships)
                {
                    if (!s.Alive || s.Side != OpenSide.Enemy || s.IsCraft) continue;
                    if (s.StunnedThroughTurn >= b.Turn || OpenBattle.Overheated(s)) continue;
                    s.Feral = b.IsFeral(s);
                    var shooter = s;
                    // its charged lane goes off first: what it does to each ship of yours in it
                    var lane = b.LaneOf(s);
                    if (lane != null && lane.Weapon != null && lane.Weapon.Disabled == 0)
                        foreach (var t in ships)
                        {
                            if (!t.Alive || t.IsCraft || t.Side != OpenSide.Player || !OpenBattle.InLane(lane, t)) continue;
                            bool ion = lane.Weapon.Type == OpenDamage.Ion;
                            int arc = (int)OpenMath.ArcOf(t.Pos, t.Heading, lane.Pos);
                            var r = b.Resolve(lane.Pos, shooter, OpenBattle.LaneDamage(lane, t), t, lane.Weapon.Source, ion);
                            t.ShieldArcs[arc] -= r.Absorbed;
                            t.Hull -= r.Hull;
                            t.HitsTaken++;
                            if (t.Marked > 0) t.Marked--;
                            if (ion) t.Shields = 0;
                            if (lane.Weapon.Type == OpenDamage.Acid) t.Corroded += Math.Max(0, lane.Weapon.Stacks - b.Perks.StatusWard);
                            if (t.Alive && r.Hull >= OpenBattle.CritThreshold && t.Armor[arc] > 0) t.Breached[arc] = true;
                            list.Add(new Threat { ShooterId = s.Id, TargetId = t.Id, Weapon = lane.Weapon.Name, Damage = lane.Damage, Hull = r.Hull, Absorbed = r.Absorbed, Lane = true });
                        }
                    bool alive = true;
                    Volley(b, s, (w, t) =>
                    {
                        if (!alive) return;
                        if (w.Sweep || w.Pierce > 0 || w.Jumps > 0 || w.Splash > 0 || w.Push > 0) spread = true;
                        int arc = (int)OpenMath.ArcOf(t.Pos, t.Heading, shooter.Pos);
                        var threat = new Threat { ShooterId = shooter.Id, TargetId = t.Id, Weapon = w.Name, Damage = w.Damage };
                        for (int k = 0; k < Math.Max(1, w.Shots) && t.Alive; k++)
                        {
                            var r = b.Resolve(shooter.Pos, shooter, w.Damage, t, w.Source, false, w);
                            t.ShieldArcs[arc] -= r.Absorbed;
                            t.Hull -= r.Hull;
                            if (t.Reactive > 0 && w.Damage > 0 && !w.NoDamage) t.ReactiveUsed[arc] = true;
                            t.HitsTaken++;
                            if (t.Marked > 0) t.Marked--;
                            // what a hit leaves that the next gun meets: acid on the plating, and a critical's breach
                            int ward = t.Side == OpenSide.Player ? b.Perks.StatusWard : 0;
                            if (w.Type == OpenDamage.Acid && (r.Past || r.Armored > 0)) t.Corroded += Math.Max(0, w.Stacks - ward);
                            if (t.Alive && r.Hull >= OpenBattle.CritThreshold && !t.IsCraft && t.Armor[arc] > 0) t.Breached[arc] = true;
                            threat.Hull += r.Hull;
                            threat.Absorbed += r.Absorbed;
                        }
                        list.Add(threat);
                    });
                }
            }
            finally
            {
                for (int i = 0; i < n; i++)
                {
                    var s = ships[i];
                    s.Pos = pos[i]; s.Heading = heading[i]; s.Hull = hull[i]; s.HitsTaken = hits[i]; s.Evading = evading[i];
                    s.Marked = marked[i]; s.MovedThisTurn = moved[i]; s.Feral = feral[i];
                    Array.Copy(shields[i], s.ShieldArcs, 4); Array.Copy(reactive[i], s.ReactiveUsed, 4); Array.Copy(breached[i], s.Breached, 4); s.Corroded = corroded[i];
                }
            }
            approx |= spread;
            return list;
        }

        /// <summary>A Feral ship's shot: the nearest of the other side's ships any of its guns can hit (ties by id), and its best gun for that.</summary>
        static (OpenWeapon, OpenShip) FeralShot(OpenBattle b, OpenShip ship)
        {
            OpenShip prey = null;
            long near = long.MaxValue;
            foreach (var t in b.Ships.ToArray())
            {
                if (!t.Alive || t.Side == ship.Side) continue;
                long d = OpenMath.Dist(ship.Pos, t.Pos);
                if (d >= near || !ship.Weapons.Exists(w => !w.Missile && !w.Charged && w.Disabled == 0 && b.Check(ship, w, t) == Shot.Clear)) continue;
                near = d;
                prey = t;
            }
            return prey == null ? (null, null) : BestShot(b, ship, prey.Id);
        }

        /// <summary>What a commander's quarry adds to a shot's score. A shot scores 4 a hull point, so this is three hull points.</summary>
        public const int QuarryBias = 12;

        /// <summary>The gun shot that would take the most hull (only at <paramref name="only"/> if it is not -1).</summary>
        static (OpenWeapon, OpenShip) BestShot(OpenBattle b, OpenShip ship, int only, OpenWeapon onlyWeapon = null)
        {
            OpenWeapon bestWeapon = null;
            OpenShip bestTarget = null;
            int bestScore = -1;
            foreach (var w in ship.Weapons)
                foreach (var t in b.Ships.ToArray())
                {
                    if ((onlyWeapon != null && w != onlyWeapon) || w.Missile || w.Charged || w.Disabled > 0 || !t.Alive || t.Side == ship.Side || (only >= 0 && t.Id != only) || b.Check(ship, w, t) != Shot.Clear) continue;
                    // by the rules' own sum (band, focus fire, armor), and what the shot would leave behind: a fire where
                    // none burns as hard yet, or shields stripped from a ship that is not ionised yet
                    var r = b.Resolve(ship.Pos, ship, w.Damage, t, w.Source, false, w);
                    int score = r.Hull * 4 + w.Damage + (t.Flagship ? 1 : 0);
                    // a commander hunts the ship that hurt it most: worth three hull points of a better shot elsewhere
                    if (t.Id == ship.HuntsId) score += QuarryBias;
                    if (w.Type == OpenDamage.Plasma && r.Past && t.Burning < w.Stacks) score += 10 + w.Stacks * 4;
                    if (w.Type == OpenDamage.Ion && r.Absorbed > 0) score += r.Absorbed + (t.Ionised == 0 ? 10 : 0); // ion takes hold only where it strips a shield
                    // the newer families: heat that brings on a strain, a shot that goes on to a second ship, a shove, a tether
                    if (w.HeatDealt > 0 && !t.IsCraft) score += w.HeatDealt * 3 + (t.HeatCap > 0 && t.Heat + w.HeatDealt >= t.HeatCap + OpenBattle.StrainMargin ? 20 : 0);
                    if (w.Pierce > 0 && b.Behind(ship, ship.Pos, t, w.Pierce) != null) score += w.Damage * 2;
                    if (w.Jumps > 0) score += 3 * System.Math.Min(w.Jumps, b.Ships.FindAll(o => o.Alive && o != t && o.Side != ship.Side && OpenMath.Dist(o.Pos, t.Pos) - o.Radius - t.Radius <= w.JumpReach).Count);
                    if (w.Push > 0 && !t.IsCraft) score += 3;
                    if (w.Tether > 0 && !t.IsCraft && t.Tethered == 0) score += 6;
                    if (score <= bestScore) continue;
                    bestScore = score;
                    bestWeapon = w;
                    bestTarget = t;
                }
            return (bestWeapon, bestTarget);
        }

        public static OpenShip Nearest(OpenBattle b, OpenShip ship)
        {
            OpenShip best = null;
            int bestDist = int.MaxValue;
            foreach (var t in b.Ships.ToArray())
            {
                if (!t.Alive || t.Side == ship.Side || t.IsCraft) continue;
                int d = OpenMath.Dist(ship.Pos, t.Pos);
                if (d >= bestDist) continue;
                bestDist = d;
                best = t;
            }
            return best;
        }

        /// <summary>
        /// Move as the player's ships do: a straight line to the spot it declared (or the best one now, if something
        /// has since got in the way). Returns the facing it will come round to: the one that brings the most guns to
        /// bear from there, within its agility of the way it went.
        /// </summary>
        public static int Manoeuvre(OpenBattle b, OpenShip ship)
        {
            ship.StartHeading = ship.Heading;
            ship.StartSpeed = 0;
            ship.FromRest = true;
            var target = Nearest(b, ship);
            if (target == null) return ship.Heading;
            var to = ship.Pos;
            if (ship.IntentMoves && OpenMath.Dist(ship.Pos, ship.IntentPos) <= b.Ring(ship) && b.PathTo(ship, ship.Pos, ship.IntentPos) == Stop.None) to = ship.IntentPos;
            else if (ship.IntentMoves) to = Spot(b, ship);
            ship.IntentMoves = false;
            int from = to == ship.Pos ? ship.Heading : OpenMath.Bearing(ship.Pos, to);
            b.EnemyMove(ship, to);
            return BestFacing(b, ship, target, to, from, Ideal(ship)).Heading;
        }
    }

    /// <summary>
    /// A plain player for tests and the F9 key. It moves and turns each ship to bring the most of its guns to bear
    /// at a fighting range, clear of rocks, plays fleet orders, uses each ship's abilities, puts what is left on
    /// Guard and ends the turn.
    /// </summary>
    public static class OpenBot
    {
        public static void PlayTurn(OpenBattle b)
        {
            foreach (var s in b.Ships.ToArray())
                if (s.Alive && s.Side == OpenSide.Player && !s.IsCraft && b.Outcome == OpenOutcome.Ongoing) Steer(b, s);
            for (int guard = 0; guard < 10 && b.Outcome == OpenOutcome.Ongoing; guard++)
                if (!PlayOrder(b)) break;
            foreach (var s in b.Ships.ToArray()) // a launch adds craft to the list
                for (int guard = 0; guard < 10 && s.Alive && s.Side == OpenSide.Player && b.Outcome == OpenOutcome.Ongoing; guard++)
                    if (!UseOne(b, s)) break;
            // A Burn leaves more to move, and a turn ability more to turn: move and face again from where they are now.
            foreach (var s in b.Ships.ToArray())
                if (s.Alive && s.Side == OpenSide.Player && !s.IsCraft && b.Outcome == OpenOutcome.Ongoing) Steer(b, s);
            b.EndTurn();
        }

        /// <summary>
        /// The bot's move for one ship: a point within what it has left to move (or staying put) and a facing within
        /// its turn, to bring the most guns to bear now, at a fighting range, clear of rocks and in sight of the enemy.
        /// </summary>
        /// <summary>What a spot in a live charged lane costs the bot's helm (a gun that bears is worth 1000).</summary>
        public const int LanePenalty = 3000;

        public static void Steer(OpenBattle b, OpenShip s)
        {
            var near = OpenAi.Nearest(b, s);
            if (near == null) return;
            int reach = 0;
            foreach (var a in s.Abilities)
                if (a.Kind == OpenKind.Fire && !a.Weapon.Missile) reach = Math.Max(reach, a.Weapon.Range);
            int ideal = Math.Max(3500, reach * 6 / 10);
            // a Chorus ship keeps within its Cantor's synapse when that costs no gun (the Cantor, ship 0, has already moved)
            var cantor = s.SynapseReach > 0 ? null : b.Ships.Find(o => o.Alive && o.Side == s.Side && o.SynapseReach > 0);
            var bestPos = s.Pos;
            int bestFace = s.Heading;
            long best = long.MinValue;
            int limit = OpenBattle.FaceLimit(s);
            // where it could go: rings of 16 points out to what it has left, and where it is
            var spots = new List<Vec> { s.Pos };
            for (int ring = 1; ring <= 3 && s.MoveLeft > 0; ring++)
                for (int a = 0; a < 360; a += 22)
                    spots.Add(OpenMath.Step(s.Pos, a, s.MoveLeft * ring / 3));
            foreach (var at in spots)
            {
                bool stay = at == s.Pos;
                if (!stay && b.PathTo(s, s.Pos, at) != Stop.None) continue;
                if (!stay && b.MineOnPath(s, s.Pos, at)) continue; // it sees the ring as you do
                // a charged lane is worth three guns to be out of
                long laned = 0;
                foreach (var lane in b.Telegraphs)
                    if (OpenBattle.InLane(lane, at, s.Radius)) laned += LanePenalty;
                int from = stay ? s.StartHeading : OpenMath.Bearing(s.Pos, at);
                for (int off = -limit; off <= limit; off += OpenMath.HeadingStep)
                {
                    if (limit >= 180 && off == limit) break;
                    int h = OpenMath.Norm(from + off);
                    int guns = Guns(b, s, at, h);
                    long score = guns * 1000L - laned;
                    score -= Math.Abs(OpenMath.Dist(at, near.Pos) - ideal) / 10;
                    if (b.Clear(at, near.Pos)) score += 150;
                    if (cantor != null && OpenMath.Dist(cantor.Pos, at) <= cantor.SynapseReach) score += 400;
                    score -= Math.Abs(off) / OpenMath.HeadingStep;
                    if (score <= best) continue;
                    best = score;
                    bestPos = at;
                    bestFace = h;
                }
            }
            if (bestPos != s.Pos) b.MoveTo(s.Id, bestPos);
            b.Face(s.Id, bestFace);
        }

        /// <summary>One fleet order worth playing now, if any.</summary>
        static bool PlayOrder(OpenBattle b)
        {
            foreach (var c in b.Orders)
            {
                if (b.WhyNot(c) != null) continue;
                switch (c.Kind)
                {
                    case OpenKind.Mark:
                    {
                        // the enemy most of the fleet can hit this turn
                        OpenShip pick = null;
                        int most = 1;
                        foreach (var t in b.Ships.ToArray())
                        {
                            if (!t.Alive || t.Side != OpenSide.Enemy) continue;
                            int n = 0;
                            foreach (var s in b.Ships.ToArray())
                                if (s.Alive && s.Side == OpenSide.Player && CanHit(b, s, t)) n++;
                            if (n <= most) continue;
                            most = n;
                            pick = t;
                        }
                        if (pick != null) return b.Play(c.Id, OpenChoice.At(pick.Id)) == null;
                        break;
                    }
                    case OpenKind.HoldLine:
                    {
                        int close = 0;
                        foreach (var s in b.Ships.ToArray())
                        {
                            if (!s.Alive || s.Side != OpenSide.Player) continue;
                            var near = OpenAi.Nearest(b, s);
                            if (near != null && OpenMath.Dist(s.Pos, near.Pos) < 9000) close++;
                        }
                        if (close >= 3) return b.Play(c.Id, OpenChoice.None) == null;
                        break;
                    }
                    case OpenKind.Sortie:
                        if (b.CraftOut(OpenSide.Player) >= 2) return b.Play(c.Id, OpenChoice.None) == null;
                        break;
                    case OpenKind.Rally:
                    case OpenKind.Overcharge:
                        foreach (var s in b.Ships.ToArray())
                        {
                            if (!s.Alive || s.Side != OpenSide.Player) continue;
                            foreach (var t in b.Ships.ToArray())
                                if (t.Alive && t.Side == OpenSide.Enemy && CanHit(b, s, t))
                                    return b.Play(c.Id, OpenChoice.At(s.Id)) == null;
                        }
                        break;
                    case OpenKind.Burn:
                        foreach (var s in b.Ships.ToArray())
                        {
                            if (!s.Alive || s.Side != OpenSide.Player || s.Flagship) continue;
                            var near = OpenAi.Nearest(b, s);
                            if (near != null && OpenMath.Dist(s.Pos, near.Pos) > 14000 && !s.NoRoomAhead(b))
                                return b.Play(c.Id, OpenChoice.At(s.Id)) == null;
                        }
                        break;
                }
            }
            return false;
        }

        static bool CanHit(OpenBattle b, OpenShip s, OpenShip t)
        {
            foreach (var a in s.Abilities)
                if (a.Kind == OpenKind.Fire && !a.Weapon.Missile && a.Wait == 0 && b.CheckNow(s, a.Weapon, t) == Shot.Clear) return true;
            return false;
        }

        /// <summary>One ability worth using now: the hardest gun shot, a salvo along a clear line, shields or repairs when
        /// it matters, venting when hot, a burn when far off; whatever actions are left go on Guard.</summary>
        static bool UseOne(OpenBattle b, OpenShip s)
        {
            // the song, when it would hush two or more enemy ships at once
            foreach (var a in s.Abilities)
            {
                if (a.Kind != OpenKind.Hush || b.WhyNot(s, a) != null || s.Heat + a.Heat > s.HeatCap) continue;
                int hushed = b.Ships.Count(o => o.Alive && o.Side != s.Side && !o.IsCraft && o.Hushed == 0 && OpenMath.Dist(o.Pos, s.Pos) - o.Radius <= a.Reach);
                if (hushed >= 2) return b.Use(s.Id, a, OpenChoice.None) == null;
            }
            OpenCard bestA = null;
            OpenShip bestT = null;
            int bestDmg = 0;
            foreach (var a in s.Abilities)
            {
                if (a.Kind != OpenKind.Fire || b.WhyNot(s, a) != null || s.Heat + a.Heat > s.HeatCap) continue; // never past the heat cap
                var only = s.Feral && a.Target == OpenTarget.Enemy ? b.FeralTarget(s, a) : null; // a Feral gun takes the nearest
                foreach (var t in b.Ships.ToArray())
                {
                    if (!t.Alive || t.Side == s.Side || b.CheckNow(s, a.Weapon, t) != Shot.Clear) continue;
                    if (s.Feral && t != only) continue;
                    if (a.Weapon.Missile && !a.Weapon.Seeker && b.Sight(s.Pos, t.Pos) != null) continue; // a salvo only along a clear line
                    int dmg = a.Weapon.Damage * (a.Weapon.Missile ? 1 : 2) + (t.Hull <= a.Weapon.Damage ? 20 : 0);
                    if (!a.Weapon.Missile && !t.IsCraft)
                    {
                        // a critical that lands on the engines or a gun is worth a little more than one that only breaches
                        int arc = (int)OpenMath.ArcOf(t.Pos, t.Heading, s.Pos);
                        if (b.Resolve(s.Pos, s, a.Weapon.Damage, t, a.Weapon.Source, false, a.Weapon).Hull >= OpenBattle.CritThreshold
                            && b.CritOutcome(t, arc, out _) is "ENGINE HIT" or "GUN OUT") dmg += 5;
                    }
                    if (dmg <= bestDmg) continue;
                    bestDmg = dmg;
                    bestA = a;
                    bestT = t;
                }
            }
            // Expend crew for the big shot while there are plenty to spare.
            if (bestA != null) return b.Use(s.Id, bestA, OpenChoice.At(bestT.Id, bestA.ExpendCost > 0 && b.Ordinals >= bestA.ExpendCost * 3)) == null;

            var near = OpenAi.Nearest(b, s);
            int dist = near != null ? OpenMath.Dist(s.Pos, near.Pos) : int.MaxValue;
            foreach (var a in s.Abilities)
            {
                if (b.WhyNot(s, a) != null || s.Heat + a.Heat > s.HeatCap) continue;
                switch (a.Kind)
                {
                    case OpenKind.Vent when s.Heat >= s.HeatCap - 1:
                    case OpenKind.Shields when dist < 9000:
                        return b.Use(s.Id, a, OpenChoice.None) == null;
                    case OpenKind.Flak:
                        bool worth = false;
                        foreach (var m in b.Missiles)
                            if (m.Alive && m.Side != s.Side && OpenMath.Dist(m.Pos, s.Pos) <= a.Reach) worth = true;
                        foreach (var o in b.Ships.ToArray())
                            if (o.Alive && o.IsCraft && o.Side != s.Side && OpenMath.Dist(o.Pos, s.Pos) - o.Radius <= a.Reach) worth = true;
                        if (worth) return b.Use(s.Id, a, OpenChoice.None) == null;
                        break;
                    case OpenKind.Repair:
                        int hurt = 0;
                        foreach (var o in b.Ships.ToArray())
                            if (o.Alive && o.Side == s.Side && OpenMath.Dist(o.Pos, s.Pos) <= a.Reach) hurt += o.MaxHull - o.Hull;
                        if (hurt >= 6) return b.Use(s.Id, a, OpenChoice.None) == null;
                        break;
                    case OpenKind.Spores when near != null && near.Side != s.Side && b.Aim(a, s, OpenChoice.At(near.Id), out _) == null:
                        return b.Use(s.Id, a, OpenChoice.At(near.Id)) == null;
                    case OpenKind.Mine when dist < 14000:
                    case OpenKind.Burn when dist > 14000:
                    case OpenKind.Launch when dist < 22000:
                        return b.Use(s.Id, a, OpenChoice.None) == null;
                }
            }
            if (s.AP > 0 && dist < 12000)
                foreach (var a in s.Abilities)
                    if (a.Kind == OpenKind.Guard && b.WhyNot(s, a) == null) return b.Use(s.Id, a, OpenChoice.None) == null;
            return false;
        }

        static int Guns(OpenBattle b, OpenShip src, Vec at, int heading)
        {
            int n = 0;
            foreach (var c in src.Abilities)
            {
                if (c.Kind != OpenKind.Fire || c.Weapon.Missile) continue; // missiles fly from any heading
                foreach (var t in b.Ships.ToArray())
                    if (t.Alive && t.Side != src.Side && b.Check(at, heading, c.Weapon, t, -OpenBattle.Jam(src)) == Shot.Clear) { n++; break; }
            }
            return n;
        }
    }
}
