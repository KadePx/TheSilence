using System.Linq;
using Silence.Core.Run;
using Silence.Core.Open;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>Main menu over the title key art: continue a saved run, start a seeded run, or play a skirmish.</summary>
    public sealed class MenuScreen : MonoBehaviour
    {
        RectTransform root;
        TextMeshProUGUI seedText, message;
        string seed = "";
        bool seedFocused, starting;
        long? completedSeed;
        // earned since the picker was last open; each keeps its tag until it is equipped or the menu closes
        readonly System.Collections.Generic.HashSet<string> newAccolades = new System.Collections.Generic.HashSet<string>();
        Image seedWell;
        Color seedBase;

        void Awake()
        {
            var cam = Camera.main;
            if (cam != null) cam.backgroundColor = Skin.Ink;
            Ui.SetTone("");
            var canvas = Ui.Canvas("Menu");
            canvas.transform.SetParent(transform, false);
            root = Ui.Root(canvas);
            root.gameObject.AddComponent<ChoiceAudio>();
            Ui.Backdrop(root, "title_keyart");
            // the key art has fleets in it, which mirrored look wrong: the bars show bare space instead
            PixelScaler.Dress(ArtLibrary.Instance.Sprite("starmap_bg_sector1"), 3f, new Color(0.72f, 0.72f, 0.8f));
            Ui.Fill(root, "Shade", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.28f));

            var logo = Ui.Label(root, "The Silence Calls", Skin.Logo, 168, Skin.Hex("eef1f6"), 0, 96, Ui.RefW, 190, TextAlignmentOptions.Center);
            logo.fontMaterial.EnableKeyword("UNDERLAY_ON");
            logo.fontMaterial.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.9f));
            logo.fontMaterial.SetFloat("_UnderlayOffsetY", -0.6f);
            logo.fontMaterial.SetFloat("_UnderlaySoftness", 0.25f);
            Ui.Stamp(root, "It was broadcast to everyone at once", 24, 0, 300, Ui.RefW, 28, TextAlignmentOptions.Center, Skin.Brass);

            Music.Play("music_menu");
            // No box: the gate in the key art has the middle of the screen. Everything is one column bottom left, one
            // width: the two ways into a run large (the one the player most likely wants filled), the seed under New run,
            // which is what it changes, then the rest as a two-by-two block of equal buttons.
            const float mx = 120f, cw = 460f, gap = 10f;
            float y = 690;
            completedSeed = Game.CompletedSeed();
            var cont = Ui.Btn(root, completedSeed.HasValue ? "View ending" : "Continue run", mx, y, cw, 64, OnContinue, 34, ButtonSound.Choice);
            cont.interactable = Game.HasSave;
            y += 64 + gap;
            var fresh = Ui.Btn(root, "New run", mx, y, cw, 64, OnNewRun, 34, ButtonSound.Choice);
            Ui.Primary(Game.HasSave && !completedSeed.HasValue ? cont : fresh);
            y += 64 + 12;

            // the details of the seed are on hover
            var seedRow = Ui.Box(root, "Seed", mx, y, cw, 34);
            Ui.Stamp(seedRow, "Seed", 12, 8, 10, 60, 14, TextAlignmentOptions.Left, Skin.Dim);
            y += 34 + 18;

            float bw = (cw - gap) / 2f;
            var rest = new (string label, System.Action act, string tip)[]
            {
                ("Practice", () => { BattleLauncher.Clear(); SceneManager.LoadScene(Game.BattleScene); },
                    "A practice battle on its own. It does not touch your run."),
                ("Fleet log", ShowFleetLog, "Every ship you have met, by faction."),
                ("Settings", ShowSettings, null), ("Quit", Quit, null),
            };
            for (int i = 0; i < rest.Length; i++)
            {
                var b = Ui.Btn(root, rest[i].label, mx + (i % 2) * (bw + gap), y + (i / 2) * (44 + gap), bw, 44, rest[i].act, 16);
                if (rest[i].tip != null) Tip.On(b.targetGraphic, rest[i].label, rest[i].tip);
            }
            y += 2 * 44 + gap + 12;
            message = Ui.Body(root, "", 16, mx, y, 760, 40, TextAlignmentOptions.TopLeft, Skin.Dim);

            seedWell = Ui.Well(seedRow, "SeedWell", 70, 0, cw - 70 - 110, 34);
            seedWell.raycastTarget = true;
            seedBase = seedWell.color;
            var relay = seedWell.gameObject.AddComponent<PointerRelay>();
            relay.Click = _ => { seedFocused = true; ShowSeed(); };
            Tip.On(seedWell, "Seed", "Click to type a seed. Unlocks and starter choices can change the deal.");
            seedText = Ui.Number(seedRow, "", 24, 82, 4, cw - 70 - 110 - 24, 28, TextAlignmentOptions.Left, Skin.Dim);
            Ui.Btn(seedRow, "New seed", cw - 100, 0, 100, 34, () => { seed = Game.RandomSeed().ToString(); ShowSeed(); }, 12); // a small key takes the small size

            Ui.Stamp(root, "Alpha build - milestone M3", 12, 20, Ui.RefH - 30, 600, 18, TextAlignmentOptions.Left, Skin.Faint);
            var replay = Game.TakeReplay(completedSeed);
            seed = (replay?.fresh ?? Game.RandomSeed()).ToString();
            ShowSeed();
            if (replay.HasValue) ShowFactionPicker(replay.Value.fresh, replay);
            // straight after the studio mark: the menu comes up out of black
            if (BootScreen.FadeInNext) { BootScreen.FadeInNext = false; FadeFromBlack.On(root, 0.9f); }
        }

        void OnEnable()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnText;
        }

        void OnDisable()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnText;
        }

        void OnText(char ch)
        {
            if (!seedFocused) return;
            if (ch == '\b') { if (seed.Length > 0) seed = seed.Substring(0, seed.Length - 1); }
            else if (char.IsDigit(ch) && seed.Length < 9) seed += ch;
            else if (ch == '\r' || ch == '\n') seedFocused = false;
            ShowSeed();
        }

        void ShowSeed()
        {
            seedText.text = seed + (seedFocused ? "<color=#c9a24a>_</color>" : "");
            seedWell.color = seedFocused ? seedBase * new Color(1.6f, 1.5f, 1.2f, 1f) : seedBase;
        }

        void OnContinue()
        {
            string error = Game.Continue();
            if (error != null) message.text = $"<color=#d9573f>{error}</color>";
        }

        public const string TutorialSeenKey = "silence_tutorial_seen";
        bool confirmedOverwrite;

        void OnNewRun()
        {
            if (Game.HasSave && !completedSeed.HasValue && !confirmedOverwrite)
            {
                confirmedOverwrite = true;
                message.text = "<color=#f0a040>A run is in progress. Press New run again to abandon it and start over.</color>";
                return;
            }
            if (!long.TryParse(seed, out long value) || seed.Length == 0) value = Game.RandomSeed();
            confirmedOverwrite = false;
            message.text = "";
            seedFocused = false;
            ShowSeed();
            ShowFactionPicker(value);
        }

        /// <summary>Which fleet to take out: one large button per playable faction, with its flagship and what sets it apart.</summary>
        void ShowFactionPicker(long seedValue, (long fresh, long previous)? replay = null)
        {
            var shade = Ui.Fill(root, "PickerShade", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.8f));
            shade.raycastTarget = true;
            const float w = 1800;
            float h = replay.HasValue ? 884 : 800;
            var d = Ui.Plate(shade.transform, "Picker", (Ui.RefW - w) / 2f, (Ui.RefH - h) / 2f, w, h).rectTransform;
            Ui.PopHeader(d, $"New run - seed {seedValue}", "Choose your fleet", closable: true);
            Ui.PopClose(d, "Back", () => Destroy(shade.gameObject));
            if (replay.HasValue)
            {
                // The request was consumed in Awake. Back discards these local choices.
                bool previous = seedValue == replay.Value.previous;
                long other = previous ? replay.Value.fresh : replay.Value.previous;
                string label = previous ? "Use fresh seed" : "Use previous seed";
                Ui.Btn(d, label, 40, 788, 390, 56, () =>
                {
                    Destroy(shade.gameObject);
                    ShowFactionPicker(other, replay);
                }, 26);
                Ui.Label(d, $"Selected seed {seedValue}    /    Unlocks and starter choices can change the deal.",
                    Skin.Body, 32, Skin.Text, 456, 788, w - 496, 56, TextAlignmentOptions.Left);
            }
            float x = 40;
            foreach (string id in ContentLoader.Factions)
            {
                var content = ContentLoader.Load(id);
                var f = content.Faction;
                string faction = id;
                // the Chorus answers once a run has reached the second sector
                bool locked = id == ContentLoader.Chorus && !Unlocks.ChorusOpen(Game.Profile);
                var b = Ui.Btn(d, "", x, 120, 570, 640, () => ShowStarterPicker(seedValue, faction, 0), sound: ButtonSound.Choice);
                b.interactable = !locked;
                // each fleet's card is framed in its own colour, the one its whole run will wear
                var tone = locked ? Skin.Faint : Ui.ToneOf(id);
                Ui.Strip(b.targetGraphic as Image, tone);
                if (!Ui.KitOn)
                {
                    var rim = b.transform.Find("Edge")?.GetComponent<Image>();
                    if (rim != null) rim.color = Skin.Alpha(tone, 0.8f);
                }
                var flag = Silence.Core.Battle.UnitLibrary.Get(f.FlagshipUnit);
                var escort = Silence.Core.Battle.UnitLibrary.Get(f.EscortUnit);
                // The fleet's picture fills the top of the card, its flagship flying across it; without the picture,
                // the flagship alone at twice size on a well.
                var sprite = (id == ContentLoader.Chorus ? ArtLibrary.Instance.Sprite("iso_" + flag.Id + "_east") : null)
                    ?? ArtLibrary.Instance.Sprite(flag.Id + "_E128") ?? ArtLibrary.Instance.Sprite(flag.Id + "_E") ?? ArtLibrary.Instance.Sprite("iso_" + flag.Id + "_east");
                var picture = ArtLibrary.Instance.Sprite("faction_" + id);
                var card = b.gameObject.AddComponent<FactionCard>();
                card.Tone = tone;
                card.Locked = locked;
                if (picture != null)
                {
                    const float AW = 542, AH = 302;
                    var frame = Ui.Box(b.transform, "Picture", 14, 14, AW, AH);
                    frame.gameObject.AddComponent<RectMask2D>();
                    var art = Ui.Img(frame, "Art", picture, 0, 0, AW, AH);
                    art.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    art.rectTransform.anchoredPosition = new Vector2(AW / 2f, -AH / 2f);
                    if (locked) art.color = new Color(0.16f, 0.17f, 0.2f, 1f);
                    card.Art = art.rectTransform;
                    // a line of the fleet's colour under the picture, where it meets the text
                    Ui.Fill(b.transform, "Sill", 14, 14 + AH, AW, 2, Skin.Alpha(tone, 0.8f));
                }
                else
                {
                    var well = Ui.Well(b.transform, "Ship", 24, 24, 522, 290);
                    well.raycastTarget = false;
                    if (sprite != null)
                    {
                        float sw = sprite.rect.width * 2f, sh = sprite.rect.height * 2f;
                        var img = Ui.Img(well.transform, "Art", sprite, Mathf.Round((522 - sw) / 2f), Mathf.Round((290 - sh) / 2f), sw, sh);
                        img.raycastTarget = false;
                        if (locked) img.color = new Color(0.2f, 0.22f, 0.26f, 1f);
                    }
                }
                Ui.Label(b.transform, f.Name, Skin.Logo, 32, tone, 24, 326, 522, 44, TextAlignmentOptions.Left);
                if (!locked)
                {
                    int rank = Accolades.Rank(Game.Profile.Renown(id));
                    Ui.Stamp(b.transform, $"Rank {rank}", 16, 392, 328, 150, 40, TextAlignmentOptions.Right, tone);
                }
                Ui.Stamp(b.transform, $"{flag.Name} - hull {flag.Hull}, speed {flag.MaxSpeed}   /   {escort.Name} - hull {escort.Hull}", 12, 26, 374, 520, 14, TextAlignmentOptions.Left, Skin.Brass);
                Ui.Body(b.transform, f.Blurb, 16, 26, 402, 518, 120, TextAlignmentOptions.TopLeft, Skin.Text);
                var cfg = content.Config;
                string fit = string.Join(", ", cfg.StarterModules.ConvertAll(m => content.Module(m).Name));
                Ui.Body(b.transform, "Fitted: " + fit, 16, 26, 500, 518, 40, TextAlignmentOptions.TopLeft, Skin.Dim);
                Ui.Stamp(b.transform, $"{cfg.StartOrdinals} {f.CrewName}   /   {cfg.StartDarts} {f.CraftName}   /   {content.Rewards.Count} abilities to find" + (f.HasCouncil ? "   /   Council" : ""), 12, 26, 548, 518, 14, TextAlignmentOptions.Left, Skin.Brass);
                // the way in, said out loud: the whole card is the button
                Ui.Fill(b.transform, "Rule", 24, 584, 522, 1, Skin.Alpha(tone, 0.35f));
                // lights up in the fleet's colour under the pointer
                card.Face = Ui.Fill(b.transform, "Call", 24, 590, 522, 34, Skin.Alpha(tone, 0f));
                card.Call = Ui.Heading(b.transform, locked ? "Locked - reach Sector 2 to hear it" : "Take command", 16, 24, 596, 522, 24, TextAlignmentOptions.Center, locked ? Skin.Bad : tone);
                x += 590;
            }
        }

        /// <summary>
        /// The flagship to take: three starter capitals dealt from those the profile has open, one deal again per run,
        /// and the locked ones below with what opens each.
        /// </summary>
        // Show the signature maneuver only. Secondary weapons remain in the fitted list.
        static void StarterGuide(RectTransform well, Transform card, RunContent content, HullDef hull, System.Collections.Generic.List<string> fit)
        {
            int reach = content.Config.SynapseReach;
            (string item, string title, string tip) = hull.Id switch
            {
                "edict" => ("plasma_battery", "Broadsides", "Keep the enemy on your flank."),
                "sentence" => ("lance_volley", "Bow lance", "Point the bow at your target."),
                "penance" => ("cluster_torpedo", "Cluster torpedo", "Fire into a group. Keep allies clear."),
                "ninth_sentence" => ("lance_volley", "Bow lance", "Line up the bow before closing."),
                "long_promise" => ("launch_wing", "Flight decks", "Launch gunships before closing."),
                "quorum" => ("ring_shield", "Ring shield", "Raise shields before taking fire."),
                "free_trader" => ("plasma_projector", "Plasma projector", "Close in and set their hulls alight."),
                "common_cause" => ("ring_barrage", "Ring barrage", "Bring targets ahead or abeam."),
                "first_cantor" when reach > 0 => ("", "Synapse", $"Keep the brood within {reach} spans."),
                "dirge_cantor" => ("acid_maw", "Acid maws", "Close bow first to bite into armor."),
                "brood_cantor" => ("mote_bud", "Mote swarm", "Send the motes ahead of the brood."),
                "long_cantor" => ("bile_lance", "Bile lance", "Face the target and keep your distance."),
                _ => ("", "", "")
            };
            if (title == "" || (item != "" && !fit.Contains(item))) return;
            var ability = item == "" ? null : FieldBattle.Version(Silence.Core.Battle.PaperCards.Get(item));
            var ink = content.Faction.Id == ContentLoader.Ascendancy ? Skin.Hex("f8c76a") : Ui.ToneOf(content.Faction.Id);
            Ui.Fill(card, "Rule", 24, 559, 404, 2, Skin.Alpha(ink, 0.52f));
            Ui.Heading(card, title, 16, 24, 563, 404, 36, TextAlignmentOptions.Center, ink);
            Ui.Label(card, tip, Skin.Body, 16, Skin.Text, 24, 599, 404, 24, TextAlignmentOptions.Center);

            var g = ShapeGraphic.Create(well, "Signature");
            Ui.Place(g.rectTransform, 0, 0, well.rect.width, well.rect.height);
            var center = new Vector2(well.rect.width / 2, well.rect.height / 2);
            Vector2 Point(int degrees, float radius = 1) => center + new Vector2(
                186 * radius * Mathf.Cos(degrees * Mathf.Deg2Rad), 112 * radius * Mathf.Sin(degrees * Mathf.Deg2Rad));
            var tick = Skin.Hex("769ab7", 0.55f);
            for (int a = 0; a < 360; a += 5)
            {
                for (int ring = 1; ring <= 3; ring++)
                    g.Line(Point(a, ring / 3f), Point(a + 5, ring / 3f), 1, Skin.Alpha(tick, 0.32f));
                if (a % 10 == 0) g.Line(Point(a, 1.02f), Point(a, a % 30 == 0 ? 1.09f : 1.05f), 2, tick);
            }
            void Sector(int start, int end)
            {
                bool all = end - start == 360;
                for (int a = start; a < end; a += 5)
                {
                    g.Tri(center, Point(a), Point(a + 5), Skin.Alpha(ink, all ? 0.09f : 0.19f));
                    g.Line(Point(a), Point(a + 5), 3, ink);
                }
                if (all) return;
                g.Line(center, Point(start), 2, ink);
                g.Line(center, Point(end), 2, ink);
            }
            var gun = ability?.Weapon;
            if (ability?.Kind == OpenKind.Launch)
            {
                for (int i = 0; i < ability.Amount; i++)
                {
                    var p = Point(i % 2 == 0 ? -52 : 52, 0.9f - (i / 2) * 0.22f);
                    g.Dashed(p - new Vector2(106, 0), p, 2, ink);
                    g.Tri(p + new Vector2(14, 0), p + new Vector2(-6, -8), p + new Vector2(-6, 8), ink);
                }
            }
            else if (gun == null || gun.Missile)
            {
                Sector(0, 360);
                if (ability == null) // The Cantor links nearby organisms.
                    foreach (int a in new[] { 55, 125, 235, 305 })
                    {
                        var p = Point(a, 0.83f);
                        g.Line(center, p, 2, ink);
                        g.Rect(p.x - 5, p.y - 5, 10, 10, ink);
                    }
            }
            else
            {
                if (gun.Fore) Sector(-30, 30);
                if (gun.Sides) { Sector(30, 150); Sector(210, 330); }
                if (gun.Aft) Sector(150, 210);
            }
        }

        // Change only the selection markers. Highlighting an accolade never deals new ships or writes the run's save;
        // the profile is written once, to remember which accolades have had their first showing.
        void ShowAccolades(RectTransform d, RunContent c, Profile profile, string selected, System.Action<string> pick)
        {
            int points = profile.Renown(c.Faction.Id), rank = Accolades.Rank(points);
            int supplies = c.Config.StartScrap;
            string currency = c.Faction.ScrapName;
            var tone = Ui.ToneOf(c.Faction.Id);
            var fresh = Accolades.Fresh(c, profile);
            if (fresh.Count > 0)
            {
                foreach (var relic in fresh) newAccolades.Add(relic.Id);
                Accolades.MarkSeen(profile, fresh);
                Game.SaveProfile();
            }

            // the same badge and bar the last run's results ended on
            var service = Ui.Fill(d, "Faction service", 700, 22, 556, 68, Color.clear);
            service.raycastTarget = true;
            Tip.On(service, "Renown", "Earn 1 renown per sector reached and 1 more for victory. Each new rank opens another accolade.");
            var badge = ShapeGraphic.Create(service.transform, "Commission");
            Ui.Place(badge.rectTransform, 0, 0, 64, 68);
            RankBadge.Draw(badge, rank, 0.6f, new Vector2(0, -4));
            Ui.Heading(service.transform, $"Rank {rank}", 16, 72, 4, 180, 36, TextAlignmentOptions.Left, Skin.BrassLight);
            Ui.Label(service.transform, RankBadge.Progress(points), Skin.Body, 16, Skin.Text, 252, 10, 300, 28, TextAlignmentOptions.Right);
            RankBadge.Bar(service.transform, 72, 46, 484, 12, points, points);
            Ui.Stamp(d, "Accolades", 16, 46, 96, 194, 32, TextAlignmentOptions.Left, Skin.BrassLight);
            Ui.Label(d, $"Keep your supplies or spend {Accolades.Cost} {currency} on one starting relic.",
                Skin.Body, 16, Skin.Text, 224, 96, 896, 32, TextAlignmentOptions.Left);
            var balance = Ui.Label(d, "", Skin.Body, 16, Skin.BrassLight, 1120, 96, 334, 32, TextAlignmentOptions.Right);

            var marks = new GameObject[Accolades.MaxRank];
            var tags = new GameObject[Accolades.MaxRank];
            int equipped = -1;
            EquipmentMotion latch = null;
            void Equip(int slot, string id)
            {
                if (slot == equipped)
                {
                    Sfx.Play("sfx_click");
                    return;
                }
                // a relic locks into its mount; going back to standard issue puts it away in the hold
                Sfx.Play(slot == 0 ? "sfx_ui_stow" : "sfx_ui_fit", vary: 0.02f);
                if (latch != null) Destroy(latch.gameObject);
                latch = EquipmentMotion.Mount((RectTransform)marks[slot].transform.parent, slot == 0);
                newAccolades.Remove(id);
                if (tags[slot] != null) Destroy(tags[slot]);
                Select(slot, id);
            }
            void Select(int slot, string id)
            {
                equipped = slot;
                for (int i = 0; i < marks.Length; i++) marks[i]?.SetActive(i == slot);
                balance.text = $"Launch with {supplies - (slot == 0 ? 0 : Accolades.Cost)} {currency}";
                pick(id);
            }

            int initial = 0;
            for (int i = 0; i < marks.Length; i++)
            {
                int slot = i;
                var relic = Accolades.AtRank(c, i + 1);
                if (i != 0 && relic == null) continue;
                string id = relic?.Id ?? "";
                bool ready = i == 0 || (rank >= i + 1 && supplies >= Accolades.Cost);
                if (ready && selected == id) initial = i;
                const float width = 342;
                var b = Ui.Btn(d, "", 44 + i * 356, 136, width, 96, () => Equip(slot, id), sound: ButtonSound.Outcome);
                b.name = "Accolade " + (relic?.Id ?? "standard");
                b.interactable = ready;
                var t = b.transform;
                if (rank < i + 1) RankBadge.Sealed(t, i + 1, tone);
                else
                {
                    var icon = Ui.Art(t, relic?.Icon ?? "res_" + currency.ToLowerInvariant(), 14, 24);
                    if (icon.enabled)
                    {
                        var size = icon.rectTransform.rect.size;
                        Ui.Place(icon.rectTransform, Mathf.Round(38 - size.x / 2), Mathf.Round(48 - size.y / 2), size.x, size.y);
                        icon.color = ready ? Color.white : Skin.Dim;
                    }
                }
                string status = ready ? (i == 0 ? "No relic" : $"Rank {i + 1}") : $"Rank {i + 1}   /   {Accolades.Required(i + 1)} renown";
                Ui.Label(t, status, Skin.Body, 16, Skin.Dim, 70, 10, 260, 22, TextAlignmentOptions.Left);
                var name = Ui.Heading(t, relic?.Name ?? "Standard issue", 16, 70, 32, 260, 30, TextAlignmentOptions.Left, ready ? Skin.BrassLight : Skin.Dim);
                Ui.FitHeading(name, 260);
                Ui.Label(t, relic?.AccoladeHint ?? $"Keep all {supplies} {currency}", Skin.Body, 16, ready ? Skin.Text : Skin.Dim,
                    70, 62, 262, 24, TextAlignmentOptions.Left);
                if (relic != null) Tip.Relic(b.targetGraphic, relic);
                if (newAccolades.Contains(id))
                {
                    var tag = Ui.Fill(t, "New", 256, 10, 72, 22, Skin.BrassLight);
                    Ui.Stamp(tag.transform, "New", 12, 0, 0, 72, 22, TextAlignmentOptions.Center, Skin.Ink);
                    tags[i] = tag.gameObject;
                }
                int order = fresh.FindIndex(r => r.Id == id);
                if (order >= 0) Shimmer.Play((RectTransform)t, 0.25f + 0.16f * order);
                var mark = Ui.Box(t, "Equipped", 0, 0, width, 96);
                marks[i] = mark.gameObject;
                Ui.Fill(mark, "Tint", 8, 8, width - 16, 80, Skin.Alpha(tone, 0.08f));
                Ui.Fill(mark, "Rail", 4, 8, 4, 80, tone);
                Ui.Fill(mark, "Rule", 8, 90, width - 16, 2, tone);
                Ui.Fill(mark, "Tag", 220, 10, 108, 22, tone);
                Ui.Stamp(mark, "Selected", 12, 220, 10, 108, 22, TextAlignmentOptions.Center, Skin.Ink);
            }
            Select(initial, initial == 0 ? "" : selected);
        }

        void ShowStarterPicker(long seedValue, string faction, int reroll, string accolade = "")
        {
            var content = ContentLoader.Load(faction);
            var profile = Game.Profile;
            var shade = Ui.Fill(root, "StarterShade", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.85f));
            shade.raycastTarget = true;
            const float w = 1500, h = 960;
            var d = Ui.Plate(shade.transform, "Starters", (Ui.RefW - w) / 2f, (Ui.RefH - h) / 2f, w, h).rectTransform;
            Ui.PopHeader(d, $"{content.Faction.Name} - seed {seedValue}", "Choose a flagship to launch", closable: true);
            Ui.PopClose(d, "Back", () => Destroy(shade.gameObject));
            ShowAccolades(d, content, profile, accolade, id => accolade = id);
            const float shipsY = 248;
            var dealt = Unlocks.Deal(content, profile, seedValue, reroll);
            float bw = 452, gap = 18, x0 = (w - (dealt.Count * bw + (dealt.Count - 1) * gap)) / 2f;
            for (int i = 0; i < dealt.Count; i++)
            {
                var hull = dealt[i];
                string id = hull.Id;
                EngineArt engines = null;
                string art = FieldBattle.HullArt(hull);
                var burn = faction == ContentLoader.Concord ? Skin.Hex("fbca61") : faction == ContentLoader.Chorus ? Skin.Hex("35d6c0") : Skin.Hex("1ee9ff");
                var b = Ui.Btn(d, "", x0 + i * (bw + gap), shipsY, bw, 640, () =>
                {
                    if (starting) return;
                    starting = true;
                    // Until this choice the previous save is still available, even after Back.
                    FleetLaunch.Play(shade.rectTransform, d, engines, burn, () => Game.NewRun(seedValue, faction, id, accolade));
                }, sound: ButtonSound.Choice);
                var spec = Silence.Core.Battle.UnitLibrary.Get(hull.Unit);
                var well = Ui.Well(b.transform, "Ship", 20, 20, bw - 40, 290);
                well.raycastTarget = false;
                var fit = hull.Fit.Where(Fleet.IsItem).ToList();
                if (fit.Count == 0)
                    fit = content.Config.StarterModules.SelectMany(m => content.Module(m).Cards).Where(Fleet.IsItem).Distinct().ToList();
                StarterGuide(well.rectTransform, b.transform, content, hull, fit);
                var sprite = ArtLibrary.Instance.Sprite("iso_" + art + "_east");
                if (sprite != null)
                {
                    float k = sprite.rect.width * 2f <= bw - 60 && sprite.rect.height * 2f <= 280 ? 2f : 1f;
                    float sw = sprite.rect.width * k, sh = sprite.rect.height * k;
                    engines = EngineArt.Create(well.transform, sprite, art, Mathf.Round((bw - 40 - sw) / 2f), Mathf.Round((290 - sh) / 2f), k, burn);
                    // the engines light once the pointer settles on the card, on the same count as its tick
                    ChoiceAudio.OnDwell(b, engines.Ignite);
                    // a launch stops the card answering, which also reads as the pointer leaving it
                    b.gameObject.AddComponent<PointerRelay>().Exit = () => { if (!starting) engines.Quench(); };
                }
                string name = string.IsNullOrEmpty(hull.ShipName) ? hull.Name : hull.ShipName;
                var shipName = Ui.Label(b.transform, name, Skin.Logo, 32, Ui.ToneOf(faction), 22, 312, bw - 44, 44, TextAlignmentOptions.Left);
                if (shipName.preferredWidth > bw - 44)
                {
                    shipName.font = Skin.ForScreen(Skin.Body);
                    shipName.fontSize = 32;
                }
                Ui.Stamp(b.transform, $"{hull.Class} - {hull.Name}", 12, 24, 358, bw - 48, 14, TextAlignmentOptions.Left, Skin.Brass).raycastTarget = false;
                Ui.Stamp(b.transform, $"Hull {spec.Hull}   Speed {(hull.Speed > 0 ? hull.Speed : spec.MaxSpeed * 2)}   Hardpoints {string.Join(" ", hull.Hardpoints)}" + (hull.Alone ? "   Starts alone" : ""), 12, 24, 380, bw - 48, 14, TextAlignmentOptions.Left, Skin.Dim).raycastTarget = false;
                Ui.Body(b.transform, hull.Text, 16, 24, 406, bw - 48, 62, TextAlignmentOptions.TopLeft, Skin.Text).raycastTarget = false;
                var arms = fit.Select(c => FieldBattle.Version(Silence.Core.Battle.PaperCards.Get(c)).Name);
                Ui.Stamp(b.transform, "Fitted", 12, 24, 480, 100, 14, TextAlignmentOptions.Left, Skin.BrassLight).raycastTarget = false;
                Ui.Body(b.transform, string.Join(", ", arms), 16, 24, 500, bw - 48, 54, TextAlignmentOptions.TopLeft, Skin.Dim).raycastTarget = false;
            }
            float end = shipsY + 640;
            var locked = Unlocks.Starters(content).Where(x => !Unlocks.IsOpen(x, profile)).ToList();
            if (locked.Count > 0)
            {
                Ui.Stamp(d, $"Locked flagships - {locked.Count}", 12, 48, end + 20, 500, 18, TextAlignmentOptions.Left, Skin.Brass);
                Ui.Body(d, string.Join("   /   ", locked.Select(x => $"{x.Name}: {x.Unlock}")), 16, 48, end + 44,
                    w - Ui.PopBtnW - 120, 66, TextAlignmentOptions.TopLeft, Skin.Dim);
            }
            var again = Ui.PopFooterPlain(d, end, (reroll == 0 ? "Deal again" : "Dealt again", () =>
            {
                Destroy(shade.gameObject);
                ShowStarterPicker(seedValue, faction, reroll + 1, accolade);
            }))[0];
            again.interactable = reroll == 0 && Unlocks.Starters(content).Count(x => Unlocks.IsOpen(x, profile)) > dealt.Count;
        }

        /// <summary>
        /// The Fleet Log: every ship the field draws, one fleet at a time (a tab each). Its line hulls, then the rare
        /// variants, then the gate bosses' and rival commanders' own ships. A ship met in battle (on either side) shows
        /// its picture; one not met yet is a dark shape. Hulls you can take out as a starter are marked. Detail on hover.
        /// </summary>
        void ShowFleetLog() => ShowFleetLog("Ascendancy");

        void ShowFleetLog(string faction)
        {
            var profile = Game.Profile;
            var shade = Ui.Fill(root, "LogShade", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.85f));
            shade.raycastTarget = true;
            const float w = 1800, h = 960, cw = 200, ch = 236, gap = 12;
            var d = Ui.Plate(shade.transform, "Fleet Log", (Ui.RefW - w) / 2f, (Ui.RefH - h) / 2f, w, h).rectTransform;
            int met = FleetLog.Entries.Count(e => profile.Seen.Contains(e.Art));
            Ui.PopHeader(d, $"{met} of {FleetLog.Entries.Length} met", "Fleet Log", closable: true);
            Ui.PopClose(d, "Back", () => Destroy(shade.gameObject));
            // one tab per fleet, with how many of its ships are in the log
            float tx = 460;
            foreach (string f in new[] { "Ascendancy", "Concord", "Chorus" })
            {
                string tab = f;
                var all = FleetLog.Entries.Where(e => e.Faction == f).ToList();
                Ui.Tab(d, $"{f} {all.Count(e => profile.Seen.Contains(e.Art))}/{all.Count}", tx, 36, 330, 48, f == faction, () =>
                {
                    Destroy(shade.gameObject);
                    ShowFleetLog(tab);
                });
                tx += 342;
            }
            // the field art of every hull a player can take out as a starter, any fleet
            var yours = new System.Collections.Generic.HashSet<string>();
            foreach (string id in ContentLoader.Factions)
            {
                var content = ContentLoader.Load(id);
                foreach (var hull in Unlocks.Starters(content).Where(x => Unlocks.IsOpen(x, profile)))
                    yours.Add(FieldBattle.HullArt(hull));
            }
            var entries = FleetLog.Entries.Where(e => e.Faction == faction).ToList();
            var rows = new[]
            {
                ("Line ships", entries.Where(e => !e.Rare && e.Role == "").ToList()),
                ("Rare variants", entries.Where(e => e.Rare).ToList()),
                ("Commanders", entries.Where(e => e.Role != "").ToList()),
            };
            float y = 110;
            foreach (var (title, row) in rows)
            {
                if (row.Count == 0) continue;
                Ui.Stamp(d, title, 12, 40, y, 400, 14, TextAlignmentOptions.Left, Skin.BrassDark);
                y += 20;
                float x = 40;
                foreach (var e in row)
                {
                    bool seen = profile.Seen.Contains(e.Art);
                    var cell = Ui.Well(d, e.Art, x, y, cw, ch);
                    cell.raycastTarget = true;
                    if (e.Rare) Ui.Accent(cell, Skin.Hex(Gloss.Relic));
                    else if (e.Role != "") Ui.Accent(cell, Skin.Bad);
                    var sprite = ArtLibrary.Instance.Sprite("iso_" + e.Art + "_east");
                    if (sprite != null)
                    {
                        float sw = Mathf.Min(sprite.rect.width, cw - 12), sh = sprite.rect.height * sw / sprite.rect.width;
                        Ui.Img(cell.transform, "Ship", sprite, Mathf.Round((cw - sw) / 2f), Mathf.Round(8 + (140 - sh) / 2f), sw, sh,
                            seen ? Color.white : new Color(0f, 0f, 0f, 0.9f)).raycastTarget = false;
                    }
                    // a ship not met is its dark shape and its class, nothing louder than the ships that have been met
                    var name = Ui.Heading(cell.transform, seen ? e.Name : "", 16, 10, 150, cw - 20, 40, TextAlignmentOptions.TopLeft, Skin.Text);
                    name.raycastTarget = false;
                    Ui.FitHeading(name, cw - 20); // a long class name steps down a size rather than running into the line under it
                    string kind = e.Rare ? $"Rare {e.Class}" : e.Role != "" ? $"{e.Role} - {e.Class}" : e.Class;
                    Ui.Stamp(cell.transform, kind, 12, 10, 194, cw - 20, 14, TextAlignmentOptions.Left, e.Rare ? Skin.Hex(Gloss.Relic) : e.Role != "" ? Skin.Bad : Skin.Brass);
                    if (yours.Contains(e.Art)) Ui.Stamp(cell.transform, "Yours to command", 12, 10, 212, cw - 20, 14, TextAlignmentOptions.Left, Skin.Good);
                    string where = seen ? "Met in battle." : e.Rare ? "Not met yet. Rare: about one enemy ship in twenty." : "Not met yet.";
                    Tip.On(cell, seen ? e.Name : $"{e.Faction} {e.Class.ToLowerInvariant()}", $"{(seen || !e.Rare ? e.Text + " " : "")}{where}");
                    x += cw + gap;
                }
                y += ch + 22;
            }
            y -= 22;
            if (met == 0) y += 16 + Ui.TextHeight(Ui.Body(d, "Ships go in the log as you meet them in battle, yours and the enemy's.", 16, 40, y + 16, w - 80, 30, TextAlignmentOptions.TopLeft, Skin.Dim));
            Ui.PopFooter(d, y);
        }

        /// <summary>The one settings popup, shared with the map and the battle.</summary>
        void ShowSettings() => SettingsPanel.Show(root);

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    /// <summary>
    /// A fleet's card on the picker, alive under the pointer: it lifts, its picture draws closer, its call to command
    /// lights in the fleet's colour, and the other cards step back. The zoom is the one place a single picture is scaled
    /// on its own, and only while the pointer is on it.
    /// </summary>
    sealed class FactionCard : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        public RectTransform Art;
        public Image Face;
        public TextMeshProUGUI Call;
        public Color Tone;
        public bool Locked;

        static FactionCard over;
        RectTransform rt;
        CanvasGroup group;
        Vector2 home;
        float t;

        const float Lift = 10f;

        void Start()
        {
            rt = (RectTransform)transform;
            home = rt.anchoredPosition;
            group = gameObject.AddComponent<CanvasGroup>();
            // the card lifts out from under a pointer near its foot; this keeps hold of it there, or it would drop,
            // be caught again and flutter
            var skirt = Ui.Fill(transform, "Skirt", 0, 0, 10, 10, new Color(0f, 0f, 0f, 0f));
            skirt.raycastTarget = true;
            skirt.rectTransform.anchorMin = Vector2.zero;
            skirt.rectTransform.anchorMax = new Vector2(1f, 0f);
            skirt.rectTransform.pivot = new Vector2(0.5f, 1f);
            skirt.rectTransform.offsetMin = new Vector2(0f, -Lift - 2f);
            skirt.rectTransform.offsetMax = Vector2.zero;
        }

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { if (!Locked) over = this; }
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { if (over == this) over = null; }
        void OnDestroy() { if (over == this) over = null; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            t = Mathf.MoveTowards(t, over == this ? 1f : 0f, dt * 5f);
            float e = t * t * (3f - 2f * t);
            // with motion reduced the card only lights up: no lift, no zoom
            bool still = SettingsPanel.ReduceMotion;
            rt.anchoredPosition = home + new Vector2(0f, still ? 0f : Mathf.Round(Lift * e));
            // the picture comes closer while its card is chosen, and is still otherwise (a constant drift shimmers its pixels)
            if (Art != null) Art.localScale = Vector3.one * (still ? 1f : 1f + 0.08f * e);
            if (Face != null) Face.color = new Color(Tone.r, Tone.g, Tone.b, Locked ? 0f : e);
            if (Call != null && !Locked) Call.color = Color.Lerp(Tone, Skin.Ink, e);
            group.alpha = Mathf.MoveTowards(group.alpha, over != null && over != this ? 0.5f : 1f, dt * 4f);
        }
    }
}
