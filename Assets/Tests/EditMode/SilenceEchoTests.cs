using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>R13: the Silence wears your run. Its first Echoes are the ships you lost, or the rival's if it got there first.</summary>
    public class SilenceEchoTests
    {
        /// <summary>A run at the Silence with the starting fleet and two more living escorts (Lamp, Brand); you are ahead of the rival unless told otherwise.</summary>
        static RunState AtTheSilence(RunContent c, long seed = 4, bool behind = false)
        {
            var r = RunRules.NewRun(seed, c);
            r.Field = true;
            r.Sector = 4;
            var escort = r.Ships[1];
            r.Ships[1].Name = "Needle";
            r.Ships.Add(new ShipState { Unit = escort.Unit, Name = "Lamp", Hull = escort.MaxHull, MaxHull = escort.MaxHull });
            r.Ships.Add(new ShipState { Unit = escort.Unit, Name = "Brand", Hull = escort.MaxHull + 4, MaxHull = escort.MaxHull + 4 });
            Fleet.Ensure(r, c);
            r.PlayerProgress = 20;
            r.ConcordProgress = behind ? 25 : 10;
            r.PendingEncounter = "silence";
            r.Phase = RunPhase.Battle;
            return r;
        }

        static void Lose(RunState r, int slot, int when)
        {
            r.Ships[slot].Alive = false;
            r.Ships[slot].Hull = 0;
            r.Ships[slot].LostOrder = when;
        }

        static OpenBattle Started(RunState r, RunContent c)
        {
            var b = FieldBattle.Build(r, c);
            b.Start();
            return b;
        }

        static System.Collections.Generic.List<OpenShip> Echoes(OpenBattle b) => b.Ships.Where(s => s.Echo && s.Side == OpenSide.Enemy).OrderBy(s => s.Id).ToList();

        [Test]
        public void SilenceEchoesALostShipBeforeTheSmallestLiveOne()
        {
            var c = ContentLoader.Load("ascendancy");
            var r = AtTheSilence(c);
            Lose(r, 1, 7);
            var guns = r.Ships[1].Fit.Where(id => id >= 0).Select(id => Fleet.Ability(Fleet.Item(r, id)))
                .Where(a => a != null && a.Kind == OpenKind.Fire && a.Weapon != null && !a.Weapon.NoDamage && !a.Weapon.Mine).Select(a => a.Name).ToList();
            var b = Started(r, c);
            var echoes = Echoes(b);
            Assert.AreEqual(2, echoes.Count);
            Assert.AreEqual("Echo of the Needle", echoes[0].Name, "the lost ship first");
            Assert.AreEqual(FieldBattle.FallenRole + "Needle", echoes[0].Role);
            CollectionAssert.AreEquivalent(guns.Count > 0 ? guns : new System.Collections.Generic.List<string> { "Point guns" }, echoes[0].Weapons.Select(w => w.Name).ToList(), "with the guns it went down with");
            var smallest = b.Ships.Where(s => s.Side == OpenSide.Player && !s.IsCraft).OrderBy(s => s.MaxHull).ThenBy(s => s.Id).First();
            Assert.AreEqual("Echo of " + smallest.Name, echoes[1].Name, "then the smallest living ship");
            Assert.IsTrue(b.Log.Any(e => e.Text == "BOSS  IT WEARS THE NEEDLE"));
            Assert.IsTrue(echoes.All(e => OpenAi.OneGun(b, e)), "Echoes keep to one gun a turn");
            StringAssert.Contains("It wears the Needle. ", FieldBattle.Intro(r, c, c.Encounter("silence")));
        }

        [Test]
        public void ALostShipComesBackCappedAtHalfHull()
        {
            var c = ContentLoader.Load("ascendancy");
            var r = AtTheSilence(c);
            r.Ships[1].MaxHull = 200; // a lost battleship
            r.Ships.Add(new ShipState { Unit = r.Ships[2].Unit, Name = "Pin", Hull = 6, MaxHull = 6 });
            Fleet.Ensure(r, c);
            Lose(r, 4, 3);
            Lose(r, 1, 9);
            var b = Started(r, c);
            var live = b.Ships.Where(s => s.Side == OpenSide.Player && !s.IsCraft).OrderBy(s => s.MaxHull).ThenBy(s => s.Id).ToList();
            int cap = live[1].MaxHull / 2;
            var echoes = Echoes(b);
            Assert.AreEqual(2, echoes.Count, "two lost ships: no living ship is copied");
            Assert.AreEqual("Echo of the Needle", echoes[0].Name, "the latest loss first");
            Assert.AreEqual(cap, echoes[0].MaxHull, "never more than the larger of the two Echoes your smallest ships would make");
            Assert.AreEqual(cap, echoes[0].Hull);
            Assert.AreEqual("Echo of the Pin", echoes[1].Name);
            Assert.AreEqual(3, echoes[1].MaxHull, "a small loss is half its own hull");
            StringAssert.Contains("It wears the Needle and the Pin. ", FieldBattle.Intro(r, c, c.Encounter("silence")));
        }

        [Test]
        public void WithNoLossesTheSilenceEchoesTheTwoSmallestAsBefore()
        {
            var c = ContentLoader.Load("ascendancy");
            var r = AtTheSilence(c);
            var b = Started(r, c);
            Assert.IsEmpty(b.Boss.Fallen);
            var live = b.Ships.Where(s => s.Side == OpenSide.Player && !s.IsCraft).OrderBy(s => s.MaxHull).ThenBy(s => s.Id).ToList();
            var echoes = Echoes(b);
            Assert.AreEqual(2, echoes.Count);
            Assert.AreEqual("Echo of " + live[0].Name, echoes[0].Name);
            Assert.AreEqual("Echo of " + live[1].Name, echoes[1].Name);
            Assert.AreEqual(live[0].MaxHull / 2, echoes[0].MaxHull);
            Assert.IsTrue(echoes.All(e => e.Role == ""));
            Assert.IsFalse(b.Log.Any(e => e.Text != null && e.Text.StartsWith("BOSS  IT WEARS")));
            string intro = FieldBattle.Intro(r, c, c.Encounter("silence"));
            Assert.IsFalse(intro.Contains("{fallen}") || intro.Contains("It wears"), intro);
        }

        [Test]
        public void ArrivingSecondTheSilenceWearsTheRivalsShips([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            Assert.GreaterOrEqual(c.Faction.RivalEchoes.Count, 2, "the run file names the rival's ships");
            var r = AtTheSilence(c, behind: true);
            var b = Started(r, c);
            var echoes = Echoes(b);
            Assert.AreEqual(2, echoes.Count);
            Assert.IsTrue(echoes.All(e => e.Role == "rival" && e.Weapons.Count > 0), "the rival's ships, with their guns");
            CollectionAssert.AreEquivalent(new[] { $"Echo of the {c.Faction.RivalName} 1", $"Echo of the {c.Faction.RivalName} 2" }, echoes.Select(e => e.Name).ToList());
            var live = b.Ships.Where(s => s.Side == OpenSide.Player && !s.IsCraft).OrderBy(s => s.MaxHull).ThenBy(s => s.Id).ToList();
            Assert.IsTrue(echoes.All(e => e.MaxHull <= live[1].MaxHull / 2), "no harder than the Echoes before");
            Assert.AreEqual(1, b.Log.Count(e => e.Text == $"BOSS  IT WEARS THE {c.Faction.RivalName.ToUpperInvariant()}'S DEAD"), "said once");
            StringAssert.Contains($"the {c.Faction.RivalName}'s dead", FieldBattle.Intro(r, c, c.Encounter("silence")));

            // your own dead come first; the rival's only make up the two
            var r2 = AtTheSilence(c, behind: true);
            Lose(r2, 1, 5);
            var mixed = Echoes(Started(r2, c));
            Assert.AreEqual("Echo of the Needle", mixed[0].Name);
            Assert.AreEqual("rival", mixed[1].Role);
            Assert.AreEqual($"Echo of the {c.Faction.RivalName}", mixed[1].Name, "one of them: no number");

            // ahead of the rival, it never wears its dead
            Assert.IsTrue(Echoes(Started(AtTheSilence(c), c)).All(e => e.Role != "rival"));
        }

        [Test]
        public void FallenEchoesAreTheSameFromTheSameSeed()
        {
            var c = ContentLoader.Load("concord");
            string Shape(bool behind)
            {
                var r = AtTheSilence(c, 11, behind);
                Lose(r, 1, 6);
                var b = Started(r, c);
                return string.Join(";", Echoes(b).Select(e => $"{e.Name}|{e.MaxHull}|{e.Pos.X},{e.Pos.Y}|{string.Join(",", e.Weapons.Select(w => w.Name + w.Damage))}"));
            }
            Assert.AreEqual(Shape(false), Shape(false));
            Assert.AreEqual(Shape(true), Shape(true));
        }

        [Test]
        public void ALostShipRemembersWhenAndItsEchoIsLaidToRest()
        {
            var c = ContentLoader.Load("ascendancy");
            var r = AtTheSilence(c);
            // the Needle goes down in an ordinary fight
            r.PendingEncounter = c.Encounters.First(e => e.Tier == 1).Id;
            r.NodesVisited = 12;
            var lost = new BattleResult { Outcome = Silence.Core.Battle.BattleOutcome.Victory, Turns = 6, Ordinals = r.Ordinals, Darts = r.Darts, Hull = r.Ships.Select((s, i) => i == 1 ? 0 : s.Hull).ToArray() };
            RunRules.FinishBattle(r, c, lost);
            Assert.IsFalse(r.Ships[1].Alive);
            Assert.AreEqual(12, r.Ships[1].LostOrder);

            r.PendingEncounter = "silence";
            r.Phase = RunPhase.Battle;
            var b = Started(r, c);
            var needle = Echoes(b).First(e => e.Name == "Echo of the Needle");
            b.Scuttle(needle);
            Assert.IsTrue(b.Log.Any(e => e.ShipId == needle.Id && e.Text == "LAID TO REST"));
            b.Scuttle(b.Get(b.Boss.CoreId));
            if (b.Outcome == OpenOutcome.Ongoing) b.EndTurn();
            Assert.AreEqual(OpenOutcome.Victory, b.Outcome);
            var res = FieldBattle.Result(b, r);
            CollectionAssert.AreEqual(new[] { "Needle" }, res.LaidToRest);
            RunRules.FinishBattle(r, c, res);
            Assert.Contains("The Needle was laid to rest at the Last Door.", r.Journal);
        }
    }
}
