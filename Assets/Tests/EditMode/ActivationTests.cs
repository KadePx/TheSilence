using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>
    /// What the battle notes for the view when a relic or a veteran's perk acts (<see cref="OpenBattle.Activations"/>):
    /// each at the right event, on the right ship, with the right number, and nothing in the rules changed by it.
    /// </summary>
    public class ActivationTests
    {
        static OpenShip Sitter(int hull = 30, int armor = 0) => new OpenShip
        {
            Name = "Sitter", Art = "asc_escort", Side = OpenSide.Enemy, MaxSpeed = 0, Radius = 500, Hull = hull, MaxHull = hull,
            ShieldRegen = 0, Armor = new[] { armor, armor, armor, armor }, Agility = 0,
        };

        static OpenBattle Duel(out OpenShip flag, out OpenShip target, int distance = 8000)
        {
            var b = new OpenBattle(1) { RangeBands = false, FocusFire = false, Momentum = false };
            flag = b.Add(OpenContent.Flagship(), 0, 0, 0, 0);
            flag.MaxAP = 8;
            flag.HeatCap = 40;
            target = b.Add(Sitter(), distance, 0, 180, 0);
            return b;
        }

        static OpenWeapon Gun(int damage, OpenDamage type = OpenDamage.Kinetic, int stacks = 0, int range = 12000)
            => new OpenWeapon { Name = "Gun", Fore = true, Sides = true, Aft = true, Range = range, Damage = damage, Type = type, Stacks = stacks };

        static OpenCard Ability(OpenWeapon w) => new OpenCard { Name = "Gun", Kind = OpenKind.Fire, Cost = 1, Target = OpenTarget.Enemy, Weapon = w };

        static List<OpenActivation> Of(OpenBattle b, string key) => b.Activations.Where(a => a.Key == key).ToList();

        static OpenActivation Only(OpenBattle b, string key)
        {
            var all = Of(b, key);
            Assert.AreEqual(1, all.Count, key);
            return all[0];
        }

        [Test]
        public void OpeningSalvoShowsOnItsOneShotAndTheOverchargeOrderDoesNot()
        {
            var b = Duel(out var flag, out var target);
            Veterancy.Apply(flag, new ShipState { Perks = new List<string> { "opening_salvo" } });
            var gun = b.Grant(flag, Ability(Gun(4)));
            b.Start();
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
            var a = Only(b, ActKey.OpeningSalvo);
            Assert.AreEqual(Veterancy.OpeningSalvo, a.Amount);
            Assert.AreEqual(target.Id, a.ShipId, "beside the number it is part of");
            Assert.AreEqual(OpenEventKind.Fired, b.Log[a.At].Kind);
            Assert.AreEqual(target.Id, b.Log[a.At].TargetId);
            flag.Overcharge = 3; // the order's
            gun.Wait = 0;
            Assert.IsNull(b.Use(flag.Id, gun, OpenChoice.At(target.Id)));
            Only(b, ActKey.OpeningSalvo);
        }

        [Test]
        public void ASalvosOpeningBonusShowsAsItLeaves()
        {
            var b = Duel(out var flag, out var target);
            Veterancy.Apply(flag, new ShipState { Perks = new List<string> { "opening_salvo" } });
            var tube = b.Grant(flag, Ability(new OpenWeapon { Name = "Tube", Missile = true, Range = 20000, Damage = 3, Speed = 3000 }));
            b.Start();
            Assert.IsNull(b.Use(flag.Id, tube, OpenChoice.At(target.Id)));
            Assert.AreEqual(OpenEventKind.Launched, b.Log[Only(b, ActKey.OpeningSalvo).At].Kind);
        }

        [Test]
        public void WhatTheRelicsAddToAHitIsNotedOnThatHit()
        {
            var b = Duel(out var flag, out var target, 3500);
            b.RangeBands = b.FocusFire = true;
            b.Perks.BurningBonus = 1;
            b.Perks.IonisedBonus = 2;
            b.Perks.Focus = 1;
            b.Perks.PointBlank = 1;
            b.Perks.Keys.Add("ledger_of_wounds");
            b.Perks.Keys.Add("shell_hoist");
            b.Start();
            b.Hit(flag, Gun(1), target);
            Assert.AreEqual(1, Only(b, ActKey.PointBlank).Amount);
            Assert.IsEmpty(Of(b, ActKey.BurningBonus), "not on fire");
            Assert.IsEmpty(Of(b, ActKey.Focus), "the first hit");
            b.Activations.Clear();
            target.Burning = 2;
            target.Ionised = 1;
            for (int i = 0; i < 4; i++) target.Breached[i] = true;
            b.Hit(flag, Gun(1), target);
            int hit = b.Log.FindLastIndex(e => e.Kind == OpenEventKind.Fired);
            foreach (var (key, amount) in new[] { (ActKey.PointBlank, 1), (ActKey.Focus, 1), (ActKey.BurningBonus, 1), (ActKey.IonisedBonus, 2), ("shell_hoist", 2), ("ledger_of_wounds", 3) })
            {
                var a = Only(b, key);
                Assert.AreEqual(amount, a.Amount, key);
                Assert.AreEqual(hit, a.At, key);
                Assert.AreEqual(target.Id, a.ShipId, key);
                Assert.IsFalse(a.Prevented, key);
            }
            // the enemy's own guns gain nothing by them
            b.Activations.Clear();
            flag.Burning = 2;
            b.Hit(target, Gun(4), flag);
            Assert.IsEmpty(b.Activations);
        }

        [Test]
        public void ArmorFromRelicsShowsOnlyWhatItStopped()
        {
            var b = Duel(out var flag, out var target, 3500);
            for (int i = 0; i < 4; i++) { flag.ShieldArcs[i] = 0; flag.Armor[i] = 1; }
            flag.MaxShields = 0;
            b.Perks.Evading = 1;
            b.Perks.Keys.Add("grapnel_teeth");
            b.Start();
            for (int i = 0; i < 4; i++) flag.ShieldArcs[i] = 0;
            flag.Evading = 2; // 1 of it the relic's
            flag.LowHullArmor = 2;
            flag.Hull = flag.MaxHull / 2 - 1;
            // 1 of its own, 2 evading, 2 last-ditch, 1 teeth: 6 in all
            b.Hit(target, Gun(9), flag);
            Assert.AreEqual(1, Only(b, ActKey.Evading).Amount);
            Assert.AreEqual(2, Only(b, ActKey.LowHullArmor).Amount);
            Assert.AreEqual(1, Only(b, "grapnel_teeth").Amount);
            Assert.IsTrue(b.Activations.All(a => a.Prevented && a.ShipId == flag.Id));
            b.Activations.Clear();
            b.Hit(target, Gun(4), flag); // the rest of the plating would have done
            Assert.IsEmpty(b.Activations);
            b.Hit(target, Gun(5), flag); // only the last-ditch plates made the difference
            Assert.AreEqual(1, Only(b, ActKey.LowHullArmor).Amount);
            Assert.AreEqual(1, b.Activations.Count);
            b.Activations.Clear();
            b.Hit(target, Gun(5, OpenDamage.Lance), flag);
            Assert.IsEmpty(b.Activations, "a lance goes past armor");
        }

        [Test]
        public void ShieldsFromARelicOrAPerkShowWhenAHitNeededThem()
        {
            var b = Duel(out var flag, out var target);
            flag.MaxShields = 5; // 3 its own
            flag.ShieldsFromRelics = 1;
            flag.ShieldsFromPerk = 1;
            b.Start();
            for (int i = 0; i < 4; i++) flag.ShieldArcs[i] = 5;
            b.Hit(target, Gun(3), flag);
            Assert.IsEmpty(b.Activations, "its own shields took it");
            for (int i = 0; i < 4; i++) flag.ShieldArcs[i] = 5;
            b.Hit(target, Gun(4), flag);
            Assert.AreEqual(1, Only(b, ActKey.Shields).Amount);
            Assert.IsEmpty(Of(b, ActKey.HardenedShields));
            b.Activations.Clear();
            for (int i = 0; i < 4; i++) flag.ShieldArcs[i] = 5;
            b.Hit(target, Gun(12), flag);
            Assert.AreEqual(1, Only(b, ActKey.Shields).Amount);
            Assert.AreEqual(1, Only(b, ActKey.HardenedShields).Amount);
            b.Activations.Clear();
            for (int i = 0; i < 4; i++) flag.ShieldArcs[i] = 3;
            b.Hit(target, Gun(12), flag);
            Assert.IsEmpty(b.Activations, "they were already gone");
        }

        [Test]
        public void TheOnceAFightTrophiesNoteWhatTheyStopped()
        {
            var b = Duel(out var flag, out var target);
            b.Perks.Keys.Add("speakers_gavel");
            b.Perks.Keys.Add("last_light");
            b.Start();
            for (int i = 0; i < 4; i++) flag.ShieldArcs[i] = flag.Armor[i] = 0;
            b.Hit(target, Gun(7), flag);
            Assert.AreEqual(7, Only(b, "speakers_gavel").Amount);
            Assert.AreEqual(flag.MaxHull, flag.Hull);
            flag.Hull = 5;
            b.Hit(target, Gun(20), flag);
            Assert.AreEqual(1, flag.Hull);
            Assert.AreEqual(1, Only(b, "last_light").Amount, "of the 5 that would have ended it, 4 landed");
            Assert.IsTrue(b.Activations.All(a => a.Prevented));
        }

        [Test]
        public void AshSealsAndAnchorStoneNoteWhatTheyKeptOff()
        {
            var b = Duel(out var flag, out var target);
            b.Perks.StatusWard = 1;
            b.Perks.Keys.Add("anchor_stone");
            b.Start();
            for (int i = 0; i < 4; i++) flag.ShieldArcs[i] = flag.Armor[i] = 0;
            b.Hit(target, Gun(3, OpenDamage.Plasma, 2), flag);
            Assert.AreEqual(1, flag.Burning);
            Assert.AreEqual(1, Only(b, ActKey.StatusWard).Amount);
            b.Hit(flag, Gun(3, OpenDamage.Plasma, 2), target);
            Only(b, ActKey.StatusWard);
            var was = flag.Pos;
            Assert.AreEqual(0, b.Shove(target.Pos, flag, 2000));
            b.Tether(target, flag, 2);
            Assert.AreEqual(2, Of(b, "anchor_stone").Count);
            Assert.AreEqual(was, flag.Pos);
        }

        [Test]
        public void ColdCoreShowsWhenItKeptTheReactorUnderItsCap()
        {
            foreach (var (heat, kept) in new[] { (8, 0), (9, 1), (10, 2), (11, 0) })
            {
                var b = Duel(out var flag, out _);
                flag.HeatCap = 10; // 8 its own
                flag.HeatCapFromRelics = 2;
                b.Start();
                flag.Heat = heat;
                b.EndTurn();
                if (kept == 0) Assert.IsEmpty(Of(b, ActKey.HeatCap), $"heat {heat}");
                else Assert.AreEqual(kept, Only(b, ActKey.HeatCap).Amount, $"heat {heat}");
            }
        }

        [Test]
        public void TheFirstTurnsGiftsShowAsTheTurnBegins()
        {
            var b = Duel(out var flag, out _);
            b.FirstTurnCommand = 3;
            b.Perks.FirstTurnCommand = 1; // the other 2 are an officer's and a hail's
            Veterancy.Apply(flag, new ShipState { Perks = new List<string> { "ready_crew" } });
            b.Start();
            Assert.AreEqual(1, Only(b, ActKey.FirstCommand).Amount);
            Assert.AreEqual(1, Only(b, ActKey.ReadyCrew).Amount);
            Assert.IsTrue(b.Activations.All(a => b.Log[a.At].Kind == OpenEventKind.TurnStarted));
            b.EndTurn();
            Assert.AreEqual(2, b.Activations.Count, "the first turn only");
        }

        [Test]
        public void LookingAheadNotesNothing()
        {
            var b = Duel(out var flag, out var target, 3500);
            b.RangeBands = b.FocusFire = true;
            b.Perks.BurningBonus = 1;
            b.Perks.PointBlank = 1;
            b.Perks.StatusWard = 1;
            b.Perks.Evading = 1;
            target.Weapons.Add(Gun(6, OpenDamage.Plasma, 2));
            var gun = b.Grant(flag, Ability(Gun(4)));
            b.Start();
            target.Burning = 1;
            b.Activations.Clear();
            int log = b.Log.Count;
            b.PreviewShot(flag, gun, target, false);
            b.Resolve(target.Pos, target, 6, flag, "guns", false, target.Weapons[0]);
            OpenAi.Forecast(b, out _);
            Assert.IsEmpty(b.Activations);
            Assert.AreEqual(log, b.Log.Count);
        }

        /// <summary>Whole fights with every relic there is aboard: each note sits on an event of the log, in order, on a ship, and belongs to a relic held or a perk.</summary>
        [Test]
        public void EveryNoteInARealFightBelongsToSomething([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var seen = new HashSet<string>();
            for (long seed = 1; seed <= 4; seed++)
            {
                var r = RunRules.NewRun(seed, c);
                if (r.EdictChoices.Count > 0) RunRules.AcceptEdict(r, c, 0);
                RunRules.Travel(r, c, RunRules.Choices(r)[0].Id);
                if (r.Phase != RunPhase.Battle) continue;
                r.Relics.Clear();
                r.Relics.AddRange(c.Relics.Select(x => x.Id));
                foreach (var s in r.Ships) s.Perks = Veterancy.All.Select(p => p.Id).ToList();
                var b = FieldBattle.Simulate(r, c);
                Assert.AreEqual(c.Relics.Count, b.Keepsakes.Count);
                Assert.IsNotEmpty(b.Activations);
                int last = -1;
                foreach (var a in b.Activations)
                {
                    Assert.GreaterOrEqual(a.At, last, "in the log's order");
                    last = a.At;
                    Assert.Less(a.At, b.Log.Count);
                    Assert.IsNotNull(b.Get(a.ShipId), a.Key);
                    Assert.IsTrue(b.Keepsakes.Any(k => k.Keys.Contains(a.Key)) || Veterancy.All.Any(p => p.Id == a.Key), $"{a.Key} belongs to no relic");
                    Assert.GreaterOrEqual(a.Amount, 0, a.Key);
                    if (a.Prevented) Assert.AreEqual(OpenSide.Player, b.Get(a.ShipId).Side, a.Key);
                    seen.Add(a.Key);
                }
            }
            CollectionAssert.IsSubsetOf(new[] { ActKey.OpeningSalvo, ActKey.ReadyCrew, ActKey.FirstCommand }, seen);
        }

        [Test]
        public void ARelicThatWorksInBattleHasAKeyToShowItBy([Values("ascendancy", "concord", "chorus")] string faction)
        {
            // these change the run or how a fight is set up, and are never seen acting in one
            var quiet = new HashSet<string> { "damage_control_drills" };
            foreach (var x in ContentLoader.Load(faction).Relics.Where(x => x.FieldOnly && !quiet.Contains(x.Id)))
                Assert.IsNotEmpty(x.Keepsake().Keys, x.Id);
        }
    }
}
