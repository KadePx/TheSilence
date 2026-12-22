using System;
using System.Collections;
using System.Collections.Generic;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace Silence.Meta
{
    /// <summary>
    /// Arriving somewhere on the map: before the shipyard or an event opens, a short scene. Letterbox bars close in,
    /// the place comes up on the viewscreen, and whoever is there speaks first (a portrait, or a voice on the comms),
    /// typed in with the comms blip. A click or key finishes the line, the next one moves on to the dialog.
    /// </summary>
    public sealed partial class MapScreen
    {
        /// <summary>The last arrival shown (sector, node and phase), so a dialog that refreshes does not replay it.</summary>
        string arrivalShown = "";
        string eventGreeting = "";
        bool arrivalPlaying;

        // Consume the press that changed screens, including the second half of a double click.
        // Keep shortcuts and pointer raycasts in sync. Holding a modifier never locks the map.
        void GuardInput(double until = 0)
        {
            var button = Mouse.current?.leftButton;
            if (button != null && (button.isPressed || button.wasReleasedThisFrame))
                until = Time.realtimeSinceStartupAsDouble + 0.35;
            if (Time.realtimeSinceStartupAsDouble < until || ConfirmHeld()) StartCoroutine(WaitForRelease(until));
        }

        static bool ConfirmHeld()
        {
            var keys = Keyboard.current;
            return keys != null && (keys.enterKey.isPressed || keys.numpadEnterKey.isPressed || keys.spaceKey.isPressed);
        }

        IEnumerator WaitForRelease(double until)
        {
            // A missing component can be a Unity null object in the Editor, so ?? can skip AddComponent.
            if (!root.TryGetComponent<CanvasGroup>(out var group))
                group = root.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            do
            {
                yield return null;
                var button = Mouse.current?.leftButton;
                if (button != null && (button.isPressed || button.wasReleasedThisFrame))
                    until = Time.realtimeSinceStartupAsDouble + 0.35;
            }
            while (Time.realtimeSinceStartupAsDouble < until || ConfirmHeld());
            group.blocksRaycasts = group.interactable = true;
        }

        /// <summary>True (once) when the current node's dialog should open with an arrival scene.</summary>
        bool Arriving()
        {
            // marked shown only once it has played through: a scene reloaded mid-arrival plays it again
            if (AutoPilot.Instance != null && AutoPilot.Instance.Running) return false; // the bot does not stop to listen
            return !arrivalPlaying && arrivalShown != ArrivalKey;
        }

        // The named greetings describe damage. Recheck hull condition after a repair.
        string YardLine(out string original)
        {
            var lines = content.Faction.YardLines;
            original = "";
            if (lines.Count == 0) return "";
            int i = Math.Abs(run.CurrentNode * 7 + run.Sector) % lines.Count;
            original = lines[i];
            var flag = run.Flagship;
            if (original.Contains("{flagship}") && (flag.Hull >= flag.MaxHull ||
                (run.Faction == ContentLoader.Ascendancy && flag.Hull * 2 > flag.MaxHull)))
            {
                // Oskar mentions half the plating gone on Ascendancy hulls.
                int step = run.Faction == ContentLoader.Ascendancy ? lines.Count - 1 : 1;
                for (int n = 1; n < lines.Count; n++)
                {
                    string other = lines[(i + n * step) % lines.Count];
                    if (!other.Contains("{flagship}")) return other;
                }
                return "";
            }
            return original;
        }

        string GreetingText(string line)
        {
            string name = run.Flagship.Name;
            if (name.StartsWith("The ", StringComparison.OrdinalIgnoreCase))
                line = line.Replace("The {flagship}", "{flagship}");
            return line.Replace("{flagship}", name);
        }

        void ArriveAtShipyard(Action then)
        {
            var f = content.Faction;
            if (!Arriving()) { then(); return; }
            string line = YardLine(out string original);
            if (string.IsNullOrEmpty(line)) { then(); return; }
            string key = "yard:" + line;
            // A repaired ship or an older save may have heard the original line at this yard.
            if (run.Greetings?.Contains(key) == true || run.Greetings?.Contains("yard:" + original) == true)
            {
                arrivalShown = ArrivalKey;
                then();
                return;
            }
            StartCoroutine(Arrival(f.YardName, f.YardTitle, f.YardArt, f.YardKeeper, f.YardPortrait, line, key, then));
        }

        void ArriveAtEvent(EventDef ev, Action then)
        {
            if (arrivalShown == ArrivalKey) { then(); return; }
            eventGreeting = "";
            if (string.IsNullOrEmpty(ev.Greeting) || !Arriving()) { then(); return; }
            string key = "event:" + ev.Id + ":" + ev.Greeting;
            if (run.Greetings?.Contains(key) == true)
            {
                eventGreeting = GreetingText(ev.Greeting);
                arrivalShown = ArrivalKey;
                then();
                return;
            }
            StartCoroutine(Arrival("Arriving", ev.Title, ev.Art, ev.Speaker, ev.Portrait, ev.Greeting, key, then));
        }

        string ArrivalKey => $"{run.Seed}:{run.Sector}:{run.CurrentNode}:{run.Phase}";

        static float Dt => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);

        IEnumerator Arrival(string kicker, string place, string art, string speaker, string portrait, string line, string key, Action then)
        {
            arrivalPlaying = true;
            line = GreetingText(line);
            Ui.Clear(overlay);
            overlay.gameObject.SetActive(true);
            var group = overlay.gameObject.GetComponent<CanvasGroup>();
            if (group == null) group = overlay.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1f;
            var shade = Ui.Fill(overlay, "Dim", -Ui.RefW, -Ui.RefH, Ui.RefW * 3, Ui.RefH * 3, new Color(0f, 0f, 0f, 0f));
            shade.raycastTarget = true;
            const float Bar = 64f;
            var top = Ui.Fill(overlay, "BarTop", -Ui.RefW, -Bar, Ui.RefW * 3, Bar, Color.black).rectTransform;
            var bottom = Ui.Fill(overlay, "BarBottom", -Ui.RefW, Ui.RefH, Ui.RefW * 3, Bar, Color.black).rectTransform;

            // the viewscreen: the place at 3x, revealed top to bottom as it powers on
            var sprite = ArtLibrary.Instance.Sprite(art);
            const float AW = 1032f, AH = 576f, AX = (Ui.RefW - AW) / 2f, AY = 86f;
            var well = Ui.Well(overlay, "Screen", AX - 6, AY - 6, AW + 12, AH + 12);
            var clip = Ui.Box(well.transform, "Clip", 6, 6, AW, 0);
            clip.gameObject.AddComponent<RectMask2D>();
            if (sprite != null) Ui.Img(clip, "Art", sprite, 0, 0, AW, AH);
            var wellGroup = well.gameObject.AddComponent<CanvasGroup>();
            wellGroup.alpha = 0f;
            var kick = Ui.Stamp(overlay, kicker, 14, AX, AY - 40, 600, 18, TextAlignmentOptions.Left, Skin.Brass);
            var title = Ui.Heading(overlay, place, 32, AX + AW - 900, AY - 50, 900, 36, TextAlignmentOptions.Right);
            title.maxVisibleCharacters = 0;
            kick.alpha = 0f;

            // the comms plate under it
            bool face = !string.IsNullOrEmpty(portrait) && ArtLibrary.Instance.Sprite(portrait) != null;
            float PY = AY + AH + 24, PH = face ? 280f : 150f, PW = AW + 12, PX = AX - 6;
            var plate = Ui.Well(overlay, "Comms", PX, PY, PW, PH);
            var plateGroup = plate.gameObject.AddComponent<CanvasGroup>();
            plateGroup.alpha = 0f;
            float tx;
            var bars = new List<RectTransform>();
            if (face)
            {
                var frame = Ui.Well(plate.transform, "Face", 12, 12, 256, 256);
                var faceArt = ArtLibrary.Instance.Sprite(portrait);
                float fw = faceArt.rect.width * 2f, fh = faceArt.rect.height * 2f;
                Ui.Img(frame.transform, "Portrait", faceArt, (256 - fw) / 2f, (256 - fh) / 2f, fw, fh);
                tx = 296;
            }
            else
            {
                // no face: a voice on the comms, its level bouncing while it speaks
                for (int i = 0; i < 14; i++) bars.Add(Ui.Fill(plate.transform, "Level", 24 + i * 12, 75, 8, 2, Skin.Hex("6ad8ff")).rectTransform);
                tx = 220;
            }
            Ui.Stamp(plate.transform, speaker, 14, tx, 22, PW - tx - 30, 18, TextAlignmentOptions.Left, Skin.Hex("6ad8ff"));
            var said = Ui.Label(plate.transform, "\"" + line + "\"", Skin.BodyBold, 32, Skin.Hex("ffe0b0"), tx, 52, PW - tx - 30, PH - 70, TextAlignmentOptions.TopLeft);
            said.maxVisibleCharacters = 0;
            var next = Ui.Stamp(plate.transform, "Click to reveal", 14, PW - 330, PH - 30, 300, 14, TextAlignmentOptions.Right, Skin.Dim);
            next.alpha = 1f;

            // One fresh press finishes the entire reveal. A separate press dismisses it.
            int opened = Time.frameCount;
            bool rushed = false;
            bool Rush() => rushed |= Time.frameCount != opened && Typewriter.AnyPress();
            for (float t = 0; t < 0.35f && !Rush(); t += Dt)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.35f);
                shade.color = new Color(0f, 0f, 0f, 0.9f * k);
                Ui.Place(top, -Ui.RefW, -Bar + Bar * k, Ui.RefW * 3, Bar);
                Ui.Place(bottom, -Ui.RefW, Ui.RefH - Bar * k, Ui.RefW * 3, Bar);
                yield return null;
            }
            shade.color = new Color(0f, 0f, 0f, 0.9f);
            Ui.Place(top, -Ui.RefW, 0, Ui.RefW * 3, Bar);
            Ui.Place(bottom, -Ui.RefW, Ui.RefH - Bar, Ui.RefW * 3, Bar);
            Sfx.Play("sfx_card", 0.6f);
            wellGroup.alpha = 1f;
            for (float t = 0; t < 0.45f && !Rush(); t += Dt)
            {
                Ui.Place(clip, 6, 6, AW, Mathf.Round(AH * Mathf.SmoothStep(0f, 1f, t / 0.45f)));
                kick.alpha = t / 0.45f;
                yield return null;
            }
            Ui.Place(clip, 6, 6, AW, AH);
            kick.alpha = 1f;
            yield return Typewriter.Play(title, 30f, Rush);

            // the voice
            for (float t = 0; t < 0.25f && !Rush(); t += Dt)
            {
                plateGroup.alpha = t / 0.25f;
                yield return null;
            }
            plateGroup.alpha = 1f;
            bool typing = true;
            StartCoroutine(Levels(bars, () => typing));
            yield return Typewriter.Play(said, 40f, Rush);
            typing = false;
            next.text = "CLICK TO CONTINUE";
            yield return null;
            while (!Typewriter.AnyPress()) yield return null;
            Sfx.Play("sfx_click");

            for (float t = 0; t < 0.2f; t += Dt)
            {
                group.alpha = 1f - t / 0.2f;
                yield return null;
            }
            group.alpha = 1f;
            arrivalPlaying = false;
            arrivalShown = ArrivalKey;
            if (RunRules.RememberGreeting(run, key)) Game.Save();
            GuardInput(Time.realtimeSinceStartupAsDouble + 0.15);
            then();
        }

        /// <summary>The comms level meter: bounces while the voice is speaking, falls flat after.</summary>
        static IEnumerator Levels(List<RectTransform> bars, Func<bool> speaking)
        {
            if (bars.Count == 0) yield break;
            float next = 0f;
            while (bars[0] != null)
            {
                if (Time.unscaledTime >= next)
                {
                    next = Time.unscaledTime + 0.06f;
                    bool on = speaking();
                    for (int i = 0; i < bars.Count; i++)
                    {
                        float h = on ? Mathf.Round(UnityEngine.Random.Range(4f, 44f) * Mathf.Sin((i + 1) * Mathf.PI / (bars.Count + 1))) + 2f : 2f;
                        Ui.Place(bars[i], 24 + i * 12, 75 - h / 2f, 8, h);
                    }
                    if (!on) yield break;
                }
                yield return null;
            }
        }
    }
}
