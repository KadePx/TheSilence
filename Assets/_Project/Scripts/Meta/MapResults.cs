using System.Collections;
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
    public sealed partial class MapScreen
    {
        // One short award presentation per ending, including when Details is opened and closed mid-fill.
        bool presentedService;

        void ShowRunSummary(string title, List<HullDef> opened)
        {
            const int w = 1160, inset = 58, room = w - 2 * inset;
            bool won = run.Result == RunResult.Victory;
            var d = OpenDialog(w, 680, 0.9f, doc: true);
            var tone = won ? Skin.Hex("ffda82") : run.Result == RunResult.Outpaced ? Skin.Hex("ffb860") : Skin.Hex("ff8164");
            var ship = ResultBanner(d, title, tone, won);
            float y = 278;
            if (run.RenownGained > 0)
            {
                ShowServiceAward(d, ship, inset, y, room);
                y += 164;
            }

            // A single actionable lesson. The longer narrative and commander record live in Details.
            if (!won)
            {
                var lesson = LossLesson(run.LastDefeat);
                y += ResultLine(lesson.fact, Skin.Text, y);
                y += ResultLine(lesson.experiment, Skin.BrassLight, y) + 12;
            }
            float ResultLine(string text, Color color, float top)
            {
                var t = Ui.Label(d, text, Skin.Body, 32, color, inset, top, room, 80, TextAlignmentOptions.Center);
                float h = Mathf.Max(44, Ui.TextHeight(t));
                t.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
                return h;
            }

            string Starter(HullDef h) => string.IsNullOrEmpty(h.ShipName) ? h.Name : h.ShipName;
            string note = "";
            if (run.OpenedChorus) note = "Fleet unlocked    /    The Chorus";
            else if (opened.Any(h => h.Starter))
            {
                var names = opened.Where(h => h.Starter).Select(Starter);
                note = string.Join(" and ", names) + " can now appear in your starting deal.";
            }
            else if (!won)
            {
                var goal = Unlocks.NextGoal(run, content, Game.Profile);
                if (goal != null) note = $"{goal.Unlock} to unlock {Starter(goal)}.";
            }
            if (note != "")
            {
                if (!won) Ui.Fill(d, "Rule", inset, y, room, 1, Skin.Alpha(Skin.Brass, 0.42f));
                ResultCaption(d, note, run.OpenedChorus || opened.Count > 0 ? Skin.Good : Skin.Text,
                    inset, y + (won ? -6 : 10), room, TextAlignmentOptions.Center);
                y += won ? 42 : 56;
            }
            Ui.PopFooter(d, y, ("Details", () => ShowRunOver(true)), ("Main menu", Game.ToMenu), ("New run", Game.Replay));
        }

        static void ResultCaption(Transform parent, string text, Color color, float x, float y, float width,
            TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var line = Ui.Label(parent, text, Skin.Body, 32, color, x, y, width, 40, align);
            if (line.preferredWidth > width) line.fontSize = Skin.Snap(Skin.Body, 16);
        }

        // The actual flagship crosses a dusk sky. The horizon stays still for a lost fleet.
        RectTransform ResultBanner(RectTransform d, string title, Color tone, bool won)
        {
            const int w = 1092, h = 216;
            var header = Ui.Box(d, "Final voyage", 34, 36, w, h);
            var sky = ShapeGraphic.Create(header, "Horizon");
            Ui.Place(sky.rectTransform, 0, 0, w, h);
            var dark = Skin.Hex("090e1a");
            var dusk = won ? Skin.Hex("374463") : Skin.Hex("4c2432");
            sky.Quad(Vector2.zero, new Vector2(w, 0), new Vector2(w, h), new Vector2(0, h),
                dark, Skin.Hex("11172b"), dusk, dark);
            for (int i = 0; i < 76; i++)
            {
                int x = 412 + (i * 193 + i * i * 7) % 670, y = 8 + (i * 113 + i * i * 3) % 194;
                int size = i % 9 == 0 ? 3 : 2;
                sky.Rect(x, y, size, size, Skin.Alpha(Skin.Text, i % 5 == 0 ? 0.7f : 0.27f));
                if (i % 17 == 0) sky.Rect(x - 3, y, 8, 1, Skin.Alpha(tone, 0.72f));
            }

            // A pixel sun with striped lower edge and an eclipse for defeat. All scenery is a single static mesh.
            const int cx = 832, cy = 108;
            for (int a = 0; a < 360; a += 5)
            {
                Vector2 Ray(int deg, float r) => new Vector2(cx, cy) +
                    new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * r;
                sky.Quad(Ray(a, 64), Ray(a + 5, 64), Ray(a + 5, 106), Ray(a, 106),
                    Skin.Alpha(tone, 0.25f), Skin.Alpha(tone, 0.25f), Color.clear, Color.clear);
                if (a % 30 < 25) sky.Line(Ray(a, 94), Ray(a + 5, 94), 1, Skin.Alpha(tone, 0.5f));
                sky.Line(Ray(a, 96), Ray(a, a % 30 == 0 ? 105 : 99), a % 30 == 0 ? 3 : 1, Skin.Alpha(tone, 0.6f));
            }
            for (int y = -80; y < 80; y += 4)
            {
                int radius = 4 * Mathf.RoundToInt(Mathf.Sqrt(6400 - (y + 2) * (y + 2)) / 4f);
                if (y >= 16 && y % 12 == 0) continue;
                var light = Color.Lerp(tone, won ? Skin.Hex("e57940") : Skin.Hex("862337"), (y + 80) / 160f);
                sky.Rect(cx - radius, cy + y, radius * 2, 4, light);
                if (!won && Mathf.Abs(y + 6) < 72)
                {
                    int shadow = 4 * Mathf.RoundToInt(Mathf.Sqrt(5184 - (y + 6) * (y + 6)) / 4f);
                    sky.Rect(cx - shadow, cy + y, shadow * 2, 4, Skin.Hex("271729"));
                }
            }
            for (int i = 0; i < 17; i++)
            {
                int x = 596 + i * 75 % 425;
                sky.Rect(x, 130 + i * 34 % 78, 30 + i * 17 % 100, i % 3 + 1, Skin.Alpha(tone, 0.2f));
            }
            sky.Rect(0, h - 2, w, 2, Skin.Alpha(tone, 0.67f));
            sky.Rect(0, 0, w, 2, Skin.Alpha(tone, 0.36f));

            Ui.Stamp(header, $"{content.Faction.Name}    /    Sector {run.Sector}", 16, 32, 24, 598, 36,
                TextAlignmentOptions.Left, tone);
            var verdict = Ui.Label(header, title, Skin.Logo, 64, tone, 30, 56, 650, 90, TextAlignmentOptions.Left);
            if (verdict.preferredWidth > 650) verdict.fontSize = Skin.Snap(Skin.Logo, 32);
            string score = $"Score {RunRules.Score(run)}" + (run.NewBest ? "   /   New best" : "");
            if (won) score += $"   /   Battles won {run.BattlesWon}";
            ResultCaption(header, score, Skin.Text, 34, 150, 650);
            if (run.Flagship == null) return null;
            string art = FieldBattle.HullArt(Fleet.HullOf(content, run.Flagship));
            var sprite = ArtLibrary.Instance.Sprite("iso_" + art + "_east");
            if (sprite == null) return null;
            // The 136px hull frames have a transparent margin above and below their broadside.
            header.gameObject.AddComponent<RectMask2D>();
            int scale = sprite.rect.width <= 164 ? 2 : 1;
            float sw = sprite.rect.width * scale, sh = sprite.rect.height * scale;
            var portrait = Ui.Img(header, "Flagship", sprite, Mathf.Round(cx - sw / 2), Mathf.Round(cy - sh / 2), sw, sh,
                won ? Color.white : Skin.Hex("bc9092"));
            return portrait.rectTransform;
        }

        // Read the snapshot written by Unlocks.Record. Animation never pays XP or blocks a button.
        void ShowServiceAward(RectTransform d, RectTransform ship, float x, float y, float w)
        {
            int total = run.RenownAfter, previous = total - run.RenownGained;
            int rank = Accolades.Rank(total), oldRank = Accolades.Rank(previous);
            bool promoted = rank > oldRank, max = rank == Accolades.MaxRank;
            var p = Ui.Box(d, "Faction service", x, y, w, 138);
            var gold = Skin.BrassLight;
            var badge = ShapeGraphic.Create(p, "Commission");
            Ui.Place(badge.rectTransform, 0, 0, 104, 134);
            RankBadge.Draw(badge, rank);
            Ui.Heading(p, $"Rank {rank}", 32, 122, 0, 202, 56, TextAlignmentOptions.Left, gold);
            ResultCaption(p, $"+{run.RenownGained} renown", Skin.Text, 302, 10, 206, TextAlignmentOptions.Right);
            ResultCaption(p, RankBadge.Progress(total), Skin.Dim, 124, 84, 382);

            // One segment per point towards the same target shown by the next fleet picker.
            var earned = RankBadge.Bar(p, 124, 62, 382, 16, previous, total);
            Ui.Fill(p, "Rule", 534, 4, 1, 108, Skin.Alpha(Skin.Brass, 0.52f));
            var prize = Ui.Box(p, "Service reward", 564, 0, w - 564, 122);
            int count = rank - oldRank;
            string label = promoted ? (count > 1 ? "Accolades unlocked" : "Accolade unlocked") :
                max ? "All accolades unlocked" : "Next accolade";
            Ui.Stamp(prize, label, 12, 0, 0, 474, 24, TextAlignmentOptions.Left, Skin.BrassLight);
            if (max && !promoted)
            {
                for (int i = 2; i <= rank; i++)
                {
                    var relic = Accolades.AtRank(content, i);
                    if (relic != null) Tip.Relic(Ui.Art(prize, ArtOr(relic.Icon, "icon_relic"), (i - 2) * 92, 42), relic);
                }
            }
            else
            {
                for (int i = 0; i < Mathf.Max(1, count); i++)
                {
                    var relic = Accolades.AtRank(content, promoted ? oldRank + i + 1 : rank + 1);
                    if (relic == null) continue;
                    float top = count > 1 ? 24 + i * 46 : 34;
                    var item = Ui.Fill(prize, "Accolade", 0, top, 480, count > 1 ? 46 : 76, Color.clear);
                    var icon = Ui.Art(item.transform, ArtOr(relic.Icon, "icon_relic"), 0, 0, count > 1 ? 1 : 2);
                    var size = icon.rectTransform.rect.size;
                    int offset = count > 1 ? 68 : 108, width = 480 - offset;
                    Ui.Place(icon.rectTransform, Mathf.Round((offset - 12 - size.x) / 2), Mathf.Round((count > 1 ? 23 : 38) - size.y / 2), size.x, size.y);
                    var name = Ui.Heading(item.transform, relic.Name, 16, offset, 0, width, 42, TextAlignmentOptions.Left, promoted ? Skin.Good : Skin.Text);
                    Ui.FitHeading(name, width);
                    if (count <= 1) ResultCaption(item.transform, relic.AccoladeHint, Skin.Text, offset, 38, width);
                    Tip.On(item, relic.Name, () => Tip.RelicText(relic) +
                        $"\n\nSpend {Accolades.Cost} starting {content.Faction.ScrapName} on one relic before choosing your flagship.", Gloss.Relic);
                }
            }
            Ui.Fill(p, "Rule", 0, 136, w, 1, Skin.Alpha(Skin.Brass, 0.42f));
            if (presentedService) return;
            presentedService = true;
            if (!SettingsPanel.ReduceMotion)
                StartCoroutine(PresentService(earned, run.Result == RunResult.Victory ? ship : null, prize, previous, total, promoted));
        }

        static IEnumerator PresentService(RectTransform bar, RectTransform ship, RectTransform prize,
            int before, int after, bool promoted)
        {
            var end = ship != null ? ship.anchoredPosition : Vector2.zero;
            int from = Mathf.Min(bar.childCount, before);
            int to = Mathf.Min(bar.childCount, after);
            var tint = promoted ? prize.gameObject.AddComponent<CanvasGroup>() : null;
            var glint = promoted && SettingsPanel.Flash ? ShapeGraphic.Create(bar.parent, "Rank glint") : null;
            if (glint != null) Ui.Place(glint.rectTransform, 0, 0, 104, 130);
            bool sounded = false;
            for (float elapsed = 0; bar != null && bar.gameObject.activeInHierarchy; elapsed += Time.unscaledDeltaTime)
            {
                float t = Mathf.Clamp01(elapsed / 0.86f);
                if (ship != null)
                    ship.anchoredPosition = end + Vector2.left * Mathf.Round(36 * Mathf.Pow(1 - t, 3));
                float fill = Mathf.Lerp(from, to, Mathf.Clamp01(t / 0.7f));
                for (int i = from; i < to; i++)
                {
                    var segment = (RectTransform)bar.GetChild(i);
                    segment.localScale = new Vector3(Mathf.Clamp01(fill - i), 1, 1);
                }
                if (tint != null) tint.alpha = Mathf.Lerp(0.32f, 1f, Mathf.InverseLerp(0.44f, 0.78f, t));
                if (glint != null && t >= 0.53f)
                {
                    glint.Clear();
                    // A brief gold catch on opposite corners of the badge as the last segment lands.
                    for (int i = 0; i < 2; i++)
                    {
                        float phase = Mathf.Clamp01((t - 0.53f - i * 0.11f) / 0.36f);
                        int r = Mathf.RoundToInt(14 * Mathf.Sin(phase * Mathf.PI));
                        if (r <= 0) continue;
                        int x = i == 0 ? 10 : 94, y = i == 0 ? 16 : 80;
                        glint.Rect(x - r, y - 1, 2 * r, 2, Skin.BrassLight);
                        glint.Rect(x - 1, y - r, 2, 2 * r, Skin.BrassLight);
                        glint.Rect(x - r / 4, y - r / 4, r / 2, r / 2, Color.white);
                    }
                }
                if (!sounded && t >= 0.69f)
                {
                    if (promoted) Sfx.Play("sfx_coin", 0.50f);
                    sounded = true;
                }
                if (t >= 1)
                {
                    if (glint != null) Destroy(glint.gameObject);
                    yield break;
                }
                yield return null;
            }
        }
    }
}
