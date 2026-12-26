using System;
using System.Collections.Generic;
using System.Linq;
using Silence.Core.Battle;
using Silence.Core.Random;

namespace Silence.Core.Open
{
    public enum OpenSide { Player, Enemy }
    public enum OpenOutcome { Ongoing, Victory, Defeat, Withdrawal }

    /// <summary>Why a shot can or cannot be taken.</summary>
    public enum Shot { Clear, OutOfArc, OutOfRange, Blocked }

    public enum OpenKind { Burn, Brake, Turn, Fire, Shields, Vent, Brace, Guard, Repair, Mark, HoldLine, Rally, Overcharge, Launch, Sortie, Flak, Mine, Hush, Spores, Passive, Detonate }

    /// <summary>What an ability or order is aimed at.</summary>
    public enum OpenTarget { None, Enemy, Ally }

    /// <summary>What stopped a ship that was moving. Held: nothing it hit, but a friend (or a craft) sits where it would have ended. Tether: a line holds it back.</summary>
    public enum Stop { None, Edge, Wreck, Ship, Held, Tether }

    /// <summary>
    /// What a weapon's shot is made of. Kinetic: shields, then armor, then hull. Lance: armor does nothing to it.
    /// Plasma: sets the ship Burning if it gets past the shields. Ion: no hull damage, but it takes twice its damage
    /// off the shields of the side it hits and leaves the ship Ionised.
    /// </summary>
    public enum OpenDamage { Kinetic, Lance, Plasma, Ion, Acid }

    /// <summary>
    /// What the player's relics change in a fight on the field. All whole numbers; zero changes nothing. They count
    /// for your ships' guns and salvoes against the enemy, and never for the enemy.
    /// </summary>
    public sealed class OpenPerks
    {
        /// <summary>Your plasma leaves this many more Burning; your ion this many more Ionised.</summary>
        public int PlasmaStacks, IonStacks;
        /// <summary>Your hits on a Burning ship, and on an Ionised one, do this much more.</summary>
        public int BurningBonus, IonisedBonus;
        /// <summary>Added to your focus fire and to your point-blank bonus.</summary>
        public int Focus, PointBlank;
        /// <summary>Your lances lose nothing at long range.</summary>
        public bool LanceNoLong;
        /// <summary>A ship of yours that has not moved reaches this much further still (plane units).</summary>
        public int SteadyReach;
        /// <summary>More armor on a ship of yours that is evading.</summary>
        public int Evading;
        /// <summary>Every fire and every ion charge set on a ship of yours is this many stacks smaller.</summary>
        public int StatusWard;
        /// <summary>Your ion hits mark the target: every hit on it does this much more until your next turn.</summary>
        public int IonMarks;
        /// <summary>When a Burning enemy is destroyed, each enemy within 3 spans of it gains this much Burning.</summary>
        public int BurnSpread;
        /// <summary>Relics whose effect is a rule of its own, by key ("tungsten_cores", "copper_halo", ...): see <see cref="Has"/>.</summary>
        public readonly HashSet<string> Keys = new HashSet<string>();
        public bool Has(string key) => Keys.Contains(key);
        /// <summary>Cold Optics has been spent this fight.</summary>
        public bool ColdOpticsUsed;
        /// <summary>The Ninth Voice's Seal and the Speaker's Gavel have each been used this fight.</summary>
        public bool SealUsed, GavelUsed;
        /// <summary>Last Light has held the flagship at 1 hull once this fight.</summary>
        public bool LastLightUsed;
        /// <summary>Crane's Tally has taken its one weapon this fight.</summary>
        public bool TallyUsed;
        /// <summary>How much of the first turn's extra command the relics gave (the rest is officers and what the hail said).</summary>
        public int FirstTurnCommand;
    }

    /// <summary>What one hit would do, worked out without changing anything: the rules and the view's forecast share it.</summary>
    public struct HitResult
    {
        public int Hull, Absorbed, Armored;
        /// <summary>+1 point blank, -1 long range, 0 between or for a weapon without bands (missiles, craft).</summary>
        public int Band;
        /// <summary>The focus-fire bonus that was in the damage (the target had already been hit this turn).</summary>
        public int Focus;
        /// <summary>Something got past the shields (so plasma takes hold).</summary>
        public bool Past;
        /// <summary>A closed shield ring turned the whole hit (<see cref="OpenShip.GapArc"/>).</summary>
        public bool Deflected;
    }

    /// <summary>A gun: which arcs it bears on, how far it reaches (edge of the target's base), what it does.</summary>
    public sealed class OpenWeapon
    {
        /// <summary>A copy of its own, for a weapon that changes hands.</summary>
        public OpenWeapon Clone() => (OpenWeapon)MemberwiseClone();

        public OpenDamage Type;
        /// <summary>Plasma: the Burning it adds. Ion: the Ionised it adds.</summary>
        public int Stacks;
        public string Name;
        public bool Fore, Sides, Aft;
        public int Range;
        public int Damage;
        /// <summary>A missile launcher: any arc, long range, no line of sight needed to launch. The missiles fly
        /// <see cref="Speed"/> a turn toward their target and are stopped by wrecks and rocks in their path.</summary>
        public bool Missile;
        public int Speed = 8000;
        /// <summary>A seeker salvo: it steers round wrecks and rocks, and takes the nearest enemy if its target is gone.</summary>
        public bool Seeker;
        /// <summary>A warhead that bursts: every other ship within this far of where it goes off (edge of its base), friend or foe, takes <see cref="BlastDamage"/>. 0: none.</summary>
        public int Blast, BlastDamage;
        /// <summary>A mine: it is laid astern and waits. It goes off when an enemy ship's move passes within <see cref="Trigger"/> of it.</summary>
        public bool Mine;
        public int Trigger;
        /// <summary>A tendril: a ship it hits is Snared, and moves at most half its ring on its next turn.</summary>
        public bool Snare;
        /// <summary>Enemy launchers: turns between salvos.</summary>
        public int Reload;
        /// <summary>The family it is drawn and named as: "rail", "arc", "graviton", "thermal", or null for an older gun.</summary>
        public string Family;
        /// <summary>It does no damage at all: no band, focus or mark adds to nothing (a tractor beam, a heat projector).</summary>
        public bool NoDamage;
        /// <summary>What it hits for, in words: "4 dmg", or "no damage" where a 0 would read as a fault.</summary>
        public string DamageText => NoDamage ? "no damage" : $"{Damage} dmg";
        /// <summary>Its name and what it hits for, as a callout gives them: "Lance 4", or the name alone when it does no damage.</summary>
        public string Callout => NoDamage ? Name : $"{Name} {Damage}";
        /// <summary>Rail: the shot goes on through the target to the next enemy behind it within this far (edge to edge), for half damage rounded down. 0: none.</summary>
        public int Pierce;
        /// <summary>Rail: a hit on a side with no shields up opens its plating (Breached).</summary>
        public bool BreachBare;
        /// <summary>Arc: after the target it jumps to the nearest other enemy within <see cref="JumpReach"/>, for 1 less each jump, this many times.</summary>
        public int Jumps, JumpReach;
        /// <summary>Every ship it hits is Ionised this much more, shields or not.</summary>
        public int Ionise;
        /// <summary>Ion: it strips up to this many shields from every other side of the target too.</summary>
        public int StripAll;
        /// <summary>Graviton: the target is shoved this far along the line of fire, away or (the firer's choice) toward.</summary>
        public int Push;
        /// <summary>The target is Tethered to the firer for this many of its turns.</summary>
        public int Tether;
        /// <summary>Thermal: Heat added to the target.</summary>
        public int HeatDealt;
        /// <summary>How many times it hits each time it fires (an autocannon: 2).</summary>
        public int Shots = 1;
        /// <summary>It hits every enemy ship and craft in its arc and range, not one.</summary>
        public bool Sweep;
        /// <summary>Every ship within <see cref="Splash"/> of the target (edge of its base), the target and friends too, gains this much Burning.</summary>
        public int Splash, SplashBurn;
        /// <summary>Graviton: it only ever pulls (a tendril).</summary>
        public bool PullOnly;
        /// <summary>A launcher that puts this many missiles in flight at once, each a salvo of its own to flak and guards (swarm rockets: 6).</summary>
        public int Salvo = 1;
        /// <summary>A hunter-killer: at launch and each time it flies, it destroys an enemy salvo or mine within this far of it, and is spent. 0: none.</summary>
        public int Hunter;
        /// <summary>A breaching warhead: the side it hits is Breached.</summary>
        public bool BreachHit;
        /// <summary>A warhead's field: every ship within <see cref="Blast"/>, the target and yours too, is Ionised this much, loses this many shields on every side, and (but the target) is pulled this far toward the burst.</summary>
        public int BlastIonise, BlastStrip, BlastPull;
        /// <summary>A boarding torpedo: on a hit, the target's hardest-hitting gun cannot fire for this many of its turns.</summary>
        public int Disable;
        /// <summary>An enemy gun a boarding party holds: turns until it can fire again.</summary>
        public int Disabled;
        /// <summary>A decoy, laid like a mine: for this many turns enemy salvoes aimed at a ship within <see cref="DecoyReach"/> of it fly at the decoy instead.</summary>
        public int Decoy, DecoyReach;
        /// <summary>A mine layer that lays this many in a row astern.</summary>
        public int MineRow = 1;
        /// <summary>Siege artillery: it arcs over rocks, wrecks and clouds (no line of sight needed), but cannot fire at a target nearer than <see cref="MinRange"/>.</summary>
        public bool Indirect;
        public int MinRange;
        /// <summary>What kind of damage it deals, for a nemesis commander's adaptation: "lance", "guns", "craft" or "other".</summary>
        public string Source = "guns";
        /// <summary>
        /// A signature weapon that is charged, not fired: it never fires as an ordinary gun. Its ship declares a lane a
        /// turn ahead and fires down it, through every ship in it, either side (<see cref="OpenBattle.Charges"/>).
        /// </summary>
        public bool Charged;

        public bool Bears(OpenArc arc)
            => Missile || (arc == OpenArc.Fore ? Fore : arc == OpenArc.Aft ? Aft : Sides);

        public string ArcText => Missile ? "missiles, any arc" : Fore && Sides ? "fore or side arcs" : Fore ? "fore arc" : Sides ? "port or starboard arc" : "aft arc";
    }

    public sealed class OpenShip
    {
        public int Id;
        public string Name;
        /// <summary>Sprite key: the view draws "iso_[Art]_[direction]".</summary>
        public string Art;
        public OpenSide Side;
        public bool Flagship;
        public Vec Pos;
        public int Heading;
        public int Speed, MaxSpeed;
        /// <summary>Its speed before any engine hit (set by the first one): engine hits never take it below half of this.</summary>
        public int BaseSpeed;
        /// <summary>Size of the base, in thousandths of a span. Two bases never overlap.</summary>
        public int Radius;
        public int Hull, MaxHull;
        /// <summary>Corroded: each stack takes 1 armor off every side, for the rest of the fight.</summary>
        public int Corroded;
        /// <summary>Hushed: for this many of its turns an enemy does not move.</summary>
        public int Hushed;
        /// <summary>Snared by a tendril: on its next turn it moves at most half its ring.</summary>
        public int Snared;
        /// <summary>
        /// Tethered: for this many of its turns it cannot end a move further than <see cref="TetherLength"/> from the
        /// ship that holds it (<see cref="TetheredBy"/>), unless the move brings it nearer. The line parts if that ship dies.
        /// </summary>
        public int Tethered, TetheredBy = -1, TetherLength;
        /// <summary>Jammed: its guns reach 3 spans less for each stack (missiles are not guns). Drops by 1 at the end of each of its turns.</summary>
        public int Jammed;
        /// <summary>Point Defence: each time the enemy's salvoes fly, it shoots down the first that ends its flight within this far of the ship. 0: none.</summary>
        public int PointDefence;
        public bool PointDefenceUsed;
        /// <summary>Reactive Armor: the first hit on each side each turn does this much less. <see cref="ReactiveUsed"/>: the sides it has gone off on.</summary>
        public int Reactive;
        public bool[] ReactiveUsed = new bool[4];
        /// <summary>Ablative Plating: hull bolted on for this fight only, lost first. What is left of it does not go home with the ship.</summary>
        public int Ablative;
        /// <summary>Heat Sink: its Vent clears this much more, and it shrugs off this many thermal hits.</summary>
        public int VentBonus, ThermalWard;
        /// <summary>Shield Capacitor: shields charge this far past their maximum on every side.</summary>
        public int ShieldOver;
        /// <summary>Damage Control: at the start of each of its turns it puts out its fire, or else closes a breach, or else scrubs 1 Corroded.</summary>
        public bool DamageControl;
        /// <summary>Targeting Computer: no long-range penalty on its guns, and this much more at point blank.</summary>
        public bool NoLongPenalty;
        public int PointBlankMore;
        /// <summary>Jammer: guns further off than this cannot target it, and seekers aimed at it fly as plain missiles. 0: none.</summary>
        public int JammerRange;
        /// <summary>Cold Running: at 0 Heat nothing can target it from further off than this. 0: none.</summary>
        public int ColdRange;
        /// <summary>Command Relay: +1 command on a turn that begins with it within this far of the flagship (always, on the flagship). 0: none.</summary>
        public int RelayReach;
        /// <summary>Magazine: its missile and mine launchers rest a turn less.</summary>
        public bool Magazine;
        /// <summary>It has fired a weapon this turn (Patient Hull rewards a ship that has not).</summary>
        public bool FiredThisTurn;
        /// <summary>A part of a boss: the id of the core it rides with (it does not move on its own, and dies with the core). -1: its own ship.</summary>
        public int CoreId = -1;
        /// <summary>A part: where it sits from its core's centre.</summary>
        public Vec PartOffset;
        /// <summary>Nothing shoves, pulls or tethers it.</summary>
        public bool Anchored;
        /// <summary>A shield ring closed but for one side: only hits that come in on this side do anything. -1: none.</summary>
        public int GapArc = -1;
        /// <summary>A Mirrorwork ship: lance hits on it bounce to the nearest other ship.</summary>
        public bool Mirror;
        /// <summary>An Echo: the Silence's copy of one of your ships. It goes when the Mouth does.</summary>
        public bool Echo;
        /// <summary>A boss's own tag for this ship (a section's motion, a slab's place in the ring).</summary>
        public string Role = "";
        /// <summary>An Interdictor: enemy ships that begin their move within this far of it move <see cref="OpenBattle.InterdictDrag"/> less. 0: none.</summary>
        public int Interdict;
        /// <summary>Silenced: for this many of its turns a ship of yours can only move and fire; while your flagship is Silenced the fleet gives no orders.</summary>
        public int Silenced;
        /// <summary>A Chorus Cantor: its side's ships within this reach are in synapse (+1 damage, regrow 1 hull a turn). 0: none.</summary>
        public int SynapseReach;
        /// <summary>
        /// Feral this turn: a Chorus ship that began it outside synapse. It has an action more, but its guns fire at the
        /// nearest enemy they can hit. An enemy's Feral ship has nothing more: it has lost its synapse, and fires at the nearest of
        /// yours it can hit, whatever that is.
        /// </summary>
        public bool Feral;
        /// <summary>Shields on each arc, indexed by <see cref="OpenArc"/>: a hit takes from the arc it comes in on.</summary>
        public int[] ShieldArcs = new int[4];
        /// <summary>The strongest arc's shields; setting it sets every arc.</summary>
        public int Shields
        {
            get => Math.Max(Math.Max(ShieldArcs[0], ShieldArcs[1]), Math.Max(ShieldArcs[2], ShieldArcs[3]));
            set { for (int i = 0; i < 4; i++) ShieldArcs[i] = value; }
        }
        public int MaxShields;
        /// <summary>Shields each arc gets back a turn.</summary>
        public int ShieldRegen = 1;
        /// <summary>Armor by the arc the shot comes in on: fore, starboard, aft, port.</summary>
        public int[] Armor = new int[4];
        /// <summary>Arcs whose plating a critical hit has opened: that arc's armor counts as 0 until the ship is repaired.</summary>
        public bool[] Breached = new bool[4];
        /// <summary>Marked: each of the next this-many hits on it does 1 more. Stacks, and lasts until it is used up.</summary>
        public int Marked;
        /// <summary>An enemy picket's flak: each turn it shoots down one of your salvoes within this reach and hits every craft of yours there. 0: none.</summary>
        public int FlakReach, FlakDamage;
        /// <summary>An enemy that spots for its fleet: the ship it declares it will fire on is Marked this many, every third turn. 0: none.</summary>
        public int Spotter, SpotWait;
        /// <summary>An enemy minelayer: it lays <see cref="MineWeapon"/> astern every this-many turns while a ship of yours is near. 0: none.</summary>
        public int MineEvery, MineWait;
        public OpenWeapon MineWeapon;
        public int Heat, HeatCap, Vent;
        /// <summary>How far the ship can turn, in degrees (a multiple of 45): a ship of yours from the way it last moved.</summary>
        public int Agility;
        /// <summary>
        /// Player ships: the way it faced when the turn began, or the way it went on its last move this turn. It may
        /// face anywhere within <see cref="OpenBattle.FaceLimit"/> of this. (Enemies: heading and speed as their turn began.)
        /// </summary>
        public int StartHeading, StartSpeed;
        /// <summary>Enemy ships: it began the turn at a standstill, so it may turn any way and get under way at once.</summary>
        public bool FromRest;
        /// <summary>Player ships: how far it may still move this turn (plane units), and how far past its agility it may turn (Hard About, Come About).</summary>
        public int MoveLeft, FaceBonus;
        /// <summary>
        /// Enemy ships: where it means to move once it has fired, declared when your turn begins so you can see it
        /// coming (<see cref="IntentMoves"/> false: it means to hold where it is).
        /// </summary>
        public Vec IntentPos;
        public bool IntentMoves;
        /// <summary>
        /// On fire: at the start of each of its turns it loses this much hull, straight through shields and armor, and
        /// then this drops by 1. More plasma adds to it. Vent Plasma and repairs put it out.
        /// </summary>
        public int Burning;
        /// <summary>The ship that last set it on fire (-1: none, or its own reactor): a fire that finishes it is that ship's kill.</summary>
        public int BurnedBy = -1;
        /// <summary>
        /// Its shields do not come back while this is above 0; an enemy's guns do 1 less, and a ship of yours has an
        /// action fewer that turn (never less than 1). Drops by 1 at the start of each of its turns.
        /// </summary>
        public int Ionised;
        /// <summary>Hits it has taken in the turn being played: every hit after the first does +1 (focus fire).</summary>
        public int HitsTaken;
        /// <summary>How far it has moved this turn (an enemy: in its last move). Not at all: its guns reach a span further.</summary>
        public int MovedThisTurn;
        /// <summary>It moved its whole ring: +1 armor on every side until it next moves.</summary>
        public int Evading;
        /// <summary>The way its bow points right now: its guns bear from here.</summary>
        public int FacingNow => Heading;
        /// <summary>Enemy ships only: what they shoot with, and whether they want the target on their beam.</summary>
        public List<OpenWeapon> Weapons = new List<OpenWeapon>();
        public bool Broadsider;
        /// <summary>Enemy ships: turns until their missiles are ready again.</summary>
        public int Reload;
        /// <summary>Player ships: what the ship can do (from its hull and modules), and its action points.</summary>
        public List<OpenCard> Abilities = new List<OpenCard>();
        public int AP, MaxAP = 2;
        /// <summary>On Guard: fires at the first enemy that moves into its guns' arc, or shoots down a salvo aimed at it.</summary>
        public bool Guarding;
        /// <summary>Extra armor on every arc until its next turn (Brace, Hold the Line).</summary>
        public int BraceArmor;
        /// <summary>Extra damage on its next weapon (the Overcharge order, a veteran's Opening Salvo).</summary>
        public int Overcharge;
        /// <summary>How much of <see cref="Overcharge"/> is the Opening Salvo perk's.</summary>
        public int OpeningSalvo;
        /// <summary>How much of its shields and of its heat cap come from relics, and how much of its shields from Hardened Shields.</summary>
        public int ShieldsFromRelics, ShieldsFromPerk, HeatCapFromRelics;
        /// <summary>Player ships: actions more on the first turn (a veteran's Ready Crew).</summary>
        public int FirstTurnAP;
        /// <summary>Player ships: hull it mends at the start of each of your turns after the first (a relic).</summary>
        public int MendPerTurn;
        /// <summary>Extra armor on every side while it is below half its hull (a relic).</summary>
        public int LowHullArmor;
        /// <summary>The armor it has from <see cref="LowHullArmor"/> right now.</summary>
        public int LastDitch => Hull * 2 < MaxHull ? LowHullArmor : 0;
        /// <summary>Player ships: its veteran rank (0: not a ship of a run) and the ids of the perks it has taken, for the screen.</summary>
        public int Rank;
        public readonly List<string> PerkIds = new List<string>();
        /// <summary>Which ship of the run this is (index into <c>RunState.Ships</c>); -1 for any other.</summary>
        public int Slot = -1;
        /// <summary>A nemesis commander's ship.</summary>
        public bool IsCommander;
        /// <summary>A commander's quarry: the id of the ship of yours that hurt it most when you last met (-1: none). Its guns favour that ship (<see cref="OpenAi.QuarryBias"/>).</summary>
        public int HuntsId = -1;
        /// <summary>A rare variant (<see cref="Silence.Core.Run.FleetLog"/>): destroying it pays a bounty.</summary>
        public bool Rare;
        /// <summary>At or below this hull after the enemy has acted, it breaks off and leaves the field (0: fights on).</summary>
        public int FleesAtHull;
        /// <summary>Left the field alive (see <see cref="FleesAtHull"/>).</summary>
        public bool Escaped;
        /// <summary>Damage taken off every lance hit (a commander adapted to lances).</summary>
        public int LanceWard;
        /// <summary>A commander refitted with point defence: craft do this much less to it.</summary>
        public int CraftWard;
        /// <summary>Does nothing in its turns up to and including this one (its relay was boarded).</summary>
        public int StunnedThroughTurn;
        /// <summary>A ship with a <see cref="OpenWeapon.Charged"/> weapon: your turns until it may charge again (0: ready).</summary>
        public int ChargeWait;
        /// <summary>It has declared a charge this turn: it neither moves nor turns until its turn is over.</summary>
        public bool Charging;

