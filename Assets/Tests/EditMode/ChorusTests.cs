using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The Chorus: acid that corrodes armor, a song that hushes, synapse round the Cantor, and a run it can play.</summary>
    public class ChorusTests
    {
        static OpenShip Sitter(int armor = 3) => new OpenShip
        {
            Name = "Sitter", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 4, Radius = 500, Hull = 30, MaxHull = 30,
            Armor = new[] { armor, armor, armor, armor }, Agility = 90,
        };

        static OpenBattle Duel(out OpenShip flag, out OpenShip target, int distance = 6000, int armor = 3)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            flag.MaxAP = 6;
            target = b.Add(Sitter(armor), distance, 0, 180, 0);
            return b;
        }

        [Test]
        public void AcidCorrodesArmorOnEverySideForTheRestOfTheFight()
        {
            var b = Duel(out var flag, out var target);
            var maw = b.Grant(flag, OpenContent.AcidMaw());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, maw, OpenChoice.At(target.Id)));
            Assert.AreEqual(2, target.Corroded);
            Assert.AreEqual(27, target.Hull, "6 dmg less 3 armor");
            var guns = b.Grant(flag, new OpenCard { Name = "Guns", Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy, Weapon = new OpenWeapon { Name = "Guns", Fore = true, Sides = true, Range = 20000, Damage = 5 } });
            Assert.IsNull(b.Use(flag.Id, guns, OpenChoice.At(target.Id)));
            Assert.AreEqual(23, target.Hull, "the armor counts 2 less on every side now: 5 less 1");
        }

        [Test]
        public void AcidThatTheShieldsStopLeavesNoCorrosion()
        {
            var b = Duel(out var flag, out var target);
            target.Shields = target.MaxShields = 10;
            var spit = b.Grant(flag, OpenContent.AcidSpit());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, spit, OpenChoice.At(target.Id)));
            Assert.AreEqual(0, target.Corroded);
        }

        [Test]
        public void TheSongHushesEnemiesInReachAndTheyHoldStill()
        {
            var b = Duel(out var flag, out var target, 7000);
            target.Weapons.Add(new OpenWeapon { Name = "Guns", Fore = true, Sides = true, Range = 3000, Damage = 1 });
            var far = b.Add(Sitter(), 30000, 10000, 180, 0);
            far.Weapons.Add(new OpenWeapon { Name = "Guns", Fore = true, Sides = true, Range = 3000, Damage = 1 });
            var song = b.Grant(flag, OpenContent.SongPulse());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, song, OpenChoice.None));
            Assert.AreEqual(1, target.Hushed);
            Assert.AreEqual(0, far.Hushed, "out of reach");
            var at = target.Pos;
            b.EndTurn();
            Assert.AreEqual(at, target.Pos, "a hushed ship holds still");
            Assert.AreEqual(0, target.Hushed, "for one turn");
        }

        [Test]
        public void ShipsInSynapseHitHarderAndRegrow()
        {
            var b = Duel(out var flag, out var target, 6000, 0);
            flag.SynapseReach = 10000;
            var near = b.Add(new OpenShip { Name = "Near", Side = OpenSide.Player, Radius = 500, Hull = 10, MaxHull = 16, MaxSpeed = 6, Armor = new[] { 0, 0, 0, 0 } }, 0, 6000, 0, 0);
            var away = b.Add(new OpenShip { Name = "Away", Side = OpenSide.Player, Radius = 500, Hull = 10, MaxHull = 16, MaxSpeed = 6, Armor = new[] { 0, 0, 0, 0 } }, -20000, -18000, 0, 0);
            Assert.IsTrue(b.InSynapse(flag), "the Cantor is in its own synapse");
            Assert.IsTrue(b.InSynapse(near));
            Assert.IsFalse(b.InSynapse(away));
            Assert.IsFalse(b.InSynapse(target), "the other side has no Cantor");
            var guns = new OpenWeapon { Name = "Guns", Fore = true, Sides = true, Aft = true, Range = 40000, Damage = 4 };
            Assert.AreEqual(5, b.Resolve(near.Pos, near, 4, target, "guns", false, guns).Hull);
            Assert.AreEqual(4, b.Resolve(away.Pos, away, 4, target, "guns", false, guns).Hull);
            b.Start();
            int before = near.Hull;
            Assert.AreEqual(11, before, "regrows 1 as the turn begins");
            b.EndTurn();
            Assert.AreEqual(before + 1, near.Hull, "and 1 each turn after");
            Assert.AreEqual(10, away.Hull);
        }

        [Test]
        public void AChorusShipOutsideSynapseGoesFeral()
        {
            var b = Duel(out var flag, out var target, 6000, 0);
            flag.SynapseReach = 10000;
            var near = b.Add(new OpenShip { Name = "Near", Side = OpenSide.Player, Radius = 500, Hull = 16, MaxHull = 16, MaxSpeed = 6, Armor = new[] { 0, 0, 0, 0 } }, 0, 6000, 0, 0);
            var away = b.Add(new OpenShip { Name = "Away", Side = OpenSide.Player, Radius = 500, Hull = 16, MaxHull = 16, MaxSpeed = 6, Armor = new[] { 0, 0, 0, 0 } }, -20000, -18000, 0, 0);
            var close = b.Add(Sitter(0), -14000, -18000, 180, 0);
            var farther = b.Add(Sitter(0), -20000, -6000, 180, 0);
            var guns = b.Grant(away, new OpenCard { Name = "Guns", Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy, Weapon = new OpenWeapon { Name = "Guns", Fore = true, Sides = true, Aft = true, Range = 40000, Damage = 4 } });
            b.Start();
            Assert.IsTrue(away.Feral);
            Assert.IsFalse(near.Feral, "in synapse");
            Assert.IsFalse(flag.Feral, "a Cantor never is");
            Assert.AreEqual(away.MaxAP + 1, away.AP, "an action more");
            Assert.AreEqual(near.MaxAP, near.AP);
            Assert.AreSame(close, b.FeralTarget(away, guns));
            StringAssert.Contains("Feral", b.Use(away.Id, guns, OpenChoice.At(farther.Id)), "it does not pick its target");
            Assert.IsNull(b.Use(away.Id, guns, OpenChoice.At(close.Id)));
            Assert.AreEqual(26, close.Hull);
            Assert.AreEqual(30, farther.Hull);
        }

        [Test]
        public void ShipsOfASideWithNoCantorAreNeverFeral()
        {
            var b = Duel(out var flag, out var target, 6000, 0);
            var away = b.Add(new OpenShip { Name = "Away", Side = OpenSide.Player, Radius = 500, Hull = 16, MaxHull = 16, MaxSpeed = 6, Armor = new[] { 0, 0, 0, 0 } }, -20000, -18000, 0, 0);
            b.Start();
            Assert.IsFalse(away.Feral);
            Assert.AreEqual(away.MaxAP, away.AP);
            Assert.IsFalse(target.Feral);
        }

        [Test]
        public void TheChorusContentIsWholeAndItsRunsPlay()
        {
            var c = ContentLoader.Load(ContentLoader.Chorus);
            Assert.AreEqual("chorus", c.Faction.Id);
            Assert.Greater(c.Config.SynapseReach, 0);
            Assert.GreaterOrEqual(Unlocks.Starters(c).Count, 4);
            foreach (var h in c.Hulls)
                for (int k = 0; k < h.Fit.Count; k++)
                    if (h.Fit[k] != "") Assert.IsTrue(Fleet.Fits(Fleet.SizeOf(h.Fit[k]), h.Hardpoints[k]), $"{h.Id}: {h.Fit[k]}");
            foreach (var m in c.Modules) foreach (var card in m.Cards) Assert.IsTrue(FieldBattle.Works(card), card);
            foreach (var rw in c.Rewards) Assert.IsTrue(FieldBattle.Works(rw.Card), rw.Card);
            int won = 0, sector2 = 0;
            for (long seed = 1; seed <= 6; seed++)
            {
                var r = RunRules.NewRun(seed, c, "first_cantor");
                r.Field = true;
                Assert.AreEqual("cho_cantor", r.Flagship.Unit);
                for (int step = 0; step < 500 && r.Phase != RunPhase.Over; step++) RunBot.Step(r, c);
                Assert.AreEqual(RunPhase.Over, r.Phase, $"seed {seed} finishes");
                if (r.Result == RunResult.Victory) won++;
                if (r.Sector >= 2) sector2++;
            }
            TestContext.WriteLine($"chorus bot runs: {won} won of 6, {sector2} reached sector 2");
        }

        [Test]
        public void TheCantorCarriesSynapseIntoBattle()
        {
            var c = ContentLoader.Load(ContentLoader.Chorus);
            var r = RunRules.NewRun(3, c, "first_cantor");
            r.Field = true;
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            if (r.Phase != RunPhase.Battle) return;
            var b = FieldBattle.Build(r, c);
            var flag = b.Ships.First(s => s.Flagship);
            Assert.AreEqual(c.Config.SynapseReach * OpenMath.Span, flag.SynapseReach);
            Assert.IsTrue(flag.Abilities.Any(a => a.Kind == OpenKind.Hush));
            Assert.IsTrue(flag.Abilities.Any(a => a.Weapon != null && a.Weapon.Type == OpenDamage.Acid));
        }

        [Test]
        public void TheChorusFightsConcordFleetsThatLaunchTheirOwnGunships()
        {
            var c = ContentLoader.Load(ContentLoader.Chorus);
            var concord = c.Encounters.Where(e => e.Id.StartsWith("cho_con_")).ToList();
            Assert.GreaterOrEqual(concord.Count, 7, "the Chorus meets the Concord too, not only the Ascendancy");
            Assert.IsTrue(concord.Any(e => e.Sector == 2), "and in the second sector");
            foreach (var e in concord) Assert.AreEqual("gunship", FieldBattle.EnemyCraftFor(c, e), e.Id);
            Assert.AreEqual("asc_dart", FieldBattle.EnemyCraftFor(c, c.Encounters.First(e => e.Id == "asc_picket")));
        }

        [Test]
        public void TheChorusGrowsFromBiomassAtSpawningGrounds()
        {
            var c = ContentLoader.Load(ContentLoader.Chorus);
            Assert.AreEqual("biomass", c.Faction.ScrapName);
            Assert.AreEqual("Spawning Ground", c.Faction.YardName);
            Assert.AreNotEqual(c.Faction.ScrapName, c.Faction.CrewName.ToLowerInvariant(), "two resources, two names");
            var asc = ContentLoader.Load(ContentLoader.Ascendancy);
            Assert.AreEqual("scrap", asc.Faction.ScrapName);
            Assert.AreEqual("Shipyard", asc.Faction.YardName);
        }
        [Test]
        public void TheChorusDockSpeaksInItsOwnWords()
        {
            var c = ContentLoader.Load(ContentLoader.Chorus).Faction;
            Assert.AreEqual("Budding Chamber", c.YardTitle);
            Assert.AreEqual("Grow", c.CrewVerb);
            Assert.AreNotEqual("Leave dock", c.LeaveYard);
            var asc = ContentLoader.Load(ContentLoader.Ascendancy).Faction;
            Assert.AreEqual("Drydock", asc.YardTitle);
            Assert.AreEqual("Decant", asc.CrewVerb);
        }
        [Test]
        public void AHarpoonSnaresTheTargetToHalfItsRingAndShortensItsTrack()
        {
            var b = Duel(out var flag, out var target, 7000, 0);
            target.Weapons.Add(new OpenWeapon { Name = "Guns", Fore = true, Sides = true, Range = 3000, Damage = 1 });
            var harpoon = b.Grant(flag, OpenContent.HarpoonTendril());
            b.Start();
            int full = OpenBattle.MoveRange(target);
            Assert.IsNull(b.Use(flag.Id, harpoon, OpenChoice.At(target.Id)));
            Assert.AreEqual(1, target.Snared);
            Assert.AreEqual(full / 2, OpenBattle.MoveRange(target));
            if (target.IntentMoves) Assert.LessOrEqual(OpenMath.Dist(target.Pos, target.IntentPos), full / 2, "the dotted track shortens");
            var at = target.Pos;
            b.EndTurn();
            Assert.LessOrEqual(OpenMath.Dist(at, target.Pos), full / 2 + 1, "it moved at most half its ring");
            Assert.AreEqual(0, target.Snared, "for one turn");
            Assert.AreEqual(full, OpenBattle.MoveRange(target));
        }

        [Test]
        public void ASporeCloudBlindsBothSidesAndCorrodesWhatSitsInIt()
        {
            var b = Duel(out var flag, out var target, 6000, 0);
            target.MaxSpeed = 0;
            var pod = b.Grant(flag, OpenContent.SporePod());
            var guns = new OpenWeapon { Name = "Guns", Fore = true, Sides = true, Aft = true, Range = 40000, Damage = 4 };
            b.Start();
            Assert.AreEqual(Shot.Clear, b.Check(flag.Pos, flag.Heading, guns, target));
            Assert.IsNull(b.Use(flag.Id, pod, OpenChoice.At(target.Id)));
            Assert.AreEqual(1, b.Clouds.Count(c => c.Spores > 0));
            Assert.AreEqual(Shot.Blocked, b.Check(flag.Pos, flag.Heading, guns, target), "no line into the cloud");
            Assert.AreEqual(Shot.Blocked, b.Check(target.Pos, 180, guns, flag), "nor out of it");
            Assert.IsFalse(b.InCloud(target.Pos), "it is not a nebula: range is not cut");
            b.EndTurn();
            Assert.AreEqual(1, target.Corroded, "corroded as your turn begins");
            Assert.AreEqual(0, flag.Corroded, "the Cantor is outside it");
            b.EndTurn();
            Assert.AreEqual(2, target.Corroded);
            Assert.AreEqual(0, b.Clouds.Count, "gone after 2 turns");
            Assert.AreEqual(Shot.Clear, b.Check(flag.Pos, flag.Heading, guns, target));
        }

        [Test]
        public void TheChorusCanFindTendrilsAndSporePods()
        {
            var c = ContentLoader.Load(ContentLoader.Chorus);
            foreach (string id in new[] { "harpoon_tendril", "spore_pod" })
            {
                Assert.IsTrue(c.Rewards.Any(r => r.Card == id), id + " is in the reward pool");
                Assert.AreEqual(Fleet.Medium, Fleet.SizeOf(id), id);
                Assert.IsNotNull(FieldBattle.Ability(Silence.Core.Battle.PaperCards.Get(id)), id + " has a field version");
            }
        }

        static OpenShip Bud(string name) => new OpenShip { Name = name, Side = OpenSide.Player, Radius = 500, Hull = 16, MaxHull = 16, MaxSpeed = 6, Armor = new[] { 0, 0, 0, 0 } };

        [Test]
        public void AcidSpitDoesFour()
        {
            var b = Duel(out var flag, out var target, 6000, 0);
            var spit = b.Grant(flag, OpenContent.AcidSpit());
            b.Start();
            Assert.IsNull(b.Use(flag.Id, spit, OpenChoice.At(target.Id)));
            Assert.AreEqual(26, target.Hull);
            Assert.AreEqual(1, target.Corroded);
        }

        [Test]
        public void AFeralShipThatMovesIntoSynapseGetsNoSynapseBonus()
        {
            var b = Duel(out var flag, out var target, 6000, 0);
            flag.SynapseReach = 10000;
            var near = b.Add(Bud("Near"), 0, 6000, 0, 0);
            var away = b.Add(Bud("Away"), -20000, -18000, 0, 0);
            b.Start();
            Assert.IsTrue(away.Feral);
            away.Pos = new Vec(0, -6000); // it moves back into synapse
            Assert.IsTrue(b.InSynapse(away));
            var guns = new OpenWeapon { Name = "Guns", Fore = true, Sides = true, Aft = true, Range = 40000, Damage = 4 };
            Assert.AreEqual(4, b.Resolve(away.Pos, away, 4, target, "guns", false, guns).Hull, "Feral this turn: no bond, no bonus");
            Assert.AreEqual(5, b.Resolve(near.Pos, near, 4, target, "guns", false, guns).Hull);
        }

        [Test]
        public void LosingTheCantorGivesNoShipAnActionMore()
        {
            var b = Duel(out var flag, out var target, 6000, 0);
            var cantor = b.Add(Bud("Cantor"), 0, 3000, 0, 0);
            cantor.SynapseReach = 10000;
            var away = b.Add(Bud("Away"), -20000, -18000, 0, 0);
            b.Start();
            Assert.IsTrue(away.Feral);
            Assert.AreEqual(away.MaxAP + 1, away.AP);
            cantor.Hull = 0;
            b.EndTurn();
            Assert.AreEqual(OpenOutcome.Ongoing, b.Outcome);
            Assert.IsFalse(away.Feral, "with the Cantor lost no ship goes Feral");
            Assert.AreEqual(away.MaxAP, away.AP, "so no ship has an action more");
            Assert.IsFalse(flag.Feral);
            Assert.AreEqual(flag.MaxAP, flag.AP);
        }

        [Test]
        public void TheBotSingsWhenTwoEnemiesAreInReach()
        {
            var b = Duel(out var flag, out var target, 6000, 0);
            flag.MaxSpeed = 0;
            b.Grant(flag, OpenContent.SongPulse());
            b.Add(Sitter(0), 5000, 3000, 180, 0);
            b.Start();
            OpenBot.PlayTurn(b);
            Assert.AreEqual(2, b.Log.Count(e => e.Kind == OpenEventKind.Boost && e.Text == "HUSHED"), "both are hushed");

            var one = Duel(out var flag1, out _, 6000, 0);
            flag1.MaxSpeed = 0;
            one.Grant(flag1, OpenContent.SongPulse());
            one.Start();
            OpenBot.PlayTurn(one);
            Assert.IsFalse(one.Log.Any(e => e.Kind == OpenEventKind.Boost && e.Text == "HUSHED"), "one is not worth the song");
        }

        [Test]
        public void TheBotKeepsChorusEscortsInSynapse()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            flag.SynapseReach = 10000;
            flag.MaxSpeed = 0;
            var bud = b.Add(Bud("Bud"), 0, 5000, 90, 0);
            b.Add(Sitter(0), 0, 40000, 270, 0);
            b.Start();
            Assert.IsTrue(b.InSynapse(bud));
            OpenBot.PlayTurn(b);
            Assert.AreNotEqual(new Vec(0, 5000), bud.Pos, "it closes on the enemy");
            Assert.IsTrue(b.InSynapse(bud), "but not out of its Cantor's reach");
        }

        [Test]
        public void AChorusRunMeetsIonFromAscendancyFleetsAndPlasmaFromConcordOnes()
        {
            var c = ContentLoader.Load(ContentLoader.Chorus);
            var asc = c.Encounters.First(e => e.Id == "asc_picket");
            var con = c.Encounters.First(e => e.Id.StartsWith("cho_con_"));
            Assert.AreEqual("ascendancy", FieldBattle.FleetOf(c, asc, "chorus"));
            Assert.AreEqual("concord", FieldBattle.FleetOf(c, con, "chorus"));
            Assert.AreEqual(OpenDamage.Ion, FieldBattle.Signature(FieldBattle.FleetOf(c, asc, "chorus"), 2, false).Type);
            Assert.AreEqual(OpenDamage.Plasma, FieldBattle.Signature(FieldBattle.FleetOf(c, con, "chorus"), 2, false).Type);
            // the other runs meet what they always met
            var ascRun = ContentLoader.Load();
            Assert.AreEqual("concord", FieldBattle.FleetOf(ascRun, ascRun.Encounters.First(e => e.Tier == 2), "ascendancy"));
            var conRun = ContentLoader.Load(ContentLoader.Concord);
            Assert.AreEqual("ascendancy", FieldBattle.FleetOf(conRun, conRun.Encounters.First(e => e.Tier == 2), "concord"));
        }
    }
}
