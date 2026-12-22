using System.Collections.Generic;
using System.Linq;
using Silence.Core.Battle;
using Silence.Core.Run;
using Silence.Core.Open;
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
            var roster = FieldBattle.PreviewEnemies(run, content);
            int rows = roster.Count; // PopFooter sizes the final dialog to the grouped rows
            float w = boss ? 1180 : 980;
            float h = 116 + (boss ? Mathf.Max((run.VennEnraged ? 150 : 110) + 36 + 52 + 22 + rows * 48 + (EdictVerdictLine() != "" ? 60 : 0), 340) : 52 + 22 + rows * 48 + (enc.Tier == 5 ? 44 : 0) + (run.PendingHazard != "" && enc.Tier <= 2 ? 48 : 0)) + 130;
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
            if (boss) y += EdictVerdict(d, textX, y, textW);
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
                Ui.Stamp(d, "Enemy fleet   /   " + FleetCount(roster.Count(u => u.Ship.IsCraft), roster.Count), 12, textX, y, textW, 16, TextAlignmentOptions.Left, Skin.Brass);
                y += 22;
            }
            float end = FleetRows(d, roster, textX, y, textW);
            if (boss) end = Mathf.Max(end, bossFoot);
            if (CanSimulate) Ui.PopFooter(d, end, ("Simulate", Simulate), ("Engage", Engage));
            else Ui.PopFooter(d, end, ("Engage", Engage));
        }

        // ---------------------------------------------------------------- reward

        void TitheProgress(RectTransform d, EdictDef edict)
        {
            int paid = Mathf.Clamp(run.Edict.Progress, 0, edict.Amount);
            var ink = paid == edict.Amount ? Skin.Good : Skin.BrassLight;
            Ui.Art(d, "res_ordinals", 240, 42);
            Ui.Stamp(d, edict.Name, 12, 296, 29, 268, 20, TextAlignmentOptions.Left, ink);
            // The tally is sector progress. The recovered resources at right are this battle's gains.
            var tally = ShapeGraphic.Create(d, "Tithe");
            Ui.Place(tally.rectTransform, 296, 58, 152, 15);
            float step = 152f / edict.Amount;
            for (int i = 0; i < edict.Amount; i++)
                tally.Rect(Mathf.Round(i * step), 0, Mathf.Max(1, Mathf.Round(step - 4)), 15, i < paid ? ink : Skin.Hex("414652"));
            Ui.Label(d, $"{paid}/{edict.Amount} spent", Skin.Body, 16, Skin.Text, 454, 53, 114, 24, TextAlignmentOptions.Left);
        }

        // Crop the wreck panorama at its native scale. The text and hit areas stay on solid ground.
        static void RewardHeader(RectTransform d, float w, Color tone, bool salvage = false)
        {
            int height = salvage ? 80 : 108;
            var sky = RewardArt.Sky(d, 26, 20, w - 52, height, tone);
            var wreck = ArtLibrary.Instance.Sprite("event_wrecks");
            if (wreck == null) return;
            float centre = salvage ? w / 2 : w - 246;
            var mask = Ui.Box(sky.transform, "Debris", Mathf.Round(centre - 26 - wreck.rect.width / 2), 0, wreck.rect.width, height - 2);
            mask.gameObject.AddComponent<RectMask2D>();
            Ui.Img(mask, "Wreck", wreck, 0, Mathf.Round((height - wreck.rect.height) / 2), wreck.rect.width, wreck.rect.height,
                new Color(0.85f, 0.91f, 1, salvage && w < 1300 ? 0.33f : 0.88f));
            var shade = ShapeGraphic.Create(mask, "Vignette");
            float right = wreck.rect.width;
            Ui.Place(shade.rectTransform, 0, 0, right, height);
            var top = Skin.Hex("080e1b");
            var bottom = Color.Lerp(top, tone, 0.19f);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? 0 : right;
                float edge = Mathf.Lerp(x, right / 2, 0.65f);
                shade.Quad(new Vector2(x, 0), new Vector2(edge, 0), new Vector2(edge, height), new Vector2(x, height),
                    top, Color.clear, Color.clear, bottom);
            }
        }

        void ShowReward()
        {
            var offer = run.Reward;
            if (offer.RelicChoices.Count > 0)
            {
                ShowRelicChoice();
                return;
            }
            const float cardW = 410, gap = 16, cardH = 396;
            int count = offer.Picks.Count;
            float rowW = count * (cardW + gap) - gap;
            float width = Mathf.Max(1140, rowW + 80);
            bool relic = !string.IsNullOrEmpty(offer.Relic), patched = !string.IsNullOrEmpty(offer.Patch);
            float cardsY = 198 + (relic ? 58 : 0) + (patched ? 32 : 0);
            float inspectY = cardsY + cardH + 16;
            var edict = run.Edict.InForce ? content.Edict(run.Edict.Id) : null;
            bool tithe = edict?.Kind == "expend" && edict.Amount > 0;
            var d = OpenDialog(width, inspectY + 220, doc: tithe, plain: true);
            RewardHeader(d, width, Skin.Cyan, true);
            if (!string.IsNullOrEmpty(offer.Spoil))
                Ui.Stamp(d, $"Spoils / {RunRules.SpoilName(offer.Spoil)}", 12, 40, 26, 240, 20, TextAlignmentOptions.Left, Skin.Brass);
            Ui.Label(d, "Salvage", Skin.Logo, 32, Skin.Hex("f4e7c3"), 40, 44, 238, 54, TextAlignmentOptions.Left);
            if (tithe) TitheProgress(d, edict);

            Ui.Stamp(d, "Already recovered", 12, width - 566, 28, 526, 20, TextAlignmentOptions.Right, Skin.Dim);
            string gains = $"{offer.Scrap} {Scrap}" + (offer.Ordinals > 0 ? $"   /   {offer.Ordinals} {content.Faction.CrewName}" : "");
            RewardText(d, gains, Skin.BrassLight, width - 566, 50, 526, 44, TextAlignmentOptions.Right);
            float y = 104;
            if (patched)
            {
                Ui.Body(d, $"Repaired   {offer.Patch}", 16, 40, y, width - 80, 28, TextAlignmentOptions.Left, Skin.Good);
                y += 32;
            }
            if (relic)
            {
                var taken = content.Relic(offer.Relic);
                Tip.Relic(Ui.Art(d, ArtOr(taken.Icon, "icon_relic"), 40, y, 1f), taken);
                Ui.Body(d, $"Already aboard   {taken.Name}   /   {taken.Text}", 16, 100, y, width - 140, 52, TextAlignmentOptions.Left, Skin.BrassLight);
                y += 58;
            }
            string note = simReport != "" ? $"{simReport}  {offer.Note}" : offer.Note;
            if (string.IsNullOrEmpty(offer.Highlight))
                Ui.Body(d, note, 16, 40, y, width - 80, 46, TextAlignmentOptions.TopLeft, Skin.Dim);
            else
            {
                RewardText(d, offer.Highlight, Skin.Text, 40, y, width - 310, 46);
                Ui.Btn(d, "Breakdown", width - 248, y, 208, 46, () => ShowBreakdown(offer, note), 16);
            }
            Ui.Heading(d, count == 0 ? "Choose how to use the wrecks" : "Choose one", 16, 40, cardsY - 44, width - 80, 32);

            var well = Ui.Well(d, "Inspection", 40, inspectY, width - 80, 110);
            var banner = Ui.Label(well.transform, "", Skin.Body, 32, Skin.BrassLight, 24, 10, width - 128, 36, TextAlignmentOptions.Left);
            var rules = Ui.Label(well.transform, "", Skin.Body, 16, Skin.Text, 24, 46, width - 128, 54, TextAlignmentOptions.TopLeft);
            Ui.Glossed(rules, true);
            int inspecting = -1;
            void ResetInspection()
            {
                inspecting = -1;
                banner.fontSize = Skin.Snap(Skin.Body, 32);
                rules.fontSize = Skin.Snap(Skin.Body, 16);
                banner.text = count > 0 ? "Hover to compare. Click to take one." : "No equipment recovered.";
                banner.color = Skin.BrassLight;
                rules.text = count > 0 ? "You can also strip the wrecks or patch damaged hulls." : "Strip the wrecks or repair surviving ships.";
            }
            ResetInspection();
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var pick = offer.Picks[i];
                var impact = RewardImpact.Of(run, content, pick);
                var (title, where, text) = RunRules.Describe(run, content, pick);
                var card = Ui.Btn(d, "", (width - rowW) / 2 + i * (cardW + gap), cardsY, cardW, cardH, () => PickReward(index), sound: ButtonSound.Outcome);
                card.name = "Salvage " + index;
                var motion = DrawOffer(card, pick, impact, title, where, cardW);
                var highlight = Ui.Fill(card.transform, "Inspecting", 18, 8, cardW - 36, 4, OfferColor(pick));
                highlight.enabled = false;
                var hover = card.gameObject.AddComponent<PointerRelay>();
                string heading = title + "   /   " + where;
                string body = null;
                hover.Enter = () =>
                {
                    inspecting = index;
                    highlight.enabled = true;
                    banner.text = heading;
                    banner.color = OfferColor(pick);
                    banner.fontSize = Skin.Snap(Skin.Body, 32);
                    if (banner.preferredWidth > width - 128) banner.fontSize = Skin.Snap(Skin.Body, 16);
                    rules.text = body ??= Gloss.Mark(OfferRules(pick, impact, text));
                    rules.fontSize = Skin.Snap(Skin.Body, 32);
                    if (rules.preferredWidth > width - 128) rules.fontSize = Skin.Snap(Skin.Body, 16);
                };
                hover.Exit = () =>
                {
                    if (highlight != null) highlight.enabled = false;
                    if (motion != null) motion.ClearInspection();
                    if (rules != null && inspecting == index) ResetInspection();
                };
            }

            int repair = RunRules.FieldRepairTotal(run, content);
            float foot = inspectY + 134;
            Ui.Stamp(d, count > 0 ? "Instead of a card" : "Wrecks", 12, 40, foot, width - 856, 54, TextAlignmentOptions.Left, Skin.Dim);
            Ui.Btn(d, $"Strip for {RunRules.SkipScrap(run, content)} {Scrap}", width - 800, foot, 364, 52, () => PickReward(-1), 16, ButtonSound.Outcome);
            var patch = Ui.Btn(d, repair > 0 ? $"Patch +{repair} hull total" : "Hulls full", width - 420, foot, 380, 52, FieldRepair, 16, ButtonSound.Outcome);
            patch.interactable = repair > 0;
        }

        void ShowBreakdown(RewardOffer offer, string note)
        {
            const float w = 1140;
            var d = OpenDialog(w, 560, plain: true);
            Ui.PopHeader(d, "Victory", "Breakdown");
            var highlight = Ui.Body(d, offer.Highlight, 32, 40, 112, w - 80, 104, TextAlignmentOptions.TopLeft, Skin.BrassLight);
            float y = 112 + Ui.TextHeight(highlight) + 26;
            // The summary is plain text, one fact per line. Keep the two-column order of the full debrief.
            var lines = (offer.Breakdown ?? "").Split('\n');
            int rows = (lines.Length + 1) / 2;
            for (int i = 0; i < lines.Length; i++)
            {
                float left = i < rows ? 40 : w / 2 + 20, top = y + i % rows * 52;
                RewardText(d, lines[i], Skin.Text, left, top, 510, 46);
                Ui.Fill(d, "Rule", left, top + 48, 510, 1, Skin.Alpha(Skin.Brass, 0.35f));
            }
            y += rows * 52 + 28;
            Ui.Stamp(d, "Details", 12, 40, y, 400, 20, TextAlignmentOptions.Left, Skin.Brass);
            var story = Ui.Body(d, note, 32, 40, y + 28, w - 80, 180, TextAlignmentOptions.TopLeft);
            Ui.PopFooter(d, y + 28 + Ui.TextHeight(story), ("Back to salvage", () =>
            {
                GuardInput();
                ShowReward();
            }));
        }

        static TextMeshProUGUI RewardText(Transform parent, string text, Color tone, float x, float y, float width, float height,
            TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var t = Ui.Label(parent, text, Skin.Body, 32, tone, x, y, width, height, align);
            if (t.GetPreferredValues(text, width, 0).y > height + 1) t.fontSize = Skin.Snap(Skin.Body, 16);
            return t;
        }

        static string ChangeLabel(StatChange change)
        {
            switch (change.Stat)
            {
                case "damage": return "damage";
                case "strip": return "shields stripped";
                case "heat": return "heat";
                case "rest": return "turns of rest";
                case "repair": return "hull repaired";
                case "vent": return "heat vented";
                case "flak": return "flak damage";
                default: return change.Label.ToLowerInvariant();
            }
        }

        static string WeaponValue(OpenWeapon w) => w.NoDamage ? "No hull damage"
            : w.Type == OpenDamage.Ion ? $"Strips {2 * w.Damage} shields" : $"{w.Damage} damage";

        static string OfferHeadline(RewardPick p, PickImpact impact, StatChange change)
        {
            if (change != null) return $"{change.Number(change.Before)} to {change.Number(change.After)} {ChangeLabel(change)}";
            if (p.Kind == "ship") return "Add a ship";
            if (p.Kind == "module") return "Refit flagship";
            var a = impact.After;
            if (a?.Weapon != null)
            {
                var w = a.Weapon;
                if (w.Pierce > 0) return "Up to 2 ships";
                if (w.Jumps > 0) return $"Chains to {w.Jumps} more";
                if (w.Sweep) return "Sweeps the arc";
                if (w.Disable > 0) return "Disables a gun";
                return WeaponValue(w);
            }
            if (!impact.Equipment) return impact.Ship < 0 ? "New fleet order" : "New ability";
            var stat = RewardImpact.Stats(a).FirstOrDefault(s => s.After > 0 && s.Stat != "heat" && s.Stat != "rest");
            return stat == null ? "New system" : $"{stat.Number(stat.After)} {ChangeLabel(stat)}";
        }

        static string RewardVerb(RewardPick p, PickImpact impact, StatChange change)
        {
            if (p.Kind == "ship") return "Recruit ship";
            if (p.Kind == "module") return "Refit flagship";
            if (p.Kind == "upgrade")
            {
                if (change?.Stat == "strip") return "Strip more shields";
                if (change?.Stat == "repair") return "Repair more hull";
                if (change?.Stat == "vent") return "Vent more heat";
                if (change?.Stat == "heat") return "Reduce heat";
                if (change?.Stat == "rest") return "Cut rest time";
                if (change?.Stat == "damage") return "Upgrade damage";
                if (change?.Stat == "range") return "Extend range";
                return "Upgrade " + (change == null ? "item" : ChangeLabel(change));
            }
            if (impact.Stored) return "Take to hold";
            if (impact.Equipment) return "Fit to ship";
            return impact.Ship < 0 ? (change == null ? "Take order" : "Upgrade order") : "Learn ability";
        }

        string OfferDetail(RewardPick p, PickImpact impact, StatChange change, string where)
        {
            if (p.Kind == "ship")
            {
                var hull = content.Hulls.Find(h => h.Id == p.Id);
                int max = UnitLibrary.Get(hull.Unit).Hull;
                return $"Joins with {Mathf.Max(1, max * p.HullPercent / 100)} of {max} hull";
            }
            if (p.Kind == "module") return where;
            var a = impact.After;
            if (a == null) return "";
            var w = a.Weapon;
            if (p.Kind == "upgrade")
            {
                string keep = a.ExpendCost > 0 ? "Keeps Expend" : "";
                string other = change?.Stat == "heat" && w != null ? WeaponValue(w) : $"{a.Heat} heat";
                if (w == null) other = change?.Stat == "rest" ? $"{a.Heat} heat per use" : RestText(a);
                return keep == "" ? other : $"{keep} / {other}";
            }
            if (!impact.Equipment) return impact.Ship < 0 ? $"{a.Cost} command / {RestText(a)}" : $"{a.Cost} AP";
            string slot = Fleet.SizeName(Fleet.SizeOf(p.Id));
            string hint = impact.Stored ? "Fit in hangar" : $"{slot} slot {impact.Socket + 1}";
            if (w == null) return hint;
            if (w.Mine) return $"Mine layer / {hint}";
            string stat = w.Pierce > 0 || w.Jumps > 0 || w.Sweep ? WeaponValue(w) : $"{a.Heat} heat";
            string range = $"range {w.Range / 1000f:0.#}";
            return impact.Stored ? $"{stat} / {range}" : $"{range} / {hint}";
        }

        static Color OfferColor(RewardPick p) => p.Kind == "upgrade" ? Skin.Good
            : p.Kind == "module" || p.Kind == "ship" ? Skin.BrassLight : Skin.Cyan;

        EquipmentMotion DrawOffer(Button button, RewardPick p, PickImpact impact, string title, string where, float width)
        {
            var card = button.transform;
            var change = impact.Lines.SelectMany(l => l.Changes).FirstOrDefault();
            Color tone = OfferColor(p);
            string kind = p.Kind == "module" ? "Refit" : p.Kind == "ship" ? "Prize ship" : p.Kind == "upgrade" ? "Upgrade"
                : impact.Equipment ? "Equipment" : impact.Ship < 0 ? "Fleet order" : "Ability";
            var item = p.Item >= 0 ? Fleet.Item(run, p.Item) : null;
            RewardArt.Sky(card, 12, 12, width - 24, 112, tone);
            if (p.Kind == "upgrade" && item != null)
                RewardArt.UpgradeTrack(card, width - 82, 24, item.Upgrades.Count + 2, illuminate: true);
            Ui.Stamp(card, kind, 12, 26, 20, width - 52, 22, TextAlignmentOptions.Left, tone).raycastTarget = false;
            var icon = PickIcon(p);
            if (icon != null)
            {
                float k = Mathf.Min(1, 104 / icon.rect.width, 66 / icon.rect.height);
                Ui.Img(card, "Icon", icon, 26, 52, Mathf.Round(k * icon.rect.width), Mathf.Round(k * icon.rect.height)).raycastTarget = false;
            }
            if (impact.Ship >= 0) ShipWindow(card, run.Ships[impact.Ship], width - 132, 42, 108, 78);
            else
            {
                var ink = impact.Stored ? Skin.BrassLight : Ui.Tone;
                var stamp = Ui.Fill(card, "Destination", width - 134, 57, 110, 50, Skin.Alpha(ink, 0.10f));
                Ui.Fill(stamp.transform, "Top", 0, 0, 110, 2, ink);
                Ui.Fill(stamp.transform, "Foot", 0, 48, 110, 2, ink);
                Ui.Heading(stamp.transform, impact.Stored ? "Hold" : "Fleet", 16, 0, 0, 110, 50, TextAlignmentOptions.Center, ink);
            }
            var lead = Ui.Heading(card, OfferHeadline(p, impact, change), 32, 26, 118, width - 52, 98, TextAlignmentOptions.Left, tone);
            if (lead.GetPreferredValues(lead.text, width - 52, 0).y > 98) lead.fontSize = Skin.Snap(Skin.Heading, 16);
            if (item != null && p.Kind == "upgrade") title += item.Upgrades.Count > 0 ? " Mk III" : " Mk II";
            RewardText(card, title, Skin.Text, 26, 218, width - 52, 42);
            string to = impact.Ship >= 0 ? impact.ShipName : p.Kind == "ship" ? where : "Any ship can call it";
            if (p.Kind == "upgrade" && impact.Socket >= 0) to += $" / slot {impact.Socket + 1}";
            if (impact.Stored) to = $"{Fleet.SizeName(Fleet.SizeOf(item?.Card ?? p.Id))} slot needed";
            RewardText(card, to, impact.Stored ? Skin.BrassLight : Skin.Text, 26, 258, width - 52, 40);
            RewardText(card, OfferDetail(p, impact, change, where), Skin.Dim, 26, 298, width - 52, 44);
            Ui.Fill(card, "Rule", 22, 344, width - 44, 1, Skin.Alpha(Skin.BrassLight, 0.5f));
            Ui.Heading(card, RewardVerb(p, impact, change), 16, 18, 348, width - 36, 40, TextAlignmentOptions.Center, Skin.BrassLight);
            return EquipmentMotion.Offer(button, icon != null, impact.Stored ? Skin.BrassLight : tone);
        }

        static string RestText(OpenCard a) => a.Cooldown == 0 ? "No rest" : a.Cooldown == 1 ? "Rests 1 turn" : $"Rests {a.Cooldown} turns";

        // Describe the same line, edge-to-edge reach and modifiers used by OpenBattle.Behind and Fire.
        string EquipmentRules(OpenCard a)
        {
            var w = a.Weapon;
            if (w == null || w.Pierce <= 0) return a.Text;
            string amount = RunRules.HasPerk(run, content, "tungsten_cores") ? "full damage" : "half damage, rounded down";
            if (RunRules.HasPerk(run, content, "plumb_line")) amount += ", plus 2";
            string result = $"{WeaponValue(w)}, {w.ArcText}, range {w.Range / 1000f:0.#}. {a.Cost} AP, +{a.Heat} heat. "
                + $"The next enemy in line behind the target within {w.Pierce / 1000f:0.#} spans, edge to edge, takes {amount}.";
            if (w.BreachBare) result += " Breaches armor on an unshielded side.";
            return result;
        }

        string OfferRules(RewardPick p, PickImpact impact, string fallback)
        {
            string text = impact.Equipment && impact.After != null ? EquipmentRules(impact.After)
                : p.Kind == "upgrade" && impact.After != null ? impact.After.Text : fallback;
            if (p.Kind == "module")
                foreach (var line in impact.Lines)
                {
                    string swap = line.From == "" ? $"Adds {line.To}" : line.To == "" ? $"Removes {line.From}"
                        : line.From == line.To ? line.From : $"{line.From} to {line.To}";
                    text += $"  {swap}  {string.Join(", ", line.Changes)}";
                }
            if (impact.Stored) text += Fleet.Places(run, content, p.Id).Count == 0
                ? " No compatible slot in this fleet. Stays in the hold." : " Stays in the hold until fitted. No equipped item changes.";
            return text;
        }

        // ---------------------------------------------------------------- events

        // The preview and the report share the same labels. Keep a small snapshot until
        // Continue so effects can show what changed without executing a choice twice.
        sealed class EventBefore
        {
            public readonly int Crew, Craft, Cash, Approval, Race, MaxHull, Ships, Relics, Officers, Wounded;
            public readonly int[] Hulls;
            public readonly string Id;

            public EventBefore(RunState r)
            {
                Id = r.EventId;
                Crew = r.Ordinals;
                Craft = r.Darts;
                Cash = r.Scrap;
                Approval = r.Approval;
                Race = r.ConcordProgress;
                MaxHull = r.Flagship.MaxHull;
                Ships = r.Ships.Count;
                Hulls = r.Ships.Select(s => s.Hull).ToArray();
                Relics = r.Relics.Count;
                Officers = r.Officers.Count;
                Wounded = r.Officers.Count(o => o.Wounded);
            }
        }

        EventBefore eventBefore;
        int eventPick;
        bool animateEvent;

        sealed class EventLine
        {
            public OutcomeKind Kind;
            public string Title, Detail;
            public Sprite Sprite;
            public Color Tone;
            public int Amount;
            public int Capacity, Filled;
            public RelicDef Relic;
        }

        static string SignedChange(int amount) => amount.ToString("+0;-0;0");
        static readonly Color EventCost = Skin.Hex("ff897a");
        static readonly Color EventGain = Skin.Hex("a2d989");

        List<EventLine> EventLines(EventChoice choice, EventBefore before = null)
        {
            bool actual = before != null;
            var f = content.Faction;
            var rows = new List<EventLine>();
            int maxGain = 0;
            foreach (var o in choice.Outcomes)
            {
                int n = o.Amount;
                var row = new EventLine { Kind = o.Kind, Amount = n, Tone = n < 0 ? EventCost : EventGain };
                string icon = null;
                void Count(string unit, int change, int end, int cap, string art)
                {
                    icon = art;
                    // A blocked cost is still shown in full. The game decides affordability.
                    int delta = actual ? change : n > 0 && cap > 0 ? Mathf.Min(n, Mathf.Max(0, cap - end)) : n;
                    row.Amount = delta;
                    row.Title = delta == 0 ? Cap(unit) + " full" : $"{SignedChange(delta)} {unit}";
                    if (delta == 0) row.Tone = Skin.Dim;
                    if (actual)
                    {
                        row.Filled = end;
                        row.Capacity = cap;
                        row.Detail = cap > 0 ? $"{end} of {cap}" : $"{end - delta} to {end} {unit}";
                    }
                    else if (delta > 0 && delta < n) row.Title += $" (fills to {cap})";
                }
                switch (o.Kind)
                {
                    case OutcomeKind.Scrap:
                        Count(Scrap, run.Scrap - (before?.Cash ?? 0), run.Scrap, 0, ScrapIcon);
                        break;
                    case OutcomeKind.Ordinals:
                        Count(f.CrewName, run.Ordinals - (before?.Crew ?? 0), run.Ordinals, run.MaxOrdinals, CrewIcon);
                        break;
                    case OutcomeKind.Darts:
                        Count(f.CraftName, run.Darts - (before?.Craft ?? 0), run.Darts, run.MaxDarts, CraftIcon);
                        break;
                    case OutcomeKind.Approval:
                        Count("approval", run.Approval - (before?.Approval ?? 0), run.Approval, f.MaxApproval, "res_approval");
                        break;
                    case OutcomeKind.RivalsAdvance:
                    {
                        int steps = actual ? run.ConcordProgress - before.Race : n;
                        float nodes = Mathf.Abs(steps) / 10f;
                        row.Amount = steps;
                        row.Title = $"Rivals {(steps > 0 ? "gain" : "lose")} {nodes:0.0} {(nodes > 1 ? "nodes" : "node")}";
                        row.Tone = steps > 0 ? EventCost : Skin.Cyan;
                        if (actual) row.Detail = Lead(f.RivalName, run.ConcordProgress) + "   /   " + Lead(f.ThirdName, run.ChorusProgress);
                        icon = "icon_time";
                        break;
                    }
                    case OutcomeKind.MaxHullFlagship:
                        maxGain = actual ? run.Flagship.MaxHull - before.MaxHull : n;
                        row.Amount = maxGain;
                        row.Title = $"{SignedChange(maxGain)} max hull";
                        row.Detail = $"{run.Flagship.Name}   /   {run.Flagship.MaxHull} max hull";
                        icon = "res_hull";
                        break;
                    case OutcomeKind.HullFlagship:
                    case OutcomeKind.HullAll:
                    {
                        bool all = o.Kind == OutcomeKind.HullAll;
                        var perShip = new List<string>();
                        int total = 0;
                        for (int i = 0; i < run.Ships.Count; i++)
                        {
                            var ship = run.Ships[i];
                            if (!ship.Alive || (!all && i != 0)) continue;
                            int extra = i == 0 ? Mathf.Max(0, maxGain) : 0;
                            int hull = (actual ? before.Hulls[i] : ship.Hull) + extra;
                            int change = actual ? ship.Hull - hull :
                                Mathf.Clamp(hull + n, 1, ship.MaxHull + extra) - hull;
                            total += change;
                            if (actual) perShip.Add($"{ship.Name} {SignedChange(change)}");
                        }
                        row.Amount = total;
                        row.Title = total == 0 ? (n > 0 ? "Hull full" : "Hull unchanged") :
                            $"{SignedChange(total)} {(all ? "fleet" : "flagship")} hull";
                        row.Detail = string.Join("   /   ", perShip);
                        if (total == 0) row.Tone = Skin.Dim;
                        icon = "res_hull";
                        break;
                    }
                    case OutcomeKind.GainShip:
                    {
                        var ship = actual && run.Ships.Count > before.Ships ? run.Ships[before.Ships] : null;
                        var hull = actual ? (ship == null ? null : Fleet.HullOf(content, ship)) : RunRules.EventHull(run, content, o.Id);
                        if (hull == null || (!actual && RunRules.LiveShips(run) >= RunRules.FleetCap(run, content)))
                        {
                            row.Kind = OutcomeKind.Scrap;
                            icon = ScrapIcon;
                            row.Amount = actual ? run.Scrap - before.Cash : 0;
                            row.Title = actual ? $"+{row.Amount} {Scrap}" : $"Fleet full, strip for {Scrap}";
                            row.Detail = "No free berth. The hull was stripped.";
                            break;
                        }
                        row.Title = actual ? ship.Name : $"+ {hull.Class}" + (n > 0 && n < 100 ? $" at {n}% hull" : "");
                        row.Detail = actual ? $"Joined the fleet   /   {hull.Class}   /   {ship.Hull} of {ship.MaxHull} hull" : "";
                        row.Tone = Skin.Cyan;
                        row.Amount = 1;
                        icon = "iso_" + FieldBattle.HullArt(hull) + "_east";
                        break;
                    }
                    case OutcomeKind.GainRelic:
                    {
                        bool named = !string.IsNullOrEmpty(o.Id);
                        bool found = actual ? run.Relics.Count > before.Relics :
                            named ? !run.Relics.Contains(o.Id) : RunRules.RelicPool(run, content).Count > 0;
                        var relic = actual && found ? content.Relic(run.Relics[before.Relics]) : named ? content.Relic(o.Id) : null;
                        row.Relic = found ? relic : null;
                        row.Amount = found ? 1 : 0;
                        row.Title = !found ? (named ? "Already aboard" : "No relics left") :
                            relic == null ? "Gain a relic" : actual ? relic.Name : relic.Text;
                        row.Detail = named ? (relic.Cursed ? "Cursed relic" : "Relic secured") : relic?.Text;
                        row.Tone = !found ? Skin.Dim : relic?.Cursed == true ? EventCost : Skin.BrassLight;
                        icon = ArtOr(relic?.Icon ?? "icon_relic", "icon_relic");
                        break;
                    }
                    case OutcomeKind.AddCard:
                        if (o.Ship >= run.Ships.Count || !run.Ships[o.Ship].Alive)
                        {
                            row.Title = "Ship lost";
                            row.Tone = Skin.Dim;
                            break;
                        }
                        row.Title = (actual ? "" : "+ ") + PaperCards.Get(o.Id).Name;
                        row.Detail = Fleet.IsItem(o.Id) ? "Equipment recovered" : "Fleet order acquired";
                        row.Sprite = PickIcon(new RewardPick { Kind = "card", Id = o.Id });
                        row.Tone = Skin.BrassLight;
                        row.Amount = 1;
                        break;
                    case OutcomeKind.EnrageBoss:
                        icon = "node_boss";
                        row.Title = "Gate reinforcements";
                        row.Detail = "An extra escort will defend the gate.";
                        row.Tone = EventCost;
                        row.Amount = -1;
                        break;
                    case OutcomeKind.StartBattle:
                        icon = "node_battle";
                        row.Title = "Battle  /  " + content.Encounter(o.Id).Name + (n > 100 ? $"  /  Salvage x{n / 100f:0.0}" : "");
                        row.Tone = Skin.Warn;
                        break;
                    case OutcomeKind.HealOfficers:
                        int wounded = actual ? before.Wounded : run.Officers.Count(x => x.Wounded);
                        row.Title = wounded > 0 ? (actual ? "Officers back on duty" : "Heal officers") : "No wounded officers";
                        row.Amount = wounded;
                        if (wounded == 0) row.Tone = Skin.Dim;
                        icon = CrewIcon;
                        break;
                    case OutcomeKind.GainOfficer:
                        row.Title = actual ? (run.Officers.Count > before.Officers ? content.Officer(run.Officers.Last().Id).Name : "No officer available") : "Recruit an officer";
                        icon = CrewIcon;
                        break;
                    default: continue;
                }
                if (icon != null) row.Sprite = ArtLibrary.Instance.Sprite(icon);
                rows.Add(row);
            }
            return rows;
        }

        const float EventX = 760, EventW = 700;

        static float MeasureEvent(TextMeshProUGUI label)
        {
            float height = Ui.TextHeight(label);
            label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            return height;
        }

        static Image EventIcon(Transform parent, Sprite sprite, Vector2 centre, float width, float height)
        {
            if (sprite == null) return null;
            var size = sprite.rect.size;
            float scale = Mathf.Min(width / size.x, height / size.y);
            size = Vector2Int.RoundToInt(size * (scale < 1 ? scale : Mathf.Floor(scale)));
            return Ui.Img(parent, "Outcome icon", sprite, Mathf.Round(centre.x - size.x / 2), Mathf.Round(centre.y - size.y / 2), size.x, size.y);
        }

        void ShowEvent()
        {
            var ev = content.Event(run.EventId);
            var d = OpenDialog(1500, 600, doc: true);
            EventArt(d, ev);
            Ui.PopHeader(d, "Awaiting orders", ev.Title, null, EventX, named: true);
            float left = 430;
            if (!string.IsNullOrEmpty(eventGreeting))
            {
                Ui.Stamp(d, ev.Speaker, 12, 42, 450, 676, 18, TextAlignmentOptions.Left, Skin.BrassLight);
                var greeting = Ui.Label(d, eventGreeting, Skin.Body, 32, Skin.Hex("ffe0b0"), 42, 476, 676, 80, TextAlignmentOptions.TopLeft);
                left = 476 + MeasureEvent(greeting);
            }
            var body = Ui.Body(d, ev.Body, 32, EventX, 108, EventW, 300, TextAlignmentOptions.TopLeft);
            float y = 108 + MeasureEvent(body) + 22;
            if (!string.IsNullOrEmpty(notice))
                y += MeasureEvent(Ui.Body(d, notice, 16, EventX, y, EventW, 26, TextAlignmentOptions.TopLeft, Skin.Warn)) + 12;
            for (int i = 0; i < ev.Choices.Count; i++) y += EventButton(d, ev.Choices[i], i, y) + 10;
            Ui.PopFooter(d, Mathf.Max(left, y - 10));
        }

        float EventButton(Transform d, EventChoice choice, int index, float y)
        {
            string blocked = RunRules.CanChoose(run, choice);
            bool ready = blocked == null;
            if (!ready) blocked = blocked.Replace(" scrap", " " + Scrap).Replace(" crew", " " + content.Faction.CrewName)
                .Replace(" craft aboard", " " + content.Faction.CraftName + " aboard");
            var b = Ui.Btn(d, "", EventX, y, EventW, 96, () => Choose(index), sound: ButtonSound.Outcome);
            b.name = "Event choice " + index;
            b.interactable = ready;
            if (index < 9) Ui.Hotkey(b, UnityEngine.InputSystem.Key.Digit1 + index);
            var lines = EventLines(choice);
            var first = lines.FirstOrDefault(r => r.Kind == OutcomeKind.GainShip || r.Kind == OutcomeKind.GainRelic ||
                r.Kind == OutcomeKind.AddCard || r.Kind == OutcomeKind.StartBattle) ??
                lines.FirstOrDefault(r => r.Tone != EventCost && r.Tone != Skin.Dim) ?? lines.FirstOrDefault();
            var tone = ready ? first?.Tone ?? Skin.Dim : Skin.Dim;
            string text = string.Join("    /    ", lines.Select(r => $"<color=#{ColorUtility.ToHtmlStringRGB(ready ? r.Tone : Skin.Dim)}>{r.Title}</color>"));
            if (lines.Count == 0) text = "Fleet unchanged";
            if (!ready) text += $"    <color=#ffad86>({blocked})</color>";
            const float x = 122, width = EventW - x - 24;
            var name = Ui.Label(b.transform, choice.Label, Skin.BodyBold, 32, ready ? Skin.Text : Skin.Dim, x, 15, width, 40, TextAlignmentOptions.TopLeft);
            float labelHeight = MeasureEvent(name);
            var tag = Ui.Label(b.transform, text, Skin.BodyBold, 16, Skin.Dim, x, 19 + labelHeight, width, 30, TextAlignmentOptions.TopLeft);
            float height = Mathf.Max(92, 19 + labelHeight + MeasureEvent(tag) + 17);
            ((RectTransform)b.transform).sizeDelta = new Vector2(EventW, height);
            float mid = Mathf.Round(height / 2);
            Ui.Number(b.transform, (index + 1).ToString(), 24, 12, mid - 20, 34, 40, TextAlignmentOptions.Center, ready ? Skin.BrassLight : Skin.Dim);
            var icon = EventIcon(b.transform, first?.Sprite ?? Skin.Arrow, new Vector2(77, mid), first == null ? 32 : 54, 54);
            if (icon != null && (!ready || first == null)) icon.color = tone;
            Ui.Fill(b.transform, "Choice accent", 107, 16, 2, height - 32, Skin.Alpha(tone, .65f));
            if (ready && first != null) EventFeedback.Inspect(b, new Vector2(77, mid), tone);
            if (first?.Relic != null) Tip.Relic(b.targetGraphic, first.Relic);
            else
            {
                string summary = string.Join("   /   ", lines.Select(r => r.Title));
                Tip.On(b.targetGraphic, "What this does", () => summary == "" ? "Nothing changes." : summary + "\n\n" + Gloss.Legend(summary));
            }
            return height;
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
            Ui.PopHeader(d, "Aftermath", ev.Title, null, EventX, named: true);
            bool live = eventBefore != null && eventBefore.Id == ev.Id && eventPick >= 0 && eventPick < ev.Choices.Count;
            var choice = live ? ev.Choices[eventPick] : null;
            // Saves already contain the resolved prose. Never run a choice to reconstruct a screen.
            string story = choice?.Result ?? run.EventResult;
            int split = story.LastIndexOf("\n\n", System.StringComparison.Ordinal);
            string saved = null;
            if (!live && split > 0)
            {
                saved = story.Substring(split + 2);
                story = story.Substring(0, split);
            }
            float y = 108 + MeasureEvent(Ui.Body(d, story, 32, EventX, 108, EventW, 180, TextAlignmentOptions.TopLeft)) + 22;
            var changes = live ? EventLines(choice, eventBefore) : new List<EventLine>();
            if (changes.Count == 0)
            {
                Ui.Fill(d, "Log rule", EventX, y, EventW, 2, Skin.BrassDark);
                y += 16;
                y += MeasureEvent(Ui.Body(d, saved ?? "Fleet unchanged", 16, EventX, y, EventW, 60, TextAlignmentOptions.TopLeft, Skin.BrassLight));
            }
            else
            {
                for (int i = 0; i < changes.Count; i++)
                    y += ImpactRow(d, changes[i], y, i, animateEvent) + 8;
                y -= 8;
                if (animateEvent && changes.Any(line => line.Amount > 0 && line.Kind == OutcomeKind.Scrap))
                    Sfx.Play("sfx_coin", .42f);
            }
            animateEvent = false;
            Ui.PopFooter(d, Mathf.Max(430, y), ("Continue", CloseEvent));
        }

        float ImpactRow(Transform d, EventLine row, float y, int index, bool animate)
        {
            bool relic = row.Relic != null;
            bool ship = row.Kind == OutcomeKind.GainShip;
            float x = relic ? 204 : ship ? 176 : 112;
            float w = EventW - x - 18;
            var panel = Ui.Well(d, "Consequence " + index, EventX, y, EventW, 104);
            var t = panel.rectTransform;
            var heading = Ui.Heading(t, row.Title, 16, x, 0, w, 40, TextAlignmentOptions.TopLeft, row.Tone);
            Ui.FitHeading(heading, w);
            float hh = MeasureEvent(heading);
            var note = string.IsNullOrEmpty(row.Detail) ? null : Ui.Body(t, row.Detail, 16, x, 0, w, 42, TextAlignmentOptions.TopLeft, Skin.Text);
            float nh = note == null ? 0 : 6 + MeasureEvent(note);
            float height = Mathf.Max(relic ? 172 : 104, hh + nh + 36);
            float top = Mathf.Round((height - hh - nh) / 2);
            Ui.Place(heading.rectTransform, x, top, w, hh);
            if (note != null) Ui.Place(note.rectTransform, x, top + hh + 6, w, nh - 6);
            t.sizeDelta = new Vector2(EventW, height);
            var centre = new Vector2(relic ? 100 : ship ? 87 : 56, Mathf.Round(height / 2));
            if (relic)
            {
                var dial = Ui.Box(t, "Relic", 0, centre.y - 86, 200, 172);
                RewardArt.DialFace(dial, 200, row.Tone, row.Relic.Cursed);
                panel.raycastTarget = true;
                Tip.Relic(panel, row.Relic);
            }
            else RewardArt.Sky(t, 10, 10, x - 20, height - 20, row.Tone);
            var art = EventIcon(t, row.Sprite, centre, relic ? 100 : ship ? 144 : 68, relic ? 100 : ship ? 84 : 68);
            if (row.Capacity > 0)
            {
                // The permanent readout is complete immediately, even if the player
                // leaves before the accent finishes or has disabled motion.
                int cells = Mathf.Min(32, row.Capacity);
                var meter = ShapeGraphic.Create(t, "Capacity");
                Ui.Place(meter.rectTransform, EventW - 232, centre.y - 10, 204, 20);
                float step = 204f / cells;
                for (int i = 0; i < cells; i++)
                {
                    float at = (i + .5f) * row.Capacity / cells;
                    bool filled = at <= row.Filled;
                    bool changed = filled != (at <= row.Filled - row.Amount);
                    var colour = changed ? row.Tone : filled ? Ui.Tone : Skin.Hex("323c52");
                    meter.Rect(Mathf.Round(step * i), 0, Mathf.Max(2, Mathf.Floor(step) - 2), 20, colour);
                }
            }
            if (animate && row.Amount != 0) EventFeedback.Play(t, art, row.Kind, centre, row.Tone, index, row.Amount);
            return height;
        }

        /// <summary>A ship of the fleet seen through a small window, as on the shipyard's list.</summary>
        void ShipWindow(Transform parent, ShipState ship, float x, float y, float w, float h)
        {
            var sprite = ArtLibrary.Instance.Sprite("iso_" + FieldBattle.HullArt(Fleet.HullOf(content, ship)) + "_east");
            if (sprite == null) return;
            var window = Ui.Box(parent, "Ship", x, y, w, h);
            window.gameObject.AddComponent<RectMask2D>();
            Ui.Img(window, "Ship", sprite, Mathf.Round((w - sprite.rect.width) / 2f), Mathf.Round((h - sprite.rect.height) / 2f), sprite.rect.width, sprite.rect.height).raycastTarget = false;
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

        // ---------------------------------------------------------------- run over

        // Keep the ending and score sheet. A lost fleet gets one decision to take
        // into the next run before the full ledger, even when loaded from a save.
        void ShowRunOver(bool details = false)
        {
            if (endScenePlaying) return;
            Game.RecordRun();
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

            var unlockedNow = content.Hulls.Where(h => run.OpenedHulls?.Contains(h.Id) == true).ToList();
            if (!details)
            {
                ShowRunSummary(title, unlockedNow);
                return;
            }

            var d = OpenDialog(1100, 760, 0.82f, doc: true);
            Ui.Label(d, title, Skin.Logo, 64, color, 0, 44, 1100, 80, TextAlignmentOptions.Center);
            Ui.PopClose(d, "Back", () => ShowRunOver());
            var narrative = Ui.Body(d, story, 22, 220, 156, 660, 130, TextAlignmentOptions.Top);
            float statsY = Mathf.Max(262, 176 + Ui.TextHeight(narrative));

            var stats = new[]
            {
                ("Sector reached", run.Sector.ToString()), ("Battles won", run.BattlesWon.ToString()), ("Turns fought", run.TurnsFought.ToString()),
                (Cap(Scrap), run.Scrap.ToString()), (content.Faction.CrewName + " left", run.Ordinals.ToString()), ("Score", RunRules.Score(run).ToString()),
            };
            // filed like a report: one ruled line to an entry, the score last and largest
            for (int i = 0; i < stats.Length; i++)
            {
                bool score = i == stats.Length - 1;
                float y = statsY + i * 32 + (score ? 10 : 0);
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
            Ui.Stamp(d, $"Seed {run.Seed}", 12, 44, 24, 180, 20, TextAlignmentOptions.Left, Skin.Dim);

            float ry = statsY + 234;
            ry += ServiceReport(d, 110, ry, 880);
            if (!won && !string.IsNullOrEmpty(run.LastDefeat?.Encounter))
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
                Ui.Body(d, "The Chorus answers. You can now command its fleet.", 16, 110, ry + 20, 880, 20, TextAlignmentOptions.TopLeft, Skin.BrassLight);
                ry += 52;
            }
            if (unlockedNow.Count > 0)
            {
                Ui.Stamp(d, "Unlocked", 12, 110, ry, 400, 14, TextAlignmentOptions.Left, Skin.BrassLight);
                Ui.Body(d, string.Join("   /   ", unlockedNow.Select(h => $"{h.Name}, a new starter")), 16, 110, ry + 20, 880, 20, TextAlignmentOptions.TopLeft, Skin.BrassLight);
                ry += 52;
            }
            var told = run.Journal.Where(l => !l.StartsWith("Relic: ")).ToList();
            var journal = Ui.Label(d, "", Skin.Stencil, 12, Skin.Dim, 110, ry + 4, 880, 100, TextAlignmentOptions.TopLeft);
            journal.lineSpacing = 30f;
            float height = 0;
            for (int keep = Mathf.Min(3, told.Count); keep > 0; keep--)
            {
                journal.text = string.Join("\n", told.Skip(told.Count - keep));
                height = Ui.TextHeight(journal);
                if (ry + height <= 900) break;
            }
            height = Mathf.Min(height, Mathf.Max(0, 900 - ry));
            journal.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            journal.overflowMode = TextOverflowModes.Ellipsis;
            Ui.PopFooter(d, ry + 4 + height, ("Main menu", Game.ToMenu), ("New run", Game.Replay));
        }

        static string GateExperiment(string boss)
        {
            switch (boss)
            {
                case "undertow": return "Line up a shot through the moving gap when the Well closes its shield ring.";
                case "gallows": return "Destroy the crane first to recover your stolen guns.";
                case "parhelion": return "Use guns on the mirrors. They reflect lance fire.";
                case "tribunal": return "Move the sentenced ship out of the Judges' forward arcs.";
                case "assembly": return "Focus fire on the Hall to end the vote and the fight.";
                case "anthem": return "Target ships inside the Anthem's synapse to damage the Anthem too.";
                case "quarry": return "Destroy an arm early to cut the number of rocks thrown each turn.";
                case "last_door": return "Aim at the core through the gap in the rotating slabs.";
                case "silence": return "Focus fire on the Mouth when it opens to stop it unmaking orders.";
                default: return "Focus fire on one target early, before the gate fight runs out of turns.";
            }
        }

        (string fact, string experiment) LossLesson(DefeatRecord lost)
        {
            if (run.Result == RunResult.Outpaced)
            {
                // Older saves retained the pending encounter but no defeat record at a gate.
                var gate = content.Encounters.Find(e => e.Tier == 3 && e.Id == run.PendingEncounter);
                string name = !string.IsNullOrEmpty(lost?.Encounter) ? lost.Encounter : gate?.Name;
                string boss = !string.IsNullOrEmpty(lost?.Boss) ? lost.Boss : gate?.Boss;
                return (string.IsNullOrEmpty(name) ? "The gate held. Your rivals passed." :
                    $"{name} held long enough for your rivals to pass.", GateExperiment(boss));
            }

            var e = lost?.Evidence ?? default;
            if (!string.IsNullOrEmpty(e.ReactorShip))
                return ($"Reactor strain destroyed {e.ReactorShip}.",
                    "Check projected heat. Skip the last order if it would cause strain.");
            if (e.Hits >= 2 && !string.IsNullOrEmpty(e.ExposedShip) && !string.IsNullOrEmpty(e.ExposedSide))
                return ($"{e.ExposedShip} took {e.Hits} unblocked hits through its {e.ExposedSide}.",
                    "Turn a shielded side toward the next volley before ending your turn.");
            if (e.HullDamage > 0 && !string.IsNullOrEmpty(e.Attacker) && !string.IsNullOrEmpty(e.Weapon))
                return ($"{e.Attacker} dealt {e.HullDamage} hull damage with {e.Weapon} in this fight.",
                    e.Missile ? "Focus fire on the attacking ship before it launches another salvo." :
                    "Hover the attacker to see its firing arcs, then move clear.");

            string where = !string.IsNullOrEmpty(lost?.Encounter) ? $" at {lost.Encounter}" : "";
            string when = lost?.Turn > 0 ? $" on turn {lost.Turn}" : "";
            return ($"The fleet went down{where}{when}.",
                "Hover End turn to see incoming damage. Move the most threatened ship first.");
        }

        // Read the recorded totals, so a reopened ending never advertises later unlocks.
        float ServiceReport(RectTransform d, float x, float y, float room)
        {
            if (run.RenownGained <= 0) return 0;
            int points = run.RenownAfter;
            int rank = Accolades.Rank(points), before = Accolades.Rank(points - run.RenownGained);
            var unlocked = new List<RelicDef>();
            for (int i = before + 1; i <= rank; i++)
            {
                var relic = Accolades.AtRank(content, i);
                if (relic != null) unlocked.Add(relic);
            }
            bool earned = unlocked.Count > 0, max = rank == Accolades.MaxRank;
            var next = Accolades.AtRank(content, rank + 1);
            string label = earned ? (unlocked.Count == 1 ? "Accolade unlocked" : "Accolades unlocked") :
                max ? "All accolades unlocked" : "Next accolade";
            string result = earned ? string.Join("  /  ", unlocked.Select(a => a.Name)) :
                max ? $"{points} renown" : $"{next?.Name}   {points}/{Accolades.Required(rank + 1)}";
            var bar = Ui.Well(d, "Faction service", x, y, room, 68);
            if (earned)
                Tip.On(bar, label, () => string.Join("\n\n", unlocked.Select(a => a.Name + "\n" + Tip.RelicText(a))) +
                    $"\n\nSpend {Accolades.Cost} starting {content.Faction.ScrapName} on one relic before choosing your flagship.", Gloss.Relic);
            else if (next != null) Tip.Relic(bar, next);
            var t = bar.transform;
            Ui.Stamp(t, content.Faction.Name, 12, 20, 8, 340, 20, TextAlignmentOptions.Left, Skin.Dim);
            var summary = Ui.Heading(t, $"Rank {rank}  /  +{run.RenownGained} renown", 16, 20, 26, 340, 34, TextAlignmentOptions.Left, Skin.BrassLight);
            Ui.FitHeading(summary, 340);
            float width = room - 404;
            Ui.Stamp(t, label, 12, 384, 8, width, 20, TextAlignmentOptions.Right, earned ? Skin.Good : Skin.Dim);
            var reward = Ui.Heading(t, result, 16, 384, 26, width, 34, TextAlignmentOptions.Right, earned ? Skin.Good : Skin.Text);
            Ui.FitHeading(reward, width);
            return 84;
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
