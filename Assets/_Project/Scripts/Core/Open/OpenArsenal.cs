using System;
using System.Collections.Generic;
using Silence.Core.Battle;

namespace Silence.Core.Open
{
    /// <summary>
    /// The weapons of the content expansion: four new families (rail, arc, graviton, thermal), four more guns of the
    /// older kinds, and the Chorus's own three. Each is an item for a hardpoint on a field run. They have no hex
    /// version: their <see cref="CardDef"/> is only the name and text the run's lists show.
    /// </summary>
    public static class Arsenal
    {
        sealed class Entry
        {
            public string Id, Size;
            public Func<OpenCard> Make;
        }

        static OpenCard Gun(string art, string name, int cost, int heat, OpenWeapon w, int cooldown = 0)
        {
            w.Name = name;
            var card = new OpenCard { Art = art, Name = name, Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = cost, Heat = heat, Cooldown = cooldown, Target = OpenTarget.Enemy, Weapon = w };
            card.Text = Text(card);
            return card;
        }

        const int S = OpenMath.Span;

        public static OpenCard RailGun() => Gun("mass_driver", "Rail Gun", 1, 2, new OpenWeapon { Family = "rail", Fore = true, Range = 18 * S, Damage = 6, Pierce = 6 * S });
        public static OpenCard SpinalRail() => Gun("mass_driver", "Spinal Rail", 2, 3, new OpenWeapon { Family = "rail", Fore = true, Range = 24 * S, Damage = 10, Pierce = 6 * S, BreachBare = true, Source = "lance" });
        public static OpenCard ArcProjector() => Gun("storm_coil", "Arc Projector", 1, 1, new OpenWeapon { Family = "arc", Fore = true, Sides = true, Range = 10 * S, Damage = 3, Jumps = 2, JumpReach = 5 * S });
        public static OpenCard StormLattice() => Gun("storm_coil", "Storm Lattice", 1, 2, new OpenWeapon { Family = "arc", Fore = true, Sides = true, Aft = true, Range = 12 * S, Damage = 4, Jumps = 2, JumpReach = 5 * S, Ionise = 1 });
        public static OpenCard GravitonLance() => Gun("ion_lance", "Graviton Lance", 1, 1, new OpenWeapon { Family = "graviton", Fore = true, Range = 16 * S, Damage = 2, Push = 3 * S });
        public static OpenCard TractorBeam() => Gun("ion_cannon", "Tractor Beam", 1, 1, new OpenWeapon { Family = "graviton", Fore = true, Sides = true, Range = 10 * S, NoDamage = true, Tether = 2, Source = "other" });
        public static OpenCard Calefactor() => Gun("plasma_projector", "Calefactor", 1, 1, new OpenWeapon { Family = "thermal", Fore = true, Sides = true, Range = 14 * S, NoDamage = true, HeatDealt = 3, Source = "other" });
        public static OpenCard SunLance() => Gun("lance_volley", "Sun Lance", 2, 3, new OpenWeapon { Family = "thermal", Fore = true, Range = 22 * S, Damage = 4, Type = OpenDamage.Lance, HeatDealt = 5, Source = "lance" });
        public static OpenCard Autocannon() => Gun("deck_guns", "Autocannon", 1, 1, new OpenWeapon { Fore = true, Sides = true, Range = 12 * S, Damage = 2, Shots = 2 });
        public static OpenCard FlechetteBattery() => Gun("flak_lattice", "Flechette Battery", 1, 2, new OpenWeapon { Fore = true, Sides = true, Range = 8 * S, Damage = 3, Sweep = true });
        public static OpenCard PlasmaSiegeGun() => Gun("plasma_battery", "Plasma Siege Gun", 2, 3, new OpenWeapon { Fore = true, Range = 20 * S, Damage = 4, Type = OpenDamage.Plasma, Splash = 2 * S, SplashBurn = 2 }, 1);
        public static OpenCard IonTorrent() => Gun("ion_lance", "Ion Torrent", 2, 2, new OpenWeapon { Fore = true, Range = 18 * S, Damage = 2, Type = OpenDamage.Ion, Stacks = 3, StripAll = 4 }, 1);
        public static OpenCard SynapseArc() => Gun("acid_spit", "Synapse Arc", 1, 1, new OpenWeapon { Family = "arc", Fore = true, Sides = true, Range = 10 * S, Damage = 3, Jumps = 2, JumpReach = 5 * S });
        public static OpenCard UndertowTendril() => Gun("harpoon_tendril", "Undertow Tendril", 1, 1, new OpenWeapon { Family = "graviton", Fore = true, Sides = true, Range = 10 * S, Damage = 2, Push = 3 * S, PullOnly = true, Snare = true, Source = "other" });

