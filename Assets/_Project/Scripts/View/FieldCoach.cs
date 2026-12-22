using System.Collections.Generic;
using System.Linq;
using Silence.Core.Open;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace Silence.View
{
    /// <summary>One optional opening cue, in the existing hint strip. No action is gated.</summary>
    public sealed partial class OpenScreen
    {
        public const string CoachSeenKey = "silence_field_coach_seen";

        // Only successful player commands record progress. Playback, e.g. a push or Guard shot, never does.
        sealed class CoachProgress
        {
            public bool Moved, Faced, Fired, Launched, EndedTurn, UsedAbility;
            public int Inspected = -1;
            public Vector2? OpeningPointer = Mouse.current?.position.ReadValue();
            public bool Acted => Moved || Faced || Fired || Launched || UsedAbility;
        }

        CoachProgress coach;
        string coachHint;
        OpenShip suggestedShip;
        OpenCard suggestedGun;
        Image cue;
        Button skipCoach;

        void StartCoach()
        {
            if (mode == Mode.Over) return;
            coach = new CoachProgress();
            if (mode == Mode.Idle)
            {
                movePreview = null;
                hoverShip = -1;
                PlaceShips();
            }
            flashUntil = 0;
            Refresh();
        }

        // Entering the field under a parked cursor can generate a synthetic move event.
        // Wait for actual motion before letting a course preview replace the opening decision.
        bool ParkedPointer(Vector2 position)
        {
            if (coach?.OpeningPointer == null) return false;
            if ((position - coach.OpeningPointer.Value).sqrMagnitude <= 16f) return true;
            coach.OpeningPointer = null;
            return false;
        }

        void EndCoach()
        {
            coach = null;
            suggestedGun = null;
            suggestedShip = null;
            PlayerPrefs.SetInt(CoachSeenKey, 1);
            PlayerPrefs.Save();
            ShowHint();
        }

        void PrepareCoach()
        {
            coachHint = null;
            suggestedShip = null;
            suggestedGun = null;
            cue = null;
            if (coach == null || mode != Mode.Idle || faceMode || helm < 0) return;
            var ship = battle.Get(helm);
            if (!ship.Alive || ImminentCrash() != null) return;
            var gun = doneShips.Contains(helm) || ship.Guarding ? null : battle.ReadyGun(ship);
            if (gun != null)
            {
                if (coach.Inspected == helm) return;
                suggestedGun = gun;
                coachHint = ship.Feral ? $"{ship.Name} is Feral. {gun.Name} fires at the nearest target."
                    : gun.Weapon.Missile ? $"{gun.Name} has a target. Preview its flight."
                    : $"{gun.Name} has a target. Preview the hit.";
                return;
            }
            // Check the actual cycling destination before advertising Tab.
            var other = FirstShooter();
            if (other != null)
            {
                suggestedShip = other;
                string key = NextInCycle() == other ? " (Tab)" : "";
                string move = HasLeft(ship) && ship.MoveLeft > 0 ? $" or move {ship.Name}" : "";
                coachHint = $"{other.Name} can fire now. Select {other.Name}{key}{move}.";
            }
            else if (!coach.Acted && HasLeft(ship) && ship.MoveLeft > 0)
                coachHint = "Preview a move inside the ring. Check which guns will bear.";
            else
            {
                int ap = OptionalActions();
                bool guard = HasLeft(ship) && ship.Abilities.Any(a => a.Kind == OpenKind.Guard && battle.WhyNot(ship, a) == null);
                coachHint = ap > 0 ? $"No shots. {ap} fleet AP left. " +
                    (guard ? $"Guard with {ship.Name} or end the turn." : "Review your fleet or end the turn.")
                    : "No shots. End the turn when ready.";
            }
        }

        void MarkOpportunity(Transform parent, float w, float h)
        {
            cue = Ui.Img(parent, "Opening cue", Skin.Select, -3, -3, w + 6, h + 6, Skin.BrassLight, true);
            cue.raycastTarget = false;
        }

        // Show the change in actual coverage, including overlap with stationary Cantors.
        string SongChange(OpenShip mover, Vec to)
        {
            if (!battle.HasSynapse(mover.Side)) return "";
            var changes = new List<string>();
            foreach (var ship in battle.Live(mover.Side))
            {
                if (ship.IsCraft || ship.SynapseReach > 0 || ship != mover && mover.SynapseReach == 0) continue;
                bool covered = battle.InSynapseAfterMove(ship, mover, to);
                if (covered != battle.InSynapse(ship)) changes.Add(ship.Name + (covered ? " gains song" : " loses song"));
            }
            return string.Join("  /  ", changes);
        }
    }
}
