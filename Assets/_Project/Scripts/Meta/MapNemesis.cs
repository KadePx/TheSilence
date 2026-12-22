using System.Collections.Generic;
using System.Linq;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;

namespace Silence.Meta
{
    /// <summary>The nemesis on the map: the hail before a fight with the hunting commander, their dossier, and the relic shelf.</summary>
    public sealed partial class MapScreen
    {
        static readonly Color ConcordGold = new Color(1f, 0.77f, 0.42f);

        static string Roman(int n) => n <= 1 ? "I" : n == 2 ? "II" : "III";

        /// <summary>What the commander says, chosen by what happened last time.</summary>
        string HailLine(NemesisDef def) => "\"" + RunRules.HailLine(run, def) + "\"";

        /// <summary>One line for the map's info bar and the node tooltip.</summary>
        string NemesisSummary()
        {
            var n = run.Nemesis;
            var def = content.Nemesis(n.Id);
            string s = $"{def.Name}, rank {Roman(n.Rank)}, grudge {n.Grudge}/3. {def.Trait}";
            if (n.Adaptation != "") s += " " + RunRules.AdaptationText(n.Adaptation) + ".";
            return s;
        }

        /// <summary>History, refits and scars: everything known about the commander, as short lines.</summary>
        List<string> Dossier(NemesisDef def)
        {
            var n = run.Nemesis;
            var lines = new List<string> { def.Trait };
            if (n.Meetings == 0) lines.Add("No history. This is the first contact.");
            else
            {
                string last = n.LastOutcome == NemesisOutcome.Standoff ? "held you to a stand-off"
                    : n.LastOutcome == NemesisOutcome.Dodged ? "you slipped past them" : "broke off and jumped clear";
                lines.Add($"Met {n.Meetings} time{(n.Meetings == 1 ? "" : "s")}. Last time: {last}.");
            }
            foreach (string scar in n.Scars) lines.Add("Scar: " + scar + ".");
            if (n.Adaptation != "") lines.Add("Refit: " + RunRules.AdaptationText(n.Adaptation) + ".");
            var quarry = RunRules.Quarry(run);
            if (quarry != null) lines.Add($"Hunted: the {quarry.Name}, which hurt them most. Their guns favour it.");
            lines.Add(n.Rank >= 3
                ? "Rank III: this time the ship fights to the end."
                : $"Breaks off at {content.Config.NemesisFleePercent} percent hull, after the enemy has acted. Take the ship from above that to nothing in one turn to finish it.");
            return lines;
        }

        /// <summary>Play-test and scanner scripts set this to open the hail without its comms intro.</summary>
        public static bool NoHailIntro;

        /// <summary>Which hail has had its intro, so a refused reply redraws the dialog without playing it again.</summary>
        string hailIntroFor = "";
        Coroutine hailIntro;

        /// <summary>What a reply does, in one short line. The whole of it, with every number, is on the button's tip.</summary>
        string ReplyShort(HailReply reply)
        {
            var cfg = content.Config;
            switch (reply.Effect)
            {
                case "edict": return $"Enraged: +{cfg.HailEdictDamage} damage, all at your flagship. More salvage";
                case "fire": return "+1 command on turn 1. Their grudge goes to 3";
                case "taunt": return $"They fight to the end, at +{cfg.HailTauntDamage} damage";
                case "board": return $"{(reply.Approval > 0 ? $"{reply.Approval} approval" : $"{reply.Ordinals} {content.Faction.CrewName}")}: escorts idle for {cfg.HailBoardTurns} turns";
                default: return "No effect";
            }
        }

        static string FleetCount(int craft, int total)
        {
            int ships = total - craft;
            return $"{ships} ship{(ships == 1 ? "" : "s")}" + (craft > 0 ? $" + {craft} craft" : "");
        }

        // A reply can still change weapons and deployment. Only name the confirmed units here.
        static string FleetText(List<EncounterUnit> units) => string.Join("\n", units.GroupBy(u => u.Unit)
            .Select(g => $"{g.Count()} x {UnitLibrary.Get(g.Key).Name}"));

