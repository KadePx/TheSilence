using System;
using System.Collections.Generic;
using System.Linq;
using Silence.Core.Battle;
using Silence.Core.Hex;
using Silence.Core.Open;

namespace Silence.Core.Run
{
    /// <summary>
    /// The run's battles on the open field (Docs/GridlessPivotPlan.md, "Moving the whole game over", step 1): builds an
    /// <see cref="OpenBattle"/> from the run as it stands, and reads the finished fight back as a <see cref="BattleResult"/>.
    /// A rough first pass: today's modules and cards become abilities and orders, today's hex units become ships, and an
    /// encounter's rocks and debris become field terrain. Per-arc shields, crits, craft, hazards and nemesis break-off
    /// come later (step 2).
    /// </summary>
    public static class FieldBattle
    {
        /// <summary>One hex is about this many plane units on the field.</summary>
        public const int HexSpan = 1500;
        /// <summary>A hex of gun range on the field: three hexes of movement, so fleets fight at a distance and a gun reaches further than one move.</summary>
        public const int RangeSpan = 4500;

        /// <summary>Most turns a simulated fight runs before it is called (a stand-off, as in play).</summary>
        public const int SimulateTurns = 80;

        /// <summary>
        /// Fight the run's pending field battle with no screen: the bot plays your side, the enemy plays its own, to the
        /// end or <see cref="SimulateTurns"/>. Changes nothing in the run; hand the battle to <see cref="Result"/> and
        /// <see cref="RunRules.FinishBattle(RunState, RunContent, BattleResult)"/> to take its outcome.
        /// </summary>
        public static OpenBattle Simulate(RunState r, RunContent c)
        {
            var b = Build(r, c);
            b.Start();
            while (b.Outcome == OpenOutcome.Ongoing && b.Turn <= SimulateTurns) OpenBot.PlayTurn(b);
            return b;
        }

        /// <summary>The pending battle on the field, not yet started. Nothing in the run changes.</summary>
        public static OpenBattle Build(RunState r, RunContent c) => Build(r, c, null);

        /// <summary>
        /// The announced roster after field tuning, using the same private random streams as the fight.
        /// Only the declared units are briefed, never scripted boss parts or later arrivals. The returned
        /// ships belong to a disposable setup. No profile sightings, equipment migration or run RNG writes.
        /// </summary>
        public static List<(string Unit, OpenShip Ship)> PreviewEnemies(RunState r, RunContent c)
        {
            var roster = new List<(string Unit, OpenShip Ship)>();
            Build(r, c, roster);
            return roster;
        }

