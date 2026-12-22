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
    /// The Fleet Log: every ship the field draws, one fleet at a time (a tab each). Its line hulls, then the rare
    /// variants, then the commanders' own ships. A ship not met yet is a dark shape on a scanner; one met since the log
    /// was last open is scanned in, once. A rare variant wears its frame, and a commander's ship opens their dossier.
    /// Reached from the title and from the map's menu; nothing ever opens it by itself.
    /// </summary>
    public static class FleetLogScreen
    {
        const float W = 1800, H = 960, CellW = 200, CellH = 236, Gap = 12;
        static readonly string[] Fleets = { "Ascendancy", "Concord", "Chorus" };

        /// <summary>Mark a button that opens the log with a light while there is something new in it.</summary>
        public static void Watch(Button b, float w)
        {
            var mark = Ui.Fill(b.transform, "New in log", w - 24, 12, 8, 8, Skin.BrassLight);
            mark.raycastTarget = false;
            b.gameObject.AddComponent<NewMark>().Mark = mark;
            Tip.On(b.targetGraphic, "Fleet log", () =>
            {
                int n = Game.Profile.NewInLog.Count;
                return "Every ship you have met, by faction." + (n > 0 ? $" {n} new since you last looked." : "");
            });
        }

        sealed class NewMark : MonoBehaviour
        {
            public Image Mark;
            void OnEnable() => Update();
            void Update() { if (Mark != null) Mark.enabled = Game.Profile.NewInLog.Count > 0; }
        }

        /// <summary>Open the log, on the first fleet with something new in it.</summary>
        public static void Show(Transform root)
            => Show(root, Fleets.FirstOrDefault(f => Game.Profile.NewInLog.Any(a => FleetLog.Entry(a)?.Faction == f)) ?? Fleets[0]);

        public static void Show(Transform root, string faction)
        {
            var profile = Game.Profile;
            var fresh = FleetLog.TakeNew(profile, faction);
            if (fresh.Count > 0) Game.SaveProfile();

            var shade = Ui.Fill(root, "LogShade", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.85f));
            shade.raycastTarget = true;
            var d = Ui.Plate(shade.transform, "Fleet Log", (Ui.RefW - W) / 2f, (Ui.RefH - H) / 2f, W, H).rectTransform;
            int met = FleetLog.Entries.Count(e => profile.Seen.Contains(e.Art));
            Ui.PopHeader(d, met == FleetLog.Entries.Length ? "Every ship met" : $"{met} of {FleetLog.Entries.Length} met", "Fleet Log", closable: true);
            Ui.PopClose(d, "Back", () => Object.Destroy(shade.gameObject));

            float tx = 460;
            foreach (string f in Fleets)
            {
                string tab = f;
                var all = FleetLog.Entries.Where(e => e.Faction == f).ToList();
                var b = Ui.Tab(d, $"{f} {all.Count(e => profile.Seen.Contains(e.Art))}/{all.Count}", tx, 36, 330, 48, f == faction, () =>
                {
                    Object.Destroy(shade.gameObject);
                    Show(root, tab);
                });
                if (all.Any(e => profile.NewInLog.Contains(e.Art))) Ui.Fill(b.transform, "New", 330 - 22, 12, 8, 8, Skin.BrassLight).raycastTarget = false;
                tx += 342;
            }
            Progress(d, faction, profile);

            // the field art of every hull a player can take out as a starter, any fleet
            var yours = new HashSet<string>();
            foreach (string id in ContentLoader.Factions)
                foreach (var hull in Unlocks.Starters(ContentLoader.Load(id)).Where(x => Unlocks.IsOpen(x, profile)))
                    yours.Add(FieldBattle.HullArt(hull));

            var entries = FleetLog.Entries.Where(e => e.Faction == faction).ToList();
            var rows = new[]
            {
                ("Line ships", entries.Where(e => !e.Rare && e.Role == "").ToList()),
                ("Rare variants", entries.Where(e => e.Rare).ToList()),
                ("Commanders", entries.Where(e => e.Role != "").ToList()),
            };
            var motion = YardMotion.On(d);
            float y = 114, at = 0.25f;
            foreach (var (title, row) in rows)
            {
                if (row.Count == 0) continue;
                int have = row.Count(e => profile.Seen.Contains(e.Art));
                bool whole = have == row.Count;
                Plain(d, $"{title}   {have} of {row.Count}{(whole ? "   Complete" : "")}", 40, y, 600, whole ? Skin.BrassLight : Skin.Brass);
                y += 20;
                float x = 40;
                foreach (var e in row)
                {
                    bool isNew = fresh.Contains(e.Art);
                    Cell(root, d, e, x, y, profile, yours, isNew ? motion : null, at);
                    if (isNew) at += 0.16f;
                    x += CellW + Gap;
                }
                y += CellH + 20;
            }
            y -= 20;
            if (met == 0) y += 16 + Ui.TextHeight(Ui.Body(d, "Ships go in the log as you meet them in battle, yours and the enemy's.", 16, 40, y + 16, W - 80, 30, TextAlignmentOptions.TopLeft, Skin.Dim));
            Ui.PopFooter(d, y);
        }

        /// <summary>One mark for every ship there is, lit when it has been met, in its fleet's colour; the open fleet's are bright.</summary>
        static void Progress(RectTransform d, string faction, Profile profile)
        {
            var g = ShapeGraphic.Create(d, "Progress");
            const float y = 94, h = 6;
            Ui.Place(g.rectTransform, 40, y, W - 80, h);
            const float breaks = 16;
            float w = Mathf.Floor((W - 80 - breaks * (Fleets.Length - 1)) / FleetLog.Entries.Length), x = 0;
            foreach (string f in Fleets)
            {
                // the ships met first, so each fleet's bar fills from the left
                foreach (bool lit in FleetLog.Entries.Where(e => e.Faction == f).Select(e => profile.Seen.Contains(e.Art)).OrderByDescending(b => b))
                {
                    var tone = Ui.ToneOf(f.ToLowerInvariant());
                    g.Rect(x, 0, w - 3, h, lit ? Skin.Alpha(tone, f == faction ? 1f : 0.45f) : new Color(1f, 1f, 1f, f == faction ? 0.14f : 0.07f));
                    x += w;
                }
                x += breaks;
            }
        }

        static void Cell(Transform root, RectTransform d, LogEntry e, float x, float y, Profile profile, HashSet<string> yours, YardMotion motion, float at)
        {
            bool seen = profile.Seen.Contains(e.Art), commander = e.Role != "";
            int destroyed = profile.DestroyedOf(e.Art);
            var tone = e.Rare ? Skin.Hex(Gloss.Relic) : commander ? Skin.Bad : Ui.ToneOf(e.Faction.ToLowerInvariant());
            var cell = Ui.Well(d, e.Art, x, y, CellW, CellH);
            cell.raycastTarget = true;
            if (e.Rare || commander) Ui.Accent(cell, tone);
            var sprite = ArtLibrary.Instance.Sprite("iso_" + e.Art + "_east");
            string kind = e.Rare ? $"Rare {e.Class}" : commander ? $"{e.Role} - {e.Class}" : e.Class;
            // a ship not met is its dark shape on the scanner and its class, nothing louder than the ships that have been met
            RectTransform dark = null, lit = null;
            if (!seen || motion != null)
            {
                dark = Ui.Box(cell.transform, "Unmet", 0, 0, CellW, CellH);
                var scope = Ui.Box(dark, "Scope", 10, 10, CellW - 20, 136);
                scope.gameObject.AddComponent<RectMask2D>();
                Scope.Ground(scope, CellW - 20, 136, tone);
                Picture(scope, sprite, -10, -10, Color.black);
                Text(dark, "Unknown", kind, Skin.Dim, Skin.Dim, e);
            }
            if (seen)
            {
                lit = Ui.Box(cell.transform, "Met", 0, 0, CellW, CellH);
                if (motion != null)
                {
                    lit.gameObject.AddComponent<RectMask2D>();
                    // it covers the scanner as the line uncovers it
                    Ui.Fill(lit, "Ground", 9, 9, CellW - 18, CellH - 18, Skin.Hex("0b0f16")).raycastTarget = false;
                }
                Picture(lit, sprite, 0, 0, Color.white);
                Text(lit, e.Name, kind, Skin.Text, e.Rare || commander ? tone : Skin.Brass, e);
                string left = yours.Contains(e.Art) ? destroyed > 0 ? "Yours" : "Yours to command" : commander ? "Dossier" : "";
                if (left != "") Ui.Stamp(lit, left, 12, 12, 212, CellW - 24, 14, TextAlignmentOptions.Left, commander ? Skin.BrassLight : Skin.Good);
                if (destroyed > 0) Ui.Stamp(lit, $"{destroyed} destroyed", 12, 12, e.Rare ? 194 : 212, CellW - 24, 14, e.Rare ? TextAlignmentOptions.Center : TextAlignmentOptions.Right, Skin.Dim);
                if (e.Rare)
                {
                    var frame = ArtLibrary.Instance.Sprite(FrameOf(e));
                    if (frame != null) Ui.Img(lit, "Frame", frame, 0, 0, CellW, CellH).raycastTarget = false;
                }
            }
            if (motion != null) Uncover(cell.transform, motion, lit, dark, at, e.Rare);

            string where = destroyed > 0 ? $"Met in battle, {destroyed} destroyed." : seen ? "Met in battle."
                : e.Rare ? "Not met yet. Rare: about one enemy ship in twenty."
                : commander ? "Not met yet. Its commander's dossier opens once you have." : "Not met yet.";
            Tip.On(cell, seen ? e.Name : $"{e.Faction} {e.Class.ToLowerInvariant()}", $"{(seen || !e.Rare && !commander ? e.Text + " " : "")}{where}");
            if (!seen || !commander) return;
            var relay = cell.gameObject.AddComponent<PointerRelay>();
            var over = Ui.Img(cell.transform, "Over", Skin.Select, -2, -2, CellW + 4, CellH + 4, Skin.BrassLight, true);
            over.raycastTarget = false;
            over.enabled = false;
            relay.Enter = () => over.enabled = true;
            relay.Exit = () => over.enabled = false;
            relay.Click = _ =>
            {
                Sfx.Play("sfx_click");
                ShowDossier(root, e, destroyed);
            };
        }

        /// <summary>What a rare variant's picture is framed in: gilt for a Gilded hull, a red banner for a Red Banner one.</summary>
        public static string FrameOf(LogEntry e) => e.Faction == "Ascendancy" ? "log_frame_gilded" : "log_frame_banner";

        static void Picture(Transform parent, Sprite sprite, float dx, float dy, Color color)
        {
            if (sprite == null) return;
            float sw = Mathf.Min(sprite.rect.width, CellW - 12), sh = sprite.rect.height * sw / sprite.rect.width;
            Ui.Img(parent, "Ship", sprite, dx + Mathf.Round((CellW - sw) / 2f), dy + Mathf.Round(8 + (140 - sh) / 2f), sw, sh, color).raycastTarget = false;
        }

        /// <summary>The name and the class. Every name is one size, met or not; a rare's text is centred, clear of the corners of its frame.</summary>
        static void Text(Transform parent, string title, string kind, Color ink, Color kindInk, LogEntry e)
        {
            Ui.Heading(parent, title, 12, 12, 150, CellW - 24, 40, e.Rare ? TextAlignmentOptions.Top : TextAlignmentOptions.TopLeft, ink).raycastTarget = false;
            if (e.Rare) Ui.Stamp(parent, kind, 12, 12, 176, CellW - 24, 14, TextAlignmentOptions.Center, kindInk);
            else Plain(parent, kind, 12, 194, CellW - 24, kindInk);
        }

        /// <summary>
        /// A stamp with none of its words explained or coloured: "Rival" on a commander is not the rival fleet of the race,
        /// and a count is not a sentence.
        /// </summary>
        static void Plain(Transform parent, string text, float x, float y, float w, Color ink)
            => Ui.Label(parent, text.ToUpperInvariant(), Skin.Stencil, 12, ink, x, y, w, 14, TextAlignmentOptions.Left).raycastTarget = false;

        /// <summary>The scan line crosses the cell and what it passes is known.</summary>
        static void Uncover(Transform cell, YardMotion motion, RectTransform lit, RectTransform dark, float at, bool framed)
        {
            var beam = ShapeGraphic.Create(cell, "Beam");
            Ui.Place(beam.rectTransform, 9, 9, CellW - 18, CellH - 18);
            var tag = framed ? Ui.Stamp(cell, "New", 12, 60, 212, CellW - 120, 14, TextAlignmentOptions.Center, Skin.BrassLight)
                : Ui.Stamp(cell, "New", 12, CellW - 62, 12, 50, 14, TextAlignmentOptions.Right, Skin.BrassLight);
            motion.Add(at, 0.7f, t =>
            {
                lit.sizeDelta = new Vector2(t >= 1f ? CellW : Mathf.Round(CellW * t), CellH);
                dark.gameObject.SetActive(t < 1f);
                tag.enabled = t >= 1f;
                beam.Clear();
                if (t > 0f && t < 1f) Scope.Beam(beam, Mathf.Clamp(Mathf.Round(CellW * t) - 9, 24, CellW - 20), CellH - 18, Skin.Cyan);
            });
            motion.Sound(at + 0.6f, "sfx_ui_fit", 0.5f);
        }

        // ---------------------------------------------------------------- a commander

        /// <summary>
        /// A commander you have met: who they are, how they fight, what they said. Their last words and what was taken from
        /// the wreck are filled in once you have destroyed their ship.
        /// </summary>
        static void ShowDossier(Transform root, LogEntry e, int destroyed)
        {
            var who = Dossiers.For(e.Art);
            if (who == null) return;
            var shade = Ui.Fill(root, "DossierShade", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.8f));
            shade.raycastTarget = true;
            const float w = 1320, left = 40, x0 = 316, colW = 780, x1 = 860, sideW = 420;
            var d = Ui.Plate(shade.transform, "Dossier", (Ui.RefW - w) / 2f, 100, w, 800).rectTransform;
            var face = Ui.Well(d, "Portrait", left, 34, 252, 248);
            var portrait = ArtLibrary.Instance.Sprite(who.Portrait);
            if (portrait != null) Ui.Img(face.transform, "Face", portrait, 8, 8, portrait.rect.width * 2, portrait.rect.height * 2).raycastTarget = false;
            Ui.PopHeader(d, "", who.Name, x: x0, closable: true, named: true);
            Plain(d, $"{e.Role}   /   {e.Faction}", x0, 30, 600, Skin.Bad);
            Ui.PopClose(d, "Back", () => Object.Destroy(shade.gameObject));
            Plain(d, who.Title, x0, 104, colW, Skin.BrassLight);
            Ui.Body(d, $"\"{who.Quote}\"", 32, x0, 140, w - x0 - 40, 140, TextAlignmentOptions.TopLeft, Skin.Hex("ffe0b0"));

            float y = 312;
            void Part(string title, string text, Color ink)
            {
                if (string.IsNullOrEmpty(text)) return;
                Ui.Stamp(d, title, 12, left, y, colW, 16, TextAlignmentOptions.Left, Skin.Brass);
                y += 24;
                y += Ui.TextHeight(Ui.Body(d, text, 16, left, y, colW, 60, TextAlignmentOptions.TopLeft, ink)) + 26;
            }
            Part("Known for", who.Trait, Skin.Text);
            Part("In battle", who.Tactic, Skin.Text);
            if (who.LastWords != "")
            {
                bool heard = destroyed > 0;
                Part("Last words", heard ? $"\"{who.LastWords}\"" : "None yet.", heard ? Skin.Hex("ffe0b0") : Skin.Dim);
                if (heard) Part("Afterwards", who.Epitaph, Skin.Text);
            }

            // their ship, and what came of it
            float sy = 312;
            var bay = Ui.Well(d, "Ship", x1, sy, sideW, 152);
            var sprite = ArtLibrary.Instance.Sprite("iso_" + e.Art + "_east");
            if (sprite != null) Ui.Img(bay.transform, "Art", sprite, 8, Mathf.Round((152 - sprite.rect.height) / 2f), sprite.rect.width, sprite.rect.height).raycastTarget = false;
            Ui.Label(bay.transform, e.Name.ToUpperInvariant(), Skin.Stencil, 12, Skin.Text, 156, 18, sideW - 168, 18);
            Ui.Stamp(bay.transform, e.Class, 12, 156, 40, sideW - 168, 16);
            Ui.Stamp(bay.transform, destroyed > 0 ? $"Destroyed {(destroyed == 1 ? "once" : destroyed + " times")}" : "Still out there", 12, 156, 116, sideW - 168, 16, TextAlignmentOptions.Left, destroyed > 0 ? Skin.Good : Skin.Bad);
            sy += 152 + 12;
            sy += Ui.TextHeight(Ui.Body(d, e.Text, 16, x1, sy, sideW, 60, TextAlignmentOptions.TopLeft, Skin.Dim)) + 26;
            if (who.Trophy != null)
            {
                Ui.Stamp(d, "Trophy", 12, x1, sy, sideW, 16, TextAlignmentOptions.Left, Skin.Brass);
                sy += 24;
                bool taken = destroyed > 0;
                var icon = Ui.Art(d, who.Trophy.Icon, x1, sy, 1f, taken ? Color.white : Color.black);
                if (taken) Tip.Relic(icon, who.Trophy);
                Ui.Label(d, taken ? who.Trophy.Name.ToUpperInvariant() : "UNKNOWN", Skin.Stencil, 12, taken ? Skin.Hex(Gloss.Relic) : Skin.Dim, x1 + 60, sy + 2, sideW - 60, 18);
                var text = Ui.Body(d, taken ? who.Trophy.Text : "Taken from the wreck.", 16, x1 + 60, sy + 24, sideW - 60, 40, TextAlignmentOptions.TopLeft, taken ? Skin.Text : Skin.Dim);
                sy += Mathf.Max(48, 24 + Ui.TextHeight(text)) + 26;
            }
            Ui.PopFooter(d, Mathf.Max(y, sy) - 26);
        }
    }
}
