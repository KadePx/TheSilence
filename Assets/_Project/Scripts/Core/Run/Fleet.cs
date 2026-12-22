using System;
using System.Collections.Generic;
using System.Linq;
using Silence.Core.Battle;
using Silence.Core.Open;

namespace Silence.Core.Run
{
    /// <summary>A weapon or system the fleet owns: in the hold, or fitted to a ship's hardpoint. Its upgrades go with it.</summary>
    [Serializable]
    public sealed class ItemState
    {
        public int Id;
        /// <summary>The card whose field version it is.</summary>
        public string Card = "";
        /// <summary>The upgrades it has taken, by kind ("damage", "range" ...). Each is a mark: none is Mk I.</summary>
        public List<string> Upgrades = new List<string>();
    }

    /// <summary>
    /// The fleet on a field run: each ship's hull and what is fitted to its hardpoints, and the hold of everything the
    /// fleet owns. Hardpoints are small (S), medium (M), large (L) or a system (X). A small weapon fits any weapon
    /// hardpoint, a medium one a medium or large, a large one only a large; a system only a system hardpoint.
    /// Manoeuvres (burn, turns, brace) belong to the hull, not the hold; orders stay in the fleet's deck.
    /// </summary>
    public static class Fleet
    {
        public const string Small = "S", Medium = "M", Large = "L", System = "X";
        /// <summary>Mk I, II and III: an item takes at most this many upgrades.</summary>
        public const int MaxUpgrades = 2;

        /// <summary>Cards that are the hull's own manoeuvres, never items.</summary>
        static readonly HashSet<string> maneuvers = new HashSet<string> { "burn", "hard_about", "come_about", "brace" };

        static readonly Dictionary<string, string> sizes = new Dictionary<string, string>
        {
            ["lance_volley"] = Large, ["mass_driver"] = Large,
            ["broadside_battery"] = Medium, ["raking_beam"] = Medium, ["ion_lance"] = Medium, ["plasma_battery"] = Medium,
            ["storm_coil"] = Medium, ["cluster_torpedo"] = Medium, ["lay_mines"] = Medium, ["ring_barrage"] = Medium,
            ["cutting_beam"] = Medium, ["outrider_torpedo"] = Medium,
            ["bile_lance"] = Large, ["acid_maw"] = Medium, ["song_pulse"] = Medium, ["harpoon_tendril"] = Medium, ["spore_pod"] = Medium,
        };

        /// <summary>A hull for a unit with no hull of its own in the content: a cruiser's hardpoints.</summary>
        public static readonly HullDef Default = new HullDef
        {
            Id = "", Name = "Hull", Class = "Cruiser", Hardpoints = new List<string> { Large, Medium, Medium, Small, System, System },
        };

        static CardDef Def(string card)
        {
            try { return PaperCards.Get(card); }
            catch (ArgumentException) { return null; }
        }

        /// <summary>The hardpoint size a card needs as an item; null when it is not an item (an order, a manoeuvre, junk, or no field version).</summary>
        public static string SizeOf(string card)
        {
            if (string.IsNullOrEmpty(card) || maneuvers.Contains(card)) return null;
            var def = Def(card);
            if (def == null || def.IsJunk || FieldBattle.Order(def) != null) return null;
            var a = FieldBattle.Ability(def);
            if (a == null) return null;
            if (sizes.TryGetValue(card, out string size)) return size;
            if (Arsenal.Has(card)) return Arsenal.SizeOf(card);
            if (a.Kind == OpenKind.Fire || a.Kind == OpenKind.Mine) return Small;
            if (a.Kind == OpenKind.Launch) return Medium;
            return System;
        }

        public static bool IsItem(string card) => SizeOf(card) != null;

        /// <summary>Whether an item of this size goes in a hardpoint of that size.</summary>
        public static bool Fits(string item, string socket)
        {
            if (item == null || socket == null) return false;
            if (item == System || socket == System) return item == socket;
            return Rank(item) <= Rank(socket);
        }