        /// <summary>
        /// The commander's hail: their face, name and rank, the one thing they say, and your replies. History, scars,
        /// refits and the fleet are on hover. It opens as a comms channel (see <see cref="HailIntro"/>).
        /// </summary>
        void ShowHail()
        {
            if (hailIntro != null) StopCoroutine(hailIntro);
            hailIntro = null;
            var n = run.Nemesis;
            var def = content.Nemesis(n.Id);
            var units = RunRules.Roster(run, content, RunRules.NemesisEncounter(run, content));
            const float w = 1400, top = 106, wellS = 272, cx = 336, cw = w - cx - 40;
            var d = OpenDialog(w, 700, 0.8f, doc: true);
            Ui.PopHeader(d, "Incoming hail", def.Name, Skin.Bad, named: true);

            // the comms well: the face, centred, behind scan lines, with the dossier on hover
            var well = Ui.Well(d, "Comms", 40, top, wellS, wellS);
            string face = n.Scars.Count > 0 && ArtLibrary.Instance.Sprite(def.Portrait + "_scarred") != null ? def.Portrait + "_scarred" : def.Portrait;
            var sprite = ArtLibrary.Instance.Sprite(face);
            float pw = sprite != null ? sprite.rect.width * 2f : 0f, ph = sprite != null ? sprite.rect.height * 2f : 0f;
            var portrait = Ui.Art(well.transform, face, Mathf.Round((wellS - pw) / 2f), Mathf.Round((wellS - ph) / 2f), 2f);
            portrait.raycastTarget = false;
            if (!portrait.enabled) Ui.Body(well.transform, "NO SIGNAL", 16, 0, 124, wellS, 20, TextAlignmentOptions.Center, Skin.Faint).raycastTarget = false;
            var scan = Ui.Box(well.transform, "Scan", 0, 0, wellS, wellS);
            for (float sy = 6; sy < wellS - 6; sy += 6) Ui.Fill(scan, "Line", 6, sy, wellS - 12, 2, new Color(0f, 0f, 0f, 0.28f)).raycastTarget = false;
            var noise = Ui.Box(well.transform, "Noise", 0, 0, wellS, wellS);
            for (int i = 0; i < 9; i++) Ui.Fill(noise, "Static", 6, 6, 40, 2, Color.white).raycastTarget = false;
            noise.gameObject.SetActive(false);
            string ship = UnitLibrary.Get(def.Ship).Name;
            string title = def.Title.IndexOf(ship, System.StringComparison.OrdinalIgnoreCase) >= 0 ? def.Title : $"{def.Title}, aboard the {ship}";
            Tip.On(well, def.Name, title + ".\n\n" + string.Join("\n\n", Dossier(def)) + $"\n\nGrudge {n.Grudge}/3.", Gloss.Danger);

            // rank under the face (the word explains itself on hover); the fleet they bring, on hover
            Ui.Stamp(d, $"Rank {Roman(n.Rank)}", 12, 40, top + wellS + 14, wellS, 14, TextAlignmentOptions.Center, Skin.Bad);
            int craft = units.Count(u => UnitLibrary.Get(u.Unit).Kind != UnitKind.Capital);
            var fleet = Ui.Stamp(d, FleetCount(craft, units.Count), 12, 40, top + wellS + 38, wellS, 14, TextAlignmentOptions.Center, Skin.Dim);
            Tip.On(fleet, "Enemy fleet", FleetText(units), Gloss.Danger);

            // what they say, large, in the speech well; measured first so the well is made at its final height
            var said = Ui.Label(d, HailLine(def), Skin.BodyBold, 32, Skin.Hex("ffe0b0"), cx + 24, top + 22, cw - 48, 400, TextAlignmentOptions.TopLeft);
            float speechH = Mathf.Max(140f, Ui.TextHeight(said) + 44);
            var speech = Ui.Well(d, "Speech", cx, top, cw, speechH);
            said.transform.SetParent(speech.transform, true);
            Ui.Place(said.rectTransform, 24, 22, cw - 48, speechH - 30);
            float y = top + speechH + 16;
            if (!string.IsNullOrEmpty(notice))
            {
                Ui.Body(d, notice, 16, cx, y, cw, 20, TextAlignmentOptions.TopLeft, Skin.Warn);
                y += 28;
            }

            // the replies: what you say on the first line, what it does on the second; every number on hover
            var groups = new List<CanvasGroup>();
            for (int i = 0; i < content.HailReplies.Count; i++)
            {
                var reply = content.HailReplies[i];
                string blocked = RunRules.CanReply(run, reply);
                int index = i;
                var b = Ui.Btn(d, "", cx, y, cw, 62, () => Reply(index), sound: ButtonSound.Outcome);
                string does = RunRules.HailEffect(content, reply);
                Tip.On(b.targetGraphic, reply.Tag, () => does + ".\n\n" + Gloss.Legend(does + " commander"), Gloss.Danger);
                b.interactable = blocked == null;
                if (i < 9) Ui.Hotkey(b, UnityEngine.InputSystem.Key.Digit1 + i);
                Ui.Number(b.transform, (i + 1).ToString(), 24, 22, 19, 40, 24, TextAlignmentOptions.Center, blocked == null ? Skin.Brass : Skin.Faint);
                var label = Ui.Label(b.transform, reply.Label, Skin.BodyBold, 16, blocked == null ? Skin.Text : Skin.Dim, 80, 10, cw - 110, 20);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
                string line = $"<color=#c9a24a>{reply.Tag.ToUpperInvariant()}</color>   " + (blocked != null ? $"<color=#d9573f>{Capital(blocked)}</color>" : ReplyShort(reply));
                var what = Ui.Body(b.transform, line, 16, 82, 34, cw - 110, 20, TextAlignmentOptions.TopLeft, Skin.Dim);
                what.textWrappingMode = TextWrappingModes.NoWrap;
                what.overflowMode = TextOverflowModes.Ellipsis;
                groups.Add(b.gameObject.AddComponent<CanvasGroup>());
                y += 68;
            }
            Ui.PopFooter(d, Mathf.Max(y - 6, top + wellS + 58));

            string key = $"{run.Seed}:{run.CurrentNode}:{n.Meetings}";
            if (NoHailIntro || hailIntroFor == key) return;
            hailIntroFor = key;
            hailIntro = StartCoroutine(HailIntro(d, overlay.Find("Dim")?.GetComponent<UnityEngine.UI.Image>(), portrait, noise, said, groups));
        }