        static OpenBattle Build(RunState r, RunContent c, List<(string Unit, OpenShip Ship)> preview)
        {
            if (r.Phase != RunPhase.Battle) throw new InvalidOperationException("no battle is pending");
            var enc = RunRules.PendingEncounterDef(r, c);
            var cfg = c.Config;
            ulong seed = RunRules.BattleSeed(r);
            var b = new OpenBattle(seed) { Title = enc.Name, TurnLimit = enc.TurnLimit > 0 ? enc.TurnLimit : 25, Ordinals = r.Ordinals, CrewName = c.Faction.CrewName };
            string hazard = enc.Tier <= 2 ? r.PendingHazard ?? "" : "";
            if (Hazards.Name(hazard) != "") b.Title = $"{enc.Name} - {Hazards.Name(hazard)}";
            b.NoShieldRegen = hazard == "ion_storm";
            b.FirstTurnCommand = b.Perks.FirstTurnCommand = RunRules.RelicSum(r, c, x => x.FirstTurnCommand);
            // what the relics change in the fight itself
            var perks = b.Perks;
            foreach (string id in r.Relics)
            {
                var relic = c.Relic(id);
                if (relic.Perk != "") perks.Keys.Add(relic.Perk);
                b.Keepsakes.Add(relic.Keepsake());
            }
            perks.PlasmaStacks = RunRules.RelicSum(r, c, x => x.PlasmaStacks);
            perks.IonStacks = RunRules.RelicSum(r, c, x => x.IonStacks);
            perks.BurningBonus = RunRules.RelicSum(r, c, x => x.BurningBonus);
            perks.IonisedBonus = RunRules.RelicSum(r, c, x => x.IonisedBonus);
            perks.Focus = RunRules.RelicSum(r, c, x => x.Focus);
            perks.PointBlank = RunRules.RelicSum(r, c, x => x.PointBlank);
            perks.SteadyReach = RunRules.RelicSum(r, c, x => x.SteadyReach) * OpenMath.Span;
            perks.Evading = RunRules.RelicSum(r, c, x => x.Evading);
            perks.StatusWard = RunRules.RelicSum(r, c, x => x.StatusWard);
            perks.IonMarks = RunRules.RelicSum(r, c, x => x.IonMarks);
            perks.BurnSpread = RunRules.RelicSum(r, c, x => x.BurnSpread);
            perks.LanceNoLong = r.Relics.Any(id => c.Relic(id).LanceNoLong);
            // craft: what is in your hangar, and what each side launches
            b.Hangar = r.Darts;
            b.PlayerCraft = Ship(UnitLibrary.Get(c.Faction.CraftUnit), OpenSide.Player);
            b.EnemyCraft = Ship(UnitLibrary.Get(EnemyCraftFor(c, enc)), OpenSide.Enemy);
            // the run's tuning for the field; a Chorus fleet has its own where the run file gives one
            bool choir = FleetOf(c, enc, r.Faction) == "chorus";
            int damagePercent = choir && cfg.ChorusEnemyDamagePercent > 0 ? cfg.ChorusEnemyDamagePercent : cfg.FieldEnemyDamagePercent;
            int hullPercent = choir && cfg.ChorusEnemyHullPercent > 0 ? cfg.ChorusEnemyHullPercent : cfg.FieldEnemyHullPercent;
            foreach (var w in b.EnemyCraft.Weapons) w.Damage = Math.Max(1, w.Damage * damagePercent / 100);
            // officers fit for duty
            var fit = r.Flagship.Alive ? r.Officers.Where(o => !o.Wounded).Select(o => c.Officer(o.Id)).ToList() : new List<OfficerDef>();
            // an officer who drills the flight crews: your craft hit harder
            foreach (var w in b.PlayerCraft.Weapons) w.Damage += fit.Sum(o => o.CraftBonus);
            // nothing is drawn on the field: the Navigator's first-turn card is a first-turn command point
            b.FirstTurnCommand += fit.Sum(o => o.FirstTurnDraw);

            // ---- your fleet, on the left, heading in
            var mine = new List<OpenShip>();
            for (int i = 0; i < r.Ships.Count; i++)
            {
                var ship = r.Ships[i];
                if (!ship.Alive) continue;
                var spec = UnitLibrary.Get(ship.Unit);
                var s = Ship(spec, OpenSide.Player);
                if (Fleet.HullOf(c, ship).Art != "") s.Art = Fleet.HullOf(c, ship).Art;
                int hullSpeed = Fleet.HullOf(c, ship).Speed;
                if (hullSpeed > 0) s.MaxSpeed = hullSpeed;
                s.Name = ship.Name;
                s.Slot = i;
                s.MaxHull = ship.MaxHull;
                s.Hull = Math.Max(1, Math.Min(ship.Hull, ship.MaxHull));
                if (i == RunRules.FlagshipIndex)
                {
                    s.Flagship = true;
                    s.MaxAP = 3 + (perks.Has("hollow_crown") ? 1 : 0); // the Hollow Crown: an action more
                    s.HeatCap = cfg.FlagshipBaseHeatCap;
                    foreach (string id in r.Modules)
                    {
                        var m = c.Module(id);
                        s.HeatCap += m.HeatCap;
                        s.MaxSpeed += m.MaxSpeed * 2;
                        s.MaxShields += m.Shields;
                        s.Armor[(int)OpenArc.Fore] += m.ArmorFore;
                    }
                    s.HeatCap += s.HeatCapFromRelics = RunRules.RelicSum(r, c, x => x.HeatCap);
                    s.ShieldsFromRelics = RunRules.RelicSum(r, c, x => x.Shields);
                    s.MaxShields += s.ShieldsFromRelics + fit.Sum(o => o.ShieldBonus);
                    s.MaxSpeed = Math.Max(2, s.MaxSpeed);
                    s.Shields = s.MaxShields;
                    s.SynapseReach = cfg.SynapseReach * OpenMath.Span;
                }
                // Last Light's cost: every ship but the flagship fights with a quarter less hull
                if (i != RunRules.FlagshipIndex && perks.Has("last_light"))
                {
                    s.MaxHull = Math.Max(1, s.MaxHull * 75 / 100);
                    s.Hull = Math.Min(s.Hull, s.MaxHull);
                }
                // a veteran's perks, and the repair relics
                Veterancy.Apply(s, ship);
                s.Rank = Veterancy.Rank(c, ship);
                s.MendPerTurn = RunRules.RelicSum(r, c, x => x.MendPerTurn);
                s.LowHullArmor = RunRules.RelicSum(r, c, x => x.LowHullArmor);
                int k = mine.Count;
                // the flagship in the middle, the rest either side of it; closer together when the line is long
                int step = r.Ships.Count(x => x.Alive) > 3 ? 5000 : 7500;
                int y = k == 0 ? 0 : (k % 2 == 1 ? -1 : 1) * ((k + 1) / 2) * step;
                mine.Add(b.Add(s, k == 0 ? StartX : StartBackX, y, 0, 2));
            }

            // ---- the enemy, on the right, coming the other way
            var units = RunRules.Roster(r, c, enc);
            // rare variants: on a stream of their own, so the rest of the battle is the same with or without one
            var rare = new Silence.Core.Random.Pcg32(seed, 97);
            var nem = r.Nemesis;
            bool nemesisFight = enc.Id == RunRules.NemesisEncounterId;
            string commanderShip = nemesisFight ? c.Nemesis(nem.Id).Ship : null;
            // the race, for the clock on the battle screen
            b.RaceTurn = cfg.LongBattleTurns;
            b.RaceDelay = cfg.LongBattleDelay;
            b.WithdrawalDelay = cfg.WithdrawalDelay;
            b.IsGate = enc.Tier == 3;
            if (nemesisFight)
            {
                var nd = c.Nemesis(nem.Id);
                b.CommanderName = nd.Name;
                b.CommanderPortrait = nd.Portrait;
                b.BarkHurt = nd.BarkHurt;
                b.BarkDeath = nd.BarkDeath;
            }
            int deeper = Math.Max(0, r.Sector - 1);
            // a fight borrowed from the second sector by a later one is tougher for each sector past it
            int past = enc.Tier != 3 && enc.Sector == 2 ? Math.Max(0, r.Sector - 2) : 0;
            // what the hail said: an Edict or a taunt hits harder, a boarded relay leaves the escorts idle, fire gives command
            int hailDamage = !nemesisFight ? 0 : r.PendingHail == "edict" ? cfg.HailEdictDamage : r.PendingHail == "taunt" ? cfg.HailTauntDamage : 0;
            if (nemesisFight && r.PendingHail == "fire") b.FirstTurnCommand++;
            var foes = new List<(OpenShip s, EncounterUnit u)>();
            foreach (var u in units)
            {
                var spec = UnitLibrary.Get(u.Unit);
                bool commander = u.Unit == commanderShip;
                if (enc.Tier != 3 && !commander && spec.Kind == UnitKind.Capital) spec.Hull += spec.Hull * deeper * cfg.SectorHullPercent / 100 + spec.Hull * past * cfg.DeepHullPercent / 100;
                if (commander)
                {
                    spec.Hull += (nem.Rank - 1) * cfg.NemesisRankHull;
                    if (nem.Adaptation == "other") spec.Hull += 6;
                }
                var s = Ship(spec, OpenSide.Enemy);
                s.IsCommander = commander;
                // the run's tuning for the field, and the sector's harder hits outside gate fights
                s.MaxHull = s.Hull = Math.Max(1, s.Hull * hullPercent / 100);
                int bonus = (enc.Tier != 3 ? deeper * cfg.SectorDamage : 0) + past * cfg.DeepDamage + hailDamage;
                foreach (var w in s.Weapons) w.Damage = Math.Max(1, w.Damage * damagePercent / 100 + bonus);
                Secondary(s, cfg.FieldSecondaryGunPercent);
                if (!commander && !s.IsCraft && FleetLog.HasRare(s.Art) && rare.NextInt(100) < cfg.FieldRarePercent)
                    FleetLog.MakeRare(s, 3 * damagePercent / 100 + bonus);
                if (commander)
                {
                    // a commander below rank III breaks off when badly hurt, unless taunted; and comes back refitted against what hurt it most
                    if (nemesisFight && nem.Rank < 3 && r.PendingHail != "taunt") s.FleesAtHull = Math.Max(1, s.MaxHull * cfg.NemesisFleePercent / 100);
                    if (nem.Adaptation == "lance") s.LanceWard = 3;
                    if (nem.Adaptation == "craft") s.CraftWard = 1;
                    if (nem.Adaptation == "guns") { s.Armor[(int)OpenArc.Port] += 2; s.Armor[(int)OpenArc.Starboard] += 2; }
                    // and it hunts the ship that hurt it most when you last met, if that ship is here
                    var quarry = nemesisFight && RunRules.Quarry(r) != null ? mine.Find(x => x.Slot == nem.QuarrySlot) : null;
                    if (quarry != null) s.HuntsId = quarry.Id;
                }
                else if (nemesisFight && r.PendingHail == "board") s.StunnedThroughTurn = cfg.HailBoardTurns;
                foes.Add((s, u));
            }
            // where they come from: the encounter's setup
            b.Setup = SetupFor(r, enc, nemesisFight);
            b.SetupLine = Deploy(b, b.Setup, foes, enc.Boss != "" && Bosses.Known(enc.Boss), mine.Count > 0 ? mine[0].Pos : new Vec(StartX, 0), seed);

            // ---- a boss of its own joins its escorts; it takes the place of the lead ship's extras below
            if (enc.Boss != "" && Bosses.Known(enc.Boss))
            {
                // the fleets that get this far are strong: a boss past the second sector is built to match
                int late = Math.Max(0, r.Sector - 2);
                Bosses.Build(b, enc.Boss, hullPercent * (100 + late * cfg.DeepBossHullPercent) / 100, damagePercent * (100 + late * cfg.DeepBossDamagePercent) / 100);
                // reach the Silence first and it is still waking: its Eyes never open
                b.Boss.Waking = enc.Boss == "silence" && !RunRules.ConcordAhead(r);
                // the Silence wears your run: the ships you lost, or the rival's if it got here first
                if (enc.Boss == "silence") b.Boss.Fallen.AddRange(Fallen(r, c, b.Boss.DamagePercent));
            }

            // ---- an elite, a gate fight or a nemesis: the lead ship carries its fleet's signature weapon
            var signature = b.Boss != null ? null : Signature(FleetOf(c, enc, r.Faction), enc.Tier, nemesisFight);
            if (signature != null)
            {
                OpenShip lead = null;
                foreach (var s in b.Ships)
                    if (s.Side == OpenSide.Enemy && !s.IsCraft && (lead == null || s.IsCommander && !lead.IsCommander || s.IsCommander == lead.IsCommander && s.MaxHull > lead.MaxHull)) lead = s;
                if (lead != null)
                {
                    // scaled like every other enemy gun, and charged: it fires down a lane it declares a turn ahead
                    signature.Damage = Math.Max(1, signature.Damage * damagePercent / 100);
                    signature.Charged = true;
                    // these fights lean on their guns: the charge is dodged more often than not
                    if (cfg.FieldEliteDamagePercent != 100)
                        foreach (var s in b.Ships)
                            if (s.Side == OpenSide.Enemy && !s.IsCraft)
                                foreach (var w in s.Weapons) w.Damage = Math.Max(1, w.Damage * cfg.FieldEliteDamagePercent / 100);
                    lead.Weapons.Add(signature);
                    // and it spots for its fleet: the ship it means to fire on is Marked
                    lead.Spotter = nemesisFight || enc.Tier == 3 ? 2 : 1;
                }
                // its smallest consort is the picket: flak against your craft and salvoes
                OpenShip picket = null;
                foreach (var s in b.Ships)
                    if (s.Side == OpenSide.Enemy && !s.IsCraft && s != lead && (picket == null || s.MaxHull < picket.MaxHull)) picket = s;
                if (picket != null)
                {
                    picket.FlakReach = 4 * OpenMath.Span;
                    picket.FlakDamage = 1;
                }
                // a third ship, the biggest left, carries a gun of the newer families
                OpenShip third = null;
                foreach (var s in b.Ships)
                    if (s.Side == OpenSide.Enemy && !s.IsCraft && s != lead && s != picket && (third == null || s.MaxHull > third.MaxHull)) third = s;
                if (third != null) third.Weapons.Add(FamilyGun(FleetOf(c, enc, r.Faction), (r.Seed + r.NodesVisited) % 2 == 0));
                // its torpedoes are seekers; at a gate, or under a commander, the lead ship's burst and the picket lays mines
                bool hardest = nemesisFight || enc.Tier == 3;
                foreach (var s in b.Ships)
                {
                    if (s.Side != OpenSide.Enemy || s.IsCraft) continue;
                    foreach (var w in s.Weapons)
                    {
                        if (!w.Missile) continue;
                        if (hardest && s == lead)
                        {
                            w.Name = "Cluster torpedoes";
                            w.Blast = 3 * OpenMath.Span;
                            w.BlastDamage = 2;
                        }
                        else
                        {
                            w.Name = "Seeker torpedoes";
                            w.Seeker = true;
                        }
                    }
                }
                if (hardest && picket != null)
                {
                    picket.MineEvery = 3;
                    picket.MineWeapon = new OpenWeapon { Name = "Mine", Mine = true, Damage = 4, Trigger = 2 * OpenMath.Span, Blast = 3 * OpenMath.Span, Source = "other" };
                }
            }

            // Signature weapons, pickets and rare variants are now final. Stop before terrain and Fleet.Ensure.
            if (preview != null)
            {
                foreach (var foe in foes) preview.Add((foe.u.Unit, foe.s));
                return b;
            }

            // ---- the field: the encounter's rock and debris, scattered clear of every start
            int rocks = enc.Terrain.Count(t => t.asteroid) + enc.ScatterAsteroids + (hazard == "asteroid_field" ? 4 : 0);
            int wrecks = enc.Terrain.Count(t => !t.asteroid) + enc.ScatterDebris + (hazard == "asteroid_field" ? 2 : 0);
            OpenContent.Scatter(b, seed, Math.Min(8, wrecks + 1), Math.Min(20, rocks + 8));
            if (hazard == "nebula") Clouds(b, seed);
            if (perks.Has("quarry_key") && mine.Count > 0)
            {
                // Quarry Key: the two rocks nearest your flagship are cleared before the fight
                for (int k = 0; k < 2 && b.Rocks.Count > 0; k++)
                {
                    int nearest = 0;
                    for (int i = 1; i < b.Rocks.Count; i++)
                        if (OpenMath.Dist(b.Rocks[i].Pos, mine[0].Pos) < OpenMath.Dist(b.Rocks[nearest].Pos, mine[0].Pos)) nearest = i;
                    b.Rocks.RemoveAt(nearest);
                }
            }

            // ---- what each ship can do: the weapons and systems fitted to its hardpoints, its hull's manoeuvres, and
            // every hull can burn, brace and guard. Orders in the deck go to the fleet.
            Fleet.Ensure(r, c);
            // a standing set, so there are always orders; one the fleet has again is that order made better
            var orders = new List<OpenCard> { OpenContent.ConcentrateFire(), OpenContent.HoldTheLine(), OpenContent.Rally(), OpenContent.EmergencyBurn() };
            void Gain(OpenCard o)
            {
                var had = orders.Find(x => x.Name == o.Name);
                if (had == null) orders.Add(o);
                else Upgrade(had);
            }
            foreach (var s in mine)
            {
                var ship = r.Ships[s.Slot];
                foreach (var card in r.Deck.Where(d => d.Ship == s.Slot))
                {
                    var def = Card(card.Card);
                    var order = def == null || def.IsJunk ? null : Order(def);
                    if (order != null) Gain(order);
                }
                var hullDef = Fleet.HullOf(c, ship);
                // a role's trait: a Monitor turns slowly, an Interdictor drags at enemies near it
                if (hullDef.Role == "monitor") s.Agility = Math.Min(s.Agility, MonitorTurn);
                if (hullDef.Role == "interdictor") s.Interdict = InterdictReach;
                for (int slot = 0; slot < ship.Fit.Count; slot++)
                {
                    int id = ship.Fit[slot];
                    var item = id >= 0 ? Fleet.Item(r, id) : null;
                    var a = item != null ? Fleet.Ability(item) : null;
                    if (a == null) continue;
                    // a Monitor is built round its one big gun
                    if (hullDef.Role == "monitor" && slot < hullDef.Hardpoints.Count && hullDef.Hardpoints[slot] == Fleet.Large && a.Weapon != null && !a.Weapon.NoDamage)
                    {
                        a.Weapon.Damage += MonitorDamage;
                        a.Text = a.Kind == OpenKind.Fire ? GunText(a) : a.Text;
                    }
                    if (s.Flagship && a.Weapon != null) a.Weapon.Damage += fit.Sum(o => o.WeaponBonus);
                    if (a.Weapon != null) a.Weapon.Damage += Veterancy.DamageBonus(cfg, ship);
                    if (a.Kind == OpenKind.Repair) a.Amount += fit.Sum(o => o.RepairBonus);
                    b.Grant(s, a);
                }
                var given = new HashSet<string>();
                foreach (var a in Fleet.HullOf(c, ship).Maneuvers.Select(m => Ability(Card(m))).Where(a => a != null)
                    .Concat(new[] { OpenContent.Burn(), OpenContent.Brace(), OpenContent.Guard() }))
                    if (given.Add(a.Name)) b.Grant(s, a);
            }
            foreach (var o in r.Deck.Where(d => d.Ship < 0 || d.Ship >= r.Ships.Count).Select(d => Card(d.Card)).Where(d => d != null && !d.IsJunk))
            {
                var order = Order(o);
                if (order != null) Gain(order);
            }
            foreach (var o in orders) b.AddOrder(o);
            if (perks.Has("second_shadow") && mine.Count > 0)
            {
                // Second Shadow: an Echo of your flagship fights on your side, with its guns and half its hull. It is not
                // one of the run's ships (no slot), so nothing of it is carried home.
                var flag = mine[0];
                var shadow = new OpenShip
                {
                    Name = "Shadow of " + flag.Name, Art = flag.Art, Side = OpenSide.Player, Echo = true, Slot = -1, MaxAP = 2,
                    Hull = Math.Max(1, flag.MaxHull / 2), MaxHull = Math.Max(1, flag.MaxHull / 2), MaxSpeed = flag.MaxSpeed, Agility = flag.Agility,
                    Radius = flag.Radius, HeatCap = flag.HeatCap, Vent = flag.Vent,
                };
                var at = Place(b, shadow, flag.Pos.X - 3500, flag.Pos.Y + 4500);
                b.Add(shadow, Math.Min(at.X, flag.Pos.X), at.Y, 0, 2);
                foreach (var a in flag.Abilities)
                {
                    if (a.Kind != OpenKind.Fire || a.Weapon == null || a.CrewCost > 0) continue;
                    b.Grant(shadow, new OpenCard { Art = a.Art, Name = a.Name, Text = a.Text, Kind = OpenKind.Fire, Type = a.Type, Cost = a.Cost, Heat = a.Heat, Target = a.Target, Cooldown = a.Cooldown, Weapon = a.Weapon.Clone() });
                }
                foreach (var a in new[] { OpenContent.Burn(), OpenContent.Brace(), OpenContent.Guard() }) b.Grant(shadow, a);
            }
            return b;
        }

