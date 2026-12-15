using System.Linq;
using NUnit.Framework;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>R12 part 1: the commander hunts the ship that hurt it most when you last met.</summary>
    public class QuarryTests
    {
        static RunState AtNemesisFight(RunContent c)
        {
            var r = RunRules.NewRun(5, c);
            r.Field = true;
            Assert.IsNull(RunRules.Travel(r, c, RunRules.Choices(r)[0].Id));
            Assert.AreEqual(RunPhase.Battle, r.Phase);
            r.PendingEncounter = RunRules.NemesisEncounterId;
            Assert.GreaterOrEqual(r.Ships.Count(s => s.Alive), 2, "the starter fleet has an escort");
            return r;
        }

        static readonly OpenWeapon Big = new OpenWeapon { Name = "Test", Fore = true, Sides = true, Aft = true, Range = 30000, Damage = 15 };
        static readonly OpenWeapon Small = new OpenWeapon { Name = "Tap", Fore = true, Sides = true, Aft = true, Range = 30000, Damage = 7 };

        [Test]
        public void TheQuarryIsTheShipThatDealtTheCommanderMost()
        {
            var c = ContentLoader.Load();
            var r = AtNemesisFight(c);
            var b = FieldBattle.Build(r, c);
            var boss = b.Ships.Single(s => s.IsCommander);
            var flag = b.Ships.Single(s => s.Side == OpenSide.Player && s.Slot == 0);
            var escort = b.Ships.First(s => s.Side == OpenSide.Player && s.Slot == 1);
            Assert.AreEqual(-1, boss.HuntsId, "no history: nothing hunted");
            b.Hit(flag, Small, boss);
            b.Hit(escort, Big, boss);
            b.Hit(escort, Big, boss);
            Assert.IsTrue(boss.Alive);
            Assert.Greater(b.CommanderDamageBySlot[1], b.CommanderDamageBySlot.TryGetValue(0, out int f) ? f : 0);
            Assert.AreEqual(1, b.CommanderQuarry());

            b.Outcome = OpenOutcome.Victory;
            var res = FieldBattle.Result(b, r);
            Assert.AreEqual(1, res.CommanderQuarry);
            RunRules.FinishBattle(r, c, res);
            Assert.IsTrue(r.Nemesis.Alive);
            Assert.AreEqual(1, r.Nemesis.QuarrySlot);
            Assert.AreEqual(r.Ships[1].Name, r.Nemesis.QuarryName);
            Assert.AreSame(r.Ships[1], RunRules.Quarry(r));

            // the next meeting: the commander's ship hunts that one
            r.Phase = RunPhase.Battle;
            r.PendingEncounter = RunRules.NemesisEncounterId;
            var again = FieldBattle.Build(r, c);
            var hunter = again.Ships.Single(s => s.IsCommander);
            var quarry = again.Ships.Single(s => s.Side == OpenSide.Player && s.Slot == 1);
            Assert.AreEqual(quarry.Id, hunter.HuntsId);
            Assert.IsTrue(again.Ships.Where(s => !s.IsCommander).All(s => s.HuntsId == -1), "only the commander hunts");
        }

        [Test]
        public void AMeetingWhereNoShipHurtItKeepsTheOldQuarry()
        {
            var c = ContentLoader.Load();
            var r = AtNemesisFight(c);
            r.Nemesis.QuarrySlot = 1;
            r.Nemesis.QuarryName = r.Ships[1].Name;
            var res = new BattleResult
            {
                Outcome = BattleOutcome.Victory, Turns = 3, Ordinals = r.Ordinals, Hull = r.Ships.Select(s => s.Hull).ToArray(),
                CommanderPresent = true, CommanderEscaped = true, CommanderHull = 5,
            };
            RunRules.FinishBattle(r, c, res);
            Assert.AreEqual(1, r.Nemesis.QuarrySlot);
        }

        [Test]
        public void ALostQuarryIsNoLongerHunted()
        {
            var c = ContentLoader.Load();
            var r = AtNemesisFight(c);
            r.Nemesis.Meetings = 1;
            r.Nemesis.QuarrySlot = 1;
            r.Nemesis.QuarryName = r.Ships[1].Name;
            r.Ships[1].Alive = false;
            Assert.IsNull(RunRules.Quarry(r));
            var b = FieldBattle.Build(r, c);
            Assert.AreEqual(-1, b.Ships.Single(s => s.IsCommander).HuntsId);
            Assert.IsFalse(RunRules.HailLine(r, c.Nemesis(r.Nemesis.Id)).Contains("{quarry}"));
        }

        // ---- the bias in its aim

        static OpenBattle Duel(int quarryArmor, out OpenShip quarry, out OpenShip other, out OpenShip boss)
        {
            var b = new OpenBattle(3) { RangeBands = false, FocusFire = false, Momentum = false };
            var q = OpenContent.Escort("Quarry");
            var o = OpenContent.Escort("Other");
            q.Side = o.Side = OpenSide.Player;
            quarry = b.Add(q, 0, 3000, 0, 0);
            other = b.Add(o, 0, -3000, 0, 0);
            for (int i = 0; i < 4; i++) { quarry.Armor[i] += quarryArmor; quarry.ShieldArcs[i] = other.ShieldArcs[i] = 0; quarry.MaxShields = other.MaxShields = 0; }
            boss = b.Add(new OpenShip { Name = "Boss", Side = OpenSide.Enemy, Radius = 500, Hull = 60, MaxHull = 60, Armor = new[] { 1, 1, 1, 1 }, MaxSpeed = 2, Agility = 45, IsCommander = true }, 7000, 0, 180, 0);
            boss.Weapons.Add(new OpenWeapon { Name = "Battery", Fore = true, Sides = true, Aft = true, Range = 20000, Damage = 9 });
            return b;
        }

        [Test]
        public void TheCommanderPrefersItsQuarryWhenShotsAreEven()
        {
            foreach (bool huntFirst in new[] { true, false })
            {
                var b = Duel(0, out var quarry, out var other, out var boss);
                boss.HuntsId = huntFirst ? quarry.Id : other.Id;
                OpenAi.Plan(b, boss);
                Assert.AreEqual(boss.HuntsId, boss.IntentTargetId);
            }
        }

        [Test]
        public void ThePullIsAboutThreeHull()
        {
            // control: with no quarry the same setup aims at the softer 'other'
            var c = Duel(2, out _, out var cOther, out var cBoss);
            cBoss.HuntsId = -1;
            OpenAi.Plan(c, cBoss);
            Assert.AreEqual(cOther.Id, cBoss.IntentTargetId, "without the bias the commander takes the softer ship");

            // two hull worse at the quarry: still the quarry
            var b = Duel(2, out var quarry, out var other, out var boss);
            boss.HuntsId = quarry.Id;
            OpenAi.Plan(b, boss);
            Assert.AreEqual(quarry.Id, boss.IntentTargetId);
            Assert.AreEqual(12, OpenAi.QuarryBias, "the bias is three hull points of a shot (4 a point)");
        }

        [Test]
        public void TheCommanderStillTakesAFarBetterShotElsewhere()
        {
            // four hull worse at the quarry: the better shot wins
            var b = Duel(4, out var quarry, out var other, out var boss);
            boss.HuntsId = quarry.Id;
            OpenAi.Plan(b, boss);
            Assert.AreEqual(other.Id, boss.IntentTargetId);
            // and the real turn fires where the forecast says
            var threats = OpenAi.Forecast(b, out _);
            Assert.IsTrue(threats.All(t => t.TargetId == other.Id));
        }

        // ---- the hail

        [Test]
        public void EveryCommanderHasAQuarryLine([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            foreach (var n in c.Nemeses)
            {
                StringAssert.Contains("{quarry}", n.HailQuarry, n.Id);
                Assert.IsFalse(n.HailQuarry.Any(ch => ch > 126), n.Id + ": the pixel font is ASCII only");
            }
        }

        [Test]
        public void TheHailNamesTheQuarry()
        {
            var c = ContentLoader.Load();
            var r = AtNemesisFight(c);
            var def = c.Nemesis(r.Nemesis.Id);
            Assert.AreEqual(def.HailFirst, RunRules.HailLine(r, def), "no quarry before a meeting");
            r.Nemesis.Meetings = 1;
            r.Nemesis.LastOutcome = NemesisOutcome.Escaped;
            r.Nemesis.QuarrySlot = 1;
            r.Nemesis.QuarryName = r.Ships[1].Name;
            string line = RunRules.HailLine(r, def);
            StringAssert.Contains(r.Ships[1].Name, line);
            StringAssert.DoesNotContain("{", line);
        }
    }
}
