using Silence.Core.Battle;
using Silence.Core.Random;

namespace Silence.Core.Open
{
    /// <summary>
    /// The one encounter of the gridless prototype, fleet against fleet in a breaker's yard: the Concord's Long
    /// Promise with two frigates and an outrider, against an Ascendancy battleship, a cruiser and three escorts.
    /// Each ship of yours has abilities from its modules and hull, paid with its action points; the fleet's
    /// orders are always ready, paid with command.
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
            MaxSpeed = 4, Radius = 1100, Hull = 30, MaxHull = 30, Shields = 4, MaxShields = 4,
            Armor = new[] { 3, 2, 0, 2 }, Agility = 90, Broadsider = true,
            Weapons =
            {
                new OpenWeapon { Name = "Broadside", Sides = true, Range = 14000, Damage = 6 },
                new OpenWeapon { Name = "Prow lance", Fore = true, Range = 21000, Damage = 8, Type = OpenDamage.Lance },
                new OpenWeapon { Name = "Missile rack", Missile = true, Range = 34000, Damage = 3, Reload = 3, Speed = 10000 },
            },
        };

        public static OpenShip Battleship() => new OpenShip
        {
            Name = "Ninth Sentence", Art = "asc_battleship", Side = OpenSide.Enemy, Flagship = true,
            MaxSpeed = 3, Radius = 1500, Hull = 46, MaxHull = 46, Shields = 5, MaxShields = 5,
            Armor = new[] { 4, 3, 1, 3 }, Agility = 90, Broadsider = true,
            Weapons =
            {
                new OpenWeapon { Name = "Broadside", Sides = true, Range = 16000, Damage = 7 },
                new OpenWeapon { Name = "Great lance", Fore = true, Range = 26000, Damage = 10, Type = OpenDamage.Lance },
                new OpenWeapon { Name = "Missile batteries", Missile = true, Range = 38000, Damage = 4, Reload = 2, Speed = 10000 },
            },
        };

        public static OpenShip Escort(string name) => new OpenShip
        {
            Name = name, Art = "asc_escort", Side = OpenSide.Enemy,
            MaxSpeed = 6, Radius = 650, Hull = 12, MaxHull = 12, Shields = 2, MaxShields = 2,
            Armor = new[] { 1, 1, 0, 1 }, Agility = 135,
            Weapons = { new OpenWeapon { Name = "Fore guns", Fore = true, Range = 12000, Damage = 4 } },
        };

        // ---------------------------------------------------------------- abilities (cost = action points)

        public static OpenCard Burn() => new OpenCard
        {
            Art = "burn", Name = "Burn", Kind = OpenKind.Burn, Type = CardType.Maneuver, Cost = 1, Heat = 1, Amount = 2,
            Text = "Move 2 spans further this turn. +1 Heat.",
        };

        public static OpenCard Retro() => new OpenCard
        {
            Art = "screening_maneuver", Name = "Retro Burn", Kind = OpenKind.Brake, Type = CardType.Maneuver, Cost = 1, Amount = 2,
            Text = "Slow by 2 more this turn.",
        };

        public static OpenCard HardAbout() => new OpenCard
        {
            Art = "hard_about", Name = "Hard About", Kind = OpenKind.Turn, Type = CardType.Maneuver, Cost = 1, Amount = 90,
            Text = "Turn up to 90 deg further this turn. Once a turn.",
        };

        public static OpenCard ComeAbout() => new OpenCard
        {
            Art = "come_about", Name = "Come About", Kind = OpenKind.Turn, Type = CardType.Maneuver, Cost = 1, Amount = 45,
            Text = "Turn up to 45 deg further this turn. Once a turn.",
        };

        public static OpenCard Brace() => new OpenCard
        {
            Art = "brace", Name = "Brace", Kind = OpenKind.Brace, Type = CardType.Defense, Cost = 1, Amount = 2,
            Text = "+2 armor on every side until your next turn.",
        };

        public static OpenCard Guard() => new OpenCard
        {
            Art = "flak_lattice", Name = "Guard", Kind = OpenKind.Guard, Type = CardType.Defense, Cost = 1,
            Text = "Spend all actions left. Until your next turn, once: your heaviest unfired gun fires at the first enemy that moves into its arc, or the ship shoots down a salvo aimed at it.",
        };

        public static OpenCard DeckGuns() => new OpenCard
        {
            Art = "deck_guns", Name = "Deck Guns", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 1, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Deck Guns", Sides = true, Range = 14000, Damage = 6 },
            Text = "6 dmg, port or starboard arc, range 14, +1 Heat.",
        };

        public static OpenCard MassDriver() => new OpenCard
        {
            Art = "mass_driver", Name = "Mass Driver", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 2, Heat = 2, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Mass Driver", Fore = true, Range = 21000, Damage = 8, Source = "lance" },
            Text = "8 dmg, fore arc, range 21, +2 Heat.",
        };

        public static OpenCard PlasmaProjector() => new OpenCard
        {
            Art = "plasma_projector", Name = "Plasma Projector", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 2, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Plasma Projector", Fore = true, Sides = true, Range = 10000, Damage = 3, Type = OpenDamage.Plasma, Stacks = 2 },
            Text = "3 dmg, fore or side arcs, range 10. If any damage gets past its shields, the target is Burning 2. +2 Heat.",
        };

        public static OpenCard IonCannon() => new OpenCard
        {
            Art = "ion_cannon", Name = "Ion Cannon", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 1, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Ion Cannon", Fore = true, Sides = true, Range = 16000, Damage = 3, Type = OpenDamage.Ion, Stacks = 2 },
            Text = "No hull damage. Strips up to 6 shields from the side it hits; if it strips any, the target is Ionised 2. Fore or side arcs, range 16. +1 Heat.",
        };

        public static OpenCard IonLance() => new OpenCard
        {
            Art = "ion_lance", Name = "Ion Lance", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 2, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Ion Lance", Fore = true, Range = 21000, Damage = 3, Type = OpenDamage.Ion, Stacks = 2 },
            Text = "No hull damage. Strips up to 6 shields from the side it hits; if it strips any, the target is Ionised 2. Fore arc, range 21. +2 Heat.",
        };

        public static OpenCard PlasmaBattery() => new OpenCard
        {
            Art = "plasma_battery", Name = "Plasma Battery", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 2, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Plasma Battery", Sides = true, Range = 12000, Damage = 3, Type = OpenDamage.Plasma, Stacks = 2 },
            Text = "3 dmg, side arcs, range 12. If any damage gets past its shields, the target is Burning 2. +2 Heat.",
        };

        public static OpenCard StormCoil() => new OpenCard
        {
            Art = "storm_coil", Name = "Storm Coil", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 1, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Storm Coil", Fore = true, Sides = true, Aft = true, Range = 12000, Damage = 2, Type = OpenDamage.Ion, Stacks = 1 },
            Text = "No hull damage. Strips up to 4 shields from the side it hits; if it strips any, the target is Ionised 1. Any arc, range 12. +1 Heat.",
        };

        public static OpenCard FireSalvo() => new OpenCard
        {
            Art = "fire_salvo", Name = "Fire Salvo", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 1, Cooldown = 1, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Fire Salvo", Missile = true, Range = 38000, Damage = 3, Speed = 10000, Source = "other", Type = OpenDamage.Plasma, Stacks = 2 },
            Text = "3 dmg, any arc, range 38. If any damage gets past its shields, the target is Burning 2. Flies 10 spans a turn; wrecks stop it. +1 Heat. Rests a turn.",
        };

        public static OpenCard OutriderGuns() => new OpenCard
        {
            Art = "outrider_guns", Name = "Outrider Guns", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 1, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Outrider Guns", Fore = true, Sides = true, Range = 12000, Damage = 4 },
            Text = "4 dmg, fore or side arcs, range 12, +1 Heat.",
        };

        public static OpenCard MissileSalvo() => new OpenCard
        {
            Art = "ripple_salvo", Name = "Missile Salvo", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 1, Cooldown = 1, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Missile Salvo", Missile = true, Range = 38000, Damage = 5, Speed = 10000, Source = "other" },
            Text = "5 dmg, any arc, range 38. Flies 10 spans a turn; wrecks stop it. +1 Heat. Rests a turn.",
        };

        public static OpenCard SeekerSalvo() => new OpenCard
        {
            Art = "seeker_salvo", Name = "Seeker Salvo", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 1, Cooldown = 1, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Seeker Salvo", Missile = true, Seeker = true, Range = 38000, Damage = 3, Speed = 12000, Source = "other" },
            Text = "3 dmg, any arc, range 38. Seeker: flies 12 spans a turn, steers round wrecks, and takes the nearest enemy if its target is gone. +1 Heat. Rests a turn.",
        };

        public static OpenCard ClusterTorpedo() => new OpenCard
        {
            Art = "cluster_torpedo", Name = "Cluster Torpedo", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 2, Heat = 2, Cooldown = 2, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Cluster Torpedo", Missile = true, Range = 30000, Damage = 4, Speed = 8000, Blast = 3000, BlastDamage = 2, Source = "other" },
            Text = "4 dmg, any arc, range 30. Bursts: 2 dmg to every other ship within 3 spans of the target, yours too. Flies 8 spans a turn; wrecks stop it. +2 Heat. Rests 2 turns.",
        };

        public static OpenCard LayMines() => new OpenCard
        {
            Art = "lay_mines", Name = "Lay Mines", Kind = OpenKind.Mine, Type = CardType.Weapon, Cost = 1, Heat = 1, Cooldown = 2,
            Weapon = new OpenWeapon { Name = "Mine", Mine = true, Damage = 5, Trigger = 2000, Blast = 3000, Source = "other" },
            Text = "Lay a mine astern. It goes off when an enemy ship moves within 2 spans: 5 dmg to every ship within 3 spans, yours too. +1 Heat. Rests 2 turns.",
        };

        public static OpenCard AcidSpit() => new OpenCard
        {
            Art = "acid_spit", Name = "Acid Spit", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 1, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Acid Spit", Fore = true, Sides = true, Range = 12000, Damage = 4, Type = OpenDamage.Acid, Stacks = 1, Source = "other" },
            Text = "4 dmg, fore or side arcs, range 12. If any damage gets past its shields, the target is Corroded 1. +1 Heat.",
        };

        public static OpenCard AcidMaw() => new OpenCard
        {
            Art = "acid_maw", Name = "Acid Maw", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 2, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Acid Maw", Fore = true, Range = 7000, Damage = 6, Type = OpenDamage.Acid, Stacks = 2, Source = "other" },
            Text = "6 dmg, fore arc, range 7. If any damage gets past its shields, the target is Corroded 2. +2 Heat.",
        };

        public static OpenCard BileLance() => new OpenCard
        {
            Art = "bile_lance", Name = "Bile Lance", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 2, Heat = 3, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Bile Lance", Fore = true, Range = 20000, Damage = 7, Type = OpenDamage.Acid, Stacks = 1, Source = "lance" },
            Text = "7 dmg, fore arc, range 20. If any damage gets past its shields, the target is Corroded 1. +3 Heat.",
        };

        public static OpenCard SongPulse() => new OpenCard
        {
            Art = "song_pulse", Name = "Song Pulse", Kind = OpenKind.Hush, Type = CardType.Weapon, Cost = 1, Heat = 1, Amount = 1, Reach = 8000, Cooldown = 2,
            Text = "Every enemy ship within 8 spans is Hushed: it holds still through its next turn. +1 Heat. Rests 2 turns.",
        };

        public static OpenCard HarpoonTendril() => new OpenCard
        {
            Art = "harpoon_tendril", Name = "Harpoon Tendril", Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = 1, Heat = 1, Target = OpenTarget.Enemy,
            Weapon = new OpenWeapon { Name = "Harpoon Tendril", Fore = true, Sides = true, Range = 8000, Damage = 3, Snare = true, Source = "other" },
            Text = "3 dmg, fore or side arcs, range 8. The target is Snared: on its next turn it moves at most half its ring. +1 Heat.",
        };

        public static OpenCard SporePod() => new OpenCard
        {
            Art = "spore_pod", Name = "Spore Pod", Kind = OpenKind.Spores, Type = CardType.Weapon, Cost = 1, Heat = 1, Target = OpenTarget.Enemy, Amount = 2, Reach = 12000, Cooldown = 2,
            Text = "A spore cloud 6 spans across on an enemy within 12 spans, for 2 turns: no gun fires into, out of or through it, and every ship in it, yours too, is Corroded 1 as your turn begins. +1 Heat. Rests 2 turns.",
        };

        public static OpenCard RingShield() => new OpenCard
        {
            Art = "ring_shield", Name = "Ring Shield", Kind = OpenKind.Shields, Type = CardType.Defense, Cost = 1, Amount = 3, Cooldown = 1,
            Text = "+3 shields on every side until your next turn. Rests a turn.",
        };

        public static OpenCard VentPlasma() => new OpenCard
        {
            Art = "vent_plasma", Name = "Vent Plasma", Kind = OpenKind.Vent, Type = CardType.Reactor, Cost = 1, Amount = 3,
            Text = "Remove 3 Heat and put out any fire on this ship.",
        };

        public static OpenCard PatchCrews() => new OpenCard
        {
            Art = "patch_crews", Name = "Patch Crews", Kind = OpenKind.Repair, Type = CardType.Defense, Cost = 2, Amount = 4, Reach = 8000, Cooldown = 2,
            Text = "Mend 4 hull on this ship and every ship of yours within 8 spans, put out their fires and close their breaches. Rests 2 turns.",
        };

        // ---------------------------------------------------------------- fleet orders (cost = command)

        /// <summary>How an order's text says it rests after use.</summary>
        public static string Rests(int turns) => turns <= 0 ? "" : turns == 1 ? " Rests a turn." : $" Rests {turns} turns.";

        public static OpenCard ConcentrateFire() => new OpenCard
        {
            Art = "spotter_data", Name = "Concentrate Fire", Kind = OpenKind.Mark, Type = CardType.Order, Cost = 1, Amount = 4, Target = OpenTarget.Enemy, Cooldown = 1,
            Text = "An enemy is Marked 4: each of the next 4 hits on it does 1 more. Your craft fly at it this turn." + Rests(1),
        };

        public static OpenCard Flak() => new OpenCard
        {
            Art = "flak_lattice", Name = "Flak Lattice", Kind = OpenKind.Flak, Type = CardType.Defense, Cost = 1, Heat = 1, Amount = 3, Reach = 6000, Cooldown = 1,
            Text = "3 dmg to every enemy craft within 6 spans; every enemy salvo and mine there is destroyed. +1 Heat. Rests a turn.",
        };

        public static OpenCard HoldTheLine() => new OpenCard
        {
            Art = "hold_the_line", Name = "Hold the Line", Kind = OpenKind.HoldLine, Type = CardType.Order, Cost = 2, Amount = 2, Cooldown = 2,
            Text = "Every ship of yours: +2 armor on every side until your next turn." + Rests(2),
        };

        public static OpenCard Rally() => new OpenCard
        {
            Art = "council_vote", Name = "Rally", Kind = OpenKind.Rally, Type = CardType.Order, Cost = 1, Amount = 1, Target = OpenTarget.Ally, Cooldown = 1,
            Text = "One ship of yours: +1 action this turn." + Rests(1),
        };

        public static OpenCard Overcharge() => new OpenCard
        {
            Art = "overcharge_lances", Name = "Overcharge", Kind = OpenKind.Overcharge, Type = CardType.Order, Cost = 1, Amount = 3, Target = OpenTarget.Ally, Cooldown = 1,
            Text = "One ship of yours: the next weapon it fires does +3, this fight." + Rests(1),
        };

        public static OpenCard EmergencyBurn() => new OpenCard
        {
            Art = "burn", Name = "Emergency Burn", Kind = OpenKind.Burn, Type = CardType.Order, Cost = 0, Amount = 2, Target = OpenTarget.Ally, Cooldown = 1,
            Text = "One ship of yours moves 2 spans further this turn." + Rests(1),
        };

        /// <summary>
        /// The prototype fight, not yet started: four ships of yours, each with one job, against a battleship, a cruiser
        /// and three escorts. The debris is scattered from the seed.
        /// </summary>
        public static OpenBattle BreakersYard(ulong seed)
        {
            var b = new OpenBattle(seed);
            var flag = b.Add(Flagship(), -18000, 0, 0, 2);                       // the line: heavy gun and shields
            var gunboat = b.Add(Frigate("Common Cause"), -19500, -9000, 0, 2);   // long reach: missiles
            var mender = b.Add(Frigate("Mender's Oath"), -19500, 9000, 0, 2);    // support: repairs and venting
            var outrider = b.Add(Outrider("Open Hand"), -15000, -15500, 0, 3);   // the flank: fast guns
            b.Add(Battleship(), 18000, -500, 180, 2);
            b.Add(Cruiser(), 19500, 8500, 180, 2);
            b.Add(Escort("Blade escort"), 15000, -13500, 180, 3);
            b.Add(Escort("Blade escort"), 15500, 15000, 180, 3);
            b.Add(Escort("Blade escort"), 23000, -8500, 180, 3);
            Scatter(b, seed, 6, 20);

            // loadouts: what each ship's modules give it, then what every hull can do
            flag.MaxAP = 3;
            foreach (var a in new[] { MassDriver(), RingShield(), HardAbout() }) b.Grant(flag, a);
            foreach (var a in new[] { MissileSalvo(), DeckGuns() }) b.Grant(gunboat, a);
            foreach (var a in new[] { PatchCrews(), DeckGuns(), IonCannon(), VentPlasma() }) b.Grant(mender, a);
            foreach (var a in new[] { OutriderGuns(), PlasmaProjector(), ComeAbout() }) b.Grant(outrider, a);
            foreach (var s in new[] { flag, gunboat, mender, outrider })
                foreach (var a in new[] { Burn(), Brace(), Guard() }) b.Grant(s, a);

            // the Concord's fleet orders
            foreach (var c in new[] { ConcentrateFire(), ConcentrateFire(), HoldTheLine(), HoldTheLine(), Rally(), Rally(), Overcharge(), Overcharge(), EmergencyBurn(), EmergencyBurn() })
                b.AddOrder(c);
            return b;
        }

        /// <summary>
        /// Wrecks and rock across the field, from the seed on a stream of its own (so the deck shuffle is not
        /// disturbed). Each keeps clear of the ships' starting places and leaves a lane between itself and the next.
        /// </summary>
        public static void Scatter(OpenBattle b, ulong seed, int wrecks = 4, int rocks = 10)
        {
            var rng = new Pcg32(seed, 77);
            int lane = LaneFor(b);
            for (int i = 0; i < wrecks + rocks; i++)
            {
                bool wreck = i < wrecks;
                string art = wreck ? "iso_wreck" : i % 2 == 0 ? "iso_rock_a" : "iso_rock_b";
                int radius = wreck ? 1100 : art == "iso_rock_a" ? 800 : 850;
                for (int attempt = 0; attempt < 200; attempt++)
                {
                    var p = new Vec(rng.Range(-b.HalfWidth + lane + radius, b.HalfWidth - lane - radius), rng.Range(-b.HalfHeight + lane + radius, b.HalfHeight - lane - radius));
                    if (!Clear(b, p, radius, lane)) continue;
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

        /// <summary>
        /// The narrowest gap this field may have: wide enough for its biggest ship to pass with two spans to spare for
        /// turning (and never less than <see cref="Lane"/>), so a capital ship can always come round between two obstacles.
        /// </summary>
        public static int LaneFor(OpenBattle b)
        {
            int biggest = 0;
            foreach (var s in b.Ships) biggest = System.Math.Max(biggest, s.Radius);
            return System.Math.Max(Lane, 2 * biggest + 2 * OpenMath.Span);
        }

        static bool Clear(OpenBattle b, Vec p, int radius, int lane)
        {
            foreach (var s in b.Ships)
            {
                if (OpenMath.Dist(p, s.Pos) < s.Radius + radius + StartClearance) return false;
                // nor across the course each ship starts on, so no fight opens heading into a wreck
                if (OpenMath.SegmentHits(s.Pos, OpenMath.Step(s.Pos, s.Heading, (s.Speed + 2) * OpenMath.Span), p, s.Radius + radius + 300)) return false;
            }
            foreach (var r in b.Rocks)
                if (OpenMath.Dist(p, r.Pos) < r.Radius + radius + lane) return false;
            return true;
        }
    }
}
