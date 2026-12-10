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
            var f = content.Faction;
            const float w = 1500, h = 720;
            var d = OpenDialog(w, h, 0.86f);
            // Laid out like an event: the picture on the left, the words beside it.
            var well = Ui.Well(d, "ArtWell", 34, 34, 700, 396);
            var art = ArtLibrary.Instance.Sprite("event_marker");
            if (art != null) Ui.Img(well.transform, "Art", art, 6, 6, art.rect.width * 2f, art.rect.height * 2f);
            Ui.Stamp(d, f.Name + " - " + f.SectorName, 12, 760, 34, 700, 14, TextAlignmentOptions.Left, Skin.Brass);
            Ui.Label(d, "The Silence", Skin.Logo, 64, Skin.Hex("eef1f6"), 756, 50, 700, 76, TextAlignmentOptions.Left);
            var text = Ui.Label(d, f.Briefing, Skin.Body, 16, Skin.Text, 760, 140, 700, 300, TextAlignmentOptions.TopLeft);
            text.lineSpacing = 20f;

            text.ForceMeshUpdate();
            float y = Mathf.Max(34 + 396, 140 + Ui.TextHeight(text)) + 32;

            // The rules of the map, one card each: the name on top, what it means right under it.
            Ui.Stamp(d, "How the Reef works", 12, 40, y, 600, 14, TextAlignmentOptions.Left, Skin.Brass);
            y += 24;
            var tips = new[]
            {
                ("Jump", "Click a ringed node to go there. The map only goes forward."),
                ("Race", $"Every jump moves the {f.RivalName} and the {f.ThirdName} along the track at the top. Fall a node behind and they mine the lanes."),
                ("Hunted", "The red crosshair is a commander waiting for you. Their ship breaks off when it is hurt, and comes back knowing how you fight."),
            };
            const float gap = 16f;
            float cw = Mathf.Floor((w - 80 - gap * (tips.Length - 1)) / tips.Length), tallest = 0;
            var cards = new List<Image>();
            for (int i = 0; i < tips.Length; i++)
            {
                var card = Ui.Well(d, "Rule", 40 + i * (cw + gap), y, cw, 100);
                Ui.Heading(card.transform, tips[i].Item1, 16, 20, 14, cw - 40, 36, TextAlignmentOptions.Left, Skin.BrassLight);
                var line = Ui.Body(card.transform, tips[i].Item2, 16, 22, 54, cw - 44, 40, TextAlignmentOptions.TopLeft, Skin.Text);
                tallest = Mathf.Max(tallest, 54 + Ui.TextHeight(line) + 18);
                cards.Add(card);
            }
            foreach (var card in cards) card.rectTransform.sizeDelta = new Vector2(cw, tallest);
            Ui.PopFooter(d, y + tallest, ("Set course", CloseBriefing));
        }

        public void CloseBriefing()
        {
            RunRules.DismissBriefing(run);
            Sfx.Play("sfx_click");
            Commit(null);
        }

        /// <summary>An elite's hold: two relics, take one. It comes before the rest of the salvage.</summary>
        void ShowRelicChoice()
        {
            var offer = run.Reward;
            const float w = 1040, h = 470;
            var d = OpenDialog(w, h);
            Ui.PopHeader(d, "After action", "From their hold");
            Ui.Body(d, "Two things worth carrying, and room for one. A relic changes a rule for the rest of the run.", 16, 40, 100, w - 80, 16, TextAlignmentOptions.TopLeft, Skin.Dim);
            for (int i = 0; i < offer.RelicChoices.Count; i++)
            {
                var relic = content.Relic(offer.RelicChoices[i]);
                int index = i;
                var b = Ui.Btn(d, "", 40 + i * 490, 150, 470, 270, () => PickRelic(index));
                Tip.On(b.targetGraphic, relic.Name, () => relic.Text + "\n\n" + Gloss.Legend(relic.Text + " relic"), Gloss.Relic);
                Ui.Art(b.transform, ArtOr(relic.Icon, "icon_relic"), 187, 22, 2f).raycastTarget = false;
                Ui.Heading(b.transform, relic.Name, 16, 20, 134, 430, 20, TextAlignmentOptions.Center, Skin.Hex("ffc46a"));
                Ui.Body(b.transform, relic.Text, 16, 30, 170, 410, 80, TextAlignmentOptions.Top, Skin.Text);
            }
            Ui.PopFooter(d, 420);
        }

        /// <summary>
        /// Between sectors: the gate is taken, the fleet has been through its yards, and there is one thing to carry
        /// off before the jump. What lies beyond is told here, like an event.
        /// </summary>
        void ShowSectorClear()
        {
            var next = content.Faction.SectorInfo(run.Sector + 1);
            const float w = 1500, h = 810;
            var d = OpenDialog(w, h, 0.86f);
            var well = Ui.Well(d, "ArtWell", 34, 34, 700, 396);
            var art = ArtLibrary.Instance.Sprite(next.MapArt) ?? ArtLibrary.Instance.Sprite("event_wrecks");
            if (art != null)
            {
                // The next sector's sky, cropped to the well at its own size.
                var mask = Ui.Box(well.transform, "Mask", 6, 6, 688, 384);
                mask.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
                Ui.Img(mask, "Art", art, 0, 0, art.rect.width, art.rect.height);
            }
            Ui.PopHeader(d, "The gate is yours", next.Name, null, 760);
            var text = Ui.Label(d, next.Arrival, Skin.Body, 16, Skin.Text, 760, 112, 700, 240, TextAlignmentOptions.TopLeft);
            text.lineSpacing = 20f;
            float ty = 112 + Ui.TextHeight(text) + 16;
            // One colour: this is a single piece of good news, not six rules words.
            var yards = Ui.Label(d, $"In the gate's yards: every hull mended, a lost escort replaced, the wounded back on duty, {content.Faction.CraftName} and {content.Faction.CrewName.ToLowerInvariant()} made up.",
                Skin.Body, 16, Skin.Good, 760, ty, 700, 60, TextAlignmentOptions.TopLeft);
            float y = Mathf.Max(34 + 396, ty + Ui.TextHeight(yards)) + 28;

            if (run.SectorRelics.Count > 0) Ui.Stamp(d, "From the wreck of the gate fleet - take one", 12, 40, y, 800, 14, TextAlignmentOptions.Left, Skin.Brass);
            float ry = y + 26;
            for (int i = 0; i < run.SectorRelics.Count; i++)
            {
                var relic = content.Relic(run.SectorRelics[i]);
                int index = i;
                var b = Ui.Btn(d, "", 40 + i * 478, ry, 464, 250, () => NextSector(index));
                Tip.On(b.targetGraphic, relic.Name, () => relic.Text + "\n\n" + Gloss.Legend(relic.Text + " relic"), Gloss.Relic);
                Ui.Art(b.transform, ArtOr(relic.Icon, "icon_relic"), 184, 18, 2f).raycastTarget = false;
                Ui.Heading(b.transform, relic.Name, 16, 20, 126, 424, 20, TextAlignmentOptions.Center, Skin.Hex("ffc46a"));
                Ui.Body(b.transform, relic.Text, 16, 30, 160, 404, 80, TextAlignmentOptions.Top, Skin.Text);
            }
            float end = run.SectorRelics.Count > 0 ? ry + 250 + 20 : y;
            var note = Ui.Body(d, (run.SectorRelics.Count > 0 ? "Choosing one takes the fleet through the gate." : "Nothing in the wreck is worth taking.") + " The race carries over: nobody starts more than a node and a half apart.", 16, 40, end, w - 80, 16, TextAlignmentOptions.TopLeft, Skin.Dim);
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
            const float w = 1040;
            var d = OpenDialog(w, 470);
            Ui.PopHeader(d, $"Veteran {Veterancy.Numeral(rank)}", $"The {ship.Name}");
            Ui.Body(d, $"{ship.Fights} won fights behind her: +{cfg.RankHull} max hull, +{cfg.RankDamage} damage on each of her weapons. Her crew has learned one more thing. Pick a perk.",
                16, 40, 100, w - 80, 40, TextAlignmentOptions.TopLeft, Skin.Dim);
            float pw = (w - 80 - (offer.Count - 1) * 20) / offer.Count;
            for (int i = 0; i < offer.Count; i++)
            {
                var perk = Veterancy.Perk(offer[i]);
                int index = i;
                var b = Ui.Btn(d, "", 40 + i * (pw + 20), 160, pw, 230, () => PickPerk(si, index));
                Ui.Stamp(b.transform, "Perk", 12, 20, 20, pw - 40, 14, TextAlignmentOptions.Left, Skin.BrassLight).raycastTarget = false;
                Ui.Heading(b.transform, perk.Name, 16, 20, 50, pw - 40, 20, TextAlignmentOptions.Left, Skin.Hex(Gloss.Command)).raycastTarget = false;
                Ui.Body(b.transform, perk.Text, 16, 20, 90, pw - 40, 120, TextAlignmentOptions.TopLeft, Skin.Text).raycastTarget = false;
            }
            Ui.PopFooter(d, 390);
        }

        public void PickPerk(int ship, int index)
        {
            string error = Veterancy.Choose(run, ship, index);
            if (error == null) Sfx.Play("sfx_card");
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
            if (error == null) Sfx.Play("sfx_coin");
            Commit(error);
        }
    }
}
