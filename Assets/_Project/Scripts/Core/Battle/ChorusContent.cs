using System;
using Silence.Core.Hex;

namespace Silence.Core.Battle
{
    /// <summary>
    /// The Chorus as a fleet you command: its organisms and its cards. The Chorus fights only on the open field, so its
    /// cards are what <see cref="Silence.Core.Run.FieldBattle"/> turns into abilities; on the hex board they would be plain.
    /// </summary>
    public static class ChorusUnits
    {
        static UnitSpec Named(string id, UnitSpec s)
        {
            s.Id = id;
            return s;
        }

        public static UnitSpec Cantor => Named("cho_cantor", UnitSpec.Capital("The First Cantor", 32, 2, 1, 1, 1, 3, 1, 6, 2, 3));
        public static UnitSpec Brood => Named("cho_brood", UnitSpec.Capital("Brood Cantor", 30, 1, 1, 1, 1, 3, 1, 6, 2, 2));
        public static UnitSpec Chorister => Named("cho_chorister", UnitSpec.Capital("Chorister", 16, 1, 1, 1, 0, 2, 1, 6, 2, 3));
        public static UnitSpec Mote => Named("cho_mote", UnitSpec.Craft("Mote", 2, 5, 2));

        public static UnitSpec Get(string id)
        {
            switch (id)
            {
                case "cho_cantor": return Cantor;
                case "cho_brood": return Brood;
                case "cho_chorister": return Chorister;
                case "cho_mote": return Mote;
                default: return null;
            }
        }
    }

    public static class ChorusCards
    {
        const Arc Sides = Arc.Port | Arc.Starboard;
        static CardDef Weapon(string id, string name, int damage, Arc arcs, int range, int heat, int cost = 1) => new CardDef
        {
            Id = id, Name = name, Cost = cost, Type = CardType.Weapon, Tags = "Weapon", Module = "Chorus", Target = TargetKind.Enemy,
            Text = $"{damage} dmg, range {range}, +{heat} Heat.",
            Effects = new Effect[] { new AttackEffect { Damage = damage, Arcs = arcs, Range = range, Heat = heat } },
        };

        public static readonly CardDef AcidSpit = Weapon("acid_spit", "Acid Spit", 3, Arc.Fore | Sides, 3, 1);
        public static readonly CardDef AcidMaw = Weapon("acid_maw", "Acid Maw", 6, Arc.Fore, 2, 2);
        public static readonly CardDef BileLance = Weapon("bile_lance", "Bile Lance", 7, Arc.Fore, 4, 3, 2);

        public static readonly CardDef SongPulse = new CardDef
        {
            Id = "song_pulse", Name = "Song Pulse", Cost = 1, Type = CardType.Weapon, Tags = "Song", Module = "Chorus",
            Text = "Every enemy near the ship holds still next turn.", Effects = new Effect[0],
        };

        public static readonly CardDef HarpoonTendril = Weapon("harpoon_tendril", "Harpoon Tendril", 3, Arc.Fore | Sides, 3, 1);

        public static readonly CardDef SporePod = new CardDef
        {
            Id = "spore_pod", Name = "Spore Pod", Cost = 1, Type = CardType.Weapon, Tags = "Spores", Module = "Chorus",
            Text = "A cloud that blinds and corrodes.", Effects = new Effect[0],
        };

        public static readonly CardDef MoteBud = new CardDef
        {
            Id = "mote_bud", Name = "Mote Bud", Cost = 1, Type = CardType.Hangar, Tags = "Hangar · Swarm", Module = "Chorus",
            Text = "Bud 2 motes from the ship.", Effects = new Effect[] { new LaunchDartsEffect { Count = 2, MaxOut = 4 } },
        };

        public static readonly CardDef Membrane = new CardDef
        {
            Id = "membrane", Name = "Membrane", Cost = 1, Type = CardType.Defense, Tags = "Defense", Module = "Chorus",
            Text = "+3 shields.", Effects = new Effect[] { new ShieldAllArcsEffect { Amount = 3 } },
        };

        public static readonly CardDef IchorGlands = new CardDef
        {
            Id = "ichor_glands", Name = "Ichor Glands", Cost = 2, Type = CardType.Defense, Tags = "Defense", Module = "Chorus",
            Text = "Regrow 3 hull.", Effects = new Effect[] { new RepairEffect { Amount = 3 } },
        };

        public static readonly CardDef CoolingFronds = new CardDef
        {
            Id = "cooling_fronds", Name = "Cooling Fronds", Cost = 1, Type = CardType.Reactor, Tags = "Heat", Module = "Chorus",
            Text = "Remove 3 Heat.", Effects = new Effect[] { new RemoveHeatEffect { Amount = 3 } },
        };

        public static readonly CardDef[] Everything = { AcidSpit, AcidMaw, BileLance, SongPulse, HarpoonTendril, SporePod, MoteBud, Membrane, IchorGlands, CoolingFronds };
    }
}
