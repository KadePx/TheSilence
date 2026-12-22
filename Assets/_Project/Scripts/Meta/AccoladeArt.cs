using Silence.Core.Run;
using Silence.View;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>A faction's rank, drawn the same on the results screen and in the flagship picker.</summary>
    static class RankBadge
    {
        /// <summary>The shield with a chevron per rank. At full size it fills 104x134; <paramref name="cold"/> strikes it in dull steel.</summary>
        public static void Draw(ShapeGraphic g, int rank, float size = 1f, Vector2 at = default, bool cold = false)
        {
            Vector2 P(float x, float y) => at + new Vector2(Mathf.Round(x * size), Mathf.Round(y * size));
            Color rim = cold ? Skin.Hex("5b6680") : Skin.Brass, face = cold ? Skin.Hex("1d2436") : Skin.Hex("382d1b");
            Color lit = cold ? Skin.Hex("8c98b0") : Skin.BrassLight, shaded = cold ? Skin.Hex("67728a") : Skin.Brass;
            // Three inset faces give the badge a stepped rim.
            void Shield(int inset, Color color)
            {
                int l = 9 + inset, r = 95 - inset, cap = 14 + inset, baseY = 82 - inset;
                g.Quad(P(l, cap), P(r, cap), P(r, baseY), P(l, baseY), color);
                g.Tri(P(l, baseY), P(r, baseY), P(52, 108 - inset), color);
            }
            Shield(0, rim);
            Shield(3, Skin.PlateLo);
            Shield(6, face);
            for (int i = 0; i < rank; i++)
            {
                int y = 46 + (rank - 1) * 6 - i * 12;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int x = 52 + sign * 27;
                    g.Quad(P(52, y), P(x, y + 10), P(x, y + 17), P(52, y + 7), sign < 0 ? lit : shaded);
                }
            }
        }

        /// <summary>One segment per point of renown towards the next rank. Points past <paramref name="before"/> are the newly earned ones.</summary>
        public static RectTransform Bar(Transform parent, float x, float y, int width, int height, int before, int total)
        {
            int rank = Accolades.Rank(total), target = Accolades.Required(Mathf.Min(rank + 1, Accolades.MaxRank));
            var bar = Ui.Box(parent, "Renown", x, y, width, height);
            for (int i = 0; i < target; i++)
            {
                int left = i * width / target, right = (i + 1) * width / target - 4;
                var tint = i >= total ? Skin.Hex("40372c") : i < before ? Skin.Brass : Skin.BrassLight;
                Ui.Fill(bar, "Segment", left, 0, right - left, height, tint);
            }
            return bar;
        }

        public static string Progress(int total)
        {
            int rank = Accolades.Rank(total);
            return rank == Accolades.MaxRank ? $"{total} renown   /   Max rank" : $"{total} / {Accolades.Required(rank + 1)} to Rank {rank + 1}";
        }

        /// <summary>
        /// An accolade not earned yet: a decoration still under seal, in the 56 px an earned one gives to its relic.
        /// The steel shield carries the rank that opens it.
        /// </summary>
        public static void Sealed(Transform card, int rank, Color ribbon)
        {
            var g = ShapeGraphic.Create(card, "Sealed");
            Ui.Place(g.rectTransform, 10, 8, 56, 80);
            Color cloth = Color.Lerp(Skin.Ink, ribbon, 0.34f), fold = Color.Lerp(Skin.Ink, ribbon, 0.2f), thread = Color.Lerp(Skin.Ink, ribbon, 0.55f);
            // a ribbon over a steel bar, narrowing to the ring of the medal
            g.Rect(12, 2, 32, 4, Skin.Hex("67728a"));
            g.Rect(12, 6, 32, 2, Skin.Hex("343d52"));
            g.Quad(new Vector2(14, 8), new Vector2(28, 8), new Vector2(28, 32), new Vector2(20, 26), cloth);
            g.Quad(new Vector2(28, 8), new Vector2(42, 8), new Vector2(36, 26), new Vector2(28, 32), fold);
            g.Rect(26, 8, 4, 20, thread);
            Draw(g, rank, 0.46f, new Vector2(4, 20), cold: true);
            // two straps across the shield and the wax that holds them
            var strap = Skin.Hex("2b3347");
            g.Line(new Vector2(7, 36), new Vector2(49, 62), 4, strap);
            g.Line(new Vector2(49, 36), new Vector2(7, 62), 4, strap);
            Wax(g, new Vector2(28, 50), 9, Skin.Hex("5e1f27"));
            Wax(g, new Vector2(28, 49), 7, Skin.Hex("8e303a"));
            g.Rect(26, 45, 4, 9, Skin.Hex("5e1f27"));
            g.Rect(23, 48, 10, 3, Skin.Hex("5e1f27"));
        }

        static void Wax(ShapeGraphic g, Vector2 c, int radius, Color color)
        {
            for (int y = -radius; y < radius; y += 2)
            {
                int half = 2 * Mathf.RoundToInt(Mathf.Sqrt(radius * radius - (y + 1) * (y + 1)) / 2f);
                g.Rect(c.x - half, c.y + y, half * 2, 2, color);
            }
        }
    }

    /// <summary>One pass of light across an accolade the first time it is shown. It is over in under a second and never comes back.</summary>
    sealed class Shimmer : MonoBehaviour
    {
        const float Sweep = 0.62f;
        const int Band = 8;
        static readonly float[] Strength = { 0.07f, 0.18f, 0.42f, 0.18f, 0.07f };

        ShapeGraphic light;
        float start, width, height;

        public static void Play(RectTransform card, float delay)
        {
            if (SettingsPanel.ReduceMotion || !SettingsPanel.Flash) return;
            var size = card.rect.size;
            // kept inside the riveted rim
            var clip = Ui.Box(card, "Shimmer", 8, 8, size.x - 16, size.y - 16);
            clip.gameObject.AddComponent<RectMask2D>();
            var s = clip.gameObject.AddComponent<Shimmer>();
            s.width = size.x - 16;
            s.height = size.y - 16;
            s.light = ShapeGraphic.Create(clip, "Light");
            Ui.Place(s.light.rectTransform, 0, 0, s.width, s.height);
            s.start = Time.unscaledTime + delay;
        }

        void Update()
        {
            float t = (Time.unscaledTime - start) / Sweep;
            if (t < 0) return;
            if (t >= 1 || SettingsPanel.ReduceMotion)
            {
                Destroy(gameObject);
                return;
            }
            light.Clear();
            float lean = height / 2, span = Strength.Length * Band;
            float x = 4 * Mathf.Round(Mathf.Lerp(-span - lean, width, Mathf.SmoothStep(0, 1, t)) / 4);
            for (int i = 0; i < Strength.Length; i++)
            {
                float left = x + i * Band;
                light.Quad(new Vector2(left + lean, 0), new Vector2(left + lean + Band, 0), new Vector2(left + Band, height), new Vector2(left, height),
                    Skin.Alpha(Skin.BrassLight, Strength[i]));
            }
        }
    }
}
