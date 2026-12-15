using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>
    /// R6 (Docs/CoreReview.md): fights open within reach, and some open in another shape: a pincer from both edges,
    /// an ambush on your flank (never in the first sector), or a column crossing your bows.
    /// </summary>
    public class EncounterSetupTests
    {
        static RunState At(RunContent c, string encounter, int sector, long seed = 5, int extraShips = 0)
        {
            var r = RunRules.NewRun(seed, c);
            r.Field = true;
            r.Sector = sector;
            r.PendingEncounter = encounter;
            r.PendingHazard = "";
            r.Phase = RunPhase.Battle;
            for (int i = 0; i < extraShips; i++)
            {
                var e = r.Ships[1];
                r.Ships.Add(new ShipState { Unit = e.Unit, Name = e.Name + " " + (i + 2), Hull = e.Hull, MaxHull = e.MaxHull });
            }
            return r;
        }

        static List<OpenShip> Foes(OpenBattle b) => b.Ships.Where(s => s.Side == OpenSide.Enemy && !s.IsCraft).ToList();
        static List<OpenShip> Mine(OpenBattle b) => b.Ships.Where(s => s.Side == OpenSide.Player).ToList();

        [Test]
        public void EverySetupInTheContentIsOneTheFieldKnows()
        {
            foreach (string faction in new[] { ContentLoader.Ascendancy, ContentLoader.Concord, ContentLoader.Chorus })
            {
                var c = ContentLoader.Load(faction);
                foreach (var e in c.Encounters)
                    CollectionAssert.Contains(FieldBattle.Setups, e.Setup, $"{faction} {e.Id}");
                int tagged = c.Encounters.Count(e => (e.Tier == 1 || e.Tier == 2) && e.Boss == "" && e.Setup != "line");
                int all = c.Encounters.Count(e => (e.Tier == 1 || e.Tier == 2) && e.Boss == "");
                Assert.GreaterOrEqual(tagged * 4, all, $"{faction}: about a third of the tier 1 and 2 fights have a setup");
                Assert.IsFalse(c.Encounters.Any(e => e.Setup == "flank" && e.Sector <= 1), $"{faction}: no first-sector fight is tagged as an ambush");
            }
        }

        [Test]
        public void EachSetupPlacesEveryEnemyInsideTheTableAndClearOfRocks()
        {
            var seen = new HashSet<string>();
            foreach (string faction in new[] { ContentLoader.Ascendancy, ContentLoader.Concord, ContentLoader.Chorus })
            {
                var c = ContentLoader.Load(faction);
                foreach (var e in c.Encounters.Where(e => e.Tier >= 0 && e.Tier <= 2 && e.Boss == ""))
                    for (long seed = 1; seed <= 3; seed++)
                    {
                        var b = FieldBattle.Build(At(c, e.Id, 2, seed, extraShips: (int)seed), c);
                        seen.Add(b.Setup);
                        string at = $"{faction} {e.Id} seed {seed} ({b.Setup})";
                        foreach (var s in b.Ships)
                        {
                            Assert.LessOrEqual(System.Math.Abs(s.Pos.X) + s.Radius, b.HalfWidth, at + ": " + s.Name + " inside the table");
                            Assert.LessOrEqual(System.Math.Abs(s.Pos.Y) + s.Radius, b.HalfHeight, at + ": " + s.Name + " inside the table");
                            foreach (var rock in b.Rocks)
                                Assert.GreaterOrEqual(OpenMath.Dist(rock.Pos, s.Pos), rock.Radius + s.Radius, at + ": " + s.Name + " clear of rock");
                            foreach (var o in b.Ships)
                                if (o != s) Assert.GreaterOrEqual(OpenMath.Dist(o.Pos, s.Pos), o.Radius + s.Radius, at + ": " + s.Name + " clear of " + o.Name);
                        }
                    }
            }
            CollectionAssert.AreEquivalent(FieldBattle.Setups, seen, "every setup is used somewhere");
        }

        [Test]
        public void YourLineStartsCloserAndALineSetupLeavesAboutTwentyFiveSpans()
        {
            var c = ContentLoader.Load(ContentLoader.Ascendancy);
            var b = FieldBattle.Build(At(c, "patrol", 1), c);
            Assert.AreEqual("line", b.Setup);
            Assert.AreEqual("", b.SetupLine, "a plain line says nothing");
            var flag = Mine(b).First(s => s.Flagship);
            Assert.AreEqual(FieldBattle.StartX, flag.Pos.X);
            Assert.IsTrue(Mine(b).All(s => s.Heading == 0), "your fleet heads in");
            int nearest = Foes(b).Min(s => OpenMath.Dist(s.Pos, flag.Pos));
            Assert.That(nearest, Is.InRange(24000, 28000), "the nearest enemy is about 25 spans off");
            Assert.IsTrue(Foes(b).All(s => s.Heading == 180), "a line comes the other way");
        }

        [Test]
        public void AFlankSetupPutsEnemiesOnOneSideOfYourLineButNeverInTheFirstSector()
        {
            var c = ContentLoader.Load(ContentLoader.Ascendancy);
            for (long seed = 1; seed <= 6; seed++)
            {
                var b = FieldBattle.Build(At(c, "drift_wolves", 2, seed), c);
                Assert.AreEqual("flank", b.Setup);
                StringAssert.StartsWith("AMBUSH: THEY COME FROM THE ", b.SetupLine);
                var foes = Foes(b);
                var mine = Mine(b);
                bool north = b.SetupLine.Contains("NORTH");
                if (north) Assert.IsTrue(foes.All(f => f.Pos.Y < mine.Min(m => m.Pos.Y)), $"seed {seed}: every enemy north of your line");
                else Assert.IsTrue(foes.All(f => f.Pos.Y > mine.Max(m => m.Pos.Y)), $"seed {seed}: every enemy south of your line");
                Assert.IsTrue(foes.All(f => f.Pos.X < 0), $"seed {seed}: they come in beside you, not ahead");
                // they head at you, so your broadsides face them
                var flag = mine.First(m => m.Flagship);
                var arc = OpenMath.ArcOf(flag.Pos, flag.Heading, foes[0].Pos);
                Assert.That(arc, Is.EqualTo(OpenArc.Starboard).Or.EqualTo(OpenArc.Port), $"seed {seed}: on your beam");
            }
            var first = FieldBattle.Build(At(c, "drift_wolves", 1), c);
            Assert.AreEqual("line", first.Setup, "no ambush in the first sector");
            Assert.AreEqual("", first.SetupLine);
        }

        [Test]
        public void APincerComesFromBothEdgesAndACrossingIsAColumn()
        {
            var c = ContentLoader.Load(ContentLoader.Ascendancy);
            var p = FieldBattle.Build(At(c, "hunters", 1), c);
            Assert.AreEqual("pincer", p.Setup);
            Assert.IsTrue(Foes(p).Any(f => f.Pos.Y < -10000) && Foes(p).Any(f => f.Pos.Y > 10000), "from both edges");
            StringAssert.StartsWith("PINCER", p.SetupLine);

            var x = FieldBattle.Build(At(c, "tender_group", 1), c);
            Assert.AreEqual("crossing", x.Setup);
            var col = Foes(x);
            Assert.IsTrue(col.All(f => f.Pos.X == col[0].Pos.X), "one column");
            Assert.IsTrue(col.All(f => f.Heading == col[0].Heading) && (col[0].Heading == 90 || col[0].Heading == 270), "crossing your bows");
            int ahead = col[0].Heading == 90 ? 1 : -1;
            Assert.IsTrue(col.Skip(1).All(f => (col[0].Pos.Y - f.Pos.Y) * ahead > 0), "the convoy ship leads the column");
            StringAssert.StartsWith("CROSSING", x.SetupLine);
        }

        [Test]
        public void SetupsAreTheSameFromTheSameSeed()
        {
            var c = ContentLoader.Load(ContentLoader.Concord);
            foreach (string id in new[] { "drift_asc_pack", "asc_wolfpack", "drift_asc_vats", "asc_patrol" })
                for (long seed = 1; seed <= 4; seed++)
                {
                    var a = FieldBattle.Build(At(c, id, 2, seed), c);
                    var b = FieldBattle.Build(At(c, id, 2, seed), c);
                    Assert.AreEqual(a.SetupLine, b.SetupLine);
                    Assert.AreEqual(a.Ships.Count, b.Ships.Count);
                    for (int i = 0; i < a.Ships.Count; i++)
                    {
                        Assert.AreEqual(a.Ships[i].Pos, b.Ships[i].Pos, $"{id} seed {seed}: {a.Ships[i].Name}");
                        Assert.AreEqual(a.Ships[i].Heading, b.Ships[i].Heading);
                    }
                }
        }
    }
}
