using NUnit.Framework;
using Silence.Core.Open;

namespace Silence.Tests
{
    /// <summary>Taking back a move: until any ship acts, the turn ends, or a move picks something up or sets something off.</summary>
    public class UndoMoveTests
    {
        static OpenBattle Duel(out OpenShip flag, out OpenShip target, int tx, int ty)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            target = b.Add(new OpenShip
            {
                Name = "Target", Side = OpenSide.Enemy, Radius = 500, Hull = 20, MaxHull = 20,
                Armor = new[] { 3, 1, 0, 1 }, MaxSpeed = 2, Agility = 45,
            }, tx, ty, 180, 0);
            return b;
        }

        [Test]
        public void UndoRestoresPositionMoveAndFacing()
        {
            var b = Duel(out var flag, out _, 0, -9000);
            b.Start();
            Assert.IsFalse(b.CanUndo, "nothing to take back yet");
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(3000, 3000)));
            Assert.IsNull(b.Face(flag.Id, 90), "a turn after the move goes back with it");
            Assert.IsTrue(b.CanUndo);
            Assert.IsNull(b.UndoMove());
            Assert.AreEqual(new Vec(0, 0), flag.Pos);
            Assert.AreEqual(6000, flag.MoveLeft);
            Assert.AreEqual(0, flag.MovedThisTurn);
            Assert.AreEqual(0, flag.Heading);
            Assert.IsFalse(b.CanUndo);
            Assert.IsNotNull(b.UndoMove(), "nothing left to take back");
        }

        [Test]
        public void UndoWalksBackMovesNewestFirstAcrossShips()
        {
            var b = Duel(out var flag, out _, 0, -9000);
            var friend = b.Add(OpenContent.Flagship(), -6000, 0, 0, 0);
            b.Start();
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(2000, 0)));
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(4000, 0)));
            Assert.IsNull(b.MoveTo(friend.Id, new Vec(-6000, 3000)));
            Assert.AreEqual(friend.Id, b.UndoShip);
            Assert.IsNull(b.UndoMove());
            Assert.AreEqual(new Vec(-6000, 0), friend.Pos);
            Assert.AreEqual(new Vec(4000, 0), flag.Pos, "the flagship's moves stand until their turn comes");
            Assert.IsNull(b.UndoMove());
            Assert.AreEqual(new Vec(2000, 0), flag.Pos);
            Assert.AreEqual(4000, flag.MoveLeft);
            Assert.IsNull(b.UndoMove());
            Assert.AreEqual(new Vec(0, 0), flag.Pos);
            Assert.AreEqual(6000, flag.MoveLeft);
        }

        [Test]
        public void UndoIsGoneOnceAnyShipActs()
        {
            var b = Duel(out var flag, out var target, 0, 4000);
            b.Start();
            var guns = b.Grant(flag, OpenContent.DeckGuns());
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(2000, 0)));
            Assert.IsTrue(b.CanUndo);
            Assert.IsNull(b.Use(flag.Id, guns, OpenChoice.At(target.Id)));
            Assert.IsFalse(b.CanUndo, "the shot was taken from where the ship stands now");
        }

        [Test]
        public void EndingTheTurnClearsUndo()
        {
            var b = Duel(out var flag, out _, 0, -9000);
            b.Start();
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(2000, 0)));
            b.EndTurn();
            Assert.IsFalse(b.CanUndo);
        }

        [Test]
        public void AMoveThatPicksUpSalvageCannotBeTakenBack()
        {
            var b = Duel(out var flag, out _, 0, -9000);
            b.Rocks.Add(new OpenRock { Name = "Crate", Pos = new Vec(3500, 0), Radius = 300, Scrap = 4 });
            b.Start();
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(-2000, 0)));
            Assert.IsTrue(b.CanUndo, "an empty stretch of space");
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(1500, 0)));
            Assert.AreEqual(4, b.Salvage);
            Assert.IsFalse(b.CanUndo, "the crate is aboard: this move and the ones before it stand");
        }

        [Test]
        public void UndoLeavesEnemyIntentsUntouched()
        {
            var b = Duel(out var flag, out var target, 0, -9000);
            b.Start();
            int intent = target.IntentTargetId;
            var pos = target.Pos;
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(3000, 3000)));
            Assert.IsNull(b.UndoMove());
            Assert.AreEqual(intent, target.IntentTargetId);
            Assert.AreEqual(pos, target.Pos);
        }
    }
}
