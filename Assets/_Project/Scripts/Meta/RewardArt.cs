using Silence.Data;
using Silence.View;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>Decorative plates under the reward art. Only the orbit moves, never the input surface.</summary>
    public sealed class RewardArt : MonoBehaviour, IPointerExitHandler
    {
        ShapeGraphic spark;
        Vector2 centre;
        Color tint;
        float start;
        bool hovered;
        int newMark;
        bool highlights;

        public static ShapeGraphic Sky(Transform parent, float x, float y, float w, float h, Color tone)
        {
            var g = ShapeGraphic.Create(parent, "Reward sky");
            Ui.Place(g.rectTransform, x, y, w, h);
            var night = Skin.Hex("080e1b");
            var dusk = Color.Lerp(night, tone, 0.19f);
            g.Quad(Vector2.zero, new Vector2(w, 0), new Vector2(w, h), new Vector2(0, h), night, night, dusk, dusk);
            for (int i = 0; i < 32; i++)
            {
                int px = 6 + (i * 163 + i * i * 5) % (int)(w - 12);
                int py = 6 + (i * 37 + i * i * 3) % (int)(h - 12);
                g.Rect(px, py, 2, 2, Skin.Alpha(tone, i % 4 == 0 ? 0.6f : 0.23f));
            }
            g.Rect(0, h - 2, w, 2, Skin.Alpha(tone, 0.46f));
            return g;
        }

        public static void UpgradeTrack(Transform parent, float x, float y, int mark, bool illuminate = false)
        {
            var g = ShapeGraphic.Create(parent, "Upgrade marks");
            Ui.Place(g.rectTransform, x, y, 54, 12);
            for (int i = 1; i <= 3; i++)
            {
                int l = (i - 1) * 18;
                var tone = i < mark ? Skin.BrassLight : i == mark ? Skin.Good : Skin.Faint;
                g.Quad(new Vector2(l + 4, 0), new Vector2(l + 18, 0), new Vector2(l + 14, 10), new Vector2(l, 10), tone);
            }
            if (!illuminate || SettingsPanel.ReduceMotion || !SettingsPanel.Flash) return;
            var effect = g.gameObject.AddComponent<RewardArt>();
            effect.spark = ShapeGraphic.Create(g.transform, "New mark");
            Ui.Place(effect.spark.rectTransform, 0, 0, 54, 12);
            effect.newMark = mark;
            effect.start = Time.unscaledTime;
        }

        // A dial the relic or service badge sits in. Broken red spokes mark a cursed relic.
        public static void Dial(Button card, Color tone, int index, bool cursed = false)
        {
            float width = ((RectTransform)card.transform).rect.width;
            float x = Mathf.Round(width / 2);
            DialFace(card.transform, width, tone, cursed);
            if (SettingsPanel.ReduceMotion) return;
            var effect = card.gameObject.AddComponent<RewardArt>();
            effect.centre = new Vector2(x, 86);
            effect.highlights = SettingsPanel.Flash;
            effect.tint = tone;
            effect.spark = ShapeGraphic.Create(card.transform, "Orbital glint");
            Ui.Place(effect.spark.rectTransform, 0, 0, width, 160);
            effect.start = Time.unscaledTime + index * 0.06f;
            ChoiceAudio.OnDwell(card, effect.Inspect);
        }

        public static void DialFace(Transform parent, float width, Color tone, bool cursed)
        {
            float x = Mathf.Round(width / 2);
            var g = Sky(parent, 12, 12, width - 24, 148, tone);
            var c = new Vector2(x - 12, 74);
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI / 24;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var end = new Vector2(Mathf.Cos(a + Mathf.PI / 24), Mathf.Sin(a + Mathf.PI / 24));
                var glow = Skin.Alpha(tone, 0.24f);
                g.Quad(c, c, c + end * 70, c + dir * 70, glow, glow, Color.clear, Color.clear);
                if (i % 12 != 11)
                    g.Line(c + dir * 55, c + end * 55, 2, Skin.Alpha(tone, 0.53f));
                bool major = i % 6 == 0;
                if (cursed && major)
                    g.Tri(c + dir * 70, c + end * 53, c + dir * 53, tone);
                else
                    g.Line(c + dir * 60, c + dir * (major ? 68 : 63), major ? 3 : 1, Skin.Alpha(tone, major ? 1 : 0.48f));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float end = c.x - 16;
                var tip = c + Vector2.right * side * 78;
                g.Line(tip, c + Vector2.right * side * end, 1, Skin.Alpha(tone, 0.55f));
                g.Quad(tip + Vector2.up * 5, tip + Vector2.right * 5, tip - Vector2.up * 5, tip - Vector2.right * 5, tone);
            }
        }

        /// <summary>A crew perk's icon, or a small two-tone insignia when its art is missing.</summary>
        public static void Perk(Transform parent, string id, float centreX, Color tone)
        {
            var art = ArtLibrary.Instance == null ? null : ArtLibrary.Instance.Sprite("perk_" + id);
            if (art != null)
            {
                float side = art.rect.width * 2;
                Ui.Img(parent, "Perk icon", art, Mathf.Round(centreX - side / 2), Mathf.Round(86 - side / 2), side, side).raycastTarget = false;
                return;
            }
            var rows = id switch
            {
                "fleet_footed" => new[] {
                    "           ++", "         ++# ", "      +++##  ", "   +++####   ", " ++#####     ",
                    "  ###   ++   ", "   ++++##    ", "  ######     ", " ++   +      ", "  +++#       ", " ###         ", "++           " },
                "hardened_shields" => new[] {
                    "     +++     ", "  +++###+++  ", "++#########++", "+##### #####+", "+####   ####+",
                    "+##       ##+", " +###   ###+ ", " +#### ####+ ", "  +#######+  ", "   +#####+   ", "    ++#++    ", "      +      " },
                "opening_salvo" => new[] {
                    "      +      ", " +    #    + ", " #  + # +  # ", "  #  ###  #  ", "    #+++#    ",
                    "++##+++++##++", "    #+++#    ", "  #  ###  #  ", " #   # #   # ", " +   # #   + ", "    ## ##    ", "   ++   ++   " },
                _ => new[] {
                    "     +++     ", "    +###+    ", " ++ +###+ ++ ", "+##+ ### +##+", "+##+     +##+",
                    " ##  +++  ## ", "    +###+    ", "++ +#####+ ++", "## +#####+ ##", "## +#####+ ##", "   +#####+   ", "    +++++    " }
            };
            var g = ShapeGraphic.Create(parent, "Perk crest");
            Ui.Place(g.rectTransform, Mathf.Round(centreX - 39), 50, 78, 72);
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                    if (rows[y][x] != ' ') g.Rect(6 * x, 6 * y, 6, 6, rows[y][x] == '+' ? Color.white : tone);
        }

        void Inspect()
        {
            if (spark == null || SettingsPanel.ReduceMotion) return;
            hovered = true;
            start = Time.unscaledTime;
            spark.enabled = enabled = true;
        }

        public void OnPointerExit(PointerEventData data)
        {
            if (!hovered || spark == null) return;
            hovered = false;
            spark.enabled = enabled = false;
        }

        void Update()
        {
            float elapsed = Time.unscaledTime - start;
            if (elapsed < 0) return;
            float t = Mathf.Clamp01(elapsed / (hovered ? 0.30f : 0.54f));
            if (t >= 1)
            {
                spark.enabled = enabled = false;
                return;
            }
            spark.Clear();
            if (newMark > 0)
            {
                int x = Mathf.RoundToInt((newMark - 1) * 18 * Mathf.Min(1, t * 2)) + 9;
                int span = Mathf.RoundToInt(8 * Mathf.Sin(t * Mathf.PI));
                spark.Rect(x - span, 4, span * 2, 2, Color.white);
                spark.Rect(x - 1, 5 - span, 2, span * 2, Color.white);
                return;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 7; k++)
                {
                    float a = (t - 1) * Mathf.PI - k * 0.055f;
                    var p = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (55 * side);
                    int x = Mathf.RoundToInt(p.x), y = Mathf.RoundToInt(p.y);
                    spark.Rect(x - 2, y - 2, 4, 4, Skin.Alpha(tint, 1 - k / 7f));
                    if (k == 0 && highlights)
                    {
                        spark.Rect(x - 6, y - 1, 12, 2, Color.white);
                        spark.Rect(x - 1, y - 6, 2, 12, Color.white);
                    }
                }
            }
        }
    }
}
