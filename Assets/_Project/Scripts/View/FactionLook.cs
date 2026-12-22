using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Silence.View
{
    /// <summary>
    /// What a fleet hangs on its windows: the Prime's sun crest, a riveted name plate, or living growth. It never takes
    /// a click and never holds anything up; the opening is a third of a second and is skipped with Reduce motion on.
    /// </summary>
    public sealed class WindowDress : MonoBehaviour
    {
        const float Opening = 0.36f;
        const int Stages = 4;

        Image crest, strip;
        Color lit;
        readonly Image[] arms = new Image[2], light = new Image[2];
        float start;
        int stage = -1;

        /// <param name="opening">False when the same window is drawn again (a purchase, a vote): it is simply there.</param>
        public static void On(Image plate, bool opening)
        {
            if (plate == null || Ui.Look == "") return;
            var dress = plate.gameObject.AddComponent<WindowDress>();
            dress.start = Time.unscaledTime - (opening && !SettingsPanel.ReduceMotion ? 0f : Opening);
            dress.strip = plate.transform.Find("Edge")?.GetComponent<Image>();
            if (dress.strip != null) dress.lit = dress.strip.color;
            if (Ui.Look == "asc") dress.crest = Hang(plate.transform, "dress_asc", new Vector2(0.5f, 1f), new Vector2(0f, -11f), false);
            else if (Ui.Look == "con") Hang(plate.transform, "dress_con", new Vector2(0f, 0f), new Vector2(178f, 11f), false);
            else
                for (int i = 0; i < 2; i++)
                {
                    // top left as drawn, bottom right turned over; both reach 8 px past the frame
                    var at = i == 0 ? new Vector2(99f, -77f) : new Vector2(-99f, 77f);
                    dress.arms[i] = Hang(plate.transform, "dress_cho_3", new Vector2(i, 1 - i), at, i == 1);
                    dress.light[i] = Hang(plate.transform, "dress_cho_3_lit", new Vector2(i, 1 - i), at, i == 1);
                }
            if (opening && Ui.Look == "cho") Sfx.Play("sfx_cho_grow");
            dress.Update();
        }

        static Image Hang(Transform plate, string art, Vector2 corner, Vector2 centre, bool turned)
        {
            var img = Ui.Art(plate, art, 0, 0);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = corner;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = centre;
            if (turned) rt.localScale = new Vector3(-1f, -1f, 1f);
            img.raycastTarget = false;
            return img;
        }

        void Update()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - start) / Opening);
            switch (Ui.Look)
            {
                case "asc": // the sun kindles
                    if (crest != null) crest.color = Color.Lerp(new Color(0.42f, 0.36f, 0.34f), Color.white, t);
                    break;
                case "con": // the strips are switched on, once
                    if (strip != null) strip.color = t < 0.35f ? new Color(lit.r * 0.25f, lit.g * 0.25f, lit.b * 0.25f, 1f) : lit;
                    break;
                case "cho":
                    int now = Mathf.Min(Stages - 1, Mathf.FloorToInt(t * Stages));
                    bool still = SettingsPanel.ReduceMotion;
                    for (int i = 0; i < 2; i++)
                    {
                        if (arms[i] == null) continue;
                        if (now != stage)
                        {
                            arms[i].sprite = Silence.Data.ArtLibrary.Instance.Sprite("dress_cho_" + now);
                            light[i].sprite = Silence.Data.ArtLibrary.Instance.Sprite("dress_cho_" + now + "_lit");
                        }
                        // one slow breath every five seconds, the two corners out of step
                        light[i].color = Skin.Alpha(Ui.Tone, still ? 0.7f : 0.55f + 0.35f * Mathf.Sin(Time.unscaledTime * 1.25f + i * 2.1f));
                    }
                    stage = now;
                    if (strip != null && !still) strip.color = Color.Lerp(lit, Ui.Tone, 0.5f - 0.5f * Mathf.Sin(Time.unscaledTime * 1.25f));
                    return; // the growth is alive for as long as the window is open
            }
            if (t >= 1f) enabled = false;
        }
    }

    /// <summary>
    /// How a fleet's keys answer the pointer: a seam of gold drawn out from the middle (Ascendancy), a signal lamp
    /// switched on (Concord), light creeping round the shell (Chorus). Only while hovered; still with Reduce motion on.
    /// </summary>
    public sealed class KeyFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        static readonly Color Gold = new Color(1f, 0.80f, 0.38f), GoldPale = new Color(1f, 0.95f, 0.76f);

        ShapeGraphic fx;
        Button button;
        float start;
        string look;

        public static void On(Button b)
        {
            if (b == null || Ui.Look == "") return;
            var feel = b.gameObject.AddComponent<KeyFeel>();
            feel.button = b;
            feel.look = Ui.Look;
            feel.enabled = false;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (!button.IsInteractable()) return;
            if (fx == null) fx = ShapeGraphic.Create(transform, "Answer");
            // cards are sized after they are made, so the light takes the key's size as it is now
            var size = ((RectTransform)transform).rect.size;
            Ui.Place(fx.rectTransform, 0, 0, size.x, size.y);
            fx.raycastTarget = false;
            fx.enabled = enabled = true;
            start = Time.unscaledTime;
            Draw();
        }

        public void OnPointerExit(PointerEventData e) => enabled = false;

        void OnDisable()
        {
            if (fx != null) fx.enabled = false;
        }

        void Update()
        {
            if (!button.IsInteractable()) { enabled = false; return; }
            Draw();
        }

        void Draw()
        {
            var size = fx.rectTransform.sizeDelta;
            bool still = SettingsPanel.ReduceMotion;
            float t = still ? 1f : Mathf.Clamp01((Time.unscaledTime - start) / 0.16f);
            fx.Clear();
            if (look == "asc")
            {
                float half = Mathf.Round((size.x / 2f - 20f) * (1f - (1f - t) * (1f - t))), cx = Mathf.Round(size.x / 2f), y = size.y - 9f;
                fx.Rect(cx - half, y, half * 2f, 2f, Gold);
                fx.Rect(cx - half - 2f, y - 1f, 4f, 4f, GoldPale);
                fx.Rect(cx + half - 2f, y - 1f, 4f, 4f, GoldPale);
                var c = new Vector2(cx, y + 1f);
                fx.Quad(c + new Vector2(0, -5), c + new Vector2(5, 0), c + new Vector2(0, 5), c + new Vector2(-5, 0), GoldPale);
            }
            else if (look == "con")
            {
                // a lamp let into the top of the frame: it is off or it is on
                float x = size.x - 40f;
                fx.Rect(x - 2f, 3f, 20f, 6f, new Color(0.04f, 0.06f, 0.09f));
                fx.Rect(x, 4f, 16f, 3f, t > 0.3f ? new Color(0.50f, 0.78f, 1f) : new Color(0.20f, 0.29f, 0.42f));
                if (t > 0.3f) fx.Rect(x + 4f, 4f, 8f, 1f, Color.white);
            }
            else
            {
                // motes of light a few pixels apart, from the lit strip both ways round until they meet
                float w = size.x - 10f, h = size.y - 10f, all = w * 2f + h * 2f, reach = all / 2f * (still ? 1f : Mathf.Clamp01((Time.unscaledTime - start) / 0.30f));
                for (float s = 0f; s < all; s += 9f)
                {
                    float from = Mathf.Min(s, all - s);
                    if (from > reach) continue;
                    // s runs from the middle of the left side, up, along the top, down the right and back
                    float q = s;
                    Vector2 p;
                    if (q < h / 2f) p = new Vector2(0, h / 2f - q);
                    else if ((q -= h / 2f) < w) p = new Vector2(q, 0);
                    else if ((q -= w) < h) p = new Vector2(w, q);
                    else if ((q -= h) < w) p = new Vector2(w - q, h);
                    else p = new Vector2(0, h - (q - w));
                    float a = still ? 0.55f : 0.50f + 0.34f * Mathf.Sin(from * 0.045f - Time.unscaledTime * 3.2f);
                    fx.Rect(Mathf.Round(p.x) + 4f, Mathf.Round(p.y) + 4f, 3f, 3f, new Color(0.62f, 1f, 0.86f, a));
                }
            }
        }
    }
}
