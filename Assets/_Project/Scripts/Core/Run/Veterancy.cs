using System;
using System.Collections.Generic;
using System.Linq;
using Silence.Core.Open;
using Silence.Core.Random;

namespace Silence.Core.Run
{
    /// <summary>A perk a veteran ship can take at rank II or III. What it does is code in <see cref="Veterancy.Apply"/>.</summary>
    public sealed class PerkDef
    {
        public string Id, Name, Text;
    }

    /// <summary>
    /// Veterancy on a field run: every won fight a ship comes through alive counts toward its rank. Rank I is where
    /// every ship starts; rank II and III come at <see cref="RunConfig.RankFights"/>. Each rank past I adds
    /// <see cref="RunConfig.RankHull"/> max hull (at once) and <see cref="RunConfig.RankDamage"/> to its weapons (in
    /// battle), and at rank II and III the player picks one perk for that ship out of three.
    /// </summary>
    public static class Veterancy
    {
        public const int MaxRank = 3;
        /// <summary>How many perks are offered at once.</summary>
        public const int Offered = 3;
        /// <summary>What Opening Salvo adds to the ship's first shot of each fight, and Fleet-Footed to its move (spans).</summary>
        public const int OpeningSalvo = 3, FleetFooted = 2;

        public static readonly List<PerkDef> All = new List<PerkDef>
        {
            new PerkDef { Id = "fleet_footed", Name = "Fleet-Footed", Text = $"+{FleetFooted} move." },
            new PerkDef { Id = "hardened_shields", Name = "Hardened Shields", Text = "+1 shield on every arc." },
            new PerkDef { Id = "opening_salvo", Name = "Opening Salvo", Text = $"Its first shot each fight deals +{OpeningSalvo}." },
            new PerkDef { Id = "ready_crew", Name = "Ready Crew", Text = "+1 action on the first turn of each fight." },
        };

        public static PerkDef Perk(string id) => All.Find(p => p.Id == id) ?? throw new ArgumentException($"unknown perk '{id}'");

        /// <summary>1 to 3, from the won fights it has come through.</summary>
        public static int Rank(RunConfig cfg, ShipState s) => 1 + cfg.RankFights.Count(n => s.Fights >= n);

        public static int Rank(RunContent c, ShipState s) => Rank(c.Config, s);

        /// <summary>"I", "II" or "III".</summary>
        public static string Numeral(int rank) => rank >= 3 ? "III" : rank == 2 ? "II" : "I";

        /// <summary>Won fights still to go to the next rank, or 0 at the top.</summary>
        public static int FightsToNext(RunConfig cfg, ShipState s)
        {
            foreach (int n in cfg.RankFights)
                if (s.Fights < n) return n - s.Fights;
            return 0;
        }

        /// <summary>What its rank adds to each of its weapons in battle.</summary>
        public static int DamageBonus(RunConfig cfg, ShipState s) => (Rank(cfg, s) - 1) * cfg.RankDamage;

        /// <summary>
        /// After a won fight: every living ship that fought counts it. One that reaches a new rank gains its max hull at
        /// once and is offered perks it has not taken. Returns one journal line per promotion.
        /// </summary>
        public static List<string> CountFight(RunState r, RunContent c, BattleResult b, Pcg32 rng)
        {
            var cfg = c.Config;
            var lines = new List<string>();
            for (int i = 0; i < r.Ships.Count; i++)
            {
                var s = r.Ships[i];
                if (!s.Alive || !b.Fought(i) || b.Lost(i)) continue;
                int was = Rank(cfg, s);
                s.Fights++;
                int now = Rank(cfg, s);
                if (now <= was) continue;
                s.MaxHull += cfg.RankHull * (now - was);
                s.Hull += cfg.RankHull * (now - was);
                var open = All.Where(p => !s.Perks.Contains(p.Id)).Select(p => p.Id).ToList();
                rng.Shuffle(open);
                s.PerkChoices = open.Take(Offered).ToList();
                lines.Add($"The {s.Name} is now Veteran {Numeral(now)}.");
            }
            return lines;
        }

        /// <summary>The first ship waiting to choose a perk, or -1.</summary>
        public static int Waiting(RunState r) => r.Ships.FindIndex(s => s.Alive && s.PerkChoices.Count > 0);

        /// <summary>Take one of the perks a ship is offered. Null on success, otherwise why not.</summary>
        public static string Choose(RunState r, int ship, int index)
        {
            if (ship < 0 || ship >= r.Ships.Count) return "no such ship";
            var s = r.Ships[ship];
            if (s.PerkChoices.Count == 0) return $"{s.Name} has no perk to choose";
            if (index < 0 || index >= s.PerkChoices.Count) return "no such perk";
            string id = s.PerkChoices[index];
            s.Perks.Add(id);
            s.PerkChoices.Clear();
            r.Journal.Add($"The {s.Name} took {Perk(id).Name}.");
            return null;
        }

        /// <summary>What a ship's rank and perks change on the field. Weapons it is granted later get the rank's damage in <see cref="FieldBattle"/>.</summary>
        public static void Apply(OpenShip ship, ShipState s)
        {
            ship.PerkIds.AddRange(s.Perks);
            foreach (string id in s.Perks)
                switch (id)
                {
                    case "fleet_footed": ship.MaxSpeed += FleetFooted; break;
                    case "hardened_shields": ship.MaxShields += 1; ship.ShieldsFromPerk += 1; ship.Shields = ship.MaxShields; break;
                    case "opening_salvo": ship.Overcharge += OpeningSalvo; ship.OpeningSalvo += OpeningSalvo; break;
                    case "ready_crew": ship.FirstTurnAP += 1; break;
                }
        }
    }
}
