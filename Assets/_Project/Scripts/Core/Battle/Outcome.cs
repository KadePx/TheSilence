namespace Silence.Core.Battle
{
    /// <summary>How a battle ended. Withdrawal: neither side could finish the other in time.</summary>
    public enum BattleOutcome { Ongoing, Victory, Defeat, Withdrawal }

    /// <summary>What an enemy ship's template says it does on a turn of its cycle (<see cref="IntentStep"/>).</summary>
    public enum IntentKind { Broadside, Maneuver, LaunchTorpedo, TorpedoRun, CraftAttack, LaunchCraft, PatchUp, JointFire }
}
