using System;
using System.Collections.Generic;
using System.Linq;
using Silence.Core.Battle;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>
    /// The shipyard: what is for sale in three tabs on the left (Items, Ships, Services) and the fleet once on the
    /// right, each ship in its berth with its hull and a slot per hardpoint (MapYardDock.cs). Every weapon or system for sale says which ships can
    /// take it; hovering a row lights the hardpoints it would go on. Every answer comes from Core
    /// (<see cref="Fleet.Places"/>, <see cref="RunRules.CheckBuyPick"/>, <see cref="RunRules.UpgradeStep"/>, <see cref="RunRules.HullStats"/>).
    /// </summary>
    public sealed partial class MapScreen
    {
        enum YardTab { Items, Ships, Services }

        YardTab yardTab = YardTab.Items;

        const float YardW = 1840, YardH = 960, YardListX = 40, YardListW = 1080, YardListTop = 200, YardListBottom = 920, YardFleetX = 1160, YardFleetRoom = 768, YardFleetW = 640;
        /// <summary>The stat columns on the Ships tab, from the row's left edge: hull, speed, actions, shields.</summary>
        static readonly float[] YardStatX = { 420, 500, 580, 660 };
        const float YardStatW = 76;

        readonly Dictionary<(int ship, int socket), Image> slotGlow = new Dictionary<(int, int), Image>();
        readonly Dictionary<int, Image> shipGlow = new Dictionary<int, Image>();

        /// <summary>For play tests and the UI scan: the shipyard open on one tab.</summary>
        void ShowYardItems() { yardTab = YardTab.Items; ShowShipyard(); }
        void ShowYardShips() { yardTab = YardTab.Ships; ShowShipyard(); }
        void ShowYardServices() { yardTab = YardTab.Services; ShowShipyard(); }

        // Keep the speaker on the open channel after arrival. No input or delay.
        void YardComms(RectTransform d)
        {
            string line = YardLine(out _);
            if (string.IsNullOrEmpty(line)) return;
            var f = content.Faction;
            float x = run.Faction == ContentLoader.Chorus ? 424 : 270;
            float width = YardListX + YardListW - x;
            var panel = Ui.Fill(d, "Yard comms", x, 28, width, 69, new Color(0.018f, 0.031f, 0.055f, 0.75f));
            Ui.Fill(panel.transform, "Link", 0, 0, 3, 69, Ui.Tone);
            var face = string.IsNullOrEmpty(f.YardPortrait) ? null : ArtLibrary.Instance.Sprite(f.YardPortrait);
            if (face != null)
                Ui.Img(panel.transform, "Keeper", face, 7, 2, 64, 64);
            else
            {
                var signal = ShapeGraphic.Create(panel.transform, "Signal");
                Ui.Place(signal.rectTransform, 0, 0, 75, 68);
                for (int i = 0; i < 16; i++)
                {
                    float h = Mathf.Round(3 + Mathf.Abs(22 * Mathf.Sin(i * 0.54f) * Mathf.Sin(i * 0.22f)));
                    signal.Rect(9 + 4 * i, 34 - h, 2, 2 * h, Ui.Tone);
                }
            }
            Ui.Stamp(panel.transform, f.YardKeeper, 12, 82, 5, width - 96, 17, TextAlignmentOptions.Left, Ui.Tone);
            var quote = Ui.Label(panel.transform, GreetingText(line), Skin.Body, 32, Skin.Text, 82, 23, width - 96, 40, TextAlignmentOptions.Left);
            if (quote.preferredWidth > width - 96) quote.fontSize = Skin.Snap(Skin.Body, 16);
        }

        void ShowShipyard()
        {
            var cfg = content.Config;
            var shop = run.Shop;
            YardShelf();
            var d = yardPane = OpenDialog(YardW, YardH, 0.6f, content.Faction.YardArt);
            YardView.Behind(d, content.Faction.YardArt, Ui.Look == "cho");
            Ui.PopHeader(d, "", content.Faction.YardTitle, closable: true);
            Ui.PopClose(d, content.Faction.LeaveYard, LeaveShipyard);
            // scrap is what everything here costs: big enough to read at a glance
            var coin = Ui.Art(d, ScrapIcon, YardFleetX, 30, 1f);
            Tip.On(coin, Cap(Scrap), $"What everything in the yard costs. You have {run.Scrap}.");
            yardScrap = Ui.Number(d, run.Scrap.ToString(), 32, YardFleetX + 60, 40, 300, 34, TextAlignmentOptions.Left, Skin.BrassLight);

            int due = RunRules.YardDelay(run, content), next = RunRules.YardDelay(run, content, 1);
            string cost = $"Dock time +{due / 10f:0.0}   /   Rivals gain {cfg.ShipyardDelayPerPurchase / 10f:0.0} node per timed purchase";
            string rival = content.Faction.RivalName;
            if (RunRules.LanesMined(run, content, next))
                cost += RunRules.LanesMined(run, content, due) ? $"   /   {rival} mines on normal lanes" : $"   /   Next +{cfg.ShipyardDelayPerPurchase / 10f:0.0} triggers {rival} mines";
            else if (run.ConcordProgress + due < run.PlayerProgress && run.ConcordProgress + next >= run.PlayerProgress)
                cost += $"   /   Next +{cfg.ShipyardDelayPerPurchase / 10f:0.0} lets the {rival} catch up";
            Ui.Body(d, cost, 16, YardListX, 98, YardListW, 24, TextAlignmentOptions.Left, Skin.BrassLight);
            if (!string.IsNullOrEmpty(notice)) Ui.Body(d, notice, 16, YardListX + 706, 132, 394, 56, TextAlignmentOptions.Left, Skin.Warn);
            else YardComms(d);

            int items = shop.Picks.Count(p => p.Kind == "card") + shop.Modules.Count;
            int ships = shop.Picks.Count(p => p.Kind == "ship");
            YardTabButton(d, 0, YardTab.Items, $"Items {items}");
            YardTabButton(d, 1, YardTab.Ships, $"Ships {ships}");
            YardTabButton(d, 2, YardTab.Services, "Services");

            YardFleet(d);
            switch (yardTab)
            {
                case YardTab.Items: YardItems(d); break;
                case YardTab.Ships: YardShips(d); break;
                default: YardServices(d); break;
            }
        }

        void YardTabButton(RectTransform d, int at, YardTab tab, string label)
        {
            Ui.Tab(d, label, YardListX + at * 232, 136, 220, 48, yardTab == tab, () => { yardTab = tab; GlowOff(); ShowShipyard(); });
        }

        // ---------------------------------------------------------------- one row for anything on offer

        /// <summary>
        /// A row: picture, title, a line under it, the price in scrap and the button. <paramref name="blocked"/> is why it
        /// can't be bought (null: it can), shown on the button. Hovering the row runs <paramref name="hover"/>.
        /// <paramref name="key"/> is what the row sells: a purchase plays from it.
        /// </summary>
        Image YardRow(Transform parent, object key, float x, float y, float w, float h, Sprite icon, string title, string line, Color lineColor,
            int price, string blocked, string verb, Action buy, Action hover, Func<string> tip, float textRoom = 0, float textAt = 0)
        {
            var row = Ui.Img(parent, "Offer " + title, Skin.Slot, x, y, w, h, Color.white, true);
            var t = row.transform;
            float textX = 16;
            if (icon != null)
            {
                Ui.Img(t, "Icon", icon, Mathf.Round(14 + (64 - icon.rect.width) / 2f), Mathf.Round((h - icon.rect.height) / 2f), icon.rect.width, icon.rect.height).raycastTarget = false;
                textX = 92;
            }
            if (textAt > 0) textX = textAt;
            bool narrow = w < 700;
            float btnW = narrow ? 96 : 120, numW = 84;
            // the price is a brass number: the one scrap icon is at the top of the yard, beside what you have
            float btnX = w - 16 - btnW, numX = btnX - 16 - numW, coinX = numX;
            float room = textRoom > 0 ? textRoom : coinX - 12 - textX;
            bool dead = blocked != null && !blocked.StartsWith("needs");
            var head = Ui.Label(t, title.ToUpperInvariant(), Skin.Stencil, 12, dead ? Skin.Dim : Skin.Text, textX, 14, room, 18);
            head.textWrappingMode = TextWrappingModes.NoWrap;
            head.overflowMode = TextOverflowModes.Ellipsis;
            if (!string.IsNullOrEmpty(line))
            {
                var sub = Ui.Stamp(t, line, 12, textX, 38, room, 18, TextAlignmentOptions.Left, lineColor);
                sub.textWrappingMode = TextWrappingModes.NoWrap;
                sub.overflowMode = TextOverflowModes.Ellipsis;
            }
            if (price > 0)
            {
                Ui.Number(t, price.ToString(), 32, numX, Mathf.Round((h - 36) / 2f), numW, 36, TextAlignmentOptions.Right,
                    blocked == null ? Skin.BrassLight : run.Scrap < price ? Skin.Bad : Skin.Faint);
            }
            var b = Ui.Btn(t, verb, btnX, Mathf.Round((h - 48) / 2f), btnW, 48, buy, 16, ButtonSound.Outcome);
            b.interactable = blocked == null;
            // what cannot be bought goes dim as a whole row, not only its button
            if (blocked != null) row.color = new Color(row.color.r, row.color.g, row.color.b, row.color.a * 0.45f);
            if (blocked != null) Tip.On(b.image, "Not now", Cap(blocked) + ".", Gloss.Danger);
            if (tip != null) Tip.On(row, title, tip);
            row.raycastTarget = true;
            var relay = row.gameObject.AddComponent<PointerRelay>();
            relay.Enter = hover ?? GlowOff;
            relay.Exit = GlowOff;
            yardRows[key] = row.rectTransform;
            return row;
        }

        // ---------------------------------------------------------------- items: weapons, systems, orders, refits

        void YardItems(RectTransform d)
        {
            var cfg = content.Config;
            var shop = run.Shop;
            float y = YardListTop;
            foreach (var p in yardShelf)
            {
                if (p.Kind != "card") continue;
                if (yardSold.ContainsKey(p))
                {
                    SoldRow(d, p, YardListX, y, YardListW, 100);
                    y += 108;
                    continue;
                }
                int index = shop.Picks.IndexOf(p);
                if (index < 0) continue;
                var (title, _, text) = RunRules.Describe(run, content, p);
                string size = Fleet.SizeOf(p.Id);
                string line = size == null ? "Fleet order - any ship can call on it"
                    : size == Fleet.System ? "System - goes on a system hardpoint"
                    : size == Fleet.Large ? "Large weapon - goes on a large hardpoint"
                    : $"{Fleet.SizeName(size)} weapon - goes on a {Fleet.SizeName(size).ToLowerInvariant()} hardpoint or larger";
                string blocked = RunRules.CheckBuyPick(run, content, index);
                var row = YardRow(d, p, YardListX, y, YardListW, 100, PickIcon(p), title, line, Skin.Dim, shop.PickPrices[index], blocked, "Buy",
                    () => BuyItem(index), size != null ? () => GlowItem(p.Id) : (Action)null, () => text + "\n\n" + Gloss.Legend(text));
                if (size != null)
                {
                    SizeChip(row.transform, size, 92, 62);
                    FitChips(row.transform, 136, 62, 600, size);
                }
                else Ui.Stamp(row.transform, "Whole fleet", 12, 92, 66, 300, 18, TextAlignmentOptions.Left, Skin.Cyan);
                y += 108;
            }

            if (shop.Modules.Count > 0 && y + 28 + 100 <= YardListBottom)
            {
                Ui.Stamp(d, $"Flagship refits - {("the old module's abilities leave the ship, the new one's join it")}",
                    12, YardListX, y + 4, YardListW, 18, TextAlignmentOptions.Left, Skin.Brass);
                y += 28;
            }
            // by slot, so a refit leaves the module it took out in the same place on the list
            foreach (string id in shop.Modules.OrderBy(m => cfg.Slots.IndexOf(content.Module(m).Slot)).ToList())
            {
                if (y + 100 > YardListBottom) break;
                var m = content.Module(id);
                int slot = cfg.Slots.IndexOf(m.Slot);
                var old = slot >= 0 && slot < run.Modules.Count ? content.Module(run.Modules[slot]) : null;
                var oldCards = old != null ? old.Cards : new List<string>();
                string Names(IEnumerable<string> cards) => string.Join(", ", cards.Select(c => FieldBattle.Version(PaperCards.Get(c))?.Name ?? PaperCards.Get(c).Name));
                string adds = Names(m.Cards.Distinct().Except(oldCards));
                string loses = Names(oldCards.Distinct().Except(m.Cards));
                if (adds == "") adds = "nothing";
                if (loses == "") loses = "nothing";
                string blocked = RunRules.CheckFitModule(run, content, id);
                string line = $"{m.Slot} refit on {run.Flagship.Name}, in place of {(old != null ? old.Name : "nothing")}";
                string berthKey = "module " + m.Slot;
                var row = YardRow(d, berthKey, YardListX, y, YardListW, 100, PickIcon(new RewardPick { Kind = "module", Id = id }), m.Name, line, Skin.Dim, cfg.ModuleCost, blocked, "Fit",
                    () =>
                    {
                        Purchase(berthKey, () => RunRules.FitModule(run, content, id));
                        GuardInput(); // the old module is now for sale under the same button: a double click must not buy it back
                    }, () => GlowShip(RunRules.FlagshipIndex, Skin.BrassLight),
                    () => $"{m.Text}\n\nAdds: {adds}.\nLoses: {loses}.");
                var change = Ui.Body(row.transform, $"<color=#8cc47a>Adds</color> {adds}    <color=#d9573f>Loses</color> {loses}", 16, 92, 62, 620, 22);
                change.textWrappingMode = TextWrappingModes.NoWrap;
                change.overflowMode = TextOverflowModes.Ellipsis;
                y += 108;
            }
            if (y == YardListTop) Ui.Body(d, "Sold out.", 16, YardListX, y + 4, 400, 22, TextAlignmentOptions.TopLeft, Skin.Dim);
        }

        /// <summary>A chip per living ship: lit cyan where a hardpoint is free for it, orange where it would swap one out, dim where nothing fits.</summary>
        void FitChips(Transform t, float x, float y, float room, string size)
        {
            Ui.Stamp(t, "Fits", 12, x, y + 6, 40, 18, TextAlignmentOptions.Left, Skin.Dim);
            float cx = x + 48;
            string socket = size == Fleet.System ? "system hardpoint" : $"{Fleet.SizeName(size).ToLowerInvariant()} weapon hardpoint{(size == Fleet.Large ? "" : " or larger")}";
            for (int s = 0; s < run.Ships.Count; s++)
            {
                var ship = run.Ships[s];
                if (!ship.Alive) continue;
                var r = Fleet.RoomFor(run, content, s, size);
                var colour = r == Fleet.Room.Free ? Skin.Cyan : r == Fleet.Room.Swap ? Skin.Warn : Skin.Faint;
                var chip = Ui.Img(t, "Chip " + ship.Name, Skin.Chip, cx, y, 40, 28, r == Fleet.Room.None ? new Color(1f, 1f, 1f, 0.45f) : Color.white, true);
                var label = Ui.Label(chip.transform, ship.Name.ToUpperInvariant(), Skin.Stencil, 12, colour, 10, 6, 300, 16);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                float tw = Mathf.Ceil(label.GetPreferredValues(label.text, 9999f, 9999f).x);
                if (cx + tw + 20 > x + room) { UnityEngine.Object.Destroy(chip.gameObject); break; }
                label.rectTransform.sizeDelta = new Vector2(tw, 16);
                chip.rectTransform.sizeDelta = new Vector2(tw + 20, 28);
                Tip.On(chip, ship.Name, r == Fleet.Room.Free ? $"{ship.Name} has a free {socket} for it."
                    : r == Fleet.Room.Swap ? $"Every {socket} on {ship.Name} is taken: fitting it there sends what is on it to the hold."
                    : $"{ship.Name} has no {socket}.");
                cx += tw + 26;
            }
        }

        /// <summary>Buy a weapon, system or order. Asks where a weapon goes only when there is a choice, or it would swap one out.</summary>
        void BuyItem(int index)
        {
            var p = run.Shop.Picks[index];
            if (p.Kind == "card" && Fleet.IsItem(p.Id))
            {
                var places = Fleet.Places(run, content, p.Id);
                if (places.Count == 1 && places[0].replaces < 0)
                {
                    var only = places[0];
                    Purchase(p, () => RunRules.BuyPick(run, content, index, only.ship, only.socket), () => SoldItem(p));
                    return;
                }
                if (places.Count > 0)
                {
                    Sfx.Play("sfx_click");
                    ShowYardPlaces(index);
                    return;
                }
            }
            Purchase(p, () => RunRules.BuyPick(run, content, index), () => SoldItem(p));
        }

        /// <summary>What is left on the shelf of something bought: its name and where it went.</summary>
        Sold SoldItem(RewardPick p)
        {
            var (title, _, _) = RunRules.Describe(run, content, p);
            string line = "The whole fleet can call on it";
            if (Fleet.IsItem(p.Id))
            {
                // the newest one: the fleet may already have had another
                var item = run.Hold.Where(i => i.Card == p.Id).OrderBy(i => i.Id).LastOrDefault();
                int ship = item == null ? -1 : Fleet.Where(run, item.Id).ship;
                line = ship >= 0 ? "Fitted to " + run.Ships[ship].Name : "In the hold";
            }
            return new Sold { Title = title, Line = line, Icon = PickIcon(p), Word = content.Faction.YardSold, Ink = Skin.BrassLight };
        }

        /// <summary>Which ship takes it: a row per ship with a free hardpoint for it, or per hardpoint it would swap out.</summary>
        void ShowYardPlaces(int index)
        {
            var p = run.Shop.Picks[index];
            var name = RunRules.Describe(run, content, p).title;
            var d = OpenDialog(960, 400, 0.8f);
            float y = Ui.PopHeader(d, $"Fitting {name} - {run.Shop.PickPrices[index]} {Scrap}", "Which ship takes it?", closable: true);
            Ui.PopClose(d, "Cancel", Refresh);
            foreach (var place in Fleet.Places(run, content, p.Id))
            {
                var at = place;
                var ship = run.Ships[at.ship];
                string size = Fleet.HullOf(content, ship).Hardpoints[at.socket];
                var row = Ui.Well(d, "Well place", 40, y, 880, 72);
                Ui.Label(row.transform, ship.Name.ToUpperInvariant(), Skin.Stencil, 12, Skin.Text, 16, 12, 300, 18);
                SizeChip(row.transform, size, 16, 36);
                var old = at.replaces >= 0 ? Fleet.Item(run, at.replaces) : null;
                string what = old == null ? $"Free {(size == Fleet.System ? "system" : Fleet.SizeName(size).ToLowerInvariant())} hardpoint"
                    : $"Replaces {Fleet.Ability(old).Name} {Fleet.Mark(old)}, which goes to the hold";
                var line = Ui.Body(row.transform, what, 16, 60, 40, 600, 22, TextAlignmentOptions.TopLeft, old == null ? Skin.Cyan : Skin.Warn);
                line.textWrappingMode = TextWrappingModes.NoWrap;
                Ui.Btn(row.transform, "Fit here", 880 - 16 - 180, 12, 180, 48, () => Purchase(p, () => RunRules.BuyPick(run, content, index, at.ship, at.socket), () => SoldItem(p)), 16, ButtonSound.Outcome);
                y += 80;
            }
            Ui.PopFooter(d, y);
        }

        // ---------------------------------------------------------------- ships for sale, beside the fleet's own

        void YardShips(RectTransform d)
        {
            var shop = run.Shop;
            int live = RunRules.LiveShips(run), cap = RunRules.FleetCap(run, content);
            float y = YardListTop;
            Ui.Stamp(d, live >= cap ? $"Fleet {live} of {cap} ships - full" : $"Fleet {live} of {cap} ships - room for {cap - live} more",
                12, YardListX, y + 4, 360, 18, TextAlignmentOptions.Left, live >= cap ? Skin.Warn : Skin.Dim);
            StatHeads(d, y + 4);
            y += 30;
            bool any = false;
            foreach (var p in yardShelf)
            {
                if (p.Kind != "ship") continue;
                any = true;
                if (yardSold.ContainsKey(p))
                {
                    SoldRow(d, p, YardListX, y, YardListW, 112);
                    y += 120;
                    continue;
                }
                int index = shop.Picks.IndexOf(p);
                if (index < 0) continue;
                var hull = content.Hulls.Find(h => h.Id == p.Id);
                if (hull == null) continue;
                var (_, _, text) = RunRules.Describe(run, content, p);
                string blocked = RunRules.CheckBuyPick(run, content, index);
                var row = YardRow(d, p, YardListX, y, YardListW, 112, null, hull.Name, hull.Class, Skin.Dim, shop.PickPrices[index], blocked, "Buy",
                    () => Purchase(p, () => RunRules.BuyPick(run, content, index),
                        () => new Sold { Title = hull.Name, Line = "Joined the fleet", Icon = PickIcon(p), Word = content.Faction.YardSold, Ink = Skin.BrassLight }),
                    blocked == null ? () => GlowShip(FreeBerth, Skin.Cyan) : (Action)null, () => text, YardStatX[0] - 108, 92);
                // the ship, seen through a window the size of an icon
                var icon = PickIcon(p);
                if (icon != null)
                {
                    var window = Ui.Box(row.transform, "Window", 12, 20, 72, 72);
                    window.gameObject.AddComponent<RectMask2D>();
                    Ui.Img(window, "Icon", icon, Mathf.Round((72 - icon.rect.width) / 2f), Mathf.Round((72 - icon.rect.height) / 2f), icon.rect.width, icon.rect.height).raycastTarget = false;
                }
                for (int k = 0; k < hull.Hardpoints.Count; k++) SizeChip(row.transform, hull.Hardpoints[k], 92 + k * 36, 68);
                var s = RunRules.HullStats(hull);
                StatCells(row.transform, 42, 24, s.hull, s.speed, s.actions, s.shields);
                y += 120;
            }
            if (!any)
            {
                Ui.Body(d, live >= cap ? "The fleet is at its cap: the yard has no hull to sell you." : "No hulls for sale at this yard.", 16, YardListX, y + 4, 800, 22, TextAlignmentOptions.TopLeft, Skin.Dim);
                y += 40;
            }

            // the fleet's own ships in the same columns, to compare
            y += 8;
            Ui.Stamp(d, "Your ships", 12, YardListX, y, 300, 18, TextAlignmentOptions.Left, Skin.Brass);
            y += 24;
            for (int s = 0; s < run.Ships.Count && y + 52 <= YardListBottom; s++)
            {
                var ship = run.Ships[s];
                if (!ship.Alive) continue;
                var hull = Fleet.HullOf(content, ship);
                // two lines of text and a frame top and bottom
                var well = Ui.Well(d, "Well compare " + ship.Name, YardListX, y, YardListW, 60);
                Ui.Label(well.transform, ship.Name.ToUpperInvariant(), Skin.Stencil, 12, Skin.Text, 16, 11, 380, 18);
                Ui.Stamp(well.transform, (s == RunRules.FlagshipIndex ? "Flagship " : "") + hull.Class + " - " + string.Join(" ", hull.Hardpoints), 12, 16, 31, 380, 18, TextAlignmentOptions.Left, Skin.Dim);
                var st = RunRules.ShipStats(run, content, s);
                StatCells(well.transform, 20, 16, st.hull, st.speed, st.actions, st.shields);
                y += 66;
            }
        }

        void StatHeads(RectTransform d, float y)
        {
            string[] heads = { "Hull", "Speed", "Actions", "Shields" };
            string[] tips =
            {
                "Hull: the damage a ship can take before it is lost.",
                "Speed: how many spans a ship can move a turn.",
                "Actions: how many abilities a ship can use a turn. The flagship has one more.",
                "Shields: soak damage before the hull, and come back each turn.",
            };
            for (int i = 0; i < heads.Length; i++)
            {
                var h = Ui.Stamp(d, heads[i], 12, YardListX + YardStatX[i], y, YardStatW, 18, TextAlignmentOptions.Center, Skin.Brass);
                Tip.On(h, heads[i], tips[i]);
            }
        }

        static void StatCells(Transform t, float y, float size, params int[] values)
        {
            for (int i = 0; i < values.Length && i < YardStatX.Length; i++)
                Ui.Number(t, values[i].ToString(), size, YardStatX[i], y, YardStatW, size + 4, TextAlignmentOptions.Center, i == 0 ? Skin.Good : i == 3 ? Skin.Cyan : Skin.Text);
        }

        // ---------------------------------------------------------------- services: repairs, upgrades, supplies

        void YardServices(RectTransform d)
        {
            var cfg = content.Config;
            var shop = run.Shop;
            const float colW = 530, rowH = 84, pitch = 90;
            float lx = YardListX, rx = YardListX + colW + 20;

            // left: the hulls
            float y = YardListTop;
            Ui.Stamp(d, "Repairs", 12, lx, y + 4, colW, 18, TextAlignmentOptions.Left, Skin.Brass);
            y += 28;
            bool anyRepair = false;
            var hullIcon = ArtLibrary.Instance.Sprite("res_hull");
            int per = Mathf.Max(1, RunRules.RepairCostPerHull(run, content)); // a relic can make it cheaper
            for (int i = 0; i < run.Ships.Count; i++)
            {
                var ship = run.Ships[i];
                int index = i;
                string mend = "repair " + i, rebuild = "rebuild " + i;
                object done = !ship.Alive ? null : yardSold.ContainsKey(rebuild) ? rebuild : yardSold.ContainsKey(mend) ? mend : null;
                if (done != null)
                {
                    anyRepair = true;
                    SoldRow(d, done, lx, y, colW, rowH);
                    y += pitch;
                    continue;
                }
                if (!ship.Alive)
                {
                    // the escort can be rebuilt; a ship that joined later is gone for good
                    if (i != RunRules.EscortIndex) continue;
                    anyRepair = true;
                    YardRow(d, rebuild, lx, y, colW, rowH, hullIcon, $"Rebuild {ship.Name}", "A new escort from the yard", Skin.Dim, cfg.RebuildEscortCost,
                        run.Scrap < cfg.RebuildEscortCost ? $"needs {cfg.RebuildEscortCost} {Scrap}" : null, "Buy", () => Purchase(rebuild, () => RunRules.RebuildEscort(run, content),
                            () => new Sold { Title = ship.Name, Line = "Back in the line", Icon = hullIcon, Word = content.Faction.YardSold, Ink = Skin.BrassLight }), GlowOff, null);
                    y += pitch;
                    continue;
                }
                int missing = ship.MaxHull - ship.Hull;
                if (missing <= 0) continue;
                anyRepair = true;
                int points = Mathf.Min(missing, run.Scrap / per);
                string line = points <= 0 || points < missing ? $"Hull {ship.Hull} to {ship.Hull + points} of {ship.MaxHull}" : $"Hull {ship.Hull} to {ship.MaxHull}";
                YardRow(d, mend, lx, y, colW, rowH, hullIcon, $"Repair {ship.Name}", line, Skin.Good, Mathf.Max(per, points * per),
                    points <= 0 ? $"needs {per} {Scrap} a hull point" : null, "Repair", () => Repair(index, mend, hullIcon),
                    () => GlowShip(index, Skin.Good), () => $"{per} {Scrap} a hull point, as far as the {Scrap} goes.");
                y += pitch;
            }
            if (!anyRepair)
            {
                Ui.Body(d, "Every hull is whole.", 16, lx, y + 4, colW, 22, TextAlignmentOptions.TopLeft, Skin.Dim);
                y += 36;
            }
            if (run.Officers.Count > 0)
            {
                int wounded = run.Officers.Count(o => o.Wounded);
                YardRow(d, "sickbay", lx, y, colW, rowH, ArtLibrary.Instance.Sprite("icon_sickbay"), "Sickbay", wounded == 0 ? "No officer is wounded" : $"{wounded} wounded, one back on duty", Skin.Dim, cfg.HealOfficerCost,
                    wounded == 0 ? "no officer is wounded" : run.Scrap < cfg.HealOfficerCost ? $"needs {cfg.HealOfficerCost} {Scrap}" : null, "Buy",
                    () => Purchase("sickbay", () => RunRules.HealOfficer(run, content)), GlowOff, null);
                y += pitch;
            }

            // right: upgrades to what the fleet carries, then supplies
            y = YardListTop;
            Ui.Stamp(d, "Upgrades - for the rest of the run, up to Mk III", 12, rx, y + 4, colW, 18, TextAlignmentOptions.Left, Skin.Brass);
            y += 28;
            bool anyUpgrade = false;
            foreach (var p in yardShelf)
            {
                if (p.Kind != "upgrade") continue;
                anyUpgrade = true;
                if (yardSold.ContainsKey(p))
                {
                    SoldRow(d, p, rx, y, colW, rowH);
                    y += pitch;
                    continue;
                }
                int index = shop.Picks.IndexOf(p);
                if (index < 0) continue;
                var held = p.Item >= 0 ? Fleet.Item(run, p.Item) : null;
                var (title, where, text) = RunRules.Describe(run, content, p);
                var step = RunRules.UpgradeStep(run, p);
                string mark = held == null ? "" : held.Upgrades.Count + 1 >= 2 ? "Mk III: " : "Mk II: ";
                string line = step.HasValue ? $"{mark}{step.Value.stat} {step.Value.before} to {step.Value.after}" : where;
                var recipient = RewardImpact.Recipient(run, content, p);
                string location = recipient.Stored ? "In hold" : recipient.Ship >= 0 ? "On " + recipient.ShipName : "";
                void Highlight()
                {
                    if (recipient.Socket >= 0) GlowSlot(recipient.Ship, recipient.Socket, Skin.BrassLight);
                    else if (recipient.Ship >= 0) GlowShip(recipient.Ship, Skin.BrassLight);
                    else GlowOff();
                }
                var row = YardRow(d, p, rx, y, colW, rowH, PickIcon(p), title, line, Skin.Good, shop.PickPrices[index], RunRules.CheckBuyPick(run, content, index), "Buy",
                    () => Purchase(p, () => RunRules.BuyPick(run, content, index),
                        () => new Sold { Title = title, Line = line, Icon = PickIcon(p), Word = content.Faction.YardSold, Ink = Skin.BrassLight }), Highlight,
                    () => $"{where}.\n\n{text}");
                if (held != null)
                {
                    var icon = row.transform.Find("Icon") as RectTransform;
                    if (icon != null) icon.anchoredPosition += Vector2.up * 5;
                    RewardArt.UpgradeTrack(row.transform, 20, rowH - 16, held.Upgrades.Count + 2);
                }
                if (location != "") Ui.Stamp(row.transform, location, 12, 92, 58, 220, 18, TextAlignmentOptions.Left, Skin.Dim).textWrappingMode = TextWrappingModes.NoWrap;
                y += pitch;
            }
            if (!anyUpgrade)
            {
                Ui.Body(d, "No upgrades on offer here.", 16, rx, y + 4, colW, 22, TextAlignmentOptions.TopLeft, Skin.Dim);
                y += 36;
            }
            y += 8;
            Ui.Stamp(d, "Supplies", 12, rx, y + 4, colW, 18, TextAlignmentOptions.Left, Skin.Brass);
            y += 28;
            var fct = content.Faction;
            string craft = fct.CraftName.TrimEnd('s');
            YardRow(d, "craft", rx, y, colW, rowH, ArtLibrary.Instance.Sprite(CraftIcon), $"Load a {craft}", $"{Cap(fct.CraftName)} aboard {run.Darts} of {run.MaxDarts}", Skin.Dim, cfg.DartCost,
                run.Darts >= run.MaxDarts ? "the hangar is full" : run.Scrap < cfg.DartCost ? $"needs {cfg.DartCost} {Scrap}" : null, "Buy", () => Purchase("craft", () => RunRules.BuyDart(run, content)), GlowOff, () => "Costs no time.");
            y += pitch;
            int crewCost = cfg.OrdinalCost * cfg.OrdinalsPerPurchase;
            YardRow(d, "crew", rx, y, colW, rowH, ArtLibrary.Instance.Sprite(CrewIcon), fct.HasCouncil ? $"Sign on {cfg.OrdinalsPerPurchase} crew" : $"{fct.CrewVerb} {cfg.OrdinalsPerPurchase} {fct.CrewName}", $"{Cap(fct.CrewName)} {run.Ordinals} of {run.MaxOrdinals}", Skin.Dim, crewCost,
                run.Ordinals >= run.MaxOrdinals ? $"the {fct.CrewName} are at strength" : run.Scrap < crewCost ? $"needs {crewCost} {Scrap}" : null, "Buy", () => Purchase("crew", () => RunRules.BuyOrdinals(run, content)), GlowOff, null);
            y += pitch;
            if (y + rowH > YardListBottom) return;
            if (yardSold.ContainsKey("beacons")) SoldRow(d, "beacons", rx, y, colW, rowH);
            else
                YardRow(d, "beacons", rx, y, colW, rowH, ArtLibrary.Instance.Sprite("icon_beacon"), "Seed false beacons", shop.Sabotaged ? "Already seeded from this yard" : $"Both rivals fall back {cfg.SabotageAmount / 10f:0.0} node", Skin.Dim, cfg.SabotageCost,
                    shop.Sabotaged ? "the beacons are already seeded" : run.Scrap < cfg.SabotageCost ? $"needs {cfg.SabotageCost} {Scrap}" : null, "Buy", () => Purchase("beacons", () => RunRules.Sabotage(run, content),
                        () => new Sold { Title = "False beacons", Line = $"Both rivals fell back {cfg.SabotageAmount / 10f:0.0} node", Icon = ArtLibrary.Instance.Sprite("icon_beacon"), Word = content.Faction.YardSold, Ink = Skin.BrassLight }),
                    GlowOff, () => "Once a visit. Costs no time.");
        }

        /// <summary>Repair a ship. Made whole, its row is stamped; with the scrap short, the row stays and says what is still missing.</summary>
        void Repair(int ship, string key, Sprite icon)
        {
            var s = run.Ships[ship];
            bool whole = (s.MaxHull - s.Hull) * RunRules.RepairCostPerHull(run, content) <= run.Scrap;
            Purchase(key, () => RunRules.Repair(run, content, ship), !whole ? null : (Func<Sold>)(() =>
                new Sold { Title = s.Name, Line = $"Hull {s.Hull} of {s.MaxHull}", Icon = icon, Word = content.Faction.YardMended, Ink = Skin.Good }));
        }
    }
}
