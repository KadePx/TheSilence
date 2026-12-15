using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.View
{
    /// <summary>
    /// Every setting in one popup, the same from the menu, the map and a battle: sound, scale, and the comfort
    /// switches for the battle table. Applied at once and remembered.
    /// </summary>
    public static class SettingsPanel
    {
        public const string ShakeKey = "silence_shake", FlashKey = "silence_flash", BurnAskKey = "silence_burn_ask", MotionKey = "silence_reduce_motion", EnemySpeedKey = "silence_enemy_speed";

        public static bool Shake => PlayerPrefs.GetInt(ShakeKey, 1) == 1;
        public static bool Flash => PlayerPrefs.GetInt(FlashKey, 1) == 1;
        public static bool BurnAsk => PlayerPrefs.GetInt(BurnAskKey, 1) == 1;

        /// <summary>Off by default. On: nothing moves or blinks for show (cards that lift, pictures that zoom, markers that pulse).</summary>
        public static bool ReduceMotion => PlayerPrefs.GetInt(MotionKey, 0) == 1;

        /// <summary>
        /// How fast the enemy's turn plays: 1, 2 or 3 times. Until it is set, 1 while the field tutorial has not been
        /// seen or Reduce motion is on, else 2. Holding Space during their turn plays it at 4.
        /// </summary>
        public static int EnemySpeed
        {
            get
            {
                int v = PlayerPrefs.GetInt(EnemySpeedKey, 0);
                if (v >= 1 && v <= 3) return v;
                return !ReduceMotion && PlayerPrefs.GetInt(OpenScreen.CoachSeenKey, 0) == 1 ? 2 : 1;
            }
            set => PlayerPrefs.SetInt(EnemySpeedKey, Mathf.Clamp(value, 1, 3));
        }

        public static void Show(Transform root, System.Action closed = null)
        {
            var shade = Ui.Fill(root, "SettingsShade", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.8f));
            shade.raycastTarget = true;
            const float w = 820, h = 784;
            var d = Ui.Plate(shade.transform, "Settings", (Ui.RefW - w) / 2f, (Ui.RefH - h) / 2f, w, h).rectTransform;
            Ui.PopHeader(d, "", "Settings", closable: true);
            Ui.PopClose(d, "Done", () => { PlayerPrefs.Save(); Object.Destroy(shade.gameObject); closed?.Invoke(); });
            var rows = Ui.Box(d, "Rows", 0, 0, w, h);
            void Draw()
            {
                Ui.Clear(rows);
                Volume(rows, "Music", 116, Music.Volume, v => Music.Volume = v, Draw);
                Volume(rows, "Effects", 188, Sfx.Volume, v => { Sfx.Volume = v; Sfx.Play("sfx_click"); }, Draw);
                Switch(rows, "Scale", 260, Ui.FitScale ? "Fill screen" : "Pixel-perfect", () => { Ui.FitScale = !Ui.FitScale; Draw(); },
                    "Fill screen: as large as the screen allows, so text is at its largest; pixels slightly uneven. Pixel-perfect: every pixel even, everything may be smaller.");
                Ui.Fill(rows, "Rule", 40, 332, w - 80, 1, Skin.Alpha(Ui.Tone, 0.2f));
                Switch(rows, "Screen shake", 352, Shake ? "On" : "Off", () => { PlayerPrefs.SetInt(ShakeKey, Shake ? 0 : 1); Draw(); },
                    "The table shakes and ships rock back when a shot lands, and the table jumps when a ship is lost. Turn it off if it bothers you.");
                Switch(rows, "Hit flashes", 424, Flash ? "On" : "Off", () => { PlayerPrefs.SetInt(FlashKey, Flash ? 0 : 1); Draw(); },
                    "Ships flash when they are hit and flicker as they break up. Turn it off to keep the picture steady.");
                Switch(rows, "Ask before burns", 496, BurnAsk ? "On" : "Off", () => { PlayerPrefs.SetInt(BurnAskKey, BurnAsk ? 0 : 1); Draw(); },
                    "A move past the ring needs a Burn first. On: you are asked each time. Off: it burns without asking. Shift-click always burns without asking.");
                Switch(rows, "Reduce motion", 568, ReduceMotion ? "On" : "Off", () => { PlayerPrefs.SetInt(MotionKey, ReduceMotion ? 0 : 1); Draw(); },
                    "On: cards do not lift, pictures do not zoom and markers do not pulse; they light up instead. Screen shake and hit flashes have their own switches above.");
                Switch(rows, "Enemy turns", 640, EnemySpeed + "x", () => { EnemySpeed = EnemySpeed % 3 + 1; Draw(); },
                    "How fast the enemy's turn plays out on the field: 1x, 2x or 3x. Hold Space during their turn for 4x. Every hit is in the Log (key L).");
            }
            Draw();
            Ui.PopFooter(d, 704);
        }

        static void Volume(Transform parent, string label, float y, float value, System.Action<float> set, System.Action redraw)
        {
            int step = Mathf.RoundToInt(value * 10f);
            Ui.Body(parent, label, 16, 40, y + 14, 240, 20);
            Ui.Btn(parent, "-", 300, y, 56, 48, () => { set(Mathf.Max(0, step - 1) / 10f); redraw(); }, 16);
            for (int i = 0; i < 10; i++)
                Ui.Fill(parent, "Pip", 372 + i * 30, y + 12, 24, 24, i < step ? Ui.Tone : Skin.Faint);
            Ui.Btn(parent, "+", 684, y, 56, 48, () => { set(Mathf.Min(10, step + 1) / 10f); redraw(); }, 16);
        }

        static void Switch(Transform parent, string label, float y, string state, System.Action flip, string tip)
        {
            Ui.Body(parent, label, 16, 40, y + 14, 240, 20);
            var b = Ui.Btn(parent, state, 300, y, 440, 48, flip, 16);
            Tip.On(b.GetComponent<Image>(), label, tip);
        }
    }
}
