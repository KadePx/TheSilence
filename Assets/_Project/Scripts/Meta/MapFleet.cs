using System;
using System.Collections.Generic;
using System.Linq;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>
    /// The fleet screen's list view on a field run (the hangar, <see cref="ShowFleet"/>, is the default): each ship with a row per hardpoint (size, icon, what it does, its mark), the
    /// hold of what no ship carries, and the fleet's orders. Click something in the hold, then a lit hardpoint, to fit
    /// it; click a fitted weapon to move it; "To hold" takes it off. Every change is a <see cref="Fleet"/> call.
    /// </summary>
    public sealed partial class MapScreen
    {
        /// <summary>The item picked up to fit somewhere, or -1.</summary>
        int fleetPick = -1;
        /// <summary>The ship whose hardpoints are shown.</summary>
        int fleetShip;

        const float FleetDialogW = 1880, FleetDialogH = 1040, RowH = 72, TabsX = 32, TabW = 300, ShipX = 344, ShipsW = 952, HoldX = 1312, HoldW = 536, ArtW = 230, RowX = 258;

        /// <summary>The fleet as a list of rows, one per hardpoint: the older view, kept behind "List view" in the hangar.</summary>
        void ShowFleetList()
        {
            var d = OpenDialog(FleetDialogW, FleetDialogH, 0.8f);
            Ui.Btn(d, "Hangar", 1514, 26, 160, 48, () => { fleetList = false; ShowFleet(); }, 16);
            // Escape puts down what is picked up, then closes
            d.gameObject.AddComponent<FleetBay>().Escape = () => { if (fleetPick >= 0) { fleetPick = -1; ShowFleet(); } else Refresh(); };
            Ui.Heading(d, "Fleet", 32, 36, 24, 600, 36);
            var picked = fleetPick >= 0 ? Fleet.Item(run, fleetPick) : null;
            if (picked == null) fleetPick = -1;
            string hint = picked != null
                ? $"Fitting {Fleet.Ability(picked).Name}, a {Fleet.SizeName(Fleet.SizeOf(picked.Card)).ToLowerInvariant()} {(Fleet.SizeOf(picked.Card) == Fleet.System ? "system" : "weapon")}: click a lit hardpoint, or click it again to keep it where it is."
                : "Click a weapon, then a lit hardpoint, to move it. Hover a size for what fits.";
            Ui.Body(d, hint, 16, 38, 66, 1500, 40, TextAlignmentOptions.TopLeft, picked != null ? Skin.BrassLight : Skin.Dim);
            if (!string.IsNullOrEmpty(notice)) Ui.Body(d, notice, 16, 38, 108, 1500, 20, TextAlignmentOptions.TopLeft, Skin.Bad);
            Ui.Btn(d, "Close", 1690, 26, 150, 48, () => { fleetPick = -1; Refresh(); }, 16);

            // the ships down the left, the one picked on the right of them
            if (fleetShip < 0 || fleetShip >= run.Ships.Count) fleetShip = 0;
            Ui.Stamp(d, $"Fleet - {RunRules.LiveShips(run)} of {RunRules.FleetCap(run, content)} ships", 12, TabsX, 136, TabW, 16, TextAlignmentOptions.Left, Skin.Brass);
            for (int s = 0; s < run.Ships.Count; s++) ShipTab(d, s, 158 + s * 92, picked);
            ShipBlock(d, fleetShip, 136, picked);

            // the hold, and the orders the fleet carries
            Ui.Stamp(d, $"In the hold - {Fleet.Loose(run).Count}", 12, HoldX, 136, HoldW, 16);
            float hy = 158;
            var loose = Fleet.Loose(run);
            if (loose.Count == 0) Ui.Body(d, "Empty. Salvage that no ship has room for waits here.", 16, HoldX, hy + 4, HoldW, 40, TextAlignmentOptions.TopLeft, Skin.Faint);
            foreach (var item in loose)
            {
                var it = item;
                var row = ItemRow(d, it, HoldX, hy, HoldW, Fleet.SizeOf(it.Card), it.Id == fleetPick, false, false);
                Clickable(row, () => { fleetPick = fleetPick == it.Id ? -1 : it.Id; ShowFleet(); });
                hy += RowH + 6;
            }
            hy += 20;
            var orders = run.Deck.Select(c => c.Card).Distinct().Select(PaperCards.Get).Where(x => !x.IsJunk).Select(FieldBattle.Order).Where(o => o != null).ToList();
            Ui.Stamp(d, $"Fleet orders - {orders.Count}", 12, HoldX, hy, HoldW, 16);
            hy += 22;
            Ui.Body(d, "Every order is ready each turn, paid with command, and rests after use. Concentrate Fire, Hold the Line, Rally and Emergency Burn are always there.", 16, HoldX, hy, HoldW, 44, TextAlignmentOptions.TopLeft, Skin.Dim);
            hy += 50;
            foreach (var o in orders)
            {
                var well = Ui.Well(d, "Order " + o.Name, HoldX, hy, HoldW, 40);
                Ui.Label(well.transform, o.Name.ToUpperInvariant(), Skin.Stencil, 12, Skin.Text, 14, 12, 300, 18);
                Ui.Number(well.transform, $"{o.Cost} COMMAND", 12, HoldW - 110, 13, 96, 16, TextAlignmentOptions.Right, Skin.Brass);
                Tip.On(well, o.Name, o.Text);
                hy += 46;
            }
        }

        /// <summary>A ship in the list on the left: its name, class and hull; lit when it has room for what is picked up.</summary>
        void ShipTab(RectTransform d, int s, float y, ItemState picked)
        {
            var ship = run.Ships[s];
            var hull = Fleet.HullOf(content, ship);
            var tab = Ui.Well(d, "Tab " + ship.Name, TabsX, y, TabW, 84);
            if (s == fleetShip) Ui.Accent(tab, Skin.BrassLight);
            var t = tab.transform;
            int rank = Veterancy.Rank(content, ship);
            Ui.Label(t, ship.Name.ToUpperInvariant(), Skin.Stencil, 12, ship.Alive ? Skin.Text : Skin.Dim, 14, 12, TabW - (rank > 1 ? 160 : 28), 18);
            if (rank > 1 && ship.Alive)
            {
                Ui.Stamp(t, $"Veteran {Veterancy.Numeral(rank)}", 12, TabW - 150, 14, 106, 14, TextAlignmentOptions.Right, Skin.Hex(Gloss.Command));
                Insignia.Draw(t, run.Faction, rank, TabW - 38, 8);
            }
            Ui.Stamp(t, s == 0 ? $"Flagship - {hull.Class}" : hull.Class, 12, 14, 34, TabW - 28, 14);
            if (ship.Alive)
            {
                Ui.Bar(t, "Hull", 14, 56, 190, 16, ship.MaxHull > 0 ? (float)ship.Hull / ship.MaxHull : 0f, Skin.Good);
                Ui.Number(t, $"{ship.Hull}/{ship.MaxHull}", 12, 212, 58, 80, 14, TextAlignmentOptions.Left, Skin.Good);
                bool room = picked != null && Enumerable.Range(0, hull.Hardpoints.Count).Any(k => k < ship.Fit.Count && ship.Fit[k] != picked.Id && Fleet.Fits(Fleet.SizeOf(picked.Card), hull.Hardpoints[k]));
                if (room) Ui.Stamp(t, "Fits here", 12, TabW - 120, 34, 106, 14, TextAlignmentOptions.Right, Skin.Cyan);
            }
            else Ui.Stamp(t, "Lost", 12, 14, 58, 100, 14, TextAlignmentOptions.Left, Skin.Bad);
            int index = s;
            Clickable(tab, () => { fleetShip = index; ShowFleet(); });
        }

        /// <summary>One ship: its picture, name, hull and class, and a row for each hardpoint. Returns the y below it.</summary>
        float ShipBlock(RectTransform d, int s, float y, ItemState picked)
        {
            var ship = run.Ships[s];
            var hull = Fleet.HullOf(content, ship);
            float h = Mathf.Max(52 + hull.Hardpoints.Count * (RowH + 4), 340);
            var plate = Ui.Plate(d, "Ship " + ship.Name, ShipX, y, ShipsW, h);
            var t = plate.transform;
            string art = "iso_" + FieldBattle.HullArt(hull) + "_east";
            var sprite = ArtLibrary.Instance.Sprite(art);
            // the ship as large as its column allows, and under it what the hull itself brings
            bool big = sprite != null && sprite.rect.width * 2 <= ArtW && sprite.rect.height * 2 <= h - 120;
            var pic = Ui.Art(t, art, 14, 52, big ? 2f : 1f);
            if (pic.enabled)
            {
                var size = pic.rectTransform.sizeDelta;
                pic.rectTransform.anchoredPosition = new Vector2(Mathf.Round(14 + (ArtW - size.x) / 2f), -Mathf.Round(52 + Mathf.Max(0, (h - 110 - size.y) / 2f)));
                if (!ship.Alive) pic.color = new Color(0.35f, 0.35f, 0.35f, 1f);
            }
            var spec = UnitLibrary.Get(ship.Unit);
            int speed = hull.Speed > 0 ? hull.Speed : spec.MaxSpeed * 2;
            if (ship.Alive)
            {
                int rank = Veterancy.Rank(content, ship);
                string perks = ship.Perks.Count == 0 ? "" : ": " + string.Join(", ", ship.Perks.Select(id => Veterancy.Perk(id).Name));
                var vet = Ui.Stamp(t, $"Veteran {Veterancy.Numeral(rank)}{perks}", 12, 18, h - 74, ArtW, 14, TextAlignmentOptions.Left, Skin.Hex(Gloss.Command));
                Tip.On(vet, $"Veteran {Veterancy.Numeral(rank)}", () => VeteranText(ship));
            }
            Ui.Stamp(t, $"Shields {spec.Shields}   Speed {speed}", 12, 18, h - 54, ArtW, 14, TextAlignmentOptions.Left, Skin.Dim);
            Ui.Stamp(t, $"Armor {spec.Armor[0]} fore, {spec.Armor[1]} sides, {spec.Armor[2]} aft", 12, 18, h - 34, ArtW, 14, TextAlignmentOptions.Left, Skin.Dim);
            Ui.Heading(t, ship.Name, 24, 18, 12, 520, 30);
            Ui.Stamp(t, $"{hull.Class} - {hull.Name}", 12, 18 + Mathf.Min(320, ship.Name.Length * 16 + 30), 20, 300, 16);
            if (ship.Alive)
            {
                Ui.Bar(t, "Hull", ShipsW - 330, 18, 220, 18, ship.MaxHull > 0 ? (float)ship.Hull / ship.MaxHull : 0f, Skin.Good);
                Ui.Number(t, $"{ship.Hull}/{ship.MaxHull}", 12, ShipsW - 100, 20, 80, 16, TextAlignmentOptions.Left, Skin.Good);
            }
            else Ui.Stamp(t, "Lost", 12, ShipsW - 120, 20, 100, 16, TextAlignmentOptions.Right, Skin.Bad);

            for (int k = 0; k < hull.Hardpoints.Count; k++)
            {
                int socket = k;
                string size = hull.Hardpoints[k];
                int id = k < ship.Fit.Count ? ship.Fit[k] : -1;
                var item = id >= 0 ? Fleet.Item(run, id) : null;
                bool lit = picked != null && ship.Alive && Fleet.Fits(Fleet.SizeOf(picked.Card), size) && picked.Id != id;
                float ry = 52 + k * (RowH + 4);
                var row = item != null
                    ? ItemRow(t, item, RowX, ry, ShipsW - RowX - 18, size, item.Id == fleetPick, lit, ship.Alive)
                    : EmptyRow(t, RowX, ry, ShipsW - RowX - 18, size, lit);
                if (!ship.Alive) continue;
                Clickable(row, () =>
                {
                    if (fleetPick >= 0)
                    {
                        if (fleetPick == id) { fleetPick = -1; ShowFleet(); return; }
                        string err = Fleet.Mount(run, content, fleetPick, s, socket);
                        fleetPick = -1;
                        Commit(err);
                        ShowFleet();
                    }
                    else if (id >= 0) { fleetPick = id; ShowFleet(); }
                });
                if (item != null)
                    Ui.Btn(row.transform, "To hold", ShipsW - RowX - 18 - 128, 20, 112, 32, () =>
                    {
                        fleetPick = -1;
                        Commit(Fleet.Unmount(run, s, socket));
                        ShowFleet();
                    }, 12);
            }
            return y + h;
        }

        /// <summary>A row for a weapon or system: size, icon, name, what it does, its mark.</summary>
        Image ItemRow(Transform parent, ItemState item, float x, float y, float w, string socket, bool picked, bool lit, bool withHold)
        {
            var a = Fleet.Ability(item);
            var well = Ui.Well(parent, "Item " + item.Card, x, y, w, RowH);
            if (picked || lit) Ui.Accent(well, picked ? Skin.BrassLight : Skin.Alpha(Skin.Cyan, 1f));
            var t = well.transform;
            SizeChip(t, socket, 10, 22);
            var icon = Ui.Art(t, Skin.CardArt(a.Art), 52, 4);
            if (!icon.enabled) Ui.Fill(t, "Icon", 52, 4, 64, 64, Skin.Steel);
            Ui.Label(t, a.Name.ToUpperInvariant(), Skin.Stencil, 12, Skin.Text, 128, 10, 360, 18);
            Ui.Stamp(t, a.Kind == OpenKind.Fire || a.Kind == OpenKind.Mine ? "Weapon" : a.Kind == OpenKind.Launch ? "Hangar" : "System", 12, 128 + Mathf.Min(360, a.Name.Length * 11 + 18), 11, 120, 14);
            float textW = w - 128 - (withHold ? 270 : 140);
            var body = Ui.Body(t, a.Text, 12, 128, 34, textW, 32, TextAlignmentOptions.TopLeft, Skin.Dim);
            body.overflowMode = TextOverflowModes.Ellipsis;
            body.textWrappingMode = TextWrappingModes.Normal;
            float px = w - (withHold ? 266 : 126);
            Ui.Stamp(t, Fleet.Mark(item), 12, px, 14, 110, 14, TextAlignmentOptions.Left, item.Upgrades.Count > 0 ? Skin.Brass : Skin.Faint);
            for (int i = 0; i < Fleet.MaxUpgrades; i++)
                Ui.Fill(t, "Pip", px + i * 16, 36, 12, 12, i < item.Upgrades.Count ? Skin.Brass : Skin.Faint);
            if (lit) Ui.Stamp(t, "Swap here", 12, px - 120, 50, 110, 14, TextAlignmentOptions.Right, Skin.Cyan);
            string marks = item.Upgrades.Count == 0 ? "No upgrades yet." : "Upgrades: " + string.Join(", ", item.Upgrades) + ".";
            Tip.On(well, $"{a.Name} - {Fleet.Mark(item)}", $"{a.Text}\n\n{Fleet.SizeName(Fleet.SizeOf(item.Card))} {(Fleet.SizeOf(item.Card) == Fleet.System ? "system" : "weapon")}. {marks} Up to Mk III; buy upgrades at shipyards or take them from salvage.");
            return well;
        }

        Image EmptyRow(Transform parent, float x, float y, float w, string socket, bool lit)
        {
            var well = Ui.Well(parent, "Empty", x, y, w, RowH);
            if (lit) Ui.Accent(well, Skin.Alpha(Skin.Cyan, 1f));
            else if (!Ui.GlassMode) well.color = new Color(0.7f, 0.7f, 0.7f, 1f);
            SizeChip(well.transform, socket, 10, 22);
            Ui.Body(well.transform, (socket == Fleet.System ? "Empty system hardpoint" : $"Empty {Fleet.SizeName(socket).ToLowerInvariant()} weapon hardpoint") + (lit ? " - click to fit here" : ""), 16, 128, 26, w - 160, 24,
                TextAlignmentOptions.TopLeft, lit ? Skin.Cyan : Skin.Faint);
            return well;
        }

        static void SizeChip(Transform parent, string size, float x, float y)
        {
            var chip = Ui.Img(parent, "Size", Skin.Chip, x, y, 32, 28, Color.white, true);
            Ui.Label(chip.transform, size, Skin.Heading, 16, Skin.BrassLight, 0, 3, 32, 20, TextAlignmentOptions.Center);
            Tip.On(chip, Fleet.SizeName(size) + " hardpoint", size == Fleet.System ? "Takes a system: shields, a radiator, repairs, flak." : size == Fleet.Large ? "Takes a weapon of any size." : size == Fleet.Medium ? "Takes a small or medium weapon." : "Takes a small weapon.");
        }

        static void Clickable(Image img, Action onClick)
        {
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { Sfx.Play("sfx_click"); onClick(); });
        }
    }
}
