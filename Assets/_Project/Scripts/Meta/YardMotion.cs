using System;
using System.Collections.Generic;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>
    /// What moves in the yard after a purchase. The purchase is already paid for, saved and drawn when this starts: it only
    /// plays how the yard came to look like that. Nothing here takes a click or waits for one; any press ends all of it at
    /// once, the next purchase draws over it, and with Reduce motion on only the sounds are kept.
    /// </summary>
    public sealed class YardMotion : MonoBehaviour
    {
        sealed class Part
        {
            public float From, Length;
            public Action Begin;
            public Action<float> Draw;
        }

        readonly List<Part> parts = new List<Part>();
        float clock;

        public static YardMotion On(RectTransform dialog) => dialog.gameObject.AddComponent<YardMotion>();

        /// <summary>
        /// <paramref name="draw"/> gets 0 to 1 over <paramref name="length"/> seconds, starting after <paramref name="from"/>;
        /// at 1 it must leave things as they are when nothing moves. <paramref name="begin"/> runs once as it starts (a sound).
        /// </summary>
        public void Add(float from, float length, Action<float> draw, Action begin = null)
        {
            if (SettingsPanel.ReduceMotion)
            {
                draw?.Invoke(1f);
                draw = null;
            }
            else draw?.Invoke(0f);
            parts.Add(new Part { From = from, Length = Mathf.Max(0.01f, length), Draw = draw, Begin = begin });
        }

        public void Sound(float at, string clip, float volume = 1f, float pan = 0f) => Add(at, 0f, null, () => Sfx.Play(clip, volume, pan, 0.02f));

        void Update()
        {
            // a slow frame (the yard was just drawn again) does not eat the start of it
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            // the press that bought it is over by the second frame; the next one means "get on with it"
            bool skip = clock > 0f && Typewriter.AnyPress();
            clock += dt;
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                if (skip) { p.Draw?.Invoke(1f); continue; }
                if (clock < p.From) continue;
                p.Begin?.Invoke();
                p.Begin = null;
                float t = Mathf.Clamp01((clock - p.From) / p.Length);
                p.Draw?.Invoke(t);
                if (t >= 1f) parts.RemoveAt(i--);
            }
            if (skip) parts.Clear();
            if (parts.Count == 0) enabled = false;
        }

        // ---------------------------------------------------------------- the pieces

        /// <summary>A sum counts down to what is left, with what was spent beside it.</summary>
        public void Spend(TextMeshProUGUI number, int from, int to)
        {
            var home = number.rectTransform;
            var parent = (RectTransform)home.parent;
            float x = home.anchoredPosition.x + 16f * from.ToString().Length + 16f, y = -home.anchoredPosition.y;
            var spent = Ui.Number(parent, $"-{from - to}", 32, x, y, 160, 34, TextAlignmentOptions.Left, Skin.Warn);
            Add(0f, 0.55f, t =>
            {
                number.text = Mathf.RoundToInt(Mathf.Lerp(from, to, 1f - (1f - t) * (1f - t))).ToString();
                number.color = Color.Lerp(Skin.Warn, Skin.BrassLight, t);
            });
            Add(0f, 1.1f, t => spent.color = Skin.Alpha(Skin.Warn, 1f - Mathf.InverseLerp(0.55f, 1f, t)));
        }

        /// <summary>A line drawn under words that a purchase has just changed, gone again in a moment.</summary>
        public void Underline(Transform parent, float x, float y, float w, Color ink)
        {
            var line = Ui.Fill(parent, "Changed", x, y, w, 2, ink);
            Add(0f, 1.4f, t =>
            {
                line.rectTransform.sizeDelta = new Vector2(Mathf.Round(w * Mathf.Clamp01(t * 6f)), 2f);
                line.color = Skin.Alpha(ink, 1f - Mathf.InverseLerp(0.6f, 1f, t));
            });
        }

        /// <summary>A hull bar fills from what it was to what it is, a bright edge ahead of it, and the number with it.</summary>
        public void Refill(Image track, TextMeshProUGUI number, int from, int to, int max, float at, float length)
        {
            var fill = track.transform.Find("Fill") as RectTransform;
            if (fill == null || max <= 0) return;
            float full = fill.sizeDelta.x, first = Mathf.Round(full * from / Mathf.Max(1, to));
            var body = fill.GetComponent<Image>();
            var edge = Ui.Fill(track.transform, "Edge", 4, 3, 4, fill.sizeDelta.y + 2, Color.white);
            Add(at, length, t =>
            {
                float w = t >= 1f ? full : Mathf.Round(Mathf.Lerp(first, full, t));
                fill.sizeDelta = new Vector2(w, fill.sizeDelta.y);
                // it goes from red to green as it passes the point where the bar says so
                body.color = Mathf.Lerp(from, to, t) / max > 0.34f ? Skin.Good : Skin.Bad;
                edge.rectTransform.anchoredPosition = new Vector2(4 + Mathf.Max(0, w - 3), -3);
                edge.enabled = t > 0f && t < 1f;
                number.text = $"{(t >= 1f ? to : Mathf.RoundToInt(Mathf.Lerp(from, to, t)))}/{max}";
            });
        }

        /// <summary>
        /// A welder walks the hull from stern to bow. The arc burns steadily (it never flickers); the sparks fall off it.
        /// In the Chorus's pool motes are drawn in instead, and the seam closes behind them.
        /// </summary>
        public void Work(Transform bay, Vector2 centre, float half, bool grown, float at, float length)
        {
            var g = ShapeGraphic.Create(bay, "Work");
            var size = ((RectTransform)bay).rect.size;
            Ui.Place(g.rectTransform, 0, 0, size.x, size.y);
            Color hot = grown ? new Color(0.62f, 1f, 0.86f) : new Color(1f, 0.80f, 0.42f);
            const int Sparks = 120;
            const float Life = 0.42f;
            float all = length + Life;
            Vector2 Seam(float k) => new Vector2(centre.x + half * (2f * k - 1f), centre.y + 7f * Mathf.Sin(k * 7f) - 2f);
            Add(at, all, t =>
            {
                g.Clear();
                if (t <= 0f || t >= 1f) return;
                float now = t * all, k = Mathf.Clamp01(now / length);
                // the seam, still hot behind the arc
                for (int i = 0; i < 14; i++)
                {
                    float back = k - i * 0.022f;
                    if (back < 0f) break;
                    var p = Seam(back);
                    float cool = (1f - i / 14f) * (now < length ? 1f : 1f - (now - length) / Life);
                    g.Rect(Mathf.Round(p.x) - 2, Mathf.Round(p.y), 4, 2, Skin.Alpha(hot, 0.85f * cool));
                }
                for (int i = 0; i < Sparks; i++)
                {
                    float age = now - i * length / Sparks;
                    if (age < 0f || age > Life) continue;
                    var from = Seam(i / (float)Sparks);
                    float a = age / Life, turn = i * 2.399f, push = 34f + i * 37 % 41;
                    Vector2 p;
                    if (grown) // in from all round, slowing as they settle
                        p = from + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * push * (1f - a) * (1f - a);
                    else // out and up, then down
                        p = from + new Vector2(Mathf.Cos(turn) * push * 1.5f * age, -Mathf.Abs(Mathf.Sin(turn)) * push * 1.8f * age + 260f * age * age);
                    int px = i % 5 == 0 ? 4 : i % 2 == 0 ? 3 : 2;
                    g.Rect(Mathf.Round(p.x), Mathf.Round(p.y), px, px, Skin.Alpha(a < 0.3f ? Color.Lerp(Color.white, hot, a / 0.3f) : hot, grown ? 0.4f + 0.6f * a : 1f - a * a));
                }
                if (now >= length) return;
                var arc = Seam(k);
                float x = Mathf.Round(arc.x), y = Mathf.Round(arc.y);
                if (SettingsPanel.Flash)
                    for (int r = 4; r >= 1; r--)
                        g.Rect(x - r * 7, y - r * 5, r * 14, r * 10, Skin.Alpha(hot, 0.07f));
                g.Rect(x - 8, y - 1, 16, 2, hot);
                g.Rect(x - 1, y - 8, 2, 16, hot);
                g.Rect(x - 4, y - 4, 8, 8, hot);
                g.Rect(x - 2, y - 2, 4, 4, Color.white);
            });
        }

        /// <summary>What was bought goes from the shelf to the slot it is fitted in. The slot stays empty until it lands.</summary>
        public void Carry(RectTransform dialog, Sprite art, Vector2 from, Vector2 to, Image slotIcon, float at, float length, Action landed, float size = 64f)
        {
            if (art == null || slotIcon == null) return;
            float half = size / 2f;
            var icon = Ui.Img(dialog, "Carried", art, from.x - half, from.y - half, size, size);
            var trail = ShapeGraphic.Create(dialog, "Trail");
            Ui.Place(trail.rectTransform, 0, 0, dialog.rect.width, dialog.rect.height);
            trail.transform.SetSiblingIndex(icon.transform.GetSiblingIndex());
            Add(at, length, t =>
            {
                float k = t * t * (3f - 2f * t);
                var p = Vector2.Lerp(from, to, k) + Vector2.down * Mathf.Round(46f * Mathf.Sin(Mathf.PI * k)); // y runs down: over the top
                icon.rectTransform.anchoredPosition = new Vector2(Mathf.Round(p.x - half), -Mathf.Round(p.y - half));
                icon.enabled = t > 0f && t < 1f;
                slotIcon.enabled = t >= 1f;
                trail.Clear();
                if (t <= 0f || t >= 1f) return;
                for (int i = 1; i <= 9; i++)
                {
                    float b = Mathf.Max(0f, k - i * 0.035f);
                    var q = Vector2.Lerp(from, to, b) + Vector2.down * 46f * Mathf.Sin(Mathf.PI * b);
                    int px = i % 3 == 0 ? 2 : 4;
                    trail.Rect(Mathf.Round(q.x) - px / 2f, Mathf.Round(q.y) + i * 11 % 25 - 12, px, px, Skin.Alpha(Skin.BrassLight, 0.8f * (1f - i / 10f)));
                }
            });
            Add(at + length, 0f, null, landed);
        }

        /// <summary>
        /// A ship comes in from off the screen, brakes into its berth and is taken hold of. <paramref name="berthed"/> is the ship
        /// drawn in the berth: it is hidden until the one in flight is where it stands.
        /// </summary>
        public void Arrive(RectTransform dialog, Sprite art, string name, Vector2 home, MaskableGraphic berthed, Action<float> clamps, bool grown)
        {
            const float Flight = 0.78f, Close = 0.16f;
            var wake = ShapeGraphic.Create(dialog, "Wake");
            Ui.Place(wake.rectTransform, 0, 0, dialog.rect.width, dialog.rect.height);
            Color ink = grown ? new Color(0.42f, 0.95f, 0.80f) : Ui.Look == "con" ? new Color(1f, 0.66f, 0.28f) : new Color(0.35f, 0.85f, 1f);
            var ship = EngineArt.Create(dialog, art, name, home.x, home.y, 1f, ink);
            ship.name = "Arriving";
            ship.Burn();
            var nozzles = new List<(Vector2 nozzle, float half)>(ship.Nozzles());
            // from beyond the side of the screen, bars included, whatever its shape
            float start = -dialog.anchoredPosition.x - Ui.ExtraX - art.rect.width - 40f;
            Add(0f, Flight, t =>
            {
                float k = 1f - Mathf.Pow(1f - t, 3f), x = Mathf.Lerp(start, home.x, k);
                ship.rectTransform.anchoredPosition = new Vector2(Mathf.Round(x), -home.y);
                ship.enabled = t < 1f;
                berthed.enabled = t >= 1f;
                wake.Clear();
                if (t <= 0f || t >= 1f) return;
                float push = 1f - t;
                foreach (var (nozzle, half) in nozzles)
                {
                    var p = new Vector2(Mathf.Round(x), home.y) + nozzle;
                    EngineArt.Cone(wake, p, half, 260f * push * push, ink, 0.55f);
                    for (int i = 1; i < 12; i++)
                    {
                        float back = (x - start) * i / 12f * push;
                        int px = 2 + i * 5 % 3;
                        wake.Rect(Mathf.Round(p.x - 24 - back), Mathf.Round(p.y + i * 13 % 19 - 9), px, px, Skin.Alpha(ink, 0.75f * push * (1f - i / 12f)));
                    }
                }
            }, () => Sfx.Play("sfx_engine", 0.9f, 0.3f, 0.02f));
            Add(Flight, Close, clamps, () => Sfx.Play("sfx_yard_dock", 1f, 0.5f, 0.02f));
        }
    }

    /// <summary>
    /// The yard outside the window: the same picture that lies behind it, seen through dark glass, with embers dropping from
    /// the welders at work out there (motes rising, where ships are grown). Still with Reduce motion on.
    /// </summary>
    public sealed class YardView : MonoBehaviour
    {
        const float Step = 1f / 12f; // it moves like the picture is drawn: coarsely
        // where the welders are in shipyard_bg, in its own pixels
        static readonly Vector2[] Welders = { new Vector2(136, 73), new Vector2(199, 81), new Vector2(152, 162), new Vector2(212, 149) };

        ShapeGraphic g;
        float pixel, next;
        Vector2 origin, area;
        bool grown;

        public static void Behind(RectTransform dialog, string art, bool grown)
        {
            var s = ArtLibrary.Instance.Sprite(art);
            if (s == null) return;
            const float Inset = 15f;
            float w = dialog.rect.width, h = dialog.rect.height;
            var box = Ui.Box(dialog, "Yard view", Inset, Inset, w - 2 * Inset, h - 2 * Inset);
            box.SetAsFirstSibling();
            box.gameObject.AddComponent<RectMask2D>();
            float scale = Mathf.Ceil(Mathf.Max(Ui.RefW / s.rect.width, Ui.RefH / s.rect.height)); // as Ui.Backdrop does, so the two line up
            float aw = s.rect.width * scale, ah = s.rect.height * scale;
            float x = Mathf.Round((w - aw) / 2f) - Inset, y = Mathf.Round((h - ah) / 2f) - Inset;
            Ui.Img(box, "Picture", s, x, y, aw, ah, new Color(0.62f, 0.62f, 0.68f, grown ? 0.15f : 0.25f));
            var view = box.gameObject.AddComponent<YardView>();
            view.g = ShapeGraphic.Create(box, "Embers");
            Ui.Place(view.g.rectTransform, 0, 0, w - 2 * Inset, h - 2 * Inset);
            view.pixel = scale;
            view.origin = new Vector2(x, y);
            view.area = new Vector2(aw, ah);
            view.grown = grown;
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Step;
            g.Clear();
            if (SettingsPanel.ReduceMotion) return;
            float now = Time.unscaledTime;
            if (grown)
            {
                for (int i = 0; i < 26; i++)
                {
                    float t = Mathf.Repeat(now * (0.018f + 0.004f * (i % 5)) + i * 0.7549f, 1f);
                    float x = Mathf.Repeat(i * 0.5698f, 1f) * area.x + pixel * 3f * Mathf.Sin(now * 0.4f + i);
                    Dot(x, area.y * (1f - t), new Color(0.42f, 0.86f, 0.72f, 0.20f * Mathf.Sin(t * Mathf.PI)));
                }
                return;
            }
            for (int w = 0; w < Welders.Length; w++)
                for (int i = 0; i < 9; i++)
                {
                    // each welder works a while and rests a while
                    float t = Mathf.Repeat(now * 0.42f + i / 9f + w * 0.31f, 1f), born = now - t / 0.42f;
                    if (Mathf.Repeat(born * 0.11f + w * 0.27f, 1f) > 0.55f) continue;
                    int n = Mathf.FloorToInt(born * 7f) * 31 + i * 17 + w * 7;
                    float drift = (n % 13 + 13) % 13 - 6f;
                    Dot((Welders[w].x + drift * t) * pixel, (Welders[w].y + 34f * t * t) * pixel, new Color(1f, 0.68f, 0.32f, 0.42f * (1f - t)));
                }
        }

        void Dot(float x, float y, Color c)
        {
            float px = Mathf.Round(x / pixel) * pixel + origin.x, py = Mathf.Round(y / pixel) * pixel + origin.y;
            g.Rect(px, py, pixel, pixel, c);
        }
    }
}
