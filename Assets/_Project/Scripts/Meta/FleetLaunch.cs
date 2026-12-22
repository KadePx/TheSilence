using System;
using System.Collections;
using System.Collections.Generic;
using Silence.View;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>
    /// A ship of the fleet seen from the side with its engines cold until <see cref="Ignite"/>. The flames are the ones drawn
    /// in the sprite: they are held back inside the nozzles and slide out whole, so no pixel is ever stretched.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class EngineArt : MaskableGraphic
    {
        /// <summary>Where a sprite's flames are, in its own pixels from the top left: rows and columns, the last ones not included.</summary>
        readonly struct Flame
        {
            public readonly int Top, Bottom, Tip, Nozzle;
            public Flame(int top, int bottom, int tip, int nozzle) { Top = top; Bottom = bottom; Tip = tip; Nozzle = nozzle; }
        }

        static Flame F(int top, int bottom, int tip, int nozzle) => new Flame(top, bottom, tip, nozzle);

        // Read off the east-facing sprite of every hull that can fly for the player. Measure again if one is redrawn;
        // a ship that is not listed simply keeps its engines lit.
        static readonly Dictionary<string, Flame[]> Drawn = new Dictionary<string, Flame[]>
        {
            ["asc_cruiser"] = new[] { F(59, 61, 6, 23), F(61, 68, 6, 24), F(73, 75, 6, 23), F(75, 83, 6, 24) },
            ["asc_edict"] = new[] { F(55, 66, 4, 26), F(68, 78, 4, 26) },
            ["asc_penance"] = new[] { F(51, 59, 13, 20), F(62, 70, 13, 20), F(74, 75, 20, 25), F(75, 86, 20, 26), F(86, 87, 20, 25) },
            ["asc_battleship"] = new[] { F(47, 58, 6, 17), F(58, 68, 6, 17), F(68, 72, 6, 17), F(72, 81, 6, 19), F(81, 85, 6, 17) },
            ["con_longpromise"] = new[] { F(58, 74, 7, 15), F(74, 85, 7, 15), F(83, 86, 20, 27), F(86, 87, 19, 27), F(87, 96, 18, 27) },
            ["con_quorum"] = new[] { F(60, 71, 5, 29), F(71, 80, 5, 29), F(80, 91, 5, 29) },
            ["con_freetrader"] = new[] { F(52, 59, 18, 32), F(59, 60, 28, 32), F(63, 66, 11, 25), F(66, 72, 11, 32), F(72, 73, 26, 32), F(76, 85, 11, 25) },
            ["con_commoncause"] = new[] { F(48, 60, 15, 32), F(61, 72, 11, 32), F(72, 75, 11, 29), F(77, 90, 10, 29) },
            ["cho_cantor"] = new[] { F(65, 73, 2, 19), F(77, 86, 2, 21) },
            ["cho_dirge"] = new[] { F(48, 52, 11, 22), F(62, 66, 11, 17), F(72, 75, 11, 17), F(85, 90, 11, 20) },
            ["cho_bile"] = new[] { F(58, 71, 5, 33), F(71, 73, 5, 28), F(73, 76, 5, 33) },
            // the escorts and the hulls the yards sell
            ["asc_blade"] = new[] { F(66, 82, 7, 29) },
            ["asc_verdict"] = new[] { F(55, 64, 7, 27), F(67, 76, 7, 27) },
            ["asc_bastion"] = new[] { F(64, 72, 13, 25), F(76, 84, 13, 25) },
            ["con_frigate"] = new[] { F(52, 61, 10, 19), F(61, 63, 8, 19), F(63, 64, 7, 19), F(64, 76, 7, 16), F(76, 84, 9, 18), F(84, 87, 9, 19) },
            ["con_skiff"] = new[] { F(44, 55, 21, 30), F(63, 75, 11, 25), F(78, 90, 11, 25) },
            ["con_menders"] = new[] { F(60, 89, 7, 23) },
            ["cho_chorister"] = new[] { F(52, 61, 8, 14), F(61, 70, 8, 14), F(70, 79, 11, 15) },
        };

        // The Brood's vents have no flame in the drawing, so theirs is made here.
        static readonly Dictionary<string, Flame[]> Vents = new Dictionary<string, Flame[]>
        {
            ["cho_brood"] = new[] { F(53, 60, 4, 14), F(65, 73, 4, 14), F(77, 84, 4, 14) },
        };

        static readonly Flame[] None = new Flame[0];
        static readonly float[] Stages = { 0f, 0.35f, 0.7f, 1f };
        const float StageTime = 0.07f;

        Sprite sprite;
        Flame[] flames = None, vents = None;
        ShapeGraphic jet;
        Color ink;
        int stage, target, longest;
        float next;

        public override Texture mainTexture => sprite != null ? sprite.texture : base.mainTexture;

        /// <param name="art">The hull's field art, without the prefix or facing.</param>
        public static EngineArt Create(Transform parent, Sprite sprite, string art, float x, float y, float scale, Color ink)
        {
            var rt = Ui.Box(parent, "Art", x, y, sprite.rect.width * scale, sprite.rect.height * scale);
            var ship = rt.gameObject.AddComponent<EngineArt>();
            ship.raycastTarget = false;
            ship.sprite = sprite;
            ship.ink = ink;
            if (Drawn.TryGetValue(art, out var drawn)) ship.flames = drawn;
            if (Vents.TryGetValue(art, out var made))
            {
                ship.vents = made;
                ship.jet = ShapeGraphic.Create(rt, "Vents");
            }
            foreach (var f in ship.flames) ship.longest = Mathf.Max(ship.longest, f.Nozzle - f.Tip);
            return ship;
        }

        public void Ignite() => Head(Stages.Length - 1);
        public void Quench() => Head(0);

        /// <summary>Already burning, with no warming up: a ship that arrives under way.</summary>
        public void Burn()
        {
            target = Stages.Length - 1;
            Show(target);
        }

        void Head(int to)
        {
            if (target == to) return;
            target = to;
            if (SettingsPanel.ReduceMotion) Show(to);
            else next = Time.unscaledTime;
        }

        void Update()
        {
            if (stage == target || Time.unscaledTime < next) return;
            next = Time.unscaledTime + StageTime;
            Show(stage + (target > stage ? 1 : -1));
        }

        void Show(int to)
        {
            stage = to;
            SetVerticesDirty();
            if (jet == null) return;
            jet.Clear();
            foreach (var (nozzle, half) in Nozzles()) Cone(jet, nozzle, half, 20 * Stages[stage], ink, 1);
        }

        /// <summary>The middle and half height of each engine, in layout pixels from this ship's top left.</summary>
        public IEnumerable<(Vector2 nozzle, float half)> Nozzles()
        {
            float k = rectTransform.rect.width / sprite.rect.width;
            foreach (var f in vents.Length > 0 ? vents : flames)
                if (f.Bottom - f.Top >= 4) // the slivers beside a flame are not engines
                    yield return (new Vector2(f.Nozzle, (f.Top + f.Bottom) / 2f) * k, Mathf.Min(5, (f.Bottom - f.Top) / 2f) * k);
        }

        /// <summary>A stepped flame pointing left with a white heart.</summary>
        public static void Cone(ShapeGraphic g, Vector2 nozzle, float half, float length, Color ink, float alpha)
        {
            if (length < 1) return;
            for (float y = -half; y < half; y += 2)
            {
                float reach = Mathf.Round(length * (1 - Mathf.Abs(y + 1) / (half + 1)));
                g.Rect(nozzle.x - reach, nozzle.y + y, reach, 2, Skin.Alpha(ink, 0.75f * alpha));
                float heart = Mathf.Round(reach * 0.45f);
                if (Mathf.Abs(y + 1) < half * 0.6f) g.Rect(nozzle.x - heart, nozzle.y + y, heart, 2, Skin.Alpha(Color.white, 0.85f * alpha));
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (sprite == null) return;
            int w = (int)sprite.rect.width, h = (int)sprite.rect.height;
            int back = Mathf.RoundToInt(longest * (1 - Stages[stage]));
            // the hull is everything outside the flames, one band of rows at a time
            int top = 0;
            while (top < h)
            {
                int bottom = h;
                foreach (var f in flames)
                {
                    if (f.Top > top) bottom = Mathf.Min(bottom, f.Top);
                    if (f.Bottom > top) bottom = Mathf.Min(bottom, f.Bottom);
                }
                int x = 0;
                while (true)
                {
                    Flame? hole = null;
                    foreach (var f in flames)
                        if (f.Top <= top && f.Bottom > top && f.Tip >= x && (hole == null || f.Tip < hole.Value.Tip)) hole = f;
                    if (hole == null) break;
                    Cell(vh, x, hole.Value.Tip, top, bottom, 0);
                    x = hole.Value.Nozzle;
                }
                Cell(vh, x, w, top, bottom, 0);
                top = bottom;
            }
            foreach (var f in flames) Cell(vh, f.Tip, f.Nozzle - back, f.Top, f.Bottom, back);
        }

        /// <summary>A block of the sprite's own pixels, drawn <paramref name="shift"/> pixels right of where it was painted.</summary>
        void Cell(VertexHelper vh, int left, int right, int top, int bottom, int shift)
        {
            if (right <= left || bottom <= top) return;
            Rect box = rectTransform.rect, r = sprite.rect;
            float kx = box.width / r.width, ky = box.height / r.height;
            float tw = sprite.texture.width, th = sprite.texture.height;
            int i = vh.currentVertCount;
            void Corner(int x, int y) => vh.AddVert(new Vector3(box.xMin + (x + shift) * kx, box.yMax - y * ky), color,
                new Vector2((r.xMin + x) / tw, (r.yMax - y) / th));
            Corner(left, top);
            Corner(right, top);
            Corner(right, bottom);
            Corner(left, bottom);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }

    /// <summary>
    /// The chosen flagship burns out of its card and off the screen, then the run starts. Any key or click starts it at
    /// once, and with Reduce motion on it starts without this.
    /// </summary>
    sealed class FleetLaunch : MonoBehaviour
    {
        const float Hold = 0.13f, Length = 0.56f;
        const int Stars = 48;

        static float Dt => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);

        public static void Play(RectTransform shade, RectTransform panel, EngineArt ship, Color ink, Action begin)
        {
            if (SettingsPanel.ReduceMotion || ship == null)
            {
                begin();
                return;
            }
            // nothing behind the launch answers any more, Back and its Escape included
            if (!panel.TryGetComponent(out CanvasGroup group)) group = panel.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            shade.gameObject.AddComponent<FleetLaunch>().StartCoroutine(Fly(shade, group, ship, ink, begin));
        }

        static IEnumerator Fly(RectTransform shade, CanvasGroup panel, EngineArt ship, Color ink, Action begin)
        {
            Sfx.Play("sfx_engine", 1f, 0f, 0f);
            Sfx.Play("sfx_jump", 0.8f, -0.2f, 0.02f);
            ship.Ignite();
            // Dark sky behind the panel, so the menu never shows through as the panel fades.
            var sky = Ui.Fill(shade, "Launch sky", 0, 0, Ui.RefW, Ui.RefH, Color.clear);
            sky.transform.SetAsFirstSibling();
            var wake = ShapeGraphic.Create(shade, "Launch wake");
            var hull = ship.rectTransform;
            hull.SetParent(shade, true);
            var home = hull.anchoredPosition;
            var cover = Ui.Fill(shade, "Launch fade", 0, 0, Ui.RefW, Ui.RefH, Color.clear);
            var nozzles = new List<(Vector2 nozzle, float half)>(ship.Nozzles());
            float away = Ui.RefW - home.x + 60;

            int pressed = Time.frameCount;
            for (float at = 0; at < Length; at += Dt)
            {
                if (Time.frameCount != pressed && Typewriter.AnyPress()) break;
                float t = at / Length;
                sky.color = Skin.Alpha(Color.black, Mathf.Clamp01(at / 0.06f));
                panel.alpha = 1 - Mathf.Clamp01(at / 0.24f);
                // it settles back on its engines for a moment, then goes
                float run = Mathf.Clamp01((at - Hold) / (Length - Hold));
                float x = run > 0 ? away * run * run * run : -Mathf.Round(8 * Mathf.Sin(Mathf.PI * at / Hold));
                hull.anchoredPosition = new Vector2(Mathf.Round(home.x + x), home.y);

                wake.Clear();
                for (int i = 0; i < Stars; i++)
                {
                    // spread evenly with no rows showing (steps of the plastic number); the nearer ones pass faster
                    int near = 1 + i % 3;
                    float sx = Mathf.Repeat(i * 0.7549f, 1) * (Ui.RefW + 780) - 260 * near * run * run;
                    wake.Rect(Mathf.Round(sx), Mathf.Round(Mathf.Repeat(i * 0.5698f, 1) * Ui.RefH), 2 + 2 * Mathf.Round(20 * near * run), 2, Skin.Alpha(Color.white, 0.2f * near * (1 - panel.alpha)));
                }
                var from = new Vector2(hull.anchoredPosition.x, -home.y);
                float reach = 24 * Mathf.Clamp01(at / Hold) + 420 * run * run;
                for (int n = 0; n < nozzles.Count; n++)
                {
                    var p = from + nozzles[n].nozzle;
                    EngineArt.Cone(wake, p, nozzles[n].half, reach, ink, 0.6f);
                    // sparks left behind along the path it has flown
                    for (int i = 0; i < 9; i++)
                    {
                        float back = x * (i + 1) / 10f;
                        if (back < 24) continue;
                        int size = 2 + (i * 5 + n) % 3 * 2;
                        wake.Rect(Mathf.Round(p.x - back), Mathf.Round(p.y + (i * 13 + n * 7) % 23 - 11), size, size, Skin.Alpha(ink, 0.8f * (1 - i / 9f)));
                    }
                }
                cover.color = Skin.Alpha(Color.black, Mathf.InverseLerp(0.74f, 1f, t));
                yield return null;
            }
            cover.color = Color.black;
            begin();
        }
    }
}
