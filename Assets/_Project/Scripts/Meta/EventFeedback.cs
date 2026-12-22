using Silence.Core.Run;
using Silence.View;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>A finite, non-interactive accent inside a choice or a consequence.
    /// Text and keyboard targets are at their final positions from the first frame.</summary>
    public sealed class EventFeedback : MonoBehaviour, IPointerExitHandler
    {
        ShapeGraphic fx;
        Image ship;
        Vector2 dock, centre;
        OutcomeKind kind;
        Color ink;
        float start;
        bool hover, positive;

        public static void Inspect(Button button, Vector2 centre, Color colour)
        {
            if (SettingsPanel.ReduceMotion || !SettingsPanel.Flash) return;
            var effect = button.gameObject.AddComponent<EventFeedback>();
            effect.enabled = false;
            effect.centre = centre;
            effect.ink = colour;
            effect.hover = true;
            ChoiceAudio.OnDwell(button, effect.Focus);
        }

        void Focus()
        {
            if (this == null || SettingsPanel.ReduceMotion || !SettingsPanel.Flash) return;
            StartEffect(0);
        }

        public void OnPointerExit(PointerEventData data)
        {
            if (hover) enabled = false;
        }

        public static void Play(RectTransform row, Image art, OutcomeKind kind, Vector2 centre, Color colour, int index, int amount)
        {
            if (SettingsPanel.ReduceMotion) return;
            var effect = row.gameObject.AddComponent<EventFeedback>();
            effect.kind = kind;
            effect.positive = amount > 0;
            effect.ink = colour;
            effect.centre = centre;
            if (kind == OutcomeKind.GainShip && art != null)
            {
                effect.ship = art;
                effect.dock = art.rectTransform.anchoredPosition;
            }
            effect.StartEffect(index * .07f);
        }

        void StartEffect(float delay)
        {
            if (fx == null)
            {
                fx = ShapeGraphic.Create(transform, "Event accent");
                var size = ((RectTransform)transform).rect.size;
                Ui.Place(fx.rectTransform, 0, 0, size.x, size.y);
            }
            start = Time.unscaledTime + delay;
            fx.enabled = enabled = true;
            if (ship != null) MoveShip(0);
        }

        void MoveShip(float t)
        {
            float k = Mathf.SmoothStep(0, 1, t);
            ship.rectTransform.anchoredPosition = dock + Vector2.left * Mathf.Round(36 * (1 - k));
            ship.color = Skin.Alpha(Color.white, k);
        }

        void OnDisable()
        {
            if (fx != null) fx.enabled = false;
            if (ship != null) MoveShip(1);
        }

        void Update()
        {
            float t = (Time.unscaledTime - start) / (hover ? .30f : .55f);
            if (t >= 1 || SettingsPanel.ReduceMotion)
            {
                enabled = false;
                return;
            }
            if (t < 0) return;
            fx.Clear();
            float alpha = Mathf.Sin(t * Mathf.PI);
            if (ship != null)
            {
                MoveShip(t);
                float x = Mathf.Max(14, ship.rectTransform.anchoredPosition.x + 5);
                fx.Line(new Vector2(12, centre.y), new Vector2(x, centre.y), 4, Skin.Alpha(ink, alpha));
                return;
            }
            if (hover || kind == OutcomeKind.GainRelic)
            {
                if (!SettingsPanel.Flash) return;
                float radius = hover ? 32 : 57;
                for (int i = 0; i < 14; i++)
                {
                    float a = t * 5.4f - i * .054f;
                    var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    for (int sign = -1; sign <= 1; sign += 2)
                        Dot(centre + v * (sign * radius), i < 2 ? 5 : 3, i < 2 ? Color.white : ink, alpha * (14 - i) / 14);
                }
                return;
            }
            if (kind == OutcomeKind.Scrap)
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 2.4f;
                    float r = (positive ? 1 - t : t) * (24 + i % 4 * 6);
                    var p = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    Dot(p, i % 2 == 0 ? 6 : 4, i % 3 == 1 ? Color.white : Skin.BrassLight, alpha);
                }
                return;
            }
            if (kind == OutcomeKind.RivalsAdvance)
            {
                float dir = positive ? 1 : -1;
                for (int i = 0; i < 3; i++)
                {
                    var p = centre + new Vector2(dir * (t * 40 - 30 + 10 * i), 30);
                    var tail = p - Vector2.right * (dir * 5);
                    fx.Line(tail + Vector2.up * 5, p, 3, Skin.Alpha(ink, alpha));
                    fx.Line(tail - Vector2.up * 5, p, 3, Skin.Alpha(ink, alpha));
                }
                return;
            }
            if (kind == OutcomeKind.Ordinals || kind == OutcomeKind.Darts || kind == OutcomeKind.Approval)
            {
                float x = fx.rectTransform.rect.width - 232 + (positive ? t : 1 - t) * 200;
                fx.Rect(Mathf.Round(x), centre.y - 14, 4, 28, Skin.Alpha(Color.white, alpha));
                for (int i = 0; i < 7; i++)
                {
                    int cell = positive ? i : 6 - i;
                    if (t * 10 >= i) fx.Rect(centre.x - 33 + cell * 10, centre.y + 29, 6, 5, Skin.Alpha(ink, alpha));
                }
                return;
            }
            // A repair scans upwards. Damage scans down through the hull.
            float y = centre.y + Mathf.Round((positive ? 1 - t : t) * 70 - 35);
            fx.Rect(centre.x - 36, y - 3, 72, 8, Skin.Alpha(ink, alpha * .24f));
            fx.Rect(centre.x - 36, y, 72, 2, Skin.Alpha(ink, alpha));
        }

        void Dot(Vector2 at, int size, Color colour, float alpha) =>
            fx.Rect(Mathf.Round(at.x - size / 2f), Mathf.Round(at.y - size / 2f), size, size, Skin.Alpha(colour, alpha));
    }
}
