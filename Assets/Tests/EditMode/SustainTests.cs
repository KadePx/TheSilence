using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Random;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>
    /// Keeping ships alive and growing them on a field run: the free patch after a won fight, the repair relics, and
    /// veterancy (ranks from won fights survived, a perk at Veteran II and III).
    /// </summary>
    public class SustainTests
    {
        static readonly string[] RepairRelics = { "damage_control_drills", "self_sealing_hull", "yard_contracts", "last_ditch_plating" };

        static RunState AtFirstBattle(RunContent c, long seed = 5, bool field = true)
        {
            var r = RunRules.NewRun(seed, c);
            r.Field = field;
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            Assert.AreEqual(RunPhase.Battle, r.Phase);
            return r;
        }

        /// <summary>A finished fight with each ship left at the hull given (-1: did not fight, 0: lost).</summary>
        static BattleResult Result(RunState r, BattleOutcome outcome, params int[] hull)
            => new BattleResult { Outcome = outcome, Turns = 4, Ordinals = r.Ordinals, Hull = hull };

        static int[] Unhurt(RunState r) => r.Ships.Select(s => s.MaxHull).ToArray();

        // ------------------------------------------------------------ the free patch

        [Test]
        public void AWonFieldFightPatchesAQuarterOfEachShipsMissingHull([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            Assert.AreEqual(25, c.Config.FieldPatchPercent, "the percent is in the faction's run file");
            var r = AtFirstBattle(c);
            Assert.GreaterOrEqual(r.Ships.Count, 1);
            var hull = Unhurt(r);
            hull[0] -= 20;
            if (hull.Length > 1) hull[1] -= 2;
            RunRules.FinishBattle(r, c, Result(r, BattleOutcome.Victory, hull));
            Assert.AreEqual(RunPhase.Reward, r.Phase);
            int regrow = c.Config.RegrowAfterFight;
            var flag = r.Flagship;
            Assert.AreEqual(System.Math.Min(flag.MaxHull, flag.MaxHull - 20 + 5 + regrow), flag.Hull, "a quarter of 20 is 5");
            StringAssert.Contains($"{flag.Name} +5 hull", r.Reward.Patch);
            StringAssert.StartsWith("Crews patched the fleet:", r.Reward.Patch);
            if (hull.Length > 1)
            {
                var escort = r.Ships[1];
                Assert.AreEqual(System.Math.Min(escort.MaxHull, escort.MaxHull - 2 + 1 + regrow), escort.Hull, "a quarter of 2 rounds down to 0, and a damaged ship mends at least 1");
                StringAssert.Contains($"{escort.Name} +1 hull", r.Reward.Patch);
            }
        }

        [Test]
        public void NothingIsPatchedWhenNothingIsHurtOrTheFightWasNotWon()
        {
            var c = ContentLoader.Load();
            var whole = AtFirstBattle(c);
            RunRules.FinishBattle(whole, c, Result(whole, BattleOutcome.Victory, Unhurt(whole)));
            Assert.AreEqual("", whole.Reward.Patch, "an unhurt fleet has nothing to say");

            var standoff = AtFirstBattle(c);
            var hull = Unhurt(standoff);
            hull[0] -= 12;
            RunRules.FinishBattle(standoff, c, Result(standoff, BattleOutcome.Withdrawal, hull));
            Assert.AreEqual(standoff.Flagship.MaxHull - 12, standoff.Flagship.Hull, "a stand-off is no win: no patch");

            var hex = AtFirstBattle(c, field: false);
            hull = Unhurt(hex);
            hull[0] -= 12;
            RunRules.FinishBattle(hex, c, Result(hex, BattleOutcome.Victory, hull));
            Assert.AreEqual(hex.Flagship.MaxHull - 12, hex.Flagship.Hull, "only field runs patch");
            Assert.AreEqual("", hex.Reward.Patch);
        }

        [Test]
        public void ThePatchRoundsDownMendsAtLeastOneAndDrillsAddToIt()
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(3, c);
            r.Field = true;
            var s = new ShipState { Name = "Test", MaxHull = 30, Hull = 10 };
            Assert.AreEqual(5, RunRules.PatchAmount(r, c, s), "25% of 20");
            s.Hull = 29;
            Assert.AreEqual(1, RunRules.PatchAmount(r, c, s), "at least 1 when damaged");
            s.Hull = 30;
            Assert.AreEqual(0, RunRules.PatchAmount(r, c, s), "nothing when whole");
            s.Hull = 10;
            RunRules.GainRelic(r, c, "damage_control_drills");
            Assert.AreEqual(40, RunRules.PatchPercent(r, c));
            Assert.AreEqual(8, RunRules.PatchAmount(r, c, s), "40% of 20");
            s.Alive = false;
            Assert.AreEqual(0, RunRules.PatchAmount(r, c, s), "a lost ship is not patched");
        }

        // ------------------------------------------------------------ repair relics

        [Test]
        public void EveryFactionCanFindTheRepairRelics([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var r = RunRules.NewRun(1, c);
            r.Field = true;
            var pool = RunRules.RelicPool(r, c).Select(x => x.Id).ToList();
            foreach (string id in RepairRelics)
            {
                var relic = c.Relic(id);
                Assert.IsFalse(relic.Trophy, id);
                Assert.IsNotEmpty(relic.Text, id);
                Assert.IsFalse(relic.Icon.StartsWith("relic_" + id), $"{id} uses an icon that already exists");
                Assert.Contains(id, pool, $"{faction} is offered {id}");
            }
            Assert.AreEqual(15, c.Relic("damage_control_drills").PatchPercent);
            Assert.AreEqual(1, c.Relic("self_sealing_hull").MendPerTurn);
            Assert.AreEqual(1, c.Relic("yard_contracts").YardRepairDiscount);
            Assert.AreEqual(2, c.Relic("last_ditch_plating").LowHullArmor);
        }

        [Test]
        public void YardContractsMakeRepairsCheaperButNeverFree()
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(1, c);
            int per = c.Config.RepairCostPerHull;
            Assert.AreEqual(per, RunRules.RepairCostPerHull(r, c));
            r.Flagship.Hull = r.Flagship.MaxHull - 10;
            RunRules.GainRelic(r, c, "yard_contracts");
            Assert.AreEqual(System.Math.Max(1, per - 1), RunRules.RepairCostPerHull(r, c));
            Assert.AreEqual(10 * System.Math.Max(1, per - 1), RunRules.RepairCost(r, c, 0));

            r.Phase = RunPhase.Shipyard;
            r.Shop.Active = true;
            r.Scrap = 1000;
            Assert.IsNull(RunRules.Repair(r, c, 0));
            Assert.AreEqual(1000 - 10 * System.Math.Max(1, per - 1), r.Scrap, "the yard charges the lower price");

            int was = c.Config.RepairCostPerHull;
            c.Config.RepairCostPerHull = 1;
            Assert.AreEqual(1, RunRules.RepairCostPerHull(r, c), "never below 1 a point");
            c.Config.RepairCostPerHull = was;
        }

        static OpenShip Sitter() => new OpenShip
        {
            Name = "Sitter", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 500, Hull = 40, MaxHull = 40,
            Armor = new[] { 0, 0, 0, 0 }, Agility = 0,
        };

        static OpenBattle Duel(out OpenShip flag, out OpenShip target)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            target = b.Add(Sitter(), 8000, 0, 180, 0);
            return b;
        }

        [Test]
        public void ASelfSealingHullMendsOneEachTurnAfterTheFirst()
        {
            var b = Duel(out var flag, out _);
            flag.MendPerTurn = 1;
            flag.Hull = flag.MaxHull - 2;
            b.Start();
            Assert.AreEqual(flag.MaxHull - 2, flag.Hull, "nothing on the first turn");
            b.EndTurn();
            Assert.AreEqual(flag.MaxHull - 1, flag.Hull, "1 back as the second turn begins");
            b.EndTurn();
            b.EndTurn();
            Assert.AreEqual(flag.MaxHull, flag.Hull, "never past its max");
        }

        [Test]
        public void LastDitchPlatingArmorsAShipBelowHalfHull()
        {
            var b = Duel(out var flag, out var target);
            flag.LowHullArmor = 2;
            flag.Shields = 0;
            var gun = new OpenWeapon { Name = "Test gun", Fore = true, Sides = true, Range = 12000, Damage = 10 };
            int healthy = b.Resolve(target.Pos, target, 10, flag, "guns", false, gun).Hull;
            flag.Hull = flag.MaxHull / 2;
            Assert.AreEqual(healthy, b.Resolve(target.Pos, target, 10, flag, "guns", false, gun).Hull, "at half, not below: no extra plating");
            flag.Hull = flag.MaxHull / 2 - 1;
            Assert.AreEqual(healthy - 2, b.Resolve(target.Pos, target, 10, flag, "guns", false, gun).Hull, "below half: 2 more armor");
        }

        [Test]
        public void TheRepairRelicsReachEveryShipOfYoursOnTheField()
        {
            var c = ContentLoader.Load();
            var r = AtFirstBattle(c);
            RunRules.GainRelic(r, c, "self_sealing_hull");
            RunRules.GainRelic(r, c, "last_ditch_plating");
            var b = FieldBattle.Build(r, c);
            var mine = b.Ships.Where(s => s.Side == OpenSide.Player && !s.IsCraft).ToList();
            Assert.IsNotEmpty(mine);
            foreach (var s in mine)
            {
                Assert.AreEqual(1, s.MendPerTurn, s.Name);
                Assert.AreEqual(2, s.LowHullArmor, s.Name);
            }
            Assert.IsTrue(b.Ships.Where(s => s.Side == OpenSide.Enemy).All(s => s.MendPerTurn == 0 && s.LowHullArmor == 0), "never the enemy's");
        }

        // ------------------------------------------------------------ veterancy

        [Test]
        public void ShipsRankUpAtFourAndEightWonFightsSurvived()
        {
            var c = ContentLoader.Load();
            var cfg = c.Config;
            CollectionAssert.AreEqual(new[] { 4, 8 }, cfg.RankFights, "from the run file");
            var r = RunRules.NewRun(2, c);
            var ship = r.Flagship;
            int max = ship.MaxHull;
            var rng = new Pcg32(9);
            // only the flagship fought
            var won = new BattleResult { Outcome = BattleOutcome.Victory, Hull = r.Ships.Select((s, i) => i == 0 ? s.Hull : -1).ToArray() };
            Assert.AreEqual(1, Veterancy.Rank(cfg, ship), "every ship starts at rank I");
            for (int i = 0; i < 3; i++) Veterancy.CountFight(r, c, won, rng);
            Assert.AreEqual(1, Veterancy.Rank(cfg, ship));
            Assert.AreEqual(1, Veterancy.FightsToNext(cfg, ship));
            Assert.AreEqual(-1, Veterancy.Waiting(r));
            var lines = Veterancy.CountFight(r, c, won, rng);
            Assert.AreEqual(2, Veterancy.Rank(cfg, ship));
            Assert.AreEqual(max + cfg.RankHull, ship.MaxHull, "rank II: +2 max hull at once");
            Assert.AreEqual(cfg.RankDamage, Veterancy.DamageBonus(cfg, ship));
            Assert.IsTrue(lines.Any(l => l.Contains("Veteran II")));
            Assert.AreEqual(0, Veterancy.Waiting(r), "the flagship has a perk to choose");
            Assert.AreEqual(Veterancy.Offered, ship.PerkChoices.Distinct().Count());

            string taken = ship.PerkChoices[1];
            Assert.IsNull(Veterancy.Choose(r, 0, 1));
            CollectionAssert.AreEqual(new[] { taken }, ship.Perks);
            Assert.IsEmpty(ship.PerkChoices);
            Assert.IsNotNull(Veterancy.Choose(r, 0, 0), "nothing more to choose");

            for (int i = 0; i < 3; i++) Veterancy.CountFight(r, c, won, rng);
            Assert.AreEqual(2, Veterancy.Rank(cfg, ship));
            Veterancy.CountFight(r, c, won, rng);
            Assert.AreEqual(3, Veterancy.Rank(cfg, ship), "rank III at 8");
            Assert.AreEqual(max + 2 * cfg.RankHull, ship.MaxHull);
            Assert.AreEqual(2 * cfg.RankDamage, Veterancy.DamageBonus(cfg, ship));
            Assert.IsFalse(ship.PerkChoices.Contains(taken), "never a perk it already has");
            Assert.AreEqual(Veterancy.Offered, ship.PerkChoices.Count);
            Assert.IsNull(Veterancy.Choose(r, 0, 0));
            Assert.AreEqual(2, ship.Perks.Distinct().Count());

            for (int i = 0; i < 5; i++) Veterancy.CountFight(r, c, won, rng);
            Assert.AreEqual(3, Veterancy.Rank(cfg, ship), "III is the top");
            Assert.AreEqual(0, Veterancy.FightsToNext(cfg, ship));
            Assert.AreEqual(-1, Veterancy.Waiting(r));
        }

        [Test]
        public void OnlyShipsThatFoughtAndCameThroughCountTheFight()
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(2, c);
            Assert.GreaterOrEqual(r.Ships.Count, 2, "the Ascendancy starts with an escort");
            var hull = r.Ships.Select(s => s.Hull).ToArray();
            hull[1] = 0;
            Veterancy.CountFight(r, c, new BattleResult { Outcome = BattleOutcome.Victory, Hull = hull }, new Pcg32(1));
            Assert.AreEqual(1, r.Flagship.Fights);
            Assert.AreEqual(0, r.Ships[1].Fights, "lost in the fight");
            hull[1] = -1;
            Veterancy.CountFight(r, c, new BattleResult { Outcome = BattleOutcome.Victory, Hull = hull }, new Pcg32(1));
            Assert.AreEqual(0, r.Ships[1].Fights, "not in the fight");
        }

        [Test]
        public void AWonFieldFightPromotesAndTheEscortsRankDiesWithIt()
        {
            var c = ContentLoader.Load();
            var r = AtFirstBattle(c);
            r.Flagship.Fights = c.Config.RankFights[0] - 1;
            r.Ships[1].Fights = c.Config.RankFights[1] - 1;
            int flagMax = r.Flagship.MaxHull, escortMax = r.Ships[1].MaxHull;
            RunRules.FinishBattle(r, c, Result(r, BattleOutcome.Victory, Unhurt(r)));
            Assert.AreEqual(RunPhase.Reward, r.Phase);
            Assert.AreEqual(c.Config.RankFights[0], r.Flagship.Fights);
            Assert.AreEqual(flagMax + c.Config.RankHull, r.Flagship.MaxHull);
            Assert.AreEqual(escortMax + c.Config.RankHull, r.Ships[1].MaxHull, "rank II to III");
            Assert.AreEqual(0, Veterancy.Waiting(r));
            Assert.IsTrue(r.Journal.Any(l => l.Contains("Veteran II")));

            // the escort is lost and the yard builds a new one: green crew, its own hull again
            var escort = r.Ships[1];
            escort.Alive = false;
            r.Phase = RunPhase.Shipyard;
            r.Shop.Active = true;
            r.Scrap = 500;
            Assert.IsNull(RunRules.RebuildEscort(r, c));
            Assert.AreEqual(escortMax - c.Config.RankHull, escort.MaxHull, "rank II's hull goes with the old ship");
            Assert.AreEqual(0, escort.Fights);
            Assert.IsEmpty(escort.Perks);
            Assert.IsEmpty(escort.PerkChoices);
        }

        [Test]
        public void RankAndPerksChangeTheShipInBattle()
        {
            var c = ContentLoader.Load();
            var plain = FieldBattle.Build(AtFirstBattle(c), c);
            var r = AtFirstBattle(c);
            r.Flagship.Fights = c.Config.RankFights[1];
            r.Flagship.Perks = new List<string> { "fleet_footed", "hardened_shields", "opening_salvo", "ready_crew" };
            var vet = FieldBattle.Build(r, c);
            var a = plain.Ships.First(s => s.Flagship);
            var b = vet.Ships.First(s => s.Flagship);
            Assert.AreEqual(a.MaxSpeed + Veterancy.FleetFooted, b.MaxSpeed);
            Assert.AreEqual(a.MaxShields + 1, b.MaxShields);
            Assert.AreEqual(b.MaxShields, b.Shields);
            Assert.AreEqual(Veterancy.OpeningSalvo, b.Overcharge);
            Assert.AreEqual(1, b.FirstTurnAP);
            var gunsA = a.Abilities.Where(x => x.Weapon != null).ToList();
            var gunsB = b.Abilities.Where(x => x.Weapon != null).ToList();
            Assert.IsNotEmpty(gunsA);
            for (int i = 0; i < gunsA.Count; i++)
                Assert.AreEqual(gunsA[i].Weapon.Damage + 2 * c.Config.RankDamage, gunsB[i].Weapon.Damage, gunsB[i].Name);
            // the escort, still rank I, is as it was
            var escortA = plain.Ships.First(s => s.Side == OpenSide.Player && s.Slot == 1);
            var escortB = vet.Ships.First(s => s.Side == OpenSide.Player && s.Slot == 1);
            Assert.AreEqual(escortA.MaxShields, escortB.MaxShields);
            Assert.AreEqual(0, escortB.Overcharge);
        }

        [Test]
        public void OpeningSalvoAddsToTheFirstShotOnly()
        {
            int Shot(bool salvo, out int second)
            {
                var b = Duel(out var flag, out var target);
                flag.MaxAP = 6;
                if (salvo) Veterancy.Apply(flag, new ShipState { Perks = new List<string> { "opening_salvo" } });
                b.Start();
                var gun = b.Grant(flag, new OpenCard { Name = "Gun", Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy, Weapon = new OpenWeapon { Name = "Gun", Fore = true, Sides = true, Range = 12000, Damage = 4 } });
                Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
                int first = target.MaxHull - target.Hull;
                b.EndTurn();
                Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
                second = target.MaxHull - target.Hull - first;
                return first;
            }
            Assert.AreEqual(4, Shot(false, out int plainSecond));
            Assert.AreEqual(7, Shot(true, out int salvoSecond), "+3 on the first shot");
            Assert.AreEqual(plainSecond, salvoSecond, "and nothing after");
        }

        [Test]
        public void ReadyCrewHasAnActionMoreOnTheFirstTurnOnly()
        {
            var b = Duel(out var flag, out _);
            Veterancy.Apply(flag, new ShipState { Perks = new List<string> { "ready_crew" } });
            b.Start();
            Assert.AreEqual(flag.MaxAP + 1, flag.AP);
            b.EndTurn();
            Assert.AreEqual(flag.MaxAP, flag.AP);
        }

        [Test]
        public void RanksPerksAndThePatchSurviveASave()
        {
            var c = ContentLoader.Load();
            var r = AtFirstBattle(c);
            var hull = Unhurt(r);
            hull[0] -= 8;
            r.Flagship.Fights = c.Config.RankFights[0] - 1;
            RunRules.FinishBattle(r, c, Result(r, BattleOutcome.Victory, hull));
            r.Flagship.Perks.Add("ready_crew");
            var loaded = RunJson.FromJson(RunJson.ToJson(r));
            Assert.AreEqual(c.Config.RankFights[0], loaded.Flagship.Fights);
            CollectionAssert.AreEqual(r.Flagship.Perks, loaded.Flagship.Perks);
            CollectionAssert.AreEqual(r.Flagship.PerkChoices, loaded.Flagship.PerkChoices);
            Assert.AreEqual(Veterancy.Offered, loaded.Flagship.PerkChoices.Count);
            Assert.AreEqual(r.Reward.Patch, loaded.Reward.Patch);
            Assert.IsNotEmpty(loaded.Reward.Patch);
            Assert.AreEqual(RunJson.ToJson(r), RunJson.ToJson(loaded));
        }

        [Test]
        public void TheBotTakesAPerkWheneverOneIsWaiting()
        {
            var c = ContentLoader.Load();
            var r = RunRules.NewRun(4, c);
            r.Field = true;
            r.Flagship.PerkChoices = new List<string> { "fleet_footed", "opening_salvo", "ready_crew" };
            RunBot.Step(r, c);
            Assert.AreEqual(-1, Veterancy.Waiting(r));
            CollectionAssert.AreEqual(new[] { "opening_salvo" }, r.Flagship.Perks);
        }

        [Test]
        public void BotRunsGrowVeterans([Values("ascendancy", "concord")] string faction)
        {
            var c = ContentLoader.Load(faction);
            int veterans = 0;
            for (long seed = 1; seed <= 6; seed++)
            {
                var r = RunBot.Play(seed, c, 500, true);
                veterans += r.Ships.Count(s => Veterancy.Rank(c, s) >= 2);
                // one perk a rank past I (the last fight of a run can leave one still to choose)
                foreach (var s in r.Ships)
                    Assert.AreEqual(Veterancy.Rank(c, s) - 1, s.Perks.Count + (s.PerkChoices.Count > 0 ? 1 : 0), $"{s.Name}: one perk a rank past I");
            }
            TestContext.WriteLine($"{faction}: {veterans} veteran ships across 6 bot runs");
            Assert.Greater(veterans, 0);
        }
    }
}