        static OpenCard Missile(string art, string name, int heat, int cooldown, OpenWeapon w, int crew = 0)
        {
            w.Missile = true;
            w.Source = "other";
            if (w.Range == 0) w.Range = 34 * S;
            var card = Gun(art, name, 1, heat, w, cooldown);
            card.CrewCost = crew;
            card.Text = Text(card);
            return card;
        }

        public static OpenCard SwarmRockets() => Missile("ripple_salvo", "Swarm Rockets", 1, 1, new OpenWeapon { Damage = 1, Salvo = 6, Speed = 10 * S, Range = 30 * S });
        public static OpenCard HunterKiller() => Missile("seeker_salvo", "Hunter-Killer", 1, 1, new OpenWeapon { Damage = 3, Seeker = true, Hunter = 3 * S, Speed = 12 * S, Range = 30 * S });
        public static OpenCard BreachingTorpedo() => Missile("cluster_torpedo", "Breaching Torpedo", 2, 1, new OpenWeapon { Damage = 5, BreachHit = true, Speed = 8 * S });
        public static OpenCard IonTorpedo() => Missile("cluster_torpedo", "Ion Torpedo", 1, 2, new OpenWeapon { NoDamage = true, Blast = 4 * S, BlastIonise = 3, BlastStrip = 2, Speed = 8 * S });
        public static OpenCard LanceTorpedo() => Missile("seeker_salvo", "Lance Torpedo", 1, 1, new OpenWeapon { Damage = 4, Type = OpenDamage.Lance, Speed = 14 * S, Range = 30 * S });
        public static OpenCard GravityBomb() => Missile("cluster_torpedo", "Gravity Bomb", 2, 2, new OpenWeapon { Damage = 2, Blast = 5 * S, BlastPull = 2 * S, BlastDamage = 2, Speed = 8 * S });
        public static OpenCard BoardingTorpedo() => Missile("cluster_torpedo", "Boarding Torpedo", 1, 2, new OpenWeapon { Damage = 2, Disable = 2, Speed = 8 * S }, 2);
        public static OpenCard HeavyTorpedo() => Missile("cluster_torpedo", "Heavy Torpedo", 2, 2, new OpenWeapon { Damage = 10, Speed = 6 * S });

        public static OpenCard MineSpread() => new OpenCard
        {
            Art = "lay_mines", Name = "Mine Spread", Kind = OpenKind.Mine, Type = CardType.Weapon, Cost = 1, Heat = 1, Cooldown = 2,
            Weapon = new OpenWeapon { Name = "Mine", Mine = true, Damage = 3, Trigger = 1500, Blast = 2 * S, MineRow = 3, Source = "other" },
            Text = "Lay 3 mines in a row astern. Each goes off when an enemy ship moves within 1.5 spans: 3 dmg to every ship within 2 spans, yours too. +1 Heat. Rests 2 turns.",
        };

