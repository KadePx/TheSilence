using System.Collections.Generic;
using System.Linq;
using Silence.Core.Battle;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>The dialogs the map opens: pre-battle briefing, reward, event, shipyard and the run-over screen.</summary>
    public sealed partial class MapScreen
    {
        // ---------------------------------------------------------------- pre-battle

        void ShowBattlePrompt()
        {
            var enc = RunRules.PendingEncounterDef(run, content);
            bool boss = enc.Tier == 3;
            var roster = RunRules.Roster(run, content, enc);
            int rows = roster.Select(u => u.Unit).Distinct().Count();
            float w = boss ? 1180 : 980;
            float h = 116 + (boss ? Mathf.Max((run.VennEnraged ? 150 : 110) + 36 + 52 + 22 + rows * 48 + (EdictVerdictLine() != "" ? 48 : 0), 340) : 52 + 22 + rows * 48 + (enc.Tier == 5 ? 44 : 0) + (run.PendingHazard != "" && enc.Tier <= 2 ? 48 : 0)) + 130;
            var d = OpenDialog(w, h, doc: boss);
            string tier = boss ? "Sector boss" : enc.Tier == 5 ? "Nemesis" : enc.Tier == 2 ? "Elite battle" : enc.Tier == 4 ? "Ambush" : "Battle";
            Ui.PopHeader(d, tier, enc.Name, enc.Tier >= 2 ? Skin.Bad : Skin.Brass, named: boss);

            float textX = 40, textW = w - 80, y = 116, bossFoot = 0;
            if (boss)
            {
                // the well is the portrait (118 x 116 at 2x) and an 8 px margin, so the picture fills it
                var well = Ui.Well(d, "Comms", 40, 116, 252, 248);
                var fac = content.Faction.SectorInfo(run.Sector);
                // a boss of its own speaks for itself, not as the sector's gate-holder
                if (enc.Boss != "") fac = new SectorDef { BossName = enc.BossName, BossShip = enc.BossShip, BossPortrait = enc.BossPortrait, BossHail = enc.BossHail, BossHailEnraged = "" };
                var portrait = Ui.Art(well.transform, fac.BossPortrait, 8, 8, 2f);
                if (!portrait.enabled) Ui.Body(well.transform, "NO SIGNAL", 20, 0, 108, 252, 30, TextAlignmentOptions.Center, Skin.Faint);
                textX = 320;
                textW = w - 360;
                // who is speaking, on one line over what they say: the column under the portrait is too narrow for a full name
                Ui.Stamp(d, fac.BossName, 14, textX, y, textW, 24, TextAlignmentOptions.Left, Skin.Hex("ffc46a")).textWrappingMode = TextWrappingModes.NoWrap;
                Ui.Stamp(d, fac.BossShip, 11, textX, y + 6, textW, 16, TextAlignmentOptions.Right, Skin.Dim);
                y += 36;
                bossFoot = 116 + 248 + 12;
                string hail = fac.BossHail;
                if (run.VennEnraged && fac.BossHailEnraged != "") hail += "\n\n" + fac.BossHailEnraged;
                // The same comms well the commanders speak from.
                float speechH = run.VennEnraged ? 142 : 102;
                var speech = Ui.Well(d, "Speech", textX, y, textW, speechH);
                Ui.Label(speech.transform, hail, Skin.BodyBold, 16, Skin.Hex("ffe0b0"), 20, 16, textW - 40, speechH - 24, TextAlignmentOptions.TopLeft);
                y += speechH + 12;
            }

            var intro = Ui.Body(d, FieldBattle.Intro(run, content, enc), 20, textX, y, textW, 70, TextAlignmentOptions.TopLeft, Skin.Text);
            y += Ui.TextHeight(intro) + 18;

            var units = roster;
            if (run.PendingHazard != "" && enc.Tier <= 2)
            {
                Ui.Body(d, $"<color=#b48cf0>{Hazards.Name(run.PendingHazard)}:</color> {Hazards.Text(run.PendingHazard)} Salvage x{content.Config.HazardScrapPercent / 100f:0.0}.", 16, textX, y, textW, 40);
                y += 48;
            }
            if (enc.Tier == 5)
            {
                var reply = content.HailReplies.Find(x => x.Id == run.PendingHail);
                if (reply != null)
                {
                    Ui.Body(d, $"<color=#c9a24a>{reply.Tag}:</color> {RunRules.HailEffect(content, reply)}.", 16, textX, y, textW, 40);
                    y += 44;
                }
            }
            if (boss && EdictVerdictLine() != "")
            {
                Ui.Body(d, EdictVerdictLine(), 16, textX, y, textW, 40);
                y += 48;
            }
            // a boss that is the whole fight (the Last Door, the Silence) has no guard to reinforce and no fleet to list
            bool alone = enc.Boss != "" && enc.Units.Count == 0;
            if (boss && alone && enc.Boss == "silence")
            {
                Ui.Body(d, RunRules.ConcordAhead(run)
                    ? $"<color=#d9573f>The {content.Faction.RivalName} fleet reached it first. It is fully awake.</color>"
                    : "<color=#8cc47a>You are the first to reach it. It is still waking: its Eyes will not open.</color>", 18, textX, y, textW, 26);
                y += 36;
            }
            else if (boss && !alone)
            {
                string rivalName = content.Faction.RivalName;
                string race = RunRules.ConcordAhead(run)
                    ? $"<color=#d9573f>The {rivalName} fleet {(run.ConcordProgress > run.PlayerProgress ? "reached the gate before you" : "is at the gate with you")}. Its guard is reinforced.</color>"
                    : run.VennEnraged ? "<color=#d9573f>The gate has called in another ship.</color>"
                    : $"<color=#8cc47a>You are ahead of the {rivalName} fleet. The gate has only its standing guard.</color>";
                Ui.Body(d, race, 18, textX, y, textW, 26);
                y += 36;
            }

            if (!alone)
            {
                Ui.Stamp(d, "Enemy fleet", 12, textX, y, 300, 16, TextAlignmentOptions.Left, Skin.Brass);
                y += 22;
            }
            float end = FleetRows(d, units, textX, y, textW);
            if (boss) end = Mathf.Max(end, bossFoot);
            if (CanSimulate && run.Field) Ui.PopFooter(d, end, ("Simulate", Simulate), ("Engage", Engage));
            else Ui.PopFooter(d, end, ("Engage", Engage));
        }

        static string StepName(IntentStep s)
        {
            switch (s.Kind)
            {
                case IntentKind.Broadside: return $"{s.Label ?? "Broadside"} {s.Amount}";
                case IntentKind.Maneuver: return "Maneuver";
                case IntentKind.LaunchTorpedo: return "Torpedo";
                case IntentKind.LaunchCraft: return $"Launch {s.Amount}";
                case IntentKind.PatchUp: return $"Repair {s.Amount}";
                case IntentKind.JointFire: return "Joint Fire";
                default: return s.Kind.ToString();
            }
        }

        // ---------------------------------------------------------------- reward

        void ShowReward()
        {
            var offer = run.Reward;
            if (offer.RelicChoices.Count > 0)
            {
                ShowRelicChoice();
                return;
            }
            bool hasRelic = !string.IsNullOrEmpty(offer.Relic), hasPatch = !string.IsNullOrEmpty(offer.Patch);
            // the free patch: one line under the note
            float patchH = hasPatch ? 30 : 0;
            float top = (hasRelic ? 56 : 0) + patchH;
            var d = OpenDialog(1040, 690 + top);
            Ui.PopHeader(d, run.Field && offer.Spoil != "" ? $"Spoils: {RunRules.SpoilName(offer.Spoil)}" : "", "Salvage");
            string note = simReport != "" ? $"<color=#f0a040>{simReport}</color> {offer.Note}" : offer.Note;
            Ui.Body(d, note, 16, 40, 104, 960, 40, TextAlignmentOptions.TopLeft, Skin.Dim);
            if (hasPatch) Ui.Body(d, offer.Patch, 16, 40, 146, 960, 22, TextAlignmentOptions.TopLeft, Skin.Text);
            Ui.Art(d, ScrapIcon, 640, 40, 1f);
            Ui.Number(d, $"+{offer.Scrap} {Scrap}", 24, 700, 52, 200, 24, TextAlignmentOptions.Left, Skin.Brass);
            if (offer.Ordinals > 0)
            {
                Ui.Art(d, CrewIcon, 850, 40, 1f);
                Ui.Number(d, $"+{offer.Ordinals}", 24, 910, 52, 120, 24, TextAlignmentOptions.Left, Skin.Cyan);
            }
            if (!string.IsNullOrEmpty(offer.Relic))
            {
                var relic = content.Relic(offer.Relic);
                Tip.Relic(Ui.Art(d, ArtOr(relic.Icon, "icon_relic"), 40, 150 + patchH, 1f), relic);
                Ui.Rules(d, $"<color=#ffc46a>{(relic.Trophy ? "Trophy" : "Relic")}: {relic.Name}.</color> {relic.Text}", 16, 100, 156 + patchH, 900, 40);
            }
            Ui.Label(d, run.Field ? "TAKE ONE, PATCH THE FLEET UP, OR STRIP THE WRECKS" : "TAKE ONE CARD FOR THE DECK, OR PATCH THE FLEET UP", Skin.Stencil, 12, Skin.Dim, 40, 162 + top, 800, 14, TextAlignmentOptions.Left);

            if (run.Field)
            {
                // a refit, an upgrade or an order: one plate each, said in words
                int picks = offer.Picks.Count;
                float pw = picks >= 4 ? 232 : 300, gap = 16, px = Mathf.Round((1040 - (picks * pw + (picks - 1) * gap)) / 2f);
                for (int i = 0; i < picks; i++)
                {
                    int index = i;
                    var p = offer.Picks[i];
                    var (title, where, text) = RunRules.Describe(run, content, p);
                    var b = Ui.Btn(d, "", px + i * (pw + gap), 190 + top, pw, 426, () => PickReward(index));
                    Ui.CardAction(b.transform, pw, 380, "Take this");
                    Color tone = p.Kind == "module" ? Skin.Brass : p.Kind == "upgrade" ? Skin.Good : p.Kind == "ship" ? Skin.BrassLight : Skin.Cyan;
                    Ui.Stamp(b.transform, p.Kind == "module" ? "Refit" : p.Kind == "upgrade" ? "Upgrade" : p.Kind == "ship" ? "Prize ship" : "New", 12, 18, 18, pw - 36, 14, TextAlignmentOptions.Left, tone).raycastTarget = false;
                    var icon = PickIcon(p);
                    // a ship's picture is taller than an icon: the words move down to make room
                    float drop = icon != null && p.Kind == "ship" ? Mathf.Max(0, icon.rect.height - 68) : 0;
                    if (icon != null) Ui.Img(b.transform, "Icon", icon, p.Kind == "ship" ? Mathf.Round((pw - icon.rect.width) / 2f) : 18, 40, icon.rect.width, icon.rect.height).raycastTarget = false;
                    var impact = RewardImpact.Of(run, content, p);
                    // the ship that gains it, beside the icon
                    if (p.Kind != "ship" && impact.Ship >= 0) ShipWindow(b.transform, run.Ships[impact.Ship], pw - 114, 36, 96, 72);
                    if (p.Kind == "module" && impact.ShipName != "") where = $"{impact.ShipName}: {where}";
                    // a long name wraps: the box grows to fit it and everything under it moves down
                    var head = Ui.Heading(b.transform, title, 16, 18, 112 + drop, pw - 36, 40, TextAlignmentOptions.TopLeft);
                    head.raycastTarget = false;
                    float headH = Mathf.Max(40, Mathf.Ceil(head.GetPreferredValues(head.text, pw - 36, 0).y));
                    head.rectTransform.sizeDelta = new Vector2(head.rectTransform.sizeDelta.x, headH);
                    drop += headH - 40;
                    Ui.Label(b.transform, where.ToUpperInvariant(), Skin.Stencil, 12, Skin.Dim, 18, 158 + drop, pw - 36, 30, TextAlignmentOptions.TopLeft).raycastTarget = false;
                    float ty = 196 + drop, bottom = 372;
                    ty = ImpactRows(b.transform, impact, 18, ty, pw - 36, bottom);
                    // an upgrade's numbers say what changes; the words say what it does after
                    var line = impact.Lines.FirstOrDefault();
                    string body = p.Kind == "upgrade" && line != null && line.Changes.Count > 0 ? $"For the rest of the run: {line.Text}" : text;
                    if (bottom - ty >= 40)
                    {
                        var bt = Ui.Body(b.transform, body, 16, 18, ty, pw - 36, bottom - ty, TextAlignmentOptions.TopLeft, Skin.Text);
                        bt.raycastTarget = false;
                        bt.overflowMode = TextOverflowModes.Ellipsis;
                    }
                    if (bottom - ty < 40 || ty > 196 + drop) Tip.On(b.targetGraphic, title, () => text + "\n\n" + Gloss.Legend(text));
                }
            }
            int n = offer.Cards.Count;
            float step = CardView.W + 28, x0 = (1040 - (step * (n - 1) + CardView.W)) / 2f + CardView.W / 2f;
            for (int i = 0; i < n; i++)
            {
                int index = i;
                var card = MakeCard(d, offer.Cards[i], x0 + i * step, 190 + top + CardView.H);
                card.Clicked = _ => PickReward(index);
                card.Hovered = v => v.SetSelected(true);
                card.Unhovered = v => v.SetSelected(false);
            }
            bool hurt = run.Ships.Any(s => s.Alive && s.Hull < s.MaxHull);
            var foot = Ui.PopFooterPlain(d, (run.Field ? 616 : 570) + top, (run.Field ? $"Strip for {RunRules.SkipScrap(run, content)} {Scrap}" : "Take nothing", () => PickReward(-1)), ($"Patch up: +{RunRules.FieldRepairAmount(run, content)} hull", FieldRepair));
            foot[1].interactable = hurt;
        }

        // ---------------------------------------------------------------- events

        void ShowEvent()
        {
            var ev = content.Event(run.EventId);
            var d = OpenDialog(1500, 600, doc: true);
            EventArt(d, ev);
            // the picture on the left; the words and then the choices in a column beside it
            const float cx = 760, cw = 700;
            Ui.PopHeader(d, "", ev.Title, null, cx, named: true);
            var body = Ui.Body(d, ev.Body, 21, cx, 112, cw, 300, TextAlignmentOptions.TopLeft);
            float y = 112 + Ui.TextHeight(body) + 24;
            if (!string.IsNullOrEmpty(notice))
            {
                var n = Ui.Body(d, $"<color=#f0a040>{notice}</color>", 18, cx, y, cw, 26);
                y += Ui.TextHeight(n) + 12;
            }
            for (int i = 0; i < ev.Choices.Count; i++)
            {
                var choice = ev.Choices[i];
                string blocked = RunRules.CanChoose(run, choice);
                int index = i;
                var b = Ui.Btn(d, "", cx, y, cw, 80, () => Choose(index));
                b.interactable = blocked == null;
                // the number on the choice is also its key
                if (i < 9) Ui.Hotkey(b, UnityEngine.InputSystem.Key.Digit1 + i);
                Ui.Number(b.transform, (i + 1).ToString(), 24, 14, 18, 36, 24, TextAlignmentOptions.Center, blocked == null ? Skin.Brass : Skin.Faint);
                // a closed choice is dimmer, but it still has to be read: why it is closed is written on it
                var label = Ui.Label(b.transform, choice.Label, Skin.BodyBold, 16, blocked == null ? Skin.Text : Skin.Dim, 62, 16, cw - 84, 20);
                float lh = Ui.TextHeight(label);
                string tag = Summary(choice) + (blocked != null ? $"   <color=#d9573f>({blocked})</color>" : "");
                var tagLabel = Ui.Stamp(b.transform, tag, 12, 64, 16 + lh + 8, cw - 86, 14, TextAlignmentOptions.TopLeft, blocked == null ? Skin.Brass : Skin.Dim);
                float bh = 16 + lh + 8 + Ui.TextHeight(tagLabel) + 16;
                b.GetComponent<RectTransform>().sizeDelta = new Vector2(cw, bh);
                string effects = Summary(choice);
                Tip.On(b.targetGraphic, "What this does", () => effects == "No effect" ? "Nothing changes." : Gloss.Legend(effects));
                y += bh + 10;
            }
            Ui.PopFooter(d, Mathf.Max(34 + 396, y - 10));
        }

        /// <summary>What a choice does, in numbers, built from its outcomes so the text can never drift from the rules.</summary>
        string Summary(EventChoice choice)
        {
            var parts = new List<string>();
            foreach (var o in choice.Outcomes)
            {
                string sign = o.Amount >= 0 ? "+" + o.Amount : o.Amount.ToString();
                switch (o.Kind)
                {
                    case OutcomeKind.Scrap: parts.Add(o.Amount < 0 ? $"Pay {-o.Amount} {Scrap}" : $"{sign} {Scrap}"); break;
                    case OutcomeKind.Ordinals: parts.Add(o.Amount < 0 ? $"Lose {-o.Amount} {content.Faction.CrewName}" : $"{sign} {content.Faction.CrewName}"); break;
                    case OutcomeKind.Approval: parts.Add($"{sign} approval"); break;
                    case OutcomeKind.GainOfficer: parts.Add("An officer comes aboard"); break;
                    case OutcomeKind.HealOfficers: parts.Add("Wounded officers return to duty"); break;
                    case OutcomeKind.GainRelic: parts.Add("Gain a relic"); break;
                    case OutcomeKind.GainShip:
                    {
                        var hull = RunRules.EventHull(run, content, o.Id);
                        parts.Add(hull != null ? $"{hull.Class} joins the fleet" : "A ship joins the fleet");
                        break;
                    }
                    case OutcomeKind.HullFlagship: parts.Add($"Flagship {sign} hull"); break;
                    case OutcomeKind.HullAll: parts.Add($"Every ship {sign} hull"); break;
                    case OutcomeKind.MaxHullFlagship: parts.Add($"Flagship {sign} max hull"); break;
                    case OutcomeKind.Darts: parts.Add($"{sign} {content.Faction.CraftName}"); break;
                    case OutcomeKind.AddCard: parts.Add($"Gain {PaperCards.Get(o.Id).Name}"); break;
                    case OutcomeKind.AddJunk: parts.Add($"Adds {PaperCards.Get(o.Id).Name}"); break;
                    case OutcomeKind.RemoveJunk: parts.Add(o.Amount > 1 ? $"Removes up to {o.Amount} junk cards" : "Removes a junk card"); break;
                    case OutcomeKind.RivalsAdvance:
                        parts.Add(o.Amount > 0 ? $"Costs time: rivals gain {o.Amount / 10f:0.0} node" : $"Rivals fall back {-o.Amount / 10f:0.0} node");
                        break;
                    case OutcomeKind.EnrageBoss: parts.Add("The gate guard is reinforced"); break;
                    case OutcomeKind.StartBattle:
                        parts.Add($"Battle: {content.Encounter(o.Id).Name}" + (o.Amount > 100 ? $", salvage x{o.Amount / 100f:0.0}" : ""));
                        break;
                }
            }
            return parts.Count == 0 ? "No effect" : string.Join("   /   ", parts);
        }

        void EventArt(RectTransform d, EventDef ev)
        {
            var well = Ui.Well(d, "ArtWell", 34, 34, 700, 396);
            var art = ArtLibrary.Instance.Sprite(ev.Art);
            if (art != null) Ui.Img(well.transform, "Art", art, 6, 6, art.rect.width * 2f, art.rect.height * 2f);
            else Ui.Art(well.transform, "icon_derelict", 302, 150, 2f);
        }

        void ShowEventResult()
        {
            var ev = content.Event(run.EventId);
            var d = OpenDialog(1500, 640, doc: true);
            EventArt(d, ev);
            Ui.PopHeader(d, "", ev.Title, null, 760, named: true);
            string text = run.EventResult;
            int split = text.LastIndexOf("\n\n", System.StringComparison.Ordinal);
            if (split > 0) text = text.Substring(0, split) + "\n\n<color=#c9a24a>" + text.Substring(split + 2) + "</color>";
            var said = Ui.Body(d, text, 21, 760, 112, 700, 300, TextAlignmentOptions.TopLeft);
            Ui.PopFooter(d, Mathf.Max(34 + 396, 112 + Ui.TextHeight(said)), ("Continue", CloseEvent));
        }

        /// <summary>The picture for a pick: the ability's own, or for a refit the first ability the module brings.</summary>
        /// <summary>A ship of the fleet seen through a small window, as on the shipyard's list.</summary>
        void ShipWindow(Transform parent, ShipState ship, float x, float y, float w, float h)
        {
            var sprite = ArtLibrary.Instance.Sprite("iso_" + FieldBattle.HullArt(Fleet.HullOf(content, ship)) + "_east");
            if (sprite == null) return;
            var window = Ui.Box(parent, "Ship", x, y, w, h);
            window.gameObject.AddComponent<RectMask2D>();
            Ui.Img(window, "Ship", sprite, Mathf.Round((w - sprite.rect.width) / 2f), Mathf.Round((h - sprite.rect.height) / 2f), sprite.rect.width, sprite.rect.height).raycastTarget = false;
        }

        /// <summary>
        /// What an offer changes, one row a number: "dmg 9 to 11", the new number in its colour. A refit that swaps one
        /// ability for another names both first. Stops at <paramref name="bottom"/>; returns where the next words go.
        /// </summary>
        static float ImpactRows(Transform parent, PickImpact impact, float x, float y, float w, float bottom)
        {
            const float row = 20;
            float start = y;
            foreach (var line in impact.Lines)
            {
                if (line.Changes.Count == 0 && line.From == line.To) continue;
                if (line.From != line.To && y + row <= bottom)
                {
                    string swap = line.From == "" ? $"Adds {line.To}" : line.To == "" ? $"Loses {line.From}" : $"{line.From} to {line.To}";
                    var s = Ui.Label(parent, swap.ToUpperInvariant(), Skin.Stencil, 12, Skin.Brass, x, y + 2, w, 16);
                    s.textWrappingMode = TextWrappingModes.NoWrap;
                    s.overflowMode = TextOverflowModes.Ellipsis;
                    y += row;
                }
                foreach (var c in line.Changes)
                {
                    if (y + row > bottom) break;
                    Ui.Body(parent, Gloss.Change(c), 16, x, y, w, row).textWrappingMode = TextWrappingModes.NoWrap;
                    y += row;
                }
            }
            return y > start ? y + 8 : y;
        }

        Sprite PickIcon(RewardPick p)
        {
            if (p.Kind == "ship")
            {
                var hull = content.Hulls.Find(h => h.Id == p.Id);
                return hull == null ? null : ArtLibrary.Instance.Sprite("iso_" + FieldBattle.HullArt(hull) + "_east");
            }
            string id = p.Kind == "module" ? content.Module(p.Id).Cards.FirstOrDefault() : p.Id;
            if (id == null) return null;
            var v = FieldBattle.Version(PaperCards.Get(id));
            return ArtLibrary.Instance.Sprite(Skin.CardArt(v != null ? v.Art : id));
        }

        // ---------------------------------------------------------------- shipyard (the dialog itself is in MapShipyard.cs)

        /// <summary>Pick the card to strike: the deck at full size, click one to remove it.</summary>
        void ShowStrikePicker()
        {
            var cfg = content.Config;
            var d = OpenDialog(1880, 1040, 0.85f);
            Ui.PopHeader(d, "", "Strike a card", closable: true);
            Ui.Body(d, $"Click a card to remove it from the deck for good. {cfg.RemoveCardCost} {Scrap}; you have {run.Scrap}.", 16, 1000, 56, 620, 16, TextAlignmentOptions.TopLeft, Skin.Dim);
            Ui.PopClose(d, "Cancel", Refresh);
            var entries = Enumerable.Range(0, run.Deck.Count).Where(i => run.Deck[i].Ship >= 0)
                .OrderBy(i => run.Deck[i].Ship).ThenBy(i => PaperCards.Get(run.Deck[i].Card).Type).ThenBy(i => run.Deck[i].Card).ToList();
            const int perRow = 8;
            int rows = Mathf.Max(1, (entries.Count + perRow - 1) / perRow);
            float cw = CardView.W + 6, top = 104, room = 1040 - top - 26 - CardView.H;
            float rowStep = rows <= 1 ? 0 : Mathf.Min(CardView.H + 10, Mathf.Floor(room / (rows - 1)));
            float x0 = Mathf.Round((1880 - perRow * cw) / 2f);
            for (int n = 0; n < entries.Count; n++)
            {
                int index = entries[n];
                var view = MakeCard(d, run.Deck[index], x0 + (n % perRow) * cw + CardView.W / 2f, top + (n / perRow) * rowStep + CardView.H);
                view.Hovered = v => { v.transform.SetAsLastSibling(); v.SetSelected(true); };
                view.Unhovered = v => v.SetSelected(false);
                view.Clicked = _ => Shop(() => RunRules.RemoveCard(run, content, index));
            }
            Ui.PopFooter(d, top + (rows - 1) * rowStep + CardView.H + 8);
        }

        // ---------------------------------------------------------------- run over

        /// <summary>Hulls this run unlocked, shown on the run-over screen.</summary>
        List<HullDef> unlockedNow = new List<HullDef>();

        void ShowRunOver()
        {
            if (endScenePlaying) return;
            var opened = Game.RecordRun();
            if (opened.Count > 0) unlockedNow = opened;
            bool won = run.Result == RunResult.Victory;
            var lastGate = content.Encounters.Find(e => e.Id == run.LastGate);
            bool silenced = won && lastGate != null && lastGate.Boss == "silence";
            string title = silenced ? "The Silence Ends" : won ? "The Gate Is Yours" : run.Result == RunResult.Outpaced ? "Outpaced" : "The Fleet Is Lost";
            var color = won ? Skin.Brass : run.Result == RunResult.Outpaced ? Skin.Warn : Skin.Bad;
            var fx = content.Faction;
            string story;
            if (won)
            {
                var last = fx.SectorInfo(run.Sector);
                story = RunRules.ConcordAhead(run) ? (last.WinBehind != "" ? last.WinBehind : fx.WinBehind) : (last.WinAhead != "" ? last.WinAhead : fx.WinAhead);
                var gate = lastGate;
                if (gate != null && gate.Boss != "" && gate.WinAhead != "") story = RunRules.ConcordAhead(run) && gate.WinBehind != "" ? gate.WinBehind : gate.WinAhead;
                if (run.Nemesis.LastOutcome == NemesisOutcome.Killed && run.Nemesis.Id != "") story += $" {content.Nemesis(run.Nemesis.Id).Name} did not live to see it.";
                if (RunRules.ChorusAhead(run)) story += " " + fx.WinThirdAhead;
            }
            else if (run.Result == RunResult.Outpaced) story = fx.SectorInfo(run.Sector).Outpaced != "" ? fx.SectorInfo(run.Sector).Outpaced : fx.Outpaced;
            else story = RunRules.ConcordAhead(run) ? fx.LostAhead : fx.LostBehind;

            // the ending's scene comes first, on its own, with the story under it; the score sheet follows
            if (!endSceneSeen && EndingFor(run, silenced, out var ending))
            {
                ShowEndScene(ending, title, color, story);
                return;
            }

            var d = OpenDialog(1100, 760, 0.82f, doc: true);
            Ui.Label(d, title, Skin.Logo, 64, color, 0, 44, 1100, 80, TextAlignmentOptions.Center);
            Ui.Body(d, story, 22, 220, 156, 660, 130, TextAlignmentOptions.Top);

            var stats = new[]
            {
                ("Sector reached", run.Sector.ToString()), ("Battles won", run.BattlesWon.ToString()), ("Turns fought", run.TurnsFought.ToString()),
                (Cap(Scrap), run.Scrap.ToString()), (content.Faction.CrewName + " left", run.Ordinals.ToString()), ("Score", RunRules.Score(run).ToString()),
            };
            // filed like a report: one ruled line to an entry, the score last and largest
            for (int i = 0; i < stats.Length; i++)
            {
                bool score = i == stats.Length - 1;
                float y = 262 + i * 32 + (score ? 10 : 0);
                Ui.Body(d, stats[i].Item1, 16, 250, y + (score ? 8 : 0), 380, 20, TextAlignmentOptions.TopLeft, score ? Skin.BrassLight : Skin.Dim);
                Ui.Number(d, stats[i].Item2, score ? 32 : 16, 630, y, 220, score ? 36 : 20, TextAlignmentOptions.Right, score ? Skin.BrassLight : Skin.Text);
                Ui.Fill(d, "Rule", 250, y + (score ? 40 : 24), 600, 1, Skin.Alpha(Skin.Brass, score ? 0.6f : 0.2f));
                // a score that beats the faction's last best says so beside it
                if (score && run.NewBest)
                {
                    string fname = fx.Name.StartsWith("The ") ? "the " + fx.Name.Substring(4) : fx.Name;
                    Ui.Stamp(d, $"Best for {fname}", 12, 330, y + 14, 290, 14, TextAlignmentOptions.Left, Skin.BrassLight);
                }
            }
            Ui.Stamp(d, $"Seed {run.Seed}", 12, 880, 24, 180, 14, TextAlignmentOptions.Right, Skin.Faint);

            float ry = 496;
            if (run.Result == RunResult.Defeat && run.LastDefeat != null && run.LastDefeat.Encounter != "")
            {
                var lost = run.LastDefeat;
                Ui.Stamp(d, "Lost at", 12, 110, ry, 400, 14);
                Ui.Body(d, $"{lost.Encounter}, Sector {lost.Sector}, turn {lost.Turn}", 16, 110, ry + 20, 880, 20, TextAlignmentOptions.TopLeft, Skin.Bad);
                ry += 52;
            }
            string fate = CommanderFate();
            if (fate != "")
            {
                Ui.Stamp(d, "The commander sent after you", 12, 110, ry, 400, 14);
                Ui.Label(d, fate, Skin.Body, 16, run.Nemesis.Alive ? Skin.Bad : Skin.Good, 110, ry + 20, 880, 16, TextAlignmentOptions.TopLeft);
                ry += 52;
            }
            if (run.Relics.Count > 0)
            {
                Ui.Stamp(d, "Relics held", 12, 110, ry, 400, 14);
                for (int i = 0; i < run.Relics.Count && i < 16; i++)
                {
                    var relic = content.Relic(run.Relics[i]);
                    var icon = Ui.Art(d, ArtOr(relic.Icon, "icon_relic"), 108 + i * 54, ry + 18, 1f);
                    Tip.Relic(icon, relic);
                }
                ry += 74;
            }
            if (run.OpenedChorus)
            {
                Ui.Stamp(d, "Unlocked", 12, 110, ry, 400, 14, TextAlignmentOptions.Left, Skin.BrassLight);
                Ui.Body(d, "The Chorus answers: a new fleet to command, from the menu's New run.", 16, 110, ry + 20, 880, 20, TextAlignmentOptions.TopLeft, Skin.BrassLight);
                ry += 52;
            }
            if (unlockedNow.Count > 0)
            {
                Ui.Stamp(d, "Unlocked", 12, 110, ry, 400, 14, TextAlignmentOptions.Left, Skin.BrassLight);
                Ui.Body(d, string.Join("   /   ", unlockedNow.Select(h => $"{h.Name}, a new starter")), 16, 110, ry + 20, 880, 20, TextAlignmentOptions.TopLeft, Skin.BrassLight);
                ry += 52;
            }
            var told = run.Journal.Where(l => !l.StartsWith("Relic: ")).ToList();
            int keep = ry > 540 ? 2 : ry > 480 ? 3 : 4;
            var lines = told.Skip(System.Math.Max(0, told.Count - keep));
            var journal = Ui.Label(d, string.Join("\n", lines), Skin.Stencil, 12, Skin.Dim, 110, ry + 4, 880, 640 - ry - 8, TextAlignmentOptions.TopLeft);
            journal.lineSpacing = 30f;

            // a new run starts at the menu, where the faction and the starter are chosen
            Ui.PopFooter(d, ry + 4 + Ui.TextHeight(journal), ("Main menu", () => { Game.AbandonRun(); Game.ToMenu(); }), ("New run", () => { Game.AbandonRun(); Game.ToMenu(); }));
        }
    }

    public sealed partial class MapScreen
    {
        /// <summary>One line on the commander who hunted this run: dead, still out there, or never met.</summary>
        string CommanderFate()
        {
            var n = run.Nemesis;
            if (string.IsNullOrEmpty(n.Id)) return "";
            string name = content.Nemesis(n.Id).Name;
            string met = n.Meetings == 0 ? "never met" : n.Meetings == 1 ? "met once" : $"met {n.Meetings} times";
            if (!n.Alive) return $"{name} is dead: {met}, and the last was the last.";
            if (n.Meetings == 0) return $"{name}: {met}. Still out there, at rank {Roman(n.Rank)}.";
            string scars = n.Scars.Count == 0 ? "" : n.Scars.Count == 1 ? " One scar is yours." : $" {n.Scars.Count} scars are yours.";
            return n.FellBack
                ? $"{name} lives, at rank {Roman(n.Rank)}: {met}, then back to the main fleet.{scars}"
                : $"{name} lives, at rank {Roman(n.Rank)}: {met}, and still hunting.{scars}";
        }
    }

    static class UnitSpecExtensions
    {
        public static bool IsCapitalSpec(this UnitSpec s) => s.Kind == UnitKind.Capital;
    }
}