        /// <summary>Only a repeat, ordinary map win can go straight to its reward.
        /// Unknown encounters, story transitions and costly wins keep the full debrief.</summary>
        public static bool RoutineVictory(RunState r, EncounterDef enc, OpenBattle b)
        {
            if (r.Phase != RunPhase.Battle || r.BattlesWon < 1 || r.Current?.Kind != NodeKind.Battle ||
                enc == null || enc.Tier != 1 || string.IsNullOrEmpty(enc.Id) || enc.Id != r.Current.Encounter ||
                enc.Id != r.PendingEncounter || enc.Then != "" || enc.Boss != "" || enc.Trophy != "" ||
                enc.WinAhead != "" || enc.WinBehind != "" || b.IsGate || b.Outcome != OpenOutcome.Victory)
                return false;
            var flag = b.Ships.Find(s => s.Side == OpenSide.Player && s.Flagship);
            if (flag == null || !flag.Alive || b.Ships.Any(s => s.IsCommander || s.Escaped || s.Echo ||
                (!s.IsCraft && !s.Alive && (s.Side == OpenSide.Player || s.Rare)))) return false;
            if (r.Officers.Any(o => !o.Wounded) && b.Log.Any(e => e.Kind == OpenEventKind.Critical && e.ShipId == flag.Id))
                return false;
            return b.Ships.Any(s => s.Side == OpenSide.Enemy && !s.IsCraft && !s.Alive);
        }

