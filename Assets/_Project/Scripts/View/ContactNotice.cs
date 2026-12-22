using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.View
{
    /// <summary>
    /// "New contact": an enemy ship that has never been in the Fleet Log. A small plate under the enemy strip, its dark
    /// shape uncovered by a scan line and its class named. It goes by itself, or at a click; the fight does not wait for it.
    /// </summary>
    public sealed class ContactNotice : MonoBehaviour
    {
        const float W = 352f, H = 104f, PicW = 132f, PicH = 80f;
        const float Slide = 0.22f, ScanFrom = 0.3f, Scan = 0.8f, Hold = 4.6f, Fade = 0.35f;
        const int Most = 3; // the rest are waiting in the log

        CanvasGroup group;
        RectTransform rt, mask;
        ShapeGraphic beam;
        TextMeshProUGUI label;
        string shipName;
        float right, top, born;
        bool sounded;

        public static void Show(Transform parent, List<string> arts, float right, float top)
        {
            if (arts == null) return;
            for (int i = 0; i < arts.Count && i < Most; i++)
            {
                var entry = FleetLog.Entry(arts[i]);
                if (entry != null) Make(parent, entry, right, top + i * (H + 8f), i * 0.28f);
            }
        }

        static void Make(Transform parent, LogEntry entry, float right, float top, float after)
        {
            var tone = entry.Rare ? Skin.Hex(Gloss.Relic) : entry.Role != "" ? Skin.Bad : Skin.Cyan;
            var plate = Ui.KitPane(parent, "New contact", right - W, top, W, H, tone, false) ?? Ui.Panel(parent, "New contact", right - W, top, W, H);
            plate.raycastTarget = true;
            var n = plate.gameObject.AddComponent<ContactNotice>();
            n.rt = plate.rectTransform;
            n.right = right;
            n.top = top;
            n.born = Time.unscaledTime + after;
            n.group = plate.gameObject.AddComponent<CanvasGroup>();
            n.group.alpha = 0f;
            plate.gameObject.AddComponent<PointerRelay>().Click = _ => Destroy(plate.gameObject);

            var view = Ui.Box(plate.transform, "Scan", 12, 12, PicW, PicH);
            view.gameObject.AddComponent<RectMask2D>();
            Scope.Ground(view, PicW, PicH, tone);
            var sprite = ArtLibrary.Instance.Sprite("iso_" + entry.Art + "_east");
            if (sprite != null)
            {
                float x = Mathf.Round((PicW - sprite.rect.width) / 2f), y = Mathf.Round((PicH - sprite.rect.height) / 2f);
                Ui.Img(view, "Shape", sprite, x, y, sprite.rect.width, sprite.rect.height, Color.black).raycastTarget = false;
                n.mask = Ui.Box(view, "Seen", 0, 0, 0, PicH);
                n.mask.gameObject.AddComponent<RectMask2D>();
                Ui.Img(n.mask, "Ship", sprite, x, y, sprite.rect.width, sprite.rect.height).raycastTarget = false;
            }
            n.beam = ShapeGraphic.Create(view, "Beam");
            Ui.Place(n.beam.rectTransform, 0, 0, PicW, PicH);
            Ui.Label(plate.transform, entry.Rare ? "RARE CONTACT" : "NEW CONTACT", Skin.Stencil, 12, tone, 158, 14, W - 172, 16);
            n.shipName = entry.Name;
            n.label = Ui.Label(plate.transform, "", Skin.Stencil, 12, Skin.Text, 158, 35, W - 172, 36, TextAlignmentOptions.TopLeft);
            Ui.Label(plate.transform, entry.Role != "" ? $"{entry.Role} - {entry.Class}" : $"{entry.Faction} {entry.Class.ToLowerInvariant()}", Skin.Body, 16, Skin.Dim, 158, 74, W - 172, 18);
            foreach (var t in plate.GetComponentsInChildren<TextMeshProUGUI>()) t.raycastTarget = false;
            n.Draw(-1f);
        }

        void Update()
        {
            float age = Time.unscaledTime - born;
            if (age >= Hold + Fade) { Destroy(gameObject); return; }
            Draw(age);
        }

        void Draw(float age)
        {
            bool still = SettingsPanel.ReduceMotion;
            float come = still ? (age < 0f ? 0f : 1f) : 1f - Mathf.Pow(1f - Mathf.Clamp01(age / Slide), 3f);
            group.alpha = come * (1f - Mathf.Clamp01((age - Hold) / Fade));
            rt.anchoredPosition = new Vector2(Mathf.Round(right - W + 48f * (1f - come)), -top);
            if (age >= 0f && !sounded)
            {
                sounded = true;
                Sfx.Play("sfx_ui_lift", 0.8f, 0.6f);
            }
            float seen = still ? 1f : Mathf.Clamp01((age - ScanFrom) / Scan);
            if (mask != null) mask.sizeDelta = new Vector2(Mathf.Round(PicW * seen), PicH);
            beam.Clear();
            if (seen > 0f && seen < 1f) Scope.Beam(beam, Mathf.Round(PicW * seen), PicH, Skin.Cyan);
            // the name comes in as the line passes
            int letters = Mathf.RoundToInt(shipName.Length * Mathf.Clamp01(seen * 1.15f));
            if (label.text.Length != letters) label.text = shipName.Substring(0, letters).ToUpperInvariant();
        }
    }

    /// <summary>The look of a scanner, for the contact notice and the Fleet Log: a faintly lit ground a dark shape stands out on, and the line that uncovers it.</summary>
    public static class Scope
    {
        public static ShapeGraphic Ground(Transform parent, float w, float h, Color tone)
        {
            var g = ShapeGraphic.Create(parent, "Ground");
            Ui.Place(g.rectTransform, 0, 0, w, h);
            g.Rect(0, 0, w, h, Skin.Alpha(tone, 0.13f));
            for (float y = 2; y < h; y += 4) g.Rect(0, y, w, 1, Skin.Alpha(tone, 0.07f));
            for (float x = Mathf.Floor(w / 2f) % 24; x < w; x += 24) g.Rect(x, 0, 1, h, Skin.Alpha(tone, 0.10f));
            for (float y = Mathf.Floor(h / 2f) % 24; y < h; y += 24) g.Rect(0, y, w, 1, Skin.Alpha(tone, 0.10f));
            return g;
        }

        /// <summary>A bright line at x with a short glow behind it.</summary>
        public static void Beam(ShapeGraphic g, float x, float h, Color tone)
        {
            for (int i = 1; i <= 6; i++) g.Rect(x - i * 4, 0, 4, h, Skin.Alpha(tone, 0.24f * (1f - i / 7f)));
            g.Rect(x, 0, 2, h, Color.Lerp(tone, Color.white, 0.5f));
        }
    }
}
