using Silence.View;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>One non-interactive mesh per effect. The underlying control never moves or waits.</summary>
    public sealed class EquipmentMotion : MonoBehaviour
    {
        enum Kind { Inspect, Receipt, Mount }
        Kind kind;
        ShapeGraphic ink;
        Color tone;
        float w, h, started;
        bool stored, transfer, landed;

        static EquipmentMotion Create(RectTransform parent, string name, Kind kind, bool stored, Color tone)
        {
            var mesh = ShapeGraphic.Create(parent, name);
            var size = parent.rect.size;
            Ui.Place(mesh.rectTransform, 0, 0, size.x, size.y);
            var effect = mesh.gameObject.AddComponent<EquipmentMotion>();
            effect.enabled = false;
            effect.ink = mesh;
            effect.kind = kind;
            effect.stored = stored;
            effect.tone = tone;
            effect.w = size.x;
            effect.h = size.y;
            return effect;
        }

        // The arrow and its travelling light use the same endpoints, even when a card has no ship.
        public static EquipmentMotion Offer(Button card, bool hasIcon, Color tone)
        {
            var rt = (RectTransform)card.transform;
            if (hasIcon)
            {
                var link = ShapeGraphic.Create(rt, "Transfer");
                Ui.Place(link.rectTransform, 0, 0, rt.rect.width, 120);
                var end = new Vector2(rt.rect.width - 162, 82);
                link.Line(new Vector2(140, 82), end, 2, Skin.Alpha(tone, 0.75f));
                link.Tri(end + new Vector2(4, 0), end + new Vector2(-6, -6), end + new Vector2(-6, 6), tone);
            }
            var effect = Create(rt, "Offer catches", Kind.Inspect, false, tone);
            effect.transfer = hasIcon;
            effect.ink.enabled = false;
            ChoiceAudio.OnDwell(card, effect.Play);
            return effect;
        }

        public void ClearInspection()
        {
            enabled = false;
            ink.enabled = false;
        }

        public static void Receipt(RectTransform parent, bool stored, bool animate)
        {
            var seal = Create(parent, "Receipt seal", Kind.Receipt, stored, stored ? Skin.BrassLight : Skin.Good);
            if (animate) seal.Play();
            else seal.DrawSeal(1);
        }

        public static EquipmentMotion Mount(RectTransform parent, bool stored)
        {
            var latch = Create(parent, stored ? "Hold latch" : "Socket latch", Kind.Mount, stored,
                stored ? Skin.BrassLight : Skin.Cyan);
            latch.Play();
            return latch;
        }

        void Play()
        {
            ink.enabled = true;
            started = Time.unscaledTime;
            enabled = true;
            Update();
        }

        void Update()
        {
            float age = Time.unscaledTime - started;
            bool still = SettingsPanel.ReduceMotion;
            float t = still ? 1f : Mathf.Clamp01(age / 0.18f);
            if (kind == Kind.Mount && age >= 0.48f)
            {
                enabled = false;
                ink.enabled = false;
                return;
            }
            // Hold the landed shape without rebuilding it. Only fade the temporary hangar highlight.
            if (kind == Kind.Mount && landed)
            {
                if (!still && age > 0.30f) ink.canvasRenderer.SetAlpha((0.48f - age) / 0.18f);
                return;
            }
            ink.Clear();
            if (kind == Kind.Inspect) DrawInspection(t);
            else if (kind == Kind.Receipt) DrawSeal(t);
            else DrawMount(t);
            if (t >= 1f)
            {
                landed = true;
                if (kind != Kind.Mount) enabled = false;
            }
        }

        void DrawInspection(float t)
        {
            float inset = 7 + Mathf.Round(3 * Mathf.Min(1, t * 2));
            Corner(inset, inset, 1, 1);
            Corner(w - inset, h - inset, -1, -1);
            if (!transfer || t >= 1) return;
            float x = Mathf.Round(Mathf.Lerp(140, w - 162, t));
            float tail = Mathf.Min(20, x - 140);
            ink.Rect(x - tail, 80, tail, 4, Skin.Alpha(tone, 0.65f));
            ink.Rect(x - 4, 78, 8, 8, tone);
            ink.Rect(x - 2, 80, 4, 4, Color.white);
        }

        void Corner(float x, float y, int dx, int dy)
        {
            ink.Rect(x - (dx < 0 ? 18 : 0), y - (dy < 0 ? 3 : 0), 18, 3, tone);
            ink.Rect(x - (dx < 0 ? 3 : 0), y - (dy < 0 ? 16 : 0), 3, 16, tone);
            ink.Rect(x + (dx < 0 ? -6 : 3), y + (dy < 0 ? -6 : 3), 3, 3, Skin.Text);
        }

        void DrawMount(float t)
        {
            float travel = Mathf.Round(6 * (1 - Mathf.SmoothStep(0, 1, Mathf.Min(1, t * 1.65f))));
            float x = stored ? 2 : 2 - travel;
            float y = stored ? 2 - travel : 2;
            Corner(x, y, 1, 1);
            Corner(w - x, y, -1, 1);
            Corner(x, h - 2, 1, -1);
            Corner(w - x, h - 2, -1, -1);
            if (stored) ink.Rect(18, y, w - 36, 3, tone);
            if (t > 0.55f) ink.Rect(w / 2 - 6, 2, 12, 4, Skin.BrassLight);
        }

        // Brass cargo lid or opposed mounting jaws. Both leave a readable closed mark on the receipt.
        void DrawSeal(float t)
        {
            float x = w - 36, y = 28;
            float gap = Mathf.Round(7 * (1 - Mathf.SmoothStep(0, 1, Mathf.Min(1, t * 1.6f))));
            float lockY = y - Mathf.Round(4 * (1 - Mathf.InverseLerp(0.58f, 1, t)));
            if (stored)
            {
                ink.Rect(x - 15, y - 2, 30, 14, Skin.BrassDark);
                ink.Rect(x - 12, y, 24, 9, Skin.Ink);
                ink.Rect(x - 10, y + 2, 3, 6, Skin.Brass);
                ink.Rect(x + 7, y + 2, 3, 6, Skin.Brass);
                ink.Rect(x - 17, y - 9 - gap, 34, 7, Skin.Brass);
                ink.Rect(x - 14, y - 11 - gap, 28, 3, tone);
            }
            else
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float jaw = x + side * (10 + gap);
                    ink.Rect(jaw - 3, y - 9, 6, 18, Skin.Dim);
                    float edge = side < 0 ? jaw - 1 : jaw - 7;
                    ink.Rect(edge, y - 11, 8, 4, tone);
                    ink.Rect(edge, y + 7, 8, 4, tone);
                }
            }
            ink.Rect(x - 4, lockY - 4 - gap, 8, 9, tone);
            ink.Rect(x - 2, lockY - 2 - gap, 4, 4, Skin.Ink);
        }
    }
}