        // Keep just one fact while the log is still available. A damage leader can be
        // unrelated to the final blow. Only an explicit destruction establishes strain.
        static LossEvidence LossFrom(OpenBattle b)
        {
            int last = OpenFightReport.Of(b).VictimId;
            var hits = new Dictionary<(int, OpenArc), int>();
            var evidence = new LossEvidence();
            foreach (var e in b.Log)
            {
                if (e.Kind == OpenEventKind.Destroyed && e.Loss == OpenLoss.Overheat)
                {
                    var lost = b.Get(e.ShipId);
                    if (lost != null && lost.Side == OpenSide.Player && !lost.IsCraft && lost.Hull <= 0 &&
                        (lost.Flagship || lost.Id == last) && !string.IsNullOrEmpty(lost.Name))
                        return new LossEvidence { ReactorShip = lost.Name };
                }
                if (e.Kind != OpenEventKind.Fired || e.Amount <= 0 || e.Type == OpenDamage.Lance ||
                    e.Armored != 0 || e.Absorbed != 0 || b.Get(e.ShipId)?.Side != OpenSide.Enemy) continue;
                var target = b.Get(e.TargetId);
                if (target == null || target.Side != OpenSide.Player || target.IsCraft || string.IsNullOrEmpty(target.Name)) continue;
                var side = (target.Id, e.Arc);
                hits.TryGetValue(side, out int count);
                hits[side] = ++count;
                if (count >= 2 && count > evidence.Hits)
                    evidence = new LossEvidence { ExposedShip = target.Name, ExposedSide = OpenNarration.SideName(e.Arc), Hits = count };
            }
            if (evidence.Hits > 0) return evidence;

            var d = OpenDebrief.Of(b);
            if (d.KillerHull <= 0 || string.IsNullOrWhiteSpace(d.KillerWeapon) || string.IsNullOrWhiteSpace(d.KillerShip))
                return default;
            return new LossEvidence
            {
                Attacker = d.KillerShip, Weapon = d.KillerWeapon, HullDamage = d.KillerHull,
                Missile = b.Log.Any(e => e.Kind == OpenEventKind.Fired && e.ShipId == d.KillerId &&
                    e.Text == d.KillerWeapon && e.Missile && e.Amount > 0)
            };
        }

        /// <summary>The finished field battle as the run reads it.</summary>
        public static BattleResult Result(OpenBattle b, RunState r)
        {
            if (b.Outcome == OpenOutcome.Ongoing) throw new InvalidOperationException("the battle is not over");
            var res = new BattleResult
            {
                Outcome = b.Outcome == OpenOutcome.Victory ? BattleOutcome.Victory : b.Outcome == OpenOutcome.Defeat ? BattleOutcome.Defeat : BattleOutcome.Withdrawal,
                Turns = b.Turn,
                Evidence = b.Outcome == OpenOutcome.Defeat ? LossFrom(b) : default,
                Ordinals = b.Ordinals >= 0 ? b.Ordinals : r.Ordinals,
                // craft a Hangar Extension added are the first lost and never go home
                Darts = b.Hangar >= 0 ? (b.HangarBonus > 0 ? Math.Min(r.Darts, b.Hangar + b.CraftOut(OpenSide.Player)) : b.Hangar + b.CraftOut(OpenSide.Player)) : -1,
                OrdinalsExpended = b.OrdinalsExpended,
                Salvage = b.Salvage,
                Hull = Enumerable.Repeat(-1, r.Ships.Count).ToArray(),
            };
            foreach (var s in b.Ships)
                if (s.Side == OpenSide.Player && s.Slot >= 0 && s.Slot < res.Hull.Length) res.Hull[s.Slot] = s.Hull <= 0 ? 0 : Math.Max(1, s.Hull - s.Ablative); // ablative plating stays in the yard
            // junk is never drawn on the field, so a field run collects none: res.Junk stays empty
            var flag = b.Ships.Find(s => s.Side == OpenSide.Player && s.Slot == RunRules.FlagshipIndex);
            res.RareKills = b.Ships.Count(s => s.Side == OpenSide.Enemy && s.Rare && s.Hull <= 0 && !s.Escaped);
            if (flag != null) res.FlagshipCrits = b.Log.Count(e => e.Kind == OpenEventKind.Critical && e.ShipId == flag.Id);
            foreach (var s in b.Ships)
                if (s.Echo && s.Side == OpenSide.Enemy && s.Hull <= 0 && s.Role.StartsWith(FallenRole)) res.LaidToRest.Add(s.Role.Substring(FallenRole.Length));
            var commander = b.Ships.Find(s => s.IsCommander);
            if (commander != null)
            {
                res.CommanderPresent = true;
                res.CommanderEscaped = commander.Escaped;
                res.CommanderKilled = !commander.Escaped && commander.Hull <= 0;
                res.CommanderHull = Math.Max(0, commander.Hull);
                foreach (var kv in b.CommanderDamage) res.CommanderDamage[kv.Key] = kv.Value;
                res.CommanderQuarry = b.CommanderQuarry();
            }
            return res;
        }

        // ------------------------------------------------------------ the Silence wears your run (R13)

        /// <summary>The role an Echo of a lost ship carries, before the lost ship's name.</summary>
        public const string FallenRole = "fallen:";
        /// <summary>How many of its first Echoes the Silence may take from the dead.</summary>
        public const int MaxFallen = 2;

        /// <summary>The escorts this run has lost, most recent first (the later slot first within one fight), at most <see cref="MaxFallen"/>.</summary>
        public static List<ShipState> LostShips(RunState r)
            => Enumerable.Range(0, r.Ships.Count).Where(i => i != RunRules.FlagshipIndex && !r.Ships[i].Alive)
                .OrderByDescending(i => r.Ships[i].LostOrder).ThenByDescending(i => i).Take(MaxFallen).Select(i => r.Ships[i]).ToList();

        /// <summary>
        /// What the Silence wears first (<see cref="OpenBoss.Fallen"/>): each ship the run lost, with the guns fitted to
        /// it when it went down; with fewer than two lost and the rival there first, the rival's ships from the faction's
        /// <see cref="FactionDef.RivalEchoes"/>, their guns at <paramref name="damagePercent"/>. Patterns only: nothing here
        /// is on the table, and nothing in the run changes.
        /// </summary>
        public static List<OpenShip> Fallen(RunState r, RunContent c, int damagePercent = 100)
        {
            var list = new List<OpenShip>();
            foreach (var ship in LostShips(r))
            {
                var s = Ship(UnitLibrary.Get(ship.Unit), OpenSide.Player);
                var hull = Fleet.HullOf(c, ship);
                if (hull.Art != "") s.Art = hull.Art;
                if (hull.Speed > 0) s.MaxSpeed = hull.Speed;
                s.Name = ship.Name;
                s.Role = FallenRole + ship.Name;
                s.MaxHull = s.Hull = Math.Max(1, ship.MaxHull);
                foreach (int id in ship.Fit)
                {
                    var item = id >= 0 ? Fleet.Item(r, id) : null;
                    var a = item != null ? Fleet.Ability(item) : null;
                    if (a != null && a.Kind == OpenKind.Fire && a.Weapon != null) s.Abilities.Add(a);
                }
                list.Add(s);
            }
            if (list.Count < MaxFallen && RunRules.ConcordAhead(r))
                foreach (string unit in c.Faction.RivalEchoes)
                {
                    if (list.Count >= MaxFallen) break;
                    var s = Ship(UnitLibrary.Get(unit), OpenSide.Enemy);
                    s.Name = c.Faction.RivalName;
                    s.Role = "rival";
                    foreach (var w in s.Weapons) w.Damage = Math.Max(1, w.Damage * damagePercent / 100);
                    list.Add(s);
                }
            return list;
        }

        /// <summary>The Silence's briefing line for what it wears ("It wears the Needle and the Brand. "); empty when it wears nothing of yours.</summary>
        public static string FallenIntro(RunState r, RunContent c)
        {
            var worn = Fallen(r, c);
            var names = worn.Where(s => s.Role != "rival").Select(s => "the " + s.Name).ToList();
            if (worn.Any(s => s.Role == "rival")) names.Add($"the {c.Faction.RivalName}'s dead");
            return names.Count == 0 ? "" : "It wears " + string.Join(" and ", names) + ". ";
        }

        /// <summary>An encounter's briefing with the run filled in: the Silence's {fallen}.</summary>
        public static string Intro(RunState r, RunContent c, EncounterDef enc)
            => enc.Intro.Contains("{fallen}") ? enc.Intro.Replace("{fallen}", enc.Boss == "silence" ? FallenIntro(r, c) : "") : enc.Intro;

        // ------------------------------------------------------------ ships

