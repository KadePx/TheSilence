using System;
using System.Collections.Generic;
using System.Linq;
using Silence.Core.Open;
using TMPro;
using UnityEngine;

namespace Silence.View
{
    /// <summary>
    /// The field tutorial: a coach card over the first field battle. Each step says one thing to do and moves on by
    /// itself when it is done (Next skips it), so the battle is the real one and nothing is locked. It shows once; Help
    /// can bring it back.
    /// </summary>
    public sealed partial class OpenScreen
    {
        public const string CoachSeenKey = "silence_field_coach_seen";

        sealed class CoachStep
        {
            public string Title, Text;
            /// <summary>When this is true the step is done; null: a step to read, with Next.</summary>
            public Func<bool> Done;
        }

        List<CoachStep> coach;
        int coachIndex;
        RectTransform coachRoot;
        int coachShown = -1;

        bool Mine(OpenShip s) => s.Side == OpenSide.Player && !s.IsCraft;

        List<CoachStep> BuildCoach() => new List<CoachStep>
        {
            new CoachStep
            {
                Title = "Your fleet",
                Text = "Green ships are yours, red are the enemy. The gold brackets mark the ship you are steering. Click any of your ships, or press Tab, to steer another.",
            },
            new CoachStep
            {
                Title = "Move",
                Text = "The lit ring round the ship is how far the ship can still move this turn. Click a spot inside it: the ship goes there at once. It can move again until the ring is spent.",
                Done = () => battle.Ships.Any(s => Mine(s) && s.MovedThisTurn > 0),
            },
            new CoachStep
            {
                Title = "Face",
                Text = "After a move the fan shows which ways the ship may face. Click one, or press A and D. Guns fire into arcs set by the facing, and most ships are weakest aft.",
                Done = () => battle.Ships.Any(s => Mine(s) && s.Heading != s.StartHeading),
            },
            new CoachStep
            {
                Title = "Read the enemy",
                Text = "Hover an enemy ship. Its arcs show where its guns bear, and the dotted track where it will move. Try to end your turn outside those arcs.",
                Done = () => hoverShip >= 0 && battle.Ships[hoverShip].Side == OpenSide.Enemy,
            },
            new CoachStep
            {
                Title = "Fire",
                Text = "Click a weapon in the console below, or press its number, then click an enemy in the lit arc. A hit lands on the side that faces you: shields first, then that side's armor.",
                Done = () => battle.Ships.Any(s => Mine(s) && s.AP < s.MaxAP),
            },
            new CoachStep
            {
                Title = "End the turn",
                Text = "Press End turn, or Enter. Each enemy fires once from where it sits, then moves along its track. Actions you did not spend can go on Guard first.",
                Done = () => battle.Turn > 1,
            },
            new CoachStep
            {
                Title = "That is the core",
                Text = "Move, face, fire, end the turn. Hover any coloured word or button to see what it means; Help has the rest of the rules.",
            },
        };

        /// <summary>Start the coach (the first field battle, or Help's Tutorial button).</summary>
        void StartCoach()
        {
            coach = BuildCoach();
            coachIndex = 0;
            coachShown = -1;
            DrawCoach();
        }

        void EndCoach()
        {
            coach = null;
            coachShown = -1;
            PlayerPrefs.SetInt(CoachSeenKey, 1);
            PlayerPrefs.Save();
            if (coachRoot != null) Destroy(coachRoot.gameObject);
            coachRoot = null;
        }

        void NextCoach()
        {
            if (coach == null) return;
            coachIndex++;
            if (coachIndex >= coach.Count) EndCoach();
            else DrawCoach();
        }

        /// <summary>Each frame: move on when the step's task is done.</summary>
        void TickCoach()
        {
            if (coach == null || battle == null || coachIndex >= coach.Count) return;
            var step = coach[coachIndex];
            if (step.Done != null && step.Done()) NextCoach();
        }

        void DrawCoach()
        {
            if (coach == null || coachShown == coachIndex) return;
            coachShown = coachIndex;
            if (coachRoot != null) Destroy(coachRoot.gameObject);
            var step = coach[coachIndex];
            const float w = 560f, h = 150f;
            // bottom left of the table, over the hint line: clear of the fleet, the enemy strip and the ships
            var card = Glass(root, "Coach", 24f, ConsoleY - 50f - h + exY, w, h, WithA(CallSignCol, 0.8f), 0.92f);
            coachRoot = card.rectTransform;
            coachRoot.SetSiblingIndex(overlayRoot.GetSiblingIndex()); // under Help and the end of battle
            Ui.Stamp(card.transform, $"Tutorial  {coachIndex + 1} of {coach.Count}", 12, 20, 12, 300, 14, TextAlignmentOptions.Left, CallSignCol);
            Ui.Heading(card.transform, step.Title, 16, 20, 30, 400, 20, TextAlignmentOptions.Left, NameCol);
            Ui.Body(card.transform, step.Text, 16, 20, 56, w - 40, 56, TextAlignmentOptions.TopLeft, Skin.Text);
            bool last = coachIndex == coach.Count - 1;
            HoloBtn(card.transform, last ? "Done" : step.Done == null ? "Next" : "Skip step", w - 150, h - 40, 130, 28, NextCoach, 12, CallSignCol);
            if (!last) HoloBtn(card.transform, "End tutorial", w - 290, h - 40, 130, 28, EndCoach, 12);
        }
    }
}
