using NUnit.Framework;
using Silence.Core.Run;

namespace Silence.Tests
{
    /// <summary>The Chorus opens as a fleet to command once any run reaches the second sector.</summary>
    public class ChorusUnlockTests
    {
        static RunState Over(int sector, RunResult result)
            => new RunState { Sector = sector, Phase = RunPhase.Over, Result = result };

        static RunContent C => new RunContent();

        [Test]
        public void ANewProfileHasTheChorusClosed() => Assert.IsFalse(Unlocks.ChorusOpen(new Profile()));

        [Test]
        public void ARunLostInSectorOneLeavesItClosed()
        {
            var p = new Profile();
            var r = Over(1, RunResult.Defeat);
            Unlocks.Record(r, C, p);
            Assert.IsFalse(Unlocks.ChorusOpen(p));
            Assert.IsFalse(r.OpenedChorus);
        }

        [Test]
        public void ReachingSectorTwoOpensTheChorus()
        {
            var p = new Profile();
            var r = Over(2, RunResult.Defeat);
            Unlocks.Record(r, C, p);
            Assert.IsTrue(Unlocks.ChorusOpen(p));
            Assert.IsTrue(r.OpenedChorus, "the run that opened it says so");
            var next = Over(3, RunResult.Defeat);
            Unlocks.Record(next, C, p);
            Assert.IsFalse(next.OpenedChorus, "only once");
        }

        [Test]
        public void AProfileWithAWinAlreadyHasIt()
            => Assert.IsTrue(Unlocks.ChorusOpen(new Profile { Wins = 1 }));
    }
}
