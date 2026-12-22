using System;
using Silence.Data;
using TMPro;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Silence.View
{
    /// <summary>
    /// Small uGUI factory. Everything is placed in a 1920x1080 reference space with the origin at the
    /// top-left: Box(parent, x, y, w, h) puts a rect x pixels right and y pixels down from its parent's corner.
    /// </summary>
    public static class Ui
    {
        public const float RefW = 1920f, RefH = 1080f;

        // A centred 1920x1080 canvas can only use integer scaling when at least 1x fits.
        // Keep projection and pointer maths finite while a window is minimised.
        static float ScreenFit => Mathf.Min(Mathf.Max(1, Screen.width) / RefW, Mathf.Max(1, Screen.height) / RefH);
        public static bool Compact => ScreenFit < 1f;
        public static int PixelScale => Mathf.Max(1, Mathf.FloorToInt(ScreenFit));

        /// <summary>
        /// Fill screen (Kade chose it, 2026-12-05): draw the layout at the exact fit for the screen (1.33x at 1440p) so
        /// nothing is small, at the cost of slightly uneven pixels. Off (Settings, "Pixel-perfect"): whole multiples when possible.
        /// Remembered between sessions; on by default.
        /// </summary>
        public static bool FitScale
        {
            get
            {
                if (fitScale < 0) fitScale = PlayerPrefs.GetInt(FitScaleKey, 1);
                return fitScale == 1;
            }
            set
            {
                fitScale = value ? 1 : 0;
                PlayerPrefs.SetInt(FitScaleKey, fitScale);
            }
        }

        const string FitScaleKey = "ui_fit_scale";
        static int fitScale = -1;

        public static float Scale => FitScale || Compact ? ScreenFit : PixelScale;

        /// <summary>Layout pixels of screen beyond each side (x) and beyond the top and bottom (y) of the centred 1920x1080 layout.</summary>
        public static float ExtraX => Mathf.Max(0f, Mathf.Floor((Screen.width / Scale - RefW) / 2f));
        public static float ExtraY => Mathf.Max(0f, Mathf.Floor((Screen.height / Scale - RefH) / 2f));

        /// <summary>Orthographic size that draws world sprites (32 PPU) at exactly <see cref="Scale"/>.</summary>
        public static float WorldHalfHeight => Mathf.Max(1, Screen.height) / (2f * 32f * Scale);

        public static Canvas Canvas(string name, int order = 0)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            canvas.pixelPerfect = true; // pixel fonts and plates stay on whole pixels
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = Scale;
            scaler.referencePixelsPerUnit = 32f;
            go.AddComponent<PixelScaler>();
            go.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            return canvas;
        }

        /// <summary>A 1920x1080 root inside the canvas, centred, so wider screens letterbox the layout rather than stretch it.</summary>
        public static RectTransform Root(Canvas canvas)
        {
            var rt = new GameObject("Root", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(canvas.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(RefW, RefH);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null && Camera.main != null) Camera.main.gameObject.AddComponent<AudioListener>();
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Place(rt, x, y, w, h);
            return rt;
        }

        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static Image Img(Transform parent, string name, Sprite sprite, float x, float y, float w, float h, Color? color = null, bool sliced = false)
        {
            // In glass, the steel rows and the header bar become glass too; callers still decide what takes clicks.
            if (GlassMode && sliced && sprite != null && (sprite == Skin.Slot || sprite == Skin.Header))
            {
                bool header = sprite == Skin.Header;
                // a row that only shows something has no outline: an outline is for what can be pressed or holds a choice
                var g = GlassPane(parent, name, x, y, w, h, header ? 0.9f : 0.6f, header ? 0.5f : 0f);
                g.raycastTarget = false;
                return g;
            }
            var rt = Box(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color ?? Color.white;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// The dark look for every screen, in place of the first steel and brass kit (off). With <see cref="DrawnKit"/>
        /// its panes are drawn gunmetal plates; without it, or without that art, dark glass with a thin lit edge.
        /// </summary>
        public static bool GlassMode = true;

        /// <summary>
        /// The colour of every frame and button label. It belongs to the fleet being played (<see cref="SetTone"/>), so
        /// cyan is left to mean shields: ivory for the Ascendancy, steel blue for the Concord, sea green for the Chorus.
        /// </summary>
        public static Color Tone = ToneOf("");

        public static Color GlassEdge => new Color(Tone.r, Tone.g, Tone.b, 0.55f);
        public static Color GlassText => Tone;

        public static Color ToneOf(string faction) =>
            faction == "concord" ? Skin.Hex("8fb4f4") : faction == "chorus" ? Skin.Hex("6adcb8") : Skin.Hex("ece2c4");

        /// <summary>Set the frame colour for a faction ("" before a fleet is chosen). Call before a screen is built.</summary>
        public static void SetTone(string faction) => Tone = ToneOf(faction);

        /// <summary>
        /// Whose metal the drawn kit is cut from, whose ornament its windows carry and whose controls it sounds like:
        /// "asc", "con", "cho", or "" for the plain kit. The sector map sets it; the menu and the battle stay plain.
        /// </summary>
        public static string Look { get; private set; } = "";

        /// <summary>Set the look for a faction ("" for the plain kit). It holds for what is built from here on.</summary>
        public static void SetLook(string faction) => Look = string.IsNullOrEmpty(faction) ? "" : faction.Substring(0, 3);

        /// <summary>
        /// Plates, trays and keys are the drawn kit (riveted gunmetal, a lit strip in the faction colour) instead of
        /// glass with a line round it. Off, or with the art missing, everything is glass as before.
        /// </summary>
        public static bool DrawnKit = true;

        /// <summary>Are panes drawn plates (true) or glass with a line (false)? Screens that lay out round the frame ask this.</summary>
        public static bool KitOn => DrawnKit && Skin.HasDrawnKit;

        // Which plate a pane gets, by its size: under ChipUnder tall a chip; a window only with room for its corners
        // (the sprite itself needs 192 x 160) and only when not already inside one.
        const float ChipUnder = 40f, WindowMinW = 220f, WindowMinH = 180f;

        static bool IsKit(Image pane) => pane != null && KitOn && Skin.IsKitBody(pane.sprite);

        static (Sprite body, Sprite lit) KitBody(Transform parent, float w, float h, bool key)
        {
            if (h < ChipUnder) return (Skin.DrawnChip, Skin.DrawnChipLit);
            if (key) return (Skin.DrawnKey, Skin.DrawnKeyLit);
            if (w >= WindowMinW && h >= WindowMinH && !InWindow(parent)) return (Skin.DrawnWindow, Skin.DrawnWindowLit);
            return (Skin.DrawnPanel, Skin.DrawnPanelLit);
        }

        /// <summary>Sets the colour of a drawn plate's lit strip (a ship's state, a card's faction). Nothing on glass.</summary>
        public static void Strip(Image pane, Color c)
        {
            if (!IsKit(pane)) return;
            var strip = pane.transform.Find("Edge")?.GetComponent<Image>();
            if (strip != null) strip.color = new Color(c.r, c.g, c.b, 1f);
        }

        /// <summary>The colour a lit strip burns in: the given colour, a little whiter.</summary>
        static Color Lit(Color c) => new Color(c.r * 0.7f + 0.3f, c.g * 0.7f + 0.3f, c.b * 0.7f + 0.3f, 1f);

        static bool InWindow(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                var img = t.GetComponent<Image>();
                if (img != null && Skin.IsKit(img.sprite, "window")) return true;
            }
            return false;
        }

        /// <summary>A drawn plate and, over it as "Edge", its lit strip.</summary>
        static Image DrawnPane(Transform parent, string name, float x, float y, float w, float h, Sprite body, Sprite lit)
        {
            var g = Img(parent, name, body, x, y, w, h, Color.white, true);
            g.raycastTarget = true;
            var e = Img(g.transform, "Edge", lit, 0, 0, w, h, Lit(Tone), true);
            e.raycastTarget = false;
            e.rectTransform.anchorMin = Vector2.zero;
            e.rectTransform.anchorMax = Vector2.one;
            e.rectTransform.offsetMin = e.rectTransform.offsetMax = Vector2.zero;
            return g;
        }

        /// <summary>
        /// A drawn plate for a screen with panes of its own (the battle): a key, a slab, or for anything short a chip, with
        /// its strip lit in <paramref name="strip"/> (its alpha is how brightly). Null when the drawn kit is off.
        /// </summary>
        public static Image KitPane(Transform parent, string name, float x, float y, float w, float h, Color strip, bool key)
        {
            if (!KitOn) return null;
            var (body, lit) = KitBody(parent, w, h, key);
            var g = DrawnPane(parent, name, x, y, w, h, body, lit);
            g.raycastTarget = false;
            float b = 0.3f + 0.7f * Mathf.Clamp01(strip.a);
            Strip(g, new Color(strip.r * b, strip.g * b, strip.b * b));
            return g;
        }

        /// <summary>Gives a drawn plate's metal a cast of <paramref name="c"/> (an enemy's red, the picked ship's light). Nothing on glass.</summary>
        public static void Tint(Image pane, Color c, float amount)
        {
            if (!IsKit(pane)) return;
            float k = 1f - amount;
            pane.color = new Color(k + c.r * amount, k + c.g * amount, k + c.b * amount, pane.color.a);
        }

        static Image GlassPane(Transform parent, string name, float x, float y, float w, float h, float fill, float edge)
        {
            // filled in the frame's own shape, so the fill does not show outside the cut corners
            var g = Img(parent, name, Skin.FrameFill, x, y, w, h, new Color(0.02f, 0.06f, 0.09f, fill), true);
            g.raycastTarget = true;
            var e = Img(g.transform, "Edge", Skin.Frame, 0, 0, w, h, new Color(GlassEdge.r, GlassEdge.g, GlassEdge.b, edge), true);
            e.raycastTarget = false;
            // the edge follows the pane, so a tooltip or dialog resized after it is made keeps its frame round the text
            e.rectTransform.anchorMin = Vector2.zero;
            e.rectTransform.anchorMax = Vector2.one;
            e.rectTransform.offsetMin = e.rectTransform.offsetMax = Vector2.zero;
            return g;
        }

        /// <summary>
        /// Light up a plate, well or row (picked, a valid target). A drawn plate burns its strip in the colour and its
        /// metal takes the cast; glass keeps its dark fill, warms it a little and draws the edge in the colour; the first
        /// steel kit takes the colour as a tint.
        /// </summary>
        public static void Accent(Image pane, Color c)
        {
            var edge = GlassMode ? pane.transform.Find("Edge")?.GetComponent<Image>() : null;
            if (edge == null)
            {
                pane.color = c;
                return;
            }
            if (IsKit(pane))
            {
                // the strip burns in the colour and the metal takes its cast, so a picked plate reads at a glance
                edge.color = Lit(c);
                pane.color = new Color(0.45f + c.r * 0.55f, 0.45f + c.g * 0.55f, 0.45f + c.b * 0.55f, 1f);
                return;
            }
            edge.color = new Color(c.r, c.g, c.b, 1f);
            var f = pane.color;
            pane.color = new Color(f.r + c.r * 0.12f, f.g + c.g * 0.12f, f.b + c.b * 0.12f, f.a);
        }

        public static Image Plate(Transform parent, string name, float x, float y, float w, float h)
        {
            // opaque: the project blends in linear colour, so even 4% of a bright label behind shows through clearly
            if (GlassMode && KitOn)
            {
                // a window when there is room for its corners, else a slab (bars, small popups, a plate inside a window);
                // never a chip: a plate holds content
                var (body, lit) = KitBody(parent, w, Mathf.Max(h, ChipUnder), false);
                return DrawnPane(parent, name, x, y, w, h, body, lit);
            }
            if (GlassMode) return GlassPane(parent, name, x, y, w, h, 1f, 0.7f);
            var img = Img(parent, name, Skin.Plate, x, y, w, h, Color.white, true);
            img.type = Image.Type.Tiled; // tile the centre so the grime stays 1:1 instead of stretching
            img.raycastTarget = true; // plates block clicks on the board beneath
            return img;
        }

        public static Image Well(Transform parent, string name, float x, float y, float w, float h)
        {
            if (GlassMode)
            {
                var g = KitOn ? DrawnPane(parent, name, x, y, w, h, Skin.DrawnWell, Skin.DrawnWellLit) : GlassPane(parent, name, x, y, w, h, 0.55f, 0.22f);
                g.raycastTarget = false;
                return g;
            }
            var img = Img(parent, name, Skin.Well, x, y, w, h, Color.white, true);
            img.type = Image.Type.Tiled;
            return img;
        }

        /// <summary>A small floating plate (tooltips, fleet cards, chips with content).</summary>
        public static Image Panel(Transform parent, string name, float x, float y, float w, float h)
        {
            if (GlassMode) return KitOn ? DrawnPane(parent, name, x, y, w, h, Skin.DrawnPanel, Skin.DrawnPanelLit) : GlassPane(parent, name, x, y, w, h, 0.85f, 0.5f);
            var img = Img(parent, name, Skin.Panel, x, y, w, h, Color.white, true);
            img.raycastTarget = true;
            return img;
        }

        /// <summary>A bar: recessed track with a coloured fill, 0 to 1.</summary>
        public static Image Bar(Transform parent, string name, float x, float y, float w, float h, float frac, Color color)
        {
            var track = Img(parent, name, Skin.BarTrack, x, y, w, h, Color.white, true);
            float inner = Mathf.Round((w - 8f) * Mathf.Clamp01(frac));
            if (inner > 0) Fill(track.transform, "Fill", 4, 4, inner, h - 8, color);
            return track;
        }

        public static Image Fill(Transform parent, string name, float x, float y, float w, float h, Color color)
            => Img(parent, name, Skin.Pixel, x, y, w, h, color);

        /// <summary>Pixel art by library name at an integer scale, keeping its aspect.</summary>
        public static Image Art(Transform parent, string spriteName, float x, float y, float scale = 1f, Color? color = null)
        {
            var s = ArtLibrary.Instance.Sprite(spriteName);
            float w = s != null ? s.rect.width * scale : 24 * scale, h = s != null ? s.rect.height * scale : 24 * scale;
            var img = Img(parent, spriteName ?? "art", s, x, y, w, h, color);
            if (s == null) img.enabled = false;
            return img;
        }

        /// <summary>
        /// Larger small print: text asked for at 12 px (the stencil label font or small body text) is drawn in the body
        /// font at its native 16 px instead, so nothing is smaller than 16 px. Headings and numbers are unchanged.
        /// </summary>
        public static bool BigText;

        public static TextMeshProUGUI Label(Transform parent, string text, TMP_FontAsset font, float size, Color color,
            float x, float y, float w, float h, TextAlignmentOptions align = TextAlignmentOptions.TopLeft, float bias = 0.15f)
        {
            if (BigText && size < 16 && (font == Skin.Stencil || font == Skin.Body))
            {
                font = Skin.Body;
                size = 16;
            }
            var rt = Box(parent, "Text", Mathf.Round(x), Mathf.Round(y), Mathf.Round(w), Mathf.Round(h));
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = Skin.ForScreen(font);
            t.fontSize = Skin.Snap(font, size, bias); // pixel fonts only at whole multiples of their native size
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = true;
            return t;
        }

        /// <summary>Headings: Saira Extra Condensed, uppercase.</summary>
        public static TextMeshProUGUI Heading(Transform parent, string text, float size, float x, float y, float w, float h,
            TextAlignmentOptions align = TextAlignmentOptions.Left, Color? color = null)
            => Label(parent, text.ToUpperInvariant(), Skin.Heading, size, color ?? Skin.Text, x, y, w, h, align);

        /// <summary>
        /// Labels and stamps: the 12 px stencil font, upper case. A stamp of five words or more is a sentence, and
        /// small capitals are hard to read in a sentence, so it is set in the body font instead, as written.
        /// </summary>
        public static TextMeshProUGUI Stamp(Transform parent, string text, float size, float x, float y, float w, float h,
            TextAlignmentOptions align = TextAlignmentOptions.Left, Color? color = null)
        {
            if (size < 16 && Sentence(text))
                return Body(parent, Capitalise(text), 16, x, y - 2, w, h + 4, align, color ?? Skin.Text);
            var t = Label(parent, Gloss.Mark(text.ToUpperInvariant(), true, true), Skin.Stencil, size, color ?? Skin.Dim, x, y, w, h, align);
            return Glossed(t);
        }

        /// <summary>Five words or more, outside rich-text tags.</summary>
        public static bool Sentence(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string plain = System.Text.RegularExpressions.Regex.Replace(text, "<[^>]*>", "");
            int words = 0;
            bool inWord = false;
            foreach (char ch in plain)
            {
                bool letter = char.IsLetterOrDigit(ch);
                if (letter && !inWord) words++;
                inWord = letter;
            }
            return words >= 5;
        }

        /// <summary>First letter up; a line written all in capitals is lowered first.</summary>
        static string Capitalise(string text)
        {
            string plain = System.Text.RegularExpressions.Regex.Replace(text, "<[^>]*>", "");
            if (plain == plain.ToUpperInvariant())
                text = System.Text.RegularExpressions.Regex.Replace(text, "(^|>)([^<]+)", m => m.Groups[1].Value + m.Groups[2].Value.ToLowerInvariant());
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '<') { int close = text.IndexOf('>', i); if (close < 0) break; i = close; continue; }
                if (char.IsLetter(text[i])) return text.Substring(0, i) + char.ToUpperInvariant(text[i]) + text.Substring(i + 1);
            }
            return text;
        }

        /// <summary>
        /// Make the rules words in a label hoverable. Stamps and body text get this as they are made; a label
        /// whose text is set later calls it once and marks each new text with <see cref="Gloss.Mark"/>.
        /// </summary>
        public static TextMeshProUGUI Glossed(TextMeshProUGUI t, bool always = false)
        {
            if (!always && t.text.IndexOf("<link=", StringComparison.Ordinal) < 0) return t;
            if (t.GetComponent<GlossText>() == null) t.gameObject.AddComponent<GlossText>().Text = t;
            TipLayer.Ensure();
            return t;
        }

        public static TextMeshProUGUI Body(Transform parent, string text, float size, float x, float y, float w, float h,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft, Color? color = null)
            => Glossed(Label(parent, Gloss.Mark(text), Skin.Body, size, color ?? Skin.Text, x, y, w, h, align));

        /// <summary>Rules text written as a card writes it (<see cref="Gloss.Rules"/>): rules words coloured and hoverable, numbers picked out. Every relic's text is set with this.</summary>
        public static TextMeshProUGUI Rules(Transform parent, string text, float size, float x, float y, float w, float h,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft, Color? color = null)
            => Glossed(Label(parent, Gloss.Rules(text), Skin.Body, size, color ?? Skin.Text, x, y, w, h, align));

        public static TextMeshProUGUI Number(Transform parent, string text, float size, float x, float y, float w, float h,
            TextAlignmentOptions align = TextAlignmentOptions.Left, Color? color = null)
            => Label(parent, text, Skin.Mono, size, color ?? Skin.Text, x, y, w, h, align, 0.45f);

        /// <summary>Chamfered steel button with a brass label; brass with dark text when highlighted.</summary>
        public static Button Btn(Transform parent, string label, float x, float y, float w, float h, Action onClick, float fontSize = 26f,
            ButtonSound sound = ButtonSound.Click)
        {
            var btn = GlassMode ? GlassBtn(parent, label, x, y, w, h, fontSize) : SteelBtn(parent, label, x, y, w, h, fontSize);
            if (onClick == null) return btn;
            if (sound != ButtonSound.Click) ChoiceAudio.Watch(btn);
            btn.onClick.AddListener(() =>
            {
                if (sound != ButtonSound.Outcome) Sfx.Play("sfx_click");
                onClick();
            });
            return btn;
        }

        static Button SteelBtn(Transform parent, string label, float x, float y, float w, float h, float fontSize)
        {
            var img = Img(parent, "Button " + label, Skin.Button, x, y, w, h, Color.white, true);
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = new Color(0.86f, 0.86f, 0.88f, 1f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.6f, 0.6f, 0.62f, 1f);
            colors.selectedColor = colors.normalColor;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.48f, 0.8f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.05f;
            btn.colors = colors;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            var t = Heading(img.transform, label, fontSize, 0, 0, w, h, TextAlignmentOptions.Center, Skin.Brass);
            Stretch(t.rectTransform);
            FitButtonLabel(t, w, h);
            img.gameObject.AddComponent<ButtonLabelTint>().Init(btn, t);
            return btn;
        }

        /// <summary>Space kept between a button's edge and its label, each side.</summary>
        public const float ButtonPadX = 14f, ButtonPadY = 4f;

        /// <summary>
        /// A button label sits on one line with room either side. Too long at its size, it steps down one pixel size
        /// (headings: 32 to 16); still too long, it wraps inside the padding at that size.
        /// </summary>
        public static void FitButtonLabel(TextMeshProUGUI t, float w, float h)
        {
            t.margin = new Vector4(ButtonPadX, ButtonPadY, ButtonPadX, ButtonPadY);
            FitHeading(t, w); // the preferred width already counts the margins
        }

        /// <summary>A heading wider than <paramref name="room"/> on one line steps down one pixel size (32 to 16), and wraps at that size if it must.</summary>
        public static void FitHeading(TextMeshProUGUI t, float room)
        {
            if (string.IsNullOrEmpty(t.text) || t.GetPreferredValues(t.text, 9999f, 9999f).x <= room) return;
            float smaller = Skin.Snap(Skin.Heading, 12f);
            if (smaller < t.fontSize) t.fontSize = smaller;
        }

        // ---------------------------------------------------------------- popups
        // One shape for every popup: the kicker and title top left, the way out without acting top right, the
        // actions bottom right with the main one last, and the popup only as tall as what is in it.

        public const float PopPad = 40f, PopBtnW = 300f, PopBtnH = 64f, PopGap = 16f, PopCloseW = 180f, PopCloseH = 48f;

        /// <summary>The kicker and the title, top left (<paramref name="closable"/>: leave room for <see cref="PopClose"/>). Returns the y where the popup's content starts.</summary>
        public static float PopHeader(RectTransform d, string kicker, string title, Color? kickerColor = null, float x = PopPad, bool closable = false, bool named = false)
        {
            float room = d.rect.width - x - PopPad - (closable ? PopCloseW + PopGap : 0f);
            if (!string.IsNullOrEmpty(kicker)) Stamp(d, kicker, 12, x, 30, room, 14, TextAlignmentOptions.Left, kickerColor ?? Skin.Brass);
            if (named)
            {
                // a proper name (a place, an edict, a commander) is set in the title's own blackletter
                var n = Label(d, title, Skin.Logo, 32, Skin.Hex("f2ead6"), x - 2, 46, room, 48, TextAlignmentOptions.Left);
                n.textWrappingMode = TextWrappingModes.NoWrap;
                return 106f;
            }
            var t = Heading(d, title, 32, x - 2, 50, room, 40);
            FitHeading(t, room);
            return 106f;
        }

        /// <summary>
        /// Turn a dialog's plate into a document: something issued by someone (an edict, a hail, a report), not a
        /// readout. Opaque and warm where the instruments are cold glass, with a double brass frame.
        /// </summary>
        public static void Document(Image plate)
        {
            if (plate == null) return;
            if (IsKit(plate))
            {
                // a fleet's own frame keeps its metal: only the light on it changes, and the Chorus writes nothing down
                if (Look == "asc" || Look == "con") Strip(plate, Lit(Skin.Brass));
                if (Look != "") return;
                // on the plain kit a document is the same window in brass
                plate.color = new Color(1f, 0.72f, 0.4f, 1f);
                Strip(plate, Lit(Skin.Brass));
                return;
            }
            plate.color = Skin.Hex("14110d");
            var edge = plate.transform.Find("Edge")?.GetComponent<Image>();
            if (edge != null) edge.color = Skin.Alpha(Skin.Brass, 0.95f);
            var inner = Img(plate.transform, "Inner", Skin.Frame, 0, 0, 10, 10, Skin.Alpha(Skin.BrassDark, 0.9f), true);
            inner.rectTransform.anchorMin = Vector2.zero;
            inner.rectTransform.anchorMax = Vector2.one;
            inner.rectTransform.offsetMin = new Vector2(6, 6);
            inner.rectTransform.offsetMax = new Vector2(-6, -6);
        }

        /// <summary>The way out without acting (Back, Close, Cancel, Done): top right, the same size on every popup.</summary>
        public static Button PopClose(RectTransform d, string label, Action onClick) =>
            Hotkey(Btn(d, label, d.rect.width - PopPad - PopCloseW, 30, PopCloseW, PopCloseH, onClick, 16), Key.Escape);

        /// <summary>
        /// Lets a key press the button, so a popup works without the pointer: Escape for the way out, Enter for the main
        /// action, a digit for a numbered choice. Only the newest button asking for a key answers it (the popup on top).
        /// </summary>
        public static Button Hotkey(Button b, Key key)
        {
            if (b != null) b.gameObject.AddComponent<KeyClick>().Key = key;
            return b;
        }

        /// <summary>
        /// Fits the popup to its content (which ends at <paramref name="contentBottom"/>), centres it, and puts its
        /// actions in a row at the bottom right, the last one the main one. Returns the buttons in the order given.
        /// </summary>
        public static Button[] PopFooter(RectTransform d, float contentBottom, params (string label, Action onClick)[] actions)
            => PopFooter(d, contentBottom, true, actions);

        /// <summary>The same footer with no button filled: for a popup whose real choice is in its body (cards to pick) and whose buttons are the lesser ways out.</summary>
        public static Button[] PopFooterPlain(RectTransform d, float contentBottom, params (string label, Action onClick)[] actions)
            => PopFooter(d, contentBottom, false, actions);

        static Button[] PopFooter(RectTransform d, float contentBottom, bool primary, (string label, Action onClick)[] actions)
        {
            float w = d.rect.width;
            float h = Mathf.Round(contentBottom + (actions.Length > 0 ? 28f + PopBtnH : 0f) + PopPad);
            var parent = (RectTransform)d.parent;
            Place(d, Mathf.Round((parent.rect.width - w) / 2f), Mathf.Round((parent.rect.height - h) / 2f), w, h);
            var buttons = new Button[actions.Length];
            float x = w - PopPad;
            for (int i = actions.Length - 1; i >= 0; i--)
            {
                x -= PopBtnW;
                buttons[i] = Btn(d, actions[i].label, x, h - PopPad - PopBtnH, PopBtnW, PopBtnH, actions[i].onClick, 26);
                x -= PopGap;
            }
            if (primary && buttons.Length > 0) Hotkey(Primary(buttons[buttons.Length - 1]), Key.Enter);
            return buttons;
        }

        /// <summary>The height <paramref name="t"/> needs at its width, rounded up.</summary>
        public static float TextHeight(TextMeshProUGUI t)
        {
            t.ForceMeshUpdate();
            return Mathf.Ceil(t.GetPreferredValues(t.text, t.rectTransform.rect.width, 9999f).y);
        }

        /// <summary>A button in the dark look: a riveted key with a lit strip (a chip when short), or without the drawn kit glass with a lit edge. Its label is in the faction colour.</summary>
        static Button GlassBtn(Transform parent, string label, float x, float y, float w, float h, float fontSize)
        {
            bool kit = KitOn;
            Image img;
            if (kit)
            {
                var (body, lit) = KitBody(parent, w, h, true);
                img = DrawnPane(parent, "Button " + label, x, y, w, h, body, lit);
            }
            else img = GlassPane(parent, "Button " + label, x, y, w, h, 0.85f, 0.75f);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            // dark glass has to be lit past white to show under the pointer; drawn metal only comes up to full
            colors.normalColor = kit ? new Color(0.84f, 0.84f, 0.84f, 1f) : new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.highlightedColor = kit ? Color.white : new Color(1.6f, 1.6f, 1.6f, 1f);
            colors.pressedColor = kit ? new Color(0.62f, 0.62f, 0.62f, 1f) : new Color(0.55f, 0.55f, 0.55f, 1f);
            colors.selectedColor = colors.normalColor;
            colors.disabledColor = new Color(0.35f, 0.35f, 0.35f, 0.5f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.05f;
            btn.colors = colors;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            var t = Heading(img.transform, label, fontSize, 0, 0, w, h, TextAlignmentOptions.Center, GlassText);
            Stretch(t.rectTransform);
            FitButtonLabel(t, w, h);
            img.gameObject.AddComponent<GlassLabelDim>().Init(btn, t);
            if (kit) KeyFeel.On(btn);
            return btn;
        }

        /// <summary>How far in from a drawn key's edge its frame ends and its face begins (x from the sides, y from top and bottom).</summary>
        public static Vector2 FaceInset(Image key) => key != null && Skin.IsKit(key.sprite, "chip") ? new Vector2(7, 7) : new Vector2(10, 10);

        /// <summary>
        /// The one main action on a screen: its face filled in the frame colour with dark text. Every other button
        /// stays dark. <see cref="PopFooter"/> does this to its last button.
        /// </summary>
        public static Button Primary(Button b)
        {
            if (b == null || !GlassMode) return b;
            var pane = b.targetGraphic as Image;
            if (IsKit(pane) && (Skin.IsKit(pane.sprite, "key") || Skin.IsKit(pane.sprite, "chip")))
            {
                // the main key: its face lit in the faction colour inside the same metal frame (once, however often asked)
                if (pane.transform.Find("Face") == null)
                {
                    var face = Fill(pane.transform, "Face", 0, 0, 10, 10, new Color(Tone.r, Tone.g, Tone.b, 1f));
                    face.rectTransform.anchorMin = Vector2.zero;
                    face.rectTransform.anchorMax = Vector2.one;
                    var inset = FaceInset(pane);
                    face.rectTransform.offsetMin = new Vector2(inset.x + 1, inset.y); // the strip's side is a pixel deeper
                    face.rectTransform.offsetMax = new Vector2(-inset.x, -inset.y);
                    face.transform.SetAsFirstSibling();
                    face.raycastTarget = false;
                }
            }
            else if (pane != null) pane.color = new Color(Tone.r, Tone.g, Tone.b, 1f);
            var dim = b.GetComponent<GlassLabelDim>();
            if (dim != null) dim.Fill();
            return b;
        }

        /// <summary>
        /// One tab of a row. The open tab is lit in the frame colour with a bar under it; the others are plain buttons.
        /// The same on every screen that has tabs.
        /// </summary>
        public static Button Tab(Transform parent, string label, float x, float y, float w, float h, bool open, Action onClick)
        {
            var b = Btn(parent, label, x, y, w, h, open ? null : onClick, 16);
            if (open)
            {
                var pane = b.targetGraphic as Image;
                if (pane != null) Accent(pane, Tone);
                Fill(b.transform, "Open", 8, h - 5, w - 16, 3, Tone);
            }
            else
            {
                var t = b.GetComponentInChildren<TextMeshProUGUI>();
                if (t != null) t.color = new Color(Tone.r, Tone.g, Tone.b, 0.6f);
            }
            return b;
        }

        /// <summary>
        /// The foot of a card that is itself the button (a fleet, an edict, a reward): a rule and what clicking it does,
        /// so the choice is said out loud on the thing chosen.
        /// </summary>
        public static void CardAction(Transform card, float w, float y, string label, Color? color = null)
        {
            var c = color ?? Tone;
            Fill(card, "Rule", 18, y, w - 36, 1, Skin.Alpha(c, 0.35f));
            Heading(card, label, 16, 18, y + 10, w - 36, 24, TextAlignmentOptions.Center, c).raycastTarget = false;
        }

        /// <summary>Dims a button's label, strip and lit face while the button cannot be pressed.</summary>
        sealed class GlassLabelDim : MonoBehaviour
        {
            Button button;
            TextMeshProUGUI label;
            bool was = true, filled;

            public void Fill()
            {
                filled = true;
                if (label != null) label.color = Skin.Ink;
            }

            public void Init(Button b, TextMeshProUGUI t)
            {
                button = b;
                label = t;
            }

            void LateUpdate()
            {
                if (button == null || label == null || button.interactable == was) return;
                was = button.interactable;
                if (filled) label.color = was ? Skin.Ink : new Color(Skin.Ink.r, Skin.Ink.g, Skin.Ink.b, 0.6f);
                else label.color = was ? GlassText : new Color(GlassText.r, GlassText.g, GlassText.b, 0.55f); // still readable: which action is closed matters
                // a key that cannot be pressed goes dark all over: its strip and its lit face with it
                Dim("Edge", was ? 1f : 0.25f);
                Dim("Face", was ? 1f : 0.45f);
            }

            void Dim(string child, float a)
            {
                var img = transform.Find(child)?.GetComponent<Image>();
                if (img != null) img.color = new Color(img.color.r, img.color.g, img.color.b, a);
            }
        }

        public static void SetButtonLabel(Button b, string text)
        {
            var t = b.GetComponentInChildren<TextMeshProUGUI>();
            if (t != null) t.text = text.ToUpperInvariant();
        }

        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>
        /// A full-screen background image scaled by a whole number and cropped (pixel art stays crisp). Behind a whole
        /// screen it also dresses the bars beyond the layout (see <see cref="PixelScaler.Dress"/>).
        /// </summary>
        public static Image Backdrop(Transform parent, string spriteName, Color? tint = null)
        {
            var s = ArtLibrary.Instance.Sprite(spriteName);
            var img = Img(parent, "Backdrop", s, 0, 0, RefW, RefH, tint ?? Color.white);
            if (s == null)
            {
                img.sprite = Skin.Pixel;
                img.color = Skin.Ink;
                return img;
            }
            float scale = Mathf.Ceil(Mathf.Max(RefW / s.rect.width, RefH / s.rect.height));
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(s.rect.width * scale, s.rect.height * scale);
            if (parent.parent != null && parent.parent.GetComponent<Canvas>() != null) PixelScaler.Dress(s, scale, img.color);
            return img;
        }

        /// <summary>Invisible click catcher that calls back with pointer events.</summary>
        public static PointerRelay Catcher(Transform parent, string name, float x, float y, float w, float h)
        {
            var img = Img(parent, name, Skin.Pixel, x, y, w, h, new Color(0, 0, 0, 0));
            img.raycastTarget = true;
            return img.gameObject.AddComponent<PointerRelay>();
        }

        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
        }
    }

    /// <summary>
    /// Keeps a canvas (and the main camera) at a whole-number pixel scale as the window changes, and covers
    /// whatever lies outside the 1920x1080 layout with the screen's own backdrop, carried on as its mirror image and
    /// dimmed. A canvas that fills the screen itself (<see cref="Fills"/>) has nothing to cover.
    /// </summary>
    public sealed class PixelScaler : MonoBehaviour
    {
        CanvasScaler scaler;
        RectTransform[] bars;
        int w, h;
        bool fit;
        /// <summary>This canvas draws to the screen's edges.</summary>
        public bool Fills;

        static Sprite art;
        static float artScale = 3f;
        static Color artTint = Color.white;
        static int artVersion;
        int artShown;

        /// <summary>What the bars show from now on: a backdrop, at the scale and tint it is drawn with.</summary>
        public static void Dress(Sprite sprite, float scale, Color tint)
        {
            art = sprite;
            artScale = scale;
            artTint = tint;
            artVersion++;
        }

        void Start()
        {
            scaler = GetComponent<CanvasScaler>();
            bars = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                var img = Ui.Img(transform, "Letterbox", Skin.Pixel, 0, 0, 0, 0, Color.black);
                img.raycastTarget = true;
                bars[i] = img.rectTransform;
                bars[i].anchorMin = bars[i].anchorMax = bars[i].pivot = new Vector2(0.5f, 0.5f);
                bars[i].gameObject.AddComponent<RectMask2D>();
            }
            Apply();
        }

        void LateUpdate()
        {
            if (Screen.width != w || Screen.height != h || fit != Ui.FitScale || artShown != artVersion) Apply();
            // keep the bars over everything, but only touch the hierarchy when something was added above them
            if (bars[3].GetSiblingIndex() != transform.childCount - 1)
                for (int i = 0; i < 4; i++) bars[i].SetAsLastSibling();
        }

        void Apply()
        {
            w = Screen.width;
            h = Screen.height;
            fit = Ui.FitScale;
            float k = Ui.Scale;
            // Existing labels also need their smooth bitmap twin when a live resize crosses 1x.
            if (Skin.Fractional(scaler.scaleFactor) != Skin.Fractional(k))
                foreach (var label in GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    var font = Skin.ForScreen(label.font);
                    if (font != null && font != label.font) label.font = font;
                }
            scaler.scaleFactor = k;
            var cam = Camera.main;
            if (cam != null && cam.orthographic) cam.orthographicSize = Ui.WorldHalfHeight;

            // Canvas size in layout pixels; bars cover everything beyond the centred 1920x1080 root.
            float cw = w / (float)k, ch = h / (float)k;
            float sideW = Mathf.Max(0f, (cw - Ui.RefW) / 2f) + 2f, capH = Mathf.Max(0f, (ch - Ui.RefH) / 2f) + 2f;
            artShown = artVersion;
            Set(bars[0], -(Ui.RefW / 2f + sideW / 2f), 0, sideW, ch + 4f, !Fills && cw > Ui.RefW);
            Set(bars[1], Ui.RefW / 2f + sideW / 2f, 0, sideW, ch + 4f, !Fills && cw > Ui.RefW);
            Set(bars[2], 0, Ui.RefH / 2f + capH / 2f, cw + 4f, capH, !Fills && ch > Ui.RefH);
            Set(bars[3], 0, -(Ui.RefH / 2f + capH / 2f), cw + 4f, capH, !Fills && ch > Ui.RefH);
        }

        static void Set(RectTransform rt, float x, float y, float bw, float bh, bool on)
        {
            rt.gameObject.SetActive(on);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(bw, bh);
            Ui.Clear(rt);
            if (!on || art == null) return;
            // the backdrop's tiles, every other one mirrored, so the picture runs on past the layout without a seam
            float tw = art.rect.width * artScale, th = art.rect.height * artScale;
            for (int i = -Reach; i <= Reach; i++)
                for (int j = -Reach; j <= Reach; j++)
                {
                    float px = i * tw - x, py = j * th - y;
                    if (Mathf.Abs(px) >= (tw + bw) / 2f || Mathf.Abs(py) >= (th + bh) / 2f) continue;
                    var t = Centred(rt, art, px, py, tw, th, new Color(artTint.r * Dim, artTint.g * Dim, artTint.b * Dim, 1f));
                    t.localScale = new Vector3(i % 2 == 0 ? 1f : -1f, j % 2 == 0 ? 1f : -1f, 1f);
                }
            // a thin rim along the layout's edge
            var rim = new Color(0.55f, 0.6f, 0.7f, 0.25f);
            if (x != 0f) Centred(rt, Skin.Pixel, -Mathf.Sign(x) * (bw / 2f - 1f), 0f, 2f, Ui.RefH, rim);
            else Centred(rt, Skin.Pixel, 0f, -Mathf.Sign(y) * (bh / 2f - 1f), Ui.RefW, 2f, rim);
        }

        /// <summary>Copies of the backdrop each way from the middle, and how much light the bars keep of it.</summary>
        const int Reach = 3;
        const float Dim = 0.4f;

        static RectTransform Centred(Transform parent, Sprite s, float x, float y, float w, float h, Color col)
        {
            var rt = Ui.Img(parent, "Art", s, 0, 0, w, h, col).rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            return rt;
        }
    }

    /// <summary>Fades a graphic in and out, to draw the eye without scaling anything.</summary>
    public sealed class Blink : MonoBehaviour
    {
        public float Speed = 3f, Min = 0.3f;
        Graphic graphic;

        void Awake() => graphic = GetComponent<Graphic>();

        void Update()
        {
            if (graphic == null) return;
            var c = graphic.color;
            c.a = Min + (1f - Min) * Mathf.Abs(Mathf.Sin(Time.unscaledTime * Speed));
            graphic.color = c;
        }
    }

    /// <summary>Brass label on steel; dark label when the button turns brass under the pointer; grey when disabled.</summary>
    public sealed class ButtonLabelTint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        Button button;
        TextMeshProUGUI label;
        bool hover;

        public void Init(Button b, TextMeshProUGUI t)
        {
            button = b;
            label = t;
        }

        public void OnPointerEnter(PointerEventData e) => hover = true;
        public void OnPointerExit(PointerEventData e) => hover = false;
        void OnDisable() => hover = false;

        void LateUpdate()
        {
            if (label == null || button == null) return;
            label.color = !button.interactable ? Skin.Faint : hover ? Skin.BrassLight : Skin.Brass;
        }
    }

    /// <summary>Forwards pointer events from a UI element to plain callbacks.</summary>
    public sealed class PointerRelay : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
    {
        public Action<PointerEventData> Click, Move;
        public Action Enter, Exit;

        public void OnPointerClick(PointerEventData e) => Click?.Invoke(e);
        public void OnPointerEnter(PointerEventData e) => Enter?.Invoke();
        public void OnPointerExit(PointerEventData e) => Exit?.Invoke();
        public void OnPointerMove(PointerEventData e) => Move?.Invoke(e);
    }

    /// <summary>Plays short sound effects by library name. Missing clips are silently skipped.</summary>
    public static class Sfx
    {
        static float volume = -1f;

        /// <summary>The Effects slider, 0 to 1, remembered between sessions. The bus gain is its square (see <see cref="Bus.Gain"/>).</summary>
        public static float Volume
        {
            get
            {
                if (volume < 0f) volume = Bus.Load("silence_sfx_level", "silence_sfx_volume", 0.6f);
                return volume;
            }
            set
            {
                volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat("silence_sfx_level", volume);
            }
        }

        /// <summary>How far each big hit pushes the music down, in dB. The music comes back on its own.</summary>
        static readonly System.Collections.Generic.Dictionary<string, float> Ducks = new System.Collections.Generic.Dictionary<string, float>
        {
            ["sfx_explosion"] = -9f, ["sfx_hit_heavy"] = -5f, ["sfx_blast"] = -4f, ["sfx_slug"] = -3f, ["sfx_crit"] = -3f,
        };

        /// <summary>
        /// The mix: how loud each clip sits against the others. The mono UI one-shots retain their own
        /// relative levels on import (a hover peaks 12 dB below a fit) and use the default gain. A kill is the loudest thing in a fight; engines and the interface sit well under the guns.
        /// </summary>
        static readonly System.Collections.Generic.Dictionary<string, float> Mix = new System.Collections.Generic.Dictionary<string, float>
        {
            ["sfx_explosion"] = 1f, ["sfx_hit_heavy"] = 0.9f, ["sfx_blast"] = 0.8f, ["sfx_slug"] = 0.75f,
            ["sfx_hit"] = 0.7f, ["sfx_lance"] = 0.7f, ["sfx_crit"] = 0.65f, ["sfx_plasma"] = 0.6f, ["sfx_acid"] = 0.6f,
            ["sfx_battery"] = 0.55f, ["sfx_ion"] = 0.55f, ["sfx_overheat"] = 0.55f, ["sfx_pop"] = 0.55f,
            ["sfx_shield"] = 0.5f, ["sfx_fire"] = 0.5f, ["sfx_missile"] = 0.45f, ["sfx_armor"] = 0.45f,
            ["sfx_engine"] = 0.28f, ["sfx_click"] = 0.5f, ["sfx_type"] = 0.3f, ["sfx_card"] = 0.6f,
            // each fleet's own controls: a press sits where the plain click does, a hover well under it
            ["sfx_click_asc"] = 0.5f, ["sfx_click_con"] = 0.4f, ["sfx_click_cho"] = 0.4f,
            ["sfx_ui_hover_a_asc"] = 0.10f, ["sfx_ui_hover_b_asc"] = 0.10f, ["sfx_ui_hover_a_con"] = 0.13f, ["sfx_ui_hover_b_con"] = 0.13f,
            ["sfx_ui_hover_a_cho"] = 0.09f, ["sfx_ui_hover_b_cho"] = 0.09f,
            ["sfx_seal"] = 0.75f, ["sfx_seal_break"] = 0.6f, ["sfx_vote_tick"] = 0.22f, ["sfx_vote_carried"] = 0.55f, ["sfx_cho_grow"] = 0.22f,
            ["sfx_yard_work"] = 0.30f, ["sfx_yard_work_cho"] = 0.30f, ["sfx_yard_dock"] = 0.55f, ["sfx_yard_dock_cho"] = 0.45f,
            ["sfx_yard_stamp"] = 0.60f, ["sfx_yard_stamp_cho"] = 0.45f,
        };

        /// <summary>The sounds a fleet can have its own of (sfx_click_asc, sfx_yard_dock_cho): the controls and the shipyard.</summary>
        static bool IsControl(string clip) => clip.StartsWith("sfx_yard_", StringComparison.Ordinal) || clip == "sfx_click" || clip == "sfx_ui_hover_a" || clip == "sfx_ui_hover_b";

        static AudioSource[] voices;
        static readonly System.Collections.Generic.Dictionary<string, float> lastPlayed = new System.Collections.Generic.Dictionary<string, float>();

        /// <summary>
        /// Play a clip. Each play is pitched a few percent off (<paramref name="vary"/>) so a volley never sounds like a
        /// loop, and can be panned (-1 left to 1 right) to where it happens on screen. Eight voices, so overlapping
        /// hits ring out together instead of cutting each other off; the same clip twice within 50 ms plays quieter.
        /// </summary>
        public static void Play(string clip, float volume = 1f, float pan = 0f, float vary = 0.05f)
        {
            if (Ui.Look != "" && IsControl(clip) && ArtLibrary.Instance.Clip(clip + "_" + Ui.Look) != null) clip += "_" + Ui.Look;
            var c = ArtLibrary.Instance.Clip(clip);
            if (c == null) return;
            if (voices == null || voices[0] == null)
            {
                var go = new GameObject("Sfx");
                UnityEngine.Object.DontDestroyOnLoad(go);
                voices = new AudioSource[8];
                for (int i = 0; i < voices.Length; i++)
                {
                    voices[i] = go.AddComponent<AudioSource>();
                    voices[i].playOnAwake = false;
                    voices[i].spatialBlend = 0f;
                }
            }
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(clip, out float at) && now - at < 0.05f) volume *= 0.5f;
            lastPlayed[clip] = now;
            // a free voice if there is one, else the one nearest its end
            AudioSource v = voices[0];
            float best = float.MaxValue;
            foreach (var s in voices)
            {
                if (!s.isPlaying) { v = s; break; }
                float left = s.clip == null ? 0f : s.clip.length - s.time;
                if (left < best) { best = left; v = s; }
            }
            Bus.EnsureLimiter();
            if (Ducks.TryGetValue(clip, out float duck)) Music.Duck(duck * Mathf.Clamp01(volume));
            v.Stop();
            v.clip = c;
            v.volume = Bus.Gain(Volume) * volume * (Mix.TryGetValue(clip, out float g) ? g : 1f);
            v.pitch = 1f + UnityEngine.Random.Range(-vary, vary);
            v.panStereo = Mathf.Clamp(pan, -1f, 1f) * 0.7f;
            v.Play();
        }
    }

    /// <summary>
    /// One looping music track at a time, by library name, cross-faded when the screen changes. Asking for the
    /// track that is already playing does nothing, so every screen can simply say what it wants.
    /// </summary>
    public sealed class Music : MonoBehaviour
    {
        const float FadeSeconds = 1.5f;
        static Music player;
        static float volume = -1f;

        AudioSource front, back;
        string current = "";
        float fade;              // 0 to 1: the cross-fade, apart from the slider and the duck
        float duckDb, duckHold;  // the duck: how deep, and how long it stays down before it comes back

        /// <summary>The Music slider, 0 to 1, remembered between sessions. The bus gain is its square.</summary>
        public static float Volume
        {
            get
            {
                if (volume < 0f) volume = Bus.Load("silence_music_level", "silence_music_volume", 0.35f);
                return volume;
            }
            set
            {
                volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat("silence_music_level", volume);
            }
        }

        /// <summary>
        /// Push the music down by <paramref name="db"/> (negative) under a big hit. The deepest duck wins, holds a
        /// moment, then the music comes back over about a second. A gain of its own, so it never touches the slider.
        /// </summary>
        public static void Duck(float db)
        {
            if (player == null || db >= 0f) return;
            if (db < player.duckDb) player.duckDb = db;
            player.duckHold = 0.25f;
        }

        /// <summary>Name of the track now playing, or empty.</summary>
        public static string Current => player != null ? player.current : "";

        public static void Play(string clip)
        {
            if (player == null)
            {
                var go = new GameObject("Music");
                DontDestroyOnLoad(go);
                player = go.AddComponent<Music>();
                player.front = go.AddComponent<AudioSource>();
                player.back = go.AddComponent<AudioSource>();
                foreach (var s in new[] { player.front, player.back })
                {
                    s.loop = true;
                    s.playOnAwake = false;
                    s.volume = 0f;
                }
            }
            if (player.current == clip) return;
            var c = ArtLibrary.Instance.Clip(clip);
            if (c == null) return;
            player.current = clip;
            // The old track fades out on the back source while the new one fades in on the front.
            var swap = player.front;
            player.front = player.back;
            player.back = swap;
            player.front.clip = c;
            player.front.volume = 0f;
            player.front.Play();
            // the old track keeps the level it had and fades from there; the first track fades in from silence
            player.fade = player.back.isPlaying ? 1f - player.fade : 0f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            fade = Mathf.MoveTowards(fade, 1f, dt / FadeSeconds);
            if (duckHold > 0f) duckHold -= dt;
            else duckDb = Mathf.MoveTowards(duckDb, 0f, 10f * dt); // 10 dB a second: back from a kill in about a second
            float gain = Bus.Gain(Volume) * Mathf.Pow(10f, duckDb / 20f);
            front.volume = gain * fade;
            back.volume = gain * (1f - fade);
            if (back.isPlaying && back.volume <= 0f) back.Stop();
        }
    }

    /// <summary>
    /// What the Effects and Music buses share: sliders to gain, and a limiter on everything that reaches the speakers.
    /// </summary>
    public static class Bus
    {
        /// <summary>
        /// Slider (0 to 1) to gain. Squared, so each step of the slider sounds like an even step: a plain slider puts
        /// nearly all the change in its bottom fifth. Half way is about -12 dB.
        /// </summary>
        public static float Gain(float slider) => slider * slider;

        /// <summary>
        /// Read a slider. Older saves kept the gain itself under <paramref name="oldKey"/>; its square root is the
        /// slider that sounds the same, so nobody's game gets quieter when the curve changed.
        /// </summary>
        public static float Load(string key, string oldKey, float fallback)
        {
            if (PlayerPrefs.HasKey(key)) return Mathf.Clamp01(PlayerPrefs.GetFloat(key));
            if (PlayerPrefs.HasKey(oldKey)) return Mathf.Sqrt(Mathf.Clamp01(PlayerPrefs.GetFloat(oldKey)));
            return Mathf.Sqrt(fallback);
        }

        static AudioListener listener;

        /// <summary>Put the limiter on this scene's listener, once.</summary>
        public static void EnsureLimiter()
        {
            if (listener != null) return;
            listener = UnityEngine.Object.FindAnyObjectByType<AudioListener>();
            if (listener != null && listener.GetComponent<Limiter>() == null) listener.gameObject.AddComponent<Limiter>();
        }
    }

    /// <summary>
    /// A safety net on the master: when a kill, a volley and the music land together, it turns the whole mix down
    /// for a moment instead of letting it clip. Peaks stop at -1 dBFS; it lets go over about a tenth of a second.
    /// It is not the mix (that is <c>Sfx.Mix</c>); in a normal fight it does nothing.
    /// </summary>
    public sealed class Limiter : MonoBehaviour
    {
        const float Ceiling = 0.891f; // -1 dBFS
        float env, release;

        void Awake() => release = Mathf.Exp(-1f / (0.1f * AudioSettings.outputSampleRate));

        void OnAudioFilterRead(float[] data, int channels)
        {
            for (int i = 0; i < data.Length; i += channels)
            {
                float peak = 0f;
                for (int c = 0; c < channels; c++) peak = Mathf.Max(peak, Mathf.Abs(data[i + c]));
                env = peak > env ? peak : env * release + peak * (1f - release);
                if (env <= Ceiling) continue;
                float g = Ceiling / env;
                for (int c = 0; c < channels; c++) data[i + c] *= g;
            }
        }
    }

    /// <summary>Presses its button when its key is pressed (see <see cref="Ui.Hotkey"/>).</summary>
    public sealed class KeyClick : MonoBehaviour
    {
        public Key Key;

        static readonly List<KeyClick> live = new List<KeyClick>();
        static readonly Dictionary<Key, int> answered = new Dictionary<Key, int>();
        Button button;

        void Awake() => button = GetComponent<Button>();
        void OnEnable() => live.Add(this);
        void OnDisable() => live.Remove(this);

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || button == null || !kb[Key].wasPressedThisFrame) return;
            // one press, one button: closing a popup must not also press the key's button on the popup beneath
            if (answered.TryGetValue(Key, out int frame) && frame == Time.frameCount) return;
            // typing in a field (the seed) is not a command
            var focus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (focus != null && focus.GetComponent<TMP_InputField>() != null) return;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (live[i].Key != Key) continue;
                if (live[i] != this) return; // a newer popup owns this key
                break;
            }
            answered[Key] = Time.frameCount;
            if (button.IsInteractable()) button.onClick.Invoke();
        }
    }
}
