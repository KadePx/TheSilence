using System.Collections.Generic;
using Silence.Core.Hex;

namespace Silence.Core.Battle
{
    public enum CardType { Weapon, Maneuver, Defense, Hangar, Reactor, Boarding, Order, Sensor, Junk }

    /// <summary>What the player has to pick when playing a card.</summary>
    public enum TargetKind
    {
        /// <summary>Nothing to pick.</summary>
        None,
        /// <summary>An enemy unit (weapons also check arc, range and line of fire).</summary>
        Enemy,
        /// <summary>One of the player's capital ships.</summary>
        AllyCapital,
    }

    /// <summary>What a junk card does on its own.</summary>
    public enum JunkTrigger
    {
        None,
        /// <summary>Fire on Deck: in hand at end of turn, +2 Heat to the flagship.</summary>
        EndOfTurnHeat,
        /// <summary>Hull Breach: in hand at end of turn, lose 2 Ordinals.</summary>
        EndOfTurnLoseOrdinals,
        /// <summary>Jammed Mount: when drawn, a weapon card in hand costs +1 this turn.</summary>
        OnDrawJamWeapon,
        /// <summary>Inquisitor Aboard: when drawn, lose 1 command this turn.</summary>
        OnDrawLoseCommand,
    }

    /// <summary>Static definition of a card: cost, targeting and a list of composable effect blocks.</summary>
    public sealed class CardDef
    {
        public string Id;
        public string Name;
        public int Cost;
        public CardType Type;
        public string Tags = "";
        /// <summary>Source module, for display ("Fore lance", "Hangar").</summary>
        public string Module = "";
        public string Text = "";
        public bool Exhaust;
        public bool Unplayable;
        public TargetKind Target;
        /// <summary>Expend X Ordinals (Ascendancy). Required unless <see cref="ExpendOptional"/>.</summary>
        public int ExpendCost;
        public bool ExpendOptional;
        public JunkTrigger Junk;
        public Effect[] Effects = new Effect[0];

        public bool IsJunk => Type == CardType.Junk;
        public override string ToString() => $"{Name} ({Cost})";
    }
}