        public static OpenCard DecoyDrone() => new OpenCard
        {
            Art = "launch_darts", Name = "Decoy Drone", Kind = OpenKind.Mine, Type = CardType.Defense, Cost = 1, Heat = 0, Cooldown = 2,
            Weapon = new OpenWeapon { Name = "Decoy", Mine = true, NoDamage = true, Decoy = 2, DecoyReach = 6 * S, Source = "other" },
            Text = "Drop a decoy astern for 2 turns. Enemy missiles aimed at any ship of yours within 6 spans of it fly at the decoy instead and are lost. Rests 2 turns.",
        };

        public static OpenCard PointDefence() => new OpenCard
        {
            Art = "flak_lattice", Name = "Point Defence", Kind = OpenKind.Passive, Type = CardType.Defense, Passive = "point_defence", Reach = 6 * S,
            Text = "Always on. Each enemy turn, shoots down the first enemy missile that ends its flight within 6 spans of this ship.",
        };

        static OpenCard Sys(string id, string art, string name, string text, int amount = 0, int reach = 0) => new OpenCard
        {
            Art = art, Name = name, Kind = OpenKind.Passive, Type = CardType.Defense, Passive = id, Amount = amount, Reach = reach, Text = "Always on. " + text,
        };

        public static OpenCard ReactiveArmor() => Sys("reactive_armor", "brace", "Reactive Armor", "The first hit on each side of this ship each turn does 3 less.", 3);
        public static OpenCard AblativePlating() => Sys("ablative_plating", "brace", "Ablative Plating", "+8 hull at the start of every fight, lost first. What is left of it is not kept; damage past it is.", 8);
        public static OpenCard HeatSink() => Sys("heat_sink", "vent_plasma", "Heat Sink", "This ship's Vent clears 3 more Heat, and the first thermal hit on it each fight adds none.", 3);
        public static OpenCard ShieldCapacitor() => Sys("shield_capacitor", "ring_shield", "Shield Capacitor", "Shields on every side charge up to 2 past their maximum.", 2);
        public static OpenCard DamageControl() => Sys("damage_control", "patch_crews", "Damage Control", "As each of this ship's turns begins it puts out its fire; if there is none, closes one Breached side; if none, scrubs 1 Corroded.");
        public static OpenCard TargetingComputer() => Sys("targeting_computer", "waymind_targeting", "Targeting Computer", "This ship's guns lose nothing at long range and do 1 more at point blank.", 1);
        public static OpenCard Jammer() => Sys("jammer", "scry_the_void", "Jammer", "Guns more than 12 spans away cannot target this ship, and seekers aimed at it fly as plain missiles: wrecks stop them.", 0, 12 * S);
        public static OpenCard ColdRunning() => Sys("cold_running", "cold_discipline", "Cold Running", "While this ship has 0 Heat, nothing more than 15 spans away can target it.", 0, 15 * S);
        public static OpenCard CommandRelay() => Sys("command_relay", "precision_edict", "Command Relay", "+1 command on every turn that begins with this ship within 8 spans of the flagship.", 0, 8 * S);
        public static OpenCard Magazine() => Sys("magazine", "ripple_salvo", "Magazine", "Every missile and mine launcher on this ship rests a turn less.");
        public static OpenCard HangarExtension() => Sys("hangar_extension", "launch_darts", "Hangar Extension", "+2 craft in the bay at the start of every fight. They are the first lost and are not kept.", 2);

        public static OpenCard Afterburners() => new OpenCard
        {
            Art = "burn", Name = "Afterburners", Kind = OpenKind.Burn, Type = CardType.Maneuver, Cost = 0, Heat = 2, Amount = 3,
            Text = "Move 3 spans further this turn. Free, once a turn. +2 Heat.",
        };

        public static OpenCard TractorProjector()
        {
            var a = TractorBeam();
            a.Name = a.Weapon.Name = "Tractor Projector";
            return a;
        }

        public static OpenCard SiegeMortar() => Gun("mass_driver", "Siege Mortar", 2, 2, new OpenWeapon { Fore = true, Sides = true, Range = 26 * S, Damage = 7, Indirect = true, MinRange = 10 * S, Source = "lance" });

