using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>Small things the audit and the content plan left open: an officer's craft bonus and a commander's point defence on the field, and Smuggler's Lane.</summary>
    public class LooseEndTests
    {
        [Test]
        public void AnOfficerWhoDrillsTheFlightCrewsMakesYourCraftHitHarderOnTheField()
        {
            var c = ContentLoader.Load("concord");
            var drill = c.Officers.First(o => o.CraftBonus > 0);
            OpenBattle Build(bool with)
            {
                var r = RunRules.NewRun(5, c);
                r.Field = true;
                r.Officers.Clear();
                if (with) r.Officers.Add(new OfficerState { Id = drill.Id });
                Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
                Assert.AreEqual(RunPhase.Battle, r.Phase);
                return FieldBattle.Build(r, c);
            }
            Assert.AreEqual(Build(false).PlayerCraft.Weapons[0].Damage + drill.CraftBonus, Build(true).PlayerCraft.Weapons[0].Damage);
        }

        [Test]
        public void ACommanderRefittedWithPointDefenceTakesOneLessFromCraft()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            var foe = b.Add(new OpenShip { Name = "Commander", Art = "asc_escort", Side = OpenSide.Enemy, Radius = 600, Hull = 30, MaxHull = 30 }, 6000, 0, 180, 0);
            int plain = b.Resolve(flag.Pos, flag, 4, foe, "craft").Hull;
            foe.CraftWard = 1;
            Assert.AreEqual(plain - 1, b.Resolve(flag.Pos, flag, 4, foe, "craft").Hull);
            Assert.AreEqual(plain, b.Resolve(flag.Pos, flag, 4, foe, "guns").Hull, "only craft");
        }

        [Test]
        public void SmugglersLaneMakesTheFirstJumpOfASectorFreeAndUnseen()
        {
            var c = ContentLoader.Load("ascendancy");
            Assert.IsNotNull(c.Relics.Find(x => x.Perk == "smugglers_lane"));
            for (long seed = 1; seed <= 40; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                r.Field = true;
                var from = r.Nodes.FirstOrDefault(n => n.Jumps.Any(j => !n.Next.Contains(j)));
                if (from == null) continue;
                r.CurrentNode = from.Id;
                r.Phase = RunPhase.Map;
                int jump = from.Jumps.First(j => !from.Next.Contains(j));
                Assert.IsTrue(RunRules.IsJump(r, jump));
                int hull = r.Ships.Sum(s => s.Hull), rival = r.ConcordProgress, third = r.ChorusProgress;
                r.Nemesis.Node = -1; // no commander to slip past: that is a delay of its own
                r.Relics.Add("smugglers_lane");
                Assert.IsNull(RunRules.Travel(r, c, jump));
                Assert.AreEqual(hull, r.Ships.Sum(s => s.Hull), "no hull lost");
                Assert.AreEqual(rival, r.ConcordProgress, "the rival does not gain");
                Assert.AreEqual(third, r.ChorusProgress);
                Assert.AreEqual(r.Sector, r.SmugglerSector, "once a sector");
                return;
            }
            Assert.Fail("no map in 40 seeds had a jump lane");
        }
    }
}