        /// <summary>
        /// Small craft (darts, gunships): no facing and no helm. When its side's turn ends it flies up to <see cref="Move"/>
        /// toward its target and attacks with its first weapon from any side. Craft never decide a battle.
        /// </summary>
        public bool IsCraft;
        public int Move;
        /// <summary>An enemy carrier: craft it launches when its launchers have reloaded (see <see cref="Reload"/>), and turns between launches.</summary>
        public int Launches, LaunchEvery, LaunchWait;
        /// <summary>The enemy's declared aim for its next fire: a ship of yours (-1: none), and what with.</summary>
        public int IntentTargetId = -1;
        public string IntentText = "";

        public bool Alive => Hull > 0 && !Escaped;
    }

    /// <summary>Something that drifts on the field, blocks fire and wrecks whatever runs into it.</summary>
    public sealed class OpenRock
    {
        public string Name;
        public string Art;
        public Vec Pos;
        public int Radius;
        /// <summary>Scuttled cargo: scrap for the first of your ships to end a move beside it (0: plain rock or wreck).</summary>
        public int Scrap;
    }

    /// <summary>
    /// A nebula cloud: it blocks nothing, but every shot from or into it reaches less far. A spore cloud
    /// (<see cref="Spores"/> above 0) is laid by a Spore Pod: no line of fire passes into, out of or through it, and at the
    /// start of each of your turns every ship in it is Corroded that much more, for <see cref="Turns"/> turns.
    /// </summary>
    public sealed class OpenCloud
    {
        public Vec Pos;
        public int Radius;
        public int Spores, Turns;
        /// <summary>A fever cloud: every ship in it gains this much Heat as your turn begins.</summary>
        public int Heat;
    }

    /// <summary>A missile salvo in flight. It homes on its target each time its side's turn ends.</summary>
    public sealed class OpenMissile
    {
        public int Id;
        public OpenSide Side;
        public int SourceId, TargetId;
        public Vec Pos;
        public int Damage, Speed;
        public string Name;
        public string Source = "other";
        /// <summary>The launcher it came from, for what its warhead does (null: plain).</summary>
        public OpenWeapon Weapon;
        public bool Alive = true;
        /// <summary>A mine: it does not fly, and has no target.</summary>
        public bool Mine;
        /// <summary>A decoy (it sits like a mine but never goes off): turns it has left.</summary>
        public bool Decoy;
        public int Turns;
    }

    /// <summary>
    /// A ship's ability (it lives on the ship; <see cref="Cost"/> is action points) or a fleet order (the fleet's;
    /// <see cref="Cost"/> is command).
    /// </summary>
    public sealed class OpenCard
    {
        public int Id;
        // Identity and mark travel with the specific fitted copy, including duplicate weapons.
        public int ItemId = -1;
        public string ItemMark, LastUpgrade;
        /// <summary>Torn off by a Grapple Crane: it cannot be used until the crane is destroyed.</summary>
        public bool Stolen;
        /// <summary>Id of the card in the main game whose picture this borrows (as the ability's icon).</summary>
        public string Art;
        public string Name, Text;
        public int Cost, Heat, Amount;
        public OpenKind Kind;
        public CardType Type;
        public OpenWeapon Weapon;
        public int SourceId = -1;
        public OpenTarget Target;
        /// <summary>Turns it must rest after use (1 = not next turn), and turns still to wait. Orders and abilities alike.</summary>
        public int Cooldown, Wait;
        /// <summary>Repair: how far it reaches.</summary>
        public int Reach;
        public bool IsOrder;
        /// <summary>Ordinals (crew) the ability can spend for more: <see cref="ExpendBonus"/> damage, and past shields if <see cref="ExpendIgnoresShields"/>.</summary>
        public int ExpendCost, ExpendBonus;
        public bool ExpendIgnoresShields;
        /// <summary>Detonate: the Burning it leaves on every ship it catches.</summary>
        public int Stacks;
        /// <summary>Crew the ability always spends (a boarding torpedo's party), not an Expend choice.</summary>
        public int CrewCost;
        /// <summary>A passive system (<see cref="OpenKind.Passive"/>): which one, for <see cref="OpenBattle.Grant"/> to switch on.</summary>
        public string Passive;
        /// <summary>A cloud it leaves heats every ship in it by this much as your turn begins, in place of corroding it.</summary>
        public int CloudHeat;
    }

    public enum OpenEventKind { TurnStarted, Moved, Turned, Speed, Fired, Missed, Destroyed, Collision, Shields, Vented, Boost, Launched, MissileMoved, MissileLost, Over, Critical, Overheat, Escaped, Spawned, Intent, Pivoted, Burned, MineLaid, Blast, Comms, CrewPaid }

    public enum OpenLoss { Unknown, Hit, Burning, Collision, Overheat, Scuttled, Detonation }
    public enum OpenEffect { None, Breach, Engine, Weapon }

    public struct OpenEvent
    {
        public OpenEventKind Kind;
        // A consequence points to the exact Fired event, even across a chain, delayed impact or boss response.
        // One-based so zero on a default event means "no source hit".
        public int HitRef;
        public OpenLoss Loss;
        public OpenEffect Effect;
        public string DisabledGun;
        public bool CriticalMarker;
        // CrewPaid is emitted once at commit. Amount is the sum of the two costs.
        public int RequiredCrew, ExpendCrew, RemainingCrew;
        public int PlateBlocked;
        public int ShipId, TargetId;
        public Vec From, To;
        public int Amount, Absorbed, Armored;
        public OpenArc Arc;
        public Shot Shot;
        public string Text;
        /// <summary>Moved: the points the ship passed through (an arc when it turned on the way).</summary>
        public Vec[] Path;
        /// <summary>Fired: the hit was a missile arriving, not a gun.</summary>
        public bool Missile;
        /// <summary>Fired: a closed shield ring turned the hit.</summary>
        public bool Deflected;
        /// <summary>Fired: the shot came on from the ship struck just before (a rail shot going through, an arc jumping), not from the gun.</summary>
        public bool Chain;
        /// <summary>Fired: the range band it landed in (+1 point blank, -1 long) and the focus-fire bonus in it.</summary>
        public int Band, Focus;
        /// <summary>Fired: the kind of damage, for how the shot is drawn.</summary>
        public OpenDamage Type;
        /// <summary>Launched and missile hits: "seeker", "cluster" or "mine" (null: a plain salvo), for how it is drawn.</summary>
        public string Style;
    }

    /// <summary>What the player picks when playing a card: a target ship, or nothing.</summary>
    public struct OpenChoice
    {
        public int TargetId;
        /// <summary>Spend the ability's Ordinals for its stronger effect.</summary>
        public bool Expend;
        /// <summary>A graviton weapon pulls its target toward the firer instead of pushing it away.</summary>
        public bool Pull;
        public static OpenChoice None => new OpenChoice { TargetId = -1 };
        public static OpenChoice At(int targetId, bool expend = false) => new OpenChoice { TargetId = targetId, Expend = expend };
    }

    /// <summary>
    /// Prototype of battle without a grid. Ships stand on round bases anywhere on the plane, face one of 8
    /// headings and keep their speed: at the end of its side's turn every ship drifts Speed spans straight
    /// ahead. Guns need the target in arc, in range and in sight; wrecks and rocks block sight.
    /// Round: the player sets each ship's helm (free, within its limits), spends each ship's action points on its
    /// abilities and plays fleet orders with the fleet's command, then the player's ships drift; each enemy fires from where it sits (the position the player saw all turn), then turns,
    /// changes speed and drifts.
    /// </summary>
    public sealed partial class OpenBattle
    {
        /// <summary>Half the size of the field. Nothing may leave it.</summary>
        public int HalfWidth = 36000, HalfHeight = 22000;
        const int StepSize = 100;
        /// <summary>What each stack of Jammed takes off a gun's reach, and what a ship shoved into a rock takes.</summary>
        public const int JamReach = 3 * OpenMath.Span, ShoveRockDamage = 2;

        public readonly Pcg32 Rng;
        public readonly List<OpenShip> Ships = new List<OpenShip>();
        public readonly List<OpenRock> Rocks = new List<OpenRock>();
        /// <summary>The fleet's orders: every one is there every turn, paid with command, and rests after use (<see cref="OpenCard.Cooldown"/>).</summary>
        public readonly List<OpenCard> Orders = new List<OpenCard>();
        public readonly List<OpenEvent> Log = new List<OpenEvent>();
        /// <summary>Where each enemy turn begins in <see cref="Log"/> (everything before it in that round was yours), for the Log and the playback speed.</summary>
        public readonly List<int> TheirTurnsFrom = new List<int>();
        public readonly List<OpenMissile> Missiles = new List<OpenMissile>();
        public int Turn, Command, MaxCommand = 3;
        /// <summary>The enemy marked by Concentrate Fire, and how much more every hit on it does, until your next turn.</summary>
        /// <summary>The enemy last marked this turn: your craft fly at it. What a mark does is on the ship (<see cref="OpenShip.Marked"/>).</summary>
        public int MarkedId = -1;
        /// <summary>What a hit on a marked ship does more.</summary>
        public const int MarkBonus = 1;
        /// <summary>What your fleet's relics change in this fight.</summary>
        public readonly OpenPerks Perks = new OpenPerks();
        public OpenOutcome Outcome = OpenOutcome.Ongoing;
        /// <summary>Name shown over the table.</summary>
        public string Title = "";
        /// <summary>After this many turns neither side has won and both disengage (0: no limit).</summary>
        public int TurnLimit;
        /// <summary>The race: a fight that runs past <see cref="RaceTurn"/> moves both rivals on by <see cref="RaceDelay"/> (0: no such rule). A gate that reaches the turn limit ends the run.</summary>
        public int RaceTurn, RaceDelay, WithdrawalDelay;
        public bool IsGate;
        /// <summary>How the enemy came on (<c>FieldBattle.Setups</c>): "line", "pincer", "flank" or "crossing"; and the line that says so as the fight opens (empty for a line).</summary>
        public string Setup = "line", SetupLine = "";
        /// <summary>A nemesis commander's voice in the fight: who speaks, and its two lines (Comms events, each once).</summary>
        public string CommanderName = "", CommanderPortrait = "", BarkHurt = "", BarkDeath = "";
        bool saidHurt;

        /// <summary>The fleet's crew (Ordinals), spent by Expend; -1 when this fight does not track them. At 0 every order costs 1 more command.</summary>
        public int Ordinals = -1, OrdinalsExpended;
        /// <summary>What this fleet calls its crew ("Ordinals", "crew").</summary>
        public string CrewName = "Ordinals";
        /// <summary>Extra command on the first turn (relics, a hail).</summary>
        public int FirstTurnCommand;
        /// <summary>Ion storm: no ship's shields come back.</summary>
        public bool NoShieldRegen;
        /// <summary>Range bands: a gun inside a third of its range does +2 (point blank), past two thirds -1 (long). Missiles and craft have none.</summary>
        public bool RangeBands = true;
        /// <summary>Focus fire: every hit on a ship after the first in one turn does +1.</summary>
        public bool FocusFire = true;
        /// <summary>Momentum: a ship that has not moved reaches a span further; one that moved its whole ring has +1 armor.</summary>
        public bool Momentum = true;
        public const int BurnSpreadReach = 3 * OpenMath.Span;
        public const int PointBlankBonus = 2, LongPenalty = 1, FocusBonus = 1, SteadyReach = OpenMath.Span;
        public readonly List<OpenCloud> Clouds = new List<OpenCloud>();
        /// <summary>How much less far a shot reaches from or into a cloud.</summary>
        public int CloudRangePenalty = 3000;
        /// <summary>Damage the nemesis commander took, by source (see <see cref="OpenWeapon.Source"/>).</summary>
        public readonly Dictionary<string, int> CommanderDamage = new Dictionary<string, int>();
        /// <summary>Hull damage the nemesis commander took, by the run slot of the ship of yours that dealt it (its guns and salvoes; not craft).</summary>
        public readonly Dictionary<int, int> CommanderDamageBySlot = new Dictionary<int, int>();

        /// <summary>The run slot of the ship that did the commander the most hull damage (ties: the lower slot), or -1.</summary>
        public int CommanderQuarry()
        {
            int best = -1, most = 0;
            foreach (var kv in CommanderDamageBySlot)
                if (kv.Value > most || (kv.Value == most && most > 0 && kv.Key < best)) { most = kv.Value; best = kv.Key; }
            return best;
        }

        /// <summary>Hull damage in one hit that is a critical, the heat over the cap that strains the reactor, and what the strain costs.</summary>
        public const int CritThreshold = 5, StrainMargin = 4, StrainDamage = 6;

        /// <summary>Your craft in the hangar (-1: this fleet has none), and the templates both sides launch.</summary>
        public int Hangar = -1;
        public OpenShip PlayerCraft, EnemyCraft;

        /// <summary>
        /// Flak from a ship: the other side's salvoes within reach are shot down (nearest first, at most so many) and
        /// every craft of theirs there is hit. Returns how many things it hit.
        /// </summary>
        /// <summary>Extra damage a ship in synapse does.</summary>
        public int SynapseBonus = 1;

        /// <summary>Whether this side has a living Cantor: its ships live by synapse, and go Feral outside it. With the Cantor lost they are neither.</summary>
        public bool HasSynapse(OpenSide side) => Ships.Exists(s => s.Alive && s.Side == side && s.SynapseReach > 0);

        /// <summary>A ship of a Chorus side that is not in synapse (a Cantor never is Feral; craft are not ships).</summary>
        public bool IsFeral(OpenShip s) => s != null && s.Alive && !s.IsCraft && s.SynapseReach == 0 && HasSynapse(s.Side) && !InSynapse(s);

        /// <summary>The enemy a Feral ship's gun must fire at: the nearest it can hit now (ties by id), or null.</summary>
        public OpenShip FeralTarget(OpenShip src, OpenCard gun)
        {
            OpenShip best = null;
            long bestD = long.MaxValue;
            foreach (var t in Ships.ToArray())
            {
                if (!t.Alive || t.Side == src.Side || Aim(gun, src, OpenChoice.At(t.Id), out _) != null) continue;
                long d = OpenMath.Dist(src.Pos, t.Pos);
                if (d < bestD) { best = t; bestD = d; }
            }
            return best;
        }

        /// <summary>Whether a ship is within reach of a living Cantor of its own side (a Cantor is in its own synapse).</summary>
        public bool InSynapse(OpenShip ship) => InSynapseAfterMove(ship, null, default);

        /// <summary>Song coverage at a proposed endpoint, including other Cantors that stay put.</summary>
        public bool InSynapseAfterMove(OpenShip ship, OpenShip mover, Vec to)
        {
            if (ship == null || !ship.Alive) return false;
            Vec at = ship == mover ? to : ship.Pos;
            foreach (var s in Ships)
                if (s.Alive && s.Side == ship.Side && s.SynapseReach > 0
                    && OpenMath.Dist(s == mover ? to : s.Pos, at) <= s.SynapseReach) return true;
            return false;
        }

        public int Flak(OpenShip src, int reach, int damage, string name, int salvoes)
        {
            int down = 0;
            foreach (var m in Missiles.Where(m => m.Alive && m.Side != src.Side && OpenMath.Dist(m.Pos, src.Pos) <= reach)
                .OrderBy(m => OpenMath.Dist(m.Pos, src.Pos)).ThenBy(m => m.Id).Take(salvoes).ToArray())
            {
                m.Alive = false;
                down++;
                Log.Add(new OpenEvent { Kind = OpenEventKind.MissileLost, ShipId = m.SourceId, TargetId = m.TargetId, Amount = m.Id, From = m.Pos, To = m.Pos, Text = "shot down by " + src.Name });
            }
            foreach (var s in Ships.ToArray())
            {
                if (!s.Alive || !s.IsCraft || s.Side == src.Side || OpenMath.Dist(s.Pos, src.Pos) - s.Radius > reach) continue;
                down++;
                Hit(src.Pos, src.Id, damage, name, s, false, "guns");
            }
            return down;
        }

