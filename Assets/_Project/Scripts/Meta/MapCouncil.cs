using System.Collections.Generic;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>For a fleet that votes: the officers aboard, under the fleet cards, and the Council's motions.</summary>
    public sealed partial class MapScreen
    {
        /// <summary>A sprite name if the library has it, otherwise the stand-in.</summary>
        static string ArtOr(string name, string fallback) => ArtLibrary.Instance.Sprite(name) != null ? name : fallback;

        string CrewIcon => ArtOr("res_" + content.Faction.CrewName.ToLowerInvariant(), content.Faction.Id == ContentLoader.Ascendancy ? "res_ordinals" : ArtOr("res_crew", "res_ordinals"));
        string CraftIcon => ArtOr("res_" + content.Faction.CraftName.ToLowerInvariant(), content.Faction.Id == ContentLoader.Ascendancy ? "res_darts" : ArtOr("res_gunships", "res_darts"));
        /// <summary>The currency's icon: res_biomass for the Chorus, res_scrap otherwise.</summary>
        string ScrapIcon => ArtOr("res_" + content.Faction.ScrapName.ToLowerInvariant(), "res_scrap");
        static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        const string OutOfAction = "Wounded: no effect until a shipyard sickbay or the Council's relief crews return them to duty.";

        /// <summary>The last vote held on this visit to the map, for the division board.</summary>
        DivisionBoard.Division division;

        /// <summary>A row of signal lamps, one a point of approval. A lamp that is lit carries the name "lit".</summary>
        List<Image> ApprovalLamps(Transform parent, float x, float y, float step)
        {
            var lamps = new List<Image>();
            for (int i = 0; i < content.Faction.MaxApproval; i++)
            {
                var lamp = Ui.Art(parent, i < run.Approval ? "lamp_amber" : "lamp_off", x + i * step, y);
                lamp.name = i < run.Approval ? "lit" : "out";
                lamp.raycastTarget = false;
                lamps.Add(lamp);
            }
            return lamps;
        }

        /// <summary>An officer's identification photograph; red and dimmed when they are out of action.</summary>
        static Image Photograph(Transform parent, OfficerState officer, bool wounded, float x, float y, bool large)
        {
            var photo = Ui.Art(parent, "officer_" + officer.Id + (large ? "_l" : ""), x, y, 1f, wounded ? new Color(0.86f, 0.34f, 0.30f) : Color.white);
            photo.raycastTarget = false;
            if (!wounded) return photo;
            var size = photo.rectTransform.sizeDelta;
            // a bar across the corner, as a file is marked
            var mark = ShapeGraphic.Create(photo.transform, "Out of action");
            Ui.Place(mark.rectTransform, 0, 0, size.x, size.y);
            float b = Mathf.Round(size.y * 0.16f);
            mark.Rect(0, size.y - b, size.x, b, new Color(0.10f, 0.02f, 0.02f, 0.85f));
            for (float s = 2; s < size.x - b; s += b) mark.Quad(new Vector2(s + b * 0.5f, size.y - b), new Vector2(s + b, size.y - b), new Vector2(s + b * 0.5f, size.y), new Vector2(s, size.y), Skin.Bad);
            return photo;
        }

        void OfficerTip(Graphic on, OfficerState state, OfficerDef def) =>
            Tip.On(on, def.Name + " - " + def.Role, () => def.Text + "\n\n" + (state.Wounded ? OutOfAction : "Each critical hit on the flagship wounds one officer; losing it wounds all."), "ebe0c6");

        /// <summary>Officers aboard, by their photographs, and the door to the Council. Hovering an officer says who they are and what they do.</summary>
        float OfficerPanel(float y)
        {
            if (!content.Faction.HasCouncil) return y;
            const float face = 60, step = 68, h = 112;
            var card = Ui.Panel(fleetRoot, "Officers", 0, y, FleetW, h);
            Ui.Stamp(card.transform, $"Officers {run.Officers.Count}/{content.Faction.MaxOfficers}", 12, 18, 12, 200, 14, TextAlignmentOptions.Left, Skin.Brass);
            for (int i = 0; i < content.Faction.MaxOfficers; i++)
            {
                float x = 18 + i * step;
                var berth = Ui.Fill(card.transform, "Berth", x - 2, 36, face + 4, face + 4, Skin.Hex("0a1020"));
                if (i >= run.Officers.Count)
                {
                    Ui.Label(berth.transform, "-", Skin.BodyBold, 16, Skin.Faint, 0, 0, face + 4, face + 4, TextAlignmentOptions.Center).raycastTarget = false;
                    Tip.On(berth, "An empty berth", "Officers come aboard when the Council commissions one, and from some events.", "ebe0c6");
                    continue;
                }
                var state = run.Officers[i];
                var def = content.Officer(state.Id);
                Photograph(berth.transform, state, state.Wounded, 2, 2, false);
                OfficerTip(berth, state, def);
                var relay = berth.gameObject.AddComponent<PointerRelay>();
                relay.Enter = () => SetInfo($"<color=#c9a24a>{def.Role.ToUpperInvariant()}</color>  {def.Name}: {def.Text}" +
                                            (state.Wounded ? "   <color=#d9573f>Wounded: no effect until a yard or the Council sees to it.</color>" : ""));
                relay.Exit = () => SetInfo(DefaultInfo());
            }
            y += h + 8;
            var council = Ui.Btn(fleetRoot, "Council", 0, y, FleetW, 44, ShowCouncil, 16);
            var label = council.GetComponentInChildren<TextMeshProUGUI>();
            label.rectTransform.offsetMax = new Vector2(-content.Faction.MaxApproval * 26f - 14f, 0f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.fontSize = 16; // the native size: the lamps beside it take most of the key
            ApprovalLamps(council.transform, FleetW - 14 - content.Faction.MaxApproval * 26f, 11, 26);
            council.interactable = run.Phase == RunPhase.Map;
            Tip.On(council.targetGraphic, $"The Council - approval {run.Approval}/{content.Faction.MaxApproval}", () => Gloss.Explain(Gloss.Find("approval")), Gloss.Approval);
            return y + 54;
        }

        /// <summary>What a motion is about, as a picture.</summary>
        string MotionIcon(MotionDef m) =>
            m.HealOfficers ? "icon_sickbay" : m.Officer ? "res_crew" : m.Craft > 0 ? CraftIcon : m.Crew > 0 ? CrewIcon : m.Scrap > 0 ? ScrapIcon : m.RivalsBack > 0 ? "icon_beacon" : "res_hull";

        /// <summary>The chamber: who is aboard, the division board, and every motion with what it costs and why it can't be put right now.</summary>
        void ShowCouncil()
        {
            const float w = 1240, rowH = 72, gap = 8, berthW = 281, berthH = 108;
            int max = content.Faction.MaxApproval;
            var d = OpenDialog(w, 800, 0.8f);
            Ui.PopHeader(d, "The Council", "Put a motion", closable: true);
            float lampsX = w - 40 - 180 - 32 - max * 28;
            var lamps = ApprovalLamps(d, lampsX, 43, 28);
            Ui.Label(d, "Approval", Skin.BodyBold, 16, Skin.Brass, lampsX - 130, 43, 118, 22, TextAlignmentOptions.Right).raycastTarget = false;
            var over = Ui.Fill(d, "Approval", lampsX - 90, 36, max * 28 + 90, 36, Color.clear);
            Tip.On(over, $"Approval {run.Approval}/{max}", () => Gloss.Explain(Gloss.Find("approval")), Gloss.Approval);
            Ui.PopClose(d, "Close", Refresh);
            Ui.Body(d, "A clean win earns 1 approval, an elite 2. A win that costs a ship earns none; a stand-off loses 1. Votes are held between jumps and take no time.",
                16, 40, 104, w - 80, 24, TextAlignmentOptions.TopLeft, Skin.Dim);

            float y = 138;
            var changes = new List<(CanvasGroup, CanvasGroup)>();
            for (int i = 0; i < content.Faction.MaxOfficers; i++) Berth(d, i, 40 + i * (berthW + 12), y, berthW, berthH, changes);
            y += berthH + 14;

            // the division board: dark until a vote is held on this visit
            var strip = Ui.Fill(d, "Board", 40, y, w - 80, 42, Skin.Hex("0c121d"));
            var board = DivisionBoard.Create(d, 54, y + 10);
            float sayX = 54 + DivisionBoard.Members * 28 + 16;
            var say = Ui.Body(d, notice != "" ? $"<color=#f0a040>{notice}</color>"
                    : division == null ? "The chamber is seated. No motion on the floor."
                    : $"<color=#b9d2ff>Carried, {division.Ayes} to {DivisionBoard.Members - division.Ayes}:</color> {division.Motion}.",
                16, sayX, y + 12, w - 40 - sayX - 12, 20, TextAlignmentOptions.TopLeft, division == null ? Skin.Dim : Skin.Text);
            Tip.On(strip, "The division board", "One lamp for each of the thirteen members: blue for, red against. A motion you can pay for is carried; the more approval you had, the wider the vote.", Gloss.Approval);
            if (division != null)
            {
                CanvasGroup floor = null;
                if (division.Fresh)
                {
                    var asked = Ui.Body(d, $"On the floor: {division.Motion}.", 16, sayX, y + 12, w - 40 - sayX - 12, 20, TextAlignmentOptions.TopLeft, Skin.Dim);
                    floor = asked.gameObject.AddComponent<CanvasGroup>();
                    floor.blocksRaycasts = false;
                }
                changes.Add((floor, say.gameObject.AddComponent<CanvasGroup>()));
                board.Show(division, lamps, changes);
            }
            y += 42 + 14;

            for (int i = 0; i < content.Motions.Count; i++)
            {
                var m = content.Motions[i];
                string blocked = RunRules.CanCallVote(run, content, m);
                int index = i;
                var row = Ui.Img(d, "Motion", Skin.Slot, 40, y, w - 80, rowH, Color.white, true);
                Tip.On(row, m.Name, () => m.Text + "\n\n" + Gloss.Legend(m.Text + " approval"), Gloss.Approval);
                Ui.Art(row.transform, ArtOr(MotionIcon(m), "icon_relic"), 16, 12, 1f, blocked == null ? Color.white : new Color(0.5f, 0.5f, 0.55f, 0.7f)).raycastTarget = false;
                Ui.Heading(row.transform, m.Name, 16, 80, 8, 600, 28, TextAlignmentOptions.Left, blocked == null ? Skin.Text : Skin.Dim);
                Ui.Stamp(row.transform, m.Text + (blocked != null ? $"   <color=#d9573f>({blocked})</color>" : ""), 12, 80, 43, 700, 16, TextAlignmentOptions.Left, Skin.Dim);
                // what it costs, in the same lamps the approval is counted in
                for (int c = 0; c < m.Cost; c++)
                    Ui.Art(row.transform, c < run.Approval ? "lamp_amber" : "lamp_off", w - 80 - 212 - (m.Cost - c) * 26, 25).raycastTarget = false;
                var vote = Ui.Btn(row.transform, "Call the vote", w - 80 - 196, 12, 180, 48, () => Vote(index), 16, ButtonSound.Outcome);
                vote.interactable = blocked == null;
                if (i < 9) Ui.Hotkey(vote, UnityEngine.InputSystem.Key.Digit1 + i);
                Tip.On(vote.targetGraphic, m.Name, $"Costs {m.Cost} approval of your {run.Approval}.", Gloss.Approval);
                if (blocked == null)
                {
                    // pointing at the vote shows which of the lamps above it would put out
                    var relay = vote.gameObject.AddComponent<PointerRelay>();
                    relay.Enter = () => Weigh(lamps, m.Cost);
                    relay.Exit = () => Weigh(lamps, 0);
                }
                y += rowH + gap;
            }
            Ui.PopFooter(d, y - gap);
        }

        void Weigh(List<Image> lamps, int cost)
        {
            if (division != null && division.Fresh) return;
            for (int i = 0; i < lamps.Count; i++)
                lamps[i].sprite = ArtLibrary.Instance.Sprite(i >= run.Approval ? "lamp_off" : i >= run.Approval - cost ? "lamp_red" : "lamp_amber");
        }

        /// <summary>One officer's berth in the chamber: the photograph, the name and the post. What a vote changed is drawn both ways, for the board to turn over.</summary>
        void Berth(RectTransform d, int i, float x, float y, float w, float h, List<(CanvasGroup, CanvasGroup)> changes)
        {
            var well = Ui.Well(d, "Berth", x, y, w, h);
            if (i >= run.Officers.Count)
            {
                Empty(well.rectTransform, w, h);
                Tip.On(well, "An empty berth", "Officers come aboard when the Council commissions one, and from some events.", "ebe0c6");
                return;
            }
            var state = run.Officers[i];
            var def = content.Officer(state.Id);
            OfficerTip(well, state, def);
            bool turned = division != null && (i >= division.OfficersWere || (division.Wounded.Contains(state.Id) && !state.Wounded));
            CanvasGroup before = null;
            if (turned && division.Fresh)
            {
                var was = Ui.Box(well.transform, "Before", 0, 0, w, h);
                if (i >= division.OfficersWere) Empty(was, w, h);
                else Aboard(was, state, def, true);
                before = was.gameObject.AddComponent<CanvasGroup>();
                before.blocksRaycasts = false;
            }
            var now = Ui.Box(well.transform, "Now", 0, 0, w, h);
            Aboard(now, state, def, state.Wounded);
            var after = now.gameObject.AddComponent<CanvasGroup>();
            after.blocksRaycasts = false;
            if (before != null) changes.Add((before, after));
        }

        static void Empty(RectTransform t, float w, float h) =>
            Ui.Label(t, "Berth open", Skin.Body, 16, Skin.Dim, 0, 0, w, h, TextAlignmentOptions.Center).raycastTarget = false;

        static void Aboard(RectTransform t, OfficerState state, OfficerDef def, bool wounded)
        {
            Photograph(t, state, wounded, 10, 8, true);
            const float x = 114;
            float w = t.sizeDelta.x - x - 8;
            Ui.Label(t, def.Name, Skin.BodyBold, 16, wounded ? Skin.Dim : Skin.Text, x, 14, w, 20).raycastTarget = false;
            Ui.Label(t, def.Role, Skin.Body, 16, Skin.Brass, x, 38, w, 20).raycastTarget = false;
            Ui.Label(t, wounded ? "Wounded" : "On duty", Skin.Body, 16, wounded ? Skin.Bad : Skin.Good, x, 74, w, 20).raycastTarget = false;
        }

        /// <summary>Call a vote, then show the chamber again: the board counts it, and what it changed turns over.</summary>
        public void Vote(int index)
        {
            var held = new DivisionBoard.Division { ApprovalWas = run.Approval, Ayes = DivisionBoard.Ayes(run.Approval), OfficersWere = run.Officers.Count };
            foreach (var o in run.Officers) if (o.Wounded) held.Wounded.Add(o.Id);
            string error = RunRules.CallVote(run, content, index);
            if (error == null)
            {
                held.Motion = content.Motions[index].Name;
                division = held;
            }
            Commit(error);
            if (run.Phase == RunPhase.Map) ShowCouncil();
        }
    }
}
