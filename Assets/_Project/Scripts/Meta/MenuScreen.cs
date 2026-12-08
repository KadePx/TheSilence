using System.Linq;
using Silence.Core.Run;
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
        bool seedFocused;
        Image seedWell;
        Color seedBase;

        void Awake()
        {
            var cam = Camera.main;
            if (cam != null) cam.backgroundColor = Skin.Ink;
            var canvas = Ui.Canvas("Menu");
            canvas.transform.SetParent(transform, false);
            root = Ui.Root(canvas);
            Ui.Backdrop(root, "title_keyart");
            // the key art has fleets in it, which mirrored look wrong: the bars show bare space instead
            PixelScaler.Dress(ArtLibrary.Instance.Sprite("starmap_bg_sector1"), 3f, new Color(0.72f, 0.72f, 0.8f));
            Ui.Fill(root, "Shade", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.28f));

            var logo = Ui.Label(root, "The Silence", Skin.Logo, 168, Skin.Hex("eef1f6"), 0, 96, Ui.RefW, 190, TextAlignmentOptions.Center);
            logo.fontMaterial.EnableKeyword("UNDERLAY_ON");
            logo.fontMaterial.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.9f));
            logo.fontMaterial.SetFloat("_UnderlayOffsetY", -0.6f);
            logo.fontMaterial.SetFloat("_UnderlaySoftness", 0.25f);
            Ui.Stamp(root, "It was broadcast to everyone at once", 24, 0, 300, Ui.RefW, 28, TextAlignmentOptions.Center, Skin.Brass);

            Music.Play("music_menu");
            var panel = Ui.Plate(root, "Panel", 710, 386, 500, 480);
            float y = 34;
            var cont = Ui.Btn(panel.transform, "Continue run", 50, y, 400, 70, OnContinue, 34);
            cont.interactable = Game.HasSave;
            y += 86;
            Ui.Btn(panel.transform, "New run", 50, y, 400, 70, OnNewRun, 34);
            y += 86;
            Ui.Btn(panel.transform, "Practice battle", 50, y, 400, 54, () => { BattleLauncher.Clear(); BattleLauncher.OpenPrototype = true; SceneManager.LoadScene(Game.BattleScene); }, 30);
            y += 62;
            Ui.Btn(panel.transform, "Fleet Log", 50, y, 400, 54, ShowFleetLog, 30);
            y += 62;
            Ui.Btn(panel.transform, "Settings", 50, y, 400, 54, ShowSettings, 30);
            y += 62;
            Ui.Btn(panel.transform, "Quit", 50, y, 400, 54, Quit, 30);
            message = Ui.Body(root, "", 15, 760, 386 + 480 + 12, 400, 40, TextAlignmentOptions.Top, Skin.Dim);

            // the seed: one quiet line under the panel; the details are on hover
            var seedRow = Ui.Box(root, "Seed", 760, 930, 400, 34);
            Ui.Stamp(seedRow, "Seed", 12, 0, 10, 60, 14, TextAlignmentOptions.Left, Skin.Faint);
            seedWell = Ui.Well(seedRow, "SeedWell", 60, 0, 190, 34);
            seedWell.raycastTarget = true;
            seedBase = seedWell.color;
            var relay = seedWell.gameObject.AddComponent<PointerRelay>();
            relay.Click = _ => { seedFocused = true; ShowSeed(); };
            Tip.On(seedWell, "Seed", "The same seed gives the same map, fights and rewards. Click to type one.");
            seedText = Ui.Number(seedRow, "", 24, 72, 4, 170, 28, TextAlignmentOptions.Left, Skin.Dim);
            Ui.Btn(seedRow, "New", 260, 0, 90, 34, () => { seed = Game.RandomSeed().ToString(); ShowSeed(); }, 16);

            // The hex board is no longer on the menu. Its code stays (Core/Battle, BattleScreen, the hex tutorial), and
            // the game as it was on the grid is also saved as the grid-final tag. A run saved on the hex board still continues there.

            Ui.Stamp(root, "Alpha build - milestone M3", 12, 20, Ui.RefH - 30, 600, 18, TextAlignmentOptions.Left, Skin.Faint);
            seed = Game.RandomSeed().ToString();
            ShowSeed();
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
            if (Game.HasSave && !confirmedOverwrite)
            {
                confirmedOverwrite = true;
                message.text = "<color=#f0a040>A run is in progress. Press New run again to abandon it and start over.</color>";
                return;
            }
            if (!long.TryParse(seed, out long value) || seed.Length == 0) value = Game.RandomSeed();
            ShowFactionPicker(value);
        }

        /// <summary>Which fleet to take out: one large button per playable faction, with its flagship and what sets it apart.</summary>
        void ShowFactionPicker(long seedValue)
        {
            var shade = Ui.Fill(root, "PickerShade", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.8f));
            shade.raycastTarget = true;
            const float w = 1800, h = 800;
            var d = Ui.Plate(shade.transform, "Picker", (Ui.RefW - w) / 2f, (Ui.RefH - h) / 2f, w, h).rectTransform;
            Ui.Stamp(d, $"New run - seed {seedValue}", 12, 40, 26, 600, 14, TextAlignmentOptions.Left, Skin.Brass);
            Ui.Heading(d, "Choose your fleet", 32, 38, 48, 800, 36);
            Ui.Btn(d, "Back", w - 190, 30, 150, 48, () => Destroy(shade.gameObject), 16);
            float x = 40;
            foreach (string id in ContentLoader.Factions)
            {
                var content = ContentLoader.Load(id);
                var f = content.Faction;
                string faction = id;
                // the Chorus answers only after a first win
                bool locked = id == ContentLoader.Chorus && Game.Profile.Wins == 0;
                var b = Ui.Btn(d, "", x, 120, 570, 640, () => ShowStarterPicker(seedValue, faction, 0, shade.gameObject));
                b.interactable = !locked;
                if (locked) Ui.Stamp(b.transform, "Locked - win a run to hear it", 12, 26, 26, 520, 14, TextAlignmentOptions.Left, Skin.Bad).raycastTarget = false;
                var flag = Silence.Core.Battle.UnitLibrary.Get(f.FlagshipUnit);
                var escort = Silence.Core.Battle.UnitLibrary.Get(f.EscortUnit);
                // The flagship at twice size, on the same kind of well the battle screen puts ships in.
                var well = Ui.Well(b.transform, "Ship", 24, 24, 522, 290);
                well.raycastTarget = false;
                // the Chorus's old hex sprite reads as an insect; its field organism is the one to show
                var sprite = (id == ContentLoader.Chorus ? ArtLibrary.Instance.Sprite("iso_" + flag.Id + "_east") : null)
                    ?? ArtLibrary.Instance.Sprite(flag.Id + "_E128") ?? ArtLibrary.Instance.Sprite(flag.Id + "_E") ?? ArtLibrary.Instance.Sprite("iso_" + flag.Id + "_east");
                if (sprite != null)
                {
                    float sw = sprite.rect.width * 2f, sh = sprite.rect.height * 2f;
                    var img = Ui.Img(well.transform, "Art", sprite, Mathf.Round((522 - sw) / 2f), Mathf.Round((290 - sh) / 2f), sw, sh);
                    img.raycastTarget = false;
                }
                Ui.Heading(b.transform, f.Name, 32, 24, 330, 522, 36);
                Ui.Stamp(b.transform, $"{flag.Name} - hull {flag.Hull}, speed {flag.MaxSpeed}   /   {escort.Name} - hull {escort.Hull}", 12, 26, 374, 520, 14, TextAlignmentOptions.Left, Skin.Brass);
                Ui.Body(b.transform, f.Blurb, 16, 26, 402, 518, 120, TextAlignmentOptions.TopLeft, Skin.Text);
                var cfg = content.Config;
                string fit = string.Join(", ", cfg.StarterModules.ConvertAll(m => content.Module(m).Name));
                Ui.Stamp(b.transform, "Fitted", 12, 26, 530, 100, 14, TextAlignmentOptions.Left, Skin.BrassDark);
                Ui.Body(b.transform, fit, 16, 26, 548, 518, 40, TextAlignmentOptions.TopLeft, Skin.Dim);
                Ui.Stamp(b.transform, $"{cfg.StartOrdinals} {f.CrewName}   /   {cfg.StartDarts} {f.CraftName}   /   {content.Rewards.Count} abilities to find" + (f.HasCouncil ? "   /   Council" : ""), 12, 26, 600, 518, 14, TextAlignmentOptions.Left, Skin.Brass);
                x += 590;
            }
        }

        /// <summary>
        /// The flagship to take: three starter capitals dealt from those the profile has open, one deal again per run,
        /// and the locked ones below with what opens each.
        /// </summary>
        void ShowStarterPicker(long seedValue, string faction, int reroll, GameObject under)
        {
            var content = ContentLoader.Load(faction);
            var profile = Game.Profile;
            var shade = Ui.Fill(root, "StarterShade", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.85f));
            shade.raycastTarget = true;
            const float w = 1500, h = 960;
            var d = Ui.Plate(shade.transform, "Starters", (Ui.RefW - w) / 2f, (Ui.RefH - h) / 2f, w, h).rectTransform;
            Ui.Stamp(d, $"{content.Faction.Name} - seed {seedValue}", 12, 40, 26, 600, 14, TextAlignmentOptions.Left, Skin.Brass);
            Ui.Heading(d, "Choose your flagship", 32, 38, 48, 800, 36);
            Ui.Btn(d, "Back", w - 190, 30, 150, 48, () => Destroy(shade.gameObject), 16);
            var dealt = Unlocks.Deal(content, profile, seedValue, reroll);
            float bw = 452, gap = 18, x0 = (w - (dealt.Count * bw + (dealt.Count - 1) * gap)) / 2f;
            for (int i = 0; i < dealt.Count; i++)
            {
                var hull = dealt[i];
                string id = hull.Id;
                var b = Ui.Btn(d, "", x0 + i * (bw + gap), 116, bw, 640, () =>
                {
                    Game.AbandonRun();
                    Game.NewRun(seedValue, faction, true, id);
                });
                var spec = Silence.Core.Battle.UnitLibrary.Get(hull.Unit);
                var well = Ui.Well(b.transform, "Ship", 20, 20, bw - 40, 290);
                well.raycastTarget = false;
                var sprite = ArtLibrary.Instance.Sprite("iso_" + FieldBattle.HullArt(hull) + "_east");
                if (sprite != null)
                {
                    float k = sprite.rect.width * 2f <= bw - 60 && sprite.rect.height * 2f <= 280 ? 2f : 1f;
                    float sw = sprite.rect.width * k, sh = sprite.rect.height * k;
                    Ui.Img(well.transform, "Art", sprite, Mathf.Round((bw - 40 - sw) / 2f), Mathf.Round((290 - sh) / 2f), sw, sh).raycastTarget = false;
                }
                Ui.Heading(b.transform, string.IsNullOrEmpty(hull.ShipName) ? hull.Name : hull.ShipName, 24, 22, 324, bw - 44, 30).raycastTarget = false;
                Ui.Stamp(b.transform, $"{hull.Class} - {hull.Name}", 12, 24, 358, bw - 48, 14, TextAlignmentOptions.Left, Skin.Brass).raycastTarget = false;
                Ui.Stamp(b.transform, $"Hull {spec.Hull}   Speed {(hull.Speed > 0 ? hull.Speed : spec.MaxSpeed * 2)}   Hardpoints {string.Join(" ", hull.Hardpoints)}" + (hull.Alone ? "   Starts alone" : ""), 12, 24, 380, bw - 48, 14, TextAlignmentOptions.Left, Skin.Dim).raycastTarget = false;
                Ui.Body(b.transform, hull.Text, 16, 24, 406, bw - 48, 90, TextAlignmentOptions.TopLeft, Skin.Text).raycastTarget = false;
                var arms = hull.Fit.Where(Fleet.IsItem).Select(c => FieldBattle.Version(Silence.Core.Battle.PaperCards.Get(c)).Name).ToList();
                if (arms.Count == 0) arms = content.Config.StarterModules.SelectMany(m => content.Module(m).Cards).Where(Fleet.IsItem).Distinct().Select(c => FieldBattle.Version(Silence.Core.Battle.PaperCards.Get(c)).Name).ToList();
                Ui.Stamp(b.transform, "Fitted", 12, 24, 506, 100, 14, TextAlignmentOptions.Left, Skin.BrassDark).raycastTarget = false;
                Ui.Body(b.transform, string.Join(", ", arms), 16, 24, 526, bw - 48, 90, TextAlignmentOptions.TopLeft, Skin.Dim).raycastTarget = false;
            }
            var again = Ui.Btn(d, reroll == 0 ? "Deal again" : "Dealt again", (w - 260) / 2f, 772, 260, 48, () =>
            {
                Destroy(shade.gameObject);
                ShowStarterPicker(seedValue, faction, reroll + 1, under);
            }, 16);
            again.interactable = reroll == 0 && Unlocks.Starters(content).Count(x => Unlocks.IsOpen(x, profile)) > dealt.Count;
            var locked = Unlocks.Starters(content).Where(x => !Unlocks.IsOpen(x, profile)).ToList();
            if (locked.Count > 0)
            {
                Ui.Stamp(d, $"Locked - {locked.Count}", 12, 60, 840, 300, 14, TextAlignmentOptions.Left, Skin.Faint);
                Ui.Body(d, string.Join("   /   ", locked.Select(x => $"{x.Name}: {x.Unlock}")), 16, 60, 862, w - 120, 60, TextAlignmentOptions.TopLeft, Skin.Faint);
            }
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
            Ui.Stamp(d, $"{met} of {FleetLog.Entries.Length} met", 12, 40, 26, 600, 14, TextAlignmentOptions.Left, Skin.Brass);
            Ui.Heading(d, "Fleet Log", 32, 38, 48, 400, 36);
            Ui.Btn(d, "Back", w - 190, 30, 150, 48, () => Destroy(shade.gameObject), 16);
            // one tab per fleet, with how many of its ships are in the log
            float tx = 460;
            foreach (string f in new[] { "Ascendancy", "Concord", "Chorus" })
            {
                string tab = f;
                var all = FleetLog.Entries.Where(e => e.Faction == f).ToList();
                var t = Ui.Btn(d, $"{f} {all.Count(e => profile.Seen.Contains(e.Art))}/{all.Count}", tx, 36, 330, 48, () =>
                {
                    Destroy(shade.gameObject);
                    ShowFleetLog(tab);
                }, 16);
                t.interactable = f != faction;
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
                    var name = Ui.Heading(cell.transform, seen ? e.Name : "Not yet met", 16, 10, 150, cw - 20, 40, TextAlignmentOptions.TopLeft, seen ? Skin.Text : Skin.Faint);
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
            if (met == 0) Ui.Body(d, "Ships go in the log as you meet them in battle, yours and the enemy's.", 16, 40, h - 50, w - 80, 30, TextAlignmentOptions.TopLeft, Skin.Dim);
        }

        /// <summary>Music and effects volume, in ten steps each. Applied at once and remembered.</summary>
        void ShowSettings()
        {
            var shade = Ui.Fill(root, "SettingsShade", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.8f));
            shade.raycastTarget = true;
            const float w = 760, h = 460;
            var d = Ui.Plate(shade.transform, "Settings", (Ui.RefW - w) / 2f, (Ui.RefH - h) / 2f, w, h).rectTransform;
            Ui.Heading(d, "Settings", 32, 38, 34, 500, 36);
            Ui.Btn(d, "Done", w - 190, 30, 150, 48, () => { PlayerPrefs.Save(); Destroy(shade.gameObject); }, 16);
            var rows = Ui.Box(d, "Rows", 0, 0, w, h);
            void Draw()
            {
                Ui.Clear(rows);
                Row(rows, "Music", 120, Music.Volume, v => Music.Volume = v, Draw);
                Row(rows, "Effects", 200, Sfx.Volume, v => { Sfx.Volume = v; Sfx.Play("sfx_click"); }, Draw);
                Ui.Heading(rows, "Scale", 16, 40, 294, 160, 20);
                var scale = Ui.Btn(rows, Ui.FitScale ? "Fill screen" : "Pixel-perfect", 210, 280, 300, 48, () => { Ui.FitScale = !Ui.FitScale; Draw(); }, 16);
                Tip.On(scale.GetComponent<Image>(), "Scale", "Fill screen draws everything as large as the screen allows, so text is bigger on screens between 1080p and 4K, with slightly uneven pixels. Pixel-perfect keeps every pixel even, which can leave everything smaller.");
                Ui.Body(rows, "The music and effects are synthesized placeholders.", 16, 40, 380, w - 80, 16, TextAlignmentOptions.TopLeft, Skin.Dim);
            }
            Draw();
        }

        static void Row(Transform parent, string label, float y, float value, System.Action<float> set, System.Action redraw)
        {
            int step = Mathf.RoundToInt(value * 10f);
            Ui.Heading(parent, label, 16, 40, y + 14, 160, 20);
            Ui.Btn(parent, "-", 210, y, 56, 48, () => { set(Mathf.Max(0, step - 1) / 10f); redraw(); }, 16);
            for (int i = 0; i < 10; i++)
                Ui.Fill(parent, "Pip", 282 + i * 30, y + 12, 24, 24, i < step ? Skin.Brass : Skin.Faint);
            Ui.Btn(parent, "+", 594, y, 56, 48, () => { set(Mathf.Min(10, step + 1) / 10f); redraw(); }, 16);
            Ui.Number(parent, (step * 10).ToString(), 24, 664, y + 12, 70, 24, TextAlignmentOptions.Left, Skin.Text);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
