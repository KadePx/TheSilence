using System.Collections.Generic;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>
    /// The Council's division board: thirteen lamps, one a member. A vote is already counted and paid for before it is shown
    /// here, so nothing waits for it: any press puts every lamp in its final state, and the next motion can be put at once.
    /// </summary>
    public sealed class DivisionBoard : MonoBehaviour
    {
        public const int Members = 13;
        const float PerLamp = 0.045f, Settle = 0.10f;

        /// <summary>Who votes aye, given the approval the chair had when the motion was put: the more, the wider.</summary>
        public static int Ayes(int approval) => Mathf.Clamp(Members / 2 + 1 + approval, Members / 2 + 1, Members);

        /// <summary>One vote as it was held, for the screen only.</summary>
        public sealed class Division
        {
            public string Motion = "";
            public int Ayes, ApprovalWas, OfficersWere;
            public readonly HashSet<string> Wounded = new HashSet<string>();
            public bool Fresh = true;
        }

        readonly List<Image> seats = new List<Image>();
        List<Image> approval;
        List<(CanvasGroup before, CanvasGroup after)> changes;
        Division vote;
        float start;
        int lit;
        bool carried;

        /// <summary>The row of seats at (x, y) of a dialog, dark until a vote is held.</summary>
        public static DivisionBoard Create(RectTransform d, float x, float y)
        {
            var box = Ui.Box(d, "Division", x, y, Members * 28, 22);
            var board = box.gameObject.AddComponent<DivisionBoard>();
            for (int i = 0; i < Members; i++)
            {
                var seat = Ui.Art(box, "lamp_off", i * 28, 0);
                seat.raycastTarget = false;
                board.seats.Add(seat);
            }
            board.enabled = false;
            return board;
        }

        /// <summary>Hold the vote on the board. <paramref name="changes"/> are the things it alters on this screen, as they were and as they are.</summary>
        public void Show(Division vote, List<Image> approval, List<(CanvasGroup, CanvasGroup)> changes)
        {
            this.vote = vote;
            this.approval = approval;
            this.changes = changes;
            start = Time.unscaledTime;
            if (!vote.Fresh || SettingsPanel.ReduceMotion)
            {
                bool first = vote.Fresh;
                Finish(first);
                return;
            }
            vote.Fresh = false;
            foreach (var (before, after) in changes)
            {
                if (before != null) before.alpha = 1f;
                after.alpha = 0f;
            }
            Spend(0);
            enabled = true;
        }

        static void Set(Image lamp, string art) => lamp.sprite = ArtLibrary.Instance.Sprite(art) ?? lamp.sprite;

        void Seat(int i) => Set(seats[i], i < vote.Ayes ? "lamp_blue" : "lamp_red");

        /// <summary>The approval lamps with this many of the ones the vote cost already out.</summary>
        void Spend(int gone)
        {
            int left = 0;
            foreach (var lamp in approval) if (lamp.name == "lit") left++;
            for (int i = 0; i < approval.Count; i++)
                Set(approval[i], i < Mathf.Max(left, vote.ApprovalWas - gone) ? "lamp_amber" : "lamp_off");
        }

        void Update()
        {
            float t = Time.unscaledTime - start;
            if (t > 0f && Typewriter.AnyPress())
            {
                Finish(!carried);
                return;
            }
            int now = Mathf.Min(Members, Mathf.FloorToInt(t / PerLamp));
            for (; lit < now; lit++)
            {
                Seat(lit);
                if (lit % 2 == 0) Sfx.Play("sfx_vote_tick", lit < vote.Ayes ? 1f : 0.6f, -0.4f + lit * 0.06f, 0.02f);
            }
            float over = t - Members * PerLamp - Settle;
            if (over < 0f) return;
            if (!carried)
            {
                carried = true;
                Sfx.Play("sfx_vote_carried", vary: 0.01f);
            }
            float k = Mathf.Clamp01(over / 0.18f);
            Spend(Mathf.FloorToInt(over / 0.09f));
            foreach (var (before, after) in changes)
            {
                if (before != null) before.alpha = 1f - k;
                after.alpha = k;
            }
            if (over > 0.65f) Finish(false);
        }

        void Finish(bool sound)
        {
            vote.Fresh = false;
            enabled = false;
            if (sound) Sfx.Play("sfx_vote_carried", vary: 0.01f);
            for (int i = 0; i < Members; i++) Seat(i);
            Spend(99);
            foreach (var (before, after) in changes)
            {
                if (before != null) before.alpha = 0f;
                after.alpha = 1f;
            }
        }
    }
}