        /// <summary>A hex unit as a ship on the field: a round base by size, speeds in spans, weapons from its intents.</summary>
        public static OpenShip Ship(UnitSpec spec, OpenSide side)
        {
            bool craft = spec.Kind != UnitKind.Capital;
            int hull = Math.Max(1, spec.Hull);
            var s = new OpenShip
            {
                Name = spec.Name, Art = Art(spec), Side = side,
                Hull = hull, MaxHull = hull, Shields = spec.Shields, MaxShields = spec.Shields,
                HeatCap = Math.Max(3, spec.HeatCap), Vent = Math.Max(1, spec.Vent),
                MaxSpeed = craft ? Math.Max(4, spec.Move * 2) : Math.Max(2, spec.MaxSpeed * 2),
                Radius = craft ? 500 : hull >= 36 ? 1500 : hull >= 24 ? 1200 : hull >= 16 ? 1000 : 750,
                Agility = craft || hull < 16 ? 135 : spec.MaxSpeed <= 1 ? 45 : 90,
            };
            for (int i = 0; i < 4; i++) s.Armor[i] = spec.Armor[i];
            if (craft)
            {
                // a craft: no facing, flies its move toward its target and attacks from close in
                s.IsCraft = true;
                s.Art = ""; // drawn as a marker until craft have field art (pivot step 7)
                s.Move = Math.Max(2, spec.Move) * HexSpan;
                s.Weapons.Add(new OpenWeapon { Name = spec.Name, Fore = true, Sides = true, Aft = true, Range = OpenBattle.CraftReach, Damage = Math.Max(1, spec.AttackDamage), Source = "craft" });
                return s;
            }
            if (side == OpenSide.Enemy)
            {
                s.Weapons.AddRange(Weapons(spec));
                s.SynapseReach = spec.Synapse * OpenMath.Span;
                s.Broadsider = s.Weapons.Any(w => w.Sides) && !s.Weapons.Any(w => w.Fore && !w.Missile);
                // a carrier launches craft every turn round its cycle
                var launch = spec.Cycle.FirstOrDefault(x => x.Kind == IntentKind.LaunchCraft);
                if (launch != null)
                {
                    s.Launches = Math.Max(1, launch.Amount);
                    s.LaunchEvery = Math.Max(1, spec.Cycle.Length - 1);
                    s.LaunchWait = Array.IndexOf(spec.Cycle, launch);
                }
            }
            return s;
        }

        /// <summary>
        /// The weapon that sets a hard fight apart: only an elite's lead ship (tier 2), a gate's (tier 3) or a nemesis
        /// commander carries one, so ordinary enemies never set your ships on fire or ionise them. <paramref name="fleet"/>
        /// is the enemy fleet's own faction (<see cref="FleetOf"/>): the Ascendancy's lances carry ion, anyone else's guns
        /// throw plasma, the Chorus spits acid. A gate or a nemesis leaves one more stack than an elite (ion: 2 and 1;
        /// plasma: 3 and 2; acid: 2 and 1).
        /// Null for an ordinary fight.
        /// </summary>
        public static OpenWeapon Signature(string fleet, int tier, bool nemesis)
        {
            if (!nemesis && tier != 2 && tier != 3) return null;
            bool hard = nemesis || tier == 3;
            // the Chorus: acid that eats the plating it reaches, for the rest of the fight
            if (fleet == "chorus")
                return new OpenWeapon { Name = "Acid maw", Fore = true, Range = 3 * RangeSpan, Damage = 3, Type = OpenDamage.Acid, Stacks = hard ? 2 : 1, Source = "other" };
            int stacks = fleet == "ascendancy" ? (hard ? 2 : 1) : (hard ? 3 : 2);
            return fleet == "ascendancy"
                ? new OpenWeapon { Name = "Ion lance", Fore = true, Range = 4 * RangeSpan, Damage = 3, Type = OpenDamage.Ion, Stacks = stacks, Source = "other" }
                : new OpenWeapon { Name = "Plasma battery", Fore = true, Sides = true, Range = 3 * RangeSpan, Damage = 3, Type = OpenDamage.Plasma, Stacks = stacks, Source = "other" };
        }

        /// <summary>
        /// The newer gun one ship of a hard fleet carries: the Ascendancy a rail gun (through one ship into the next) or a
        /// heat projector (it pushes your heat up); the Chorus a synapse arc (it jumps between your ships) or an undertow
        /// tendril (it drags the ship it hits toward it); anyone else an arc projector or a graviton lance (it shoves
        /// the ship it hits). Which of the two comes from the run's seed and the node.
        /// </summary>
        /// <summary>Role traits: a Monitor's large weapon does this much more and it turns at most this far; an Interdictor's drag reaches this far.</summary>
        public const int MonitorDamage = 2, MonitorTurn = 45, InterdictReach = 6 * OpenMath.Span;

        public static OpenWeapon FamilyGun(string fleet, bool first)
        {
            if (fleet == "ascendancy")
                return first
                    ? new OpenWeapon { Name = "Rail gun", Family = "rail", Fore = true, Range = 4 * RangeSpan, Damage = 4, Pierce = 6 * OpenMath.Span, Source = "other" }
                    : new OpenWeapon { Name = "Heat projector", Family = "thermal", Fore = true, Sides = true, Range = 3 * RangeSpan, NoDamage = true, HeatDealt = 2, Source = "other" };
            if (fleet == "chorus")
                return first
                    ? new OpenWeapon { Name = "Synapse arc", Family = "arc", Fore = true, Sides = true, Range = 3 * RangeSpan, Damage = 3, Jumps = 2, JumpReach = 5 * OpenMath.Span, Source = "other" }
                    : new OpenWeapon { Name = "Undertow tendril", Family = "graviton", Fore = true, Sides = true, Range = 3 * RangeSpan, Damage = 2, Push = 3 * OpenMath.Span, PullOnly = true, Source = "other" };
            return first
                ? new OpenWeapon { Name = "Arc projector", Family = "arc", Fore = true, Sides = true, Range = 3 * RangeSpan, Damage = 3, Jumps = 2, JumpReach = 5 * OpenMath.Span, Source = "other" }
                : new OpenWeapon { Name = "Graviton lance", Family = "graviton", Fore = true, Range = 4 * RangeSpan, Damage = 2, Push = 3 * OpenMath.Span, Source = "other" };
        }

        /// <summary>
        /// Every gun that bears fires on the field, so a ship's guns but its hardest hitter deal a share of their
        /// cycle damage (<see cref="RunConfig.FieldSecondaryGunPercent"/>). Missiles are left as they are.
        /// </summary>
        public static void Secondary(OpenShip s, int percent)
        {
            if (percent == 100) return;
            OpenWeapon main = null;
            int guns = 0;
            foreach (var w in s.Weapons)
            {
                if (w.Missile || w.NoDamage) continue;
                guns++;
                if (main == null || w.Damage > main.Damage) main = w;
            }
            if (guns < 2) return;
            foreach (var w in s.Weapons)
                if (w != main && !w.Missile && !w.NoDamage) w.Damage = Math.Max(1, w.Damage * percent / 100);
        }

        /// <summary>
        /// An enemy's guns from its intent cycle (written as steps, one a turn); on the field every gun can
        /// fire each turn, so each gun hits for its share of the cycle.
        /// </summary>
        static IEnumerable<OpenWeapon> Weapons(UnitSpec spec)
        {
            if (spec.Kind != UnitKind.Capital)
            {
                yield return new OpenWeapon { Name = spec.Name + " guns", Fore = true, Sides = true, Range = 9000, Damage = Math.Max(1, spec.AttackDamage) };
                yield break;
            }
            int len = Math.Max(1, spec.Cycle.Length);
            bool any = false;
            foreach (var g in spec.Cycle.Where(x => x.Kind == IntentKind.Broadside).GroupBy(x => x.Label))
            {
                var step = g.First();
                any = true;
                yield return new OpenWeapon
                {
                    Name = step.Label, Fore = (step.Arcs & Arc.Fore) != 0, Sides = (step.Arcs & (Arc.Port | Arc.Starboard)) != 0,
                    Aft = (step.Arcs & Arc.Aft) != 0, Range = Math.Max(2, step.Range) * RangeSpan,
                    Damage = Math.Max(2, (g.Sum(x => x.Amount) + len - 1) / len),
                    Type = step.Label != null && step.Label.IndexOf("lance", StringComparison.OrdinalIgnoreCase) >= 0 ? OpenDamage.Lance : OpenDamage.Kinetic,
                };
            }
            // torpedoes fly as missiles; launched craft are craft (see Ship)
            if (spec.Cycle.Any(x => x.Kind == IntentKind.LaunchCraft)) any = true;
            var launch = spec.Cycle.FirstOrDefault(x => x.Kind == IntentKind.LaunchTorpedo);
            if (launch != null)
            {
                any = true;
                yield return new OpenWeapon { Name = "Torpedoes", Missile = true, Range = 34000, Speed = 8000, Damage = 5, Reload = len, Source = "other" };
            }
            if (!any) yield return new OpenWeapon { Name = "Point guns", Fore = true, Sides = true, Range = 9000, Damage = 3 };
        }

