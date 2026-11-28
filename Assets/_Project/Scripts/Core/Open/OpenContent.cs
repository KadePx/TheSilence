using Silence.Core.Battle;
using Silence.Core.Random;

namespace Silence.Core.Open
{
    /// <summary>
    /// The one encounter of the gridless prototype, fleet against fleet in a breaker's yard: the Concord's Long
    /// Promise with two frigates and three outriders, against an Ascendancy battleship, two cruisers and four escorts.
    /// Speeds are in spans a turn; the helm changes them by up to two a turn.
    /// </summary>
    public static class OpenContent
    {
        public static OpenShip Flagship() => new OpenShip
        {
            Name = "Long Promise", Art = "con_longpromise", Side = OpenSide.Player, Flagship = true,
            MaxSpeed = 6, Radius = 1300, Hull = 30, MaxHull = 30, Shields = 4, MaxShields = 4,
            Armor = new[] { 2, 2, 1, 2 }, HeatCap = 5, Vent = 1, Agility = 90,
        };

        public static OpenShip Frigate(string name) => new OpenShip
        {
            Name = name, Art = "con_frigate", Side = OpenSide.Player,
            MaxSpeed = 5, Radius = 1100, Hull = 20, MaxHull = 20, Shields = 3, MaxShields = 3,
            Armor = new[] { 2, 1, 1, 1 }, HeatCap = 4, Vent = 1, Agility = 90,
        };

        public static OpenShip Outrider(string name = "Outrider") => new OpenShip
        {
            Name = name, Art = "con_skiff", Side = OpenSide.Player,
            MaxSpeed = 8, Radius = 800, Hull = 14, MaxHull = 14, Shields = 3, MaxShields = 3,
            Armor = new[] { 1, 1, 0, 1 }, HeatCap = 3, Vent = 1, Agility = 135,
        };

        public static OpenShip Cruiser() => new OpenShip
        {
            Name = "Verdict cruiser", Art = "asc_cruiser", Side = OpenSide.Enemy,
            MaxSpeed = 4, Radius = 1100, Hull = 22, MaxHull = 22, Shields = 4, MaxShields = 4,
            Armor = new[] { 3, 2, 0, 2 }, Agility = 90, Broadsider = true,
            Weapons =
            {
                new OpenWeapon { Name = "Broadside", Sides = true, Range = 5000, Damage = 4 },
                new OpenWeapon { Name = "Prow lance", Fore = true, Range = 7000, Damage = 6 },
                new OpenWeapon { Name = "Missile rack", Missile = true, Range = 26000, Damage = 3, Reload = 3, Speed = 10000 },
            },
        };

        public static OpenShip Battleship() => new OpenShip
        {
            Name = "Ninth Sentence", Art = "asc_battleship", Side = OpenSide.Enemy, Flagship = true,
            MaxSpeed = 3, Radius = 1500, Hull = 34, MaxHull = 34, Shields = 5, MaxShields = 5,
            Armor = new[] { 4, 3, 1, 3 }, Agility = 90, Broadsider = true,
            Weapons =
            {
                new OpenWeapon { Name = "Broadside", Sides = true, Range = 6000, Damage = 5 },
                new OpenWeapon { Name = "Great lance", Fore = true, Range = 9000, Damage = 7 },
                new OpenWeapon { Name = "Missile batteries", Missile = true, Range = 30000, Damage = 4, Reload = 2, Speed = 10000 },
            },
        };

        public static OpenShip Escort(string name) => new OpenShip
        {
            Name = name, Art = "asc_escort", Side = OpenSide.Enemy,
            MaxSpeed = 6, Radius = 650, Hull = 9, MaxHull = 9, Shields = 2, MaxShields = 2,
            Armor = new[] { 1, 1, 0, 1 }, Agility = 135,
            Weapons = { new OpenWeapon { Name = "Fore guns", Fore = true, Range = 4000, Damage = 3 } },
        };

        public static OpenCard Burn() => new OpenCard
        {
            Art = "burn", Name = "Burn", Kind = OpenKind.Burn, Type = CardType.Maneuver, Cost = 0, Heat = 1, Amount = 2,
            Text = "Speed +1 past the helm's limit, and move 2 spans straight ahead now. +1 Heat.",
        };

        public static OpenCard Retro() => new OpenCard
        {
            Art = "screening_maneuver", Name = "Retro Burn", Kind = OpenKind.Brake, Type = CardType.Maneuver, Cost = 0, Amount = 2,
            Text = "Speed -2 past the helm's limit.",
        };

        public static OpenCard HardAbout() => new OpenCard
        {
            Art = "hard_about", Name = "Hard About", Kind = OpenKind.Turn, Type = CardType.Maneuver, Cost = 1, Amount = 90,
            Text = "The helm can turn this ship 90 deg further this turn.",
        };

        public static OpenCard ComeAbout() => new OpenCard
        {
            Art = "come_about", Name = "Come About", Kind = OpenKind.Turn, Type = CardType.Maneuver, Cost = 0, Amount = 45,
            Text = "The helm can turn this ship 45 deg further this turn.",
        };

        public static OpenCard DeckGuns() => new OpenCard
        {
            Art = "deck_guns", Name = "Deck Guns", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 1,
            Weapon = new OpenWeapon { Name = "Deck Guns", Sides = true, Range = 5000, Damage = 6 },
            Text = "6 dmg, port or starboard arc, range 5, +1 Heat.",
        };

