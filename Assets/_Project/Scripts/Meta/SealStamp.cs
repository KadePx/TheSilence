using System;
using Silence.Data;
using Silence.View;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>
    /// Something stamped down: the Prime's wax seal, or the yard's rubber stamp. A fall, a thud, a ring of dust. What it marks
    /// is already decided and saved before this starts, so any press ends it at once and nothing is lost. With Reduce motion
    /// on it is not used.
    /// </summary>
    public sealed class SealStamp : MonoBehaviour
    {
        const float Fall = 0.13f, Jolt = 0.14f;

        Image seal;
        ShapeGraphic dust;
        RectTransform shaken;
        Vector2 rest, centre;
        Color ink;
        Action done;
        string sound;
        float start, hold;
        bool landed;

        /// <summary>
        /// Stamp <paramref name="art"/> centred on a point of <paramref name="on"/>. <paramref name="hold"/> is how long it is
        /// looked at before <paramref name="done"/> runs; with no <paramref name="done"/> the seal stays where it landed.
        /// <paramref name="ink"/> colours art drawn in white.
        /// </summary>
        public static SealStamp Play(RectTransform on, string art, Vector2 centre, string sound, RectTransform shake = null, float hold = 0f, Action done = null, Color? ink = null)
        {
            var s = on.gameObject.AddComponent<SealStamp>();
            s.dust = ShapeGraphic.Create(on, "Dust");
            s.seal = Ui.Art(on, art, 0, 0);
            s.seal.raycastTarget = false;
            s.ink = ink ?? Color.white;
            var rt = s.seal.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(centre.x, -centre.y);
            s.centre = centre;
            s.sound = sound;
            s.shaken = SettingsPanel.Shake ? shake : null;
            if (s.shaken != null) s.rest = s.shaken.anchoredPosition;
            s.hold = hold;
            s.done = done;
            s.start = Time.unscaledTime;
            s.Update();
            return s;
        }

        void Update()
        {
            float t = Time.unscaledTime - start;
            // the press that put the seal down is over by the second frame; the next one means "get on with it"
            if (t > 0f && Typewriter.AnyPress()) t = 99f;
            if (t < Fall)
            {
                float k = t / Fall;
                seal.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.9f, 1f, k * k);
                seal.color = Skin.Alpha(ink, 0.25f + 0.75f * k);
                return;
            }
            if (!landed)
            {
                landed = true;
                seal.rectTransform.localScale = Vector3.one;
                seal.color = ink;
                Sfx.Play(sound, vary: 0.01f);
            }
            float after = t - Fall;
            dust.Clear();
            if (after < 0.34f)
            {
                float k = after / 0.34f, r = seal.rectTransform.sizeDelta.x * (0.46f + 0.30f * k);
                for (int i = 0; i < 26; i++)
                {
                    float a = i * 2.399f, far = r * (0.9f + 0.22f * ((i * 7) % 5) / 5f);
                    int size = i % 3 == 0 ? 4 : 2;
                    var p = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * far;
                    dust.Rect(Mathf.Round(p.x), Mathf.Round(p.y), size, size, new Color(1f, 0.84f, 0.5f, (1f - k) * 0.9f));
                }
            }
            if (shaken != null)
            {
                float k = Mathf.Clamp01(after / Jolt);
                shaken.anchoredPosition = rest + new Vector2(0f, k < 1f ? -Mathf.Round(5f * (1f - k) * Mathf.Cos(after * 70f)) : 0f);
            }
            if (after < Mathf.Max(hold, 0.36f) && t < 90f) return;
            enabled = false;
            var next = done;
            done = null;
            next?.Invoke();
        }

        void OnDisable()
        {
            if (shaken != null) shaken.anchoredPosition = rest;
            if (dust != null) dust.Clear();
        }
    }
}
