using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>Parhelion, the three rival flagships, the Quarry Engine, the Last Door and the Silence; and the run that now reaches them.</summary>
    public class LateBossTests
    {
        static OpenShip Sitter(string name = "Frigate", int hull = 30) => new OpenShip
        {
            Name = name, Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 600, Hull = hull, MaxHull = hull, Agility = 0,
        };

        static OpenCard Gun(OpenBattle b, OpenShip ship, string name, int damage, bool lance = false)
            => b.Grant(ship, new OpenCard { Art = "deck_guns", Name = name, Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy, Weapon = new OpenWeapon { Name = name, Fore = true, Sides = true, Aft = true, Range = 90000, Damage = damage, Type = lance ? OpenDamage.Lance : OpenDamage.Kinetic } });

        /// <summary>Your flagship far to the left with one gun; the boss built over whatever escorts were added; every enemy gun taken off unless kept.</summary>
        static OpenBattle Fight(string kind, out OpenShip flag, out OpenShip core, int escorts = 0, bool disarm = true, int flagX = -9000)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), flagX, 0, 0, 0);
            flag.MaxAP = 9;
            flag.HeatCap = 90;
            for (int i = 0; i < escorts; i++) b.Add(Sitter(), 9000, (i - 1) * 2500, 180, 0);
            var boss = Bosses.Build(b, kind);
            core = b.Get(boss.CoreId);
            core.MaxSpeed = 0;
            if (disarm) foreach (var s in b.Ships) if (s.Side == OpenSide.Enemy) { s.Weapons.Clear(); s.Launches = 0; s.MaxSpeed = 0; }
            return b;
        }

        static void Fire(OpenBattle b, OpenShip flag, OpenCard gun, OpenShip at)
        {
            gun.Wait = 0;
            flag.AP = 9;
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(at.Id)));
        }

        // ---------------------------------------------------------------- Parhelion

        [Test]
        public void ALanceOnAMirrorBouncesHalfToTheNearestOtherShipAndAShardSplits()
        {
            var b = Fight("parhelion", out var flag, out var core, 1);
            var shard = b.Ships.First(s => s.Name == "Shard");
            Assert.IsTrue(shard.Mirror && core.Mirror);
            shard.Pos = new Vec(core.Pos.X, core.Pos.Y + 4000);
            shard.Hull = shard.MaxHull = 30;
            var lance = Gun(b, flag, "Lance", 12, true);
            var guns = Gun(b, flag, "Guns", 12);
            b.Start();
            Fire(b, flag, guns, core);
            Assert.AreEqual(30, shard.Hull, "guns do not bounce");
            Fire(b, flag, lance, core);
            var hit = b.Log.Last(e => e.Kind == OpenEventKind.Fired && e.TargetId == core.Id);
            Assert.Greater(hit.Amount + hit.Absorbed, 1);
            Assert.AreEqual(30 - (hit.Amount + hit.Absorbed) / 2, shard.Hull, "half, rounded down, to the nearest other ship");

            shard.Hull = 1;
            Fire(b, flag, guns, shard);
            Assert.IsFalse(shard.Alive);
            Assert.AreEqual(2, b.Ships.Count(s => s.Alive && s.IsCraft && s.Name.StartsWith("Splinter")), "a Shard breaks into two Splinters");
        }

        [Test]
        public void ParhelionBuildsAShardFromTheRockItMarks()
        {
            var b = Fight("parhelion", out var flag, out var core);
            b.Rocks.Add(new OpenRock { Name = "Rocks", Art = "iso_rock_a", Pos = new Vec(8000, 6000), Radius = 800 });
            b.Start();
            Assert.IsEmpty(b.Telegraphs);
            b.EndTurn();
            Assert.AreEqual(1, b.Telegraphs.Count);
            StringAssert.Contains("BUILDS A SHARD", b.Telegraphs[0].Text);
            Assert.AreEqual(new Vec(8000, 6000), b.Telegraphs[0].Pos);
            b.EndTurn();
            Assert.IsEmpty(b.Rocks, "the rock is used up");
            var shard = b.Ships.Single(s => s.Alive && s.Name.StartsWith("Shard"));
            Assert.AreEqual(new Vec(8000, 6000), shard.Pos);
            Assert.IsFalse(shard.IsCraft);
        }

        // ---------------------------------------------------------------- the Lumen Tribunal

        [Test]
        public void TheTribunalSentencesAShipAndEveryJudgeFiresAtIt()
        {
            var b = Fight("tribunal", out var flag, out var core, 3);
            var judges = b.Ships.Where(s => s.Role == "judge").ToList();
            Assert.AreEqual(3, judges.Count);
            b.Start();
            Assert.AreEqual(1, b.Telegraphs.Count);
            Assert.AreEqual(flag.Id, b.Telegraphs[0].ShipId, "the ring is on the ship, and follows it");
            StringAssert.Contains("SENTENCED: 3 LANCES", b.Telegraphs[0].Text);
            b.EndTurn();
            Assert.AreEqual(3, b.Log.Count(e => e.Kind == OpenEventKind.Fired && e.TargetId == flag.Id && e.Text == "Judgment lance"));

            // out of a Judge's fore arc there is no shot
            int before = b.Log.Count;
            flag.Pos = new Vec(9000, 30000 > b.HalfHeight ? b.HalfHeight - 2000 : 30000);
            b.EndTurn();
            Assert.AreEqual(0, b.Log.Skip(before).Count(e => e.Kind == OpenEventKind.Fired && e.Text == "Judgment lance"), "abeam of them all");
        }

        [Test]
        public void TheHeraldSpireSilencesTheCourtAndWithNoJudgesTheTribunalFiresItsOwnLance()
        {
            var b = Fight("tribunal", out var flag, out var core, 3);
            var gun = Gun(b, flag, "Guns", 200);
            b.Start();
            Fire(b, flag, gun, b.Ships.First(s => s.Role == "spire"));
            Assert.IsEmpty(b.Telegraphs);
            b.EndTurn();
            Assert.IsEmpty(b.Telegraphs, "no sentence the round after");
            b.EndTurn();
            b.EndTurn();
            Assert.AreEqual(1, b.Telegraphs.Count, "and then it finds its voice again");
            foreach (var j in b.Ships.Where(s => s.Role == "judge").ToList()) Fire(b, flag, gun, j);
            Assert.AreEqual(1, b.Boss.Phase);
            Assert.IsTrue(core.Weapons.Any(w => w.Name == "Spinal lance"));
            Assert.IsEmpty(b.Telegraphs);
        }

        // ---------------------------------------------------------------- the Assembly

        [Test]
        public void TheAssemblyDoesWhatItsLivingSectionsVoteFor()
        {
            var b = Fight("assembly", out var flag, out var core, 1);
            var gun = Gun(b, flag, "Guns", 200);
            Assert.AreEqual(6, b.Ships.Count(s => s.Role.StartsWith("vote:")));
            b.Start();
            Assert.AreEqual("broadside", Bosses.Tally(b, b.Boss, out int broadside, out int shelter, out int launch), "round 1: the Hall votes with the guns");
            Assert.AreEqual((3, 2, 2), (broadside, shelter, launch));
            StringAssert.Contains("BROADSIDE 3  SHELTER 2  LAUNCH 2 - BROADSIDE PASSES", b.Telegraphs[0].Text);
            // kill both gun sections and the vote swings before it is taken
            foreach (var s in b.Ships.Where(s => s.Role == "vote:broadside").ToList()) Fire(b, flag, gun, s);
            Assert.AreEqual("shelter", Bosses.Tally(b, b.Boss, out _, out _, out _));
            int shields = core.ShieldArcs[0];
            b.EndTurn();
            Assert.IsTrue(b.Log.Any(e => e.Text == "BOSS  THE MOTION PASSES: SHELTER"));
            Assert.AreEqual(Bosses.ShelterCap, core.ShieldArcs[0], "the Hall's 5, and 1 over");
            Assert.AreEqual(Bosses.ShelterShields, b.Ships.First(s => s.Alive && s.Role == "vote:shelter").ShieldArcs[0], "a section that had none");
            Assert.IsFalse(b.Log.Any(e => e.Kind == OpenEventKind.Fired && e.Text == "Assembly guns"));
        }

        [Test]
        public void WithTheHallGoneTheRestOfTheAssemblySurrenders()
        {
            var b = Fight("assembly", out var flag, out var core, 2);
            var gun = Gun(b, flag, "Guns", 500, true);
            b.Start();
            Fire(b, flag, gun, core);
            Assert.IsFalse(core.Alive);
            Assert.AreEqual(OpenOutcome.Victory, b.Outcome, "sections go with the Hall and its escorts strike their colours");
        }

        // ---------------------------------------------------------------- the Anthem

        [Test]
        public void HalfOfAHitOnAShipInTheAnthemsSynapseLandsOnTheAnthem()
        {
            var b = Fight("anthem", out var flag, out var core, 1);
            var chorister = b.Ships.First(s => s.Name.StartsWith("Frigate"));
            chorister.Pos = new Vec(core.Pos.X - 5000, 0);
            var gun = Gun(b, flag, "Guns", 9);
            b.Start();
            int coreHull = core.Hull, hull = chorister.Hull;
            Fire(b, flag, gun, chorister);
            int lost = hull - chorister.Hull, passed = coreHull - core.Hull;
            Assert.Greater(passed, 0);
            Assert.AreEqual(passed, lost + (passed - lost), "sanity");
            Assert.IsTrue(passed == lost || passed == lost + 1, "half each, the odd one to the Anthem");
            // outside the synapse it keeps the lot
            chorister.Pos = new Vec(core.Pos.X - Bosses.AnthemSynapse - 3000, 0);
            coreHull = core.Hull;
            Fire(b, flag, gun, chorister);
            Assert.AreEqual(coreHull, core.Hull);
        }

        [Test]
        public void TheSongSilencesShipsInItsRingAndAtHalfHullItShedsFeralChoristers()
        {
            var b = Fight("anthem", out var flag, out var core, 0, true, 9000);
            var gun = Gun(b, flag, "Guns", 1, true);
            b.Start();
            b.EndTurn();
            b.EndTurn();
            Assert.AreEqual(1, b.Telegraphs.Count, "round 3");
            StringAssert.Contains("THE SONG", b.Telegraphs[0].Text);
            b.EndTurn();
            Assert.Greater(flag.Silenced, 0);

            gun.Weapon.Damage = core.Hull / 2 + core.MaxShields + 6;
            Fire(b, flag, gun, core);
            Assert.AreEqual(1, b.Boss.Phase);
            Assert.AreEqual(Bosses.AnthemSynapseShed, core.SynapseReach);
            var shed = b.Ships.Where(s => s.Alive && s.Name.StartsWith("Chorister")).ToList();
            Assert.AreEqual(Bosses.ShedChoristers, shed.Count);
            Assert.IsTrue(shed.All(s => b.IsFeral(s)), "thrown clear of the smaller ring");
        }

        // ---------------------------------------------------------------- the Quarry Engine

        [Test]
        public void EachArmThrowsARockWhereItsRingShowsAndWithNoArmsNothingIsThrown()
        {
            var b = Fight("quarry", out var flag, out var core);
            var gun = Gun(b, flag, "Guns", 200);
            b.Rocks.Add(new OpenRock { Name = "Rocks", Art = "iso_rock_a", Pos = new Vec(core.Pos.X - 6000, 5000), Radius = 800 });
            b.Rocks.Add(new OpenRock { Name = "Rocks", Art = "iso_rock_a", Pos = new Vec(core.Pos.X - 6000, -5000), Radius = 800 });
            b.Rocks.Add(new OpenRock { Name = "Rocks", Art = "iso_rock_a", Pos = new Vec(-20000, 9000), Radius = 800 });
            b.Start();
            Assert.AreEqual(2, b.Telegraphs.Count, "one for each arm; the far rock is out of reach");
            Assert.AreEqual(flag.Pos, b.Telegraphs[0].Pos);
            int total = flag.Hull + flag.ShieldArcs.Sum();
            b.EndTurn();
            Assert.Less(flag.Hull + flag.ShieldArcs.Sum(), total, "it stayed in the ring");
            Assert.AreEqual(1, b.Rocks.Count(r => r.Name == "Rocks"), "both near rocks were thrown");
            Assert.AreEqual(1, b.Rocks.Count(r => r.Name == "Debris"), "the one that missed left debris");

            foreach (var arm in b.Ships.Where(s => s.Role == "arm").ToList()) Fire(b, flag, gun, arm);
            b.Rocks.Add(new OpenRock { Name = "Rocks", Art = "iso_rock_a", Pos = new Vec(core.Pos.X - 6000, 5000), Radius = 800 });
            b.EndTurn();
            Assert.IsEmpty(b.Telegraphs);
        }

        // ---------------------------------------------------------------- the Last Door

        [Test]
        public void TheLastDoorSleepsThenTurnsAndItsCoreIsOpenOnlyWhereNoSlabStands()
        {
            var b = Fight("last_door", out var flag, out var core, 0, false, 2000);
            var slabs = b.Ships.Where(s => s.Role.StartsWith("slab")).ToList();
            Assert.AreEqual(3, slabs.Count);
            b.Start();
            Assert.IsFalse(b.Boss.Awake);
            CollectionAssert.AreEqual(new[] { true, true, true, false }, Enumerable.Range(0, 4).Select(a => Bosses.Covered(b, core, a)).ToArray(), "open to port");
            b.EndTurn();
            Assert.IsFalse(b.Log.Any(e => e.Kind == OpenEventKind.Fired), "dormant: no slab fires");
            b.EndTurn();
            Assert.IsTrue(b.Boss.Awake, "the third round");
            var at = slabs[0].Pos;
            b.EndTurn();
            Assert.AreNotEqual(at, slabs[0].Pos, "the ring has turned a place");
            CollectionAssert.AreEqual(new[] { false, true, true, true }, Enumerable.Range(0, 4).Select(a => Bosses.Covered(b, core, a)).ToArray(), "open to the fore now");
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Fired && e.Text == "Sentinel lance"));

            // from ahead of it (the open side) a hit lands; from astern it is turned
            Assert.IsFalse(b.Resolve(new Vec(core.Pos.X - 9000, core.Pos.Y), flag, 5, core).Deflected);
            Assert.IsTrue(b.Resolve(new Vec(core.Pos.X + 9000, core.Pos.Y), flag, 5, core).Deflected);
        }

        [Test]
        public void AShotWakesTheDoorAndWithOneSlabLeftTheRingSpinsTwiceAsFast()
        {
            var b = Fight("last_door", out var flag, out var core);
            var gun = Gun(b, flag, "Guns", 200, true);
            var slabs = b.Ships.Where(s => s.Role.StartsWith("slab")).ToList();
            b.Start();
            Fire(b, flag, gun, slabs[0]);
            Fire(b, flag, gun, slabs[1]);
            Assert.AreEqual(1, b.Boss.Phase);
            Assert.IsTrue(core.Weapons.Any(w => w.Name == "Threshold beam"));
            b.EndTurn();
            Assert.IsTrue(b.Boss.Awake, "it was shot at");
            int spin = b.Boss.Count;
            b.EndTurn();
            Assert.AreEqual(spin + 2, b.Boss.Count);
        }

        // ---------------------------------------------------------------- the Silence

        [Test]
        public void TheSilenceFightsWithEchoesOfYourOwnShipsAndTheyGoWhenTheMouthDoes()
        {
            var b = Fight("silence", out var flag, out var core);
            var gun = Gun(b, flag, "Long gun", 7);
            var blade = OpenContent.Escort("Blade");
            blade.Side = OpenSide.Player;
            b.Add(blade, -9000, 5000, 0, 0);
            b.Start();
            var echoes = b.Ships.Where(s => s.Echo).ToList();
            Assert.AreEqual(2, echoes.Count);
            var mine = echoes.First(e => e.Name == "Echo of " + flag.Name);
            Assert.AreEqual(OpenSide.Enemy, mine.Side);
            Assert.AreEqual(flag.MaxHull / 2, mine.MaxHull);
            Assert.IsTrue(mine.Weapons.Any(w => w.Name == "Long gun" && w.Damage == 7), "it has your guns");

            gun.Weapon.Type = OpenDamage.Lance;
            gun.Weapon.Damage = 900;
            Fire(b, flag, gun, core);
            Assert.IsTrue(echoes.All(e => !e.Alive));
            Assert.AreEqual(OpenOutcome.Victory, b.Outcome);
        }

        [Test]
        public void TheEyesPaintSilenceFieldsAndTheOpenMouthUnmakesAnOrderEachTurn()
        {
            var b = Fight("silence", out var flag, out var core);
            var gun = Gun(b, flag, "Long gun", 1, true);
            b.AddOrder(OpenContent.Rally());
            b.AddOrder(OpenContent.HoldTheLine());
            b.Start();
            foreach (var e in b.Ships.Where(s => s.Echo)) { e.Weapons.Clear(); e.MaxSpeed = 0; }
            Assert.IsEmpty(b.Telegraphs, "the Eyes are shut");
            gun.Weapon.Damage = core.Hull / 3 + 2;
            Fire(b, flag, gun, core);
            Assert.AreEqual(1, b.Boss.Phase);
            Assert.AreEqual(2, b.Ships.Count(s => s.Echo), "and an Echo of your strongest ship joins the first");
            foreach (var e in b.Ships.Where(s => s.Echo)) { e.Weapons.Clear(); e.MaxSpeed = 0; }
            b.EndTurn();
            Assert.AreEqual(2, b.Telegraphs.Count(t => t.Text == "SILENCE FIELD") + (b.Ships.Count(s => s.Alive && s.Side == OpenSide.Player && !s.IsCraft) == 1 ? 1 : 0), "one field for each Eye with a ship to paint");
            b.EndTurn();
            Assert.Greater(flag.Silenced, 0, "it stayed in the field");

            gun.Weapon.Damage = core.Hull - core.MaxHull / 3 + 1;
            Fire(b, flag, gun, core);
            Assert.AreEqual(2, b.Boss.Phase);
            int orders = b.Orders.Count;
            b.EndTurn();
            Assert.AreEqual(orders - 1, b.Orders.Count);
            Assert.IsTrue(b.Log.Any(e => e.Text != null && e.Text.StartsWith("BOSS  UNMAKES ")));
        }

        [Test]
        public void ReachedFirstTheSilenceIsStillWakingAndItsEyesNeverOpen()
        {
            var b = Fight("silence", out var flag, out var core);
            b.Boss.Waking = true;
            var gun = Gun(b, flag, "Long gun", 1, true);
            b.Start();
            gun.Weapon.Damage = core.Hull / 3 + 2;
            Fire(b, flag, gun, core);
            Assert.AreEqual(0, b.Boss.Phase);
            gun.Weapon.Damage = core.Hull - core.MaxHull / 2 + 1;
            Fire(b, flag, gun, core);
            Assert.AreEqual(2, b.Boss.Phase, "straight to the Mouth");
            Assert.AreEqual(1, b.Ships.Count(s => s.Echo), "no Echo of the strongest");
            b.EndTurn();
            Assert.IsFalse(b.Telegraphs.Any(t => t.Text == "SILENCE FIELD"));
        }

        // ---------------------------------------------------------------- trophies

        [Test]
        public void TheLateTrophiesEachDoTheirOneThing()
        {
            OpenBattle Duel(string perk, out OpenShip flag, out OpenShip foe, out OpenShip other)
            {
                var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
                b.Perks.Keys.Add(perk);
                flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
                flag.MaxAP = 9;
                flag.HeatCap = 90;
                foe = b.Add(Sitter(), 9000, 0, 180, 0);
                other = b.Add(Sitter("Skiff"), 9000, 4000, 180, 0);
                return b;
            }

            var b1 = Duel("sundog_prism", out var flag, out var foe, out var other);
            var lance = Gun(b1, flag, "Lance", 5, true);
            b1.Start();
            Fire(b1, flag, lance, foe);
            Assert.AreEqual(30 - Bosses.SundogDamage, other.Hull, "Sundog Prism: 2 to the nearest other enemy");

            var b2 = Duel("ninth_seal", out flag, out foe, out other);
            var gun = Gun(b2, flag, "Guns", 1);
            b2.Start();
            Fire(b2, flag, gun, foe);
            Assert.AreEqual(Bosses.SealMarks, foe.Marked, "the Seal: the first ship you hit is Marked");
            Fire(b2, flag, gun, other);
            Assert.AreEqual(0, other.Marked, "once a fight");

            var b3 = Duel("speakers_gavel", out flag, out foe, out other);
            foe.Weapons.Add(new OpenWeapon { Name = "Guns", Fore = true, Sides = true, Aft = true, Range = 90000, Damage = 9 });
            b3.Start();
            int total = flag.Hull + flag.ShieldArcs.Sum();
            b3.EndTurn();
            Assert.AreEqual(total, flag.Hull + flag.ShieldArcs.Sum() - (flag.ShieldArcs.Sum() - flag.ShieldArcs.Sum()), "the Gavel: the first shot at the flagship does nothing");
            Assert.IsTrue(b3.Log.Any(e => e.Text == "GAVEL  SHOT STRUCK OUT"));
            Assert.IsTrue(b3.Perks.GavelUsed);

            var b4 = Duel("anthem_shard", out flag, out foe, out other);
            for (int i = 0; i < 4; i++) { flag.ShieldArcs[i] = 0; flag.Armor[i] = 0; }
            flag.MaxShields = flag.Shields = 0;
            b4.Start();
            int with = b4.Resolve(foe.Pos, foe, 5, flag).Hull;
            Assert.AreEqual(with - 1, Bosses.Share(b4, flag, with), "Anthem Shard: 1 less near the flagship");
        }

        // ---------------------------------------------------------------- the run

        [Test]
        public void TheRunIsFourSectorsLongAndTheLastDoorOpensStraightOntoTheSilence([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            Assert.AreEqual(4, c.Config.Sectors);
            Assert.AreEqual("The Approach", c.Faction.SectorInfo(4).Name);
            Assert.AreEqual(3, c.Encounters.Count(e => e.Tier == 3 && e.Sector == 2 && e.Boss != ""), "the Undertow, Gallows Reach and Parhelion");
            var third = c.Encounters.Where(e => e.Tier == 3 && e.Sector == 3).Select(e => e.Id).OrderBy(x => x).ToList();
            CollectionAssert.AreEqual(faction == "ascendancy" ? new[] { "anthem", "assembly" } : faction == "concord" ? new[] { "anthem", "tribunal" } : new[] { "assembly", "tribunal" }, third, "the other two fleets' flagships");
            foreach (var e in c.Encounters.Where(e => e.Boss != ""))
            {
                Assert.IsTrue(Bosses.Known(e.Boss), e.Id);
                if (e.Trophy != "") Assert.IsTrue(c.Relic(e.Trophy).Trophy, e.Id);
            }
            Assert.AreEqual("silence", c.Encounter("last_door").Then);

            // the Approach's gate is always the Door, never the Silence itself
            for (long seed = 1; seed <= 6; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                r.Field = true;
                for (int sector = 2; sector <= 4; sector++)
                {
                    r.Phase = RunPhase.SectorClear;
                    r.SectorRelics.Clear();
                    r.LastGate = "";
                    Assert.IsNull(RunRules.EnterNextSector(r, c, -1));
                    Assert.AreEqual(sector, r.Sector);
                }
                Assert.AreEqual("last_door", RunRules.Gate(r, c).Id);

                r.PendingEncounter = "last_door";
                r.Phase = RunPhase.Battle;
                var won = new BattleResult { Outcome = Silence.Core.Battle.BattleOutcome.Victory, Turns = 9, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => s.Hull).ToArray() };
                RunRules.FinishBattle(r, c, won);
                Assert.AreEqual(RunPhase.SectorClear, r.Phase, "the Door is not the end");
                Assert.AreEqual(RunResult.Ongoing, r.Result);
                Assert.IsNull(RunRules.EnterNextSector(r, c, r.SectorRelics.Count > 0 ? 0 : -1));
                Assert.AreEqual(RunPhase.Battle, r.Phase, "no yard and no map: the Silence is now");
                Assert.AreEqual("silence", r.PendingEncounter);
                Assert.AreEqual(4, r.Sector);
                Assert.AreEqual("silence", FieldBattle.Build(r, c).Boss.Kind);
                RunRules.FinishBattle(r, c, won);
                Assert.AreEqual(RunResult.Victory, r.Result);
            }
        }

        [Test]
        public void EveryLateBossFightBuildsFromARunAndTheBotCanFinishIt([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            foreach (var enc in c.Encounters.Where(e => e.Boss != "" && e.Id != "undertow" && e.Id != "gallows_reach"))
            {
                var r = RunRules.NewRun(4, c);
                r.Field = true;
                r.Sector = System.Math.Max(1, enc.Sector);
                r.PendingEncounter = enc.Id;
                r.Phase = RunPhase.Battle;
                var b = FieldBattle.Build(r, c);
                Assert.AreEqual(enc.Boss, b.Boss.Kind, enc.Id);
                b.Start();
                for (int t = 0; t < 70 && b.Outcome == OpenOutcome.Ongoing; t++) OpenBot.PlayTurn(b);
                Assert.AreNotEqual(OpenOutcome.Ongoing, b.Outcome, enc.Id + ": the bot's fight ends");
            }
        }

        [Test]
        public void ThirdSectorFightsAreTheSecondsMadeTougherAndTheQuarryEngineLeavesItsKey()
        {
            var c = ContentLoader.Load("ascendancy");
            Assert.Greater(c.Config.DeepHullPercent, 0);
            var enc = c.Encounters.First(e => e.Tier == 1 && e.Sector == 2 && !e.Id.StartsWith("cho_"));
            int Hull(int sector)
            {
                var r = RunRules.NewRun(4, c);
                r.Field = true;
                r.Sector = sector;
                r.PendingEncounter = enc.Id;
                r.Phase = RunPhase.Battle;
                return FieldBattle.Build(r, c).Ships.Where(s => s.Side == OpenSide.Enemy && !s.IsCraft).Sum(s => s.MaxHull);
            }
            Assert.Greater(Hull(3), Hull(2));
            Assert.Greater(Hull(4), Hull(3));

            var run = RunRules.NewRun(4, c);
            run.Field = true;
            run.Sector = 3;
            run.PendingEncounter = "quarry";
            run.Phase = RunPhase.Battle;
            RunRules.FinishBattle(run, c, new BattleResult { Outcome = Silence.Core.Battle.BattleOutcome.Victory, Turns = 9, Ordinals = run.Ordinals, Darts = run.Darts, Hull = run.Ships.Select(s => s.Hull).ToArray() });
            Assert.Contains("quarry_key", run.Relics);

            // Quarry Key: two rocks fewer on the table
            int Rocks(bool key)
            {
                var r = RunRules.NewRun(9, c);
                r.Field = true;
                if (key) r.Relics.Add("quarry_key");
                Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
                return r.Phase == RunPhase.Battle ? FieldBattle.Build(r, c).Rocks.Count : -1;
            }
            int plain = Rocks(false);
            if (plain >= 2) Assert.AreEqual(plain - 2, Rocks(true));
        }
    }
}