        public static OpenCard MassDriver() => new OpenCard
        {
            Art = "mass_driver", Name = "Mass Driver", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 2, Heat = 2,
            Weapon = new OpenWeapon { Name = "Mass Driver", Fore = true, Range = 7000, Damage = 8 },
            Text = "8 dmg, fore arc, range 7, +2 Heat.",
        };

        public static OpenCard OutriderGuns() => new OpenCard
        {
            Art = "outrider_guns", Name = "Outrider Guns", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 1,
            Weapon = new OpenWeapon { Name = "Outrider Guns", Fore = true, Sides = true, Range = 4000, Damage = 4 },
            Text = "4 dmg, fore or side arcs, range 4, +1 Heat.",
        };

        public static OpenCard MissileSalvo() => new OpenCard
        {
            Art = "ripple_salvo", Name = "Missile Salvo", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 1,
            Weapon = new OpenWeapon { Name = "Missile Salvo", Missile = true, Range = 30000, Damage = 5, Speed = 10000 },
            Text = "5 dmg, any arc, range 30. Flies 10 a turn; wrecks stop it. +1 Heat.",
        };

        public static OpenCard RingShield() => new OpenCard
        {
            Art = "ring_shield", Name = "Ring Shield", Kind = OpenKind.Shields, Type = CardType.Defense, Cost = 1, Amount = 3,
            Text = "+3 shields until your next turn.",
        };

        public static OpenCard VentPlasma() => new OpenCard
        {
            Art = "vent_plasma", Name = "Vent Plasma", Kind = OpenKind.Vent, Type = CardType.Reactor, Cost = 0, Amount = 3,
            Text = "Remove 3 Heat.",
        };

        /// <summary>The prototype fight, not yet started. The debris is scattered from the seed.</summary>
        public static OpenBattle BreakersYard(ulong seed)
        {
            var b = new OpenBattle(seed);
            var flag = b.Add(Flagship(), -15000, 1000, 0, 2);
            var f1 = b.Add(Frigate("Common Cause"), -16000, -4000, 0, 2);
            var f2 = b.Add(Frigate("Mender's Oath"), -16500, 6000, 0, 2);
            var o1 = b.Add(Outrider(), -12500, -8500, 0, 3);
            var o2 = b.Add(Outrider("Quiet Ledger"), -12500, 9500, 0, 3);
            var o3 = b.Add(Outrider("Open Hand"), -18500, -1800, 0, 3);
            b.Add(Battleship(), 15000, -500, 180, 2);
            b.Add(Cruiser(), 16500, -6000, 180, 2);
            b.Add(Cruiser(), 16000, 5500, 180, 2);
            b.Add(Escort("Blade escort"), 12500, -10500, 180, 3);
            b.Add(Escort("Blade escort"), 12500, 10500, 180, 3);
            b.Add(Escort("Blade escort"), 19000, 0, 180, 3);
            Scatter(b, seed, 5, 14);

            foreach (var c in new[] { Burn(), HardAbout(), DeckGuns(), DeckGuns(), MassDriver(), MassDriver(), MissileSalvo(), RingShield(), VentPlasma() })
                b.AddCard(c, flag);
            foreach (var f in new[] { f1, f2 })
                foreach (var c in new[] { DeckGuns(), MissileSalvo(), RingShield() })
                    b.AddCard(c, f);
            foreach (var o in new[] { o1, o2, o3 })
                foreach (var c in new[] { OutriderGuns(), OutriderGuns(), ComeAbout() })
                    b.AddCard(c, o);
            return b;
        }

        /// <summary>
        /// Wrecks and rock across the field, from the seed on a stream of its own (so the deck shuffle is not
        /// disturbed). Each keeps clear of the ships' starting places and leaves a lane between itself and the next.
        /// </summary>
        public static void Scatter(OpenBattle b, ulong seed, int wrecks = 4, int rocks = 10)
        {
            var rng = new Pcg32(seed, 77);
            for (int i = 0; i < wrecks + rocks; i++)
            {
                bool wreck = i < wrecks;
                string art = wreck ? "iso_wreck" : i % 2 == 0 ? "iso_rock_a" : "iso_rock_b";
                int radius = wreck ? 1100 : art == "iso_rock_a" ? 800 : 850;
                for (int attempt = 0; attempt < 200; attempt++)
                {
                    var p = new Vec(rng.Range(-b.HalfWidth + Lane + radius, b.HalfWidth - Lane - radius), rng.Range(-b.HalfHeight + Lane + radius, b.HalfHeight - Lane - radius));
                    if (!Clear(b, p, radius)) continue;
                    b.Rocks.Add(new OpenRock { Name = wreck ? "Wreck" : "Rocks", Art = art, Pos = p, Radius = radius });
                    break;
                }
            }
        }

        /// <summary>
        /// Room kept clear around the starts, and the narrowest gap left between two obstacles (or an obstacle and
        /// the edge): wider than the biggest base, with room to turn, so no ship can be caught in a pocket.
        /// </summary>
        public const int StartClearance = 2500, Lane = 4200;

        static bool Clear(OpenBattle b, Vec p, int radius)
        {
            foreach (var s in b.Ships)
            {
                if (OpenMath.Dist(p, s.Pos) < s.Radius + radius + StartClearance) return false;
                // nor across the course each ship starts on, so no fight opens heading into a wreck
                if (OpenMath.SegmentHits(s.Pos, OpenMath.Step(s.Pos, s.Heading, (s.Speed + 2) * OpenMath.Span), p, s.Radius + radius + 300)) return false;
            }
            foreach (var r in b.Rocks)
                if (OpenMath.Dist(p, r.Pos) < r.Radius + radius + Lane) return false;
            return true;
        }
    }
}