        public static OpenCard TowCable() => Gun("harpoon_tendril", "Tow Cable", 1, 0, new OpenWeapon { Family = "graviton", Fore = true, Sides = true, Aft = true, Range = 6 * S, NoDamage = true, Push = 4 * S, Source = "other" });

        public static OpenCard Detonate() => new OpenCard
        {
            Art = "sacrificial_ram", Name = "Detonate", Kind = OpenKind.Detonate, Type = CardType.Weapon, Cost = 1, Target = OpenTarget.Ally, Amount = 8, Reach = 3 * S, Stacks = 3,
            Text = "This ship destroys itself: 8 dmg and Burning 3 to every ship within 3 spans, yours too. The ship is lost for good. Click the ship itself to set it off.",
        };

        public static OpenCard PyreDetonate()
        {
            var a = Detonate();
            a.Name = "Penitent Fire";
            a.CrewCost = 2;
            a.Text = a.Text.Replace("Click the ship", "Costs 2 crew. Click the ship");
            return a;
        }

        public static OpenCard FeverSpore() => new OpenCard
        {
            Art = "spore_pod", Name = "Fever Spore", Kind = OpenKind.Spores, Type = CardType.Weapon, Cost = 1, Heat = 1, Target = OpenTarget.Enemy, Amount = 3, Reach = 12 * S, Cooldown = 2, CloudHeat = 1,
            Text = "A fever cloud 6 spans across on an enemy within 12 spans, for 3 turns: no gun fires into, out of or through it, and every ship in it, yours too, gains 1 Heat as your turn begins. +1 Heat. Rests 2 turns.",
        };

        static readonly Entry[] entries =
        {
            new Entry { Id = "rail_gun", Size = "M", Make = RailGun }, new Entry { Id = "spinal_rail", Size = "L", Make = SpinalRail },
            new Entry { Id = "arc_projector", Size = "S", Make = ArcProjector }, new Entry { Id = "storm_lattice", Size = "M", Make = StormLattice },
            new Entry { Id = "graviton_lance", Size = "M", Make = GravitonLance }, new Entry { Id = "tractor_beam", Size = "S", Make = TractorBeam },
            new Entry { Id = "calefactor", Size = "M", Make = Calefactor }, new Entry { Id = "sun_lance", Size = "L", Make = SunLance },
            new Entry { Id = "autocannon", Size = "S", Make = Autocannon }, new Entry { Id = "flechette_battery", Size = "M", Make = FlechetteBattery },
            new Entry { Id = "plasma_siege_gun", Size = "L", Make = PlasmaSiegeGun }, new Entry { Id = "ion_torrent", Size = "L", Make = IonTorrent },
            new Entry { Id = "synapse_arc", Size = "S", Make = SynapseArc }, new Entry { Id = "undertow_tendril", Size = "M", Make = UndertowTendril },
            new Entry { Id = "fever_spore", Size = "M", Make = FeverSpore },
            new Entry { Id = "swarm_rockets", Size = "S", Make = SwarmRockets }, new Entry { Id = "hunter_killer", Size = "S", Make = HunterKiller },
            new Entry { Id = "breaching_torpedo", Size = "M", Make = BreachingTorpedo }, new Entry { Id = "ion_torpedo", Size = "M", Make = IonTorpedo },
            new Entry { Id = "lance_torpedo", Size = "S", Make = LanceTorpedo }, new Entry { Id = "gravity_bomb", Size = "M", Make = GravityBomb },
            new Entry { Id = "boarding_torpedo", Size = "M", Make = BoardingTorpedo }, new Entry { Id = "heavy_torpedo", Size = "M", Make = HeavyTorpedo },
            new Entry { Id = "mine_spread", Size = "M", Make = MineSpread }, new Entry { Id = "decoy_drone", Size = "S", Make = DecoyDrone },
            new Entry { Id = "point_defence", Size = "X", Make = PointDefence },
            new Entry { Id = "reactive_armor", Size = "X", Make = ReactiveArmor }, new Entry { Id = "ablative_plating", Size = "X", Make = AblativePlating },
            new Entry { Id = "afterburners", Size = "X", Make = Afterburners }, new Entry { Id = "heat_sink", Size = "X", Make = HeatSink },
            new Entry { Id = "shield_capacitor", Size = "X", Make = ShieldCapacitor }, new Entry { Id = "damage_control", Size = "X", Make = DamageControl },
            new Entry { Id = "targeting_computer", Size = "X", Make = TargetingComputer }, new Entry { Id = "jammer", Size = "X", Make = Jammer },
            new Entry { Id = "cold_running", Size = "X", Make = ColdRunning }, new Entry { Id = "tractor_projector", Size = "X", Make = TractorProjector },
            new Entry { Id = "command_relay", Size = "X", Make = CommandRelay }, new Entry { Id = "magazine", Size = "X", Make = Magazine },
            new Entry { Id = "hangar_extension", Size = "X", Make = HangarExtension },
            new Entry { Id = "siege_mortar", Size = "L", Make = SiegeMortar },
            // a hull's own: never items for the hold
            new Entry { Id = "tow_cable", Size = null, Make = TowCable }, new Entry { Id = "detonate", Size = null, Make = Detonate }, new Entry { Id = "pyre_detonate", Size = null, Make = PyreDetonate },
        };