        static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>
        /// The hail opens as a comms channel, about a second and a half: the map dims, the frame slides in with a scan
        /// bar across it, the face flickers on through static, the line types out, then the replies come up. Every step
        /// moves in whole layout pixels and alpha steps, never a smooth blur. A click or any key jumps to the end.
        /// Nothing here touches the run: the view only animates what <see cref="ShowHail"/> drew.
        /// </summary>
        System.Collections.IEnumerator HailIntro(RectTransform d, UnityEngine.UI.Image dim, UnityEngine.UI.Image portrait, RectTransform noise, TextMeshProUGUI said, List<CanvasGroup> replies)
        {
            bool skip = false;
            bool Skip()
            {
                if (!skip && Typewriter.AnyPress()) skip = true;
                return skip;
            }
            float Step() => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            float Steps(float k, int n) => Mathf.Ceil(Mathf.Clamp01(k) * n) / n;

            var plate = d.TryGetComponent<CanvasGroup>(out var cg) ? cg : d.gameObject.AddComponent<CanvasGroup>(); // not ??: Unity's missing component is not null
            Vector2 home = d.anchoredPosition;
            float dimTo = dim != null ? dim.color.a : 0f;
            var faceCol = portrait.color;
            var band = Ui.Fill(d, "ScanBar", 8, 8, d.rect.width - 16, 4, Skin.Alpha(Skin.Bad, 0.45f));
            band.raycastTarget = false;
            var bars = new List<UnityEngine.UI.Image>();
            foreach (Transform t in noise) bars.Add(t.GetComponent<UnityEngine.UI.Image>());

            // the first state: nothing showing
            plate.alpha = 0f;
            if (dim != null) dim.color = Skin.Alpha(dim.color, 0f);
            portrait.color = Skin.Alpha(faceCol, 0f);
            said.maxVisibleCharacters = 0;
            // KeyClick checks IsInteractable even when the pointer cannot hit a reply.
            foreach (var g in replies) { g.alpha = 0f; g.interactable = g.blocksRaycasts = false; }
            yield return null; // the click that opened the hail is not a skip

            // 1. the map dims, and the channel opens with two blips
            Sfx.Play("sfx_type", 0.9f, 0f, 0f);
            bool second = false;
            for (float t = 0; t < 0.12f && !Skip(); t += Step())
            {
                if (!second && t > 0.06f) { second = true; Sfx.Play("sfx_type", 0.9f, 0f, 0f); }
                if (dim != null) dim.color = Skin.Alpha(dim.color, dimTo * Steps(t / 0.12f, 4));
                if (d == null) yield break;
                yield return null;
            }

            // 2. the frame slides in from the right, a scan bar running down it
            if (!skip && d != null)
            {
                if (dim != null) dim.color = Skin.Alpha(dim.color, dimTo);
                Sfx.Play("sfx_card", 0.6f);
                for (float t = 0; t < 0.25f && !Skip(); t += Step())
                {
                    if (d == null) yield break;
                    float k = 1f - Mathf.Pow(1f - t / 0.25f, 3f);
                    d.anchoredPosition = new Vector2(home.x + Mathf.Round((1f - k) * 160f), home.y);
                    plate.alpha = Steps(t / 0.25f, 4);
                    Ui.Place(band.rectTransform, 8, Mathf.Round(8 + k * (d.rect.height - 20)), d.rect.width - 16, 4);
                    yield return null;
                }
            }

            // 3. the face flickers on through static
            if (!skip && d != null)
            {
                d.anchoredPosition = home;
                plate.alpha = 1f;
                band.enabled = false;
                noise.gameObject.SetActive(true);
                float[] flicker = { 0.4f, 0f, 0.7f, 0.15f, 1f, 0.55f, 1f };
                foreach (float a in flicker)
                {
                    if (d == null) yield break;
                    if (Skip()) break;
                    portrait.color = Skin.Alpha(faceCol, a);
                    foreach (var bar in bars)
                    {
                        float bw = 8 * UnityEngine.Random.Range(2, 30), by = 2 * UnityEngine.Random.Range(4, 130);
                        Ui.Place(bar.rectTransform, Mathf.Min(8 * UnityEngine.Random.Range(1, 30), 264 - bw), by, bw, 2 * UnityEngine.Random.Range(1, 3));
                        bar.color = new Color(1f, 1f, 1f, a < 1f ? 0.5f : 0.2f);
                    }
                    for (float t = 0; t < 0.045f && !Skip(); t += Step()) yield return null;
                }
                if (d != null) noise.gameObject.SetActive(false);
            }

            // 4. the line types out, quick enough to finish in about two thirds of a second
            if (!skip && d != null)
            {
                portrait.color = faceCol;
                said.ForceMeshUpdate();
                float speed = Mathf.Max(60f, said.textInfo.characterCount / 0.65f);
                yield return Typewriter.Play(said, speed, Skip);
            }

            // 5. the replies come up, one after the other
            if (!skip && d != null)
                for (float t = 0; t < 0.26f && !Skip(); t += Step())
                {
                    if (d == null) yield break;
                    for (int i = 0; i < replies.Count; i++) replies[i].alpha = Steps((t - i * 0.04f) / 0.1f, 3);
                    yield return null;
                }

            // the end state, whether it played out or was skipped
            if (d == null) yield break;
            d.anchoredPosition = home;
            plate.alpha = 1f;
            if (dim != null) dim.color = Skin.Alpha(dim.color, dimTo);
            portrait.color = faceCol;
            noise.gameObject.SetActive(false);
            Destroy(band.gameObject);
            said.maxVisibleCharacters = 99999;
            foreach (var g in replies) { g.alpha = 1f; g.interactable = g.blocksRaycasts = true; }
            hailIntro = null;
        }