        static int Rank(string size) => size == Large ? 3 : size == Medium ? 2 : 1;

        public static string SizeName(string size) => size == Large ? "Large" : size == Medium ? "Medium" : size == Small ? "Small" : "System";

        public static HullDef HullOf(RunContent c, ShipState s)
            => (string.IsNullOrEmpty(s.HullId) ? null : c.Hulls.Find(h => h.Id == s.HullId)) ?? c.Hulls.Find(h => h.Unit == s.Unit) ?? Default;

        public static ItemState Item(RunState r, int id) => r.Hold.Find(i => i.Id == id);

        /// <summary>The ship and hardpoint an item is fitted to, or (-1, -1) while it is loose in the hold.</summary>
        public static (int ship, int socket) Where(RunState r, int id)
        {
            for (int s = 0; s < r.Ships.Count; s++)
            {
                int at = r.Ships[s].Fit.IndexOf(id);
                if (at >= 0) return (s, at);
            }
            return (-1, -1);
        }

        /// <summary>What every living ship carries, ship by ship and hardpoint by hardpoint.</summary>
        public static IEnumerable<(int ship, int socket, ItemState item)> Fitted(RunState r)
        {
            for (int s = 0; s < r.Ships.Count; s++)
            {
                if (!r.Ships[s].Alive) continue;
                var fit = r.Ships[s].Fit;
                for (int k = 0; k < fit.Count; k++)
                {
                    var item = fit[k] >= 0 ? Item(r, fit[k]) : null;
                    if (item != null) yield return (s, k, item);
                }
            }
        }

        /// <summary>Items in the hold that no ship carries.</summary>
        public static List<ItemState> Loose(RunState r) => r.Hold.Where(i => Where(r, i.Id).ship < 0).ToList();

        /// <summary>Whether the fleet owns an item made from this card.</summary>
        public static bool Has(RunState r, string card) => r.Hold.Any(i => i.Card == card);

        /// <summary>An item as it plays on the field, with its upgrades (or without, to see what it started as).</summary>
        public static OpenCard Ability(ItemState item, bool upgraded = true)
        {
            var a = FieldBattle.Version(Def(item.Card));
            if (a != null && upgraded)
            {
                FieldBattle.Upgrade(a, item.Upgrades);
                a.ItemId = item.Id;
                if (item.Upgrades.Count > 0)
                {
                    a.ItemMark = Mark(item);
                    a.LastUpgrade = item.Upgrades[item.Upgrades.Count - 1];
                }
            }
            return a;
        }

        /// <summary>"Mk I" to "Mk III".</summary>
        public static string Mark(ItemState item) => item.Upgrades.Count >= 2 ? "Mk III" : item.Upgrades.Count == 1 ? "Mk II" : "Mk I";

        /// <summary>
        /// Give every ship a hull and its hardpoints, and turn what its cards give it into items in the hold, fitted
        /// where they fit (a save from before the hold, or a new run). Upgrades already taken go onto their items.
        /// Does nothing for a ship that already has a hull.
        /// </summary>
        public static void Ensure(RunState r, RunContent c)
        {
            for (int s = 0; s < r.Ships.Count; s++)
            {
                var ship = r.Ships[s];
                if (ship.Fit.Count > 0) continue;
                var hull = HullOf(c, ship);
                ship.HullId = hull.Id;
                ship.Fit = hull.Hardpoints.Select(_ => -1).ToList();
                var seen = new HashSet<string>();
                foreach (var d in r.Deck)
                {
                    if (d.Ship != s || !IsItem(d.Card) || !seen.Add(d.Card)) continue;
                    var item = New(r, d.Card);
                    foreach (var u in r.Upgrades)
                        if (u.Ship == s && u.Card == d.Card && !item.Upgrades.Contains(u.Kind) && item.Upgrades.Count < MaxUpgrades) item.Upgrades.Add(u.Kind);
                    AutoFit(r, c, item, s);
                }
            }
        }

