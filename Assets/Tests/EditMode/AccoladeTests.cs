using System.Linq;
using NUnit.Framework;
using Silence.Core.Run;
using Silence.Data;
using UnityEngine;

namespace Silence.Tests
{
    public class AccoladeTests
    {
        static Profile Veteran(string faction, int points = 9)
        {
            var p = new Profile();
            p.Service.Add(new FactionService { Faction = faction, Renown = points });
            return p;
        }

        [TestCase(0, 1)]
        [TestCase(1, 2)]
        [TestCase(3, 2)]
        [TestCase(4, 3)]
        [TestCase(8, 3)]
        [TestCase(9, 4)]
        [TestCase(40, 4)]
        public void RankUsesTotalRenown(int points, int rank) => Assert.AreEqual(rank, Accolades.Rank(points));

        [TestCase(RunResult.Defeat, 1, 1)]
        [TestCase(RunResult.Outpaced, 2, 2)]
        [TestCase(RunResult.Defeat, 4, 4)]
        [TestCase(RunResult.Victory, 4, 5)]
        public void FinishPaysOnlyOnceEvenAcrossReload(RunResult result, int sector, int earned)
        {
            var c = ContentLoader.Load("concord");
            var p = new Profile();
            var r = RunRules.NewRun(42, c);
            Unlocks.Record(r, c, p);
            Assert.IsFalse(r.Recorded);
            Assert.AreEqual(0, p.Renown("concord"));
            r.Phase = RunPhase.Over;
            r.Result = result;
            r.Sector = sector;
            Unlocks.Record(r, c, p);
            r = RunJson.FromJson(RunJson.ToJson(r));
            p = JsonUtility.FromJson<Profile>(JsonUtility.ToJson(p));
            Unlocks.Record(r, c, p);
            Assert.AreEqual(1, p.Runs);
            Assert.AreEqual(earned, p.Renown("concord"));
            Assert.AreEqual(earned, r.RenownGained);
            Assert.AreEqual(earned, r.RenownAfter);
            Assert.AreEqual(0, p.Renown("ascendancy"));
            Assert.AreEqual(0, p.Renown("chorus"));
        }

        [Test]
        public void LegacyBestsCreditOneFinishOnlyToTheFleetThatEarnedIt()
        {
            var p = JsonUtility.FromJson<Profile>("{\"Runs\":27,\"Wins\":3,\"Bests\":[{\"Faction\":\"concord\",\"Score\":420}]}");
            Assert.AreEqual(0, p.Renown("ascendancy"));
            Assert.AreEqual(1, p.Renown("concord"));
            p.Service = null;
            var c = ContentLoader.Load("concord");
            for (int i = 0; i < 2; i++)
            {
                var r = RunRules.NewRun(i, c);
                r.Phase = RunPhase.Over;
                r.Result = RunResult.Defeat;
                Unlocks.Record(r, c, p);
            }
            Assert.AreEqual(3, p.Renown("concord"));
            Assert.AreEqual(1, p.Service.Count);
            Assert.AreEqual(420, p.Best("concord"));
        }

        [TestCase("ascendancy", "cold_core", "vat_seal", "gunnery_tables")]
        [TestCase("concord", "aegis_lattice", "reef_charts", "damage_control_drills")]
        [TestCase("chorus", "singing_shard", "grapnel_teeth", "boarding_sights")]
        public void AllNineOptionsAreGatedSingleAndStableAcrossSaves(string faction, string first, string second, string third)
        {
            var c = ContentLoader.Load(faction);
            Assert.AreEqual(3, c.Relics.Count(x => x.AccoladeRank != 0));
            var starter = Unlocks.Deal(c, new Profile(), 44).First().Id;
            var plain = RunRules.NewRun(44, c, starter);
            int tier = 2;
            foreach (string id in new[] { first, second, third })
            {
                var relic = Accolades.AtRank(c, tier);
                Assert.AreEqual(id, relic.Id);
                Assert.IsNotEmpty(relic.AccoladeHint);
                int threshold = Accolades.Required(tier++);
                Assert.AreEqual(RunJson.ToJson(plain), RunJson.ToJson(RunRules.NewRun(44, c, starter, id, Veteran(faction, threshold - 1))));
                var p = Veteran(faction, threshold);
                var r = RunRules.NewRun(44, c, starter, id, p);
                Assert.AreEqual(plain.RngState, r.RngState);
                Assert.AreEqual(plain.Nemesis.Id, r.Nemesis.Id);
                Assert.AreEqual(plain.Starter, r.Starter);
                Assert.AreEqual(RunRules.Score(plain), RunRules.Score(r));
                Assert.AreEqual(threshold, p.Renown(faction));
                r = RunJson.FromJson(RunJson.ToJson(r));
                Assert.AreEqual(id, r.Accolade);
                Assert.AreEqual(plain.Scrap - Accolades.Cost, r.Scrap);
                CollectionAssert.AreEqual(new[] { id }, r.Relics);
                Assert.IsFalse(RunRules.RelicPool(r, c).Any(x => x.Id == id));
                int extra = id == "singing_shard" ? 4 : 0;
                Assert.AreEqual(plain.Flagship.MaxHull + extra, r.Flagship.MaxHull);
                Assert.AreEqual(plain.Flagship.Hull + extra, r.Flagship.Hull);
            }
        }

