using System.Collections.Generic;
using System.Linq;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>The opening briefing (story, then how the map works) and the choice of relic from an elite's hold.</summary>
    public sealed partial class MapScreen
    {
        /// <summary>Shown once, before the first jump: why you are here, then the four things the map asks of you.</summary>
        void ShowBriefing()
        {
            if (Game.Profile.BriefedFactions?.Contains(run.Faction) != true)
            {
                ShowFullBriefing();
                return;
            }
            var f = content.Faction;
            var d = OpenDialog(960, 340, 0.86f, doc: true);
            Ui.PopHeader(d, f.Name, f.SectorName);
            string next = run.EdictChoices.Count > 0 ? "Choose an Edict, then set your course." : "Choose your entry to the sector.";
            Ui.Body(d, $"Reach the gate ahead of the {f.RivalName} and the {f.ThirdName}. {next}",
                32, 40, 110, 880, 120, TextAlignmentOptions.TopLeft);
            Ui.PopFooter(d, 230, ("Full briefing", ShowFullBriefing), ("Set course", CloseBriefing));
        }

        void ShowFullBriefing()
        {
            var f = content.Faction;
            const float w = 1500, h = 720;
            var d = OpenDialog(w, h, 0.86f, doc: true);
            // Laid out like an event: the picture on the left, the words beside it.
            var well = Ui.Well(d, "ArtWell", 34, 34, 700, 396);
            var art = ArtLibrary.Instance.Sprite("event_marker");
            if (art != null) Ui.Img(well.transform, "Art", art, 6, 6, art.rect.width * 2f, art.rect.height * 2f);
            Ui.Stamp(d, f.Name + " - " + f.SectorName, 12, 760, 34, 700, 14, TextAlignmentOptions.Left, Skin.Brass);
            Ui.Label(d, "The Silence Calls", Skin.Logo, 64, Skin.Hex("eef1f6"), 756, 50, 700, 76, TextAlignmentOptions.Left);
            var text = Ui.Label(d, f.Briefing, Skin.Body, 16, Skin.Text, 760, 140, 580, 300, TextAlignmentOptions.TopLeft);
            text.lineSpacing = 20f;

            text.ForceMeshUpdate();
            float y = Mathf.Max(34 + 396, 140 + Ui.TextHeight(text)) + 32;

            // The rules of the map, one card each: the name on top, what it means right under it.
            Ui.Stamp(d, "How the Reef works", 12, 40, y, 600, 14, TextAlignmentOptions.Left, Skin.Brass);
            y += 24;
            var tips = new[]
            {
                ("Jump", "Click a ringed node to go there. The map only goes forward."),
                ("Race", $"Every jump moves the {f.RivalName} and the {f.ThirdName} along the track at the top. Fall a full node behind the {f.RivalName} and it mines the lanes: {content.Config.MineDamage} hull a ship on normal lanes. Jump lanes bypass mines."),
                ("Hunted", $"The red crosshair is a commander waiting for you. Their ship breaks off at {content.Config.NemesisFleePercent}% hull and comes back a rank higher, refitted against you."),
            };
            // three plain lines, the word and what it means: not three boxes
            float tallest = 0;
            for (int i = 0; i < tips.Length; i++)
            {
                Ui.Heading(d, tips[i].Item1, 16, 40, y + tallest, 150, 24, TextAlignmentOptions.Left, Skin.BrassLight);
                var line = Ui.Body(d, tips[i].Item2, 16, 200, y + tallest + 2, 1000, 40, TextAlignmentOptions.TopLeft, Skin.Text);
                tallest += Mathf.Max(24, Ui.TextHeight(line)) + 12;
            }
            Ui.PopFooter(d, y + tallest, ("Set course", CloseBriefing));
        }

        public void CloseBriefing()
        {
            RunRules.DismissBriefing(run);
            var seen = Game.Profile.BriefedFactions ??= new List<string>();
            if (!seen.Contains(run.Faction))
            {
                seen.Add(run.Faction);
                Game.SaveProfile();
            }
            Commit(null);
        }

        /// <summary>An elite's hold: two relics, take one. It comes before the rest of the salvage.</summary>
        void ShowRelicChoice()
        {
            var offer = run.Reward;
            float w = Mathf.Max(1040, offer.RelicChoices.Count * 490 + 60);
            var d = OpenDialog(w, 540, doc: true, plain: true);
            RewardHeader(d, w, Skin.BrassLight);
            Ui.PopHeader(d, "From their hold", "Choose a relic", named: true);
            Ui.Label(d, "Yours for the rest of the run.", Skin.Body, 16, Skin.Text, 40, 91, w - 80, 24, TextAlignmentOptions.Left);
            float ch = 308 + RelicFitHeight(offer.RelicChoices, null);
            float first = (w - offer.RelicChoices.Count * 490 + 20) / 2;
            for (int i = 0; i < offer.RelicChoices.Count; i++)
            {
                var relic = content.Relic(offer.RelicChoices[i]);
                int index = i;
                var b = Ui.Btn(d, "", first + i * 490, 144, 470, ch, () => PickRelic(index), sound: ButtonSound.Outcome);
                RelicCard(b, relic, "", index);
            }
            Ui.PopFooter(d, 144 + ch);
        }

        static void RewardCaption(Transform card, float width, string name, string text, Color tone)
        {
            var title = Ui.Heading(card, name, 16, 18, 170, width - 36, 40, TextAlignmentOptions.Center, tone);
            Ui.FitHeading(title, width - 36);
            var rules = Ui.Rules(card, text, 32, 22, 214, width - 44, 80, TextAlignmentOptions.Center, Skin.Text);
            if (rules.GetPreferredValues(rules.text, width - 44, 9999).y > 80)
                rules.fontSize = Skin.Snap(Skin.Body, 16);
        }

        void RelicCard(Button b, RelicDef relic, string arms, int index)
        {
            float width = ((RectTransform)b.transform).rect.width;
            bool weapon = !string.IsNullOrEmpty(arms);
            var tone = relic.Cursed ? Skin.Hex("ff857d") : weapon ? Skin.Cyan : Skin.Hex("ffc46a");
            RewardArt.Dial(b, tone, index, relic.Cursed);
            var icon = Ui.Art(b.transform, ArtOr(relic.Icon, "icon_relic"), 0, 0, 2);
            var size = icon.rectTransform.rect.size;
            Ui.Place(icon.rectTransform, Mathf.Round((width - size.x) / 2), Mathf.Round(86 - size.y / 2), size.x, size.y);
            if (relic.Cursed || weapon)
                Ui.Stamp(b.transform, relic.Cursed ? "Cursed" : "+ Weapon", 12, 24, 24, 124, 22, TextAlignmentOptions.Left, tone);
            RewardCaption(b.transform, width, relic.Name, relic.Text, tone);
            RelicFit(b.transform, relic, arms, 20, 302, width - 40);
            Tip.Relic(b.targetGraphic, relic);
        }

        /// <summary>The room under the relic cards for <see cref="RelicFit"/>'s lines: none when no relic on offer has one.</summary>
        float RelicFitHeight(List<string> relics, List<string> arms)
        {
            float most = 0;
            for (int i = 0; i < relics.Count; i++)
            {
                string gun = arms != null && i < arms.Count ? arms[i] : "";
                if (!string.IsNullOrEmpty(gun)) most = Mathf.Max(most, RunRules.RoomForArms(run, content, gun) ? 30 : 54);
                else if (RunRules.ServedBy(run, content, content.Relic(relics[i])) != null) most = Mathf.Max(most, 30);
            }
            return most;
        }

        /// <summary>
        /// Under a relic on offer: what in the fleet it is built for, in brass, or (a gate's temptation) the weapon it
        /// brings, in cyan, and a warning when no ship has a free hardpoint for it.
        /// </summary>
        void RelicFit(Transform card, RelicDef relic, string arms, float x, float y, float w)
        {
            if (!string.IsNullOrEmpty(arms))
            {
                Ui.Stamp(card, "Includes " + RunRules.ArmsLabel(arms), 12, x, y, w, 18, TextAlignmentOptions.Center, Skin.Hex(Gloss.Shield));
                if (!RunRules.RoomForArms(run, content, arms))
                    Ui.Stamp(card, $"No free {Fleet.SizeOf(arms)} hardpoint", 12, x, y + 24, w, 14, TextAlignmentOptions.Center, Skin.Dim);
                return;
            }
            string by = RunRules.ServedBy(run, content, relic);
            if (by != null) Ui.Stamp(card, "Fits your " + by, 12, x, y, w, 14, TextAlignmentOptions.Center, Skin.Brass);
        }

        /// <summary>
        /// Between sectors: the gate is taken, the fleet has been through its yards, and there is one thing to carry
        /// off before the jump. What lies beyond is told here, like an event.
        /// </summary>
        void ShowSectorClear()
        {
            var next = content.Faction.SectorInfo(run.Sector + 1);
            const float w = 1500, h = 810;
            var d = OpenDialog(w, h, 0.86f, doc: true);
            var well = Ui.Well(d, "ArtWell", 34, 34, 700, 396);
            var art = ArtLibrary.Instance.Sprite(next.MapArt) ?? ArtLibrary.Instance.Sprite("event_wrecks");
            if (art != null)
            {
                // The next sector's sky, cropped to the well at its own size.
                var mask = Ui.Box(well.transform, "Mask", 6, 6, 688, 384);
                mask.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
                Ui.Img(mask, "Art", art, 0, 0, art.rect.width, art.rect.height);
            }
            Ui.PopHeader(d, "The gate is yours", next.Name, null, 760, named: true);
            var text = Ui.Label(d, next.Arrival, Skin.Body, 16, Skin.Text, 760, 112, 580, 240, TextAlignmentOptions.TopLeft);
            text.lineSpacing = 20f;
            float ty = 112 + Ui.TextHeight(text) + 16;
            // One colour: this is a single piece of good news, not six rules words.
            var yards = Ui.Label(d, $"In the gate's yards: every hull mended, a lost escort replaced, the wounded back on duty, {content.Faction.CraftName} and {content.Faction.CrewName.ToLowerInvariant()} made up.",
                Skin.Body, 16, Skin.Good, 760, ty, 580, 60, TextAlignmentOptions.TopLeft);
            float y = Mathf.Max(34 + 396, ty + Ui.TextHeight(yards)) + 28;

            if (run.SectorRelics.Count > 0) Ui.Heading(d, "Choose a relic to cross the gate", 16, 40, y, w - 80, 38, TextAlignmentOptions.Left, Skin.BrassLight);
            float ry = y + 48;
            float ch = 308 + RelicFitHeight(run.SectorRelics, run.SectorRelicArms);
            float first = (w - run.SectorRelics.Count * 478 + 14) / 2;
            for (int i = 0; i < run.SectorRelics.Count; i++)
            {
                var relic = content.Relic(run.SectorRelics[i]);
                int index = i;
                var b = Ui.Btn(d, "", first + i * 478, ry, 464, ch, () => NextSector(index), sound: ButtonSound.Outcome);
                RelicCard(b, relic, run.SectorRelicArms != null && i < run.SectorRelicArms.Count ? run.SectorRelicArms[i] : "", index);
            }
            float end = run.SectorRelics.Count > 0 ? ry + ch + 20 : y;
            var note = Ui.Body(d, (run.SectorRelics.Count > 0 ? "" : "No relics recovered. ") + "The race continues. Fleets start at most a node and a half apart.", 16, 40, end, w - 80, 22, TextAlignmentOptions.TopLeft, Skin.Dim);
            end += Ui.TextHeight(note);
            if (run.SectorRelics.Count == 0) Ui.PopFooter(d, end, ("Jump", () => NextSector(-1)));
            else Ui.PopFooter(d, end);
        }

        public void NextSector(int relic)
        {
            string error = RunRules.EnterNextSector(run, content, relic);
            if (error == null) Sfx.Play("sfx_jump");
            Commit(error);
        }

        /// <summary>
        /// A ship has earned Veteran II or III: its crew picks one perk out of three. Shown once the salvage is taken,
        /// before anything else on the map.
        /// </summary>
        void ShowPerkChoice()
        {
            int si = Veterancy.Waiting(run);
            var ship = run.Ships[si];
            var cfg = content.Config;
            int rank = Veterancy.Rank(cfg, ship);
            var offer = ship.PerkChoices;
            const float w = 1220;
            var d = OpenDialog(w, 562, doc: true);
            RewardArt.Sky(d, 26, 22, w - 52, 140, Ui.Tone);
            var badge = ShapeGraphic.Create(d, "Veteran insignia");
            Ui.Place(badge.rectTransform, 40, 30, 104, 134);
            RankBadge.Draw(badge, rank);
            Ui.PopHeader(d, $"Veteran {Veterancy.Numeral(rank)}    /    {ship.Fights} victories", ship.Name, x: 160, named: true);
            ResultCaption(d, $"+{cfg.RankHull} max hull    /    +{cfg.RankDamage} damage per weapon", Skin.Good, 160, 100, 710);
            var sprite = ArtLibrary.Instance.Sprite("iso_" + FieldBattle.HullArt(Fleet.HullOf(content, ship)) + "_east");
            if (sprite != null)
            {
                var window = Ui.Box(d, "Veteran ship", w - 342, 22, 308, 136);
                window.gameObject.AddComponent<RectMask2D>();
                Ui.Img(window, "Art", sprite, 154 - sprite.rect.width, 68 - sprite.rect.height, sprite.rect.width * 2, sprite.rect.height * 2);
            }
            Ui.Heading(d, "Choose a crew perk", 16, 40, 172, w - 80, 42, TextAlignmentOptions.Left, Skin.BrassLight);
            float pw = (w - 80 - (offer.Count - 1) * 20) / offer.Count;
            for (int i = 0; i < offer.Count; i++)
            {
                var perk = Veterancy.Perk(offer[i]);
                int index = i;
                var b = Ui.Btn(d, "", Mathf.Round(40 + i * (pw + 20)), 222, Mathf.Round(pw), 312, () => PickPerk(si, index), sound: ButtonSound.Outcome);
                var ink = perk.Id switch
                {
                    "fleet_footed" => Skin.Hex("85e5b7"),
                    "hardened_shields" => Skin.Cyan,
                    "opening_salvo" => Skin.Hex("ff9975"),
                    _ => Skin.BrassLight
                };
                RewardArt.Dial(b, ink, index);
                RewardArt.Perk(b.transform, perk.Id, pw / 2, ink);
                RewardCaption(b.transform, pw, perk.Name, perk.Text, ink);
            }
            Ui.PopFooter(d, 534);
        }

        public void PickPerk(int ship, int index)
        {
            string error = Veterancy.Choose(run, ship, index);
            if (error == null)
            {
                Sfx.Play("sfx_card");
                promoted.Add(ship);
            }
            Commit(error);
        }

        /// <summary>A ship's rank, what it has earned and what is next, for hover.</summary>
        string VeteranText(ShipState ship)
        {
            var cfg = content.Config;
            int rank = Veterancy.Rank(cfg, ship), next = Veterancy.FightsToNext(cfg, ship);
            string has = rank > 1 ? $"+{(rank - 1) * cfg.RankHull} max hull and +{Veterancy.DamageBonus(cfg, ship)} damage on each weapon from its rank." : "No rank bonus yet.";
            string perks = ship.Perks.Count == 0 ? "" : "\n\n" + string.Join("\n", ship.Perks.Select(id => $"{Veterancy.Perk(id).Name}: {Veterancy.Perk(id).Text}"));
            string toGo = next > 0 ? $"\n\n{next} more won {(next == 1 ? "fight" : "fights")} to Veteran {Veterancy.Numeral(rank + 1)}." : "";
            return $"{ship.Fights} won {(ship.Fights == 1 ? "fight" : "fights")} survived. {has}{perks}{toGo}";
        }

        public void PickRelic(int index)
        {
            string error = RunRules.ChooseRelic(run, content, index);
            if (error == null)
            {
                GuardInput();
                Sfx.Play("sfx_coin", 0.5f);
            }
            Commit(error);
        }
    }
}
