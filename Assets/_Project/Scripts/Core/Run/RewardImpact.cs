using System.Collections.Generic;
using System.Linq;
using Silence.Core.Battle;
using Silence.Core.Open;

namespace Silence.Core.Run
{
    /// <summary>One number an offer changes: dmg 9 to 11, range 16 to 18.</summary>
    public sealed class StatChange
    {
        /// <summary>What the number is, for its colour: "damage", "strip", "range", "heat", "vent", "shields", "armor",
        /// "repair", "flak", "burn", "reach", "burning", "ionised", "corroded", "blast", "rest", "command", "maxhull".</summary>
        public string Stat = "";
        /// <summary>How it is written before the numbers ("dmg", "range", "Heat").</summary>
        public string Label = "";
        public int Before, After;
        /// <summary>The numbers are in thousandths (1000 for spans); 1 for plain counts.</summary>
        public int Scale = 1;

        /// <summary>A number as the player reads it: whole spans, or one decimal when it is not whole.</summary>
        public string Number(int v) => Scale <= 1 || v % Scale == 0 ? (v / System.Math.Max(1, Scale)).ToString() : $"{v / Scale}.{v % Scale * 10 / Scale}";

        /// <summary>"dmg 9 to 11".</summary>
        public override string ToString() => $"{Label} {Number(Before)} to {Number(After)}";
    }

    /// <summary>What an offer does to one ability: its name, the name it takes (a refit swaps one for another), and the numbers that change.</summary>
    public sealed class ImpactLine
    {
        /// <summary>The ability as it is now; empty when nothing goes.</summary>
        public string From = "";
        /// <summary>The ability it becomes; the same as <see cref="From"/> for an upgrade, empty when nothing comes in its place.</summary>
        public string To = "";
        public List<StatChange> Changes = new List<StatChange>();
        /// <summary>What the ability does after the offer is taken, in words; empty when nothing comes.</summary>
        public string Text = "";
    }

    /// <summary>An offer on the salvage screen or at a shipyard, said in numbers: the ship that gains it and what changes on it.</summary>
    public sealed class PickImpact
    {
        /// <summary>A ship index only for a real recipient. Loose equipment has no portrait.</summary>
        public int Ship = -1, Socket = -1;
        public bool Equipment;
        public bool Stored => Equipment && Ship < 0;
        public OpenCard After;
        public string ShipName = "";
        public List<ImpactLine> Lines = new List<ImpactLine>();
    }

    /// <summary>
    /// Before and after for an offer (<see cref="RunRules.Describe"/> says it in words): an upgrade compares the
    /// ability now with the ability upgraded, a refit the weapons it takes off with the ones it fits, an order the
    /// fleet's copy now with the copy it would have.
    /// </summary>
    public static class RewardImpact
    {
        public static PickImpact Recipient(RunState r, RunContent c, RewardPick p)
        {
            var result = new PickImpact();
            if (p.Kind == "card" && Fleet.IsItem(p.Id))
            {
                result.Equipment = true;
                (result.Ship, result.Socket) = Fleet.FindAutoFit(r, c, p.Id, p.Ship);
            }
            else if (p.Kind == "upgrade" && p.Item >= 0)
            {
                result.Equipment = true;
                (result.Ship, result.Socket) = Fleet.Where(r, p.Item);
            }
            else if (p.Kind == "module") result.Ship = RunRules.FlagshipIndex;
            else if (p.Kind == "upgrade" || p.Kind == "card" && FieldBattle.Order(FieldBattle.Card(p.Id)) == null)
                result.Ship = p.Ship;
            if (result.Ship >= 0 && result.Ship < r.Ships.Count) result.ShipName = r.Ships[result.Ship].Name;
            else result.Ship = -1;
            return result;
        }

        public static PickImpact Of(RunState r, RunContent c, RewardPick p)
        {
            var impact = Recipient(r, c, p);
            switch (p.Kind)
            {
                case "upgrade":
                {
                    var held = p.Item >= 0 ? Fleet.Item(r, p.Item) : null;
                    OpenCard before, after;
                    if (held != null)
                    {
                        before = Fleet.Ability(held);
                        after = Fleet.Ability(held, false);
                        FieldBattle.Upgrade(after, held.Upgrades.Concat(new[] { p.Upgrade }));
                    }
                    else
                    {
                        var dc = new DeckCard(p.Id, p.Ship);
                        before = FieldBattle.Version(r, dc);
                        after = FieldBattle.Version(r, dc, false);
                        if (after != null)
                            FieldBattle.Upgrade(after, r.Upgrades.Where(u => u.Ship == p.Ship && u.Card == p.Id).Select(u => u.Kind).Concat(new[] { p.Upgrade }));
                    }
                    impact.After = after;
                    if (before != null && after != null) impact.Lines.Add(Line(before, after));
                    break;
                }
                case "module":
                {
                    var m = c.Module(p.Id);
                    int slot = c.Config.Slots.IndexOf(m.Slot);
                    if (slot < 0 || slot >= r.Modules.Count) break;
                    var old = c.Module(r.Modules[slot]);
                    // what both modules carry stays fitted, upgrades and all: only what leaves and what comes are compared
                    var gone = old.Cards.Distinct().Except(m.Cards).Select(id => Held(r, id)).Where(a => a != null).ToList();
                    var come = m.Cards.Distinct().Except(old.Cards).Select(id => FieldBattle.Version(FieldBattle.Card(id))).Where(a => a != null).ToList();
                    // a gun is compared with a gun, a system with a system, in the order the modules list them
                    foreach (bool gun in new[] { true, false })
                    {
                        var g = gone.Where(a => IsGun(a) == gun).ToList();
                        var n = come.Where(a => IsGun(a) == gun).ToList();
                        for (int i = 0; i < System.Math.Max(g.Count, n.Count); i++)
                            impact.Lines.Add(Line(i < g.Count ? g[i] : null, i < n.Count ? n[i] : null));
                    }
                    if (m.Hull != old.Hull)
                    {
                        var flag = r.Flagship;
                        int after = flag.MaxHull + m.Hull - old.Hull;
                        impact.Lines.Add(new ImpactLine
                        {
                            From = flag.Name, To = flag.Name,
                            Changes = { new StatChange { Stat = "maxhull", Label = "max hull", Before = flag.MaxHull, After = after } },
                        });
                    }
                    break;
                }
                case "card":
                {
                    var def = FieldBattle.Card(p.Id);
                    var order = FieldBattle.OrderIfTaken(r, def, out _);
                    impact.After = order ?? FieldBattle.Version(def);
                    if (order != null)
                    {
                        var now = FieldBattle.OrderAsHeld(r, def);
                        if (now != null) impact.Lines.Add(Line(now, order, true));
                    }
                    break;
                }
            }
            return impact;
        }

