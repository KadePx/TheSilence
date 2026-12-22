using System;
using System.Collections.Generic;
using System.Linq;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>
    /// The dock on the right of the shipyard: a berth for every ship the fleet may have, each ship standing in its own with
    /// its hull and hardpoints beside it, and what a purchase does to them. A purchase is applied, saved and drawn first;
    /// <see cref="YardMotion"/> then plays what changed, found by comparing the fleet before and after.
    /// </summary>
    public sealed partial class MapScreen
    {
        /// <summary>The lit bay inside a berth picture (Tools/draw_yard.py): the middle of the ship, in the picture's own pixels.</summary>
        const float BerthEdge = 6, BayX = 546, BayY = 82, ArmReach = 46;
        /// <summary>The key of the first free berth in <see cref="shipGlow"/>.</summary>
        const int FreeBerth = -1;

        sealed class DockedShip
        {
            public RectTransform Bay;
            public MaskableGraphic Ship;
            public Sprite Art;
            public string ArtName;
            public Image Bar;
            public TextMeshProUGUI Hull;
            public Vector2 Middle, Home;
            public Image[] Arms;
        }

        readonly Dictionary<int, DockedShip> berths = new Dictionary<int, DockedShip>();
        readonly Dictionary<(int ship, int socket), Image> slotIcon = new Dictionary<(int, int), Image>();
        /// <summary>The rows of the shop as they are drawn now, by what they sell.</summary>
        readonly Dictionary<object, RectTransform> yardRows = new Dictionary<object, RectTransform>();
        RectTransform yardPane;
        TextMeshProUGUI yardScrap;

        // ---------------------------------------------------------------- the berths

        void YardFleet(RectTransform d)
        {
            slotGlow.Clear();
            shipGlow.Clear();
            slotIcon.Clear();
            berths.Clear();
            int live = RunRules.LiveShips(run), cap = RunRules.FleetCap(run, content), places = Mathf.Max(live, cap), lost = run.Ships.Count - live;
            // a slot shows its size over what is fitted; with many berths the slots lose the strip above the picture
            bool tall = places * 154 - 6 + lost * 50 <= YardFleetRoom;
            float slotH = tall ? (Ui.KitOn ? 92 : 86) : 64, h = 44 + slotH + 12; // room for the size letter under a drawn socket's frame
            bool showLost = places * (h + 6) - 6 + lost * 50 <= YardFleetRoom;
            Ui.Stamp(d, $"Your fleet - {live} of {cap} ships{(lost > 0 && !showLost ? $", {lost} lost" : "")}", 12, YardFleetX, 144, YardFleetW, 18, TextAlignmentOptions.Left, Skin.Brass);
            float y = 168;
            for (int s = 0; s < run.Ships.Count; s++)
            {
                var ship = run.Ships[s];
                if (!ship.Alive)
                {
                    if (!showLost) continue;
                    var gone = Ui.Well(d, "Well lost " + ship.Name, YardFleetX, y, YardFleetW, 44);
                    Ui.Label(gone.transform, ship.Name.ToUpperInvariant(), Skin.Stencil, 12, Skin.Dim, 14, 14, 300, 18);
                    Ui.Stamp(gone.transform, "Lost", 12, YardFleetW - 114, 14, 100, 18, TextAlignmentOptions.Right, Skin.Bad);
                    y += 50;
                    continue;
                }
                YardBerth(d, s, y, h, slotH, tall);
                y += h + 6;
            }
            for (int free = live; free < cap; free++)
            {
                var well = Ui.Well(d, "Well free berth", YardFleetX, y, YardFleetW, h);
                Bay(well.transform, h, tall, true, out _);
                Ui.Label(well.transform, "FREE BERTH", Skin.Stencil, 12, Skin.Dim, 14, 14, 250, 18);
                Tip.On(well, "Free berth", $"The fleet may have {cap} ships in this sector and has {live}. Yards sell hulls, and a beaten fleet can leave one behind.");
                if (free == live) shipGlow[FreeBerth] = YardGlow(well.transform, YardFleetW, h);
                y += h + 6;
            }
        }

        void YardBerth(RectTransform d, int s, float y, float h, float slotH, bool tall)
        {
            var ship = run.Ships[s];
            var hull = Fleet.HullOf(content, ship);
            var well = Ui.Well(d, "Well ship " + ship.Name, YardFleetX, y, YardFleetW, h);
            var t = well.transform;
            var berth = new DockedShip { ArtName = FieldBattle.HullArt(hull) };
            berth.Bay = Bay(t, h, tall, false, out berth.Arms);
            berth.Middle = new Vector2(BayX, BayY + (tall ? 0 : -16));
            berth.Art = ArtLibrary.Instance.Sprite("iso_" + berth.ArtName + "_east");
            if (berth.Art != null)
            {
                // in dock the engines are cold
                var size = berth.Art.rect.size;
                var at = new Vector2(Mathf.Round(berth.Middle.x - size.x / 2f), Mathf.Round(berth.Middle.y - size.y / 2f));
                berth.Ship = EngineArt.Create(berth.Bay, berth.Art, berth.ArtName, at.x, at.y, 1f, Ui.Tone);
                berth.Home = new Vector2(YardFleetX + BerthEdge, y + BerthEdge) + at;
            }
            float nameX = Insignia.Draw(t, run.Faction, Veterancy.Rank(content, ship), 12, 9) != null ? 42 : 14;
            var name = Ui.Label(t, ship.Name.ToUpperInvariant(), Skin.Stencil, 12, Skin.Text, nameX, 14, 226 - nameX, 18);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            float frac = ship.MaxHull > 0 ? Mathf.Clamp01(ship.Hull / (float)ship.MaxHull) : 0f;
            berth.Bar = Ui.Bar(t, "Hull", 232, 14, 170, 16, frac, frac > 0.34f ? Skin.Good : Skin.Bad);
            berth.Hull = Ui.Number(t, $"{ship.Hull}/{ship.MaxHull}", 12, 410, 16, 66, 16, TextAlignmentOptions.Left, Skin.Good);
            var stats = RunRules.ShipStats(run, content, s);
            Tip.On(well, ship.Name, $"{(s == RunRules.FlagshipIndex ? "Flagship. " : "")}{hull.Class} - {hull.Name}. Hull {ship.Hull} of {ship.MaxHull}, speed {stats.speed}, {stats.actions} actions a turn, {stats.shields} shields.");
            shipGlow[s] = YardGlow(t, YardFleetW, h);
            // seven hardpoints end just short of the bay
            for (int k = 0; k < hull.Hardpoints.Count; k++) YardSlot(t, s, k, hull.Hardpoints[k], 14 + k * 66, 44, slotH, tall);
            berths[s] = berth;
        }

        /// <summary>The picture inside a berth, and the arms that hold a ship in it (drawn back when it is free).</summary>
        static RectTransform Bay(Transform well, float h, bool tall, bool free, out Image[] arms)
        {
            string look = Ui.Look == "" ? "asc" : Ui.Look;
            float w = YardFleetW - 2 * BerthEdge;
            var bay = Ui.Box(well, "Bay", BerthEdge, BerthEdge, w, h - 2 * BerthEdge);
            bay.gameObject.AddComponent<RectMask2D>();
            float top = tall ? 0 : -16;
            var dark = new Color(0.46f, 0.46f, 0.50f);
            Ui.Art(bay, "berth_" + look, 0, top, 1f, free ? dark : Color.white);
            arms = new Image[4];
            for (int i = 0; i < arms.Length; i++)
            {
                var arm = Ui.Art(bay, "arm_" + look, 0, 0, 1f, free ? dark : Color.white);
                var rt = arm.rectTransform;
                rt.pivot = new Vector2(0.5f, 0.5f);
                if (i >= 2) rt.localScale = new Vector3(1f, -1f, 1f);
                arms[i] = arm;
            }
            Clamp(arms, top, free ? 0f : 1f);
            return bay;
        }

        /// <summary>Move the arms: 0 drawn back, 1 holding the ship (their ends are hidden behind it).</summary>
        static void Clamp(Image[] arms, float top, float closed)
        {
            for (int i = 0; i < arms.Length; i++)
            {
                float half = arms[i].rectTransform.sizeDelta.y / 2f, back = Mathf.Round(ArmReach * (1f - closed));
                float y = i < 2 ? BayY - 6 - half - back : BayY + 10 + half + back;
                arms[i].rectTransform.anchoredPosition = new Vector2(BayX + (i % 2 == 0 ? -25 : 25), -(top + y));
            }
        }

        void YardSlot(Transform parent, int s, int k, string size, float x, float y, float h, bool tall)
        {
            var ship = run.Ships[s];
            int id = k < ship.Fit.Count ? ship.Fit[k] : -1;
            var item = id >= 0 ? Fleet.Item(run, id) : null;
            var slot = Ui.Well(parent, "Well slot", x, y, 64, h);
            var a = item != null ? Fleet.Ability(item) : null;
            if (a != null)
            {
                var icon = Ui.Art(slot.transform, Skin.CardArt(a.Art), 0, h - 64);
                if (!icon.enabled) Ui.Fill(slot.transform, "Icon", 4, h - 60, 56, 56, Skin.Steel);
                else slotIcon[(s, k)] = icon;
            }
            else if (!Ui.GlassMode) slot.color = new Color(0.6f, 0.6f, 0.6f, 1f);
            // the size: a strip above the picture, or over its corner when the slots are short
            if (tall) Ui.Label(slot.transform, size, Skin.Heading, 16, a != null ? Skin.BrassLight : Skin.Dim, 8, Ui.KitOn ? 11 : 4, 48, 18, TextAlignmentOptions.Center);
            else
            {
                if (a != null) Ui.Fill(slot.transform, "Letter back", 6, 8, 21, 24, new Color(0f, 0f, 0f, 0.8f)); // it is read over any picture
                Ui.Label(slot.transform, size, Skin.Heading, 16, Skin.BrassLight, 8, 4, 24, 18);
            }
            string socket = size == Fleet.System ? "system hardpoint" : $"{Fleet.SizeName(size).ToLowerInvariant()} weapon hardpoint";
            if (a != null) Tip.On(slot, $"{a.Name} - {Fleet.Mark(item)}", $"On a {socket} of {ship.Name}.\n\n{a.Text}");
            else Tip.On(slot, $"Empty {socket}", $"{ship.Name} has nothing here. {SizeTakes(size)}");
            slotGlow[(s, k)] = YardGlow(slot.transform, 64, h);
        }

        static string SizeTakes(string size) => size == Fleet.System ? "Takes a system: shields, a radiator, repairs, flak."
            : size == Fleet.Large ? "Takes a weapon of any size." : size == Fleet.Medium ? "Takes a small or medium weapon." : "Takes a small weapon.";

        /// <summary>A lit frame over a slot or ship, off until something for sale is hovered.</summary>
        static Image YardGlow(Transform parent, float w, float h)
        {
            var g = Ui.Img(parent, "Glow", Skin.Select, 0, 0, w, h, Skin.Cyan, true);
            g.raycastTarget = false;
            g.gameObject.SetActive(false);
            return g;
        }

        void GlowOff()
        {
            foreach (var g in slotGlow.Values) if (g != null) g.gameObject.SetActive(false);
            foreach (var g in shipGlow.Values) if (g != null) g.gameObject.SetActive(false);
        }

        static void Light(Image g, Color c)
        {
            if (g == null) return;
            g.color = c;
            g.gameObject.SetActive(true);
        }

        /// <summary>Light the hardpoints a weapon or system would go on: free ones in cyan, taken ones it would swap out in orange.</summary>
        void GlowItem(string card)
        {
            GlowOff();
            string size = Fleet.SizeOf(card);
            for (int s = 0; s < run.Ships.Count; s++)
            {
                var room = Fleet.RoomFor(run, content, s, size);
                if (room == Fleet.Room.None) continue;
                foreach (int k in Fleet.SocketsFor(run, content, s, size))
                {
                    bool free = k >= run.Ships[s].Fit.Count || run.Ships[s].Fit[k] < 0;
                    if (room == Fleet.Room.Free && !free) continue;
                    if (slotGlow.TryGetValue((s, k), out var g)) Light(g, free ? Skin.Cyan : Skin.Warn);
                }
            }
        }

        void GlowShip(int ship, Color c)
        {
            GlowOff();
            if (shipGlow.TryGetValue(ship, out var g)) Light(g, c);
        }

        void GlowSlot(int ship, int socket, Color c)
        {
            GlowOff();
            if (slotGlow.TryGetValue((ship, socket), out var g)) Light(g, c);
        }

        // ---------------------------------------------------------------- what has been sold on this visit

        /// <summary>
        /// A row that has been bought. It keeps its place, stamped, for as long as the fleet is in dock: the rows under it do
        /// not move up, so a second click never buys the next thing.
        /// </summary>
        sealed class Sold
        {
            public string Title, Line, Word;
            public Color Ink;
            public Sprite Icon;
        }

        readonly Dictionary<object, Sold> yardSold = new Dictionary<object, Sold>();
        /// <summary>The offers in the order the yard laid them out.</summary>
        readonly List<RewardPick> yardShelf = new List<RewardPick>();
        ShopState yardVisit;

        void YardShelf()
        {
            if (yardVisit != run.Shop)
            {
                yardVisit = run.Shop;
                yardSold.Clear();
                yardShelf.Clear();
            }
            foreach (var p in run.Shop.Picks) if (!yardShelf.Contains(p)) yardShelf.Add(p);
            yardRows.Clear();
        }

        const float StampFromRight = 122;

        void SoldRow(Transform parent, object key, float x, float y, float w, float h)
        {
            var sold = yardSold[key];
            var row = Ui.Img(parent, "Sold " + sold.Title, Skin.Slot, x, y, w, h, Color.white, true);
            row.color = new Color(row.color.r, row.color.g, row.color.b, row.color.a * 0.45f);
            var t = row.transform;
            float textX = 16;
            if (sold.Icon != null)
            {
                // a ship is wider than a shelf icon: seen through a window, as when it was for sale
                var window = Ui.Box(t, "Window", 12, Mathf.Round((h - 68) / 2f), 68, 68);
                window.gameObject.AddComponent<RectMask2D>();
                var size = sold.Icon.rect.size;
                Ui.Img(window, "Icon", sold.Icon, Mathf.Round((68 - size.x) / 2f), Mathf.Round((68 - size.y) / 2f), size.x, size.y, new Color(1f, 1f, 1f, 0.32f));
                textX = 92;
            }
            float room = w - StampFromRight - 90 - textX;
            var head = Ui.Label(t, sold.Title.ToUpperInvariant(), Skin.Stencil, 12, Skin.Dim, textX, Mathf.Round(h / 2f) - 22, room, 18);
            var line = Ui.Stamp(t, sold.Line, 12, textX, Mathf.Round(h / 2f) + 2, room, 18, TextAlignmentOptions.Left, Skin.Dim);
            foreach (var label in new[] { head, line })
            {
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
            }
            yardRows[key] = row.rectTransform;
            if (key.Equals(yardJustSold)) return; // it is about to be stamped
            string art = StampArt(sold.Word);
            var mark = Ui.Art(t, art, 0, 0, 1f, sold.Ink);
            if (mark.enabled)
            {
                mark.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                mark.rectTransform.anchoredPosition = new Vector2(w - StampFromRight, -h / 2f);
            }
            else Ui.Stamp(t, sold.Word, 16, w - StampFromRight - 80, Mathf.Round(h / 2f) - 12, 160, 24, TextAlignmentOptions.Center, sold.Ink);
        }

        static string StampArt(string word) => "stamp_" + word.ToLowerInvariant();

        object yardJustSold;

        // ---------------------------------------------------------------- buying

        /// <summary>The fleet as it was before a purchase, to see what the purchase did.</summary>
        sealed class Books
        {
            public int Scrap, Dock;
            public readonly List<(bool alive, int hull)> Ships = new List<(bool, int)>();
            public readonly Dictionary<int, int> Marks = new Dictionary<int, int>();

            public Books(RunState run, RunContent content)
            {
                Scrap = run.Scrap;
                Dock = RunRules.YardDelay(run, content);
                foreach (var s in run.Ships) Ships.Add((s.Alive, s.Hull));
                foreach (var i in run.Hold) Marks[i.Id] = i.Upgrades.Count;
            }
        }

        /// <summary>
        /// Buy something. Core decides and the run is saved and drawn before anything moves. <paramref name="sold"/> is what stays
        /// in the row's place (null: the row stays as it is, for things that can be bought again).
        /// </summary>
        void Purchase(object key, Func<string> action, Func<Sold> sold = null)
        {
            var before = new Books(run, content);
            string error = action();
            if (error != null)
            {
                Commit(error);
                return;
            }
            GlowOff();
            if (sold != null) yardSold[key] = sold();
            yardJustSold = sold != null && !SettingsPanel.ReduceMotion ? key : null;
            Sfx.Play("sfx_coin", 0.5f);
            Commit(null);
            yardJustSold = null;
            if (yardPane != null && run.Phase == RunPhase.Shipyard) PlayPurchase(key, before);
        }

        void PlayPurchase(object key, Books before)
        {
            var play = YardMotion.On(yardPane);
            bool grown = Ui.Look == "cho";
            if (run.Scrap < before.Scrap) play.Spend(yardScrap, before.Scrap, run.Scrap);
            if (RunRules.YardDelay(run, content) > before.Dock) play.Underline(yardPane, YardListX, 119, 128, Skin.Hex(Gloss.Race));

            var from = new Vector2(YardListX + 46, YardListTop + 50);
            if (yardRows.TryGetValue(key, out var row) && row != null)
            {
                float h = row.rect.height, w = row.rect.width;
                from = new Vector2(row.anchoredPosition.x + 46, -row.anchoredPosition.y + h / 2f);
                if (yardSold.TryGetValue(key, out var sold))
                {
                    if (SettingsPanel.ReduceMotion || ArtLibrary.Instance.Sprite(StampArt(sold.Word)) == null) play.Sound(0f, "sfx_yard_stamp");
                    else SealStamp.Play(row, StampArt(sold.Word), new Vector2(w - StampFromRight, h / 2f), "sfx_yard_stamp", row, ink: sold.Ink);
                }
                else if (key is "crew" || key is "craft" || key is "sickbay") play.Underline(row, 92, 57, 150, Skin.Good); // the row stays, and its count has changed
            }

            for (int s = 0; s < run.Ships.Count; s++)
            {
                if (!berths.TryGetValue(s, out var berth)) continue;
                bool fresh = s >= before.Ships.Count || !before.Ships[s].alive;
                if (fresh)
                {
                    if (berth.Ship == null) continue;
                    float top = berth.Middle.y - BayY;
                    play.Arrive(yardPane, berth.Art, berth.ArtName, berth.Home, berth.Ship, t => Clamp(berth.Arms, top, t), grown);
                }
                else if (run.Ships[s].Hull > before.Ships[s].hull)
                {
                    const float Length = 0.95f;
                    play.Refill(berth.Bar, berth.Hull, before.Ships[s].hull, run.Ships[s].Hull, run.Ships[s].MaxHull, 0.06f, Length);
                    play.Work(berth.Bay, berth.Middle, 44, grown, 0.06f, Length);
                    play.Sound(0.06f, "sfx_yard_work", 1f, 0.5f);
                }
            }

            foreach (var item in run.Hold)
            {
                bool had = before.Marks.TryGetValue(item.Id, out int marks);
                if (had && item.Upgrades.Count <= marks) continue;
                var (ship, socket) = Fleet.Where(run, item.Id);
                if (!slotGlow.TryGetValue((ship, socket), out var glow) || glow == null) continue; // it went to the hold
                if (JustJoined(before, ship)) continue; // it came aboard with the ship
                var slot = (RectTransform)glow.transform.parent;
                if (had) { EquipmentMotion.Mount(slot, false); continue; }
                slotIcon.TryGetValue((ship, socket), out var icon);
                var pane = (RectTransform)slot.parent;
                var to = new Vector2(pane.anchoredPosition.x + slot.anchoredPosition.x + 32, -pane.anchoredPosition.y - slot.anchoredPosition.y + slot.rect.height - 32);
                play.Carry(yardPane, icon != null ? icon.sprite : null, from, to, icon, 0.10f, 0.34f, () =>
                {
                    Sfx.Play("sfx_ui_fit", 1f, 0.5f);
                    EquipmentMotion.Mount(slot, false);
                });
            }
        }

        static bool JustJoined(Books before, int ship) => ship >= before.Ships.Count || !before.Ships[ship].alive;
    }
}