        static ItemState New(RunState r, string card)
        {
            var item = new ItemState { Id = r.NextItem++, Card = card };
            r.Hold.Add(item);
            return item;
        }

        /// <summary>A new item fitted to this hardpoint of this ship if it fits there, otherwise wherever that ship has room, otherwise loose in the hold.</summary>
        public static ItemState Give(RunState r, RunContent c, string card, int ship, int socket)
        {
            var item = New(r, card);
            var s = r.Ships[ship];
            var hull = HullOf(c, s);
            if (socket >= 0 && socket < s.Fit.Count && s.Fit[socket] < 0 && Fits(SizeOf(card), hull.Hardpoints[socket])) s.Fit[socket] = item.Id;
            else AutoFit(r, c, item, ship);
            return item;
        }

        /// <summary>A new item into the hold, fitted to the first ship with room for it (this one first, then the flagship, then the rest).</summary>
        public static ItemState Add(RunState r, RunContent c, string card, int ship)
        {
            if (!IsItem(card)) throw new ArgumentException($"'{card}' is not an item");
            Ensure(r, c);
            var item = New(r, card);
            AutoFit(r, c, item, ship);
            return item;
        }

        /// <summary>Read the current fittings without initializing a save. Try the preferred living ship
        /// first, then fleet order. Equal-size free hardpoints keep hull order. (-1, -1) means storage.</summary>
        public static (int ship, int socket) FindAutoFit(RunState r, RunContent c, string card, int prefer)
        {
            string size = SizeOf(card);
            if (size == null) return (-1, -1);
            for (int i = -1; i < r.Ships.Count; i++)
            {
                int s = i < 0 ? prefer : i;
                if (s < 0 || s >= r.Ships.Count || i == prefer && i >= 0) continue;
                var ship = r.Ships[s];
                if (!ship.Alive) continue;
                var slots = HullOf(c, ship).Hardpoints;
                int best = -1;
                for (int k = 0; k < ship.Fit.Count && k < slots.Count; k++)
                    if (ship.Fit[k] < 0 && Fits(size, slots[k]) && (best < 0 || Rank(slots[k]) < Rank(slots[best]))) best = k;
                if (best >= 0) return (s, best);
            }
            return (-1, -1);
        }

        public static bool AutoFit(RunState r, RunContent c, ItemState item, int prefer)
        {
            var (ship, socket) = FindAutoFit(r, c, item.Card, prefer);
            if (ship < 0) return false;
            r.Ships[ship].Fit[socket] = item.Id;
            return true;
        }

        /// <summary>
        /// Put an item from the hold (or from another hardpoint) on a ship's hardpoint. Whatever was there goes back to the
        /// hold. Null on success, otherwise why not (nothing changes).
        /// </summary>
        public static string Mount(RunState r, RunContent c, int itemId, int ship, int socket)
        {
            Ensure(r, c);
            var item = Item(r, itemId);
            if (item == null) return "no such item";
            if (ship < 0 || ship >= r.Ships.Count || !r.Ships[ship].Alive) return "no such ship";
            var hull = HullOf(c, r.Ships[ship]);
            if (socket < 0 || socket >= hull.Hardpoints.Count) return "no such hardpoint";
            string size = SizeOf(item.Card);
            if (!Fits(size, hull.Hardpoints[socket]))
                return $"A {SizeName(size).ToLowerInvariant()} {(size == System ? "system" : "weapon")} does not fit a {SizeName(hull.Hardpoints[socket]).ToLowerInvariant()} hardpoint";
            var (fromShip, fromSocket) = Where(r, itemId);
            if (fromShip >= 0) r.Ships[fromShip].Fit[fromSocket] = -1;
            r.Ships[ship].Fit[socket] = itemId;
            return null;
        }