        /// <summary>The numbers that differ between two abilities (either may be null: nothing there).</summary>
        public static List<StatChange> Compare(OpenCard before, OpenCard after, bool order = false)
        {
            var b = Stats(before, order);
            var a = Stats(after, order);
            var keys = a.Select(s => s.Stat).Concat(b.Select(s => s.Stat)).Distinct();
            var list = new List<StatChange>();
            foreach (string k in keys)
            {
                var x = b.Find(s => s.Stat == k);
                var y = a.Find(s => s.Stat == k);
                int bv = x?.After ?? 0, av = y?.After ?? 0;
                if (bv == av) continue;
                var t = y ?? x;
                list.Add(new StatChange { Stat = k, Label = t.Label, Scale = t.Scale, Before = bv, After = av });
            }
            return list;
        }

        /// <summary>
        /// The numbers that say what an ability does, each as a change from nothing (<see cref="StatChange.After"/> is
        /// the value). Weapons: damage (an ion gun: shields it takes off), range, what it leaves behind, its burst.
        /// Systems: what they give and how far. All: Heat and rest; orders: their command.
        /// </summary>
        public static List<StatChange> Stats(OpenCard a, bool order = false)
        {
            var list = new List<StatChange>();
            if (a == null) return list;
            void Add(string stat, string label, int value, int scale = 1) => list.Add(new StatChange { Stat = stat, Label = label, After = value, Scale = scale });
            var w = a.Weapon;
            if (w != null && (a.Kind == OpenKind.Fire || a.Kind == OpenKind.Mine))
            {
                if (w.Type == OpenDamage.Ion) Add("strip", "shields off", w.Damage * 2);
                else Add("damage", "dmg", w.Damage);
                if (a.Kind == OpenKind.Fire) Add("range", "range", w.Range, 1000);
                if (w.Type == OpenDamage.Plasma) Add("burning", "Burning", w.Stacks);
                if (w.Type == OpenDamage.Ion) Add("ionised", "Ionised", w.Stacks);
                if (w.Type == OpenDamage.Acid) Add("corroded", "Corroded", w.Stacks);
                if (w.Blast > 0) Add("blast", "burst dmg", w.BlastDamage);
            }
            else
            {
                switch (a.Kind)
                {
                    case OpenKind.Shields: Add("shields", "shields", a.Amount); break;
                    case OpenKind.Vent: Add("vent", "Heat vented", a.Amount); break;
                    case OpenKind.Brace: Add("armor", "armor", a.Amount); break;
                    case OpenKind.Repair: Add("repair", "hull mended", a.Amount); Add("reach", "reach", a.Reach, 1000); break;
                    case OpenKind.Flak: Add("flak", "flak dmg", a.Amount); Add("reach", "reach", a.Reach, 1000); break;
                    case OpenKind.Burn: Add("burn", "extra move", a.Amount); break;
                    case OpenKind.Hush: Add("reach", "reach", a.Reach, 1000); break;
                }
            }
            if (a.Kind != OpenKind.Vent) Add("heat", "Heat", a.Heat);
            Add("rest", "rests", a.Cooldown);
            if (order) Add("command", "command", a.Cost);
            return list;
        }

        static ImpactLine Line(OpenCard before, OpenCard after, bool order = false) => new ImpactLine
        {
            From = before?.Name ?? "", To = after?.Name ?? "", Changes = Compare(before, after, order), Text = after?.Text ?? "",
        };

        static bool IsGun(OpenCard a) => a.Weapon != null && (a.Kind == OpenKind.Fire || a.Kind == OpenKind.Mine);

        /// <summary>A flagship ability as it is now, upgrades and all: the item on the flagship on a field run, else the card.</summary>
        static OpenCard Held(RunState r, string card)
        {
            var mine = r.Hold.Where(i => i.Card == card).ToList();
            var item = mine.FirstOrDefault(i => Fleet.Where(r, i.Id).ship == RunRules.FlagshipIndex) ?? mine.FirstOrDefault();
            if (item != null) return Fleet.Ability(item);
            return FieldBattle.Version(r, new DeckCard(card, RunRules.FlagshipIndex));
        }
    }
}