        /// <summary>The gate bosses' and rival commanders' ships, each drawn on its own: unit id to field art.</summary>
        public static readonly System.Collections.Generic.Dictionary<string, string> UniqueArt = new System.Collections.Generic.Dictionary<string, string>
        {
            { "con_commoncause", "con_commoncause" }, { "con_quietledger", "con_ledger" }, { "con_openhand", "con_openhand" }, { "con_mendersoath", "con_menders" },
            { "asc_handoftheprime", "asc_hand" }, { "asc_finaltally", "asc_tally" }, { "asc_cleanhand", "asc_cleanhand" }, { "asc_titheofnine", "asc_tithe" },
        };

        /// <summary>
        /// The faction of an encounter's fleet, by which of its ships are more: "ascendancy", "concord" or "chorus". With neither
        /// ahead, the one a run of <paramref name="player"/> fights: the Concord fights the Ascendancy, everyone else the Concord.
        /// </summary>
        public static string FleetOf(RunContent c, EncounterDef enc, string player)
        {
            Count(enc, out int asc, out int con, out int cho);
            if (cho > asc && cho > con) return "chorus";
            if (asc > con) return "ascendancy";
            if (con > asc) return "concord";
            return player == "concord" ? "ascendancy" : "concord";
        }

        static void Count(EncounterDef enc, out int asc, out int con, out int cho)
        {
            asc = con = cho = 0;
            foreach (var u in enc.Units)
            {
                string id = UnitLibrary.Get(u.Unit).Id ?? "";
                if (id.StartsWith("asc")) asc++; else if (id.StartsWith("con")) con++; else if (id.StartsWith("cho")) cho++;
            }
        }

        /// <summary>
        /// What an encounter's carriers launch: its own fleet's craft. A fleet of Chorus ships buds motes whoever meets
        /// it; the Chorus fights both the others, so for it a fleet of Concord ships launches gunships and an
        /// Ascendancy one darts, whatever the faction's default.
        /// </summary>
        public static string EnemyCraftFor(RunContent c, EncounterDef enc)
        {
            Count(enc, out int asc, out int con, out int cho);
            if (cho > asc && cho > con) return "cho_foe_mote";
            if (c.Faction.Id == "chorus" && con > asc) return "gunship";
            if (c.Faction.Id == "chorus" && asc > con) return "asc_dart";
            return c.Faction.EnemyCraftUnit;
        }

        /// <summary>The field art of a hull: its own where it has one, else its unit's.</summary>
        public static string HullArt(HullDef h) => h == null ? "" : h.Art != "" ? h.Art : Ship(UnitLibrary.Get(h.Unit), OpenSide.Player).Art;

        /// <summary>The field model of a unit named as the encounter files name it.</summary>
        public static string UnitArt(string unit) => Ship(UnitLibrary.Get(unit), OpenSide.Enemy).Art;

        /// <summary>The field model for a unit: its own iso set where one exists, else the nearest by faction and size.</summary>
        static string Art(UnitSpec spec)
        {
            string id = spec.Id ?? "";
            if (UniqueArt.TryGetValue(id, out var unique)) return unique;
            switch (id)
            {
                case "asc_cruiser": case "asc_blade": case "con_frigate": case "con_skiff": case "asc_bastion": return id;
                case "cho_cantor": case "cho_brood": case "cho_chorister": case "cho_dirge": case "cho_bile": return id;
            }
            bool concord = id.StartsWith("con");
            if (id.StartsWith("cho") && spec.Kind == UnitKind.Capital) return spec.Hull >= 24 ? "cho_cantor" : "cho_chorister";
            if (spec.Kind != UnitKind.Capital) return concord ? "con_skiff" : "asc_escort";
            if (concord) return spec.Hull >= 30 ? "con_longpromise" : spec.Hull >= 16 ? "con_frigate" : "con_skiff";
            return spec.Hull >= 36 ? "asc_battleship" : spec.Hull >= 20 ? "asc_cruiser" : "asc_escort";
        }

        /// <summary>A nebula: three or four clouds across the middle of the field, from the seed on a stream of their own.</summary>
        static void Clouds(OpenBattle b, ulong seed)
        {
            var rng = new Silence.Core.Random.Pcg32(seed, 83);
            int n = 3 + rng.NextInt(2);
            for (int i = 0; i < n; i++)
                b.Clouds.Add(new OpenCloud { Pos = new Vec(rng.Range(-12000, 12001), rng.Range(-b.HalfHeight + 4000, b.HalfHeight - 3999)), Radius = rng.Range(3500, 5501) });
        }

        /// <summary>Nudge a start point back until it clears every ship already placed.</summary>
        static Vec Place(OpenBattle b, OpenShip s, int x, int y)
        {
            int x0 = x;
            y = Math.Max(-b.HalfHeight + s.Radius + 1500, Math.Min(b.HalfHeight - s.Radius - 1500, y));
            for (int tries = 0; tries < 20; tries++)
            {
                var p = new Vec(Math.Min(b.HalfWidth - s.Radius - 1500, x), y);
                if (b.Ships.All(o => OpenMath.Dist(o.Pos, p) >= o.Radius + s.Radius + 1500)) return p;
                x += 2500;
                if (x > b.HalfWidth - s.Radius - 1500) { x = x0; y += y >= 0 ? -3000 : 3000; }
            }
            return new Vec(x, y);
        }

        // ------------------------------------------------------------ setups (R6)

        /// <summary>How an encounter's enemy can come on: in a line ahead, from both edges, on one flank, or crossing your bows in a column.</summary>
        public static readonly string[] Setups = { "line", "pincer", "flank", "crossing" };
        /// <summary>Your flagship starts here, the rest of the line a little behind it, all heading east.</summary>
        public const int StartX = -13000, StartBackX = -14500;
        /// <summary>In a line, the nearest of the enemy's columns starts this far ahead of your flagship.</summary>
        public const int LineGap = 25000;

        /// <summary>
        /// The setup this fight uses: the encounter's own, except that a boss or a nemesis always comes on in a line, and
        /// nothing ambushes you in the first sector (a flank there is a line).
        /// </summary>
        public static string SetupFor(RunState r, EncounterDef enc, bool nemesisFight)
        {
            string s = enc.Setup ?? "line";
            if (nemesisFight || enc.Boss != "" || Array.IndexOf(Setups, s) < 0) return "line";
            if (s == "flank" && r.Sector <= 1) return "line";
            return s;
        }

        /// <summary>
        /// Put the enemy on the field by its setup, in roster order, each through <see cref="Place"/> so no two start on
        /// top of each other (rocks are scattered after, clear of every start). Which edge a flank comes from and which
        /// way a column crosses come from the seed on a stream of their own. Returns the line that names the setup.
        /// </summary>
        static string Deploy(OpenBattle b, string setup, List<(OpenShip s, EncounterUnit u)> foes, bool boss, Vec flag, ulong seed)
        {
            var lay = new Silence.Core.Random.Pcg32(seed, 101);
            bool flip = lay.NextInt(2) == 1;
            int n = foes.Count;
            int minCol = n == 0 ? 0 : foes.Min(f => f.u.Col);
            // a pincer: the rows above the middle come from the north edge, those below from the south, the middle row evens them up
            var north = new List<int>();
            var south = new List<int>();
            if (setup == "pincer")
            {
                for (int i = 0; i < n; i++) if (foes[i].u.Row < 3) north.Add(i); else if (foes[i].u.Row > 3) south.Add(i);
                for (int i = 0; i < n; i++) if (foes[i].u.Row == 3) (north.Count <= south.Count ? north : south).Add(i);
                north.Sort();
                south.Sort();
            }
            int Spread(int j, int m, int from, int to) => m <= 1 ? (from + to) / 2 : from + j * (to - from) / (m - 1);
            for (int i = 0; i < n; i++)
            {
                var (s, u) = foes[i];
                int x, y, heading = 180;
                bool face = false;
                switch (setup)
                {
                    case "pincer":
                    {
                        bool top = north.Contains(i);
                        var group = top ? north : south;
                        x = Spread(group.IndexOf(i), group.Count, -2000, 6000);
                        y = (top ? -1 : 1) * (b.HalfHeight - 6000);
                        face = true;
                        break;
                    }
                    case "flank":
                        x = Spread(i, n, -14000, -4000);
                        y = (flip ? -1 : 1) * (b.HalfHeight - 5000);
                        face = true;
                        break;
                    case "crossing":
                    {
                        // a column across your bows, its head (the encounter's first ship) leading
                        int dir = flip ? -1 : 1;
                        x = 2000;
                        y = dir * ((n - 1) * 5000 / 2 - i * 5000);
                        heading = dir > 0 ? 90 : 270;
                        break;
                    }
                    default:
                        // a boss's escorts keep station behind it; anyone else's line comes on within reach of a move
                        x = boss ? 15000 + (u.Col - 5) * HexSpan : StartX + LineGap + (u.Col - minCol) * HexSpan;
                        y = (u.Row - 3) * 5000;
                        break;
                }
                var at = Place(b, s, x, y);
                if (face) heading = OpenMath.Bearing(at, flag);
                b.Add(s, at.X, at.Y, heading, Math.Max(1, Math.Min(s.MaxSpeed, u.Speed * 2)));
            }
            switch (setup)
            {
                case "pincer": return "PINCER: THEY COME IN FROM BOTH EDGES";
                case "flank": return $"AMBUSH: THEY COME FROM THE {(flip ? "NORTH" : "SOUTH")} FLANK";
                case "crossing": return "CROSSING: THEIR COLUMN CUTS ACROSS YOUR BOWS";
                default: return "";
            }
        }