        static CardDef[] cards;

        /// <summary>Every arsenal weapon's id, in the order above.</summary>
        public static IEnumerable<string> Ids
        {
            get { foreach (var e in entries) yield return e.Id; }
        }

        /// <summary>The card the run's lists know each weapon by.</summary>
        public static CardDef[] Cards
        {
            get
            {
                if (cards != null) return cards;
                var list = new CardDef[entries.Length];
                for (int i = 0; i < entries.Length; i++)
                {
                    var a = entries[i].Make();
                    list[i] = new CardDef { Id = entries[i].Id, Name = a.Name, Cost = a.Cost, Type = a.Type, Tags = "Weapon", Module = "Hold", Text = a.Text, Target = TargetKind.Enemy };
                }
                return cards = list;
            }
        }

        /// <summary>The weapon as a ship's ability; null if the id is not one of these.</summary>
        public static OpenCard Ability(string id)
        {
            foreach (var e in entries)
                if (e.Id == id) return e.Make();
            return null;
        }

        /// <summary>Is the id one of these at all (an item or a hull's own ability)?</summary>
        public static bool Has(string id)
        {
            foreach (var e in entries)
                if (e.Id == id) return true;
            return false;
        }

        /// <summary>The hardpoint it needs ("S", "M", "L" or "X"); null if the id is not one of these, or is a hull's own ability.</summary>
        public static string SizeOf(string id)
        {
            foreach (var e in entries)
                if (e.Id == id) return e.Size;
            return null;
        }

        static string Spans(int d) => d % 1000 == 0 ? (d / 1000).ToString() : $"{d / 1000}.{d % 1000 / 100}";

