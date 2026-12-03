using System;
using System.Collections.Generic;
using System.Linq;

namespace Silence.Core.Open
{
    /// <summary>
    /// Enemy ships in the open battle. Each fires once from where it sits, then turns toward where it wants to
    /// be and sets its speed. No dice: the same position always gives the same move.
    /// </summary>
    public static class OpenAi
    {
        /// <summary>
        /// The gun shot that would take the most hull, if any gun bears (ties go to the flagship). Then, if its
        /// launchers have reloaded, a missile salvo at the nearest ship in range, the enemy flagship first.
        /// </summary>
        public static bool Fire(OpenBattle b, OpenShip ship)
        {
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
            if (ship.Reload > 0) ship.Reload--;
            if (ship.Reload > 0) return fired;
            foreach (var w in ship.Weapons)
            {
                if (!w.Missile) continue;
                OpenShip pick = null;
                int bestDist = int.MaxValue;
                foreach (var t in b.Ships)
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
            var (w, t) = BestShot(b, ship, -1);
            if (w != null)
            {
                ship.IntentTargetId = t.Id;
                ship.IntentText = $"{w.Name} {w.Damage}";
                return;
            }
            bool launch = ship.Launches > 0 && ship.LaunchWait == 0;
            bool missile = ship.Reload <= 1 && ship.Weapons.Exists(x => x.Missile);
            ship.IntentText = launch ? "LAUNCHING CRAFT" : missile ? "MISSILES READY" : "CLOSING";
        }

        static bool FireGuns(OpenBattle b, OpenShip ship)
        {
            var (w, t) = BestShot(b, ship, ship.IntentTargetId);
            if (w == null) (w, t) = BestShot(b, ship, -1);
            if (w == null) return false;
            b.Hit(ship, w, t);
            return true;
        }

        /// <summary>The gun shot that would take the most hull (only at <paramref name="only"/> if it is not -1).</summary>
        static (OpenWeapon, OpenShip) BestShot(OpenBattle b, OpenShip ship, int only)
        {
            OpenWeapon bestWeapon = null;
            OpenShip bestTarget = null;
            int bestScore = -1;
            foreach (var w in ship.Weapons)
                foreach (var t in b.Ships)
                {
                    if (w.Missile || !t.Alive || t.Side == ship.Side || (only >= 0 && t.Id != only) || b.Check(ship, w, t) != Shot.Clear) continue;
                    int arc = (int)OpenMath.ArcOf(t.Pos, t.Heading, ship.Pos);
                    int rest = Math.Max(0, w.Damage - t.ShieldArcs[arc]);
                    int hull = Math.Max(0, rest - t.Armor[arc]);
                    int score = hull * 4 + w.Damage + (t.Flagship ? 1 : 0);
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
            foreach (var t in b.Ships)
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
        /// Pick a heading and speed within the same helm limits the player has (one speed step, its agility, one
        /// point less at top speed) by where that leaves it after the drift: a clear shot is worth most, then a
        /// clear line to the target, then being at the range it likes. Sitting still without a shot costs, so a
        /// boxed-in ship works its way out.
        /// </summary>
        public static void Manoeuvre(OpenBattle b, OpenShip ship)
        {
            ship.StartHeading = ship.Heading;
            ship.StartSpeed = ship.Speed;
            ship.FromRest = ship.Speed == 0;
            var target = Nearest(b, ship);
            if (target == null) return;
            // stand off at well inside its guns' reach, not alongside
            int reach = 0;
            foreach (var w in ship.Weapons)
                if (!w.Missile) reach = Math.Max(reach, w.Range);
            int ideal = Math.Max(ship.Broadsider ? 4000 : 3000, reach * 6 / 10);
            int bestHeading = ship.Heading, bestSpeed = 0, bestScore = int.MinValue;
            for (int speed = Math.Max(0, ship.Speed - OpenBattle.SpeedStep); speed <= Math.Min(ship.MaxSpeed, ship.Speed + OpenBattle.SpeedStep); speed++)
            {
                int limit = b.HelmTurn(ship, speed);
                for (int off = -limit; off <= limit; off += OpenMath.HeadingStep)
                {
                    int h = OpenMath.Norm(ship.Heading + off);
                    var end = b.Course(ship, h, speed, out var stop);
                    if (stop != Stop.None) continue; // never plan a collision
                    int score = -Math.Abs(OpenMath.Dist(end, target.Pos) - ideal) / 10;
                    int shot = 0;
                    foreach (var w in ship.Weapons)
                        foreach (var t in b.Ships)
                            if (!w.Missile && t.Alive && t.Side != ship.Side && b.Check(end, h, w, t) == Shot.Clear) shot = Math.Max(shot, 600 + w.Damage * 10);
                    if (shot > 0) score += shot;
                    else
                    {
                        if (b.Sight(end, target.Pos) == null) score += 200;
                        // Nothing to shoot: open space ahead is worth something, so a boxed-in ship turns its way out; stopping costs.
                        score += OpenMath.Dist(end, b.Trace(ship, h, 3 * OpenMath.Span, out _)) / 10;
                        if (speed == 0) score -= 250;
                    }
                    score -= Math.Abs(off) / OpenMath.HeadingStep; // the smaller turn on a tie
                    if (score <= bestScore) continue;
                    bestScore = score;
                    bestHeading = h;
                    bestSpeed = speed;
                }
            }
            b.SetHeading(ship, bestHeading);
            b.SetSpeed(ship, bestSpeed);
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
            foreach (var s in b.Ships)
                if (s.Alive && s.Side == OpenSide.Player && !s.IsCraft && b.Outcome == OpenOutcome.Ongoing) Steer(b, s);
            for (int guard = 0; guard < 10 && b.Outcome == OpenOutcome.Ongoing; guard++)
                if (!PlayOrder(b)) break;
            foreach (var s in b.Ships.ToArray()) // a launch adds craft to the list
                for (int guard = 0; guard < 10 && s.Alive && s.Side == OpenSide.Player && b.Outcome == OpenOutcome.Ongoing; guard++)
                    if (!UseOne(b, s)) break;
            // A Burn leaves more to move, and a turn ability more to turn: move and face again from where they are now.
            foreach (var s in b.Ships)
                if (s.Alive && s.Side == OpenSide.Player && !s.IsCraft && b.Outcome == OpenOutcome.Ongoing) Steer(b, s);
            b.EndTurn();
        }

        /// <summary>
        /// The bot's move for one ship: a point within what it has left to move (or staying put) and a facing within
        /// its turn, to bring the most guns to bear now, at a fighting range, clear of rocks and in sight of the enemy.
        /// </summary>
        public static void Steer(OpenBattle b, OpenShip s)
        {
            var near = OpenAi.Nearest(b, s);
            if (near == null) return;
            int reach = 0;
            foreach (var a in s.Abilities)
                if (a.Kind == OpenKind.Fire && !a.Weapon.Missile) reach = Math.Max(reach, a.Weapon.Range);
            int ideal = Math.Max(3500, reach * 6 / 10);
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
                int from = stay ? s.StartHeading : OpenMath.Bearing(s.Pos, at);
                for (int off = -limit; off <= limit; off += OpenMath.HeadingStep)
                {
                    if (limit >= 180 && off == limit) break;
                    int h = OpenMath.Norm(from + off);
                    int guns = Guns(b, s, at, h);
                    long score = guns * 1000L;
                    score -= Math.Abs(OpenMath.Dist(at, near.Pos) - ideal) / 10;
                    if (b.Sight(at, near.Pos) == null) score += 150;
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
            foreach (var c in b.Hand)
            {
                if (b.WhyNot(c) != null) continue;
                switch (c.Kind)
                {
                    case OpenKind.Mark:
                    {
                        // the enemy most of the fleet can hit this turn
                        OpenShip pick = null;
                        int most = 1;
                        foreach (var t in b.Ships)
                        {
                            if (!t.Alive || t.Side != OpenSide.Enemy) continue;
                            int n = 0;
                            foreach (var s in b.Ships)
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
                        foreach (var s in b.Ships)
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
                        foreach (var s in b.Ships)
                        {
                            if (!s.Alive || s.Side != OpenSide.Player) continue;
                            foreach (var t in b.Ships)
                                if (t.Alive && t.Side == OpenSide.Enemy && CanHit(b, s, t))
                                    return b.Play(c.Id, OpenChoice.At(s.Id)) == null;
                        }
                        break;
                    case OpenKind.Burn:
                        foreach (var s in b.Ships)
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
            OpenCard bestA = null;
            OpenShip bestT = null;
            int bestDmg = 0;
            foreach (var a in s.Abilities)
            {
                if (a.Kind != OpenKind.Fire || b.WhyNot(s, a) != null || s.Heat + a.Heat > s.HeatCap) continue; // never past the heat cap
                foreach (var t in b.Ships)
                {
                    if (!t.Alive || t.Side == s.Side || b.CheckNow(s, a.Weapon, t) != Shot.Clear) continue;
                    if (a.Weapon.Missile && b.Sight(s.Pos, t.Pos) != null) continue; // a salvo only along a clear line
                    int dmg = a.Weapon.Damage * (a.Weapon.Missile ? 1 : 2) + (t.Hull <= a.Weapon.Damage ? 20 : 0);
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
                    case OpenKind.Repair:
                        int hurt = 0;
                        foreach (var o in b.Ships)
                            if (o.Alive && o.Side == s.Side && OpenMath.Dist(o.Pos, s.Pos) <= a.Reach) hurt += o.MaxHull - o.Hull;
                        if (hurt >= 6) return b.Use(s.Id, a, OpenChoice.None) == null;
                        break;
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
                foreach (var t in b.Ships)
                    if (t.Alive && t.Side != src.Side && b.Check(at, heading, c.Weapon, t) == Shot.Clear) { n++; break; }
            }
            return n;
        }
    }
}