        /// <summary>An enemy picket's flak, as its turn begins: one salvo and every craft in reach. Says so only when it hits something.</summary>
        public void PicketFlak(OpenShip ship)
        {
            if (ship.FlakReach <= 0) return;
            int down = Flak(ship, ship.FlakReach, ship.FlakDamage, "Flak", 1);
            if (down > 0) Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = ship.Id, TargetId = -1, Amount = down, Text = $"FLAK  {down} HIT" });
        }

        /// <summary>A spotter marks the ship it has just declared it will fire on, then waits two turns.</summary>
        public void Spot(OpenShip ship, OpenShip target)
        {
            if (ship.Spotter <= 0 || target == null) return;
            if (ship.SpotWait > 0) { ship.SpotWait--; return; }
            target.Marked += ship.Spotter;
            ship.SpotWait = 2;
            Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = -1, Amount = target.Marked, Text = $"MARKED {target.Marked}" });
        }
        /// <summary>Craft of one side out on the field at once, and how close a craft must get to attack (edge to edge).</summary>
        public const int MaxCraftOut = 4, CraftReach = 1500;
        /// <summary>A sortie this turn: your craft fly half again as far and attack twice.</summary>
        public bool Sortie;
        int nextCard, nextMissile;

        public OpenBattle(ulong seed)
        {
            Rng = new Pcg32(seed);
        }

        // ------------------------------------------------------------ setup

        public OpenShip Add(OpenShip ship, int x, int y, int heading, int speed)
        {
            ship.Id = Ships.Count;
            Number(ship);
            ship.Pos = new Vec(x, y);
            ship.Heading = OpenMath.Norm(heading);
            ship.Speed = speed;
            if (ship.Side == OpenSide.Enemy && ship.HeatCap == 0 && !ship.IsCraft) ship.HeatCap = EnemyHeatCap(ship.MaxHull);
            Ships.Add(ship);
            return ship;
        }

        /// <summary>
        /// Every ship goes by its name on screen, so two of one name are told apart by a number: the first of a name
        /// keeps it until a second comes, then they are "Blade escort 1" and "Blade escort 2".
        /// </summary>
        void Number(OpenShip ship)
        {
            int count = 0;
            OpenShip plain = null;
            foreach (var o in Ships.ToArray())
            {
                if (o.Name == ship.Name) { plain = o; count++; }
                else if (o.Name.StartsWith(ship.Name + " ") && int.TryParse(o.Name.Substring(ship.Name.Length + 1), out _)) count++;
            }
            if (count == 0) return;
            if (plain != null) plain.Name += " 1";
            ship.Name += " " + (count + 1);
        }

        /// <summary>Add a fleet order: it is on the bar every turn.</summary>
        public OpenCard AddOrder(OpenCard card)
        {
            card.Id = nextCard++;
            card.IsOrder = true;
            card.SourceId = -1;
            Orders.Add(card);
            return card;
        }

        /// <summary>Give a ship an ability (from its hull or a module).</summary>
        public OpenCard Grant(OpenShip ship, OpenCard ability)
        {
            ability.Id = nextCard++;
            ability.SourceId = ship.Id;
            ship.Abilities.Add(ability);
            if (ability.Kind == OpenKind.Passive) Fit(ship, ability);
            return ability;
        }

        /// <summary>Switch a passive system on: what it gives the ship for the whole fight.</summary>
        void Fit(OpenShip ship, OpenCard system)
        {
            switch (system.Passive)
            {
                case "point_defence": ship.PointDefence = Math.Max(ship.PointDefence, system.Reach); break;
                case "reactive_armor": ship.Reactive = Math.Max(ship.Reactive, system.Amount); break;
                case "ablative_plating": ship.Ablative += system.Amount; ship.MaxHull += system.Amount; ship.Hull += system.Amount; break;
                case "heat_sink": ship.VentBonus += system.Amount; ship.ThermalWard += 1; break;
                case "shield_capacitor": ship.ShieldOver = Math.Max(ship.ShieldOver, system.Amount); break;
                case "damage_control": ship.DamageControl = true; break;
                case "targeting_computer": ship.NoLongPenalty = true; ship.PointBlankMore += system.Amount; break;
                case "jammer": ship.JammerRange = system.Reach; break;
                case "cold_running": ship.ColdRange = system.Reach; break;
                case "command_relay": ship.RelayReach = Math.Max(ship.RelayReach, system.Reach); break;
                case "magazine": ship.Magazine = true; break;
                case "hangar_extension": HangarBonus += system.Amount; break;
            }
        }

        /// <summary>The boss of this fight, if it is one (<see cref="Bosses"/>), and what it has declared for its next turn.</summary>
        public OpenBoss Boss;
        /// <summary>Scrap your ships have picked up from the table in this fight; it is yours if you win.</summary>
        public int Salvage;
        /// <summary>How close to a crate's edge a ship must end a move to take it.</summary>
        public const int CrateReach = 2 * OpenMath.Span;

        /// <summary>A ship of yours that has just moved takes any cargo crate it ended beside.</summary>
        void Collect(OpenShip ship)
        {
            for (int i = Rocks.Count - 1; i >= 0; i--)
            {
                var r = Rocks[i];
                if (r.Scrap <= 0 || OpenMath.Dist(r.Pos, ship.Pos) - r.Radius - ship.Radius > CrateReach) continue;
                Salvage += r.Scrap;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = ship.Id, TargetId = -1, Amount = r.Scrap, Text = $"SALVAGE +{r.Scrap}" });
                Rocks.RemoveAt(i);
            }
        }
        public readonly List<OpenTelegraph> Telegraphs = new List<OpenTelegraph>();

        /// <summary>Hull lost to something that is not a hit (the Well): straight through shields and armor.</summary>
        public void Crush(OpenShip s, int damage, string what)
        {
            if (s == null || !s.Alive || damage <= 0) return;
            int hull = Math.Min(s.Hull, damage);
            s.Hull -= hull;
            s.Ablative = Math.Max(0, s.Ablative - hull);
            Log.Add(new OpenEvent { Kind = OpenEventKind.Collision, ShipId = s.Id, TargetId = -1, Amount = hull, Text = what });
            if (!s.Alive) Destroy(s, OpenLoss.Collision);
        }

        /// <summary>A ship goes with the thing it was part of.</summary>
        public void Scuttle(OpenShip s)
        {
            if (s == null || !s.Alive) return;
            s.Hull = 0;
            Destroy(s, OpenLoss.Scuttled);
        }

        /// <summary>Craft a Hangar Extension adds to the bay for this fight (added when the battle starts; they do not go home).</summary>
        public int HangarBonus;

        public void Start()
        {
            if (Hangar >= 0) Hangar += HangarBonus;
            // a magazine: every missile and mine launcher aboard rests a turn less
            foreach (var s in Ships.ToArray())
                if (s.Magazine)
                    foreach (var a in s.Abilities)
                        if (a.Cooldown > 0 && a.Weapon != null && (a.Weapon.Missile || a.Kind == OpenKind.Mine)) a.Cooldown--;
            BeginPlayerTurn();
        }

        public OpenShip Get(int id) => id >= 0 && id < Ships.Count ? Ships[id] : null;

        public IEnumerable<OpenShip> Live(OpenSide side)
        {
            foreach (var s in Ships.ToArray())
                if (s.Alive && s.Side == side) yield return s;
        }

        // ------------------------------------------------------------ questions the view and the AI ask

        /// <summary>Can this ship hit that one with this gun, and if not, why not.</summary>
        public Shot Check(OpenShip from, OpenWeapon weapon, OpenShip target) => Check(from.Pos, from.Heading, weapon, target, Steady(from));

        /// <summary>Extra reach for a ship that has not moved this turn (an enemy: in its last move): steady guns.</summary>
        public int Steady(OpenShip ship) => (Momentum && ship.MovedThisTurn == 0 && !ship.IsCraft ? SteadyReach + (ship.Side == OpenSide.Player ? Perks.SteadyReach : 0) : 0) - Jam(ship);

        /// <summary>Reach a Jammed ship's guns lose: <see cref="JamReach"/> for each stack.</summary>
        public static int Jam(OpenShip ship) => ship.Jammed * JamReach;

        /// <summary>Which band a shot falls in: +1 inside a third of the gun's range, -1 past two thirds, else 0.</summary>
        public static int BandOf(OpenWeapon weapon, Vec from, OpenShip target)
        {
            if (weapon == null || weapon.Missile || weapon.Range <= 0) return 0;
            long d = Math.Max(0, OpenMath.Dist(from, target.Pos) - target.Radius);
            return d * 3 < weapon.Range ? 1 : d * 3 > weapon.Range * 2L ? -1 : 0;
        }

        /// <summary>
        /// Can this ship hit that one now, in its own turn? A ship of yours fires from where it is and the way it faces
        /// now: a move or turn made this turn has already happened, so it changes what the ship can hit.
        /// </summary>
        public Shot CheckNow(OpenShip from, OpenWeapon weapon, OpenShip target)
            => Check(from.Pos, from.FacingNow, weapon, target, Steady(from));

        // A straight salvo can be launched into a rock, but is not a clear shot. Seekers steer around it.
        bool ClearSalvo(Vec pos, OpenWeapon w, OpenShip target)
            => !w.Missile || w.Seeker || Sight(pos, target.Pos) == null;

        public bool ClearShotNow(OpenShip ship, OpenCard gun, OpenShip target)
            => gun.Kind == OpenKind.Fire && target.Alive && target.Side == OpenSide.Enemy
                && WhyNot(ship, gun) == null && CheckNow(ship, gun.Weapon, target) == Shot.Clear
                && ClearSalvo(ship.Pos, gun.Weapon, target) && (!ship.Feral || FeralTarget(ship, gun) == target);

        public OpenCard ReadyGun(OpenShip ship)
        {
            foreach (var gun in ship.Abilities)
                if (gun.Kind == OpenKind.Fire && Ships.Any(t => ClearShotNow(ship, gun, t))) return gun;
            return null;
        }

        /// <summary>Count usable weapons, not targets. Moving loses steady reach but keeps jamming.
        /// The caller supplies AP after paying for any Burns. No action or simulation is run.</summary>
        public int GunsAfterMove(OpenShip ship, Vec to, int facing, int actionsLeft)
        {
            int count = 0;
            foreach (var gun in ship.Abilities)
            {
                if (gun.Kind != OpenKind.Fire || gun.Cost > actionsLeft || WhyNot(ship, gun) != null) continue;
                foreach (var t in Ships)
                {
                    if (!t.Alive || t.Side != OpenSide.Enemy) continue;
                    if (Check(to, facing, gun.Weapon, t, -Jam(ship)) != Shot.Clear || !ClearSalvo(to, gun.Weapon, t)) continue;
                    count++;
                    break;
                }
            }
            return count;
        }

        public Shot Check(Vec pos, int heading, OpenWeapon weapon, OpenShip target, int steady = 0)
        {
            // a jammer hides it from guns far off; a cold ship from everything far off
            int off = OpenMath.Dist(pos, target.Pos) - target.Radius;
            if (target.JammerRange > 0 && !weapon.Missile && off > target.JammerRange) return Shot.OutOfRange;
            if (target.ColdRange > 0 && target.Heat == 0 && off > target.ColdRange) return Shot.OutOfRange;
            if (weapon.Missile) return OpenMath.Dist(pos, target.Pos) - target.Radius > weapon.Range ? Shot.OutOfRange : Shot.Clear;
            if (weapon.MinRange > 0 && off < weapon.MinRange) return Shot.OutOfRange;
            if (!weapon.Bears(OpenMath.ArcOf(pos, heading, target.Pos))) return Shot.OutOfArc;
            if (OpenMath.Dist(pos, target.Pos) - target.Radius > Math.Max(OpenMath.Span, Reach(weapon, pos, target.Pos) + steady)) return Shot.OutOfRange; // jammed guns still reach a span
            return weapon.Indirect || Clear(pos, target.Pos) ? Shot.Clear : Shot.Blocked;
        }

        /// <summary>How far a gun reaches between two points: less if either end is in a cloud.</summary>
        public int Reach(OpenWeapon weapon, Vec from, Vec to)
            => Math.Max(OpenMath.Span, weapon.Range - (InCloud(from) || InCloud(to) ? CloudRangePenalty : 0));

        public bool InCloud(Vec p)
        {
            foreach (var c in Clouds)
                if (c.Spores == 0 && OpenMath.Dist(p, c.Pos) <= c.Radius) return true;
            return false;
        }

        /// <summary>The spore cloud a line of fire runs into, out of or through, or null.</summary>
        public OpenCloud Veil(Vec from, Vec to)
        {
            foreach (var c in Clouds)
                if (c.Spores > 0 && OpenMath.SegmentHits(from, to, c.Pos, c.Radius)) return c;
            return null;
        }

        /// <summary>No rock and no spore cloud between two points.</summary>
        public bool Clear(Vec from, Vec to) => Sight(from, to) == null && Veil(from, to) == null;

        /// <summary>What a fleet order costs now: one more command when the crew is gone.</summary>
        public int CostOf(OpenCard order) => order.Cost + (Ordinals == 0 ? 1 : 0);

        /// <summary>The rock between two points, or null when the line is clear.</summary>
        public OpenRock Sight(Vec from, Vec to)
        {
            foreach (var r in Rocks)
                if (OpenMath.SegmentHits(from, to, r.Pos, r.Radius)) return r;
            return null;
        }

        /// <summary>Where a ship ends up moving a distance straight along a heading: it stops short of anything in the way.</summary>
        public Vec Trace(OpenShip ship, int heading, int distance, out Stop stop) => Trace(ship, heading, heading, distance, out stop);

        /// <summary>
        /// Where a ship ends up moving a distance while it comes round from one heading to another: an arc, in
        /// equal pieces of 15 degrees each, so a turned ship sweeps onto its new course rather than pivoting. It
        /// stops short of the edge, a wreck or an enemy in the way. Ships of its own side, and craft, it passes by; it
        /// only may not end on one, and then it holds at the last clear point of its course. <paramref name="path"/>, if given, gets the corners of the arc.
        /// </summary>
        public Vec Trace(OpenShip ship, int fromHeading, int toHeading, int distance, out Stop stop, List<Vec> path = null)
            => TraceFrom(ship, ship.Pos, fromHeading, toHeading, distance, out stop, path);

        /// <summary>As <see cref="Trace(OpenShip, int, int, int, out Stop, List{Vec})"/>, as if the ship started somewhere else (to look a turn ahead).</summary>
        public Vec TraceFrom(OpenShip ship, Vec origin, int fromHeading, int toHeading, int distance, out Stop stop, List<Vec> path = null)
            => Sweep(ship, origin, fromHeading, toHeading, distance, null, out stop, path);

        /// <summary><paramref name="moved"/>: where the ships before this one will have gone by the time it moves (null: all are where they are).</summary>
        Vec Sweep(OpenShip ship, Vec origin, int fromHeading, int toHeading, int distance, Vec[] moved, out Stop stop, List<Vec> path)
        {
            stop = Stop.None;
            var at = origin;
            var clear = origin; // the last point clear of friends, and how much of the path leads to it
            int clearPath = 1;
            path?.Add(at);
            if (distance <= 0) return at;
            int turn = OpenMath.Diff(fromHeading, toHeading);
            int pieces = Math.Max(1, Math.Abs(turn) / 15);
            for (int i = 0; i < pieces && stop == Stop.None; i++)
            {
                int len = distance * (i + 1) / pieces - distance * i / pieces;
                // the heading at the middle of this piece, on the 15 degree table
                int mid = turn * (2 * i + 1) / (2 * pieces);
                int h = OpenMath.Norm(fromHeading + (mid >= 0 ? (mid + 7) / 15 : (mid - 7) / 15) * 15);
                var start = at;
                for (int d = Math.Min(StepSize, len); d > 0; d = d == len ? 0 : Math.Min(d + StepSize, len))
                {
                    var next = OpenMath.Step(start, h, d);
                    stop = Blocked(ship, next);
                    if (stop != Stop.None) break;
                    at = next;
                    if (Crowded(ship, at, moved)) continue;
                    clear = at;
                    clearPath = path?.Count ?? 0;
                }
                path?.Add(at);
            }
            if (clear == at) return at;
            if (stop == Stop.None) stop = Stop.Held;
            if (path != null)
            {
                path.RemoveRange(clearPath, path.Count - clearPath);
                path.Add(clear);
            }
            return clear;
        }

        Stop Blocked(OpenShip ship, Vec at)
        {
            if (Math.Abs(at.X) + ship.Radius > HalfWidth || Math.Abs(at.Y) + ship.Radius > HalfHeight) return Stop.Edge;
            foreach (var r in Rocks)
                if (OpenMath.Dist(at, r.Pos) < ship.Radius + r.Radius) return Stop.Wreck;
            foreach (var o in Ships.ToArray())
                if (o != ship && o.Alive && !Passes(ship, o) && OpenMath.Dist(at, o.Pos) < ship.Radius + o.Radius) return Stop.Ship;
            return Stop.None;
        }

        /// <summary>Ships of one side pass each other by, and craft get out of anyone's way; only enemies bar the course.</summary>
        static bool Passes(OpenShip ship, OpenShip other) => other.Side == ship.Side || other.IsCraft;

        /// <summary>Would the ship's base here overlap one it may pass but not end on?</summary>
        bool Crowded(OpenShip ship, Vec at, Vec[] moved)
        {
            foreach (var o in Ships.ToArray())
                if (o != ship && o.Alive && Passes(ship, o) && OpenMath.Dist(at, moved != null && o.Id < moved.Length ? moved[o.Id] : o.Pos) < ship.Radius + o.Radius) return true;
            return false;
        }

        /// <summary>Where the ship will be after it drifts at the end of its side's turn.</summary>
        public Vec DriftEnd(OpenShip ship, out Stop stop) => Course(ship, ship.Heading, ship.Speed, out stop);

        /// <summary>The heading a ship's course sweeps from: the one it began the turn on, but from a standstill it pivots first.</summary>
        static int SweepFrom(OpenShip ship, int heading) => ship.FromRest ? heading : ship.StartHeading;

        /// <summary>
        /// Where a course (a heading and speed for this turn) takes a ship when its side moves. A side's ships move one
        /// after another, so those before it are counted where their own courses take them.
        /// </summary>
        public Vec Course(OpenShip ship, int heading, int speed, out Stop stop, List<Vec> path = null)
        {
            var moved = new Vec[ship.Id];
            for (int i = 0; i < ship.Id; i++)
            {
                var o = Ships[i];
                moved[i] = !o.Alive || o.IsCraft || o.Side != ship.Side ? o.Pos
                    : Sweep(o, o.Pos, SweepFrom(o, o.Heading), o.Heading, o.Speed * OpenMath.Span, moved, out _, null);
            }
            return Sweep(ship, ship.Pos, SweepFrom(ship, heading), heading, speed * OpenMath.Span, moved, out stop, path);
        }

        /// <summary>
        /// How far from the way it faces the helm may turn a ship at a given speed: one point less at top
        /// speed. A ship that began the turn stopped turns to any heading, and may get under way on it at once, so no
        /// ship is ever pinned against what stopped it.
        /// </summary>
        public int HelmTurn(OpenShip ship, int speed)
            => ship.FromRest || ship.StartSpeed == 0 && speed == 0 ? 180
            : Math.Min(180, Math.Max(0, ship.Agility - (speed >= ship.MaxSpeed ? OpenMath.HeadingStep : 0)));

        /// <summary>How far the helm may change speed in one turn, either way.</summary>
        public const int SpeedStep = 2;

        /// <summary>Slowest and fastest the helm may set this turn: <see cref="SpeedStep"/> either way from the starting speed.</summary>
        public int HelmMin(OpenShip ship) => Math.Max(0, ship.StartSpeed - SpeedStep);
        public int HelmMax(OpenShip ship) => Math.Min(ship.MaxSpeed, ship.StartSpeed + SpeedStep);

        /// <summary>How far a ship of yours may move in a turn: a span for each point of its speed.</summary>
        public static int MoveRange(OpenShip ship) => FullRing(ship) / (ship.Snared > 0 ? 2 : 1);

        /// <summary>What an Interdictor takes off the move of an enemy near it.</summary>
        public const int InterdictDrag = 2 * OpenMath.Span;

        /// <summary>How far a ship may move this turn as things stand: its ring, less the drag of an enemy Interdictor in reach (never under a span).</summary>
        public int Ring(OpenShip ship)
        {
            int ring = MoveRange(ship);
            foreach (var o in Ships.ToArray())
                if (o.Alive && o.Side != ship.Side && o.Interdict > 0 && OpenMath.Dist(o.Pos, ship.Pos) - ship.Radius <= o.Interdict)
                    return ring <= OpenMath.Span ? ring : Math.Max(OpenMath.Span, ring - InterdictDrag);
            return ring;
        }

        /// <summary>A ship's whole ring, snared or not: what it must move to earn Evading.</summary>
        public static int FullRing(OpenShip ship) => ship.MaxSpeed * OpenMath.Span;

        /// <summary>How far a ship of yours may turn from the way it last moved (or faced as the turn began).</summary>
        public static int FaceLimit(OpenShip ship) => Math.Min(180, ship.Agility + ship.FaceBonus);

        /// <summary>
        /// Move a ship of yours now, in a straight line, to a point no further than it has left to move this turn
        /// (it may move more than once, until that is spent). It ends facing the way it went, to the nearest of eight
        /// headings, and may then turn within <see cref="FaceLimit"/> of that (<see cref="Face"/>).
        /// Returns null on success, otherwise why not (nothing changes).
        /// </summary>
        public string MoveTo(int shipId, Vec to)
        {
            var ship = Get(shipId);
            if (Outcome != OpenOutcome.Ongoing) return "The battle is over.";
            if (ship == null || !ship.Alive || ship.Side != OpenSide.Player || ship.IsCraft) return "Not your ship.";
            int dist = OpenMath.Dist(ship.Pos, to);
            if (dist == 0) return "It is already there.";
            if (dist > ship.MoveLeft)
                return ship.MoveLeft <= 0 ? $"{ship.Name} has moved as far as it can this turn." : $"{ship.Name} can move {ship.MoveLeft / 1000.0:0.#} more spans this turn.";
            var stop = PathTo(ship, ship.Pos, to);
            if (stop != Stop.None)
                return stop == Stop.Edge ? "That is off the field." : stop == Stop.Wreck ? "Wreckage is in the way." : stop == Stop.Ship ? "An enemy ship is in the way."
                    : stop == Stop.Tether ? $"{ship.Name} is Tethered to the {Get(ship.TetheredBy).Name}: it cannot move further from it." : "Another of your ships is there.";
            var from = ship.Pos;
            undo.Add(new MoveRecord { ShipId = ship.Id, Pos = from, MoveLeft = ship.MoveLeft, MovedThisTurn = ship.MovedThisTurn, StartHeading = ship.StartHeading, Heading = ship.Heading });
            int logAt = Log.Count;
            ship.Pos = to;
            ship.MoveLeft -= dist;
            ship.MovedThisTurn += dist;
            Log.Add(new OpenEvent { Kind = OpenEventKind.Moved, ShipId = ship.Id, TargetId = -1, From = from, To = to, Path = new[] { from, to } });
            ship.StartHeading = OpenMath.Bearing(from, to);
            SetHeading(ship, ship.StartHeading);
            Collect(ship);
            if (CheckMines(ship, from, to)) CheckOver();
            // a move that picked something up or set something off has happened for good
            for (int i = logAt; i < Log.Count; i++)
                if (Log[i].Kind != OpenEventKind.Moved && Log[i].Kind != OpenEventKind.Turned) { undo.Clear(); break; }
            return null;
        }

        /// <summary>Where a ship of yours was before one of this turn's moves, so the move can be taken back.</summary>
        struct MoveRecord { public int ShipId, MoveLeft, MovedThisTurn, StartHeading, Heading; public Vec Pos; }
        readonly List<MoveRecord> undo = new List<MoveRecord>();

        /// <summary>
        /// Can the last move be taken back? Moves (and the turns after them) can, newest first, until any ship acts,
        /// the turn ends, or a move picks up salvage or sets off a mine. Nothing has reacted to them yet, so taking
        /// one back gives nothing away.
        /// </summary>
        public bool CanUndo => undo.Count > 0 && Outcome == OpenOutcome.Ongoing;

        /// <summary>The ship whose move <see cref="UndoMove"/> would take back, or -1.</summary>
        public int UndoShip => CanUndo ? undo[undo.Count - 1].ShipId : -1;

        /// <summary>Take back the last move: the ship goes back where it was, facing as it did, with its move restored. Null on success, otherwise why not.</summary>
        public string UndoMove()
        {
            if (!CanUndo) return "There is no move to take back.";
            var rec = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            var ship = Get(rec.ShipId);
            if (ship == null || !ship.Alive) { undo.Clear(); return "There is no move to take back."; }
            var from = ship.Pos;
            ship.Pos = rec.Pos;
            ship.MoveLeft = rec.MoveLeft;
            ship.MovedThisTurn = rec.MovedThisTurn;
            ship.StartHeading = rec.StartHeading;
            Log.Add(new OpenEvent { Kind = OpenEventKind.Moved, ShipId = ship.Id, TargetId = -1, From = from, To = rec.Pos, Path = new[] { from, rec.Pos }, Text = "UNDO" });
            SetHeading(ship, rec.Heading);
            return null;
        }

        /// <summary>
        /// An enemy ship's move, by the rules your ships move by: a straight line to a point in its ring (the caller
        /// has checked <see cref="PathTo"/>). It turns to face afterwards, with the rest of its fleet.
        /// </summary>
        public void EnemyMove(OpenShip ship, Vec to)
        {
            var from = ship.Pos;
            ship.Speed = 0;
            // momentum: holding still steadies its guns for its next shots; a whole ring makes it harder to hit
            ship.MovedThisTurn = OpenMath.Dist(from, to);
            ship.Evading = Momentum && ship.MovedThisTurn > 0 && ship.MovedThisTurn >= FullRing(ship) - OpenMath.Span / 2 ? 1 : 0;
            if (to == from) return;
            ship.Pos = to;
            Log.Add(new OpenEvent { Kind = OpenEventKind.Moved, ShipId = ship.Id, TargetId = -1, From = from, To = to, Path = new[] { from, to } });
            CheckMines(ship, from, to);
        }

        /// <summary>
        /// Whether a straight move is clear: the edge, wrecks and enemy ships may not be crossed, and it may not end on a
        /// ship of its own side (<see cref="Stop.Held"/>). Stop.None when it is clear.
        /// </summary>
        public Stop PathTo(OpenShip ship, Vec from, Vec to)
        {
            int dist = OpenMath.Dist(from, to);
            for (int d = Math.Min(StepSize, dist); d > 0; d = d == dist ? 0 : Math.Min(d + StepSize, dist))
            {
                var stop = Blocked(ship, OpenMath.Toward(from, to, d));
                if (stop != Stop.None) return stop;
            }
            return Crowded(ship, to, null) ? Stop.Held : TetherHolds(ship, from, to) ? Stop.Tether : Stop.None;
        }

        /// <summary>Would a tether stop this move? Only one that ends past the line's length and further from the holder than it began.</summary>
        public bool TetherHolds(OpenShip ship, Vec from, Vec to)
        {
            var by = ship.Tethered > 0 ? Get(ship.TetheredBy) : null;
            if (by == null || !by.Alive) return false;
            int d = OpenMath.Dist(to, by.Pos);
            return d > ship.TetherLength && d > OpenMath.Dist(from, by.Pos);
        }

        /// <summary>
        /// Tether a ship to another for some of its turns: the line is as long as they are apart now plus a span for
        /// each turn. A longer hold replaces a shorter one.
        /// </summary>
        public void Tether(OpenShip by, OpenShip target, int turns)
        {
            if (by == null || target == null || !target.Alive || target.IsCraft || turns <= 0 || (target.Tethered >= turns && Get(target.TetheredBy)?.Alive == true)) return;
            if (target.Anchored) return;
            if (target.Side == OpenSide.Player && Perks.Has("anchor_stone"))
            {
                Activate("anchor_stone", target, 0, true);
                return;
            }
            target.Tethered = turns;
            target.TetheredBy = by.Id;
            target.TetherLength = OpenMath.Dist(by.Pos, target.Pos) + turns * OpenMath.Span;
            Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = by.Id, Amount = turns, Text = $"TETHERED {turns}" });
            Replan(target);
        }

        /// <summary>Jam a ship's guns: each stack takes <see cref="JamReach"/> off their reach. More jamming adds to it.</summary>
        public void Jam(OpenShip target, int stacks)
        {
            if (target == null || !target.Alive || target.IsCraft || stacks <= 0) return;
            target.Jammed += stacks;
            Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = -1, Amount = target.Jammed, Text = $"JAMMED {target.Jammed}" });
        }

        /// <summary>Silence a ship for some of its turns: it can only move and fire. The longer of two silences stands.</summary>
        public void Silence(OpenShip target, int turns)
        {
            if (target == null || !target.Alive || target.IsCraft || turns <= target.Silenced) return;
            target.Silenced = turns;
            target.Guarding = false;
            Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = -1, Amount = turns, Text = "SILENCED" });
        }

        /// <summary>
        /// Shove a ship straight away from a point (or toward it: <paramref name="pull"/>), at once and whatever it has
        /// left to move. It stops short of the edge, a rock or a ship in its way; shoved into a rock it takes
        /// <see cref="ShoveRockDamage"/>, through shields and armor. A pull stops short of the point. Returns how far it went.
        /// </summary>
        public int Shove(Vec from, OpenShip target, int distance, bool pull = false, int rockDamage = ShoveRockDamage)
        {
            if (target == null || !target.Alive || target.IsCraft || distance <= 0 || from == target.Pos) return 0;
            if (target.Anchored) return 0;
            if (target.Side == OpenSide.Player && Perks.Has("anchor_stone"))
            {
                Activate("anchor_stone", target, 0, true);
                return 0;
            }
            if (pull) distance = Math.Min(distance, Math.Max(0, OpenMath.Dist(from, target.Pos) - target.Radius - OpenMath.Span));
            if (distance <= 0) return 0;
            var start = target.Pos;
            int apart = OpenMath.Dist(from, start);
            int sign = pull ? -1 : 1;
            var end = new Vec(start.X + (int)((long)(start.X - from.X) * sign * distance / apart), start.Y + (int)((long)(start.Y - from.Y) * sign * distance / apart));
            // step by step along the line: it stops at the first thing in its way, and may pass a friend but not rest on one
            var to = start;
            var stop = Stop.None;
            for (int d = Math.Min(StepSize, distance); d > 0; d = d == distance ? 0 : Math.Min(d + StepSize, distance))
            {
                var next = OpenMath.Toward(start, end, d);
                stop = Blocked(target, next);
                // a shoved ship does not slip past its own side as a ship under way does: any ship stops it (craft get out of the way)
                if (stop == Stop.None && Ships.Exists(o => o != target && o.Alive && !o.IsCraft && OpenMath.Dist(next, o.Pos) < target.Radius + o.Radius)) stop = Stop.Ship;
                if (stop != Stop.None) break;
                if (!Crowded(target, next, null)) to = next;
            }
            target.Pos = to;
            if (to != start) Log.Add(new OpenEvent { Kind = OpenEventKind.Moved, ShipId = target.Id, TargetId = -1, From = start, To = to, Path = new[] { start, to }, Text = "SHOVED" });
            if (to != start) CheckMines(target, start, to);
            if (target.Alive && stop == Stop.Wreck)
            {
                int damage = Math.Min(target.Hull, rockDamage);
                target.Hull -= damage;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Collision, ShipId = target.Id, TargetId = -1, Amount = damage, Text = "a rock" });
                if (!target.Alive) Destroy(target, OpenLoss.Collision);
            }
            if (target.Alive) Replan(target);
            return OpenMath.Dist(start, to);
        }

        /// <summary>An enemy that was shoved or tethered in your turn declares its move afresh, so what you see is what it will do.</summary>
        void Replan(OpenShip s)
        {
            if (s.Alive && s.Side == OpenSide.Enemy && !s.IsCraft && Outcome == OpenOutcome.Ongoing && Turn > 0) OpenAi.PlanMove(this, s);
        }

        /// <summary>
        /// Turn a ship of yours to face one of eight headings, now: free, as often as you like, within
        /// <see cref="FaceLimit"/> of the way it last moved. Returns null on success, otherwise why not.
        /// </summary>
        public string Face(int shipId, int heading)
        {
            var ship = Get(shipId);
            if (Outcome != OpenOutcome.Ongoing) return "The battle is over.";
            if (ship == null || !ship.Alive || ship.Side != OpenSide.Player) return "Not your ship.";
            heading = OpenMath.Norm(heading);
            if (heading % OpenMath.HeadingStep != 0) return "Ships face one of eight headings.";
            int limit = FaceLimit(ship);
            if (Math.Abs(OpenMath.Diff(ship.StartHeading, heading)) > limit)
                return limit == 0 ? $"{ship.Name} cannot turn this turn." : $"{ship.Name} can turn {limit} deg from the way it went.";
            SetHeading(ship, heading);
            return null;
        }

        /// <summary>Null when a fleet order can be played (before picking a target), otherwise why not.</summary>
        public string WhyNot(OpenCard card)
        {
            if (Outcome != OpenOutcome.Ongoing) return "The battle is over.";
            if (!Orders.Contains(card)) return "Not one of the fleet's orders.";
            var flag = Flag();
            if (flag != null && flag.Silenced > 0) return $"{flag.Name} is Silenced: the fleet gives no orders this turn.";
            if (card.Wait > 0) return card.Wait == 1 && card.Cooldown == 0 ? $"{card.Name} has been given this turn." : $"{card.Name} is ready in {card.Wait} turn{(card.Wait > 1 ? "s" : "")}.";
            if (CostOf(card) > Command) return "Not enough command.";
            return null;
        }

        /// <summary>Null when a ship can use one of its abilities (before picking a target), otherwise why not.</summary>
        public string WhyNot(OpenShip ship, OpenCard ability)
        {
            if (Outcome != OpenOutcome.Ongoing) return "The battle is over.";
            if (ship == null || !ship.Alive || ship.Side != OpenSide.Player || !ship.Abilities.Contains(ability)) return "Not that ship's.";
            if (ability.Kind == OpenKind.Passive) return $"{ability.Name} is always on.";
            if (ability.Stolen) return $"The Grapple Crane has taken {ability.Name}. Destroy the crane to get it back.";
            if (ability.CrewCost > 0 && ability.CrewCost > Ordinals) return $"Needs {ability.CrewCost} {CrewName}.";
            if (ship.Silenced > 0 && ability.Kind != OpenKind.Fire) return $"{ship.Name} is Silenced: it can only move and fire this turn.";
            if (ability.Kind == OpenKind.Fire && ability.Weapon != null && ability.Weapon.Disabled > 0)
                return $"{ability.Name} is knocked out: ready in {ability.Weapon.Disabled} turn{(ability.Weapon.Disabled > 1 ? "s" : "")}.";
            if (ability.Wait > 0)
                return ability.Wait == 1 && ability.Cooldown == 0 ? $"{ability.Name} has {(ability.Kind == OpenKind.Fire ? "fired" : "been used")} this turn." : $"{ability.Name} is ready in {ability.Wait} turn{(ability.Wait > 1 ? "s" : "")}.";
            if (ship.AP < Math.Max(1, ability.Cost) && ability.Kind == OpenKind.Guard) return $"{ship.Name} has no actions left.";
            if (ship.AP < ability.Cost) return $"{ship.Name} needs {ability.Cost} actions, has {ship.AP}.";
            if (ability.Kind == OpenKind.Guard && ship.Guarding) return "Already on guard.";
            if (ability.Kind == OpenKind.Launch)
            {
                if (Hangar <= 0 || PlayerCraft == null) return "The hangar is empty.";
                if (CraftOut(OpenSide.Player) >= MaxCraftOut) return $"{MaxCraftOut} craft are already out.";
            }
            return null;
        }

        /// <summary>Play a fleet order. Returns null on success, otherwise why it was refused (nothing changes).</summary>
        public string Play(int cardId, OpenChoice choice)
        {
            var card = Orders.Find(c => c.Id == cardId);
            if (card == null) return "Not one of the fleet's orders.";
            string why = WhyNot(card) ?? Aim(card, null, choice, out _);
            if (why != null) return why;
            undo.Clear();
            Command -= CostOf(card);
            card.Wait = card.Cooldown + 1; // once a turn, and then it rests

            Apply(card, card.Target == OpenTarget.Ally ? Get(choice.TargetId) : Flag(), choice);
            CheckOver();
            return null;
        }

        /// <summary>A ship uses one of its abilities. Returns null on success, otherwise why it was refused (nothing changes).</summary>
        public string Use(int shipId, OpenCard ability, OpenChoice choice)
        {
            var ship = Get(shipId);
            string why = WhyNot(ship, ability) ?? Aim(ability, ship, choice, out _);
            if (why == null && ship.Feral && ability.Kind == OpenKind.Fire && ability.Target == OpenTarget.Enemy)
            {
                var t = FeralTarget(ship, ability);
                if (t != null && t.Id != choice.TargetId) why = $"{ship.Name} is Feral: it fires at the nearest enemy it can hit, the {t.Name}.";
            }
            if (why == null && choice.Expend)
            {
                if (ability.ExpendCost <= 0) why = $"{ability.Name} has nothing to expend.";
                else if (Ordinals < ability.CrewCost + ability.ExpendCost) why = $"Needs {ability.CrewCost + ability.ExpendCost} {CrewName}.";
            }
            if (why != null) return why;
            undo.Clear();
            if (choice.Expend)
            {
                Ordinals -= ability.ExpendCost;
                OrdinalsExpended += ability.ExpendCost;
            }
            if (ability.CrewCost > 0) Ordinals -= ability.CrewCost;
            OrdinalsExpended += ability.CrewCost;
            int spent = choice.Expend ? ability.ExpendCost : 0;
            if (spent + ability.CrewCost > 0)
                Log.Add(new OpenEvent
                {
                    Kind = OpenEventKind.CrewPaid, ShipId = ship.Id, TargetId = choice.TargetId, Text = ability.Name,
                    Amount = spent + ability.CrewCost, RequiredCrew = ability.CrewCost, ExpendCrew = spent, RemainingCrew = Ordinals
                });
            ship.AP -= ability.Kind == OpenKind.Guard ? ship.AP : ability.Cost;
            if (ability.Kind == OpenKind.Fire) ship.FiredThisTurn = true;
            ship.Heat += HeatCost(ability);
            if (ability.Cooldown > 0) ability.Wait = ability.Cooldown + 1;
            else if (ability.Kind == OpenKind.Fire || ability.Kind == OpenKind.Turn || (ability.Kind == OpenKind.Burn && ability.Cost == 0)) ability.Wait = 1; // each weapon fires, and each turn ability turns, once a turn
            Apply(ability, ship, choice);
            CheckOver();
            return null;
        }

        OpenShip Flag()
        {
            foreach (var s in Ships.ToArray())
                if (s.Alive && s.Side == OpenSide.Player && s.Flagship) return s;
            foreach (var s in Ships.ToArray())
                if (s.Alive && s.Side == OpenSide.Player) return s;
            return null;
        }

        /// <summary>Is the choice a fit target for this ability or order? Null if so; the target ship comes back in <paramref name="target"/>.</summary>
        public string Aim(OpenCard c, OpenShip src, OpenChoice choice, out OpenShip target)
        {
            target = Get(choice.TargetId);
            switch (c.Target)
            {
                case OpenTarget.Enemy:
                    if (target == null || !target.Alive || target.Side != OpenSide.Enemy) return "Pick an enemy ship.";
                    if (c.Kind == OpenKind.Fire && c.Weapon.MinRange > 0 && !c.Weapon.Missile && OpenMath.Dist(src.Pos, target.Pos) - target.Radius < c.Weapon.MinRange) return $"Too close: it cannot fire within {c.Weapon.MinRange / 1000} spans.";
                    if (c.Kind == OpenKind.Spores && OpenMath.Dist(src.Pos, target.Pos) - target.Radius > c.Reach) return "Out of range.";
                    if (c.Kind == OpenKind.Fire)
                    {
                        var shot = CheckNow(src, c.Weapon, target);
                        if (shot == Shot.OutOfArc) return "Not in arc.";
                        if (shot == Shot.OutOfRange) return "Out of range.";
                        if (shot == Shot.Blocked) return "No line of sight.";
                    }
                    return null;
                case OpenTarget.Ally:
                    if (target == null || !target.Alive || target.Side != OpenSide.Player) return "Pick one of your ships.";
                    if (c.Kind == OpenKind.Detonate && target != src) return $"Click the {src.Name} itself to set it off.";
                    return null;
                default:
                    return null;
            }
        }

        /// <summary>What an ability or order does, once paid for. <paramref name="src"/> is the ship it acts through.</summary>
        void Apply(OpenCard card, OpenShip src, OpenChoice choice)
        {
            var target = Get(choice.TargetId);
            switch (card.Kind)
            {
                case OpenKind.Fire:
                    int extra = ShotBonus(src, card, choice.Expend);
                    int salvo = card.Weapon.NoDamage ? 0 : src.OpeningSalvo, first = Log.Count;
                    src.Overcharge = src.OpeningSalvo = 0;
                    if (card.Weapon.Missile) Launch(src, card.Weapon, target, extra);
                    else Fire(src, card.Weapon, target, extra, choice.Expend && card.ExpendIgnoresShields, choice.Pull);
                    if (salvo > 0) Activate(ActKey.OpeningSalvo, card.Weapon.Missile ? src : target, salvo, false, EventFrom(first, card.Weapon.Missile ? OpenEventKind.Launched : OpenEventKind.Fired, src.Id));
                    break;
                case OpenKind.Detonate:
                {
                    // a fire ship goes up: everything near it is hit and set alight, friend or foe, and the ship is gone
                    var at = src.Pos;
                    bool fuse = Perks.Has("martyrs_fuse");
                    int reach = card.Reach + (fuse ? OpenMath.Span : 0), fire = fuse ? Math.Max(5, card.Stacks) : card.Stacks;
                    src.Hull = 0;
                    Destroy(src, OpenLoss.Detonation);
                    Burst(at, src.Id, reach, card.Amount, card.Name, "other", src, "detonate");
                    if (fuse) Activate("martyrs_fuse", src);
                    foreach (var s in Ships.ToArray())
                    {
                        if (!s.Alive || s.IsCraft || s == src || OpenMath.Dist(at, s.Pos) - s.Radius > reach) continue;
                        int stacks = Warded(s, fire);
                        if (stacks == 0) continue;
                        s.Burning += stacks;
                        s.BurnedBy = src.Id;
                        Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = s.Burning, Text = $"BURNING {s.Burning}" });
                    }
                    break;
                }
                case OpenKind.Mine:
                    for (int i = 0; i < Math.Max(1, card.Weapon.MineRow); i++) LayMine(src, card.Weapon, i);
                    break;
                case OpenKind.Hush:
                {
                    // the song: every enemy ship within reach is Hushed and holds still through its next turn
                    int hushed = 0;
                    foreach (var s in Ships.ToArray())
                    {
                        if (!s.Alive || s.Side == src.Side || s.IsCraft || OpenMath.Dist(s.Pos, src.Pos) - s.Radius > card.Reach) continue;
                        s.Hushed = Math.Max(s.Hushed, card.Amount);
                        hushed++;
                        Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = s.Hushed, Text = "HUSHED" });
                    }
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = src.Id, TargetId = -1, Amount = hushed, Text = hushed > 0 ? $"SONG  {hushed} HUSHED" : "SONG  NONE IN REACH" });
                    break;
                }
                case OpenKind.Spores:
                    // a pod bursts on the target: a cloud no gun sees through, that eats the armor of whatever sits in it
                    Clouds.Add(new OpenCloud { Pos = target.Pos, Radius = SporeRadius, Spores = card.CloudHeat > 0 ? 0 : 1, Heat = card.CloudHeat, Turns = card.Amount });
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = -1, Amount = card.Amount, Text = card.CloudHeat > 0 ? "FEVER CLOUD" : "SPORE CLOUD" });
                    break;
                case OpenKind.Burn:
                    // more to move this turn: before moving or after, the ring grows by that much
                    src.MoveLeft += card.Amount * OpenMath.Span;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = src.Id, TargetId = -1, Amount = card.Amount, Text = $"+{card.Amount} SPANS TO MOVE" });
                    break;
                case OpenKind.Turn:
                    src.FaceBonus += card.Amount;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = src.Id, TargetId = -1, Amount = card.Amount, Text = $"TURNS {Math.Min(180, FaceLimit(src))} DEG" });
                    break;
                case OpenKind.Brake:
                    src.StartSpeed = Math.Max(0, src.StartSpeed - card.Amount);
                    SetSpeed(src, Math.Max(0, src.Speed - card.Amount));
                    break;
                case OpenKind.Shields:
                    for (int i = 0; i < 4; i++) src.ShieldArcs[i] += card.Amount;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Shields, ShipId = src.Id, TargetId = -1, Amount = card.Amount });
                    break;
                case OpenKind.Vent:
                    int vented = Math.Min(src.Heat, card.Amount + src.VentBonus);
                    src.Heat -= vented;
                    src.Burning = 0; // venting puts a fire out
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Vented, ShipId = src.Id, TargetId = -1, Amount = vented });
                    int plume = Log.Count;
                    if (vented >= 2 && src.Side == OpenSide.Player && Perks.Has("bleed_valves"))
                        foreach (var s in Ships.ToArray())
                            // Bleed Valves: the plume scalds whatever is close
                            if (s.Alive && s.Side == OpenSide.Enemy && OpenMath.Dist(s.Pos, src.Pos) - s.Radius - src.Radius <= 3 * OpenMath.Span)
                                Hit(src.Pos, src.Id, vented / 2, "Bleed Valves", s, false, "other", true);
                    if (EventFrom(plume, OpenEventKind.Fired, src.Id) >= 0) Activate("bleed_valves", src, vented / 2, false, plume - 1);
                    break;
                case OpenKind.Brace:
                    src.BraceArmor += card.Amount;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = src.Id, TargetId = -1, Amount = card.Amount, Text = $"BRACED +{card.Amount} ARMOR" });
                    break;
                case OpenKind.Guard:
                    src.Guarding = true;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = src.Id, TargetId = -1, Text = "ON GUARD" });
                    break;
                case OpenKind.Repair:
                    foreach (var s in Ships.ToArray())
                    {
                        if (!s.Alive || s.Side != src.Side || OpenMath.Dist(s.Pos, src.Pos) > card.Reach) continue;
                        s.Burning = 0; // repair crews put fires out
                        for (int i = 0; i < 4; i++) s.Breached[i] = false; // and close the plating
                        if (s.Hull >= s.MaxHull) continue;
                        int mend = Math.Min(card.Amount, s.MaxHull - s.Hull);
                        s.Hull += mend;
                        Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = mend, Text = $"+{mend} HULL" });
                    }
                    break;
                case OpenKind.Mark:
                    MarkedId = target.Id;
                    target.Marked += card.Amount;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = -1, Amount = target.Marked, Text = $"MARKED {target.Marked}" });
                    break;
                case OpenKind.Flak:
                {
                    // every salvo in reach is shot down, and every enemy craft there is hit
                    int down = Flak(src, card.Reach, card.Amount, card.Name, int.MaxValue);
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = src.Id, TargetId = -1, Amount = down, Text = down > 0 ? $"FLAK  {down} HIT" : "FLAK  NOTHING IN REACH" });
                    break;
                }
                case OpenKind.HoldLine:
                    foreach (var s in Ships.ToArray())
                    {
                        if (!s.Alive || s.Side != OpenSide.Player) continue;
                        s.BraceArmor += card.Amount;
                        Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = card.Amount, Text = $"+{card.Amount} ARMOR" });
                    }
                    break;
                case OpenKind.Rally:
                    src.AP += card.Amount;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = src.Id, TargetId = -1, Amount = card.Amount, Text = $"+{card.Amount} ACTION" });
                    break;
                case OpenKind.Launch:
                    for (int i = 0; i < card.Amount && Hangar > 0 && CraftOut(OpenSide.Player) < MaxCraftOut; i++)
                    {
                        if (Spawn(src, PlayerCraft) == null) break;
                        Hangar--;
                    }
                    break;
                case OpenKind.Sortie:
                    Sortie = true;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = src.Id, TargetId = -1, Text = "SORTIE" });
                    break;
                case OpenKind.Overcharge:
                    src.Overcharge += card.Amount;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = src.Id, TargetId = -1, Amount = card.Amount, Text = $"NEXT SHOT +{card.Amount}" });
                    break;
            }
        }

        /// <summary>
        /// Guard: a ship on guard fires its heaviest gun that has not fired this turn (no action, no heat) at an enemy
        /// that has just moved into its arc, range and sight. Each guard fires once. Called after every enemy move.
        /// </summary>
        public void CheckGuards(OpenShip mover)
        {
            if (!mover.Alive || mover.Side != OpenSide.Enemy) return;
            foreach (var g in Ships.ToArray())
            {
                if (!g.Alive || !g.Guarding || g.Side == mover.Side) continue;
                OpenCard best = null;
                foreach (var a in g.Abilities)
                    if (a.Kind == OpenKind.Fire && !a.Weapon.Missile && a.Wait == 0 && Check(g, a.Weapon, mover) == Shot.Clear && (best == null || a.Weapon.Damage > best.Weapon.Damage))
                        best = a;
                if (best == null) continue;
                g.Guarding = false;
                best.Wait = 1; // that gun has fired this turn
                var gun = best.Weapon;
                Hit(g.Pos, g.Id, gun.Damage, "Guard: " + gun.Name, mover, false, gun.Source, false, gun);
                if (!mover.Alive) return;
            }
        }

        /// <summary>End the player's turn: their ships drift, the enemy fires, manoeuvres and drifts, and the next turn begins.</summary>
        public void EndTurn()
        {
            if (Outcome != OpenOutcome.Ongoing) return;
            undo.Clear();
            CheckHeat();
            if (CheckOver()) return;
            foreach (var s in Live(OpenSide.Player)) WearOff(s);
            if (Perks.Has("patient_hull"))
                foreach (var s in Live(OpenSide.Player))
                {
                    // Patient Hull: a ship that held its fire gets shields back
                    if (s.IsCraft || s.FiredThisTurn || s.MaxShields <= 0) continue;
                    for (int i = 0; i < 4; i++) s.ShieldArcs[i] = Math.Max(s.ShieldArcs[i], Math.Min(s.MaxShields + s.ShieldOver, s.ShieldArcs[i] + 2));
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Shields, ShipId = s.Id, TargetId = -1, Amount = 2 });
                    Activate("patient_hull", s, 2);
                }
            // your ships moved when you clicked; nothing of yours drifts
            FlyCraft(OpenSide.Player);
            if (CheckOver()) return;
            FlyMissiles(OpenSide.Player);
            if (CheckOver()) return;

            TheirTurnsFrom.Add(Log.Count);
            // the enemy's turn: focus fire starts afresh, and your ships that moved their whole ring are harder to hit
            foreach (var s in Ships.ToArray())
            {
                s.HitsTaken = 0;
                if (s.Side == OpenSide.Player && !s.IsCraft) s.Evading = Momentum && s.MovedThisTurn > 0 && s.MovedThisTurn >= FullRing(s) - OpenMath.Span / 2 ? 1 + Perks.Evading : 0;
            }
            Bosses.Act(this);
            if (CheckOver()) return;
            // by index: a carrier's launch adds ships to the list
            for (int i = 0, count = Ships.Count; i < count; i++)
            {
                var s = Ships[i];
                if (!s.Alive || s.Side != OpenSide.Enemy || s.IsCraft) continue;
                Regen(s);
                TurnStartSystems(s);
                Statuses(s);
                if (CheckOver()) return;
                if (!s.Alive || s.StunnedThroughTurn >= Turn)
                {
                    if (s.Alive) LoseCharge(s); // stunned: a charge it declared comes to nothing
                    continue;
                }
                if (Overheated(s))
                {
                    LoseCharge(s);
                    // heat at its cap: the ship shuts its guns down for the turn and dumps the lot
                    s.Heat = 0;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Text = "OVERHEATED  HOLDS FIRE" });
                    if (Perks.Has("kindling_doctrine"))
                    {
                        s.Burning += 2;
                        Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = s.Burning, Text = $"BURNING {s.Burning}" });
                        Activate("kindling_doctrine", s, 2);
                    }
                    continue;
                }
                s.Heat = Math.Max(0, s.Heat - Math.Max(1, s.Vent));
                // an enemy choir: in its Cantor's synapse a ship regrows; outside it is Feral, and fires at whatever is nearest
                s.Feral = IsFeral(s);
                if (InSynapse(s) && s.Hull < s.MaxHull)
                {
                    s.Hull++;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = 1, Text = "REGROWS 1" });
                }
                if (s.Feral) Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = 1, Text = "FERAL" });
                // a charged lane goes off first, before its other guns
                FireCharge(s);
                if (CheckOver()) return;
                if (!s.Alive) continue;
                OpenAi.Fire(this, s);
                if (CheckOver()) return;
            }
            // a lane whose ship did not live to fire it is gone with it
            Telegraphs.RemoveAll(t => t.Width > 0);
            // every enemy moves as your ships do, each to the spot it declared; then the fleet comes round to face; then your guards fire
            var facings = new List<(OpenShip Ship, int Heading)>();
            foreach (var s in Ships.ToArray())
                if (s.Alive && s.Side == OpenSide.Enemy && !s.IsCraft)
                {
                    if (s.Hushed > 0 || s.StunnedThroughTurn >= Turn)
                    {
                        // hushed, or idled by a boarding party: it holds still, held rather than steadied, and loses its evasion
                        if (s.Hushed > 0) s.Hushed--;
                        s.MovedThisTurn = 1;
                        s.Evading = 0;
                        facings.Add((s, s.Heading));
                    }
                    else if (s.CoreId >= 0) facings.Add((s, s.Heading)); // a part of something bigger goes where that goes
                    else if (s.Charging)
                    {
                        // it spent its turn on the charge: it held still and kept its heading
                        s.IntentMoves = false;
                        s.MovedThisTurn = 0;
                        facings.Add((s, s.Heading));
                    }
                    else facings.Add((s, OpenAi.Manoeuvre(this, s)));
                    s.Charging = false;
                    s.Snared = 0;
                    WearOff(s);
                }
            foreach (var (s, heading) in facings) SetHeading(s, heading);
            // parts ride with their core
            foreach (var p in Ships.ToArray())
            {
                var core = p.Alive && p.CoreId >= 0 ? Get(p.CoreId) : null;
                if (core == null || !core.Alive) continue;
                var to = new Vec(core.Pos.X + p.PartOffset.X, core.Pos.Y + p.PartOffset.Y);
                if (to == p.Pos) continue;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Moved, ShipId = p.Id, TargetId = -1, From = p.Pos, To = to, Path = new[] { p.Pos, to } });
                p.Pos = to;
            }
            foreach (var s in Ships.ToArray())
            {
                if (s.Alive && s.Side == OpenSide.Enemy && !s.IsCraft) CheckGuards(s);
                if (CheckOver()) return;
            }
            FlyCraft(OpenSide.Enemy);
            if (CheckOver()) return;
            FlyMissiles(OpenSide.Enemy);
            BreakOff();
            if (CheckOver()) return;
            BeginPlayerTurn();
        }

        void BeginPlayerTurn()
        {
            undo.Clear();
            if (TurnLimit > 0 && Turn >= TurnLimit)
            {
                Outcome = OpenOutcome.Withdrawal;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Over, ShipId = -1, TargetId = -1 });
                return;
            }
            Turn++;
            Bosses.RoundStart(this);
            if (CheckOver()) return;
            Command = MaxCommand + (Turn == 1 ? FirstTurnCommand : 0);
            if (Perks.Has("unwritten_order"))
            {
                // Unwritten Order: 2 more command every turn, and one order (by the battle's own dice) cannot be given this turn
                Command += 2;
                var ready = Orders.FindAll(o => o.Wait <= 1);
                if (ready.Count > 0)
                {
                    var lost = ready[Rng.NextInt(ready.Count)];
                    lost.Wait = Math.Max(lost.Wait, 2);
                    var flagship = Flag();
                    if (flagship != null) Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = flagship.Id, TargetId = -1, Amount = 1, Text = $"UNWRITTEN  {lost.Name.ToUpperInvariant()}" });
                    if (Turn == 1) Activate("unwritten_order", flagship, 2);
                }
            }
            int mineShips = 0;
            foreach (var s in Live(OpenSide.Player)) if (!s.IsCraft) mineShips++;
            if (Turn == 1 && Perks.Has("quorum_bell")) Command += Math.Max(0, mineShips - 3);
            int salvoesLost = 0;
            if (Turn > 1 && Perks.Has("paper_trail"))
            {
                // Paper Trail: each of your salvoes shot down since your last turn began is a point of command now
                int from = Log.FindLastIndex(e => e.Kind == OpenEventKind.TurnStarted);
                for (int i = Math.Max(0, from); i < Log.Count; i++)
                    if (Log[i].Kind == OpenEventKind.MissileLost && Log[i].Text != null && Log[i].Text.StartsWith("shot down") && Get(Log[i].ShipId)?.Side == OpenSide.Player) salvoesLost++;
                Command += salvoesLost;
            }
            var relayFlag = Flag();
            foreach (var s in Live(OpenSide.Player))
                if (s.RelayReach > 0 && !s.IsCraft && relayFlag != null && (s == relayFlag || OpenMath.Dist(s.Pos, relayFlag.Pos) <= s.RelayReach)) Command++;
            foreach (var o in Orders)
                if (o.Wait > 0) o.Wait--;
            Spores();
            foreach (var d in Missiles)
                if (d.Alive && d.Decoy && d.Side == OpenSide.Player && --d.Turns <= 0)
                {
                    d.Alive = false;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.MissileLost, ShipId = d.SourceId, TargetId = -1, Amount = d.Id, From = d.Pos, To = d.Pos, Text = "burned out" });
                }
            Missiles.RemoveAll(x => !x.Alive);
            foreach (var s in Live(OpenSide.Player))
            {
                // Shields come back on every arc; a Ring Shield's extra does not last.
                Regen(s);
                bool ionised = s.Ionised > 0;
                TurnStartSystems(s);
                Statuses(s);
                if (!s.Alive) continue;
                s.MovedThisTurn = 0;
                s.Evading = 0;
                s.Heat = Math.Max(0, s.Heat - s.Vent);
                s.StartHeading = s.Heading;
                s.Speed = 0;
                s.MoveLeft = Ring(s);
                s.Snared = 0;
                s.FaceBonus = 0;
                s.AP = ionised ? Math.Max(1, s.MaxAP - 1) : s.MaxAP; // an ionised ship of yours has an action fewer
                s.FiredThisTurn = false;
                if (s.Flagship && mineShips == 1 && Perks.Has("lone_star")) s.AP += 2;
                if (Turn == 1) s.AP += s.FirstTurnAP;
                if (Turn > 1 && s.MendPerTurn > 0 && s.Hull < s.MaxHull)
                {
                    int mend = Math.Min(s.MendPerTurn, s.MaxHull - s.Hull);
                    s.Hull += mend;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = mend, Text = $"MENDS {mend}" });
                    Activate(ActKey.Mend, s, mend);
                }
                if (InSynapse(s) && s.Hull < s.MaxHull)
                {
                    s.Hull++;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = 1, Text = "REGROWS 1" });
                }
                s.Guarding = false;
                s.BraceArmor = 0;
                foreach (var a in s.Abilities)
                    if (a.Wait > 0) a.Wait--;
            }
            // outside synapse a Chorus ship goes Feral: an action more, but it picks its own targets
            foreach (var s in Live(OpenSide.Player))
            {
                s.Feral = IsFeral(s);
                if (!s.Feral) continue;
                s.AP++;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = 1, Text = "FERAL" });
            }
            if (CheckOver()) return; // a fire can take the flagship as the turn begins
            foreach (var s in Ships.ToArray()) s.HitsTaken = 0;
            MarkedId = -1;
            Sortie = false;
            Log.Add(new OpenEvent { Kind = OpenEventKind.TurnStarted, Amount = Turn, ShipId = -1, TargetId = -1 });
            TurnActivations(mineShips, salvoesLost);
            // every enemy declares what it will fire at, so you can see it coming
            foreach (var s in Ships.ToArray())
                if (s.Alive && s.Side == OpenSide.Enemy && !s.IsCraft)
                {
                    OpenAi.Plan(this, s);
                    OpenAi.PlanMove(this, s);
                }
            Bosses.Plan(this);
            // after the boss's plan, which clears the table's telegraphs: a lead ship with a signature charge paints its lane
            Charges();
        }

        /// <summary>Is this craft within 6 spans of a ship of its side that launches craft?</summary>
        bool NearCarrier(OpenShip craft)
            => Ships.Exists(o => o.Alive && o.Side == craft.Side && !o.IsCraft && o.Abilities.Exists(a => a.Kind == OpenKind.Launch) && OpenMath.Dist(o.Pos, craft.Pos) - o.Radius <= 6 * OpenMath.Span);

        public int CraftOut(OpenSide side)
        {
            int n = 0;
            foreach (var s in Ships.ToArray())
                if (s.Alive && s.IsCraft && s.Side == side) n++;
            return n;
        }

        /// <summary>A craft from a template, beside a ship, on the first clear spot round it; null when there is none.</summary>
        public OpenShip Spawn(OpenShip from, OpenShip template)
        {
            for (int k = 0; k < 8; k++)
            {
                var at = OpenMath.Step(from.Pos, OpenMath.Norm(from.Heading + 90 + k * 45), from.Radius + template.Radius + 400);
                bool clear = Math.Abs(at.X) < HalfWidth - template.Radius && Math.Abs(at.Y) < HalfHeight - template.Radius;
                foreach (var o in Ships.ToArray())
                    if (o.Alive && OpenMath.Dist(o.Pos, at) < o.Radius + template.Radius + 200) clear = false;
                foreach (var r in Rocks)
                    if (OpenMath.Dist(r.Pos, at) < r.Radius + template.Radius + 200) clear = false;
                if (!clear) continue;
                var c = new OpenShip
                {
                    Name = template.Name, Art = template.Art, Side = from.Side, IsCraft = true, Radius = template.Radius,
                    Hull = template.MaxHull, MaxHull = template.MaxHull, Move = template.Move, Armor = new int[4], Heading = from.Heading,
                };
                foreach (var w in template.Weapons)
                    c.Weapons.Add(new OpenWeapon { Name = w.Name, Fore = true, Sides = true, Aft = true, Range = w.Range, Damage = w.Damage, Source = "craft" });
                c.Id = Ships.Count;
                c.Pos = at;
                Ships.Add(c);
                Log.Add(new OpenEvent { Kind = OpenEventKind.Spawned, ShipId = c.Id, TargetId = from.Id, From = from.Pos, To = at });
                return c;
            }
            return null;
        }

        /// <summary>
        /// When a side's turn ends its craft fly: each toward the marked enemy if there is one, else the nearest enemy
        /// ship (the flagship first for the enemy's), up to its move, and attacks it from close in. A sortie doubles it.
        /// </summary>
        void FlyCraft(OpenSide side)
        {
            int count = Ships.Count;
            for (int i = 0; i < count; i++)
            {
                var c = Ships[i];
                if (!c.Alive || !c.IsCraft || c.Side != side || c.Weapons.Count == 0) continue;
                var target = side == OpenSide.Player && MarkedId >= 0 && Get(MarkedId).Alive ? Get(MarkedId) : CraftTarget(c);
                if (target == null) continue;
                bool sortie = side == OpenSide.Player && Sortie;
                int move = sortie ? c.Move * 3 / 2 : c.Move;
                int gap = OpenMath.Dist(c.Pos, target.Pos) - target.Radius - c.Radius - CraftReach / 2;
                int go = Math.Max(0, Math.Min(move, gap));
                if (go > 0)
                {
                    var from = c.Pos;
                    c.Heading = OpenMath.Bearing(c.Pos, target.Pos);
                    c.Pos = OpenMath.Toward(c.Pos, target.Pos, go);
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Moved, ShipId = c.Id, TargetId = -1, From = from, To = c.Pos, Path = new[] { from, c.Pos } });
                }
                if (OpenMath.Dist(c.Pos, target.Pos) - target.Radius - c.Radius > CraftReach) continue;
                bool lantern = side == OpenSide.Player && Perks.Has("mothers_lantern") && NearCarrier(c);
                for (int a = 0; a < (sortie ? 2 : 1) && target.Alive; a++)
                {
                    int first = Log.Count;
                    Hit(c.Pos, c.Id, c.Weapons[0].Damage + (lantern ? 1 : 0), c.Weapons[0].Name, target, false, "craft");
                    if (lantern) Activate("mothers_lantern", target, 1, false, EventFrom(first, OpenEventKind.Fired, c.Id));
                }
                if (side == OpenSide.Enemy) CheckGuards(c);
                if (CheckOver()) return;
            }
        }

        OpenShip CraftTarget(OpenShip c)
        {
            OpenShip best = null;
            long bestScore = long.MaxValue;
            foreach (var t in Ships.ToArray())
            {
                if (!t.Alive || t.Side == c.Side || t.IsCraft) continue;
                long score = OpenMath.Dist(c.Pos, t.Pos) - (c.Side == OpenSide.Enemy && t.Flagship ? 6000 : 0);
                if (score >= bestScore) continue;
                bestScore = score;
                best = t;
            }
            return best;
        }

        /// <summary>Each arc's shields come back (not in an ion storm); any extra over the most it holds goes.</summary>
        void Regen(OpenShip s)
        {
            for (int i = 0; i < 4; i++)
            {
                int cap = s.MaxShields + s.ShieldOver;
                if (s.ShieldArcs[i] > cap) s.ShieldArcs[i] = cap;
                else if (!NoShieldRegen && s.Ionised == 0)
                {
                    // the Quiet Engine's cost: your shields come back 1 slower on every arc
                    int regen = s.Side == OpenSide.Player && Perks.Has("quiet_engine") ? Math.Max(0, s.ShieldRegen - 1) : s.ShieldRegen;
                    s.ShieldArcs[i] = Math.Min(cap, s.ShieldArcs[i] + regen);
                }
            }
        }

        /// <summary>
        /// The start of a ship's turn, after its shields have (or have not) come back: the ion fades by 1, and a fire
        /// takes its hull, straight through shields and armor, then burns 1 lower.
        /// </summary>
        /// <summary>How far across a Spore Pod's cloud spreads.</summary>
        public const int SporeRadius = 3000;

        /// <summary>The start of your turn: every ship in a spore cloud is Corroded; each cloud thins, and goes when its turns are up.</summary>
        void Spores()
        {
            for (int i = Clouds.Count - 1; i >= 0; i--)
            {
                var c = Clouds[i];
                if (c.Spores == 0 && c.Heat == 0) continue;
                foreach (var s in Ships.ToArray())
                {
                    if (!s.Alive || s.IsCraft || OpenMath.Dist(s.Pos, c.Pos) > c.Radius + s.Radius) continue;
                    if (c.Heat > 0)
                    {
                        s.Heat += c.Heat;
                        Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = s.Heat, Text = $"+{c.Heat} HEAT" });
                    }
                    if (c.Spores == 0) continue;
                    s.Corroded += c.Spores;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = s.Corroded, Text = $"CORRODED {s.Corroded}" });
                }
                if (--c.Turns <= 0) Clouds.RemoveAt(i);
            }
        }

        /// <summary>A tendril has hold of a ship: half its ring on its next turn. An enemy's declared track shortens to match.</summary>
        void Snare(OpenShip s)
        {
            s.Snared = 1;
            if (s.IntentMoves && OpenMath.Dist(s.Pos, s.IntentPos) > MoveRange(s)) s.IntentPos = OpenMath.Toward(s.Pos, s.IntentPos, MoveRange(s));
            Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = 1, Text = "SNARED" });
        }

        /// <summary>An enemy ship with heat at or past its cap: on its turn it holds fire and vents it all.</summary>
        public static bool Overheated(OpenShip s) => s.Side == OpenSide.Enemy && !s.IsCraft && s.HeatCap > 0 && s.Heat >= s.HeatCap;

        /// <summary>The heat cap an enemy ship has when its template gives none: a sixth of its hull, from 4 to 10.</summary>
        public static int EnemyHeatCap(int maxHull) => Math.Max(4, Math.Min(10, maxHull / 6));

        /// <summary>The end of a ship's own turn: a tether, a jam and a silence each have a turn less to run.</summary>
        void WearOff(OpenShip s)
        {
            if (s.Tethered > 0 && --s.Tethered == 0) s.TetheredBy = -1;
            if (s.Jammed > 0) s.Jammed--;
            foreach (var w in s.Weapons)
                if (w.Disabled > 0) w.Disabled--;
            if (s.Silenced > 0) s.Silenced--;
        }

        /// <summary>What a ship's systems do as its turn begins: reactive plates reset, and damage control sees to one thing.</summary>
        void TurnStartSystems(OpenShip s)
        {
            for (int i = 0; i < 4; i++) s.ReactiveUsed[i] = false;
            if (!s.DamageControl) return;
            string did = null;
            if (s.Burning > 0) { s.Burning = 0; did = "FIRE OUT"; }
            else if (Array.IndexOf(s.Breached, true) >= 0) { s.Breached[Array.IndexOf(s.Breached, true)] = false; did = "BREACH CLOSED"; }
            else if (s.Corroded > 0) { s.Corroded--; did = "PLATING SCRUBBED"; }
            if (did != null) Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Text = "DAMAGE CONTROL  " + did });
        }

        void Statuses(OpenShip s)
        {
            if (s.Ionised > 0) s.Ionised--;
            if (s.Burning <= 0 || !s.Alive) return;
            int hull = Math.Min(s.Hull, s.Burning);
            s.Hull -= hull;
            Log.Add(new OpenEvent { Kind = OpenEventKind.Burned, ShipId = s.Id, TargetId = -1, Amount = hull, Absorbed = s.Burning - 1 });
            if (!s.Alive) Destroy(s, OpenLoss.Burning, s.BurnedBy); // still burning as it goes, so the fire can spread
            s.Burning--;
        }

        /// <summary>
        /// End of your turn: a ship four or more over its heat cap strains the reactor, 6 hull straight through shields
        /// and armor, and the heat falls to the cap. Less than that over costs nothing.
        /// </summary>
        void CheckHeat()
        {
            foreach (var s in Ships.ToArray())
            {
                if (!s.Alive || s.Side != OpenSide.Player || s.HeatCap <= 0) continue;
                // hotter than its own cap and still under the one it has: the relics kept the fire off it
                if (s.HeatCapFromRelics > 0 && s.Heat <= s.HeatCap && s.Heat > s.HeatCap - s.HeatCapFromRelics) Activate(ActKey.HeatCap, s, s.Heat - (s.HeatCap - s.HeatCapFromRelics), true);
                if (s.Heat <= s.HeatCap) continue;
                if (s.Heat < s.HeatCap + StrainMargin)
                {
                    // the redline: a little over the cap sets the ship on fire, one Burning for each point over
                    int stacks = Warded(s, s.Heat - s.HeatCap);
                    s.Burning += stacks;
                    if (stacks > 0) s.BurnedBy = -1; // its own reactor
                    if (stacks > 0) Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = s.Burning, Text = $"REDLINE  BURNING {s.Burning}" });
                    continue;
                }
                int hull = Math.Min(s.Hull, StrainDamage);
                s.Hull -= hull;
                s.Heat = s.HeatCap;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Overheat, ShipId = s.Id, TargetId = -1, Amount = hull, Text = "REACTOR STRAIN" });
                if (!s.Alive) Destroy(s, OpenLoss.Overheat);
            }
        }

        /// <summary>After the enemy has acted, a commander at or below its line breaks off and leaves the field.</summary>
        void BreakOff()
        {
            foreach (var s in Ships.ToArray())
            {
                if (!s.Alive || s.FleesAtHull <= 0 || s.Hull > s.FleesAtHull) continue;
                s.Escaped = true;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Escaped, ShipId = s.Id, TargetId = -1, Amount = s.Hull, From = s.Pos, To = s.Pos });
            }
        }

        /// <summary>
        /// 5 or more hull in one hit. No dice: the side it came through decides. Plating there that is still whole is
        /// breached; otherwise a hit from astern hits the engines (a span less a turn, never below half its speed), and a
        /// hit from any other side knocks out the hardest-hitting gun that bears on that side (it misses its next turn;
        /// two if the side was already breached). A boss and its parts lose engines and plating but never a gun this way.
        /// </summary>
        void Critical(OpenShip s, int arc, int hitRef)
        {
            var effect = CriticalEffect(s, arc, out var gun);
            string text = CritLabel(effect);
            if (effect == OpenEffect.Breach)
            {
                // the hit opens the plating on the side it came through
                s.Breached[arc] = true;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, CriticalMarker = true, Amount = arc, Arc = (OpenArc)arc, Text = "ARMOR BREACHED", Effect = OpenEffect.Breach, HitRef = hitRef });
            }
            else if (effect == OpenEffect.Engine)
            {
                if (s.BaseSpeed == 0) s.BaseSpeed = s.MaxSpeed;
                s.MaxSpeed = Math.Max(Math.Max(1, s.BaseSpeed / 2), s.MaxSpeed - 1);
            }
            else if (gun != null)
            {
                gun.Disabled = Math.Max(gun.Disabled, arc >= 0 && s.Breached[arc] && s.Armor[arc] > 0 ? 2 : 1);
                text = gun.Name.ToUpperInvariant() + " OUT";
            }
            Log.Add(new OpenEvent { Kind = OpenEventKind.Critical, ShipId = s.Id, TargetId = -1, Amount = arc, Arc = (OpenArc)arc,
                Effect = effect, DisabledGun = gun?.Name, HitRef = hitRef, Text = text });
        }

        /// <summary>
        /// What a critical through this side would do, for the rule and for the hit preview: "ARMOR BREACHED",
        /// "ENGINE HIT", "GUN OUT" (with the gun) or "CRITICAL" when there is nothing left there to break.
        /// </summary>
        public string CritOutcome(OpenShip s, int arc, out OpenWeapon gun)
            => CritLabel(CriticalEffect(s, arc, out gun));

        static string CritLabel(OpenEffect effect) => effect == OpenEffect.Breach ? "ARMOR BREACHED"
            : effect == OpenEffect.Engine ? "ENGINE HIT" : effect == OpenEffect.Weapon ? "GUN OUT" : "CRITICAL";

        OpenEffect CriticalEffect(OpenShip s, int arc, out OpenWeapon gun)
        {
            gun = null;
            if (arc < 0 || s.IsCraft) return OpenEffect.None;
            if (s.Armor[arc] > 0 && !s.Breached[arc]) return OpenEffect.Breach;
            if (arc == (int)OpenArc.Aft)
            {
                int floor = Math.Max(1, (s.BaseSpeed > 0 ? s.BaseSpeed : s.MaxSpeed) / 2);
                return s.MaxSpeed > floor ? OpenEffect.Engine : OpenEffect.None;
            }
            if (s.CoreId >= 0 || (Boss != null && s.Id == Boss.CoreId)) return OpenEffect.None;
            foreach (var g in Guns(s))
                if (g.Disabled == 0 && g.Bears((OpenArc)arc) && (gun == null || g.Damage > gun.Damage)) gun = g;
            return gun != null ? OpenEffect.Weapon : OpenEffect.None;
        }

        /// <summary>A ship's guns, not its missiles: an enemy's from its list, one of yours from its fire abilities.</summary>
        public static List<OpenWeapon> Guns(OpenShip s)
        {
            var list = new List<OpenWeapon>();
            foreach (var w in s.Weapons) if (!w.Missile && !w.NoDamage && !list.Contains(w)) list.Add(w);
            foreach (var a in s.Abilities)
                if (a.Kind == OpenKind.Fire && a.Weapon != null && !a.Weapon.Missile && !a.Weapon.NoDamage && !list.Contains(a.Weapon)) list.Add(a.Weapon);
            return list;
        }

        // ------------------------------------------------------------ what actions are made of (the AI uses these too)

        public void SetHeading(OpenShip ship, int heading)
        {
            heading = OpenMath.Norm(heading);
            if (heading == ship.Heading) return;
            Log.Add(new OpenEvent { Kind = OpenEventKind.Turned, ShipId = ship.Id, TargetId = -1, Amount = ship.Heading, Absorbed = heading });
            ship.Heading = heading;
        }

        public void SetSpeed(OpenShip ship, int speed)
        {
            if (speed == ship.Speed) return;
            ship.Speed = speed;
            Log.Add(new OpenEvent { Kind = OpenEventKind.Speed, ShipId = ship.Id, TargetId = -1, Amount = speed });
        }

        /// <summary>
        /// Move a distance, sweeping from <paramref name="fromHeading"/> round to the ship's heading on the way.
        /// Running into a wreck costs hull; anything in the way kills the ship's speed.
        /// </summary>
        public void Move(OpenShip ship, int distance, int fromHeading, int? toHeading = null)
        {
            if (distance <= 0 || !ship.Alive) return;
            var from = ship.Pos;
            var path = new List<Vec>();
            var to = Trace(ship, fromHeading, toHeading ?? ship.Heading, distance, out var stop, path);
            ship.Pos = to;
            if (to != from) Log.Add(new OpenEvent { Kind = OpenEventKind.Moved, ShipId = ship.Id, TargetId = -1, From = from, To = to, Path = path.ToArray() });
            for (int i = 0; i + 1 < path.Count && ship.Alive; i++) CheckMines(ship, path[i], path[i + 1]);
            if (!ship.Alive) return;
            if (stop == Stop.None) return;
            if (stop == Stop.Held)
            {
                // Ships of one fleet keep station: one holds short of a friend's place without harm and keeps its speed.
                Log.Add(new OpenEvent { Kind = OpenEventKind.Collision, ShipId = ship.Id, TargetId = -1, Amount = 0, Text = "a friendly ship" });
                return;
            }
            ship.Speed = 0;
            int damage = stop == Stop.Wreck ? 3 : stop == Stop.Ship ? 1 : 0;
            ship.Hull = Math.Max(0, ship.Hull - damage);
            Log.Add(new OpenEvent { Kind = OpenEventKind.Collision, ShipId = ship.Id, TargetId = -1, Amount = damage, Text = stop == Stop.Edge ? "edge of the field" : stop == Stop.Wreck ? "wreckage" : "another ship" });
            if (!ship.Alive) Destroy(ship, OpenLoss.Collision);
        }

        /// <summary>Resolve a hit: shields first, then the armor of the arc it comes in on, then hull.</summary>
        public int Hit(OpenShip from, OpenWeapon weapon, OpenShip target) => Fire(from, weapon, target);

        public int HeatCost(OpenCard ability) => Perks.Has("quiet_engine") ? 0 : ability.Heat;

        static int ShotBonus(OpenShip from, OpenCard card, bool expend)
            => from.Overcharge + (expend ? card.ExpendBonus : 0);

        int OpticsBonus(OpenShip from, OpenWeapon weapon)
            => from.Side == OpenSide.Player && !from.IsCraft && weapon.Type == OpenDamage.Lance && !weapon.NoDamage
                && Perks.Has("cold_optics") && !Perks.ColdOpticsUsed ? 4 : 0;

        /// <summary>First impact of an aimed player gun, before chains, subsequent shots and movement.</summary>
        public HitResult PreviewShot(OpenShip from, OpenCard card, OpenShip target, bool expend)
        {
            var w = card.Weapon;
            int damage = w.Damage + ShotBonus(from, card, expend) + OpticsBonus(from, w);
            var hit = Resolve(from.Pos, from, damage, target, w.Source, expend && card.ExpendIgnoresShields, w);
            hit.Hull -= Bosses.AnthemShare(this, target, hit.Hull);
            return hit;
        }

        /// <summary>
        /// A gun fires at a target, with everything its family does: an autocannon's second shot, a flechette sweep of
        /// every enemy in arc, a rail shot going on through, an arc jumping on, a graviton shove, a tether, heat, and a
        /// siege shell's fires. Returns the hull taken from every ship it hit.
        /// </summary>
        public int Fire(OpenShip from, OpenWeapon w, OpenShip target, int extra = 0, bool pastShields = false, bool pull = false)
        {
            var origin = from.Pos;
            int total = 0;
            bool mine = from.Side == OpenSide.Player && !from.IsCraft;
            int optics = OpticsBonus(from, w);
            if (optics > 0)
            {
                // Cold Optics: the first lance of the fight
                Perks.ColdOpticsUsed = true;
                extra += optics;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = from.Id, TargetId = -1, Amount = optics, Text = $"COLD OPTICS +{optics}" });
                Activate("cold_optics", from, optics);
            }
            int jumps = w.Jumps + (mine && w.Jumps > 0 && Perks.Has("copper_halo") ? 1 : 0);
            int push = w.Push + (mine && w.Push > 0 ? (Perks.Has("lodestone") ? 2 * OpenMath.Span : 0) + (w.Name == "Tow Cable" && Perks.Has("tow_charts") ? 2 * OpenMath.Span : 0) : 0);
            var struck = new List<OpenShip>();
            if (w.Sweep)
            {
                foreach (var t in Ships.ToArray())
                    if (t.Alive && t.Side != from.Side && (t == target || Check(origin, from.Heading, w, t, Steady(from)) == Shot.Clear)) struck.Add(t);
            }
            else struck.Add(target);
            foreach (var t in struck)
            {
                for (int shot = 0; shot < Math.Max(1, w.Shots) && t.Alive && from.Alive; shot++)
                    total += Strike(from, origin, w, t, w.Damage + extra, pastShields);
                if (!t.Alive || push <= 0) continue;
                int shoved = Log.Count;
                bool went = Shove(origin, t, push, pull || w.PullOnly, mine && Perks.Has("shatter_point") ? 2 * ShoveRockDamage : ShoveRockDamage) > 0;
                if (went && mine && Perks.Has("lodestone")) Activate("lodestone", t, 2, false, shoved);
                if (went && mine && w.Name == "Tow Cable" && Perks.Has("tow_charts")) Activate("tow_charts", t, 2, false, shoved);
                int rock = mine && Perks.Has("shatter_point") ? EventFrom(shoved, OpenEventKind.Collision, t.Id) : -1;
                if (rock >= 0) Activate("shatter_point", t, ShoveRockDamage, false, rock);
            }
            if (w.Pierce > 0 && !w.Sweep)
            {
                var next = Behind(from, origin, target, w.Pierce);
                // Tungsten Cores: the shot loses nothing going through. Plumb Line: the ship lined up behind takes 2 more.
                chaining = next != null;
                int through = Log.Count;
                if (next != null) total += Strike(from, origin, w, next, (w.Damage + extra) / (mine && Perks.Has("tungsten_cores") ? 1 : 2) + (mine && Perks.Has("plumb_line") ? 2 : 0), pastShields);
                if (next != null && mine && Perks.Has("tungsten_cores")) Activate("tungsten_cores", next, w.Damage + extra - (w.Damage + extra) / 2, false, EventFrom(through, OpenEventKind.Fired, from.Id));
                if (next != null && mine && Perks.Has("plumb_line")) Activate("plumb_line", next, 2, false, EventFrom(through, OpenEventKind.Fired, from.Id));
            }
            chaining = false;
            if (jumps > 0)
            {
                var last = target;
                var done = new List<OpenShip>(struck);
                for (int j = 1; j <= jumps; j++)
                {
                    OpenShip next = null;
                    int best = int.MaxValue;
                    foreach (var o in Ships.ToArray())
                    {
                        if (!o.Alive || o.Side == from.Side || done.Contains(o)) continue;
                        int d = OpenMath.Dist(last.Pos, o.Pos) - o.Radius - last.Radius;
                        if (d > w.JumpReach || d >= best) continue;
                        best = d;
                        next = o;
                    }
                    if (next == null) break;
                    done.Add(next);
                    chaining = true;
                    // Ground Fault: an arc that jumps onto a craft burns it out
                    int jumped = Log.Count;
                    bool grounds = next.IsCraft && mine && Perks.Has("ground_fault");
                    total += Strike(from, last.Pos, w, next, grounds ? next.Hull + 20 : Math.Max(1, w.Damage + extra - j), pastShields);
                    if (j > w.Jumps) Activate("copper_halo", next, 0, false, EventFrom(jumped, OpenEventKind.Fired, from.Id));
                    if (grounds) Activate("ground_fault", next, 0, false, EventFrom(jumped, OpenEventKind.Fired, from.Id));
                    last = next;
                }
            }
            chaining = false;
            if (w.Splash > 0 && w.SplashBurn > 0)
                foreach (var o in Ships.ToArray())
                {
                    if (!o.Alive || o.IsCraft || (o != target && OpenMath.Dist(target.Pos, o.Pos) - o.Radius > w.Splash)) continue;
                    int stacks = Warded(o, w.SplashBurn);
                    if (stacks == 0) continue;
                    o.Burning += stacks;
                    o.BurnedBy = from.Id;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = o.Id, TargetId = -1, Amount = o.Burning, Text = $"BURNING {o.Burning}" });
                }
            return total;
        }

        /// <summary>The hit being resolved came on from another ship (for the view: <see cref="OpenEvent.Chain"/>).</summary>
        bool chaining;

        /// <summary>One hit of a gun on one ship, and what its family leaves on it.</summary>
        int Strike(OpenShip from, Vec origin, OpenWeapon w, OpenShip t, int damage, bool pastShields)
        {
            int arc = (int)OpenMath.ArcOf(t.Pos, t.Heading, origin);
            bool bare = !t.IsCraft && t.ShieldArcs[arc] == 0;
            int hull = Hit(origin, from.Id, damage, w.Name, t, false, out int hitRef, w.Source, pastShields, w);
            if (!t.Alive || t.IsCraft) return hull;
            if (from.Side == OpenSide.Player && !from.IsCraft && !w.NoDamage && Perks.Has("cranes_tally") && !Perks.TallyUsed)
            {
                // Crane's Tally: the first of your hits to land on a ship with a gun takes its hardest one for 2 turns
                OpenWeapon gun = null;
                foreach (var g in t.Weapons)
                    if (!g.Missile && g.Disabled == 0 && (gun == null || g.Damage > gun.Damage)) gun = g;
                if (gun != null)
                {
                    Perks.TallyUsed = true;
                    gun.Disabled = 2;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = t.Id, TargetId = -1, Amount = 2, Effect = OpenEffect.Weapon, HitRef = hitRef, DisabledGun = gun.Name, Text = $"BOARDED  {gun.Name.ToUpperInvariant()} HELD 2 TURNS" });
                    Activate("cranes_tally", t);
                }
            }
            if (w.StripAll > 0)
                for (int a = 0; a < 4; a++)
                    if (a != arc) t.ShieldArcs[a] = Math.Max(0, t.ShieldArcs[a] - w.StripAll);
            int ionise = Warded(t, w.Ionise);
            if (ionise > 0)
            {
                t.Ionised += ionise;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = t.Id, TargetId = -1, Amount = t.Ionised, Text = $"IONISED {t.Ionised}" });
            }
            if (w.BreachBare && bare && t.Armor[arc] > 0 && !t.Breached[arc])
            {
                t.Breached[arc] = true;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = t.Id, TargetId = -1, Amount = arc, Arc = (OpenArc)arc, Text = "ARMOR BREACHED", Effect = OpenEffect.Breach, HitRef = hitRef });
            }
            if (w.HeatDealt > 0 && t.ThermalWard > 0)
            {
                t.ThermalWard--;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = t.Id, TargetId = -1, Text = "HEAT SINK HOLDS" });
            }
            else if (w.HeatDealt > 0)
            {
                int heat = w.HeatDealt + (from.Side == OpenSide.Player && Perks.Has("feverglass") ? 1 : 0);
                t.Heat += heat;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = t.Id, TargetId = -1, Amount = t.Heat, Text = t.HeatCap > 0 ? $"+{heat} HEAT  {t.Heat}/{t.HeatCap}" : $"+{heat} HEAT" });
                if (heat > w.HeatDealt) Activate("feverglass", t, heat - w.HeatDealt);
            }
            if (w.Tether > 0) Tether(from, t, w.Tether);
            return hull;
        }

        /// <summary>The nearest enemy of <paramref name="from"/> on the line of fire beyond the target, within reach of it (edge to edge); null if none.</summary>
        public OpenShip Behind(OpenShip from, Vec origin, OpenShip target, int reach)
        {
            int apart = OpenMath.Dist(origin, target.Pos);
            if (apart == 0) return null;
            OpenShip best = null;
            int bestDist = int.MaxValue;
            foreach (var o in Ships.ToArray())
            {
                if (!o.Alive || o == target || o.Side == from.Side) continue;
                int d = OpenMath.Dist(target.Pos, o.Pos);
                if (d - o.Radius - target.Radius > reach || OpenMath.Dist(origin, o.Pos) <= apart || d >= bestDist) continue;
                // on the line: the shot's path from the target on out passes through its base
                int far = d + o.Radius;
                var end = new Vec(target.Pos.X + (int)((long)(target.Pos.X - origin.X) * far / apart), target.Pos.Y + (int)((long)(target.Pos.Y - origin.Y) * far / apart));
                if (!OpenMath.SegmentHits(target.Pos, end, o.Pos, o.Radius)) continue;
                bestDist = d;
                best = o;
            }
            return best;
        }

        /// <summary>
        /// What a hit would do, changing nothing. In order: the range band (guns only), focus fire, a mark, an ionised
        /// enemy's weaker guns, a lance ward; then the shields of the side it comes in on, that side's armor (not
        /// against a lance), and hull. An ion shot stops at the shields and takes twice its damage off them.
        /// </summary>
        public HitResult Resolve(Vec fromPos, OpenShip shooter, int damage, OpenShip target, string source = "other", bool pastShields = false, OpenWeapon weapon = null)
        {
            var r = new HitResult();
            int arc = (int)OpenMath.ArcOf(target.Pos, target.Heading, fromPos);
            // your relics count for your ships' guns and salvoes, never for craft
            bool mine = shooter != null && shooter.Side == OpenSide.Player && !shooter.IsCraft && target.Side == OpenSide.Enemy;
            if (RangeBands && weapon != null)
            {
                r.Band = BandOf(weapon, fromPos, target);
                bool steadyLance = (mine && Perks.LanceNoLong && weapon.Type == OpenDamage.Lance) || (shooter != null && shooter.NoLongPenalty);
                damage += r.Band > 0 ? PointBlankBonus + (mine ? Perks.PointBlank : 0) + (shooter != null ? shooter.PointBlankMore : 0) : r.Band < 0 && !steadyLance ? -LongPenalty : 0;
            }
            if (FocusFire && target.HitsTaken > 0)
            {
                r.Focus = FocusBonus + (mine ? Perks.Focus : 0);
                damage += r.Focus;
            }
            if (target.Marked > 0) damage += MarkBonus;
            if (shooter != null && !shooter.IsCraft && !shooter.Feral && InSynapse(shooter)) damage += SynapseBonus; // a Feral ship that wanders back in has no bond yet
            if (mine && target.Burning > 0) damage += Perks.BurningBonus;
            if (mine && weapon != null && !weapon.NoDamage)
            {
                // Shell Hoist: kinetic into an open side. Ledger of Wounds: 1 more for each different status on it, up to 3.
                if (weapon.Type == OpenDamage.Kinetic && target.Breached[arc] && Perks.Has("shell_hoist")) damage += 2;
                if (Perks.Has("ledger_of_wounds")) damage += Math.Min(3, StatusCount(target));
            }
            if (mine && target.Ionised > 0) damage += Perks.IonisedBonus;
            if (shooter != null && shooter.Side == OpenSide.Enemy && shooter.Ionised > 0) damage -= 1;
            if (source == "lance") damage -= target.LanceWard;
            if (source == "craft") damage -= target.CraftWard;
            if (target.Reactive > 0 && !target.ReactiveUsed[arc] && damage > 0 && (weapon == null || !weapon.NoDamage)) damage -= target.Reactive;
            damage = Math.Max(0, damage);
            if (weapon != null && weapon.NoDamage) { r.Band = 0; r.Focus = 0; return r; }
            if ((target.GapArc >= 0 && arc != target.GapArc) || Bosses.Covered(this, target, arc)) { r.Deflected = true; return r; } // the ring is closed on this side
            if (weapon != null && weapon.Type == OpenDamage.Ion)
            {
                r.Absorbed = Math.Min(target.ShieldArcs[arc], damage * 2);
                return r;
            }
            r.Absorbed = pastShields ? 0 : Math.Min(target.ShieldArcs[arc], damage);
            int rest = damage - r.Absorbed;
            r.Past = rest > 0;
            bool lance = weapon != null && weapon.Type == OpenDamage.Lance;
            r.Armored = lance ? 0 : Math.Min(rest, rest > 0 ? PlateOn(target, arc) + target.BraceArmor + target.Evading + target.LastDitch + Teeth(target) : 0);
            r.Hull = Math.Min(target.Hull, rest - r.Armored);
            return r;
        }

        /// <summary>How many different statuses a ship carries (for Ledger of Wounds).</summary>
        public static int StatusCount(OpenShip s)
            => (s.Burning > 0 ? 1 : 0) + (s.Ionised > 0 ? 1 : 0) + (s.Corroded > 0 ? 1 : 0) + (s.Marked > 0 ? 1 : 0) + (Array.IndexOf(s.Breached, true) >= 0 ? 1 : 0)
             + (s.Snared > 0 ? 1 : 0) + (s.Hushed > 0 ? 1 : 0) + (s.Tethered > 0 ? 1 : 0) + (s.Jammed > 0 ? 1 : 0);

        /// <summary>
        /// Shields of the arc it comes in on first (unless it goes past them), then that arc's armor, then hull.
        /// 5 or more hull is a critical. Damage to a commander is tallied by source.
        /// </summary>
        int Hit(Vec fromPos, int fromId, int damage, string name, OpenShip target, bool missile, string source = "other", bool pastShields = false, OpenWeapon weapon = null)
            => Hit(fromPos, fromId, damage, name, target, missile, out _, source, pastShields, weapon);

        int Hit(Vec fromPos, int fromId, int damage, string name, OpenShip target, bool missile, out int hitRef, string source, bool pastShields, OpenWeapon weapon)
        {
            var arc = OpenMath.ArcOf(target.Pos, target.Heading, fromPos);
            var r = Resolve(fromPos, Get(fromId), damage, target, source, pastShields, weapon);
            int absorbed = r.Absorbed, armored = r.Armored, hull = r.Hull;
            WeighHit(fromPos, Get(fromId), target, weapon, missile, r);
            int whole = absorbed + armored + hull;
            if (Bosses.Gavel(this, Get(fromId), target))
            {
                absorbed = armored = hull = 0;
                inHit.Clear();
                inHit.Add(("speakers_gavel", target, whole, true));
            }
            int unshared = hull;
            bool lit = Perks.LastLightUsed;
            hull = Bosses.Share(this, target, hull);
            if (target.Side == OpenSide.Player && hull < unshared) inHit.Add((Perks.LastLightUsed && !lit ? "last_light" : "anthem_shard", target, unshared - hull, true));
            target.ShieldArcs[(int)arc] -= absorbed;
            target.Hull -= hull;
            target.Ablative = Math.Max(0, target.Ablative - hull);
            if (target.Reactive > 0 && damage > 0 && (weapon == null || !weapon.NoDamage)) target.ReactiveUsed[(int)arc] = true;
            target.HitsTaken++;
            if (target.Marked > 0) target.Marked--;
            if (target.IsCommander && target.Alive && !saidHurt && BarkHurt != "" && target.Hull * 2 < target.MaxHull)
            {
                saidHurt = true;
                Log.Add(new OpenEvent { Kind = OpenEventKind.Comms, ShipId = target.Id, TargetId = -1, Text = BarkHurt });
            }
            if (target.IsCommander && hull > 0)
            {
                CommanderDamage.TryGetValue(source, out int sofar);
                CommanderDamage[source] = sofar + hull;
                var by = Get(fromId);
                if (by != null && by.Side == OpenSide.Player && by.Slot >= 0)
                {
                    CommanderDamageBySlot.TryGetValue(by.Slot, out int slotSofar);
                    CommanderDamageBySlot[by.Slot] = slotSofar + hull;
                }
            }
            hitRef = Log.Count + 1;
            Log.Add(new OpenEvent
            {
                Kind = OpenEventKind.Fired,
                PlateBlocked = target.Breached[(int)arc] ? 0 : Math.Min(armored, Math.Max(0, target.Armor[(int)arc] - target.Corroded)), ShipId = fromId, TargetId = target.Id, From = fromPos, To = target.Pos,
                Amount = hull, Absorbed = absorbed, Armored = armored, Arc = arc, Text = name, Missile = missile, Band = r.Band, Focus = r.Focus,
                Type = weapon != null ? weapon.Type : OpenDamage.Kinetic, Style = missile ? StyleOf(weapon) : weapon?.Family, Chain = chaining && !missile, Deflected = r.Deflected,
            });
            HitLanded(hitRef - 1);
            Bosses.Struck(this, Get(fromId), target, weapon, hull + absorbed);
            if (target.Alive && weapon != null && weapon.Snare && !target.IsCraft) Snare(target);
            if (target.Alive && weapon != null && weapon.Stacks > 0)
            {
                // what the shot leaves behind: plasma that got past the shields sets a fire, ion takes hold if it stripped a shield.
                // Your relics add to what you leave on them and take from what they leave on you.
                var shooter = Get(fromId);
                bool mine = shooter != null && shooter.Side == OpenSide.Player && target.Side == OpenSide.Enemy;
                if (weapon.Type == OpenDamage.Plasma && r.Past)
                {
                    int stacks = Warded(target, weapon.Stacks + (mine ? Perks.PlasmaStacks : 0));
                    target.Burning += stacks;
                    if (stacks > 0) target.BurnedBy = fromId;
                    if (stacks > 0) Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = -1, Amount = target.Burning, Text = $"BURNING {target.Burning}" });
                    if (mine && Perks.PlasmaStacks > 0) Activate(ActKey.PlasmaStacks, target, Perks.PlasmaStacks);
                }
                if (weapon.Type == OpenDamage.Acid && (r.Past || r.Armored > 0))
                {
                    // acid that reaches the plating eats it: armor off every side, for the rest of the fight
                    int stacks = Warded(target, weapon.Stacks);
                    target.Corroded += stacks;
                    if (stacks > 0) Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = -1, Amount = target.Corroded, Text = $"CORRODED {target.Corroded}" });
                }
                if (weapon.Type == OpenDamage.Ion)
                {
                    int stacks = r.Absorbed > 0 ? Warded(target, weapon.Stacks + (mine ? Perks.IonStacks : 0)) : 0;
                    target.Ionised += stacks;
                    if (stacks > 0) Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = -1, Amount = target.Ionised, Text = $"IONISED {target.Ionised}" });
                    if (stacks > 0 && mine && Perks.IonStacks > 0) Activate(ActKey.IonStacks, target, Perks.IonStacks);
                    if (mine && Perks.IonMarks > 0)
                    {
                        // the ion shows the rest of the fleet where to aim: marked until your next turn
                        MarkedId = target.Id;
                        target.Marked += Perks.IonMarks;
                        Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = target.Id, TargetId = -1, Amount = target.Marked, Text = $"MARKED {target.Marked}" });
                        Activate(ActKey.IonMarks, target, Perks.IonMarks);
                    }
                }
            }
            if (!target.Alive) Destroy(target, OpenLoss.Hit, fromId, hitRef);
            else if (hull >= CritThreshold) Critical(target, (int)arc, hitRef);
            return hull;
        }

        /// <summary>Put a salvo in flight from a ship toward a target. It first moves when the launching side's turn ends.</summary>
        public OpenMissile Launch(OpenShip from, OpenWeapon weapon, OpenShip target, int extra = 0)
        {
            OpenMissile first = null;
            bool racks = weapon.Salvo > 1 && from.Side == OpenSide.Player && Perks.Has("wide_racks");
            int count = Math.Max(1, weapon.Salvo) + (racks ? 2 : 0), before = Log.Count;
            for (int i = 0; i < count; i++)
            {
                // a swarm leaves side by side, so each rocket can be seen and shot at
                var side = OpenMath.Step(from.Pos, OpenMath.Norm(OpenMath.Bearing(from.Pos, target.Pos) + 90), (2 * i - (count - 1)) * 200);
                var m = new OpenMissile
                {
                    Id = nextMissile++, Side = from.Side, SourceId = from.Id, TargetId = target.Id, Pos = count > 1 ? side : from.Pos,
                    Damage = weapon.Damage + (i == 0 ? extra : 0), Speed = weapon.Speed, Name = weapon.Name, Source = weapon.Source, Weapon = weapon,
                };
                Missiles.Add(m);
                Log.Add(new OpenEvent { Kind = OpenEventKind.Launched, ShipId = from.Id, TargetId = target.Id, Amount = m.Id, From = m.Pos, To = target.Pos, Text = weapon.Name, Type = weapon.Type, Style = StyleOf(weapon) });
                first = first ?? m;
                Hunt(m);
            }
            Missiles.RemoveAll(x => !x.Alive);
            if (racks) Activate("wide_racks", from, 2, false, before);
            return first;
        }

        /// <summary>A hunter-killer takes the nearest enemy salvo, mine or decoy within its reach, and is spent with it.</summary>
        bool Hunt(OpenMissile m)
        {
            if (!m.Alive || m.Weapon == null || m.Weapon.Hunter <= 0) return false;
            OpenMissile prey = null;
            foreach (var o in Missiles)
                if (o.Alive && o.Side != m.Side && OpenMath.Dist(o.Pos, m.Pos) <= m.Weapon.Hunter && (prey == null || OpenMath.Dist(o.Pos, m.Pos) < OpenMath.Dist(prey.Pos, m.Pos))) prey = o;
            if (prey == null) return false;
            Log.Add(new OpenEvent { Kind = OpenEventKind.MissileMoved, ShipId = m.SourceId, TargetId = m.TargetId, Amount = m.Id, From = m.Pos, To = prey.Pos });
            prey.Alive = false;
            m.Alive = false;
            Log.Add(new OpenEvent { Kind = OpenEventKind.MissileLost, ShipId = prey.SourceId, TargetId = prey.TargetId, Amount = prey.Id, From = prey.Pos, To = prey.Pos, Text = "hunted down by " + m.Name });
            Log.Add(new OpenEvent { Kind = OpenEventKind.MissileLost, ShipId = m.SourceId, TargetId = m.TargetId, Amount = m.Id, From = prey.Pos, To = prey.Pos, Text = "spent" });
            return true;
        }

        static string StyleOf(OpenWeapon w) => w == null ? null : w.Mine ? "mine" : w.Seeker ? "seeker" : w.Blast > 0 ? "cluster" : null;

        /// <summary>Where a ship's mine would go: astern, clear of its base, inside the field.</summary>
        public Vec MineSpot(OpenShip from)
        {
            var at = OpenMath.Step(from.Pos, OpenMath.Norm(from.Heading + 180), from.Radius + 1500);
            return new Vec(Math.Max(-HalfWidth + 500, Math.Min(HalfWidth - 500, at.X)), Math.Max(-HalfHeight + 500, Math.Min(HalfHeight - 500, at.Y)));
        }

        /// <summary>Lay a mine astern of a ship. It waits there for the rest of the fight, or until flak sweeps it.</summary>
        public OpenMissile LayMine(OpenShip from, OpenWeapon weapon, int index = 0)
        {
            // a row: side by side across the stern, two and a half spans apart
            int n = Math.Max(1, weapon.MineRow);
            var spot = MineSpot(from);
            if (n > 1)
            {
                spot = OpenMath.Step(spot, OpenMath.Norm(from.Heading + 90), (2 * index - (n - 1)) * 1250);
                spot = new Vec(Math.Max(-HalfWidth + 500, Math.Min(HalfWidth - 500, spot.X)), Math.Max(-HalfHeight + 500, Math.Min(HalfHeight - 500, spot.Y)));
            }
            var m = new OpenMissile
            {
                Id = nextMissile++, Side = from.Side, SourceId = from.Id, TargetId = -1, Pos = spot, Mine = true, Decoy = weapon.Decoy > 0, Turns = weapon.Decoy,
                Damage = weapon.Damage, Speed = 0, Name = weapon.Name, Source = weapon.Source, Weapon = weapon,
            };
            Missiles.Add(m);
            Log.Add(new OpenEvent { Kind = OpenEventKind.MineLaid, ShipId = from.Id, TargetId = -1, Amount = m.Id, From = from.Pos, To = m.Pos, Text = weapon.Name, Style = "mine" });
            return m;
        }

        /// <summary>The decoy that draws off a salvo aimed at this ship: one of the ship's side within its reach; null if none.</summary>
        public OpenMissile DecoyFor(OpenShip target)
        {
            foreach (var d in Missiles)
                if (d.Alive && d.Decoy && d.Side == target.Side && OpenMath.Dist(d.Pos, target.Pos) - target.Radius <= d.Weapon.DecoyReach) return d;
            return null;
        }

        /// <summary>Whether a ship's straight move would set off a mine of the other side.</summary>
        public bool MineOnPath(OpenShip mover, Vec from, Vec to)
        {
            if (mover.IsCraft) return false;
            foreach (var m in Missiles)
                if (m.Alive && m.Mine && !m.Decoy && m.Side != mover.Side && OpenMath.SegmentHits(from, to, m.Pos, m.Weapon.Trigger + mover.Radius)) return true;
            return false;
        }

        /// <summary>
        /// A ship has moved from one point to another: any mine of the other side it passed within reach of goes off.
        /// Craft are too small to set one off. True if any did.
        /// </summary>
        bool CheckMines(OpenShip mover, Vec from, Vec to)
        {
            if (mover.IsCraft) return false;
            bool any = false;
            for (int i = 0; i < Missiles.Count; i++)
            {
                var m = Missiles[i];
                if (!m.Alive || !m.Mine || m.Decoy || m.Side == mover.Side || !mover.Alive) continue;
                if (!OpenMath.SegmentHits(from, to, m.Pos, m.Weapon.Trigger + mover.Radius)) continue;
                m.Alive = false;
                any = true;
                Log.Add(new OpenEvent { Kind = OpenEventKind.MissileLost, ShipId = m.SourceId, TargetId = -1, Amount = m.Id, From = m.Pos, To = m.Pos, Text = "set off by " + mover.Name });
                Burst(m.Pos, m.SourceId, m.Weapon.Blast, m.Damage, m.Name, m.Source, null, "mine");
            }
            if (any) Missiles.RemoveAll(x => !x.Alive);
            return any;
        }

        /// <summary>A warhead goes off: every ship whose base is within the blast (but the one it struck) is hit from there, friend or foe.</summary>
        void Burst(Vec at, int fromId, int radius, int damage, string name, string source, OpenShip except, string style)
        {
            Log.Add(new OpenEvent { Kind = OpenEventKind.Blast, ShipId = fromId, TargetId = -1, Amount = radius, From = at, To = at, Text = name, Style = style });
            int blast = Log.Count - 1;
            for (int i = 0, count = Ships.Count; i < count; i++)
            {
                var s = Ships[i];
                if (!s.Alive || s == except || OpenMath.Dist(at, s.Pos) - s.Radius > radius) continue;
                // Fuse Discipline: your own bursts leave your ships alone
                if (s.Side == OpenSide.Player && Perks.Has("fuse_discipline") && Get(fromId)?.Side == OpenSide.Player)
                {
                    Activate("fuse_discipline", s, damage, true, blast);
                    continue;
                }
                Hit(s.Pos == at ? new Vec(at.X + 1, at.Y) : at, fromId, damage, name, s, true, source);
            }
        }

        /// <summary>Turns a salvo still needs to arrive, counting the flight at the end of this side's turn as one.</summary>
        public int TurnsToImpact(OpenMissile m)
        {
            var t = Get(m.TargetId);
            if (t == null || !t.Alive) return 0;
            int gap = Math.Max(0, OpenMath.Dist(m.Pos, t.Pos) - t.Radius);
            return Math.Max(1, (gap + m.Speed - 1) / m.Speed);
        }

        /// <summary>
        /// Every salvo of one side flies its speed toward its target. One that reaches it hits (from the direction it
        /// came in); one whose path crosses a wreck or rock is lost on it; one whose target is gone is lost.
        /// </summary>
        void FlyMissiles(OpenSide side)
        {
            foreach (var s in Ships.ToArray()) if (s.Side != side) s.PointDefenceUsed = false;
            foreach (var m in Missiles.ToArray())
            {
                if (!m.Alive || m.Side != side || m.Mine) continue;
                var t = Get(m.TargetId);
                bool seeker = m.Weapon != null && m.Weapon.Seeker && (t == null || t.JammerRange == 0);
                var lure = t != null && t.Alive ? DecoyFor(t) : null;
                if (lure != null)
                {
                    // a decoy has it: it flies at the decoy and is lost there
                    int away = OpenMath.Dist(m.Pos, lure.Pos);
                    var to = OpenMath.Toward(m.Pos, lure.Pos, m.Speed);
                    Log.Add(new OpenEvent { Kind = OpenEventKind.MissileMoved, ShipId = m.SourceId, TargetId = m.TargetId, Amount = m.Id, From = m.Pos, To = to });
                    m.Pos = to;
                    if (away <= m.Speed)
                    {
                        m.Alive = false;
                        Log.Add(new OpenEvent { Kind = OpenEventKind.MissileLost, ShipId = m.SourceId, TargetId = m.TargetId, Amount = m.Id, From = to, To = to, Text = "drawn off by a decoy" });
                    }
                    continue;
                }
                if ((t == null || !t.Alive) && seeker)
                {
                    // a seeker whose target is gone takes the nearest enemy ship left
                    t = null;
                    foreach (var s in Ships.ToArray())
                        if (s.Alive && s.Side != m.Side && !s.IsCraft && (t == null || OpenMath.Dist(m.Pos, s.Pos) < OpenMath.Dist(m.Pos, t.Pos))) t = s;
                    if (t != null)
                    {
                        m.TargetId = t.Id;
                        Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = t.Id, TargetId = -1, Amount = m.Id, Text = "SEEKER LOCKS ON" });
                    }
                }
                if (t == null || !t.Alive)
                {
                    m.Alive = false;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.MissileLost, ShipId = m.SourceId, TargetId = m.TargetId, Amount = m.Id, From = m.Pos, To = m.Pos, Text = "target gone" });
                    continue;
                }
                int dist = OpenMath.Dist(m.Pos, t.Pos);
                bool arrives = dist - t.Radius <= m.Speed;
                var end = arrives || dist == 0 ? t.Pos
                    : new Vec(m.Pos.X + (int)((long)(t.Pos.X - m.Pos.X) * m.Speed / dist), m.Pos.Y + (int)((long)(t.Pos.Y - m.Pos.Y) * m.Speed / dist));
                var rock = seeker ? null : Sight(m.Pos, end);
                if (rock != null)
                {
                    // lost on the near face of whatever was in the way
                    int along = Math.Max(0, OpenMath.Dist(m.Pos, rock.Pos) - rock.Radius);
                    int full = Math.Max(1, OpenMath.Dist(m.Pos, end));
                    var stopAt = new Vec(m.Pos.X + (int)((long)(end.X - m.Pos.X) * along / full), m.Pos.Y + (int)((long)(end.Y - m.Pos.Y) * along / full));
                    Log.Add(new OpenEvent { Kind = OpenEventKind.MissileMoved, ShipId = m.SourceId, TargetId = m.TargetId, Amount = m.Id, From = m.Pos, To = stopAt });
                    m.Pos = stopAt;
                    m.Alive = false;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.MissileLost, ShipId = m.SourceId, TargetId = m.TargetId, Amount = m.Id, From = stopAt, To = stopAt, Text = rock.Name.ToLowerInvariant() });
                    continue;
                }
                var from = m.Pos;
                Log.Add(new OpenEvent { Kind = OpenEventKind.MissileMoved, ShipId = m.SourceId, TargetId = m.TargetId, Amount = m.Id, From = from, To = end });
                m.Pos = end;
                if (Hunt(m)) continue;
                OpenShip gunner = null;
                foreach (var s in Ships.ToArray())
                    if (s.Alive && s.Side != m.Side && s.PointDefence > 0 && !s.PointDefenceUsed && OpenMath.Dist(s.Pos, end) - s.Radius <= s.PointDefence) { gunner = s; break; }
                if (gunner != null)
                {
                    // point defence: the first salvo to end its flight inside its reach is shot down
                    gunner.PointDefenceUsed = true;
                    m.Alive = false;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.MissileLost, ShipId = m.SourceId, TargetId = m.TargetId, Amount = m.Id, From = end, To = end, Text = "shot down by " + gunner.Name + "'s point defence" });
                    continue;
                }
                if (!arrives) continue;
                m.Alive = false;
                if (t.Guarding)
                {
                    // point defence: a ship on guard shoots down the salvo aimed at it, and that is its guard spent
                    t.Guarding = false;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.MissileLost, ShipId = m.SourceId, TargetId = m.TargetId, Amount = m.Id, From = end, To = end, Text = "shot down by " + t.Name });
                    continue;
                }
                Hit(from, m.SourceId, m.Damage, m.Name, t, true, out int hitRef, m.Source, false, m.Weapon);
                if (m.Weapon != null) Warhead(m, t, from, end, hitRef);
                if (m.Weapon != null && m.Weapon.Blast > 0 && m.Weapon.BlastDamage > 0) Burst(end, m.SourceId, m.Weapon.Blast, m.Weapon.BlastDamage, m.Name, m.Source, t, "cluster");
                if (Outcome == OpenOutcome.Ongoing && CheckOver()) break;
            }
            Missiles.RemoveAll(x => !x.Alive);
        }

        /// <summary>What a newer warhead does where it lands: a breach, a boarding party, an ion or gravity field.</summary>
        void Warhead(OpenMissile m, OpenShip t, Vec from, Vec at, int hitRef)
        {
            var w = m.Weapon;
            if (t.Alive && !t.IsCraft && w.BreachHit)
            {
                int arc = (int)OpenMath.ArcOf(t.Pos, t.Heading, from);
                if (t.Armor[arc] > 0 && !t.Breached[arc])
                {
                    t.Breached[arc] = true;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = t.Id, TargetId = -1, Amount = arc, Arc = (OpenArc)arc, Text = "ARMOR BREACHED", Effect = OpenEffect.Breach, HitRef = hitRef });
                }
            }
            if (t.Alive && w.Disable > 0)
            {
                OpenWeapon gun = null;
                foreach (var g in t.Weapons)
                    if (!g.Missile && g.Disabled == 0 && (gun == null || g.Damage > gun.Damage)) gun = g;
                if (gun != null)
                {
                    gun.Disabled = w.Disable;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = t.Id, TargetId = -1, Amount = w.Disable, Effect = OpenEffect.Weapon, HitRef = hitRef, DisabledGun = gun.Name, Text = $"BOARDED  {gun.Name.ToUpperInvariant()} HELD {w.Disable} TURNS" });
                }
            }
            if (w.Blast <= 0 || (w.BlastIonise <= 0 && w.BlastStrip <= 0 && w.BlastPull <= 0)) return;
            if (w.BlastDamage <= 0) Log.Add(new OpenEvent { Kind = OpenEventKind.Blast, ShipId = m.SourceId, TargetId = -1, Amount = w.Blast, From = at, To = at, Text = m.Name, Style = "cluster" });
            foreach (var s in Ships.ToArray())
            {
                if (!s.Alive || s.IsCraft || (s != t && OpenMath.Dist(at, s.Pos) - s.Radius > w.Blast)) continue;
                if (w.BlastStrip > 0)
                    for (int a = 0; a < 4; a++) s.ShieldArcs[a] = Math.Max(0, s.ShieldArcs[a] - w.BlastStrip);
                int stacks = Warded(s, w.BlastIonise);
                if (stacks > 0)
                {
                    s.Ionised += stacks;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = s.Id, TargetId = -1, Amount = s.Ionised, Text = $"IONISED {s.Ionised}" });
                }
                if (w.BlastPull > 0 && s != t) Shove(at, s, w.BlastPull, true);
            }
        }

        /// <param name="killer">The ship that did it (for a salvo, the ship that launched it; for a fire, the ship that set it), or -1.</param>
        void Destroy(OpenShip ship, OpenLoss loss, int killer = -1, int hitRef = 0)
        {
            if (ship.IsCommander && BarkDeath != "") Log.Add(new OpenEvent { Kind = OpenEventKind.Comms, ShipId = ship.Id, TargetId = -1, Text = BarkDeath });
            Log.Add(new OpenEvent { Kind = OpenEventKind.Destroyed, ShipId = ship.Id, TargetId = killer == ship.Id ? -1 : killer, Loss = loss, HitRef = hitRef });
            Bosses.Destroyed(this, ship);
            Telegraphs.RemoveAll(t => t.Width > 0 && t.ShipId == ship.Id); // its lane goes with it
            ship.Charging = false;
            if (ship.Side == OpenSide.Enemy && !ship.IsCraft && Perks.Has("contagion_logic") && (ship.Burning > 0 || ship.Ionised > 0 || ship.Corroded > 0 || ship.Marked > 0))
            {
                // Contagion Logic: what it carried passes to the nearest of its fleet within 4 spans
                OpenShip heir = null;
                foreach (var o in Ships.ToArray())
                    if (o != ship && o.Alive && !o.IsCraft && o.Side == OpenSide.Enemy && OpenMath.Dist(o.Pos, ship.Pos) - o.Radius - ship.Radius <= 4 * OpenMath.Span
                        && (heir == null || OpenMath.Dist(o.Pos, ship.Pos) < OpenMath.Dist(heir.Pos, ship.Pos))) heir = o;
                if (heir != null)
                {
                    heir.Burning += ship.Burning;
                    if (ship.Burning > 0) heir.BurnedBy = ship.BurnedBy;
                    heir.Ionised += ship.Ionised;
                    heir.Corroded += ship.Corroded;
                    heir.Marked += ship.Marked;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = heir.Id, TargetId = -1, Text = "CONTAGION" });
                    Activate("contagion_logic", heir);
                }
            }
            // A ship's abilities go with it; fleet orders belong to the fleet and stay.
            ship.Guarding = false;
            if (ship.Side == OpenSide.Enemy && !ship.IsCraft && ship.Burning > 0 && Perks.BurnSpread > 0)
                foreach (var o in Ships.ToArray())
                {
                    // a burning wreck sets fire to its neighbours
                    if (o == ship || !o.Alive || o.IsCraft || o.Side != OpenSide.Enemy) continue;
                    if (OpenMath.Dist(o.Pos, ship.Pos) - o.Radius - ship.Radius > BurnSpreadReach) continue;
                    o.Burning += Perks.BurnSpread;
                    o.BurnedBy = ship.BurnedBy;
                    Log.Add(new OpenEvent { Kind = OpenEventKind.Boost, ShipId = o.Id, TargetId = -1, Amount = o.Burning, Text = $"BURNING {o.Burning}" });
                    Activate(ActKey.BurnSpread, o, Perks.BurnSpread);
                }
        }

        bool CheckOver()
        {
            if (Outcome != OpenOutcome.Ongoing) return true;
            Bosses.CheckPhase(this);
            bool player = false, enemy = false;
            foreach (var s in Ships.ToArray())
            {
                if (!s.Alive || s.IsCraft) continue;
                if (s.Side == OpenSide.Player) player = true;
                else enemy = true;
            }
            if (player && enemy) return false;
            Outcome = player ? OpenOutcome.Victory : OpenOutcome.Defeat;
            Log.Add(new OpenEvent { Kind = OpenEventKind.Over, ShipId = -1, TargetId = -1 });
            return true;
        }
    }

    static class OpenShipQuestions
    {
        public static bool NoRoomAhead(this OpenShip ship, OpenBattle battle, int spans = 1)
        {
            var end = battle.Trace(ship, ship.FacingNow, spans * OpenMath.Span, out _);
            return end == ship.Pos;
        }
    }
}
