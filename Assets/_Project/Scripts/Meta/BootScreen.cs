using System.Collections;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>
    /// The first thing on screen: a quick flash of the studio mark on black, then the menu, which fades in
    /// (<see cref="FadeInNext"/>). Uses the full-screen sprite "itskade_splash" from the art library, else "itskade_logo", otherwise the
    /// name in the logo font. Any key or click skips it.
    /// </summary>
    public sealed class BootScreen : MonoBehaviour
    {
        /// <summary>Set when the boot hands over to the menu, so the menu fades in from black once.</summary>
        public static bool FadeInNext;

        const float In = 0.35f, Hold = 0.9f, Out = 0.35f;
        CanvasGroup mark;
        bool skip;

        void Awake()
        {
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; }
            var canvas = Ui.Canvas("Boot");
            canvas.transform.SetParent(transform, false);
            var root = Ui.Root(canvas);
            Ui.Fill(root, "Black", -Ui.RefW, -Ui.RefH, Ui.RefW * 3, Ui.RefH * 3, Color.black);
            var box = Ui.Box(root, "Mark", 0, 0, Ui.RefW, Ui.RefH);
            mark = box.gameObject.AddComponent<CanvasGroup>();
            mark.alpha = 0f;
            var splash = ArtLibrary.Instance.Sprite("itskade_splash");
            var art = ArtLibrary.Instance.Sprite("itskade_logo");
            if (splash != null)
            {
                // the full 1920x1080 splash, its navy carried out into any letterbox bars
                Ui.Fill(box, "Ground", -Ui.RefW, -Ui.RefH, Ui.RefW * 3, Ui.RefH * 3, Skin.Hex("0a1024"));
                Ui.Img(box, "Splash", splash, 0, 0, Ui.RefW, Ui.RefH);
            }
            else if (art != null)
            {
                float w = art.rect.width, h = art.rect.height, k = Mathf.Max(1f, Mathf.Floor(Mathf.Min(900f / w, 400f / h)));
                Ui.Img(box, "Logo", art, (Ui.RefW - w * k) / 2f, (Ui.RefH - h * k) / 2f, w * k, h * k);
            }
            else
            {
                Ui.Label(box, "itskade.space", Skin.Logo, 96, Skin.Hex("eef1f6"), 0, Ui.RefH / 2f - 70, Ui.RefW, 110, TextAlignmentOptions.Center);
                Ui.Stamp(box, "presents", 16, 0, Ui.RefH / 2f + 50, Ui.RefW, 20, TextAlignmentOptions.Center, Skin.Dim);
            }
            StartCoroutine(Run());
        }

        void Update()
        {
            if ((Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
                (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)) skip = true;
        }

        /// <summary>Time since last frame, capped: the first frames after a load can take a second, which would eat the flash.</summary>
        static float Dt => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);

        IEnumerator Run()
        {
            yield return null;
            yield return null;
            var load = SceneManager.LoadSceneAsync(Game.MenuScene);
            load.allowSceneActivation = false;
            yield return Fade(0f, 1f, In);
            for (float t = 0; t < Hold && !skip; t += Dt) yield return null;
            yield return Fade(mark.alpha, 0f, skip ? 0.15f : Out);
            FadeInNext = true;
            load.allowSceneActivation = true;
        }

        IEnumerator Fade(float from, float to, float time)
        {
            for (float t = 0; t < time; t += Dt)
            {
                if (skip && to > from) break;
                mark.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time));
                yield return null;
            }
            mark.alpha = to;
        }
    }

    /// <summary>Fades a black cover off the screen, then removes it.</summary>
    public sealed class FadeFromBlack : MonoBehaviour
    {
        public float Time = 0.8f;
        CanvasGroup group;
        float t;

        public static void On(RectTransform root, float time)
        {
            var cover = Ui.Fill(root, "Fade", -Ui.RefW, -Ui.RefH, Ui.RefW * 3, Ui.RefH * 3, Color.black);
            cover.raycastTarget = false;
            var f = cover.gameObject.AddComponent<FadeFromBlack>();
            f.group = cover.gameObject.AddComponent<CanvasGroup>();
            f.group.blocksRaycasts = false;
            f.Time = time;
        }

        void Update()
        {
            t += Mathf.Min(UnityEngine.Time.unscaledDeltaTime, 1f / 30f);
            float k = Mathf.Clamp01(t / Time);
            group.alpha = 1f - k * k * (3f - 2f * k);
            if (k >= 1f) Destroy(gameObject);
        }
    }
}
