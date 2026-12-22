using System.Collections.Generic;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;

namespace Silence.Meta
{
    /// <summary>The Prime's Edict for the sector: the two read out at its start, and the one in force under the fleet cards.</summary>
    public sealed partial class MapScreen
    {
        static readonly Color PrimeGold = new Color(1f, 0.94f, 0.72f);

        string EdictPenalty => true
            ? $"Broken: an Inquisitor comes aboard and takes {content.Config.EdictPenaltyOrdinals} Ordinals for the audit."
            : $"Broken: an Inquisitor comes aboard (a junk card that costs 1 command whenever it is drawn) and {content.Config.EdictPenaltyOrdinals} Ordinals are taken for the audit.";

        const float DecreeW = 570f, SealAt = 456f; // a decree's width, and where across it the seal goes

        // The decrees on the screen now, so the one taken can be sealed; and how each Edict's seal last looked, so it is
        // seen to break once and not every time the map is drawn. Neither is saved: the run is what decides.
        readonly List<RectTransform> decrees = new List<RectTransform>();
        readonly List<float> sealY = new List<float>();
        static string sealSeen = "";

        /// <summary>The decree's picture. The hunt shows whoever is hunted.</summary>
        string EdictArt(EdictDef e)
        {
            if (e.Kind != "kill_commander") return "edict_" + e.Id;
            var who = content.Nemeses.Find(n => n.Id == run.Nemesis.Id);
            return ArtOr("edict_the_hunt_" + (who == null ? "" : who.Portrait.Replace("portrait_", "")), "edict_the_hunt_marrow");
        }

        /// <summary>Two orders, and no way to refuse both. Shown before the first jump of each sector.</summary>
        void ShowEdictChoice()
        {
            const float w = 1240, h = 640;
            var d = OpenDialog(w, h, 0.86f, doc: true);
            Ui.PopHeader(d, "From Lumen - by the hand of the Prime", "Edict of the Prime", named: true);
            Ui.Body(d, "An Edict is obeyed or it is failed. It is not declined. Take one; it is judged when you reach the gate.", 16, 40, 100, w - 80, 16, TextAlignmentOptions.TopLeft, Skin.Dim);
            float tallest = 0;
            decrees.Clear();
            sealY.Clear();
            for (int i = 0; i < run.EdictChoices.Count; i++)
            {
                var e = content.Edict(run.EdictChoices[i]);
                int index = i;
                var b = Ui.Btn(d, "", 40 + i * 590, 140, DecreeW, 400, () => TakeEdict(index), sound: ButtonSound.Outcome);
                Ui.Hotkey(b, UnityEngine.InputSystem.Key.Digit1 + i);
                float y = 24;
                var picture = Ui.Art(b.transform, EdictArt(e), 28, y);
                if (picture.enabled) y += picture.rectTransform.sizeDelta.y + 16;
                Ui.Heading(b.transform, e.Name, 16, 28, y, 514, 36, TextAlignmentOptions.Left, PrimeGold);
                y += 42;
                // The decree is the Prime's voice: plain label, not marked up as rules text.
                var decree = Ui.Label(b.transform, "\"" + e.Decree + "\"", Skin.BodyBold, 16, Skin.Hex("ffe0b0"), 28, y, 514, 80, TextAlignmentOptions.TopLeft);
                decree.lineSpacing = 10f;
                y += Ui.TextHeight(decree) + 18;
                float order = y;
                foreach (var (head, tone, body) in new[]
                {
                    ("The order", Skin.Brass, e.Text),
                    ("Obeyed", Skin.Good, Cap(RunRules.EdictReward(content, e)) + "."),
                    ("Broken", Skin.Bad, $"An Inquisitor comes aboard, and {content.Config.EdictPenaltyOrdinals} Ordinals are taken."),
                })
                {
                    // the order runs the full width; under it the right side is left for the seal
                    float room = y == order ? 514 : 350;
                    Ui.Stamp(b.transform, head, 12, 28, y, 300, 14, TextAlignmentOptions.Left, tone);
                    var t = Ui.Body(b.transform, body, 16, 28, y + 20, room, 40, TextAlignmentOptions.TopLeft, Skin.Text);
                    if (y == order) sealY.Add(y + 20 + Ui.TextHeight(t) + 14 + 56);
                    y += 20 + Ui.TextHeight(t) + 14;
                }
                tallest = Mathf.Max(tallest, Mathf.Max(y, sealY[i] + 60) + 4);
                decrees.Add(b.GetComponent<RectTransform>());
                // where the seal will go: a pressed ring, waiting
                var ring = ShapeGraphic.Create(b.transform, "Unsealed");
                Ui.Place(ring.rectTransform, SealAt - 48, sealY[i] - 48, 96, 96);
                for (int q = 0; q < 28; q++)
                {
                    float a = q * Mathf.PI / 14f;
                    ring.Rect(Mathf.Round(47 + Mathf.Cos(a) * 43), Mathf.Round(47 + Mathf.Sin(a) * 43), 2, 2, Skin.Alpha(PrimeGold, 0.4f));
                }
                Tip.On(b.targetGraphic, e.Name, () => e.Text + "\n\n" + EdictPenalty, "fff0b8");
            }
            foreach (var c in decrees)
            {
                Ui.CardAction(c, DecreeW, tallest, "Take this edict", PrimeGold);
                c.sizeDelta = new Vector2(DecreeW, tallest + 52);
            }
            tallest += 52;
            var note = Ui.Body(d, "Leaving without choosing takes the first.", 16, 40, 140 + tallest + 16, w - 80, 16, TextAlignmentOptions.TopLeft, Skin.Dim);
            Ui.PopFooter(d, 140 + tallest + 16 + Ui.TextHeight(note));
        }

