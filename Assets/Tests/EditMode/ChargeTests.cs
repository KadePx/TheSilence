using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The elite signature charge: a lane declared a turn ahead that hits every ship in it, either side.</summary>
    public class ChargeTests
    {
        static OpenWeapon Lance(OpenDamage type = OpenDamage.Plasma, int stacks = 2)
            => new OpenWeapon { Name = "Plasma battery", Fore = true, Range = 12000, Damage = 3, Type = type, Stacks = stacks, Source = "other", Charged = true };

        static OpenShip Hulk(string name, int maxSpeed = 0)
            => new OpenShip
            {
                Name = name, Side = OpenSide.Enemy, Radius = 500, Hull = 30, MaxHull = 30, Armor = new int[4], MaxSpeed = maxSpeed, Agility = 45, HeatCap = 6,
            };

        /// <summary>Your flagship at the origin, the lead 7 spans east facing it with only its charged weapon, a picket between them.</summary>
        static (OpenBattle b, OpenShip flag, OpenShip lead, OpenShip picket) Table(int flagY = 0)
        {
            var b = new OpenBattle(3) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), 0, flagY, 0, 0);
            var lead = Hulk("Lead");
            lead.Weapons.Add(Lance());
            b.Add(lead, 7000, 0, 180, 0);
            var picket = b.Add(Hulk("Picket"), 3500, 0, 180, 0);
            b.Start();
            return (b, flag, lead, picket);
        }

        static OpenTelegraph LaneOf(OpenBattle b) => b.Telegraphs.FirstOrDefault(t => t.Width > 0);

        [Test]
        public void TheLaneIsNotDeclaredOnTurnOneOrWithNoTargetInIt()
        {
            var (b, flag, lead, _) = Table();
            Assert.AreEqual(1, b.Turn);
            Assert.IsNull(LaneOf(b), "no charge on the first turn");
            b.EndTurn();
            Assert.AreEqual(2, b.Turn);
            Assert.IsNotNull(LaneOf(b), "the second turn, your flagship ahead: it charges");

            var (b2, _, lead2, _) = Table(9000);
            b2.EndTurn();
            Assert.IsNull(LaneOf(b2), "nothing of yours in the lane: no charge");
            Assert.IsFalse(lead2.Charging);
        }

        [Test]
        public void AChargedLaneHitsEveryShipInItOnBothSides()
        {
            var (b, flag, lead, picket) = Table();
            var aside = b.Add(OpenContent.Escort("Blade"), 0, 8000, 0, 0);
            b.EndTurn();
            var lane = LaneOf(b);
            Assert.IsNotNull(lane);
            Assert.AreEqual(6, lane.Damage, "twice the weapon's damage");
            StringAssert.Contains("TO ALL IN THE LANE", lane.Text);
            int picketHull = picket.Hull, asideHull = aside.Hull;
            int from = b.Log.Count;
            b.EndTurn();
            var hits = b.Log.Skip(from).Where(e => e.Kind == OpenEventKind.Fired && e.ShipId == lead.Id).Select(e => e.TargetId).ToList();
            CollectionAssert.Contains(hits, flag.Id, "your ship in the lane is hit");
            CollectionAssert.Contains(hits, picket.Id, "and its own picket with it");
            CollectionAssert.DoesNotContain(hits, aside.Id);
            Assert.AreEqual(6, b.Log.Skip(from).First(e => e.Kind == OpenEventKind.Fired && e.ShipId == lead.Id && e.TargetId == picket.Id).Amount, "the picket has no shields or armor");
            Assert.IsTrue(b.Log.Skip(from).Any(e => e.Kind == OpenEventKind.Boost && e.ShipId == picket.Id && e.Text == "BURNING 2"), "plasma leaves its fire on its own ship too");
            Assert.Less(picket.Hull, picketHull - 6, "and it burns as its own turn begins");
            Assert.AreEqual(asideHull, aside.Hull);
            Assert.IsNull(LaneOf(b), "fired: the lane is gone");
        }

        [Test]
        public void TheChargingLeadHoldsPositionAndHeading()
        {
            var (b, flag, lead, _) = Table();
            b.EndTurn();
            Assert.IsTrue(lead.Charging);
            Assert.IsFalse(lead.IntentMoves);
            lead.MaxSpeed = 6; // it could move now, and would turn to bring a gun round
            lead.Weapons.Add(new OpenWeapon { Name = "Guns", Sides = true, Range = 12000, Damage = 2 });
            var pos = lead.Pos;
            int heading = lead.Heading;
            b.EndTurn();
            Assert.AreEqual(pos, lead.Pos);
            Assert.AreEqual(heading, lead.Heading);
            Assert.IsFalse(lead.Charging, "the hold lasts the one turn");
            Assert.IsNull(LaneOf(b), "and it waits a turn before the next charge");
        }

        [Test]
        public void AChargedWeaponNeverFiresAsAnOrdinaryGun()
        {
            var (b, flag, lead, _) = Table();
            Assert.AreEqual(-1, lead.IntentTargetId, "the charged weapon is not a gun it declares");
            Assert.IsFalse(OpenAi.Forecast(b, out _).Any(t => t.ShooterId == lead.Id), "no lane yet, so no shot");
            int from = b.Log.Count;
            b.EndTurn();
            Assert.IsFalse(b.Log.Skip(from).Any(e => e.Kind == OpenEventKind.Fired && e.ShipId == lead.Id), "turn one: nothing fired");
            // in the turn it charges, its lane is all the weapon does: one hit on each ship in it, no more
            from = b.Log.Count;
            b.EndTurn();
            Assert.AreEqual(1, b.Log.Skip(from).Count(e => e.Kind == OpenEventKind.Fired && e.ShipId == lead.Id && e.TargetId == flag.Id));
        }

        [Test]
        public void ALaneFizzlesIfTheLeadIsStunned()
        {
            var (b, flag, lead, picket) = Table();
            b.EndTurn();
            Assert.IsNotNull(LaneOf(b));
            lead.StunnedThroughTurn = b.Turn;
            int flagHull = flag.Hull, picketHull = picket.Hull, from = b.Log.Count;
            b.EndTurn();
            Assert.IsTrue(b.Log.Skip(from).Any(e => e.Kind == OpenEventKind.Boost && e.ShipId == lead.Id && e.Text == "CHARGE LOST"));
            Assert.IsFalse(b.Log.Skip(from).Any(e => e.Kind == OpenEventKind.Fired && e.ShipId == lead.Id));
            Assert.AreEqual(flagHull, flag.Hull);
            Assert.AreEqual(picketHull, picket.Hull);

            // Overheated in between: the same
            var (b2, flag2, lead2, _) = Table();
            b2.EndTurn();
            lead2.Heat = lead2.HeatCap;
            from = b2.Log.Count;
            b2.EndTurn();
            Assert.IsTrue(b2.Log.Skip(from).Any(e => e.Kind == OpenEventKind.Boost && e.ShipId == lead2.Id && e.Text == "CHARGE LOST"));
            Assert.IsFalse(b2.Log.Skip(from).Any(e => e.Kind == OpenEventKind.Fired && e.ShipId == lead2.Id));
        }

        [Test]
        public void TheLaneTelegraphSurvivesBossPlan()
        {
            var b = new OpenBattle(3) { RangeBands = false, FocusFire = false, Momentum = false };
            var flag = b.Add(OpenContent.Flagship(), -4000, 0, 0, 0);
            flag.MaxHull = flag.Hull = 200;
            Bosses.Build(b, "undertow");
            var lead = Hulk("Lead");
            lead.Weapons.Add(Lance());
            b.Add(lead, 3000, 0, 180, 0);
            b.Start();
            b.EndTurn();
            Assert.AreEqual(2, b.Turn);
            Assert.IsTrue(b.Telegraphs.Any(t => t.Width > 0 && t.ShipId == lead.Id), "the boss's plan clears the table first; the lane comes after");
        }

        [Test]
        public void TheForecastCountsTheLane()
        {
            var (b, flag, lead, _) = Table();
            b.EndTurn();
            var lane = OpenAi.Forecast(b, out _).Where(t => t.ShooterId == lead.Id).ToList();
            Assert.AreEqual(1, lane.Count, "your flagship in the lane; its own picket is not yours to count");
            Assert.IsTrue(lane[0].Lane);
            Assert.IsFalse(OpenAi.Forecast(b, out _, flag.Id, new Vec(0, 6000)).Any(t => t.Lane), "moved clear, it says so");
            int from = b.Log.Count;
            b.EndTurn();
            Assert.AreEqual(lane[0].Hull, b.Log.Skip(from).First(e => e.Kind == OpenEventKind.Fired && e.ShipId == lead.Id && e.TargetId == flag.Id).Amount, "what the forecast said it would take");
        }

        [Test]
        public void ATetheredShipTakesHalfAndTheBotSteersClear()
        {
            var (b, flag, lead, _) = Table();
            b.EndTurn();
            var lane = LaneOf(b);
            Assert.AreEqual(6, OpenBattle.LaneDamage(lane, flag));
            flag.Tethered = 1;
            Assert.AreEqual(3, OpenBattle.LaneDamage(lane, flag));
            flag.Tethered = 0;
            OpenBot.Steer(b, flag);
            Assert.IsFalse(OpenBattle.InLane(lane, flag), "the bot's helm takes it out of a live lane");
        }

        [Test]
        public void AnEliteLeadCarriesItsSignatureChargedAndScaled([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            var enc = c.Encounters.First(e => e.Tier == 2 && e.Boss == "");
            var r = RunRules.NewRun(4, c);
            r.Field = true;
            r.PendingEncounter = enc.Id;
            r.Phase = RunPhase.Battle;
            var b = FieldBattle.Build(r, c);
            var charged = b.Ships.Where(s => s.Side == OpenSide.Enemy).SelectMany(s => s.Weapons).Where(w => w.Charged).ToList();
            Assert.AreEqual(1, charged.Count, "the lead ship, and only it");
            bool choir = FieldBattle.FleetOf(c, enc, r.Faction) == "chorus";
            int percent = choir && c.Config.ChorusEnemyDamagePercent > 0 ? c.Config.ChorusEnemyDamagePercent : c.Config.FieldEnemyDamagePercent;
            Assert.AreEqual(System.Math.Max(1, 3 * percent / 100), charged[0].Damage, "scaled like every other enemy gun");

            // the rest of their guns lean harder by the run's elite tuning
            int[] Guns(OpenBattle x) => x.Ships.Where(s => s.Side == OpenSide.Enemy && !s.IsCraft).SelectMany(s => s.Weapons).Where(w => !w.Charged && w.Family == null).Select(w => w.Damage).ToArray();
            var tuned = Guns(b);
            int elite = c.Config.FieldEliteDamagePercent;
            c.Config.FieldEliteDamagePercent = 100;
            var plain = Guns(FieldBattle.Build(r, c));
            c.Config.FieldEliteDamagePercent = elite;
            Assert.AreEqual(plain.Length, tuned.Length);
            for (int i = 0; i < plain.Length; i++) Assert.AreEqual(System.Math.Max(1, plain[i] * elite / 100), tuned[i]);
        }
    }
}