        /// <summary>How a ship could take an item of some size: on a free hardpoint, only by swapping one out, or not at all.</summary>
        public enum Room { None, Swap, Free }

        /// <summary>
        /// Whether this ship could take an item of this size: <see cref="Room.Free"/> if a hardpoint it fits is empty,
        /// <see cref="Room.Swap"/> if every one it fits is taken, <see cref="Room.None"/> if it has none (or is lost).
        /// </summary>
        public static Room RoomFor(RunState r, RunContent c, int ship, string size)
        {
            if (size == null || ship < 0 || ship >= r.Ships.Count || !r.Ships[ship].Alive) return Room.None;
            var room = Room.None;
            foreach (int k in SocketsFor(r, c, ship, size))
                if (IsFree(r.Ships[ship], k)) return Room.Free;
                else room = Room.Swap;
            return room;
        }

        /// <summary>The hardpoints of a ship an item of this size fits, in hull order (lost ships: none).</summary>
        public static List<int> SocketsFor(RunState r, RunContent c, int ship, string size)
        {
            var list = new List<int>();
            if (size == null || ship < 0 || ship >= r.Ships.Count || !r.Ships[ship].Alive) return list;
            var hull = HullOf(c, r.Ships[ship]);
            for (int k = 0; k < hull.Hardpoints.Count; k++)
                if (Fits(size, hull.Hardpoints[k])) list.Add(k);
            return list;
        }

        /// <summary>A hardpoint with nothing on it (a ship from before the hold has no fit yet: all of it is free).</summary>
        static bool IsFree(ShipState s, int socket) => socket >= s.Fit.Count || s.Fit[socket] < 0;

        /// <summary>
        /// Every place a new item of this card could go, to choose between when buying it: for a ship with a free
        /// hardpoint it fits, that hardpoint (the smallest); for a ship whose fitting hardpoints are all taken, each of
        /// them, with the item it would send to the hold. Ships in fleet order. Empty when no living ship can take it.
        /// </summary>
        public static List<(int ship, int socket, int replaces)> Places(RunState r, RunContent c, string card)
        {
            var list = new List<(int ship, int socket, int replaces)>();
            string size = SizeOf(card);
            for (int s = 0; s < r.Ships.Count; s++)
            {
                var sockets = SocketsFor(r, c, s, size);
                if (sockets.Count == 0) continue;
                var hull = HullOf(c, r.Ships[s]);
                var free = sockets.Where(k => IsFree(r.Ships[s], k)).OrderBy(k => Rank(hull.Hardpoints[k])).ToList();
                if (free.Count > 0) list.Add((s, free[0], -1));
                else foreach (int k in sockets) list.Add((s, k, r.Ships[s].Fit[k]));
            }
            return list;
        }

        /// <summary>
        /// Take one item of this card out of the fleet for good: the one on this ship first, then one loose in the hold,
        /// then one on any other ship. False if the fleet has none.
        /// </summary>
        public static bool Remove(RunState r, string card, int ship)
        {
            var mine = r.Hold.Where(i => i.Card == card).ToList();
            var item = mine.FirstOrDefault(i => Where(r, i.Id).ship == ship) ?? mine.FirstOrDefault(i => Where(r, i.Id).ship < 0) ?? mine.FirstOrDefault();
            if (item == null) return false;
            var (s, k) = Where(r, item.Id);
            if (s >= 0) r.Ships[s].Fit[k] = -1;
            r.Hold.Remove(item);
            return true;
        }

        /// <summary>Take whatever is on a hardpoint back into the hold.</summary>
        public static string Unmount(RunState r, int ship, int socket)
        {
            if (ship < 0 || ship >= r.Ships.Count) return "no such ship";
            var fit = r.Ships[ship].Fit;
            if (socket < 0 || socket >= fit.Count || fit[socket] < 0) return "nothing is fitted there";
            fit[socket] = -1;
            return null;
        }
    }
}