        /// <summary>Answer the hail and go straight into the fight.</summary>
        public void Reply(int index)
        {
            string error = RunRules.ChooseHail(run, content, index);
            if (error != null)
            {
                Commit(error);
                return;
            }
            Sfx.Play("sfx_click");
            Game.Save();
            Game.StartBattle();
        }

        // Group only ships with identical visible stats. Two hulls of the same class may carry different guns.
        float FleetRows(RectTransform d, List<(string Unit, OpenShip Ship)> units, float x, float y, float w)
        {
            string Guns(OpenShip s) => string.Join("   ", s.Weapons.Select(g => g.NoDamage ? g.Name
                : s.IsCraft && s.Weapons.Count == 1 ? $"{g.Damage} damage per shot" : $"{g.Name} {g.Damage}"));
            foreach (var group in units.GroupBy(u => (u.Unit, u.Ship.Art, u.Ship.Hull, Guns: Guns(u.Ship))))
            {
                var spec = UnitLibrary.Get(group.Key.Unit);
                var ship = group.First().Ship;
                string title = ship.Rare ? ship.Name : spec.Name;
                var row = Ui.Img(d, "Unit", Skin.Slot, x, y, w, 44, Color.white, true);
                var icon = ArtLibrary.Instance.Sprite("iso_" + ship.Art + "_west") ?? ArtLibrary.Instance.Sprite(spec.Id + "_E");
                if (icon != null)
                {
                    float scale = Mathf.Min(1f, 44f / icon.rect.width, 36f / icon.rect.height);
                    float iw = icon.rect.width * scale, ih = icon.rect.height * scale;
                    Ui.Img(row.transform, "Icon", icon, 8 + (44 - iw) / 2, (44 - ih) / 2, iw, ih);
                }
                var name = Ui.Label(row.transform, $"{group.Count()} x {title.ToUpperInvariant()}", Skin.Stencil, 12, Skin.Text, 60, 14, 245, 18);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.overflowMode = TextOverflowModes.Ellipsis;
                Ui.Label(row.transform, $"Hull {ship.Hull}", Skin.Body, 16, Skin.Good, 310, 13, 78, 20);
                var guns = Ui.Body(row.transform, group.Key.Guns, 16, 390, 13, w - 404, 20, TextAlignmentOptions.TopLeft, Skin.Text);
                guns.textWrappingMode = TextWrappingModes.NoWrap;
                guns.overflowMode = TextOverflowModes.Ellipsis;
                Tip.On(row, title, $"Hull {ship.Hull} each. Base weapon damage before range and defences.\n{group.Key.Guns}", Gloss.Danger);
                y += 48;
            }
            return y;
        }

