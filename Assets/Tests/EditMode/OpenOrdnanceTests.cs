using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>Ordnance on the field: seeker salvoes, warheads that burst, and mines.</summary>
    public class OpenOrdnanceTests
    {
        static OpenShip Sitter(string name = "Sitter") => new OpenShip
        {
            Name = name, Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 500, Hull = 30, MaxHull = 30,
            Armor = new[] { 0, 0, 0, 0 }, Agility = 0,
        };

        static OpenBattle Duel(out OpenShip flag, out OpenShip target, int distance)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            flag.Shields = flag.MaxShields = 0;
            flag.Armor = new[] { 0, 0, 0, 0 };
            target = b.Add(Sitter(), distance, 0, 180, 0);
            return b;
        }

        [Test]
        public void ASeekerSteersRoundARockThatStopsAPlainSalvo()
        {
            var b = Duel(out var flag, out var target, 20000);
            b.Rocks.Add(new OpenRock { Name = "Wreck", Pos = new Vec(10000, 0), Radius = 1500 });
            b.Start();
            var plain = b.Launch(flag, OpenContent.MissileSalvo().Weapon, target);
            var seeker = b.Launch(flag, OpenContent.SeekerSalvo().Weapon, target);
            b.EndTurn();
            Assert.IsFalse(plain.Alive, "the plain salvo is lost on the wreck");
            Assert.IsTrue(seeker.Alive, "the seeker goes round it");
            Assert.AreEqual(12000, seeker.Pos.X, "and flies its 12 spans");
            b.EndTurn();
            Assert.AreEqual(27, target.Hull, "3 dmg when it lands");
        }

        [Test]
        public void ASeekerWhoseTargetIsGoneTakesTheNearestEnemy()
        {
            var b = Duel(out var flag, out var target, 30000);
            var near = b.Add(Sitter("Near"), 14000, 3000, 180, 0);
            var far = b.Add(Sitter("Far"), -30000, 0, 0, 0);
            b.Start();
            var plain = b.Launch(flag, OpenContent.MissileSalvo().Weapon, target);
            var seeker = b.Launch(flag, OpenContent.SeekerSalvo().Weapon, target);
            target.Hull = 0;
            b.EndTurn();
            Assert.IsFalse(plain.Alive, "a plain salvo goes adrift");
            Assert.AreEqual(near.Id, seeker.TargetId, "the seeker takes the nearest enemy ship left");
            Assert.AreNotEqual(far.Id, seeker.TargetId);
        }

        [Test]
        public void AClusterTorpedoBurstsOnEveryOtherShipNearItsTargetYoursToo()
        {
            var b = Duel(out var flag, out var target, 6000);
            var beside = b.Add(Sitter("Beside"), 6000, 2500, 180, 0);
            var clear = b.Add(Sitter("Clear"), 6000, -9000, 180, 0);
            var escort = b.Add(new OpenShip { Name = "Escort", Art = "asc_escort", Side = OpenSide.Player, Radius = 500, Hull = 14, MaxHull = 14, MaxSpeed = 6, Armor = new[] { 0, 0, 0, 0 } }, 3500, 0, 0, 0);
            b.Start();
            b.Launch(flag, OpenContent.ClusterTorpedo().Weapon, target);
            b.EndTurn();
            Assert.AreEqual(26, target.Hull, "4 to the ship it strikes, and no burst on top");
            Assert.AreEqual(28, beside.Hull, "2 to a ship within 3 spans");
            Assert.AreEqual(30, clear.Hull, "nothing further off");
            Assert.AreEqual(12, escort.Hull, "your own ship in the burst is hit as well");
            Assert.AreEqual(flag.MaxHull, flag.Hull, "the flagship is out of it");
        }

        [Test]
        public void AMineWaitsAsternAndGoesOffWhenAnEnemyMovesClose()
        {
            var b = Duel(out var flag, out var target, 12000);
            var layer = b.Grant(flag, OpenContent.LayMines());
            b.Start();
            int heat = flag.Heat;
            Assert.IsNull(b.Use(flag.Id, layer, OpenChoice.None));
            Assert.AreEqual(heat + 1, flag.Heat);
            Assert.AreEqual(1, b.Missiles.Count);
            var mine = b.Missiles[0];
            Assert.IsTrue(mine.Mine);
            Assert.AreEqual(b.MineSpot(flag), mine.Pos);
            Assert.Less(mine.Pos.X, 0, "astern of a ship facing east");
            Assert.IsNotNull(b.Use(flag.Id, layer, OpenChoice.None), "the racks rest two turns");

            // craft are too small to set it off
            var craft = b.Add(new OpenShip { Name = "Gunship", Side = OpenSide.Enemy, IsCraft = true, Hull = 3, MaxHull = 3, Radius = 300, Move = 3000, Armor = new[] { 0, 0, 0, 0 } }, mine.Pos.X, 9000, 0, 0);
            b.EnemyMove(craft, new Vec(mine.Pos.X, 800));
            Assert.IsTrue(mine.Alive, "a craft passes over it");

            // an enemy ship passing wide of it leaves it be; one passing close sets it off
            b.EnemyMove(target, new Vec(12000, 6000));
            Assert.IsTrue(mine.Alive);
            b.EnemyMove(target, new Vec(mine.Pos.X - 6000, -1500));
            Assert.IsFalse(mine.Alive, "its move passed within 2 spans");
            Assert.IsEmpty(b.Missiles);
            Assert.AreEqual(30, target.Hull, "it had moved on out of the blast by the time it ended its move");
        }

        [Test]
        public void AMineHitsEveryShipInItsBlastYoursToo()
        {
            var b = Duel(out var flag, out var target, 12000);
            b.Start();
            var mine = b.LayMine(flag, OpenContent.LayMines().Weapon);
            b.EnemyMove(target, new Vec(mine.Pos.X, 1500));
            Assert.IsFalse(mine.Alive);
            Assert.AreEqual(25, target.Hull, "5 to the ship that set it off");
            Assert.AreEqual(flag.MaxHull - 5, flag.Hull, "and 5 to the ship that laid it, still within 3 spans");
        }

        [Test]
        public void AMineLayerCanBeUpgradedAndSaysWhatItDoesNow()
        {
            var a = OpenContent.LayMines();
            Assert.IsTrue(RunRules.UpgradeFits(a, "damage"));
            Assert.IsTrue(RunRules.UpgradeFits(a, "quick"));
            Assert.IsFalse(RunRules.UpgradeFits(a, "range"));
            Assert.AreEqual(a.Text, FieldBattle.MineText(a), "the written text matches its numbers");
            Assert.AreEqual(OpenContent.SeekerSalvo().Text, FieldBattle.GunText(OpenContent.SeekerSalvo()));
            Assert.AreEqual(OpenContent.ClusterTorpedo().Text, FieldBattle.GunText(OpenContent.ClusterTorpedo()));
        }

        [Test]
        public void AnEnemyMinelayerLaysAMineAsternEveryThirdTurnWhileYouAreNear()
        {
            var b = Duel(out var flag, out var target, 9000);
            target.MineEvery = 3;
            target.MineWeapon = new OpenWeapon { Name = "Mine", Mine = true, Damage = 4, Trigger = 2000, Blast = 3000 };
            b.Start();
            OpenAi.Fire(b, target);
            Assert.AreEqual(1, b.Missiles.Count, "it lays one at once");
            var mine = b.Missiles[0];
            Assert.AreEqual(OpenSide.Enemy, mine.Side);
            Assert.Greater(mine.Pos.X, target.Pos.X, "astern of a ship facing west");
            OpenAi.Fire(b, target);
            OpenAi.Fire(b, target);
            Assert.AreEqual(1, b.Missiles.Count, "and waits two turns");
            target.Pos = new Vec(9000, 8000);
            OpenAi.Fire(b, target);
            Assert.AreEqual(2, b.Missiles.Count);

            var far = Duel(out _, out var loner, 30000);
            loner.MineEvery = 3;
            loner.MineWeapon = target.MineWeapon;
            far.Start();
            OpenAi.Fire(far, loner);
            Assert.IsEmpty(far.Missiles, "none while your ships are far off");
        }

        [Test]
        public void YourMoveThroughAnEnemyMineSetsItOffAndTheGameSaysSoFirst()
        {
            var b = Duel(out var flag, out var target, 20000);
            b.Start();
            var mine = b.LayMine(target, new OpenWeapon { Name = "Mine", Mine = true, Damage = 4, Trigger = 2000, Blast = 3000 });
            mine.Pos = new Vec(4000, 1000);
            Assert.IsTrue(b.MineOnPath(flag, flag.Pos, new Vec(6000, 0)));
            Assert.IsFalse(b.MineOnPath(flag, flag.Pos, new Vec(0, -6000)));
            Assert.IsFalse(b.MineOnPath(target, target.Pos, new Vec(4000, 1000)), "its own side's mine is no danger to it");
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(6000, 0)), "the move is allowed");
            Assert.IsFalse(mine.Alive);
            Assert.AreEqual(flag.MaxHull - 4, flag.Hull);
        }

        [Test]
        public void AGateFightBringsSeekersAndAMinelayerAnOrdinaryFightNeither()
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(3, c);
            r.Field = true;
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            var plain = FieldBattle.Build(r, c);
            Assert.IsFalse(plain.Ships.Any(s => s.MineEvery > 0 || s.Weapons.Any(w => w.Seeker || w.Blast > 0)), "an ordinary fight has plain torpedoes and no mines");
            r.PendingEncounter = c.Encounters.First(e => e.Tier == 3 && e.Units.Count >= 2).Id;
            var gate = FieldBattle.Build(r, c);
            var foes = gate.Ships.Where(s => s.Side == OpenSide.Enemy && !s.IsCraft).ToList();
            Assert.AreEqual(1, foes.Count(s => s.MineEvery > 0), "one minelayer");
            Assert.IsTrue(foes.Single(s => s.MineEvery > 0).FlakReach > 0, "the picket");
            foreach (var w in foes.SelectMany(s => s.Weapons).Where(w => w.Missile))
                Assert.IsTrue(w.Seeker || w.Blast > 0, w.Name + " is a seeker or bursts");
        }

        [Test]
        public void TheEscortStartsEveryFieldRunWithASeekerSalvo([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var r = RunRules.NewRun(3, c);
            r.Field = true;
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            var b = FieldBattle.Build(r, c);
            var escort = b.Ships.Where(s => s.Side == OpenSide.Player && !s.IsCraft).ElementAt(1);
            Assert.IsTrue(escort.Abilities.Any(a => a.Weapon != null && a.Weapon.Seeker), "missiles from the first fight");
            foreach (var id in new[] { "seeker_salvo", "cluster_torpedo", "lay_mines" })
                Assert.IsTrue(c.Rewards.Any(x => x.Card == id) && FieldBattle.Works(id), id);
            Assert.IsTrue(c.Modules.Any(m => m.Cards.Contains("lay_mines")) && c.Modules.Any(m => m.Cards.Contains("cluster_torpedo")));
        }
    }
}
