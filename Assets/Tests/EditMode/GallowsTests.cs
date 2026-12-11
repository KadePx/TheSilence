using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>Gallows Reach: a moored hulk in three parts whose crane takes your weapons and fires them back.</summary>
    public class GallowsTests
    {
        static OpenCard Gun(OpenBattle b, OpenShip ship, string name, int damage)
            => b.Grant(ship, new OpenCard { Art = "deck_guns", Name = name, Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy, Weapon = new OpenWeapon { Name = name, Fore = true, Sides = true, Aft = true, Range = 60000, Damage = damage } });

        /// <summary>Your flagship with a big gun and a small one, 6 spans from the crane; the hulk's own guns taken off so only the crane acts.</summary>
        static OpenBattle Fight(out OpenShip flag, out OpenShip core, out OpenShip crane, out OpenCard big, out OpenCard small, int flagX = 6000)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), flagX, -3000, 0, 0);
            flag.MaxAP = 8;
            flag.HeatCap = 60;
            flag.Abilities.RemoveAll(a => a.Kind == OpenKind.Fire);
            big = Gun(b, flag, "Big gun", 9);
            small = Gun(b, flag, "Small gun", 2);
            var boss = Bosses.Build(b, "gallows");
            core = b.Get(boss.CoreId);
            crane = b.Get(boss.CraneId);
            foreach (var s in b.Ships) if (s.Side == OpenSide.Enemy) s.Weapons.Clear();
            return b;
        }

        [Test]
        public void TheCraneNamesAWeaponATurnAheadTakesItAndTheHulkFiresItBack()
        {
            var b = Fight(out var flag, out var core, out var crane, out var big, out var small);
            b.Start();
            Assert.IsEmpty(b.Telegraphs, "round 1: nothing yet");
            b.EndTurn();
            Assert.AreEqual(1, b.Telegraphs.Count, "round 2: it says what it will take");
            StringAssert.Contains("TAKES BIG GUN FROM", b.Telegraphs[0].Text);
            Assert.AreEqual(crane.Pos, b.Telegraphs[0].Pos, "the ring is the crane's reach");
            Assert.AreEqual(Bosses.CraneReach + crane.Radius, b.Telegraphs[0].Radius);
            int hull = flag.Hull, shields = flag.ShieldArcs.Sum();
            b.EndTurn();
            Assert.IsTrue(big.Stolen);
            Assert.IsFalse(small.Stolen);
            Assert.Less(flag.Hull + flag.ShieldArcs.Sum(), hull + shields + 4, "the grapple hit it");
            StringAssert.Contains("Grapple Crane has taken Big gun", b.WhyNot(flag, big));
            Assert.IsNull(b.WhyNot(flag, small));
            var mounted = core.Weapons.Single(w => w.Name == "Stolen Big gun");
            Assert.AreEqual(Bosses.StolenDamageCap, mounted.Damage, "no more than 6 in its hands");
            Assert.IsTrue(b.Log.Any(e => e.Kind == OpenEventKind.Boost && e.Text == "STRIPPED  BIG GUN TAKEN"));
            Assert.AreEqual(1, b.Boss.Stolen.Count);
        }

        [Test]
        public void AShipThatLeavesTheRingKeepsItsWeapon()
        {
            var b = Fight(out var flag, out var core, out var crane, out var big, out var small);
            b.Start();
            b.EndTurn();
            Assert.AreEqual(1, b.Telegraphs.Count);
            flag.Pos = new Vec(crane.Pos.X - Bosses.CraneReach - crane.Radius - flag.Radius - 1000, crane.Pos.Y);
            b.EndTurn();
            Assert.IsFalse(big.Stolen);
            Assert.IsEmpty(core.Weapons);
            Assert.IsTrue(b.Log.Any(e => e.Text == "GRAPPLE FALLS SHORT"));
        }

        [Test]
        public void ItNeverTakesTheFleetsLastGun()
        {
            var b = Fight(out var flag, out var core, out var crane, out var big, out var small);
            b.Start();
            for (int i = 0; i < 8; i++) b.EndTurn();
            Assert.IsTrue(big.Stolen);
            Assert.IsFalse(small.Stolen, "one gun is always left");
            Assert.AreEqual(1, b.Boss.Stolen.Count);
            Assert.IsEmpty(b.Telegraphs);
        }

        [Test]
        public void DestroyingTheCraneBringsEveryWeaponHome()
        {
            var b = Fight(out var flag, out var core, out var crane, out var big, out var small);
            b.Start();
            b.EndTurn();
            b.EndTurn();
            Assert.IsTrue(big.Stolen);
            small.Weapon.Damage = 60;
            Assert.IsNull(b.Use(flag.Id, small, OpenChoice.At(crane.Id)));
            Assert.IsFalse(crane.Alive);
            Assert.IsFalse(big.Stolen);
            Assert.IsNull(b.WhyNot(flag, big));
            Assert.IsFalse(core.Weapons.Any(w => w.Name.StartsWith("Stolen")), "and the hulk loses its copy");
            Assert.IsTrue(b.Log.Any(e => e.Text == "BIG GUN RETURNED"));
            Assert.AreEqual(OpenOutcome.Ongoing, b.Outcome, "the keel is the boss");
            for (int i = 0; i < 4; i++) b.EndTurn();
            Assert.IsEmpty(b.Telegraphs, "no crane, no grapple");
        }

        [Test]
        public void AtHalfHullItScuttlesCargoYourShipsCanPickUp()
        {
            var b = Fight(out var flag, out var core, out var crane, out var big, out var small, -6000);
            b.Start();
            int rocks = b.Rocks.Count;
            big.Weapon.Type = OpenDamage.Lance;
            big.Weapon.Damage = core.Hull / 2 + core.MaxShields + 4;
            Assert.IsNull(b.Use(flag.Id, big, OpenChoice.At(core.Id)));
            Assert.AreEqual(1, b.Boss.Phase);
            var crates = b.Rocks.Where(r => r.Scrap > 0).ToList();
            Assert.AreEqual(Bosses.Crates, crates.Count);
            Assert.AreEqual(rocks + Bosses.Crates, b.Rocks.Count);
            Assert.IsTrue(b.Log.Any(e => e.Text == "BOSS  SCUTTLES ITS CARGO"));
            // end a move beside one
            var crate = crates[0];
            flag.Pos = new Vec(crate.Pos.X - crate.Radius - flag.Radius - 4000, crate.Pos.Y);
            flag.MoveLeft = 9000;
            Assert.IsNull(b.MoveTo(flag.Id, new Vec(crate.Pos.X - crate.Radius - flag.Radius - 1000, crate.Pos.Y)));
            Assert.AreEqual(Bosses.CrateScrap, b.Salvage);
            Assert.AreEqual(Bosses.Crates - 1, b.Rocks.Count(r => r.Scrap > 0), "the crate is gone");
        }

        [Test]
        public void CranesTallyTakesAnEnemyGunOnceAFight()
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            b.Perks.Keys.Add("cranes_tally");
            var flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            flag.MaxAP = 8;
            flag.HeatCap = 60;
            var gun = Gun(b, flag, "Test gun", 1);
            var foe = b.Add(new OpenShip { Name = "Frigate", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 600, Hull = 40, MaxHull = 40, Agility = 0 }, 9000, 0, 180, 0);
            foe.Weapons.Add(new OpenWeapon { Name = "Pop gun", Fore = true, Range = 60000, Damage = 1 });
            foe.Weapons.Add(new OpenWeapon { Name = "Main gun", Fore = true, Range = 60000, Damage = 5 });
            b.Start();
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(foe.Id)));
            Assert.AreEqual(2, foe.Weapons[1].Disabled, "its hardest gun, for 2 turns");
            Assert.AreEqual(0, foe.Weapons[0].Disabled);
            Assert.IsTrue(b.Perks.TallyUsed);
            foe.Weapons[1].Disabled = 0;
            gun.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(foe.Id)));
            Assert.AreEqual(0, foe.Weapons[1].Disabled, "once");
        }

        [Test]
        public void GallowsReachHoldsTheSecondGateInSomeRunsPaysItsSalvageAndGivesItsTrophy([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var enc = c.Encounters.Find(e => e.Id == "gallows_reach");
            Assert.IsNotNull(enc);
            Assert.AreEqual(3, enc.Tier);
            Assert.AreEqual(2, enc.Sector);
            Assert.AreEqual("gallows", enc.Boss);
            Assert.IsTrue(Bosses.Known(enc.Boss));
            Assert.IsTrue(c.Relic(enc.Trophy).Trophy);
            Assert.AreEqual("cranes_tally", c.Relic(enc.Trophy).Perk);

            var r = RunRules.NewRun(4, c);
            r.Field = true;
            r.Sector = 2;
            r.PendingEncounter = "gallows_reach";
            r.Phase = RunPhase.Battle;
            var b = FieldBattle.Build(r, c);
            Assert.AreEqual("gallows", b.Boss.Kind);
            var foes = b.Ships.Where(s => s.Side == OpenSide.Enemy && !s.IsCraft).ToList();
            Assert.AreEqual(5, foes.Count, "keel, prow, crane and two Pickers");
            Assert.AreEqual(2, foes.Count(s => s.CoreId == b.Boss.CoreId), "two parts ride with the keel");
            Assert.AreEqual(2, foes.Count(s => s.Name.StartsWith("Picker") && s.Weapons.Any(w => w.Tether > 0)), "the Pickers' grapple arms tether");
            b.Start();
            for (int t = 0; t < 60 && b.Outcome == OpenOutcome.Ongoing; t++) OpenBot.PlayTurn(b);
            Assert.AreNotEqual(OpenOutcome.Ongoing, b.Outcome, "the bot's fight with it ends");

            int scrap = r.Scrap;
            var res = new BattleResult { Outcome = Silence.Core.Battle.BattleOutcome.Victory, Turns = 9, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select(s => s.Hull).ToArray(), Salvage = 10 };
            RunRules.FinishBattle(r, c, res);
            Assert.Contains(enc.Trophy, r.Relics);
            Assert.AreEqual("gallows_reach", r.LastGate);
            Assert.AreEqual(scrap + 10, r.Scrap, "what its ships picked up is paid at a gate too");
        }
    }
}