        // ------------------------------------------------------------ cards

        internal static CardDef Card(string id)
        {
            try { return PaperCards.Get(id); }
            catch (ArgumentException) { return null; }
        }

        /// <summary>A card as it plays on the field: the ship's ability or fleet order it becomes; null when it has no field version yet.</summary>
        public static OpenCard Version(CardDef d) => d == null ? null : Ability(d) ?? Order(d);

        /// <summary>A card in a run's deck as it plays on the field, with the upgrades the run has given it (or without, to see what it started as).</summary>
        public static OpenCard Version(RunState r, DeckCard card, bool upgraded = true)
        {
            var v = Version(Card(card.Card));
            if (v != null && upgraded) Upgrade(v, r, card);
            return v;
        }

        /// <summary>Apply the run's upgrades to a ship's weapon, and say what it does now.</summary>
        static void Upgrade(OpenCard a, RunState r, DeckCard card)
            => Upgrade(a, r.Upgrades.Where(u => u.Ship == card.Ship && u.Card == card.Card).Select(u => u.Kind));

        /// <summary>Apply upgrades of these kinds to an ability (those that fit it), and say what it does now.</summary>
        public static void Upgrade(OpenCard a, IEnumerable<string> kinds)
        {
            bool any = false;
            foreach (string kind in kinds)
            {
                if (!RunRules.UpgradeFits(a, kind)) continue;
                any = true;
                switch (kind)
                {
                    case "damage": a.Weapon.Damage += 1; break;
                    case "range": a.Weapon.Range += 2 * OpenMath.Span; break;
                    case "cool": a.Heat = Math.Max(0, a.Heat - 1); break;
                    case "stacks": a.Weapon.Stacks += 1; break;
                    case "amount": a.Amount += 1; break;
                    case "reach": a.Reach += 2 * OpenMath.Span; break;
                    case "quick": a.Cooldown = Math.Max(1, a.Cooldown - 1); break;
                }
            }
            if (any) a.Text = a.Kind == OpenKind.Fire && a.Weapon != null ? GunText(a) : PlainText(a);
        }

        /// <summary>What a mine layer does, written from its numbers.</summary>
        public static string MineText(OpenCard a)
        {
            var w = a.Weapon;
            string text = (w.MineRow > 1 ? $"Lay {w.MineRow} mines in a row astern. Each goes off when" : "Lay a mine astern. It goes off when") + $" an enemy ship moves within {Spans(w.Trigger)} spans: {w.Damage} dmg to every ship within {Spans(w.Blast)} spans, yours too.";
            if (a.Heat > 0) text += $" +{a.Heat} Heat.";
            if (a.Cooldown > 0) text += a.Cooldown == 1 ? " Rests a turn." : $" Rests {a.Cooldown} turns.";
            return text;
        }

        /// <summary>What an ability that is not a weapon does, written from its numbers (so an upgraded one says what it does now).</summary>
        public static string PlainText(OpenCard a)
        {
            string heat = a.Heat > 0 ? $" +{a.Heat} Heat." : "";
            string rest = a.Cooldown <= 0 ? "" : a.Cooldown == 1 ? " Rests a turn." : $" Rests {a.Cooldown} turns.";
            switch (a.Kind)
            {
                case OpenKind.Shields: return $"+{a.Amount} shields on every side until your next turn.{heat}{rest}";
                case OpenKind.Vent: return $"Remove {a.Amount} Heat and put out any fire on this ship.{rest}";
                case OpenKind.Brace: return $"+{a.Amount} armor on every side until your next turn.{heat}{rest}";
                case OpenKind.Repair: return $"Mend {a.Amount} hull on this ship and every ship of yours within {a.Reach / 1000} spans, and put out their fires and close their breaches.{heat}{rest}";
                case OpenKind.Flak: return $"Flak: {a.Amount} dmg to every enemy craft within {a.Reach / 1000} spans, and every enemy salvo and mine there is destroyed.{heat}{rest}";
                case OpenKind.Burn: return $"Move {a.Amount} spans further this turn.{(a.Cost == 0 ? " Free, once a turn." : "")}{heat}";
                case OpenKind.Mine: return MineText(a);
                case OpenKind.Hush: return $"Every enemy ship within {a.Reach / 1000} spans is Hushed: it holds still through its next turn.{heat}{rest}";
                default: return a.Text;
            }
        }

        /// <summary>What a weapon does, written from its numbers (so an upgraded gun says what it does now).</summary>
        public static string GunText(OpenCard a)
        {
            var w = a.Weapon;
            string text = w.NoDamage ? "No damage" : w.Type == OpenDamage.Ion ? $"No hull damage. Strips up to {w.Damage * 2} shields from the side it hits" : $"{w.Damage} dmg";
            text += w.Missile ? $", any arc, range {w.Range / 1000}." : $", {w.ArcText}, range {Spans(w.Range)}.";
            if (w.Type == OpenDamage.Ion && w.Stacks > 0) text += $" If it strips any, the target is Ionised {w.Stacks}.";
            if (w.Type == OpenDamage.Plasma && w.Stacks > 0) text += $" If any damage gets past its shields, the target is Burning {w.Stacks}.";
            if (w.Type == OpenDamage.Lance) text += " Ignores armor.";
            if (w.Type == OpenDamage.Acid && w.Stacks > 0) text += $" If any damage gets past its shields, the target is Corroded {w.Stacks}.";
            text += Arsenal.FamilyText(w);
            if (w.Blast > 0 && w.BlastDamage > 0 && w.BlastPull == 0) text += $" Bursts: {w.BlastDamage} dmg to every other ship within {Spans(w.Blast)} spans of the target, yours too.";
            if (w.Missile) text += w.Seeker
                ? $" Seeker: flies {w.Speed / 1000} spans a turn, steers round wrecks, and takes the nearest enemy if its target is gone."
                : $" Flies {w.Speed / 1000} spans a turn; wrecks stop it.";
            if (a.CrewCost > 0) text += $" Costs {a.CrewCost} crew.";
            if (a.Heat > 0) text += $" +{a.Heat} Heat.";
            if (a.Cooldown > 0) text += a.Cooldown == 1 ? " Rests a turn." : $" Rests {a.Cooldown} turns.";
            if (a.ExpendCost > 0) text += $" Expend {a.ExpendCost} Ordinals: +{a.ExpendBonus}{(a.ExpendIgnoresShields ? " and ignore shields" : "")}.";
            return text;
        }

        /// <summary>Whether a card does anything on the field (so a field run may offer it).</summary>
        public static bool Works(string cardId) => Version(Card(cardId)) != null;

        /// <summary>
        /// A second copy of an order the fleet has: it rests a turn less, and once it rests no more, costs a command less.
        /// False when there is nothing left to make better.
        /// </summary>
        public static bool Upgrade(OpenCard o)
        {
            string rest = OpenContent.Rests(o.Cooldown);
            if (o.Cooldown > 0) o.Cooldown--;
            else if (o.Cost > 0) o.Cost--;
            else return false;
            if (rest != "" && o.Text.EndsWith(rest)) o.Text = o.Text.Substring(0, o.Text.Length - rest.Length);
            o.Text += OpenContent.Rests(o.Cooldown);
            return true;
        }

        /// <summary>The orders every fleet has, before any it wins.</summary>
        static readonly string[] Standing = { "Concentrate Fire", "Hold the Line", "Rally", "Emergency Burn" };