        /// <summary>Relics held, under the fleet cards. Hovering one shows what it does in the info bar.</summary>
        float RelicShelf(float y)
        {
            if (run.Relics.Count == 0) return y;
            const int perRow = 5;
            int rows = (run.Relics.Count + perRow - 1) / perRow;
            float h = 34 + rows * 54 + 8;
            var card = Ui.Panel(fleetRoot, "Relics", 0, y, FleetW, h);
            Ui.Stamp(card.transform, "Relics", 12, 16, 12, 200, 14, TextAlignmentOptions.Left, Skin.BrassDark);
            for (int i = 0; i < run.Relics.Count; i++)
            {
                var relic = content.Relic(run.Relics[i]);
                var icon = Ui.Art(card.transform, ArtOr(relic.Icon, "icon_relic"), 18 + (i % perRow) * 54, 32 + (i / perRow) * 54, 1f);
                Tip.Relic(icon, relic);
                shelf.Add((icon, fleetRoot.anchoredPosition * new Vector2(1f, -1f) + new Vector2(18 + (i % perRow) * 54 + 24, y + 32 + (i / perRow) * 54 + 24)));
                icon.enabled = !RelicWaiting(i);
                var relay = icon.gameObject.AddComponent<PointerRelay>();
                relay.Enter = () => SetInfo($"<color=#c9a24a>{(relic.Trophy ? "TROPHY" : "RELIC")}</color>  {relic.Name}: {Gloss.Numbers(relic.Text)}");
                relay.Exit = () => SetInfo(DefaultInfo());
            }
            return y + h + 8;
        }
    }
}
