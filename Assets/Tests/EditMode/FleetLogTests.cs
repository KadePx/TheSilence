using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The Fleet Log and the rare enemy variants it records (<see cref="FleetLog"/>).</summary>
    public class FleetLogTests
    {
        static RunState AtFirstBattle(RunContent c, long seed)
        {
            var r = RunRules.NewRun(seed, c);
            RunRules.Travel(r, c, RunRules.Choices(r)[0].Id);
            return r;
        }

        /// <summary>Build a field battle with the rare chance set to this, then put the content back as it was.</summary>
        static OpenBattle Build(RunContent c, RunState r, int rarePercent)
        {
            int was = c.Config.FieldRarePercent;
            c.Config.FieldRarePercent = rarePercent;
            try { return FieldBattle.Build(r, c); }
            finally { c.Config.FieldRarePercent = was; }
        }

        [Test]
        public void EveryRareVariantHasItsHullInTheLog()
        {
            foreach (var e in FleetLog.Entries.Where(e => e.Rare))
            {
                Assert.IsTrue(e.Art.EndsWith(FleetLog.RareSuffix));
                Assert.IsNotNull(FleetLog.Entry(FleetLog.BaseArt(e.Art)), e.Art);
                Assert.IsTrue(FleetLog.HasRare(FleetLog.BaseArt(e.Art)));
            }
            Assert.AreEqual("asc_blade", FleetLog.BaseArt("asc_blade_rare"));
            Assert.AreEqual("asc_blade", FleetLog.BaseArt("asc_blade"));
            Assert.IsFalse(FleetLog.HasRare("cho_cantor"), "the Chorus is never an enemy, so it has no rare variant yet");
        }

        [Test]
        public void ARareVariantIsTougherAndCarriesItsFleetsTrait([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            int found = 0;
            for (long seed = 1; seed <= 6; seed++)
            {
                var r = AtFirstBattle(c, seed);
                if (r.Phase != RunPhase.Battle) continue;
                var plain = Build(c, r, 0).Ships.Where(s => s.Side == OpenSide.Enemy && !s.IsCraft).ToList();
                var rare = Build(c, r, 100).Ships.Where(s => s.Side == OpenSide.Enemy && !s.IsCraft).ToList();
                Assert.IsFalse(plain.Any(s => s.Rare), "at 0 percent there are none");
                for (int i = 0; i < plain.Count; i++)
                {
                    if (plain[i].IsCommander || !FleetLog.HasRare(plain[i].Art)) { Assert.IsFalse(rare[i].Rare); continue; }
                    found++;
                    var s = rare[i];
                    Assert.IsTrue(s.Rare);
                    Assert.AreEqual(plain[i].Art + FleetLog.RareSuffix, s.Art);
                    StringAssert.StartsWith(FleetLog.Entry(s.Art).Name, s.Name, "its variant name (numbered when there are two)");
                    Assert.AreEqual(plain[i].MaxHull + System.Math.Max(1, plain[i].MaxHull / 4), s.MaxHull, "a quarter more hull");
                    Assert.AreEqual(s.MaxHull, s.Hull);
                    if (s.Art.StartsWith("asc"))
                        for (int a = 0; a < 4; a++) Assert.AreEqual(plain[i].Armor[a] + 2, s.Armor[a], "Gilded: +2 armor on every side");
                    else
                        Assert.AreEqual(plain[i].Weapons.Count + 1, s.Weapons.Count(), "Red Banner: Banner guns as well");
                    Assert.AreEqual(plain[i].Pos, s.Pos, "a rare ship does not move the rest of the battle");
                }
            }
            Assert.Greater(found, 0);
        }

        [Test]
        public void RareShipsAreRareAndTheSameEachTimeASeedIsBuilt()
        {
            var c = ContentLoader.Load(ContentLoader.Concord);
            int rare = 0, ships = 0;
            for (long seed = 1; seed <= 120; seed++)
            {
                var r = AtFirstBattle(c, seed);
                if (r.Phase != RunPhase.Battle) continue;
                var a = FieldBattle.Build(r, c).Ships.Where(s => s.Side == OpenSide.Enemy && FleetLog.HasRare(FleetLog.BaseArt(s.Art))).ToList();
                var b = FieldBattle.Build(r, c).Ships.Where(s => s.Side == OpenSide.Enemy && FleetLog.HasRare(FleetLog.BaseArt(s.Art))).ToList();
                CollectionAssert.AreEqual(a.Select(s => s.Rare), b.Select(s => s.Rare));
                ships += a.Count;
                rare += a.Count(s => s.Rare);
            }
            Assert.Greater(rare, 0, "some turn up");
            Assert.Less(rare * 100, ships * 15, "but few: about one in twenty");
        }

        [Test]
        public void DestroyingARareShipInAWonBattlePaysABounty()
        {
            var c = ContentLoader.Load(ContentLoader.Concord);
            int Scrap(int percent, out int kills, out string note)
            {
                var r = AtFirstBattle(c, 5);
                var b = Build(c, r, percent);
                b.Start();
                foreach (var e in b.Ships.Where(s => s.Side == OpenSide.Enemy)) e.Hull = 0;
                b.EndTurn();
                var res = FieldBattle.Result(b, r);
                kills = res.RareKills;
                RunRules.FinishBattle(r, c, res);
                Assert.AreEqual(RunPhase.Reward, r.Phase);
                note = r.Reward.Note;
                return r.Reward.Scrap;
            }
            int plain = Scrap(0, out int none, out _);
            int paid = Scrap(100, out int kills, out string note);
            Assert.AreEqual(0, none);
            Assert.Greater(kills, 0);
            Assert.AreEqual(plain + kills * c.Config.RareBounty, paid);
            StringAssert.Contains("Bounty", note);
        }

        [Test]
        public void EveryBossAndRivalShipHasItsOwnArtAndLogEntry()
        {
            // the encounter files name units by their library key, not their spec id
            var units = new[] { "common_cause", "quiet_ledger", "open_hand", "menders_oath", "hand_of_the_prime", "final_tally", "clean_hand", "tithe_of_nine" };
            Assert.AreEqual(units.Length, FieldBattle.UniqueArt.Count);
            foreach (var u in units)
            {
                var spec = Silence.Core.Battle.UnitLibrary.Get(u);
                Assert.IsTrue(FieldBattle.UniqueArt.TryGetValue(spec.Id, out var art), u);
                Assert.AreEqual(art, FieldBattle.Ship(spec, OpenSide.Enemy).Art, u);
                var e = FleetLog.Entry(art);
                Assert.IsNotNull(e, art);
                Assert.IsTrue(e.Role == "Gate boss" || e.Role == "Rival", art);
                Assert.IsFalse(FleetLog.HasRare(art), "a commander's own ship is one of a kind");
            }
            Assert.AreEqual(FieldBattle.UniqueArt.Count, FieldBattle.UniqueArt.Values.Distinct().Count(), "no two share a picture");
        }

        [Test]
        public void EveryHullHasFieldArtAndALogEntry([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            foreach (var h in c.Hulls)
            {
                string art = FieldBattle.HullArt(h);
                Assert.IsNotNull(FleetLog.Entry(art), $"{h.Id}: {art}");
                Assert.IsTrue(System.IO.File.Exists($"Assets/_Project/Art/Ships/IsoDemo/iso_{art}_east.png"), $"{h.Id}: iso_{art}_east.png");
            }
            foreach (var h in c.Hulls.Where(x => x.Art != ""))
            {
                var r = RunRules.NewRun(1, c, h.Starter ? h.Id : null);
                if (!h.Starter) continue;
                RunRules.Travel(r, c, RunRules.Choices(r)[0].Id);
                if (r.Phase != RunPhase.Battle) continue;
                Assert.AreEqual(h.Art, FieldBattle.Build(r, c).Ships.First(s => s.Flagship).Art, h.Id);
            }
        }

        [Test]
        public void EveryShipInABattleGoesInTheLogOnce()
        {
            var c = ContentLoader.Load(ContentLoader.Concord);
            var r = AtFirstBattle(c, 5);
            var b = Build(c, r, 100);
            var p = new Profile();
            var added = FleetLog.See(p, b);
            var expected = b.Ships.Where(s => !s.IsCraft && FleetLog.Entry(s.Art) != null).Select(s => s.Art).Distinct().ToList();
            CollectionAssert.AreEquivalent(expected, added);
            Assert.IsTrue(added.Any(a => a.EndsWith(FleetLog.RareSuffix)), "a rare variant is logged under its own key");
            Assert.IsTrue(b.Ships.Where(s => s.Side == OpenSide.Player).All(s => p.Seen.Contains(s.Art)), "your own ships too");
            Assert.AreEqual(0, FleetLog.See(p, b).Count, "nothing new the second time");
        }

        [Test]
        public void ANewShipIsNewUntilItsFleetsTabIsOpened()
        {
            var c = ContentLoader.Load(ContentLoader.Concord);
            var b = Build(c, AtFirstBattle(c, 5), 0);
            var p = new Profile();
            var added = FleetLog.See(p, b);
            CollectionAssert.AreEquivalent(added, p.NewInLog);
            var theirs = added.Where(a => FleetLog.Entry(a).Faction == "Ascendancy").ToList();
            Assert.IsNotEmpty(theirs);
            CollectionAssert.AreEquivalent(theirs, FleetLog.TakeNew(p, "Ascendancy"));
            Assert.IsEmpty(FleetLog.TakeNew(p, "Ascendancy"), "shown once");
            CollectionAssert.AreEquivalent(added.Except(theirs), p.NewInLog, "the other fleets' wait for their own tab");
            CollectionAssert.AreEquivalent(added, p.Seen, "they stay in the log");
        }

        [Test]
        public void OnlyEnemyShipsYouDestroyedAreCounted()
        {
            var c = ContentLoader.Load(ContentLoader.Concord);
            var p = new Profile();
            var b = Build(c, AtFirstBattle(c, 5), 0);
            var foes = b.Ships.Where(s => s.Side == OpenSide.Enemy && !s.IsCraft).ToList();
            Assert.Greater(foes.Count, 1);
            Assert.IsTrue(FleetLog.Finish(p, b), "it met them");
            Assert.IsEmpty(p.Destroyed, "all of them alive");
            Assert.IsFalse(FleetLog.Finish(p, b));
            foreach (var f in foes) f.Hull = 0;
            foes[0].Escaped = true;
            b.Ships.First(s => s.Side == OpenSide.Player && !s.Flagship).Hull = 0;
            Assert.IsTrue(FleetLog.Finish(p, b));
            Assert.AreEqual(foes.Count - 1, p.Destroyed.Sum(t => t.Count), "not the one that got away, and not your own");
            foreach (var group in foes.Skip(1).GroupBy(f => f.Art)) Assert.AreEqual(group.Count(), p.DestroyedOf(group.Key));
            Assert.AreEqual(0, p.DestroyedOf("cho_brood"));
        }

        [Test]
        public void AGreatBossInABorrowedHullIsNotTheCommanderWhoseHullItIs()
        {
            var b = new OpenBattle(1);
            var core = b.Add(new OpenShip { Name = "The Assembly", Art = "con_commoncause", Side = OpenSide.Enemy, Hull = 0, MaxHull = 30, Radius = 500 }, 0, 0, 0, 0);
            b.Add(new OpenShip { Name = "A part of it", Art = "asc_tally", Side = OpenSide.Enemy, Hull = 0, MaxHull = 9, Radius = 500, CoreId = core.Id }, 3000, 0, 0, 0);
            b.Add(new OpenShip { Name = "Echo", Art = "asc_cruiser", Side = OpenSide.Enemy, Hull = 0, MaxHull = 9, Radius = 500, Echo = true }, 6000, 0, 0, 0);
            b.Boss = new OpenBoss { Kind = "assembly", CoreId = core.Id };
            var p = new Profile();
            Assert.IsFalse(FleetLog.Finish(p, b));
            Assert.IsEmpty(p.Seen);
            Assert.IsEmpty(p.Destroyed);
        }

        [Test]
        public void EveryCommanderHasADossier()
        {
            foreach (var e in FleetLog.Entries)
            {
                var who = Dossiers.For(e.Art);
                if (e.Role == "") { Assert.IsNull(who, e.Art); continue; }
                Assert.IsNotNull(who, e.Art);
                Assert.IsNotNull(ArtLibrary.Instance.Sprite(who.Portrait), $"{e.Art}: no {who.Portrait}");
                foreach (string text in new[] { who.Name, who.Title, who.Tactic, who.Quote }) Assert.IsNotEmpty(text, e.Art);
                if (e.Role != "Rival") continue;
                foreach (string text in new[] { who.Trait, who.LastWords, who.Epitaph }) Assert.IsNotEmpty(text, e.Art);
                Assert.IsNotNull(who.Trophy, e.Art);
                Assert.IsNotNull(ArtLibrary.Instance.Sprite(who.Trophy.Icon), who.Trophy.Id);
            }
        }
    }
}