        /// <summary>
        /// A card's fleet order as the fleet would have it with this card taken too: new, or made better by a copy it
        /// already has. Null when the card is not an order. <paramref name="isNew"/> says which.
        /// </summary>
        public static OpenCard OrderIfTaken(RunState r, CardDef d, out bool isNew)
        {
            isNew = false;
            var o = d == null ? null : Order(d);
            if (o == null) return null;
            int had = OrderCopies(r, o);
            isNew = had == 0;
            for (int i = 0; i < had; i++) Upgrade(o);
            return o;
        }

        /// <summary>A card's fleet order as the fleet has it now; null when the card is not an order or the fleet has none.</summary>
        public static OpenCard OrderAsHeld(RunState r, CardDef d)
        {
            var o = d == null ? null : Order(d);
            if (o == null) return null;
            int had = OrderCopies(r, o);
            if (had == 0) return null;
            for (int i = 1; i < had; i++) Upgrade(o);
            return o;
        }

        /// <summary>How many copies of an order the fleet has: a standing order counts as one.</summary>
        static int OrderCopies(RunState r, OpenCard o) => (Standing.Contains(o.Name) ? 1 : 0)
            + r.Deck.Select(x => Card(x.Card)).Count(x => x != null && !x.IsJunk && Order(x)?.Name == o.Name);

        /// <summary>A card that works for the whole fleet becomes a fleet order; null when it is a ship's ability.</summary>
        public static OpenCard Order(CardDef d)
        {
            switch (d.Id)
            {
                case "overcharge_lances": return OpenContent.Overcharge();
                case "precision_edict": case "spotter_data": return OpenContent.ConcentrateFire();
                case "hold_the_line": return OpenContent.HoldTheLine();
                case "council_vote": case "decimation_order": return OpenContent.Rally();
                case "dart_sortie": return new OpenCard
                {
                    Art = d.Id, Name = d.Name, Kind = OpenKind.Sortie, Type = CardType.Order, Cost = Math.Max(0, d.Cost), Cooldown = 1,
                    Text = "Your craft fly half again as far this turn and attack twice." + OpenContent.Rests(1),
                };
            }
            return null;
        }

        /// <summary>A card a ship provides, as that ship's ability; null when there is no field version of it yet.</summary>
        public static OpenCard Ability(CardDef d)
        {
            switch (d.Id)
            {
                case "burn": return OpenContent.Burn();
                case "hard_about": return OpenContent.HardAbout();
                case "come_about": return OpenContent.ComeAbout();
                case "brace": return OpenContent.Brace();
                case "ring_shield": return OpenContent.RingShield();
                case "patch_crews": return OpenContent.PatchCrews();
                case "ripple_salvo": return OpenContent.MissileSalvo();
                case "mass_driver": return OpenContent.MassDriver();
                case "deck_guns": return OpenContent.DeckGuns();
                case "outrider_guns": return OpenContent.OutriderGuns();
                case "vent_plasma": return OpenContent.VentPlasma();
                case "flak_lattice": return OpenContent.Flak();
                case "plasma_projector": return OpenContent.PlasmaProjector();
                case "ion_cannon": return OpenContent.IonCannon();
                case "ion_lance": return OpenContent.IonLance();
                case "plasma_battery": return OpenContent.PlasmaBattery();
                case "storm_coil": return OpenContent.StormCoil();
                case "fire_salvo": return OpenContent.FireSalvo();
                case "seeker_salvo": return OpenContent.SeekerSalvo();
                case "cluster_torpedo": return OpenContent.ClusterTorpedo();
                case "lay_mines": return OpenContent.LayMines();
                case "acid_spit": return OpenContent.AcidSpit();
                case "acid_maw": return OpenContent.AcidMaw();
                case "bile_lance": return OpenContent.BileLance();
                case "song_pulse": return OpenContent.SongPulse();
                case "harpoon_tendril": return OpenContent.HarpoonTendril();
                case "spore_pod": return OpenContent.SporePod();
            }
            var arsenal = Arsenal.Ability(d.Id);
            if (arsenal != null) return arsenal;
            foreach (var e in d.Effects)
            {
                switch (e)
                {
                    case AttackEffect a:
                    {
                        var gun = Gun(d, a.Damage, a.Arcs, a.Range, a.Heat, d.Id.Contains("torpedo"));
                        gun.Weapon.Source = a.IsLance || a.Heavy ? "lance" : "guns";
                        if (a.IsLance)
                        {
                            // a beam: armor does nothing to it
                            gun.Weapon.Type = OpenDamage.Lance;
                            gun.Text += " Ignores armor.";
                        }
                        if (d.ExpendCost > 0 && (a.ExpendBonus > 0 || a.ExpendIgnoresShields))
                        {
                            gun.ExpendCost = d.ExpendCost;
                            gun.ExpendBonus = a.ExpendBonus;
                            gun.ExpendIgnoresShields = a.ExpendIgnoresShields;
                            gun.Text += $" Expend {d.ExpendCost} Ordinals: +{a.ExpendBonus}{(a.ExpendIgnoresShields ? " and ignore shields" : "")}.";
                        }
                        return gun;
                    }
                    case LaunchDartsEffect l: return new OpenCard
                    {
                        Art = d.Id, Name = d.Name, Kind = OpenKind.Launch, Type = d.Type, Cost = Math.Max(1, Math.Min(2, d.Cost)), Amount = l.Count,
                        Text = $"Launch {l.Count} craft beside this ship ({OpenBattle.MaxCraftOut} out at most). When the turn ends they attack the marked enemy, or the nearest.",
                    };
                    case SalvoEffect s: return Gun(d, s.Damage * Math.Max(1, s.Hits), Arc.Fore | Arc.Port | Arc.Starboard, s.Range, s.Heat, true);
                    case BurstEffect s: return Gun(d, s.Damage, Arc.Fore | Arc.Port | Arc.Starboard, s.Range, s.Heat, false);
                    case ShieldAllArcsEffect s: return Simple(d, OpenKind.Shields, Math.Min(4, s.Amount), $"+{Math.Min(4, s.Amount)} shields on every side until your next turn. Rests a turn.", 1);
                    case RemoveHeatEffect h: return Simple(d, OpenKind.Vent, h.Amount, $"Remove {h.Amount} Heat and put out any fire on this ship.", 0);
                    case RepairEffect h: return Simple(d, OpenKind.Repair, h.Amount, $"Mend {h.Amount} hull on this ship and every ship of yours within 3 spans, put out their fires and close their breaches. Rests 2 turns.", 2, 3000);
                    case RepairFleetEffect h: return Simple(d, OpenKind.Repair, h.Amount, $"Mend {h.Amount} hull on this ship and every ship of yours within 8 spans, put out their fires and close their breaches. Rests 2 turns.", 2, 8000);
                }
            }
            return null;
        }

        static OpenCard Gun(CardDef d, int damage, Arc arcs, int range, int heat, bool missile)
        {
            var w = new OpenWeapon
            {
                Name = d.Name, Missile = missile, Fore = (arcs & Arc.Fore) != 0, Sides = (arcs & (Arc.Port | Arc.Starboard)) != 0,
                Aft = (arcs & Arc.Aft) != 0, Damage = damage, Range = missile ? 34000 : Math.Max(2, range) * RangeSpan, Speed = 10000, Source = missile ? "other" : "guns",
            };
            string text = missile
                ? $"{damage} dmg, any arc, range {w.Range / 1000}. Flies {w.Speed / 1000} spans a turn; wrecks stop it. +{heat} Heat. Rests a turn."
                : $"{damage} dmg, {w.ArcText}, range {Spans(w.Range)}, +{heat} Heat.";
            return new OpenCard
            {
                Art = d.Id, Name = d.Name, Kind = OpenKind.Fire, Type = CardType.Weapon, Cost = Math.Max(1, Math.Min(2, d.Cost)), Heat = heat,
                Target = OpenTarget.Enemy, Weapon = w, Cooldown = missile ? 1 : 0, Text = text,
            };
        }

        /// <summary>A distance in spans, with a half where there is one ("7.5").</summary>
        static string Spans(int d) => d % 1000 == 0 ? (d / 1000).ToString() : $"{d / 1000}.{d % 1000 / 100}";

        static OpenCard Simple(CardDef d, OpenKind kind, int amount, string text, int cooldown, int reach = 0) => new OpenCard
        {
            Art = d.Id, Name = d.Name, Kind = kind, Type = d.Type, Cost = Math.Max(1, Math.Min(2, d.Cost)), Amount = amount,
            Cooldown = cooldown, Reach = reach, Text = text,
        };
    }
}
