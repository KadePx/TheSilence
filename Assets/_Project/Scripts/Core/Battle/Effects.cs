using System;
using System.Linq;
using Silence.Core.Hex;

namespace Silence.Core.Battle
{
    /// <summary>
    /// A block of what a card does. A card is a list of these; the field battle reads their numbers
    /// (<see cref="Silence.Core.Open.OpenArsenal"/>) to build its abilities.
    /// </summary>
    public abstract class Effect
    {
    }

    /// <summary>Weapon attack from the source ship on the chosen enemy, within arcs, range and line of fire.</summary>
    public sealed class AttackEffect : Effect
    {
        public int Damage;
        public Arc Arcs;
        public int Range;
        public int Heat;
        public bool IsLance;
        /// <summary>A heavy fore gun that is not a lance (the Mass Driver): commanders' baffles work against it too.</summary>
        public bool Heavy;
        /// <summary>Hexes the target is shoved directly away after the hit; a blocked shove deals <see cref="SlamDamage"/> instead.</summary>
        public int Push;
        public const int SlamDamage = 2;
        public bool IgnoreArmor;
        public int ExpendBonus;
        public bool ExpendIgnoresShields;
    }

    /// <summary>Burn: Speed +1 (up to max) and heat on the chosen capital ship.</summary>
    public sealed class SpeedEffect : Effect
    {
        public int Delta;
        public int Heat;
    }

    /// <summary>Burn: the chosen capital ship moves one hex straight ahead right now, for heat.</summary>
    public sealed class AdvanceEffect : Effect
    {
        public int Heat;
    }

    /// <summary>Heat on the card's own ship (Redline).</summary>
    public sealed class HeatSourceEffect : Effect
    {
        public int Amount;
    }

    /// <summary>Thermal Purge: dump all of the source's heat into an enemy within range, as damage that ignores shields.</summary>
    public sealed class ThermalPurgeEffect : Effect
    {
        public int Range, Max;
    }

    /// <summary>Hard About: turn 60 degrees, or up to 120 at Speed 0-1. The choice is in <see cref="PlayTarget.Turn"/>.</summary>
    public sealed class TurnEffect : Effect
    {
        public int SlowSpeed = 1;
        /// <summary>Turn the card's own ship instead of a chosen one (the escort's Come About).</summary>
        public bool OnSource;
    }

    /// <summary>Brace: extra shields on every arc until the End step.</summary>
    public sealed class ShieldAllArcsEffect : Effect
    {
        public int Amount;
    }

    /// <summary>Remove heat from the chosen ship, or from every player capital ship.</summary>
    public sealed class RemoveHeatEffect : Effect
    {
        public int Amount;
        public bool AllShips;
    }

    /// <summary>Launch darts next to the source ship, up to a cap on darts in space. They can act this turn.</summary>
    public sealed class LaunchDartsEffect : Effect
    {
        public int Count;
        public int MaxOut;
    }

    /// <summary>Overcharge Lances: the source's next Lance Volley this turn deals more, for heat now.</summary>
    public sealed class LanceBonusEffect : Effect
    {
        public int Bonus;
        public int Heat;
    }

    public sealed class GainCommandEffect : Effect
    {
        public int Amount;
    }

    public sealed class DrawEffect : Effect
    {
        public int Count;
    }

    /// <summary>
    /// Sacrificial Ram: the source escort rams an enemy straight ahead within Speed + extra hexes, with a
    /// clear path. The enemy takes the escort's remaining hull times a multiplier, straight to hull, and
    /// the escort is lost. (It no longer destroys any target outright: that one-shot the sector boss.)
    /// </summary>
    public sealed class RamEffect : Effect
    {
        public int ExtraRange;
        public int HullMultiplier = 2;
    }

    /// <summary>Boarding Action: an enemy within range of the source loses its intent this turn.</summary>
    public sealed class RemoveIntentEffect : Effect
    {
        public int Range;
    }

    /// <summary>Waymind Targeting: the next weapon ignores armor and crits on any hull damage.</summary>
    public sealed class WaymindEffect : Effect
    {
    }

    /// <summary>Precision Edict: each weapon that hits the marked enemy this turn deals more.</summary>
    public sealed class MarkEffect : Effect
    {
        public int Bonus;
    }

    /// <summary>Screening Maneuver: the source turns 60 degrees, moves 1 and guards adjacent allies.</summary>
    public sealed class ScreenEffect : Effect
    {
    }

    /// <summary>Dart Sortie: darts that have not acted this turn move further and attack twice.</summary>
    public sealed class SortieEffect : Effect
    {
        public int BonusMove;
        public int Attacks;
    }

    /// <summary>Flak Lattice: destroy enemy craft and torpedoes next to the source ship.</summary>
    public sealed class FlakEffect : Effect
    {
        public int Count;
    }

    /// <summary>Raking Beam: damage every enemy in the given arcs of the source within range (line of fire needed).</summary>
    public sealed class SweepEffect : Effect
    {
        public int Damage;
        public Arc Arcs;
        public int Range;
        public int Heat;
    }

    /// <summary>Purge Their Decks: direct hull damage to an enemy next to the source ship.</summary>
    public sealed class BoardingStrikeEffect : Effect
    {
        public int Damage;
        public int Range = 1;
    }

    /// <summary>Hold the Line: extra shields on every arc of every player capital ship.</summary>
    public sealed class ShieldFleetEffect : Effect
    {
        public int Amount;
    }

    /// <summary>Repair hull on the source ship (Damage Control).</summary>
    public sealed class RepairEffect : Effect
    {
        public int Amount;
    }
}
