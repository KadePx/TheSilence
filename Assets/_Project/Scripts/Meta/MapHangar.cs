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
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>
    /// The fleet screen on a field run, as a hangar: the picked ship drawn large on a holo floor, its weapons placed
    /// round it by the arc they fire into (fore at the nose, broadsides at the flanks, aft at the stern), its systems
    /// and bays down the left, the hold on the right and the fleet's berths along the bottom. Drag a weapon onto a lit
    /// hardpoint to fit it, or onto the hold to take it off; clicking works too. Drag the ship to turn it. Hover a weapon
    /// to see its arc and reach on the floor. Every change is a <see cref="Fleet"/> call. The old list is "List view".
    /// </summary>
    public sealed partial class MapScreen
    {
        /// <summary>The way the hangar ship faces on screen, in 16 steps of 22.5 degrees clockwise from nose-right.</summary>
        int bayFacing = 1;
        /// <summary>The hardpoint just fitted: it flashes and the ship rocks once when the screen is built again.</summary>
        int fittedShip = -1, fittedSocket = -1;
        int stowedItem = -1;
        /// <summary>Show the old list of rows instead of the hangar.</summary>
        bool fleetList;
        /// <summary>One side of the ship carries more cards than fit in a row: the ship draws at 2x to leave room for two.</summary>
        bool bayCrowded;

        const float SideX = 32, SideW = 290, BayL = 342, BayR = 1352, BayCx = 847, BayCy = 470, RingX = 360, RingY = 232,
            CardW = 300, CardH = 64, RingTop = 176, RingBottom = BerthY - 30, BayHoldX = 1372, BayHoldW = 476, BerthY = 830, BerthH = 186, Tile = 84;
        // the field's isometric floor (as OpenScreen draws it): one plane unit along x or y, in screen steps
        /// <summary>Cards in one row above or below the ship.</summary>
        const int RowCards = 3;
        const float IsoKX = 1.1f * 0.7071f, IsoKY = 0.55f * 0.7071f;

        static readonly string[] Facing16 = { "east", "east_south_east", "south_east", "south_south_east", "south", "south_south_west", "south_west", "west_south_west",
            "west", "west_north_west", "north_west", "north_north_west", "north", "north_north_east", "north_east", "east_north_east" };

        sealed class BayTarget
        {
            public RectTransform Rt;
            public Image Lit, Picked, Flash, Hot;
            /// <summary>0 a hardpoint, 1 the hold, 2 a berth.</summary>
            public int Kind;
            public int Ship = -1, Socket = -1, Item = -1;
            public string Size;
            /// <summary>Hardpoints on the ring: 0 fore, 1 starboard, 2 port, 3 aft. -1: listed down the left.</summary>
            public int Group = -1;
            public OpenCard Ability;
        }

        readonly List<BayTarget> bayTargets = new List<BayTarget>();
        FleetBay bay;
        RectTransform bayDialog;
        Image bayShip;
        ShapeGraphic bayFloor;
        TextMeshProUGUI bayHint;
        RectTransform comparison;
        ItemState comparing;
        int comparedSocket;
        BayTarget bayHover;
        Image dragGhost;
        Image looseSelection;
        float turnDrag;

        void ShowFleet()
        {
            fleetList = false; // the list view is folded into this screen (what the ship can do is on the right)
            var d = OpenDialog(FleetDialogW, FleetDialogH, 0.8f);
            bayDialog = d;
            bayTargets.Clear();
            bayCrowded = false;
            bayHover = null;
            comparison = null;
            comparing = null;
            comparedSocket = -2;
            dragGhost = null;
            looseSelection = null;
            bay = d.gameObject.AddComponent<FleetBay>();
            bay.Draw = DrawBayFloor;
            bay.Escape = FleetEscape;

            var picked = fleetPick >= 0 ? Fleet.Item(run, fleetPick) : null;
            if (picked == null) fleetPick = -1;
            if (fleetShip < 0 || fleetShip >= run.Ships.Count) fleetShip = 0;
            var ship = run.Ships[fleetShip];
            var hull = Fleet.HullOf(content, ship);

            Ui.Heading(d, "Fleet", 32, 36, 24, 600, 36);
            bayHint = Ui.Body(d, BayHintText(picked), 16, 38, 66, 1300, 24, TextAlignmentOptions.TopLeft, picked != null ? Skin.BrassLight : Skin.Dim);
            if (!string.IsNullOrEmpty(notice)) Ui.Body(d, notice, 16, 38, 90, 1300, 20, TextAlignmentOptions.TopLeft, Skin.Bad);
            Ui.Btn(d, "Close", 1690, 26, 150, 48, () => { fleetPick = -1; Refresh(); }, 16);

            // the floor, then the ship over it, then whatever sits on top
            bayFloor = ShapeGraphic.Create(d, "Floor");
            bayShip = Ui.Img(d, "Ship", null, 0, 0, 8, 8);
            SetBayShip(hull, ship.Alive);
            var turn = Ui.Img(d, "Turn", Skin.Pixel, BayCx - 200, BayCy - 200, 400, 400, new Color(0, 0, 0, 0));
            turn.raycastTarget = true;
            var th = turn.gameObject.AddComponent<FleetHandle>();
            th.Drag = e =>
            {
                turnDrag += e.delta.x / Ui.Scale;
                while (Mathf.Abs(turnDrag) >= 36f)
                {
                    int step = turnDrag > 0 ? 1 : -1;
                    turnDrag -= step * 36f;
                    bayFacing = (bayFacing + step + 16) % 16;
                    SetBayShip(hull, ship.Alive);
                    LayoutRing(false);
                }
            };
            Tip.On(turn, ship.Name, "Drag the ship to turn it. Its weapons move round it to the side they fire from.");

            // the ship's name and hull over the bay
            Ui.Heading(d, ship.Name, 24, BayL, 112, 520, 30);
            Ui.Stamp(d, (fleetShip == 0 ? "Flagship - " : "") + $"{hull.Class} - {hull.Name}", 12, BayL, 144, 600, 16);
            if (ship.Alive)
            {
                Ui.Bar(d, "Hull", BayR - 300, 116, 220, 18, ship.MaxHull > 0 ? (float)ship.Hull / ship.MaxHull : 0f, Skin.Good);
                Ui.Number(d, $"{ship.Hull}/{ship.MaxHull}", 12, BayR - 70, 118, 80, 16, TextAlignmentOptions.Left, Skin.Good);
                // its rank under the hull, the crew perks it has earned beside them
                string rank = $"Veteran {Veterancy.Numeral(Veterancy.Rank(content, ship))}";
                float rankX = Insignia.Draw(d, run.Faction, Veterancy.Rank(content, ship), BayR - 300, 140) != null ? BayR - 268 : BayR - 300;
                Tip.On(Ui.Label(d, rank.ToUpperInvariant(), Skin.Stencil, 12, Skin.Hex(Gloss.Command), rankX, 144, 190, 18, TextAlignmentOptions.Left), rank, () => VeteranText(ship)); // a plain label: a Stamp would show the glossary's Veteran
                for (int i = 0; i < ship.Perks.Count; i++)
                {
                    var perk = Veterancy.Perk(ship.Perks[i]);
                    Tip.On(Ui.Art(d, "perk_" + perk.Id, BayR - 300 - 56 * (ship.Perks.Count - i), 114), perk.Name, perk.Text);
                }
            }
            else Ui.Stamp(d, "Lost", 12, BayR - 120, 118, 100, 16, TextAlignmentOptions.Right, Skin.Bad);

            BayStats(d, ship, hull);
            BaySockets(d, ship, hull);
            BayHold(d);
            BayBerths(d);
            LayoutRing(true);
            Relight(fleetPick);

            if (fittedShip == fleetShip && fittedSocket >= 0)
            {
                var hit = bayTargets.FirstOrDefault(b => b.Kind == 0 && b.Ship == fittedShip && b.Socket == fittedSocket);
                if (hit != null)
                {
                    EquipmentMotion.Mount(hit.Rt, false);
                    if (!SettingsPanel.ReduceMotion && SettingsPanel.Flash) bay.Flash(hit.Flash);
                    if (!SettingsPanel.ReduceMotion && SettingsPanel.Shake) bay.Kick();
                }
            }
            fittedShip = fittedSocket = stowedItem = -1;
        }

        string BayHintText(ItemState picked)
        {
            if (picked == null) return "Drag a weapon onto a lit hardpoint to fit it, or onto the hold to take it off. Drag the ship to turn it.";
            var a = Fleet.Ability(picked);
            if (Fleet.Where(run, picked.Id).ship < 0)
            {
                if (Fleet.Places(run, content, picked.Card).Count == 0) return $"{a.Name} is in the hold. No living ship has a compatible slot.";
                return $"{a.Name} selected. Hover a lit slot to compare. Click it or drag onto it to fit. The old item returns to the hold.";
            }
            bool system = Fleet.SizeOf(picked.Card) == Fleet.System;
            return $"Fitting {a.Name}, a {Fleet.SizeName(Fleet.SizeOf(picked.Card)).ToLowerInvariant()} {(system ? "system" : "weapon")}: drop it on a lit hardpoint" + (Fitted(picked.Id).ship >= 0 ? ", or on the hold to take it off." : ".");
        }

        // ---------------------------------------------------------------- the ship

        void SetBayShip(HullDef hull, bool alive)
        {
            string art = FieldBattle.HullArt(hull);
            var s = ArtLibrary.Instance.Sprite($"iso_{art}_{Facing16[bayFacing]}");
            if (s == null && bayFacing % 2 == 1) s = ArtLibrary.Instance.Sprite($"iso_{art}_{Facing16[(bayFacing + 15) % 16]}");
            bayShip.sprite = s;
            bayShip.enabled = s != null;
            if (s == null) return;
            // a whole-number scale only, so the hangar ship keeps the same square pixels as everywhere else
            float k = !bayCrowded && s.rect.height * 3 <= 420 && s.rect.width * 3 <= 440 ? 3 : 2;
            float w = s.rect.width * k, h = s.rect.height * k;
            Ui.Place(bayShip.rectTransform, Mathf.Round(BayCx - w / 2f), Mathf.Round(BayCy - 6 - h / 2f), w, h);
            bayShip.color = alive ? Color.white : new Color(0.35f, 0.35f, 0.35f, 1f);
            if (bay != null) bay.SetShip(bayShip.rectTransform);
        }

        void BayStats(RectTransform d, ShipState ship, HullDef hull)
        {
            var spec = UnitLibrary.Get(ship.Unit);
            int speed = hull.Speed > 0 ? hull.Speed : spec.MaxSpeed * 2;
            float y = 118;
            var sh = Ui.Stamp(d, "Shields", 12, SideX, y, 90, 16, TextAlignmentOptions.Left, Skin.Cyan);
            for (int i = 0; i < spec.Shields; i++) Ui.Fill(d, "Pip", SideX + 92 + i * 18, y + 1, 12, 12, Skin.Cyan);
            Tip.On(sh, "Shields", $"{spec.Shields} on each side. They take damage before armor and hull; each side gets 1 back a turn.");
            y += 26;
            var sp = Ui.Stamp(d, $"Speed {speed}", 12, SideX, y, 200, 16, TextAlignmentOptions.Left, Skin.Text);
            Tip.On(sp, "Speed", "Spans the ship can move each turn: the size of its move ring.");
            y += 26;
            var ar = Ui.Stamp(d, $"Armor  fore {spec.Armor[0]}  sides {spec.Armor[1]}  aft {spec.Armor[2]}", 12, SideX, y, SideW, 16, TextAlignmentOptions.Left, Skin.Text);
            Tip.On(ar, "Armor", "Takes that much off every hit past the shields, on the side hit. Lances ignore it. Keep the strong side toward the guns.");
        }

        // ---------------------------------------------------------------- hardpoints

        void BaySockets(RectTransform d, ShipState ship, HullDef hull)
        {
            Ui.Stamp(d, "Systems, bays and spare hardpoints", 12, SideX, 214, SideW, 16, TextAlignmentOptions.Left, Skin.Brass);
            float listY = 236;
            int sides = 0;
            for (int k = 0; k < hull.Hardpoints.Count; k++)
            {
                int socket = k;
                string size = hull.Hardpoints[k];
                int id = k < ship.Fit.Count ? ship.Fit[k] : -1;
                var item = id >= 0 ? Fleet.Item(run, id) : null;
                var a = item != null ? Fleet.Ability(item) : null;
                int group = ArcGroup(a);
                if (group == 1 && sides++ % 2 == 1) group = 2;
                var b = new BayTarget { Kind = 0, Ship = fleetShip, Socket = socket, Item = item != null ? item.Id : -1, Size = size, Group = group, Ability = a };
                float x = SideX, y = listY;
                if (group < 0) listY += CardH + 8;
                b.Rt = SocketCard(d, b, item, x, y, ship.Alive);
                bayTargets.Add(b);
            }
            bayCrowded = Enumerable.Range(0, 4).Any(g => bayTargets.Count(b => b.Kind == 0 && b.Group == g) > RowCards);
            if (bayCrowded) SetBayShip(hull, ship.Alive);
        }

        /// <summary>Which side of the ship a weapon fires from: 0 fore, 1 the broadsides, 3 aft; -1 for systems, bays and missiles (any arc).</summary>
        static int ArcGroup(OpenCard a)
        {
            if (a == null) return -1;
            var w = a.Weapon;
            if (a.Kind == OpenKind.Mine || (w != null && w.Mine)) return 3;
            if (w == null || w.Missile || a.Kind != OpenKind.Fire) return -1;
            if (w.Fore) return 0;
            if (w.Sides) return 1;
            if (w.Aft) return 3;
            return -1;
        }

        static string Brief(OpenCard a)
        {
            var w = a.Weapon;
            if (w == null) return a.Kind == OpenKind.Launch ? "Hangar" : "System";
            string dmg = w.NoDamage ? "" : w.DamageText + ", "; // the line is short: one that does no damage says only where it reaches
            if (w.Missile) return dmg + "any arc";
            if (w.Mine) return dmg + "laid astern";
            return dmg + $"range {w.Range / 1000f:0.#}";
        }

        RectTransform SocketCard(RectTransform d, BayTarget b, ItemState item, float x, float y, bool alive)
        {
            var well = Ui.Well(d, item != null ? "Socket " + item.Card : "Empty", x, y, CardW, CardH);
            well.raycastTarget = true;
            var t = well.transform;
            SizeChip(t, b.Size, 8, 18);
            Image source = null;
            if (item != null)
            {
                var a = b.Ability;
                var icon = Ui.Art(t, Skin.CardArt(a.Art), 46, 0);
                source = icon.enabled ? icon : Ui.Fill(t, "Icon", 46, 0, 64, 64, Skin.Steel);
                // the box must be as tall as the glyphs, or Ellipsis hides the whole name
                var name = Ui.Label(t, a.Name.ToUpperInvariant(), Skin.Stencil, 12, Skin.Text, 116, 12, CardW - 124, 18);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.overflowMode = TextOverflowModes.Ellipsis;
                var brief = Ui.Stamp(t, Brief(a), 12, 116, 36, CardW - 172, 14, TextAlignmentOptions.Left, Skin.Dim);
                brief.textWrappingMode = TextWrappingModes.NoWrap;
                for (int i = 0; i < Fleet.MaxUpgrades; i++)
                    Ui.Fill(t, "Pip", CardW - 56 + i * 14, 38, 10, 10, i < item.Upgrades.Count ? Skin.Brass : Skin.Faint);
                string marks = item.Upgrades.Count == 0 ? "No upgrades yet." : "Upgrades: " + string.Join(", ", item.Upgrades) + ".";
                var fw = a.Weapon;
                string fires = fw == null ? "" : fw.Missile ? "Fires missiles into any arc.\n\n" : fw.Mine ? "Lays mines astern.\n\n" : $"Fires into the {fw.ArcText}, range {fw.Range / 1000f:0.#}: the red on the floor.\n\n";
                Tip.On(well, $"{a.Name} - {Fleet.Mark(item)}", $"{fires}{a.Text}\n\n{Fleet.SizeName(Fleet.SizeOf(item.Card))} {(Fleet.SizeOf(item.Card) == Fleet.System ? "system" : "weapon")}. {marks} Up to Mk III; buy upgrades at shipyards or take them from salvage.");
            }
            else
            {
                if (!Ui.GlassMode) well.color = new Color(0.7f, 0.7f, 0.7f, 1f);
                Ui.Body(t, b.Size == Fleet.System ? "Empty system bay" : $"Empty {Fleet.SizeName(b.Size).ToLowerInvariant()} hardpoint", 16, 50, 22, CardW - 58, 20, TextAlignmentOptions.TopLeft, Skin.Faint);
            }
            b.Lit = Frame(t, CardW, CardH, Skin.Cyan);
            b.Picked = Frame(t, CardW, CardH, Skin.BrassLight);
            b.Hot = Frame(t, CardW, CardH, Color.white);
            b.Flash =Ui.Fill(t, "Flash", 0, 0, CardW, CardH, new Color(1, 1, 1, 0));
            b.Flash.enabled = false;
            if (!alive) return well.rectTransform;

            var h = well.gameObject.AddComponent<FleetHandle>();
            if (fleetPick < 0 ? item != null : CanDrop(b, Fleet.Item(run, fleetPick)))
                ChoiceAudio.Watch(h);
            h.Enter = () => { bayHover = b; CompareSlot(b); bay.Dirty = true; };
            h.Exit = () => { if (bayHover == b) { bayHover = null; CompareSlot(null); bay.Dirty = true; } };
            h.Click = () =>
            {
                if (fleetPick >= 0)
                {
                    if (fleetPick == b.Item) { fleetPick = -1; ShowFleet(); return; }
                    FitItem(fleetPick, b.Ship, b.Socket);
                }
                else if (b.Item >= 0) { Sfx.Play("sfx_ui_lift"); fleetPick = b.Item; ShowFleet(); }
            };
            if (item != null) Draggable(h, item, source.rectTransform);
            return well.rectTransform;
        }

        static Image Frame(Transform parent, float w, float h, Color c)
        {
            var f = Ui.Img(parent, "Frame", Skin.Select, 0, 0, w, h, new Color(c.r, c.g, c.b, 1f), true);
            f.enabled = false;
            return f;
        }

        /// <summary>Put the weapons with an arc on the ring round the ship, each on the side it fires from as the ship now faces.</summary>
        void LayoutRing(bool snap)
        {
            float heading = PlaneHeading(bayFacing);
            for (int g = 0; g < 4; g++)
            {
                var members = bayTargets.Where(b => b.Kind == 0 && b.Group == g).ToList();
                if (members.Count == 0) continue;
                float s = ScreenAngle(heading + (g == 0 ? 0f : g == 1 ? 90f : g == 2 ? -90f : 180f)) * Mathf.Deg2Rad;
                var anchor = new Vector2(BayCx + Mathf.Cos(s) * RingX, BayCy + Mathf.Sin(s) * RingY);
                bool column = Mathf.Abs(Mathf.Cos(s)) >= 0.45f;
                var ray = new Vector2(Mathf.Cos(s), Mathf.Sin(s));
                var hullRect = bayShip.enabled ? new Rect(bayShip.rectTransform.anchoredPosition.x - 8, -bayShip.rectTransform.anchoredPosition.y - 8, bayShip.rectTransform.sizeDelta.x + 16, bayShip.rectTransform.sizeDelta.y + 16) : Rect.zero;
                // a row above or below the ship holds three cards; more wrap into a second row in the band between ship and edge
                int rows = column ? 1 : (members.Count + RowCards - 1) / RowCards;
                int perRow = column ? members.Count : (members.Count + rows - 1) / rows;
                bool top = Mathf.Sin(s) < 0f;
                for (int i = 0; i < members.Count; i++)
                {
                    Vector2 c;
                    if (column) c = anchor + new Vector2(0f, (i - (members.Count - 1) / 2f) * (CardH + 8));
                    else
                    {
                        int r = i / perRow, j = i % perRow, inRow = Mathf.Min(perRow, members.Count - r * perRow);
                        c = anchor + new Vector2((j - (inRow - 1) / 2f) * (CardW + 10), 0f);
                        if (rows > 1) c.y = top ? RingTop + CardH / 2f + r * (CardH + 8) : RingBottom - CardH / 2f - r * (CardH + 8);
                    }
                    // never over the ship: out along the ray until the card clears its picture
                    for (int step = 0; step < 40 && hullRect.Overlaps(new Rect(c.x - CardW / 2f, c.y - CardH / 2f, CardW, CardH)); step++) c += ray * 8f;
                    float x = Mathf.Round(Mathf.Clamp(c.x - CardW / 2f, BayL, BayR - CardW)), y = Mathf.Round(Mathf.Clamp(c.y - CardH / 2f, RingTop, RingBottom - CardH));
                    var at = new Vector2(x, -y);
                    bay.Targets[members[i].Rt] = at;
                    if (snap || SettingsPanel.ReduceMotion) members[i].Rt.anchoredPosition = at;
                }
            }
            bay.Dirty = true;
        }

        /// <summary>The way on the floor (plane degrees) that shows on screen as facing step f.</summary>
        static float PlaneHeading(int f)
        {
            float s = f * 22.5f * Mathf.Deg2Rad, X = Mathf.Cos(s), Y = Mathf.Sin(s);
            return Mathf.Atan2((Y / IsoKY - X / IsoKX) / 2f, (X / IsoKX + Y / IsoKY) / 2f) * Mathf.Rad2Deg;
        }

        static float ScreenAngle(float planeDegrees)
        {
            var v = Iso(PlaneDir(planeDegrees));
            return Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        }

        static Vector2 PlaneDir(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
        static Vector2 Iso(Vector2 p) => new Vector2((p.x - p.y) * IsoKX, (p.x + p.y) * IsoKY);

        // ---------------------------------------------------------------- the floor

        void DrawBayFloor()
        {
            if (bayFloor == null) return;
            var g = bayFloor;
            g.Clear();
            var c = new Vector2(BayCx, BayCy + 30);
            float heading = PlaneHeading(bayFacing);
            var ring = Skin.Alpha(Skin.Cyan, 0.14f);
            foreach (float r in new[] { 120f, 240f, 360f }) FloorRing(g, c, r, 0f, 360f, 2f, ring);
            g.Line(c + Iso(PlaneDir(heading)) * 120f, c + Iso(PlaneDir(heading)) * 360f, 2f, Skin.Alpha(Skin.BrassLight, 0.35f));

            // While comparing, project the selected weapon onto the prospective hardpoint.
            var w = comparing != null && (bayHover == null || CanDrop(bayHover, comparing))
                ? comparisonAbility?.Weapon : bayHover?.Ability?.Weapon;
            if (w != null)
            {
                float reach = w.Mine ? 90f : w.Missile ? 360f : Mathf.Clamp(w.Range / 16000f, 0.25f, 1f) * 360f;
                var spans = new List<(float a, float b)>();
                if (w.Missile) spans.Add((0f, 360f));
                else if (w.Mine) spans.Add((150f, 210f));
                else
                {
                    if (w.Fore) spans.Add((-30f, 30f));
                    if (w.Sides) { spans.Add((30f, 150f)); spans.Add((210f, 330f)); }
                    if (w.Aft) spans.Add((150f, 210f));
                }
                var fill = Skin.Alpha(Skin.Bad, 0.16f);
                var edge = Skin.Alpha(Skin.Bad, 0.7f);
                foreach (var (a0, a1) in spans)
                {
                    for (float t = a0; t < a1; t += 5f)
                    {
                        float t1 = Mathf.Min(a1, t + 5f);
                        g.Tri(c, c + Iso(PlaneDir(heading + t)) * reach, c + Iso(PlaneDir(heading + t1)) * reach, fill);
                    }
                    FloorRing(g, c, reach, heading + a0, heading + a1, 2f, edge);
                    if (a1 - a0 < 360f)
                    {
                        g.Line(c, c + Iso(PlaneDir(heading + a0)) * reach, 2f, edge);
                        g.Line(c, c + Iso(PlaneDir(heading + a1)) * reach, 2f, edge);
                    }
                }
            }

            // a line from each weapon on the ring to the hull it is mounted on
            var hullC = new Vector2(BayCx, BayCy - 6);
            foreach (var b in bayTargets)
            {
                if (b.Kind != 0 || b.Group < 0) continue;
                var p = b.Rt.anchoredPosition;
                var cc = new Vector2(p.x + CardW / 2f, -p.y + CardH / 2f);
                var dir = hullC - cc;
                if (dir.sqrMagnitude < 1f) continue;
                dir.Normalize();
                float ex = Mathf.Abs(dir.x) > 0.001f ? CardW / 2f / Mathf.Abs(dir.x) : 9999f, ey = Mathf.Abs(dir.y) > 0.001f ? CardH / 2f / Mathf.Abs(dir.y) : 9999f;
                var from = cc + dir * Mathf.Min(ex, ey);
                var to = hullC - new Vector2(dir.x * 120f, dir.y * 64f);
                bool hot = b == bayHover;
                var col = hot ? Skin.Alpha(Skin.BrassLight, 0.9f) : Skin.Alpha(Skin.Cyan, 0.4f);
                g.Line(from, to, 2f, col);
                g.Rect(Mathf.Round(to.x) - 3, Mathf.Round(to.y) - 3, 6, 6, col);
            }
        }

        static void FloorRing(ShapeGraphic g, Vector2 c, float r, float a0, float a1, float width, Color col)
        {
            for (float t = a0; t < a1; t += 5f)
            {
                float t1 = Mathf.Min(a1, t + 5f);
                g.Line(c + Iso(PlaneDir(t)) * r, c + Iso(PlaneDir(t1)) * r, width, col);
            }
        }

        // ---------------------------------------------------------------- the hold and the orders

        // Reserve room for a comparison even late in a run. The receipt opens the item's own page.
        const int HoldPageSize = 10;
        int holdPage;

        void BayHold(RectTransform d)
        {
            var all = Fleet.Loose(run);
            if (stowedItem >= 0) holdPage = all.FindIndex(i => i.Id == stowedItem) / HoldPageSize;
            int pages = Mathf.Max(1, (all.Count + HoldPageSize - 1) / HoldPageSize);
            holdPage = Mathf.Clamp(holdPage, 0, pages - 1);
            var loose = all.Skip(holdPage * HoldPageSize).Take(HoldPageSize).ToList();
            Ui.Stamp(d, $"In the hold - {all.Count}", 12, BayHoldX, 110, BayHoldW - 192, 18, TextAlignmentOptions.Left, Skin.Brass);
            if (pages > 1)
            {
                Ui.Btn(d, "Prev", BayHoldX + BayHoldW - 202, 92, 94, 38, () => { holdPage--; fleetPick = -1; ShowFleet(); }, 12).interactable = holdPage > 0;
                Ui.Btn(d, "Next", BayHoldX + BayHoldW - 98, 92, 94, 38, () => { holdPage++; fleetPick = -1; ShowFleet(); }, 12).interactable = holdPage + 1 < pages;
            }
            int perRow = (int)((BayHoldW - 16) / (Tile + 8));
            int rows = Mathf.Max(1, (loose.Count + perRow - 1) / perRow);
            float h = rows * (Tile + 8) + 16;
            var pane = Ui.Well(d, "Hold", BayHoldX, 134, BayHoldW, h);
            pane.raycastTarget = true;
            var hb = new BayTarget { Kind = 1, Rt = pane.rectTransform };
            hb.Lit = Frame(pane.transform, BayHoldW, h, Skin.Cyan);
            hb.Hot = Frame(pane.transform, BayHoldW, h, Color.white);
            bayTargets.Add(hb);
            var ph = pane.gameObject.AddComponent<FleetHandle>();
            if (fleetPick >= 0 && Fitted(fleetPick).ship >= 0) ChoiceAudio.Watch(ph);
            ph.Click = () => { if (fleetPick >= 0 && Fitted(fleetPick).ship >= 0) ToHold(fleetPick); };
            if (loose.Count == 0) Ui.Body(pane.transform, "Empty. Salvage no ship has room for waits here.", 16, 14, 14, BayHoldW - 28, 40, TextAlignmentOptions.TopLeft, Skin.Faint);
            for (int i = 0; i < loose.Count; i++)
            {
                var it = loose[i];
                var a = Fleet.Ability(it);
                var tile = Ui.Well(pane.transform, "Item " + it.Card, 8 + (i % perRow) * (Tile + 8), 8 + (i / perRow) * (Tile + 8), Tile, Tile);
                tile.raycastTarget = true;
                var icon = Ui.Art(tile.transform, Skin.CardArt(a.Art), 10, 4);
                if (!icon.enabled) icon = Ui.Fill(tile.transform, "Icon", 10, 4, 64, 64, Skin.Steel);
                SizeChip(tile.transform, Fleet.SizeOf(it.Card), Tile - 34, Tile - 30);
                if (it.Id == fleetPick)
                {
                    looseSelection = Frame(tile.transform, Tile, Tile, Skin.BrassLight);
                    looseSelection.enabled = true;
                }
                if (it.Id == stowedItem) EquipmentMotion.Mount(tile.rectTransform, true);
                Tip.On(tile, $"{a.Name} - {Fleet.Mark(it)}", $"{a.Text}\n\n{Fleet.SizeName(Fleet.SizeOf(it.Card))} {(Fleet.SizeOf(it.Card) == Fleet.System ? "system" : "weapon")}. Drag it onto a lit hardpoint to fit it.");
                var th = tile.gameObject.AddComponent<FleetHandle>();
                var item = it;
                ChoiceAudio.Watch(th);
                th.Click = () =>
                {
                    if (fleetPick == item.Id) fleetPick = -1;
                    else { Sfx.Play("sfx_ui_lift"); fleetPick = item.Id; }
                    ShowFleet();
                };
                Draggable(th, it, icon.rectTransform);
            }

            float y = 134 + h + 24;
            if (fleetPick >= 0 && loose.Any(i => i.Id == fleetPick))
            {
                comparing = Fleet.Item(run, fleetPick);
                comparisonAbility = Fleet.Ability(comparing);
                comparison = Ui.Box(d, "Comparison", BayHoldX, y, BayHoldW, BerthY - y - 12);
                CompareSlot(null);
                return;
            }
            var orders = run.Deck.Select(c => c.Card).Distinct().Select(PaperCards.Get).Where(x => !x.IsJunk).Select(FieldBattle.Order).Where(o => o != null).ToList();
            var os = Ui.Stamp(d, $"Fleet orders - {orders.Count}", 12, BayHoldX, y, BayHoldW, 16, TextAlignmentOptions.Left, Skin.Brass);
            Tip.On(os, "Fleet orders", "Every order is ready each turn, paid with command, and rests after use. Concentrate Fire, Hold the Line, Rally and Emergency Burn are always there.");
            y += 22;
            foreach (var o in orders)
            {
                if (y > BerthY - 70) break;
                var well = Ui.Well(d, "Order " + o.Name, BayHoldX, y, BayHoldW, 40);
                well.raycastTarget = true;
                Ui.Label(well.transform, o.Name.ToUpperInvariant(), Skin.Stencil, 12, Skin.Text, 14, 12, 300, 18);
                Ui.Number(well.transform, $"{o.Cost} COMMAND", 12, BayHoldW - 110, 13, 96, 16, TextAlignmentOptions.Right, Skin.Brass);
                Tip.On(well, o.Name, o.Text);
                y += 46;
            }

            // what the ship in the bay can do, in full: the list view's job, done here so there is one fleet screen
            var ship = run.Ships[fleetShip];
            if (!ship.Alive) return;
            y += 14;
            Ui.Stamp(d, $"{ship.Name} in battle", 12, BayHoldX, y, BayHoldW, 16, TextAlignmentOptions.Left, Skin.Brass);
            y += 24;
            foreach (int id in ship.Fit)
            {
                var item = id >= 0 ? Fleet.Item(run, id) : null;
                var a = item != null ? Fleet.Ability(item) : null;
                if (a == null) continue;
                var name = Ui.Label(d, a.Name.ToUpperInvariant() + $"  <color=#{ColorUtility.ToHtmlStringRGB(Skin.Dim)}>{Fleet.Mark(item)}</color>", Skin.Stencil, 12, item.Id == fleetPick ? Skin.BrassLight : Skin.Text, BayHoldX, y, BayHoldW, 16);
                var text = Ui.Rules(d, a.Text, 16, BayHoldX, y + 20, BayHoldW, 40, TextAlignmentOptions.TopLeft, Skin.Dim);
                float th = Ui.TextHeight(text);
                if (y + 20 + th > BerthY - 34) { Destroy(name.gameObject); Destroy(text.gameObject); break; }
                y += 20 + th + 12;
            }
        }

        OpenCard comparisonAbility;

        // A preview never calls Mount. Only the existing click and drag handlers can change a socket.
        void CompareSlot(BayTarget hover)
        {
            if (comparison == null || comparing == null) return;
            var slot = hover != null && hover.Kind == 0 && CanDrop(hover, comparing) ? hover :
                bayTargets.FirstOrDefault(b => b.Kind == 0 && CanDrop(b, comparing));
            int k = slot?.Socket ?? -1;
            if (comparedSocket == k) return;
            comparedSocket = k;
            Ui.Clear(comparison);
            float y = 0;
            void Line(string text, Color tone, bool title = false)
            {
                var t = title ? Ui.Heading(comparison, text, 16, 0, y, BayHoldW, 40, TextAlignmentOptions.TopLeft, tone)
                    : Ui.Label(comparison, text, Skin.Body, 16, tone, 0, y, BayHoldW, 40, TextAlignmentOptions.TopLeft);
                float h = Mathf.Ceil(t.GetPreferredValues(t.text, BayHoldW, 0).y);
                t.rectTransform.sizeDelta = new Vector2(BayHoldW, h);
                y += h + 10;
            }

            var a = comparisonAbility;
            Line($"In hold / {Fleet.SizeName(Fleet.SizeOf(comparing.Card))} slot", Skin.BrassLight);
            Line($"{a.Name} {Fleet.Mark(comparing)}", Skin.BrassLight, true);
            Line(EquipmentRules(a), Skin.Text);
            Ui.Fill(comparison, "Rule", 0, y + 2, BayHoldW, 2, Skin.Alpha(Skin.Cyan, 0.45f));
            y += 18;
            if (slot == null)
            {
                Line("No compatible slot on this ship. The item stays in the hold.", Skin.Dim);
                return;
            }
            Line($"{run.Ships[slot.Ship].Name} / slot {k + 1}", Skin.Cyan);
            var old = slot.Item >= 0 ? Fleet.Item(run, slot.Item) : null;
            if (old == null) { Line("Empty slot. Nothing is displaced.", Skin.Good); return; }
            var equipped = slot.Ability;
            Line($"{equipped.Name} {Fleet.Mark(old)}", Skin.Text, true);
            Line(EquipmentRules(equipped), Skin.Text);
            var changes = RewardImpact.Compare(equipped, a);
            if (changes.Count > 0) Line(string.Join("   /   ", changes.Take(3)), Skin.Cyan);
            Line($"Swap sends {equipped.Name} to the hold.", Skin.Text);
            if (equipped.ExpendCost > 0 && a.ExpendCost <= 0)
                Line("This slot loses Expend", Skin.Warn, true);
        }

        // ---------------------------------------------------------------- the berths

        void BayBerths(RectTransform d)
        {
            int cap = Mathf.Max(run.Ships.Count, RunRules.FleetCap(run, content));
            Ui.Stamp(d, $"Fleet - {RunRules.LiveShips(run)} of {RunRules.FleetCap(run, content)} ships", 12, SideX, BerthY - 22, 600, 16, TextAlignmentOptions.Left, Skin.Brass);
            float bw = Mathf.Min(300f, Mathf.Floor((FleetDialogW - 64 - (cap - 1) * 10) / cap));
            for (int s = 0; s < cap; s++)
            {
                float x = SideX + s * (bw + 10);
                if (s >= run.Ships.Count)
                {
                    var empty = Ui.Well(d, "Berth", x, BerthY, bw, BerthH);
                    if (!Ui.GlassMode) empty.color = new Color(0.6f, 0.6f, 0.6f, 1f);
                    Ui.Body(empty.transform, "Empty berth", 16, 0, BerthH / 2f - 10, bw, 20, TextAlignmentOptions.Top, Skin.Faint);
                    continue;
                }
                var ship = run.Ships[s];
                var hull = Fleet.HullOf(content, ship);
                var well = Ui.Well(d, "Berth " + ship.Name, x, BerthY, bw, BerthH);
                well.raycastTarget = true;
                var t = well.transform;
                var sprite = ArtLibrary.Instance.Sprite("iso_" + FieldBattle.HullArt(hull) + "_east");
                if (sprite != null)
                {
                    var pic = Ui.Img(t, "Ship", sprite, Mathf.Round((bw - sprite.rect.width) / 2f), Mathf.Round(62 - sprite.rect.height / 2f), sprite.rect.width, sprite.rect.height);
                    if (!ship.Alive) pic.color = new Color(0.3f, 0.3f, 0.3f, 1f);
                }
                if (s == 0) Ui.Stamp(t, "Flagship", 12, 10, 8, bw - 20, 14, TextAlignmentOptions.Left, Skin.Brass);
                var name = Ui.Label(t, ship.Name.ToUpperInvariant(), Skin.Stencil, 12, ship.Alive ? Skin.Text : Skin.Faint, 10, 114, bw - 20, 18);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.overflowMode = TextOverflowModes.Ellipsis;
                Ui.Stamp(t, hull.Class, 12, 10, 136, bw - 20, 14);
                if (ship.Alive) Insignia.Draw(t, run.Faction, Veterancy.Rank(content, ship), bw - 36, 8);
                if (ship.Alive)
                {
                    Ui.Bar(t, "Hull", 10, 158, bw - 90, 16, ship.MaxHull > 0 ? (float)ship.Hull / ship.MaxHull : 0f, Skin.Good);
                    Ui.Number(t, $"{ship.Hull}/{ship.MaxHull}", 12, bw - 74, 160, 70, 14, TextAlignmentOptions.Left, Skin.Good);
                }
                else Ui.Stamp(t, "Lost", 12, 10, 160, 100, 14, TextAlignmentOptions.Left, Skin.Bad);
                var b = new BayTarget { Kind = 2, Ship = s, Rt = well.rectTransform };
                b.Lit = Frame(t, bw, BerthH, Skin.Cyan);
                b.Picked = Frame(t, bw, BerthH, Skin.BrassLight);
                b.Picked.enabled = s == fleetShip;
                b.Hot = Frame(t, bw, BerthH, Color.white);
                bayTargets.Add(b);
                int index = s;
                var h = well.gameObject.AddComponent<FleetHandle>();
                if (ship.Alive && index != fleetShip) ChoiceAudio.Watch(h);
                h.Click = () => { Sfx.Play("sfx_click"); fleetShip = index; ShowFleet(); };
            }
        }

        // ---------------------------------------------------------------- picking, dragging, fitting

        /// <summary>Light every place the item could go: hardpoints it fits, ships with room for it, and the hold if it is fitted now.</summary>
        void Relight(int itemId)
        {
            var it = itemId >= 0 ? Fleet.Item(run, itemId) : null;
            bool fitted = it != null && Fitted(it.Id).ship >= 0;
            foreach (var b in bayTargets)
            {
                bool lit = false;
                if (it != null)
                {
                    if (b.Kind == 0) lit = run.Ships[b.Ship].Alive && b.Item != it.Id && Fleet.Fits(Fleet.SizeOf(it.Card), b.Size);
                    else if (b.Kind == 1) lit = fitted;
                    else if (b.Kind == 2 && b.Ship != fleetShip) lit = RoomFor(b.Ship, it) >= 0;
                }
                if (b.Lit != null) b.Lit.enabled = lit;
                if (b.Kind == 0 && b.Picked != null) b.Picked.enabled = it != null && b.Item == it.Id;
            }
        }

        /// <summary>The hardpoint on a ship an item would go to when dropped on the ship: an empty one it fits, else any it fits; -1 if none.</summary>
        int RoomFor(int s, ItemState it)
        {
            var ship = run.Ships[s];
            if (!ship.Alive) return -1;
            var hull = Fleet.HullOf(content, ship);
            int any = -1;
            for (int k = 0; k < hull.Hardpoints.Count; k++)
            {
                if (!Fleet.Fits(Fleet.SizeOf(it.Card), hull.Hardpoints[k])) continue;
                int id = k < ship.Fit.Count ? ship.Fit[k] : -1;
                if (id == it.Id) continue;
                if (id < 0) return k;
                if (any < 0) any = k;
            }
            return any;
        }

        (int ship, int socket) Fitted(int itemId)
        {
            for (int s = 0; s < run.Ships.Count; s++)
                for (int k = 0; k < run.Ships[s].Fit.Count; k++)
                    if (run.Ships[s].Fit[k] == itemId) return (s, k);
            return (-1, -1);
        }

        void Draggable(FleetHandle h, ItemState item, RectTransform source)
        {
            h.BeginDrag = e =>
            {
                if (looseSelection != null) looseSelection.enabled = false;
                if (Fitted(item.Id).ship < 0)
                {
                    looseSelection = Frame(h.transform, Tile, Tile, Skin.BrassLight);
                    looseSelection.enabled = true;
                }
                fleetPick = item.Id;
                Relight(item.Id);
                bayHint.text = BayHintText(item);
                bayHint.color = Skin.BrassLight;
                var a = Fleet.Ability(item);
                dragGhost = Ui.Art(bayDialog, Skin.CardArt(a.Art), 0, 0);
                if (!dragGhost.enabled) { dragGhost.enabled = true; dragGhost.sprite = Skin.Pixel; dragGhost.rectTransform.sizeDelta = new Vector2(48, 48); dragGhost.color = Skin.Steel; }
                dragGhost.color = new Color(dragGhost.color.r, dragGhost.color.g, dragGhost.color.b, 0.85f);
                dragGhost.raycastTarget = false;
                Sfx.Play("sfx_ui_lift");
                MoveGhost(e);
            };
            h.Drag = e =>
            {
                if (dragGhost == null) return;
                MoveGhost(e);
                // the place under the pointer: white if the item can go there, red if it cannot
                var on = TargetAt(e.position);
                CompareSlot(on);
                foreach (var b in bayTargets)
                {
                    if (b.Hot == null) continue;
                    b.Hot.enabled = b == on;
                    if (b == on) b.Hot.color = CanDrop(b, item) ? Color.white : Skin.Bad;
                }
            };
            h.EndDrag = e =>
            {
                // Escape already put it back
                if (dragGhost == null) return;
                // DropAt rebuilds the dialog. Snapshot the old positions and leave all input on the new one.
                var ghost = dragGhost;
                var from = ghost.rectTransform.anchoredPosition;
                var size = ghost.rectTransform.sizeDelta;
                var home = (Vector2)bayDialog.InverseTransformPoint(source.TransformPoint(source.rect.center));
                var sprite = ghost.sprite;
                var tint = ghost.color;
                dragGhost = null;
                if (DropAt(e.position, item.Id) || SettingsPanel.ReduceMotion) return;
                var end = home + new Vector2(-size.x, size.y) * 0.5f;
                var copy = Ui.Img(bayDialog, "Returning part", sprite, from.x, -from.y, size.x, size.y, tint);
                bay.StartCoroutine(ReturnPart(copy, from, end));
            };
        }

        // A purely visual return. Closing the hangar or making a new choice also destroys its owner.
        static System.Collections.IEnumerator ReturnPart(Image copy, Vector2 start, Vector2 end)
        {
            float duration = Mathf.Clamp(Vector2.Distance(start, end) / 6500f, 0.09f, 0.20f);
            float began = Time.unscaledTime;
            while (copy != null)
            {
                float t = (Time.unscaledTime - began) / duration;
                if (t >= 1 || SettingsPanel.ReduceMotion) break;
                var p = Vector2.Lerp(start, end, 1 - (1 - t) * (1 - t));
                copy.rectTransform.anchoredPosition = new Vector2(Mathf.Round(p.x), Mathf.Round(p.y));
                yield return null;
            }
            if (copy != null) Destroy(copy.gameObject);
        }

        BayTarget TargetAt(Vector2 screen)
        {
            BayTarget on = null;
            foreach (var b in bayTargets)
                if (b.Rt != null && RectTransformUtility.RectangleContainsScreenPoint(b.Rt, screen, null)) { on = b; if (b.Kind == 0) break; }
            return on;
        }

        bool CanDrop(BayTarget b, ItemState it)
        {
            if (b.Kind == 0) return run.Ships[b.Ship].Alive && b.Item != it.Id && Fleet.Fits(Fleet.SizeOf(it.Card), b.Size);
            if (b.Kind == 1) return Fitted(it.Id).ship >= 0;
            return RoomFor(b.Ship, it) >= 0;
        }

        /// <summary>Escape: put down what is being dragged or held; with nothing in hand, close the fleet screen.</summary>
        void FleetEscape()
        {
            if (dragGhost != null)
            {
                Destroy(dragGhost.gameObject);
                dragGhost = null;
                fleetPick = -1;
                ShowFleet();
            }
            else if (fleetPick >= 0) { fleetPick = -1; ShowFleet(); }
            else Refresh();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && dragGhost != null) FleetEscape();
        }

        void MoveGhost(PointerEventData e)
        {
            if (dragGhost == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(bayDialog, e.position, null, out var local);
            var size = dragGhost.rectTransform.sizeDelta;
            float lift = SettingsPanel.ReduceMotion ? 0 : 2;
            dragGhost.rectTransform.anchoredPosition = new Vector2(Mathf.Round(local.x - size.x / 2f), Mathf.Round(local.y + size.y / 2f) + lift);
            dragGhost.transform.SetAsLastSibling();
        }

        bool DropAt(Vector2 screen, int itemId)
        {
            var it = Fleet.Item(run, itemId);
            var on = TargetAt(screen);
            if (it == null || on == null) { fleetPick = -1; ShowFleet(); return false; }
            if (on.Kind == 0)
            {
                if (on.Item == itemId || !run.Ships[on.Ship].Alive) { fleetPick = -1; ShowFleet(); return false; }
                return FitItem(itemId, on.Ship, on.Socket);
            }
            else if (on.Kind == 1)
            {
                if (Fitted(itemId).ship >= 0) return ToHold(itemId);
                fleetPick = -1;
                ShowFleet();
                return false;
            }
            else
            {
                int k = RoomFor(on.Ship, it);
                if (k < 0)
                {
                    // said as well as sounded: the deny tone alone tells a muted or deaf player nothing
                    notice = $"{run.Ships[on.Ship].Name} has no hardpoint free that takes it.";
                    fleetPick = -1;
                    Sfx.Play("sfx_ui_stop");
                    ShowFleet();
                    return false;
                }
                fleetShip = on.Ship;
                // A berth identifies a ship, never which occupied slot the player means.
                if (run.Ships[on.Ship].Fit[k] >= 0) { fleetPick = itemId; ShowFleet(); return true; }
                return FitItem(itemId, on.Ship, k);
            }
        }

        bool FitItem(int itemId, int s, int socket)
        {
            string err = Fleet.Mount(run, content, itemId, s, socket);
            fleetPick = -1;
            if (err == null)
            {
                fittedShip = s;
                fittedSocket = socket;
                Sfx.Play("sfx_ui_fit");
            }
            Commit(err, "sfx_ui_stop");
            ShowFleet();
            return err == null;
        }

        bool ToHold(int itemId)
        {
            var (s, k) = Fitted(itemId);
            fleetPick = -1;
            if (s < 0) { ShowFleet(); return false; }
            string err = Fleet.Unmount(run, s, k);
            if (err == null)
            {
                stowedItem = itemId;
                Sfx.Play("sfx_ui_stow");
            }
            Commit(err, "sfx_ui_stop");
            ShowFleet();
            return err == null;
        }
    }

    /// <summary>Pointer events for the hangar: click, hover and drag, as plain callbacks. A drag does not also click.</summary>
    public sealed class FleetHandle : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action Click, Enter, Exit;
        public Action<PointerEventData> BeginDrag, Drag, EndDrag;

        public void OnPointerClick(PointerEventData e) { if (!e.dragging) Click?.Invoke(); }
        public void OnPointerEnter(PointerEventData e) => Enter?.Invoke();
        public void OnPointerExit(PointerEventData e) => Exit?.Invoke();
        public void OnBeginDrag(PointerEventData e) => BeginDrag?.Invoke(e);
        public void OnDrag(PointerEventData e) => Drag?.Invoke(e);
        public void OnEndDrag(PointerEventData e) => EndDrag?.Invoke(e);
    }

    /// <summary>
    /// The hangar's motion: weapon cards glide to their side of the ship as it turns (in whole pixels), a fitted
    /// hardpoint flashes, the ship rocks once when something is bolted on, and the floor is redrawn while anything moves.
    /// </summary>
    public sealed class FleetBay : MonoBehaviour
    {
        public readonly Dictionary<RectTransform, Vector2> Targets = new Dictionary<RectTransform, Vector2>();
        public Action Draw, Escape;
        public bool Dirty = true;
        RectTransform ship;
        Vector2 shipHome;
        float kickAt = -1f, flashAt = -1f;
        Image flash;

        public void SetShip(RectTransform s)
        {
            ship = s;
            shipHome = s.anchoredPosition;
        }

        public void Kick() => kickAt = Time.unscaledTime;

        public void Flash(Image img)
        {
            flash = img;
            flashAt = Time.unscaledTime;
            if (img != null) img.enabled = true;
        }

        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && Escape != null)
            {
                Escape();
                return;
            }
            bool moving = false;
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f);
            foreach (var kv in Targets)
            {
                var rt = kv.Key;
                if (rt == null) continue;
                var p = rt.anchoredPosition;
                var t = kv.Value;
                if (p == t) continue;
                var n = p + (t - p) * k;
                n = new Vector2(Mathf.Round(n.x), Mathf.Round(n.y));
                if (n == p) n = t;
                rt.anchoredPosition = n;
                moving = true;
            }
            if (kickAt >= 0f && ship != null)
            {
                float t = Time.unscaledTime - kickAt;
                float off = t < 0.05f ? 4f : Mathf.Round(4f * Mathf.Max(0f, 1f - (t - 0.05f) / 0.2f));
                if (t > 0.25f) { off = 0f; kickAt = -1f; }
                ship.anchoredPosition = shipHome + new Vector2(0f, -off);
            }
            if (flash != null && flashAt >= 0f)
            {
                float t = Time.unscaledTime - flashAt;
                flash.color = Skin.Alpha(Skin.Cyan, Mathf.Max(0f, 0.24f * (1f - t / 0.2f)));
                if (t > 0.2f) { flash.enabled = false; flashAt = -1f; }
            }
            if (moving || Dirty)
            {
                Dirty = false;
                Draw?.Invoke();
            }
        }
    }
}