        /// <summary>The order is taken and saved at once; then the Prime's seal comes down on it, for as long as nobody presses anything.</summary>
        public void TakeEdict(int index)
        {
            if (run.EdictChoices.Count == 0) return; // sealed already: this press only hurried the seal
            string error = RunRules.AcceptEdict(run, content, index);
            var card = error == null && index < decrees.Count ? decrees[index] : null;
            if (card == null || !overlay.gameObject.activeSelf || SettingsPanel.ReduceMotion)
            {
                if (error == null) Sfx.Play("sfx_seal");
                Commit(error);
                return;
            }
            notice = "";
            Game.Save();
            var dialog = (RectTransform)card.parent;
            var group = dialog.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; // nothing left to press: the decision is made
            foreach (var other in decrees)
                if (other != card) other.gameObject.AddComponent<CanvasGroup>().alpha = 0.3f;
            SealStamp.Play(card, "seal_edict", new Vector2(SealAt, sealY[index]), "sfx_seal", dialog, 0.62f, Refresh);
        }

        /// <summary>How the Edict's seal looks now: whole while the order stands, split once it is broken, gilded when it was obeyed.</summary>
        string SealArt => run.Edict.Verdict == 2 || run.Edict.Failed ? "seal_edict_broken" : run.Edict.Verdict == 1 ? "seal_edict_kept" : "seal_edict";

        /// <summary>The small seal beside the Edict's name. It is seen to change once, when the run has changed it.</summary>
        void Seal(RectTransform on, float cx, float cy, bool reveal)
        {
            string art = SealArt, now = run.Seed + run.Edict.Id + art;
            bool changed = sealSeen.StartsWith(run.Seed + run.Edict.Id) && sealSeen != now;
            if (changed && reveal && !SettingsPanel.ReduceMotion)
                SealStamp.Play(on, art + "_s", new Vector2(cx, cy), art == "seal_edict_broken" ? "sfx_seal_break" : "sfx_seal");
            else Ui.Art(on, changed && !reveal ? "seal_edict_s" : art + "_s", cx - 22, cy - 22).raycastTarget = false;
            if (reveal || !changed) sealSeen = now;
        }

        /// <summary>The Edict in force, under the fleet: its seal, its name and how it stands. Hover for the order and what rides on it.</summary>
        float EdictPanel(float y)
        {
            if (string.IsNullOrEmpty(run.Edict.Id)) return y;
            var e = content.Edict(run.Edict.Id);
            var card = Ui.Panel(fleetRoot, "Edict", 0, y, FleetW, 84);
            const float tx = 68;
            Seal(card.rectTransform, 38, 42, run.Phase == RunPhase.Map);
            Ui.Label(card.transform, "Edict of the Prime", Skin.BodyBold, 16, Skin.Brass, tx, 11, FleetW - tx - 12, 18).raycastTarget = false;
            var name = Ui.Label(card.transform, e.Name.ToUpperInvariant(), Skin.Stencil, 12, PrimeGold, tx, 32, FleetW - tx - 12, 18);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            bool broken = run.Edict.Verdict == 2 || run.Edict.Failed;
            bool good = run.Edict.Verdict == 1 || (!broken && RunRules.EdictObeyed(run, content));
            var state = Ui.Label(card.transform, RunRules.EdictProgress(run, content).ToUpperInvariant(), Skin.Stencil, 12, broken ? Skin.Bad : good ? Skin.Good : Skin.Warn, tx, 53, FleetW - tx - 12, 18);
            state.textWrappingMode = TextWrappingModes.NoWrap;
            state.overflowMode = TextOverflowModes.Ellipsis;
            Tip.On(card, e.Name, () => "\"" + e.Decree + "\"\n\n" + e.Text + "\n\nObeyed: " + RunRules.EdictReward(content, e) + ".\n" + EdictPenalty +
                                       "\n\n" + Cap(RunRules.EdictProgress(run, content)) + "." +
                                       (run.Edict.Verdict == 0 ? " Judged when you reach the gate." : ""), "fff0b8");
            return y + 92;
        }

        /// <summary>The Edict's verdict in the gate briefing: the seal, gilded or split, and what came of it. Returns the height it took.</summary>
        float EdictVerdict(RectTransform d, float x, float y, float w)
        {
            string line = EdictVerdictLine();
            if (line == "") return 0;
            var row = Ui.Box(d, "Verdict", x, y, w, 48);
            Seal(row, 24, 24, true);
            Ui.Body(row, line, 16, 60, 5, w - 60, 40, TextAlignmentOptions.TopLeft);
            return 60;
        }

        /// <summary>One line for the gate briefing: how the Edict was judged on arriving.</summary>
        string EdictVerdictLine()
        {
            if (string.IsNullOrEmpty(run.Edict.Id) || run.Edict.Verdict == 0) return "";
            var e = content.Edict(run.Edict.Id);
            return run.Edict.Verdict == 1
                ? $"<color=#8cc47a>The Edict was obeyed: {e.Name}.</color> {Cap(RunRules.EdictReward(content, e))}."
                : $"<color=#d9573f>The Edict was broken: {e.Name}.</color> An Inquisitor has come aboard, and {content.Config.EdictPenaltyOrdinals} Ordinals are gone.";
        }
    }
}