        [Test]
        public void AnAccoladeIsNewOnceEvenAcrossReload()
        {
            var c = ContentLoader.Load("ascendancy");
            Assert.IsEmpty(Accolades.Fresh(c, new Profile()));

            // one long run can pass two ranks: both are new, lowest first
            var p = Veteran("ascendancy", 4);
            CollectionAssert.AreEqual(new[] { "cold_core", "vat_seal" }, Accolades.Fresh(c, p).Select(r => r.Id));
            Accolades.MarkSeen(p, Accolades.Fresh(c, p));
            p = JsonUtility.FromJson<Profile>(JsonUtility.ToJson(p));
            Assert.IsEmpty(Accolades.Fresh(c, p));

            // the next rank is new on its own, and another fleet's accolades are not touched
            p.Service[0].Renown = 9;
            CollectionAssert.AreEqual(new[] { "gunnery_tables" }, Accolades.Fresh(c, p).Select(r => r.Id));
            p.Service.Add(new FactionService { Faction = "concord", Renown = 1 });
            CollectionAssert.AreEqual(new[] { "aegis_lattice" }, Accolades.Fresh(ContentLoader.Load("concord"), p).Select(r => r.Id));

            // a profile saved before this was kept has no list at all
            p.SeenAccolades = null;
            Assert.AreEqual(3, Accolades.Fresh(c, p).Count);
            Accolades.MarkSeen(p, Accolades.Fresh(c, p));
            Assert.AreEqual(3, p.SeenAccolades.Count);
        }

        [Test]
        public void NoChoiceNoProfileOrInvalidChoiceKeepsTheOriginalRun()
        {
            var c = ContentLoader.Load();
            var p = Veteran("ascendancy");
            var plain = RunJson.ToJson(RunRules.NewRun(1, c));
            foreach (var id in new[] { null, "", "aegis_lattice", "missing", "tithe_ledger" })
                Assert.AreEqual(plain, RunJson.ToJson(RunRules.NewRun(1, c, null, id, p)));
            Assert.AreEqual(plain, RunJson.ToJson(RunRules.NewRun(1, c, null, "cold_core")));
            Assert.AreEqual(plain, RunJson.ToJson(RunRules.NewRun(1, c, null, "cold_core", Veteran("concord"))));
        }

        [TestCase("ascendancy", "cold_core", 2, 0)]
        [TestCase("concord", "aegis_lattice", 0, 1)]
        public void FirstAccoladeReachesTheFlagshipInCombat(string faction, string id, int heat, int shields)
        {
            var c = ContentLoader.Load(faction);
            var plain = RunRules.NewRun(16, c);
            var chosen = RunRules.NewRun(16, c, null, id, Veteran(faction, 1));
            foreach (var r in new[] { plain, chosen })
            {
                r.Phase = RunPhase.Battle;
                r.PendingEncounter = c.Encounters.First(e => e.Tier == 1).Id;
            }
            var a = FieldBattle.Build(plain, c).Ships.First(s => s.Flagship);
            var b = FieldBattle.Build(chosen, c).Ships.First(s => s.Flagship);
            Assert.AreEqual(a.HeatCap + heat, b.HeatCap);
            Assert.AreEqual(a.MaxShields + shields, b.MaxShields);
        }
    }
}
