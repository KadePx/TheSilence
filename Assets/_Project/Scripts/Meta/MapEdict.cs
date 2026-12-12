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

        string EdictPenalty => run.Field
            ? $"Broken: an Inquisitor comes aboard and takes {content.Config.EdictPenaltyOrdinals} Ordinals for the audit."
            : $"Broken: an Inquisitor comes aboard (a junk card that costs 1 command whenever it is drawn) and {content.Config.EdictPenaltyOrdinals} Ordinals are taken for the audit.";

        /// <summary>Two orders, and no way to refuse both. Shown before the first jump of each sector.</summary>
        void ShowEdictChoice()
        {
            const float w = 1240, h = 640;
            var d = OpenDialog(w, h, 0.86f, doc: true);
            Ui.PopHeader(d, "From Lumen - by the hand of the Prime", "Edict of the Prime", named: true);
            Ui.Body(d, "An Edict is obeyed or it is failed. It is not declined. Take one; it is judged when you reach the gate.", 16, 40, 100, w - 80, 16, TextAlignmentOptions.TopLeft, Skin.Dim);
            float tallest = 0;
            var cards = new List<RectTransform>();
            for (int i = 0; i < run.EdictChoices.Count; i++)
            {
                var e = content.Edict(run.EdictChoices[i]);
                int index = i;
                var b = Ui.Btn(d, "", 40 + i * 590, 140, 570, 400, () => TakeEdict(index));
                float y = 24;
                Ui.Heading(b.transform, e.Name, 16, 28, y, 514, 36, TextAlignmentOptions.Left, PrimeGold);
                y += 42;
                // The decree is the Prime's voice: plain label, not marked up as rules text.
                var decree = Ui.Label(b.transform, "\"" + e.Decree + "\"", Skin.BodyBold, 16, Skin.Hex("ffe0b0"), 28, y, 514, 80, TextAlignmentOptions.TopLeft);
                decree.lineSpacing = 10f;
                y += Ui.TextHeight(decree) + 18;
                foreach (var (head, tone, body) in new[]
                {
                    ("The order", Skin.BrassDark, e.Text),
                    ("Obeyed", Skin.Good, Cap(RunRules.EdictReward(content, e)) + "."),
                    ("Broken", Skin.Bad, $"An Inquisitor comes aboard, and {content.Config.EdictPenaltyOrdinals} Ordinals are taken."),
                })
                {
                    Ui.Stamp(b.transform, head, 12, 28, y, 300, 14, TextAlignmentOptions.Left, tone);
                    var t = Ui.Body(b.transform, body, 16, 28, y + 20, 514, 40, TextAlignmentOptions.TopLeft, Skin.Text);
                    y += 20 + Ui.TextHeight(t) + 14;
                }
                tallest = Mathf.Max(tallest, y + 10);
                cards.Add(b.GetComponent<RectTransform>());
                Tip.On(b.targetGraphic, e.Name, () => e.Text + "\n\n" + EdictPenalty, "fff0b8");
            }
            foreach (var c in cards)
            {
                Ui.CardAction(c, 570, tallest, "Take this edict", PrimeGold);
                c.sizeDelta = new Vector2(570, tallest + 46);
            }
            tallest += 46;
            var note = Ui.Body(d, "Leaving without choosing takes the first.", 16, 40, 140 + tallest + 16, w - 80, 16, TextAlignmentOptions.TopLeft, Skin.Faint);
            Ui.PopFooter(d, 140 + tallest + 16 + Ui.TextHeight(note));
        }

        public void TakeEdict(int index)
        {
            string error = RunRules.AcceptEdict(run, content, index);
            if (error == null) Sfx.Play("sfx_click");
            Commit(error);
        }

        /// <summary>The Edict in force, under the fleet: its name and how it stands. Hover for the order and what rides on it.</summary>
        float EdictPanel(float y)
        {
            if (string.IsNullOrEmpty(run.Edict.Id)) return y;
            var e = content.Edict(run.Edict.Id);
            var card = Ui.Panel(fleetRoot, "Edict", 0, y, FleetW, 66);
            Ui.Stamp(card.transform, "Edict of the Prime", 12, 16, 12, 220, 14, TextAlignmentOptions.Left, Skin.BrassDark);
            var name = Ui.Label(card.transform, e.Name.ToUpperInvariant(), Skin.Stencil, 12, PrimeGold, 16, 28, FleetW - 32, 18);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            bool broken = run.Edict.Verdict == 2 || run.Edict.Failed;
            bool good = run.Edict.Verdict == 1 || (!broken && RunRules.EdictObeyed(run, content));
            var state = Ui.Label(card.transform, RunRules.EdictProgress(run, content).ToUpperInvariant(), Skin.Stencil, 12, broken ? Skin.Bad : good ? Skin.Good : Skin.Warn, 16, 46, FleetW - 32, 14);
            state.textWrappingMode = TextWrappingModes.NoWrap;
            Tip.On(card, e.Name, () => "\"" + e.Decree + "\"\n\n" + e.Text + "\n\nObeyed: " + RunRules.EdictReward(content, e) + ".\n" + EdictPenalty +
                                       (run.Edict.Verdict == 0 ? "\n\nJudged when you reach the gate." : ""), "fff0b8");
            return y + 74;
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