        /// <summary>What a weapon's family adds to its text, written from its numbers (so an upgraded gun says what it does now).</summary>
        public static string FamilyText(OpenWeapon w)
        {
            string t = "";
            if (w.Indirect) t += $" Arcs over rocks, wrecks and clouds: no line of sight needed. Cannot fire at a target within {Spans(w.MinRange)} spans.";
            if (w.Shots > 1) t += $" Fires {w.Shots} times: each is a hit of its own, so the second gets focus fire.";
            if (w.Sweep) t += " Hits every enemy ship and craft in its arc and range.";
            if (w.Pierce > 0) t += $" Goes on through: the next enemy behind the target within {Spans(w.Pierce)} spans takes half, rounded down.";
            if (w.BreachBare) t += " A hit on a side with no shields up leaves that side's armor Breached.";
            if (w.Jumps > 0) t += $" Then jumps to the nearest other enemy within {Spans(w.JumpReach)} spans for 1 less, up to {w.Jumps} times.";
            if (w.Ionise > 0) t += $" Every ship it hits is Ionised {w.Ionise}.";
            if (w.StripAll > 0) t += $" Strips up to {w.StripAll} shields from every other side too.";
            if (w.HeatDealt > 0) t += $" The target gains {w.HeatDealt} Heat: an enemy at its heat cap is Overheated and holds fire for its turn.";
            if (w.Push > 0) t += w.PullOnly ? $" The target is shoved {Spans(w.Push)} spans toward this ship." : $" The target is shoved {Spans(w.Push)} spans away, or toward this ship if you choose Pull. Shoved into a rock: {OpenBattle.ShoveRockDamage} dmg.";
            if (w.Tether > 0) t += $" The target is Tethered {w.Tether} to this ship.";
            if (w.Snare) t += " The target is Snared: on its next turn it moves at most half its ring.";
            if (w.Salvo > 1) t += $" Launches {w.Salvo} at once: flak, a guard or point defence stops them one at a time.";
            if (w.Hunter > 0) t += $" Hunter: at launch and each time it flies, it destroys an enemy missile or mine within {Spans(w.Hunter)} spans of it, and is spent.";
            if (w.BreachHit) t += " The side it hits is Breached.";
            if (w.Disable > 0) t += $" On a hit, the target's hardest-hitting gun cannot fire for {w.Disable} turns.";
            if (w.Blast > 0 && (w.BlastIonise > 0 || w.BlastStrip > 0 || w.BlastPull > 0))
            {
                t += $" Bursts {Spans(w.Blast)} spans wide, on the target and yours too:";
                if (w.BlastStrip > 0) t += $" {w.BlastStrip} shields off every side";
                if (w.BlastIonise > 0) t += $"{(w.BlastStrip > 0 ? "," : "")} Ionised {w.BlastIonise}";
                if (w.BlastPull > 0) t += $" every other ship is shoved {Spans(w.BlastPull)} spans toward it" + (w.BlastDamage > 0 ? $", then takes {w.BlastDamage} dmg" : "");
                t += ".";
            }
            if (w.Splash > 0) t += $" Every ship within {Spans(w.Splash)} spans of the target, the target and yours too, is Burning {w.SplashBurn}.";
            return t;
        }

        /// <summary>The whole text of one of these guns, from its numbers.</summary>
        public static string Text(OpenCard a)
        {
            var w = a.Weapon;
            string text = w.NoDamage ? "No damage" : w.Type == OpenDamage.Ion ? $"No hull damage. Strips up to {w.Damage * 2} shields from the side it hits" : $"{w.Damage} dmg";
            text += w.Missile ? $", any arc, range {Spans(w.Range)}." : $", {w.ArcText}, range {Spans(w.Range)}.";
            if (w.Missile) text += w.Seeker ? $" Seeker: flies {Spans(w.Speed)} spans a turn and steers round wrecks." : $" Flies {Spans(w.Speed)} spans a turn; wrecks stop it.";
            if (w.Type == OpenDamage.Ion && w.Stacks > 0) text += $" If it strips any, the target is Ionised {w.Stacks}.";
            if (w.Type == OpenDamage.Plasma && w.Stacks > 0) text += $" If any damage gets past its shields, the target is Burning {w.Stacks}.";
            if (w.Type == OpenDamage.Lance) text += " Ignores armor.";
            text += FamilyText(w);
            if (a.CrewCost > 0) text += $" Costs {a.CrewCost} crew.";
            if (a.Heat > 0) text += $" +{a.Heat} Heat.";
            if (a.Cooldown > 0) text += a.Cooldown == 1 ? " Rests a turn." : $" Rests {a.Cooldown} turns.";
            return text;
        }
    }
}
