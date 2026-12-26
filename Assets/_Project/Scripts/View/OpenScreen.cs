using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Silence.Core.Battle;
using Silence.Core.Open;
using Silence.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Silence.View
{
    /// <summary>
    /// Prototype screen for battle without a grid, seen at a tilt. Like the battle screen it never changes
    /// state: a click becomes <see cref="OpenBattle.Play"/> or <see cref="OpenBattle.EndTurn"/> and the events
    /// those add to the log are played back in order.
    /// </summary>
    public sealed partial class OpenScreen : MonoBehaviour
    {
        // The plane on screen: thousandths of a span to layout pixels (U), in true isometric (KX, KY), and
        // panned by a whole number of pixels (camF, rounded). Sprites are drawn at a whole-number scale, and U
        // keeps step with it so a base and its ship stay the same size: 1x shows the whole field, 2x is close.
        // True isometric: the plane turned 45 degrees and squashed 2:1, seen as a hologram over a tactical table
        // (the look Kade chose). KX and KY are the screen steps of one unit along the plane's diagonal.
        const float KX = 1.1f * 0.7071f, KY = 0.55f * 0.7071f, Cx = 960f, Cy = 462f;
        /// <summary>
        /// The screen's frame: a thin header, and the glass console along the bottom; the table has the rest. These are
        /// for a 1920x1080 screen. On a bigger one the layout's origin stays (the table is drawn into the room beyond it),
        /// the header and panels move out to the edges by <see cref="exX"/> and <see cref="exY"/>, and the console moves
        /// down, its controls still in the middle 1920 (see <see cref="Frame"/>).
        /// </summary>
        const float TopH = 44f, ConsoleY = 900f;
        const float BaseU = 0.03f;
        float U = BaseU;
        /// <summary>How high above its point on the table a ship's model floats, in layout pixels.</summary>
        float Hover => 18f * scale;
        static Color Holo => Ui.Tone; // the frame colour of the fleet being played
        int scale = 1;
        Vector2 camF;
        Vector2 Cam => new Vector2(Mathf.Round(camF.x), Mathf.Round(camF.y));
        /// <summary>Ships, table and terrain as live 3D pixel art (Docs/PixelModelPlan.md); off: the drawn sprites, which Kade prefers.</summary>
        const bool UseStage = false;
        /// <summary>Trial looks for the field: 0 the holo table, 1 open space (bounds as corner marks only), 2 open space with faint nav marks.</summary>
        public static int Look = 2;
        bool Open => Look > 0;
        static readonly string[] Facings = { "east", "south_east", "south", "south_west", "west", "north_west", "north", "north_east" };
        static readonly Color PlayerCol = Skin.Hex("8cc47a"), EnemyCol = Skin.Hex("d9573f"), Lit = Skin.Hex("f0a040"), Hazard = Skin.Hex("b48cf0");
        // Burn reach: warm, so it never reads as the backdrop's cyan grid
        static readonly Color BurnCol = Skin.Hex("ffd98a");
        static readonly Color RingBack = new Color(0.02f, 0.03f, 0.05f, 0.55f);

        sealed class Shown
        {
            public Vector2 Pos;
            public int Heading, Hull;
            /// <summary>Shields on each arc as shown (fore, starboard, aft, port).</summary>
            public int[] Arcs = new int[4];
            public int Shields => Mathf.Max(Mathf.Max(Arcs[0], Arcs[1]), Mathf.Max(Arcs[2], Arcs[3]));
            public bool Alive;
            public Image Img;
            /// <summary>Where the ship will be when the turn ends, facing its planned heading (your ships only).</summary>
            public Image Ghost;
            /// <summary>Recoil: the sprite is knocked along Kick (layout pixels) at KickAt and eases home. Only the picture moves.</summary>
            public Vector2 Kick, KickNow;
            public float KickAt = -1f;
        }

        enum Mode { Idle, Target, Busy, Over }

        OpenBattle battle;
        ulong seed = 1;
        Mode mode;
        int logCursor;
        OpenCard selected;
        OpenCard focus; // the ability or order under the pointer, explained in the panel
        bool expend; // the next Expend-able shot spends crew
        bool pull;   // a graviton weapon pulls its target in, not away
        Vector2 lastStruck; // where the last shot landed: a chained shot starts from there
        System.Func<OpenBattle> createField;
        System.Action<OpenBattle> finishedField;
        System.Action quitField;
        TextMeshProUGUI titleLabel;
        int hoverShip = -1;
        /// <summary>The ship the helm steers (one of yours), and the heading under the pointer in its fan, or -1.</summary>
        int helm = -1, helmPreview = -1;
        /// <summary>The helm ship is being turned (after a move, or after a click on it): the pointer picks its facing.</summary>
        bool faceMode;
        /// <summary>Where a click would move the helm ship to (the point under the pointer, inside its ring), if anywhere.</summary>
        Vector2? movePreview;
        // what the enemy's guns will do if the turn ends now: worked out once per change to the battle
        List<OpenAi.Threat> forecast;
        bool forecastApprox, endHover;
        int forecastAt = -1, forecastTurn = -1;
        // the same, with the helm ship at the move under the pointer
        List<OpenAi.Threat> ghostForecast;
        (Vec, int, int, int) ghostKey = (default, -1, -1, -1);
        string moveHint;
        /// <summary>A move being dragged out: pressed at the destination, the pointer since then picks the facing (-1: not yet).</summary>
        Vector2? dragMove;
        int dragHeading = -1;
        /// <summary>The Burn question is on screen: the table waits for it.</summary>
        bool asking;
        /// <summary>The steered ship's gun arcs drawn from where a planned move would leave it (key R).</summary>
        const string RangesKey = "silence_move_ranges";
        static bool RangesOn => PlayerPrefs.GetInt(RangesKey, 1) == 1;
        static bool BurnAsk => SettingsPanel.BurnAsk;
        Button rangesBtn;

        // ---------------------------------------------------------------- enemy turn speed
        /// <summary>The enemy's half of the round is playing back (from <see cref="OpenBattle.TheirTurnsFrom"/> to the next turn).</summary>
        bool theirPlayback;
        /// <summary>The time scale this screen set, or 0 while it has set none (something else, the autopilot, may own it).</summary>
        float speedSet;

        /// <summary>Fast play: the enemy's turn at the chosen speed, 4x while Space is held. Never with the tutorial up.</summary>
        float WantedSpeed()
        {
            if (!theirPlayback || coach != null || mode != Mode.Busy) return 1f;
            var kb = Keyboard.current;
            return kb != null && kb.spaceKey.isPressed ? 4f : SettingsPanel.EnemySpeed;
        }

        bool Fast => speedSet > 1f;

        void ApplySpeed()
        {
            float want = WantedSpeed();
            if (speedSet == 0f && Time.timeScale != 1f) return; // not ours to change
            if (want <= 1f)
            {
                if (speedSet != 0f) Time.timeScale = 1f;
                speedSet = 0f;
                return;
            }
            if (Mathf.Approximately(speedSet, want)) return;
            Time.timeScale = want;
            speedSet = want;
        }

        void OnDisable()
        {
            theirPlayback = false;
            if (speedSet != 0f) Time.timeScale = 1f;
            speedSet = 0f;
        }
        /// <summary>Aiming at a hovered enemy: the blink of what the shot would take off its hull and shields.</summary>
        bool previewBlink;
        float previewBlinkAt;
        /// <summary>Missile salvos on the table: where each is drawn, its target, and whose it is.</summary>
        readonly Dictionary<int, (Vector2 Pos, int Target, bool Mine)> flying = new Dictionary<int, (Vector2, int, bool)>();
        /// <summary>What kind each salvo in flight is ("seeker", "cluster", "mine"; absent: a plain one), for how it is drawn.</summary>
        readonly Dictionary<int, string> flyStyle = new Dictionary<int, string>();
        static readonly Color PlasmaCol = Skin.Hex("ff8a3c"), IonCol = Skin.Hex("8fe8ff"), AcidCol = Skin.Hex("9bd84a"), HushCol = Skin.Hex("c27ccc");
        Vector2 pointer;

        float exX, exY;
        bool compact;
        RectTransform topRoot, topRight, bottomRoot, room, backdrop, scanRoot, boardRoot, hintRoot, topShade, topRim, bottomShade, bottomScan, bottomRim, bottomGlow;
        TextMeshProUGUI raceLabel;
        RectTransform commsRoot;
        RectTransform root, spriteRoot, labelRoot, handRoot, panelRoot, overlayRoot, descRoot;
        ShapeGraphic floor, under, over;
        /// <summary>Ships with a model are drawn here as live pixel art; the rest stay sprites. Null when the models are not built.</summary>
        PixelStage stage;
        TextMeshProUGUI hint, turnLabel, deckLabel;
        Button endTurn, doneShip;
        readonly List<Shown> shown = new List<Shown>();
        readonly List<Image> rockImages = new List<Image>();
        readonly List<CardView> handViews = new List<CardView>();
        /// <summary>The hand as shown: grouped by the ship each card comes from. Number keys follow this order.</summary>
        readonly List<OpenCard> handOrder = new List<OpenCard>();
        /// <summary>The ship whose card is under the pointer, lit on the table, or -1.</summary>
        int cardShip = -1;
        /// <summary>Ships the player has said are finished this turn (Done), and the turn that set belongs to.</summary>
        readonly HashSet<int> doneShips = new HashSet<int>();
        int doneTurn;
        /// <summary>End Turn with ships still waiting asks once: a second press within a few seconds ends it.</summary>
        float endConfirmUntil;
        TextMeshProUGUI endStatus;
        Image endGlow;
        Button nextShip;
        /// <summary>Recent points of each moving ship, drawn as a fading wake while the fleet moves.</summary>
        readonly Dictionary<int, List<Vector2>> wakes = new Dictionary<int, List<Vector2>>();
        static readonly Color CallSignCol = Skin.Hex("e8c870"); // selection and command (gold)
        // The colour code, after Gloss: actions blue, command gold, hull green, damage red, heat orange,
        // shields and speed cyan, armor steel. Names are white: a name, not a resource.
        static readonly Color ActionCol = Skin.Hex(Gloss.Actions), CommandCol = Skin.Hex(Gloss.Command), ArmorCol = Skin.Hex("a9b0c0"), NameCol = Skin.Hex(Gloss.Plain);
        const string A = "<color=#" + Gloss.Actions + ">", Cmd = "<color=#" + Gloss.Command + ">", Hu = "<color=#" + Gloss.Hull + ">",
            Ht = "<color=#" + Gloss.Heat + ">", Sh = "<color=#" + Gloss.Shield + ">", Dm = "<color=#" + Gloss.Danger + ">", Ar = "<color=#a9b0c0>", E = "</color>";
        // Secondary text: lighter than Skin.Dim, which reads poorly in the small stencil font on the steel plates.
        static readonly Color Muted = Skin.Hex("b4bac8");
        static readonly Color ChipBg = new Color(0.03f, 0.04f, 0.06f, 0.88f);
        readonly List<Image> pips = new List<Image>(), sockets = new List<Image>();
        string flash = "";
        bool upgradeHint;
        float flashUntil;
        Image hintGlass;
        /// <summary>Whether an ability's tooltip is up (the hint line hides under it), and where each slot sits.</summary>
        bool tooltipShown;
        readonly Dictionary<OpenCard, float> slotX = new Dictionary<OpenCard, float>();
        readonly Dictionary<OpenCard, float> slotW = new Dictionary<OpenCard, float>();

        // ---------------------------------------------------------------- build

        void Awake()
        {
            var cam = Camera.main;
            if (cam != null) cam.backgroundColor = Skin.Ink;
            var canvas = Ui.Canvas("OpenBattle");
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<PixelScaler>().Fills = true;
            root = Ui.Root(canvas);
            // The command room: dark, with space only faintly beyond the windows; the table's light does the rest.
            room = Ui.Fill(root, "Room", 0, 0, Ui.RefW, Ui.RefH, new Color(0.02f, 0.03f, 0.05f)).rectTransform;
            backdrop = Ui.Backdrop(root, "battle_bg_kessane", new Color(0.2f, 0.22f, 0.27f)).rectTransform;
            floor = ShapeGraphic.Create(root, "Floor");
            under = ShapeGraphic.Create(root, "Under");
            spriteRoot = Ui.Box(root, "Sprites", 0, 0, Ui.RefW, Ui.RefH);
            stage = (UseStage ? PixelStage.Create(transform, spriteRoot, floor.transform) : null);
            over = ShapeGraphic.Create(root, "Over");
            fx = ShapeGraphic.Create(root, "Fx");
            labelRoot = Ui.Box(root, "Labels", 0, 0, Ui.RefW, Ui.RefH);
            shaken = new[] { floor.rectTransform, under.rectTransform, spriteRoot, over.rectTransform, fx.rectTransform, labelRoot };
            shakenHome = shaken.Select(r => r.anchoredPosition).ToArray();
            var scan = Ui.Img(root, "Scanlines", Scanlines(), 0, TopH, Ui.RefW, ConsoleY - TopH);
            scan.type = Image.Type.Tiled;
            scanRoot = scan.rectTransform;

            var catcher = Ui.Img(root, "Board", Skin.Pixel, 0, TopH, Ui.RefW, ConsoleY - TopH, new Color(0, 0, 0, 0));
            catcher.raycastTarget = true;
            boardRoot = catcher.rectTransform;
            var input = catcher.gameObject.AddComponent<BoardInput>();
            input.Move = e => OnPointer(e, false);
            input.Click = e => OnPointer(e, true);
            // a drag that starts where the steered ship can move is a move, and the drag picks the way it will face;
            // any other drag pans the field
            input.BeginDrag = OnBeginDrag;
            input.Drag = e =>
            {
                if (logRoot != null || helpShade != null || asking || hailing) return;
                if (dragMove != null) { DragFacing(e); return; }
                camF += new Vector2(-e.delta.x, e.delta.y) / Ui.Scale; ClampCam(); ViewChanged();
            };
            input.EndDrag = OnEndDrag;
            input.Scroll = e => { if ((e.scrollDelta.y > 0) == (scale == 1)) Zoom(Layout(e.position)); };
            input.Exit = () => { if (hoverShip != -1 || helmPreview != -1 || movePreview != null) { hoverShip = -1; helmPreview = -1; movePreview = null; PlaceShips(); Redraw(); ShowHint(); } };

            // The holo deck: no steel plates. The header is projected text over a lit rim, the fleet and the enemy
            // are panes of glass at the table's corners, and everything else sits in one glass console along the
            // table's front edge (the look Kade picked, with the enemy as a strip of portraits).
            var top = topRoot = Ui.Box(root, "Top", 0, 0, Ui.RefW, TopH);
            topShade = Ui.Fill(top, "Shade", 0, 0, Ui.RefW, TopH, new Color(0.01f, 0.02f, 0.035f, 0.75f)).rectTransform;
            topRim = Ui.Fill(top, "Rim", 0, TopH - 1, Ui.RefW, 1, HoloA(0.35f)).rectTransform;
            topRight = Ui.Box(top, "Buttons", 0, 0, Ui.RefW, TopH);
            turnLabel = Ui.Heading(top, "Turn 1", 16, 24, 13, 300, 20, TextAlignmentOptions.Left, Holo);
            // the race clock: nothing until the fight is about to cost ground or close the gate
            raceLabel = Ui.Label(top, "", Skin.Stencil, 12, Skin.Hex(Gloss.Race), 170, 17, 560, 16, TextAlignmentOptions.Left);
            raceLabel.textWrappingMode = TextWrappingModes.NoWrap;
            raceLabel.raycastTarget = true;
            Tip.On(raceLabel, "The race", () => RaceTip(), Gloss.Race);
            // A run's battle comes from the launcher and goes back to the map; the prototype fight can be replayed.
            createField = BattleLauncher.CreateField;
            finishedField = BattleLauncher.FinishedField;
            quitField = BattleLauncher.Quit;
            titleLabel = Ui.Heading(top, "Breaker's Yard", 16, 0, 13, Ui.RefW, 20, TextAlignmentOptions.Center, HoloA(0.7f));
            float tx = Ui.RefW - 20f;
            HoloBtn(topRight, "Quit", tx -= 96, 8, 96, 28, () => { if (quitField != null) quitField(); else SceneManager.LoadScene("Menu"); });
            if (createField == null) HoloBtn(topRight, "Restart", tx -= 104, 8, 96, 28, () => Begin(seed + 1));
            HoloBtn(topRight, "Help", tx -= 104, 8, 96, 28, ShowHelp);
            var logBtn = HoloBtn(topRight, "Log", tx -= 104, 8, 96, 28, ShowLog);
            Tip.On(logBtn.targetGraphic, "Log", "Every shot, fire and loss of this fight in plain words, newest turn first. Key L.");
            rangesBtn = HoloBtn(topRight, RangesOn ? "Ranges: on" : "Ranges: off", tx -= 152, 8, 144, 28, ToggleRanges);
            Tip.On(rangesBtn.targetGraphic, "Ranges", "While you plan a move, show the ship's gun arcs and reach from where it would end up. Key R.");

            panelRoot = Ui.Box(root, "Panels", 0, 0, Ui.RefW, Ui.RefH);
            // one line of guidance just above the console; it gives way to the tooltip of a hovered ability
            // a little taller on a drawn plate, so the line clears its frame
            const float hintH = 44f;
            hintGlass = Glass(root, "Hint", 400, ConsoleY - 10 - hintH, 1120, hintH, HoloA(0.2f), 0.6f);
            hintRoot = hintGlass.rectTransform;
            hint = Ui.Label(hintGlass.transform, "", Skin.Body, 16, Skin.Text, 14, 0, 1092, hintH, TextAlignmentOptions.Center);
            hint.textWrappingMode = TextWrappingModes.NoWrap;
            hint.overflowMode = TextOverflowModes.Ellipsis;
            skipCoach = HoloBtn(hintRoot, "Skip tips", 996, 4, 118, 36, EndCoach);
            Tip.On(skipCoach.targetGraphic, "Skip tips", "Hide opening tips. Replay them from Help during a battle.");

            var bottom = bottomRoot = Ui.Box(root, "Bottom", 0, ConsoleY, Ui.RefW, Ui.RefH - ConsoleY);
            var glass = Ui.Fill(bottom, "Glass", 0, 0, Ui.RefW, Ui.RefH - ConsoleY, new Color(0.012f, 0.035f, 0.055f, 0.92f));
            glass.raycastTarget = true; // the console takes the pointer; the table behind it does not
            bottomShade = glass.rectTransform;
            var bscan = Ui.Img(bottom, "Scanlines", Scanlines(), 0, 0, Ui.RefW, Ui.RefH - ConsoleY);
            bscan.type = Image.Type.Tiled;
            bottomScan = bscan.rectTransform;
            bottomRim = Ui.Fill(bottom, "Rim", 0, 0, Ui.RefW, 2, HoloA(0.6f)).rectTransform;
            bottomGlow = Ui.Fill(bottom, "Rim glow", 0, 5, Ui.RefW, 1, HoloA(0.15f)).rectTransform;
            // the fleet's command, which pays for orders, and the orders deck
            var cmd = Ui.Box(bottom, "Command", 1460, 0, 160, Ui.RefH - ConsoleY);
            Ui.Stamp(cmd, "Command", 12, 0, 6, 150, 14, TextAlignmentOptions.Left, CommandCol);
            for (int i = 0; i < 4; i++)
            {
                float px = i * 30, py = 26;
                sockets.Add(Ui.Img(cmd, "Socket", Skin.PipOutline, px, py, 26, 26, new Color(CommandCol.r, CommandCol.g, CommandCol.b, 0.35f)));
                pips.Add(Ui.Img(cmd, "Pip", Skin.Pip, px + 3, py + 3, 20, 20, CommandCol));
            }
            deckLabel = Ui.Label(cmd, "", Skin.Stencil, 12, Muted, 0, 62, 160, 78);
            handRoot = Ui.Box(root, "Hand", 0, 0, Ui.RefW, Ui.RefH);
            descRoot = Ui.Box(root, "Description", 0, 0, Ui.RefW, Ui.RefH);
            // the next ship that still has something to do, then the end of the turn
            doneShip = HoloBtn(bottom, "Done  F", 1640, 14, 94, 44, DoneWithShip, 16);
            Tip.On(doneShip.targetGraphic, "Done", "Finish with this ship for the turn. Its remaining actions stay unused. Key F.");
            nextShip = HoloBtn(bottom, "Next ship  Tab", 1740, 14, 150, 44, NextHelm, 16);
            Tip.On(nextShip.targetGraphic, "Next ship", "Select the next ship that still has something to do. Key Tab.");
            endGlow = Ui.Img(bottom, "Ready", Skin.Select, 1636, 64, 258, 72, Skin.Good, true);
            endGlow.gameObject.AddComponent<Blink>().Speed = 2.5f;
            endTurn = HoloBtn(bottom, "End turn", 1640, 68, 250, 64, OnEndTurn, 32);
            endStatus = Ui.Label(bottom, "", Skin.Stencil, 12, Skin.Warn, 1636, 142, 258, 14, TextAlignmentOptions.Center);
            endStatus.textWrappingMode = TextWrappingModes.NoWrap;
            // the key is on hover, like every other key: nothing permanent on screen that is not needed each turn
            Tip.On(endTurn.targetGraphic, "End turn", "The enemy fires and moves, then a new turn starts. While the pointer is here, each of your ships shows what their guns will take from it. Key Enter.");
            var endRelay = endTurn.gameObject.AddComponent<PointerRelay>();
            endRelay.Enter = () => { endHover = true; Redraw(); };
            endRelay.Exit = () => { endHover = false; Redraw(); };
            overlayRoot = Ui.Box(root, "Overlay", 0, 0, Ui.RefW, Ui.RefH);

            Frame();
            Music.Play("music_battle");
            Begin(seed);
        }

        /// <summary>Fit the frame to the screen: everything that reaches an edge is placed for the size it is now.</summary>
        void Frame()
        {
            compact = Ui.Compact;
            exX = Ui.ExtraX;
            exY = Ui.ExtraY;
            // a pixel over each side, for odd sizes
            float x = -exX - 1f, w = Ui.RefW + exX * 2f + 2f, h = Ui.RefH + exY * 2f + 2f, consoleH = Ui.RefH - ConsoleY;
            Ui.Place(room, x, -exY - 1f, w, h);
            var art = backdrop.GetComponent<Image>().sprite;
            float k = Mathf.Ceil(Mathf.Max(w / art.rect.width, h / art.rect.height));
            backdrop.sizeDelta = new Vector2(art.rect.width * k, art.rect.height * k);
            float boardH = ConsoleY - TopH + exY * 2f;
            Ui.Place(scanRoot, x, TopH - exY, w, boardH);
            Ui.Place(boardRoot, x, TopH - exY, w, boardH);
            Ui.Place(topRoot, 0, -exY, Ui.RefW, TopH);
            Ui.Place(topShade, x, -1f, w, TopH + 1f);
            Ui.Place(topRim, x, TopH - 1, w, 1);
            Ui.Place(topRight, exX, 0, Ui.RefW, TopH);
            Ui.Place(turnLabel.rectTransform, 24f - exX, 13, 300, 20);
            Ui.Place(panelRoot, 0, -exY, Ui.RefW, Ui.RefH);
            Ui.Place(hintRoot, 400, ConsoleY - 54 + exY, 1120, 44);
            Ui.Place(bottomRoot, 0, ConsoleY + exY, Ui.RefW, consoleH);
            Ui.Place(bottomShade, x, 0, w, consoleH + 1f);
            Ui.Place(bottomScan, x, 0, w, consoleH + 1f);
            Ui.Place(bottomRim, x, 0, w, 2);
            Ui.Place(bottomGlow, x, 5, w, 1);
            Ui.Place(handRoot, 0, exY, Ui.RefW, Ui.RefH);
            Ui.Place(descRoot, 0, exY, Ui.RefW, Ui.RefH);
        }

        /// <summary>The window changed size: fit the frame again and redraw what hangs on it.</summary>
        void LateUpdate()
        {
            bool reflow = compact != Ui.Compact;
            if (battle == null || !reflow && exX == Ui.ExtraX && exY == Ui.ExtraY) return;
            Frame();
            ClampCam();
            ViewChanged();
            RebuildPanels();
            if (reflow) RebuildHand();
            ShowHint();
        }

        /// <summary>A shade over the whole screen, whatever its size; what is placed on it keeps the layout's coordinates.</summary>
        Transform Shade(string name, float dim)
        {
            // The board can still receive EndDrag after a modal takes the pointer.
            if (dragMove != null) Cancel();
            var holder = Ui.Box(overlayRoot, name, 0, 0, Ui.RefW, Ui.RefH);
            Ui.Fill(holder, "Dim", -exX - 1f, -exY - 1f, Ui.RefW + exX * 2f + 2f, Ui.RefH + exY * 2f + 2f, new Color(0f, 0f, 0f, dim)).raycastTarget = true;
            return holder;
        }

        void Begin(ulong newSeed)
        {
            StopAllCoroutines();
            hailing = false;
            theirPlayback = false;
            ApplySpeed();
            CloseLog();
            seed = newSeed;
            battle = createField != null ? createField() : OpenContent.BreakersYard(seed);
            titleLabel.text = (battle.Title != "" ? battle.Title : "Breaker's Yard").ToUpperInvariant();
            battle.Start();
            shownCrew = battle.Ordinals;
            endReady = false;
            contacts.Clear();
            shownUpgrades.Clear();
            doneTurn = battle.Turn;
            doneShips.Clear();
            undoBurns.Clear();
            helm = -1;
            coach = null;
            ResetDecision();
            logCursor = battle.Log.Count;
            actCursor = 0;
            acts.Clear();
            selected = null;
            focus = null;
            hoverShip = -1;
            bursts.Clear();
            thrusting.Clear();
            flashed.Clear();
            trauma = 0f;
            Ui.Clear(spriteRoot);
            Ui.Clear(overlayRoot);
            if (stage != null)
            {
                stage.Clear();
                Destroy(stage.gameObject);
                stage = (UseStage ? PixelStage.Create(transform, spriteRoot, floor.transform) : null);
            }
            shown.Clear();
            rockImages.Clear();
            // Terrain is part of the projection: one hue, see-through.
            foreach (var r in battle.Rocks)
            {
                var img = Ui.Img(spriteRoot, r.Name, ArtLibrary.Instance.Sprite(r.Art), 0, 0, 10, 10, new Color(0.5f, 0.92f, 1f, 0.72f));
                // a model on the stage where there is one; the sprite stays, hidden, to keep the draw order simple
                if (stage != null && stage.HasProp(r.Art))
                {
                    stage.Prop(rockImages.Count, r.Art, new Vector2(r.Pos.X, r.Pos.Y), r.Radius);
                    img.enabled = false;
                }
                rockImages.Add(img);
            }
            EnsureShown(true);
            scale = 1;
            U = BaseU;
            camF = Vector2.zero;
            SyncShown();
            DrawFloor();
            mode = Mode.Idle;
            PickHelm();
            bool hail = false;
            if (PlayerPrefs.GetInt(CoachSeenKey, 0) == 0) StartCoach();
            else
            {
                OpeningFlash();
                Refresh();
                hail = createField != null && !string.IsNullOrEmpty(BattleLauncher.HailLine);
                if (hail) StartCoroutine(Hail(BattleLauncher.HailSpeaker, BattleLauncher.HailLine));
            }
            // what the relics gave for the first turn, and who is new out there; after a hail, once the camera is back
            if (!hail) OpeningNotes();
        }

        // ---------------------------------------------------------------- the opening hail

        bool hailing, hailClick;

        /// <summary>
        /// The fight opens on the enemy: the camera goes to its lead ship, a plate slides in with the captain's name, and
        /// the line types out with a blip a letter. Then the camera comes back to your flagship. A click or key skips ahead.
        /// </summary>
        System.Collections.IEnumerator Hail(string speaker, string line)
        {
            int lead = -1, best = -1;
            for (int i = 0; i < battle.Ships.Count; i++)
            {
                var s = battle.Ships[i];
                if (s.Side != OpenSide.Enemy || !s.Alive || s.IsCraft) continue;
                int score = (s.IsCommander ? 10000 : 0) + s.MaxHull;
                if (score > best) { best = score; lead = i; }
            }
            if (lead < 0) yield break;
            hailing = true;
            hailClick = false;
            var shade = Shade("Hail", 0.18f);
            shade.GetChild(0).gameObject.AddComponent<PointerRelay>().Click = _ => hailClick = true;
            // Keep a skip pressed during the pan or slide through the rest of this hail.
            yield return GlideTo(lead, 0.8f);

            // the plate: the ship on the left, who speaks above, what they say below
            const float W = 980f, H = 150f, X = (Ui.RefW - W) / 2f, Y = ConsoleY - H - 70f;
            var plate = Glass(shade, "Plate", X, Y, W, H, WithA(EnemyCol, 0.8f), 0.9f);
            Ui.Tint(plate, EnemyCol, 0.5f);
            plate.raycastTarget = false;
            var group = plate.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var well = Glass(plate.transform, "Portrait", 14, 14, H - 28, H - 28, WithA(EnemyCol, 0.4f), 0.6f);
            var art = shown[lead].Img.sprite;
            if (art != null) Ui.Img(well.transform, "Ship", art, 6, 6, H - 40, H - 40).preserveAspect = true;
            Ui.Stamp(plate.transform, "INCOMING HAIL", 12, H + 8, 16, 300, 14, TextAlignmentOptions.Left, EnemyCol);
            Ui.Label(plate.transform, speaker.ToUpperInvariant(), Skin.Stencil, 12, Skin.Text, H + 8, 36, W - H - 30, 18, TextAlignmentOptions.Left);
            var said = Ui.Label(plate.transform, "\"" + line + "\"", Skin.Body, 16, Skin.Hex("ffe0b0"), H + 8, 66, W - H - 40, 70, TextAlignmentOptions.TopLeft);
            said.maxVisibleCharacters = 0;

            // slide in from the right
            var rt = plate.rectTransform;
            for (float t = 0; t < 0.3f && !hailClick; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
            {
                float k = 1f - Mathf.Pow(1f - t / 0.3f, 3f);
                Ui.Place(rt, X + (1f - k) * 160f, Y, W, H);
                group.alpha = k;
                yield return null;
            }
            Ui.Place(rt, X, Y, W, H);
            group.alpha = 1f;
            Sfx.Play("sfx_card", 0.6f);

            // type it out
            said.ForceMeshUpdate();
            int total = said.textInfo.characterCount;
            float shown01 = 0f;
            for (int n = 0; n < total && !hailClick;)
            {
                shown01 += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f) * 42f;
                while (n < Mathf.Min(total, (int)shown01))
                {
                    char ch = said.textInfo.characterInfo[n].character;
                    n++;
                    if (!char.IsWhiteSpace(ch) && n % 2 == 0) Sfx.Play("sfx_type", 1f, 0f, 0.12f);
                }
                said.maxVisibleCharacters = n;
                yield return null;
            }
            said.maxVisibleCharacters = total;
            for (float t = 0; t < 1.8f + line.Length * 0.02f && !hailClick; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f)) yield return null;

            // out, and back to your own ship
            for (float t = 0; t < 0.25f; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
            {
                group.alpha = 1f - t / 0.25f;
                yield return null;
            }
            Destroy(shade.gameObject);
            // Hand back the controls only after the camera stops moving.
            if (helm >= 0) yield return GlideTo(helm, 0.6f);
            hailing = false;
            // the hail covered the opening line: say it again
            if (battle.Turn == 1) OpeningFlash();
            ShowHint();
            OpeningNotes();
        }

        /// <summary>Only special deployments need an opening announcement.</summary>
        void OpeningFlash()
        {
            if (battle.SetupLine != "") Flash($"<color=#d9573f>{battle.SetupLine}.</color> Turn and face before they close.", 10f);
        }

        /// <summary>Ease the camera to centre on a ship.</summary>
        System.Collections.IEnumerator GlideTo(int shipId, float time)
        {
            var from = camF;
            Centre(shipId);
            var to = camF;
            for (float t = 0; t < time && !hailClick; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
            {
                float k = Mathf.SmoothStep(0f, 1f, t / time);
                camF = Vector2.Lerp(from, to, k);
                ClampCam();
                ViewChanged();
                yield return null;
            }
            camF = to;
            ViewChanged();
        }

        /// <summary>
        /// A view entry for every ship in the battle. Craft launched during a turn are added to the battle before their
        /// launch is played back, so their entries start hidden (<paramref name="alive"/> false) until then.
        /// </summary>
        void EnsureShown(bool alive)
        {
            while (shown.Count < battle.Ships.Count)
            {
                var ship = battle.Ships[shown.Count];
                var sh = new Shown { Ghost = Ui.Img(spriteRoot, ship.Name + " ghost", null, 0, 0, 10, 10, new Color(0.7f, 0.95f, 1f, 0.38f)), Img = Ui.Img(spriteRoot, ship.Name, null, 0, 0, 10, 10) };
                sh.Pos = new Vector2(ship.Pos.X, ship.Pos.Y);
                sh.Heading = ship.Heading;
                sh.Hull = ship.Hull;
                sh.Alive = alive && ship.Alive;
                shown.Add(sh);
            }
        }

        void SyncShown()
        {
            EnsureShown(true);
            for (int i = 0; i < shown.Count; i++)
            {
                var ship = battle.Ships[i];
                var sh = shown[i];
                sh.Pos = new Vector2(ship.Pos.X, ship.Pos.Y);
                // every ship shows the way it faces now: yours turn when you click, and their guns bear that way at once
                sh.Heading = ship.Heading;
                sh.Hull = ship.Hull;
                for (int a = 0; a < 4; a++) sh.Arcs[a] = ship.ShieldArcs[a];
                sh.Alive = ship.Alive;
            }
            flying.Clear();
            flyStyle.Clear();
            foreach (var m in battle.Missiles)
            {
                flying[m.Id] = (new Vector2(m.Pos.X, m.Pos.Y), m.TargetId, m.Side == OpenSide.Player);
                string style = m.Mine ? "mine" : m.Weapon == null ? null : m.Weapon.Seeker ? "seeker" : m.Weapon.Blast > 0 ? "cluster" : null;
                if (style != null) flyStyle[m.Id] = style;
            }
            PlaceShips();
        }

        // ---------------------------------------------------------------- plane and sprites

        /// <summary>A point on the plane where it lies on screen, before the camera's pan.</summary>
        Vector2 Iso(Vector2 plane) => new Vector2((plane.x - plane.y) * KX * U, (plane.x + plane.y) * KY * U);
        Vector2 P(Vector2 plane) => new Vector2(Cx, Cy) + Iso(plane) - Cam;
        Vector2 P(Vec v) => P(new Vector2(v.X, v.Y));
        /// <summary>Where a ship's model floats: above its point on the table.</summary>
        Vector2 Model(Vector2 plane) => P(plane) - new Vector2(0f, Hover);
        Vector2 ToPlane(Vector2 layout)
        {
            float a = (layout.x - Cx + Cam.x) / (U * KX), b = (layout.y - Cy + Cam.y) / (U * KY);
            return new Vector2((a + b) / 2f, (b - a) / 2f);
        }
        static Vector2 Dir(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
        Vector2 Polar(Vector2 centre, float degrees, float radius) => P(centre + Dir(degrees) * radius);

        /// <summary>Where a pointer is, in layout pixels from the top-left.</summary>
        Vector2 Layout(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(spriteRoot, screen, null, out var local);
            return new Vector2(local.x, -local.y);
        }

        /// <summary>The drawn facing nearest the way a heading points on screen (the plane is turned 45 degrees under the ships).</summary>
        /// <summary>The in-between facings, every 22.5 degrees on screen: a ship that has them turns in finer steps.</summary>
        static readonly string[] Between = { "east_south_east", "south_south_east", "south_south_west", "west_south_west", "west_north_west", "north_north_west", "north_north_east", "east_north_east" };

        /// <summary>The ship's drawn sprite nearest its heading: one of 16 facings where it has them, else one of 8.</summary>
        static Sprite ShipSprite(string art, int heading)
        {
            var d = Dir(heading);
            float screen = Mathf.Atan2((d.x + d.y) * KY, (d.x - d.y) * KX) * Mathf.Rad2Deg;
            int i = ((Mathf.RoundToInt(screen / 22.5f) % 16) + 16) % 16;
            var s = i % 2 == 1 ? ArtLibrary.Instance.Sprite($"iso_{art}_{Between[i / 2]}") : null;
            return s != null ? s : ArtLibrary.Instance.Sprite($"iso_{art}_{Facing(heading)}");
        }

        /// <summary>How big a hull draws on the table, by its class: every ship picture is drawn at the same 128 px,
        /// so an escort is shrunk and a battleship grown to keep the line readable at a glance.</summary>
        static float ClassScale(string art)
        {
            switch (Silence.Core.Run.FleetLog.BaseArt(art))
            {
                case "asc_battleship": case "asc_hand": return 1.3f;
                case "con_commoncause": return 1.15f;
                case "asc_tally": case "asc_cleanhand": case "asc_tithe": case "con_ledger": case "con_openhand": case "con_menders": return 1f;
                case "asc_cruiser": case "con_longpromise": case "cho_cantor": case "cho_brood": return 1f;
                case "asc_edict": case "asc_penance": case "con_quorum": case "con_freetrader": case "cho_dirge": case "cho_bile": return 1f;
                case "asc_bastion": return 0.9f;
                case "con_frigate": case "con_outrider": case "cho_chorister": case "asc_verdict": return 0.85f;
                case "asc_blade": case "asc_escort": case "con_skiff": return 0.7f;
                default: return 1f;
            }
        }

        static string Facing(int heading)
        {
            var d = Dir(heading);
            float screen = Mathf.Atan2((d.x + d.y) * KY, (d.x - d.y) * KX) * Mathf.Rad2Deg;
            return Facings[((Mathf.RoundToInt(screen / 45f) % 8) + 8) % 8];
        }

        static Sprite scanlines;

        /// <summary>A 1x3 tile, one dark row in three: the projection's scanlines.</summary>
        static Sprite Scanlines()
        {
            if (scanlines != null) return scanlines;
            var t = new Texture2D(1, 3, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            t.SetPixels(new[] { new Color(0f, 0f, 0f, 0.16f), Color.clear, Color.clear });
            t.Apply();
            scanlines = Sprite.Create(t, new Rect(0, 0, 1, 3), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            return scanlines;
        }

        void ClampCam()
        {
            float span = battle.HalfWidth + battle.HalfHeight;
            float rx = Mathf.Max(0f, span * KX * U - 700f - exX), ry = Mathf.Max(0f, span * KY * U - 300f - exY);
            camF = new Vector2(Mathf.Clamp(camF.x, -rx, rx), Mathf.Clamp(camF.y, -ry, ry));
        }

        /// <summary>Between the whole field (1x) and close (2x), keeping the point under the pointer still.</summary>
        void Zoom(Vector2 at)
        {
            var plane = ToPlane(at);
            scale = scale == 1 ? 2 : 1;
            U = BaseU * scale;
            camF = new Vector2(Cx, Cy) + Iso(plane) - at;
            ClampCam();
            ViewChanged();
        }

        void Centre(int shipId)
        {
            if (shipId < 0) return;
            var p = shown[shipId].Pos;
            camF = Iso(p);
            ClampCam();
            ViewChanged();
        }

        void ViewChanged()
        {
            DrawFloor();
            PlaceShips();
            Redraw();
        }

        void PlaceSprite(Image img, Sprite s, Vector2 plane, int scale, float lift)
        {
            var at = P(plane);
            float w = s.rect.width * scale, h = s.rect.height * scale;
            img.sprite = s;
            Ui.Place(img.rectTransform, Mathf.Round(at.x - w / 2f), Mathf.Round(at.y - h / 2f - h * lift), w, h);
        }

        void PlaceShips()
        {
            for (int i = 0; i < shown.Count; i++)
            {
                var sh = shown[i];
                var ship = battle.Ships[i];
                var s = ShipSprite(ship.Art, sh.Heading);
                bool model = stage != null && stage.Has(ship.Art);
                sh.Img.enabled = sh.Alive && s != null && !model;
                if (s == null) sh.Ghost.enabled = false; // craft have no sprite: an empty image would be a white square in the corner
                if (s == null && !model) continue;
                // The model floats above its point on the table, centred on its beam.
                var at = Model(sh.Pos) + sh.KickNow;
                if (s != null)
                {
                    float k = scale * ClassScale(ship.Art), w = Mathf.Round(s.rect.width * k), h = Mathf.Round(s.rect.height * k);
                    sh.Img.sprite = s; // kept even under a model: it sizes the selection brackets
                    Ui.Place(sh.Img.rectTransform, Mathf.Round(at.x - w / 2f), Mathf.Round(at.y - h / 2f), w, h);
                }
                // the ghost: where it ends the turn, on the heading it will have then
                // the ghost: where a click would move the steered ship, facing the way it would go
                bool plan = false;
                int gh = ship.Heading, gs = 0;
                var end = ship.Pos;
                if (i == helm && movePreview != null && mode == Mode.Idle && !faceMode && sh.Alive)
                {
                    var to = new Vec(Mathf.RoundToInt(movePreview.Value.x), Mathf.RoundToInt(movePreview.Value.y));
                    if (battle.PathTo(ship, ship.Pos, to) == Stop.None)
                    {
                        plan = true;
                        end = to;
                        gh = dragMove != null && dragHeading >= 0 ? dragHeading : OpenMath.Bearing(ship.Pos, to);
                    }
                }
                if (model)
                {
                    sh.Ghost.enabled = false;
                    // under way when the fleet moves, or when a course is planned: the engines burn
                    int burn = mode == Mode.Busy ? ship.Speed : plan ? gs : 0;
                    stage.Ship(i, ship.Art, sh.Alive, sh.Pos, sh.Heading, burn, ship.MaxSpeed, ship.Side != OpenSide.Player, ship.Radius, sh.Img);
                    stage.Ghost(i, plan, new Vector2(end.X, end.Y), gh);
                    continue;
                }
                sh.Ghost.enabled = plan;
                if (plan)
                {
                    var gsprite = ShipSprite(ship.Art, gh) ?? s;
                    var ga = Model(new Vector2(end.X, end.Y));
                    float gk = scale * ClassScale(ship.Art), gw = Mathf.Round(gsprite.rect.width * gk), ghh = Mathf.Round(gsprite.rect.height * gk);
                    sh.Ghost.sprite = gsprite;
                    Ui.Place(sh.Ghost.rectTransform, Mathf.Round(ga.x - gw / 2f), Mathf.Round(ga.y - ghh / 2f), gw, ghh);
                }
            }
            // cargo scuttled or picked up since the last frame: draw the rocks afresh
            if (rockImages.Count != battle.Rocks.Count)
            {
                foreach (var old in rockImages) if (old != null) Destroy(old.gameObject);
                rockImages.Clear();
                foreach (var r in battle.Rocks)
                    rockImages.Add(Ui.Img(spriteRoot, r.Name, ArtLibrary.Instance.Sprite(r.Art), 0, 0, 10, 10, r.Scrap > 0 ? Skin.Alpha(Skin.Brass, 0.9f) : new Color(0.5f, 0.92f, 1f, 0.72f)));
            }
            for (int i = 0; i < rockImages.Count; i++)
            {
                var img = rockImages[i];
                if (img.sprite != null && img.enabled) PlaceSprite(img, img.sprite, new Vector2(battle.Rocks[i].Pos.X, battle.Rocks[i].Pos.Y), scale, 0.1f);
                else img.enabled = false;
            }
            // Nearer the camera draws over what is behind it.
            var order = new List<(float y, Transform t)>();
            for (int i = 0; i < shown.Count; i++) order.Add((shown[i].Pos.x + shown[i].Pos.y, shown[i].Img.transform));
            for (int i = 0; i < shown.Count; i++) order.Add((shown[i].Pos.x + shown[i].Pos.y - 0.5f, shown[i].Ghost.transform));
            for (int i = 0; i < rockImages.Count; i++) order.Add((battle.Rocks[i].Pos.X + battle.Rocks[i].Pos.Y, rockImages[i].transform));
            int index = 0;
            foreach (var o in order.OrderBy(o => o.y)) o.t.SetSiblingIndex(index++);
            // the models: drawn over the rocks, by a camera that matches this view
            if (stage != null) stage.View(ToPlane(new Vector2(Ui.RefW / 2f, Ui.RefH / 2f)), U, Hover);
        }

        /// <summary>A craft: a small arrowhead floating low over the table, pointing where it flies, with its hull as pips.</summary>
        void DrawCraft(Shown sh, OpenShip ship, Color col, bool hover)
        {
            var c = P(sh.Pos) - new Vector2(0f, Hover * 0.5f);
            var tip = P(Polar(sh.Pos, sh.Heading, 700f)) - new Vector2(0f, Hover * 0.5f);
            var dir = (tip - c).normalized;
            var side = new Vector2(-dir.y, dir.x);
            float s = 7f * scale;
            var nose = c + dir * s * 1.6f;
            var left = c - dir * s + side * s;
            var right = c - dir * s - side * s;
            var tail = c - dir * s * 0.4f;
            over.Quad(nose, left, tail, right, hover ? Color.white : col);
            under.Line(P(sh.Pos), c, 1f, new Color(Holo.r, Holo.g, Holo.b, 0.5f));
            Ring(under, sh.Pos, ship.Radius, new Color(col.r, col.g, col.b, 0.5f), 1f, 2);
            for (int k = 0; k < sh.Hull; k++) over.Rect(c.x - sh.Hull * 3f + k * 6f, c.y + s + 6f, 4, 3, Skin.Good);
        }

        /// <summary>Corner brackets round a point on screen: the steered ship's selection mark.</summary>
        void Brackets(Vector2 c, Vector2 half, Color col)
        {
            float a = Mathf.Max(10f, Mathf.Min(half.x, half.y) * 0.45f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    var k = new Vector2(Mathf.Round(c.x + sx * half.x), Mathf.Round(c.y + sy * half.y));
                    over.Line(k, k - new Vector2(sx * a, 0f), 3f, col);
                    over.Line(k, k - new Vector2(0f, sy * a), 3f, col);
                }
        }

        static readonly float[] ArcFrom = { -30f, 30f, 150f, 210f }, ArcTo = { 30f, 150f, 210f, 330f };

        /// <summary>A ship's shields round its base: per side (fore, starboard, aft, port) a line per point, red dashes where there are none.</summary>
        void ShieldArcs(Vector2 c, float radius, int heading, int[] arcs, bool numbers, int lit, int stripped = 0)
        {
            const float First = 420f, Step = 150f;
            for (int a = 0; a < 4; a++)
            {
                float a0 = heading + ArcFrom[a] + 4f, a1 = heading + ArcTo[a] - 4f;
                int n = Mathf.Min(arcs[a], 6);
                var col = a == lit ? Color.white : Skin.Cyan;
                // the outer points a previewed shot would strip from the lit side (a side shows six at most)
                int lose = a == lit ? Mathf.Min(stripped, n) : 0;
                if (n == 0)
                {
                    for (float d = a0; d < a1; d += 10f)
                        under.Line(Polar(c, d, radius + First), Polar(c, Mathf.Min(a1, d + 5f), radius + First), 2f, a == lit ? Color.white : WithA(Skin.Bad, 0.8f));
                }
                for (int k = 0; k < n; k++)
                {
                    float r = radius + First + k * Step;
                    bool going = k >= n - lose;
                    var ck = going ? (previewBlink ? Skin.Bad : WithA(Skin.Cyan, 0.3f)) : WithA(col, a == lit ? 1f : 0.95f - k * 0.1f);
                    for (float d = a0; d < a1 - 0.01f; d += 5f)
                        under.Line(Polar(c, d, r), Polar(c, Mathf.Min(a1, d + 5f), r), going ? 3f : 2f, ck);
                }
                if (numbers)
                    Callout(Polar(c, heading + (ArcFrom[a] + ArcTo[a]) / 2f, radius + First + Mathf.Max(1, n) * Step + 250f),
                        lose > 0 || (a == lit && stripped > 0) ? $"{arcs[a]} > {Mathf.Max(0, arcs[a] - stripped)}" : arcs[a].ToString(),
                        a == lit && stripped > 0 ? Skin.Cyan : arcs[a] > 0 ? col : Skin.Bad);
            }
        }

        /// <summary>The armor a hit on this side would meet right now: plating (none if breached, less if corroded) plus Brace.</summary>
        static int PlateOn(OpenShip s, int arc) => (s.Breached[arc] ? 0 : Mathf.Max(0, s.Armor[arc] - s.Corroded)) + s.BraceArmor;

        /// <summary>
        /// A ship's armor round its base, inside the shield lines: per side a row of thick steel plates, one per point
        /// (Brace's extra in green), a dotted red line where the plating is breached. The side a shot would land on is lit
        /// white and tagged with what its armor takes off the hit.
        /// </summary>
        void ArmorPlates(Vector2 c, OpenShip s, int heading, int lit, int stops)
        {
            const float Out = 250f, Gap = 4f;
            for (int a = 0; a < 4; a++)
            {
                float a0 = heading + ArcFrom[a] + 6f, a1 = heading + ArcTo[a] - 6f;
                float r = s.Radius + Out;
                int plate = s.Breached[a] ? 0 : Mathf.Max(0, s.Armor[a] - s.Corroded), n = plate + s.BraceArmor;
                if (s.Breached[a] && s.Armor[a] > 0)
                    for (float d = a0; d < a1; d += 8f)
                        under.Line(Polar(c, d, r), Polar(c, Mathf.Min(a1, d + 3f), r), 2f, WithA(Skin.Bad, 0.8f));
                int shownN = Mathf.Min(n, 6);
                if (shownN > 0)
                {
                    float each = (a1 - a0 - Gap * (shownN - 1)) / shownN;
                    for (int k = 0; k < shownN; k++)
                    {
                        float p0 = a0 + k * (each + Gap), p1 = p0 + each;
                        var col = a == lit ? Color.white : k < plate ? ArmorCol : Skin.Good;
                        if (a == lit && stops > 0 && previewBlink) col = ArmorCol;
                        for (float d = p0; d < p1 - 0.01f; d += 4f)
                            under.Line(Polar(c, d, r), Polar(c, Mathf.Min(p1, d + 4f), r), 4f, col);
                    }
                }
                if (a == lit)
                    // under the shield number of that side
                    Callout(Polar(c, heading + (ArcFrom[a] + ArcTo[a]) / 2f, s.Radius + 420f + Mathf.Max(1, Mathf.Min(shown[s.Id].Arcs[a], 6)) * 150f + 250f) + new Vector2(0f, 20f),
                        stops > 0 ? $"ARMOR {n}: -{stops}" : $"ARMOR {n}", n > 0 ? ArmorCol : Skin.Bad);
            }
        }

        const int RingSegments = 72;
        static readonly Vector2[] circle = Enumerable.Range(0, RingSegments + 1)
            .Select(i => Dir(i * 360f / RingSegments)).ToArray();

        void Ring(ShapeGraphic g, Vector2 centre, float radius, Color col, float width = 2f, int dash = 0)
        {
            for (int i = 0; i < RingSegments; i++)
            {
                if (dash > 0 && i / dash % 2 == 1) continue;
                g.Line(P(centre + circle[i] * radius), P(centre + circle[i + 1] * radius), width, col);
            }
        }

        /// <summary>
        /// The tactical table: a lit surface the size of the field, a lattice every 2 spans (stronger every 6), orbital
        /// rings around the field's main landmark, a bright edge, and light rising off its near edges.
        /// </summary>
        void DrawFloor()
        {
            floor.Clear();
            float w = battle.HalfWidth, h = battle.HalfHeight;
            var top = P(new Vector2(-w, -h)); var right = P(new Vector2(w, -h)); var bottom = P(new Vector2(w, h)); var left = P(new Vector2(-w, h));
            var centre = (top + bottom) / 2f;
            // without the table's light, space itself has to carry the scene
            backdrop.GetComponent<Image>().color = Open ? new Color(0.5f, 0.53f, 0.6f) : new Color(0.2f, 0.22f, 0.27f);
            if (Open) { DrawOpenFloor(w, h); return; }
            // light pooling around the table, then the surface itself
            for (int i = 3; i >= 1; i--)
            {
                float k = 1f + i * 0.06f;
                floor.Quad(centre + (top - centre) * k, centre + (right - centre) * k, centre + (bottom - centre) * k, centre + (left - centre) * k, new Color(Holo.r, Holo.g, Holo.b, 0.025f));
            }
            // the table itself (surface, grid, rings, edge) is drawn by the stage in its pixels; only its light stays here
            bool staged = stage != null && stage.HasTable;
            if (!staged) floor.Quad(top, right, bottom, left, new Color(0.08f, 0.32f, 0.47f, 0.16f));
            for (float x = -w; x <= w + 1 && !staged; x += 2000f)
                floor.Line(P(new Vector2(x, -h)), P(new Vector2(x, h)), 1f, new Color(Holo.r, Holo.g, Holo.b, Mathf.Abs(x) % 6000f < 1f ? 0.34f : 0.12f));
            for (float y = -h; y <= h + 1 && !staged; y += 2000f)
                floor.Line(P(new Vector2(-w, y)), P(new Vector2(w, y)), 1f, new Color(Holo.r, Holo.g, Holo.b, Mathf.Abs(y) % 6000f < 1f ? 0.34f : 0.12f));

            // orbital rings around the wreck nearest the middle (or the middle itself), only over the table
            var o = Vector2.zero;
            float best = float.MaxValue;
            foreach (var r in battle.Rocks)
            {
                var p = new Vector2(r.Pos.X, r.Pos.Y);
                if (r.Name == "Wreck" && p.sqrMagnitude < best) { best = p.sqrMagnitude; o = p; }
            }
            bool On(Vector2 p) => Mathf.Abs(p.x) <= w && Mathf.Abs(p.y) <= h;
            if (staged) stage.Table(new Vector2(w, h), o);
            for (int r = 3000; r <= 30000 && !staged; r += 3000)
            {
                var col = new Color(Holo.r, Holo.g, Holo.b, r % 9000 == 0 ? 0.5f : 0.2f);
                const int n = 160;
                for (int i = 0; i < n; i++)
                {
                    var p0 = o + Dir(i * 360f / n) * r;
                    var p1 = o + Dir((i + 1) * 360f / n) * r;
                    if (On(p0) && On(p1)) floor.Line(P(p0), P(p1), 1f, col);
                }
            }
            for (int a = 0; a < 360 && !staged; a += 5)
            {
                var p0 = o + Dir(a) * 9000f;
                if (On(p0)) floor.Line(P(p0), P(o + Dir(a) * (a % 15 == 0 ? 9800f : 9350f)), 1f, new Color(Holo.r, Holo.g, Holo.b, 0.6f));
            }

            // the edge, with a soft halo, and the projector's light rising off the near edges
            var corners = new[] { top, right, bottom, left };
            for (int i = 0; i < 4; i++)
            {
                floor.Line(corners[i], corners[(i + 1) % 4], 6f, new Color(Holo.r, Holo.g, Holo.b, 0.12f));
                if (staged) continue;
                floor.Line(corners[i], corners[(i + 1) % 4], 2f, new Color(Holo.r, Holo.g, Holo.b, 0.9f));
                floor.Rect(corners[i].x - 3, corners[i].y - 2, 6, 4, Color.white);
            }
            var rise = new Vector2(0f, -70f * scale);
            var lit = new Color(Holo.r, Holo.g, Holo.b, 0.1f);
            var gone = new Color(Holo.r, Holo.g, Holo.b, 0f);
            floor.Quad(left, bottom, bottom + rise, left + rise, lit, lit, gone, gone);
            floor.Quad(bottom, right, right + rise, bottom + rise, lit, lit, gone, gone);
        }

        /// <summary>
        /// Open space: no surface, lattice or rings. The field's limit shows only as faint corner marks and short
        /// dashes along the edges; Look 2 adds small nav crosses every 6 spans, fading away from the middle.
        /// </summary>
        void DrawOpenFloor(float w, float h)
        {
            var edge = new Color(Holo.r, Holo.g, Holo.b, 0.35f);
            var corners = new[] { new Vector2(-w, -h), new Vector2(w, -h), new Vector2(w, h), new Vector2(-w, h) };
            const float arm = 2500f;
            foreach (var c in corners)
            {
                var ix = new Vector2(-Mathf.Sign(c.x), 0f) * arm;
                var iy = new Vector2(0f, -Mathf.Sign(c.y)) * arm;
                floor.Line(P(c), P(c + ix), 2f, edge);
                floor.Line(P(c), P(c + iy), 2f, edge);
            }
            // short ticks along each edge, every 6 spans, so the limit reads without a wall
            var tick = new Color(Holo.r, Holo.g, Holo.b, 0.18f);
            for (float x = -w + 6000f; x < w - 1000f; x += 6000f)
            {
                floor.Line(P(new Vector2(x, -h)), P(new Vector2(x, -h + 600f)), 1f, tick);
                floor.Line(P(new Vector2(x, h)), P(new Vector2(x, h - 600f)), 1f, tick);
            }
            for (float y = -h + 6000f; y < h - 1000f; y += 6000f)
            {
                floor.Line(P(new Vector2(-w, y)), P(new Vector2(-w + 600f, y)), 1f, tick);
                floor.Line(P(new Vector2(w, y)), P(new Vector2(w - 600f, y)), 1f, tick);
            }
            if (Look < 2) return;
            float far = Mathf.Sqrt(w * w + h * h);
            for (float x = -w + 6000f; x < w - 1000f; x += 6000f)
                for (float y = -h + 6000f; y < h - 1000f; y += 6000f)
                {
                    var p = new Vector2(x, y);
                    float a = Mathf.Lerp(0.3f, 0.08f, p.magnitude / far);
                    var col = new Color(Holo.r, Holo.g, Holo.b, a);
                    floor.Line(P(p + new Vector2(-300f, 0f)), P(p + new Vector2(300f, 0f)), 1f, col);
                    floor.Line(P(p + new Vector2(0f, -300f)), P(p + new Vector2(0f, 300f)), 1f, col);
                }
        }

        // ---------------------------------------------------------------- overlay: bases, drift, arcs, sight

        /// <summary>How far a ray from a point runs before a wreck or rock stops it.</summary>
        float ClearRun(Vector2 from, float degrees, float max)
        {
            var d = Dir(degrees);
            float best = max;
            foreach (var r in battle.Rocks)
            {
                var rel = new Vector2(r.Pos.X, r.Pos.Y) - from;
                float t = Vector2.Dot(rel, d);
                if (t <= 0) continue;
                float perp2 = rel.sqrMagnitude - t * t, r2 = (float)r.Radius * r.Radius;
                if (perp2 >= r2) continue;
                best = Mathf.Min(best, t - Mathf.Sqrt(r2 - perp2));
            }
            return Mathf.Max(0f, best);
        }

        /// <summary>One arc of a gun, lit as far as it can see and dimmed where a wreck stands in the way.</summary>
        void Wedge(Vector2 centre, float from, float to, float inner, float range, Color col)
        {
            const float step = 2.5f;
            var dim = new Color(col.r, col.g, col.b, col.a * 0.15f);
            for (float a = from; a < to - 0.01f; a += step)
            {
                float b = Mathf.Min(to, a + step);
                float run = Mathf.Max(inner, Mathf.Min(ClearRun(centre, (a + b) / 2f, range), range));
                under.Quad(Polar(centre, a, inner), Polar(centre, b, inner), Polar(centre, b, run), Polar(centre, a, run), col);
                if (run < range) under.Quad(Polar(centre, a, run), Polar(centre, b, run), Polar(centre, b, range), Polar(centre, a, range), dim);
            }
            // edges bright, over a dark backing, so the reach stands off the backdrop's grid
            var line = new Color(col.r, col.g, col.b, Mathf.Max(0.7f, Mathf.Min(1f, col.a * 6f)));
            under.Line(Polar(centre, from, inner), Polar(centre, from, range), 3f, RingBack);
            under.Line(Polar(centre, to, inner), Polar(centre, to, range), 3f, RingBack);
            for (float a = from; a < to - 0.01f; a += 5f)
                under.Line(Polar(centre, a, range), Polar(centre, Mathf.Min(to, a + 5f), range), 5f, RingBack);
            under.Line(Polar(centre, from, inner), Polar(centre, from, range), 1f, line);
            under.Line(Polar(centre, to, inner), Polar(centre, to, range), 1f, line);
            for (float a = from; a < to - 0.01f; a += 5f)
                under.Line(Polar(centre, a, range), Polar(centre, Mathf.Min(to, a + 5f), range), 2f, line);
        }

        /// <summary><paramref name="jam"/>: reach the guns have lost to jamming (<see cref="OpenBattle.Jam(OpenShip)"/>).</summary>
        void WeaponArcs(Vector2 centre, int heading, int radius, OpenWeapon w, Color col, int jam = 0)
        {
            int reach = Mathf.Max(OpenMath.Span, w.Range - jam);
            if (w.Missile)
            {
                // a launcher reaches every way: just its range
                Ring(under, centre, w.Range, new Color(col.r, col.g, col.b, Mathf.Min(1f, col.a * 6f)), 1f, 2);
                return;
            }
            if (w.Fore) Wedge(centre, heading - 30, heading + 30, radius, reach, col);
            if (w.Sides)
            {
                Wedge(centre, heading + 30, heading + 150, radius, reach, col);
                Wedge(centre, heading - 150, heading - 30, radius, reach, col);
            }
            if (w.Aft) Wedge(centre, heading + 150, heading + 210, radius, reach, col);
        }

        void Redraw()
        {
            under.Clear();
            over.Clear();
            usedCallouts = usedChips = labelOrder = 0;
            showingShot = false;
            aimLabels.Clear();
            moveHint = null;
            bool busy = mode == Mode.Busy;
            if (mode == Mode.Target) ReserveAimSpace();
            bool preview = Previewing(out var pTarget, out var pHit);

            // What the selected card or the hovered ship can reach.
            if (!busy && selected != null && selected.Kind == OpenKind.Fire && !selected.IsOrder)
            {
                var src = battle.Get(selected.SourceId);
                WeaponArcs(shown[src.Id].Pos, src.FacingNow, src.Radius, selected.Weapon, new Color(Lit.r, Lit.g, Lit.b, 0.1f), OpenBattle.Jam(src));
            }
            else if (!busy && selected == null && hoverShip >= 0 && battle.Ships[hoverShip].Side == OpenSide.Enemy)
            {
                var e = battle.Ships[hoverShip];
                foreach (var w in e.Weapons) WeaponArcs(shown[e.Id].Pos, e.Heading, e.Radius, w, new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, 0.08f), OpenBattle.Jam(e));
            }

            // Burn and the turn abilities, hovered or picked: where they take the ship, before you commit
            var shown0 = focus ?? selected;
            if (!busy && shown0 != null) DrawManoeuvre(shown0);

            foreach (var r in battle.Rocks)
                Ring(under, new Vector2(r.Pos.X, r.Pos.Y), r.Radius, new Color(Hazard.r, Hazard.g, Hazard.b, 0.8f), 2f, 2);
            // nebula clouds: a soft violet pool with a dashed rim; shots from or into one reach three spans less.
            // Spore clouds the same, in acid green and thicker: no line of fire passes them.
            foreach (var cl in battle.Clouds)
            {
                var c0 = new Vector2(cl.Pos.X, cl.Pos.Y);
                var tint = cl.Spores > 0 ? AcidCol : Hazard;
                float fill = cl.Spores > 0 ? 0.22f : 0.12f;
                const int n = 36;
                for (int k = 0; k < n; k++)
                {
                    var a = P(Polar(c0, k * 360f / n, cl.Radius));
                    var b2 = P(Polar(c0, (k + 1) * 360f / n, cl.Radius));
                    var mid = P(c0);
                    under.Tri(mid, a, b2, new Color(tint.r, tint.g, tint.b, fill));
                }
                Ring(under, c0, cl.Radius, new Color(tint.r, tint.g, tint.b, 0.55f), 1f, 3);
            }

            // what each enemy will fire at as things stand: a faint red line to each ship its guns will hit. A ship that
            // has got clear of every gun aimed at it leaves a grey line, SLIPPED, so the dodge reads as the dodge it is.
            bool showIntent = !busy && mode != Mode.Over && mode != Mode.Target && !faceMode;
            var threats = (showIntent || (endHover && !busy && mode != Mode.Over)) ? Threats() : null;
            if (showIntent)
                foreach (var en in battle.Ships)
                {
                    if (!en.Alive || en.Side != OpenSide.Enemy || en.IsCraft || en.Id >= shown.Count || !shown[en.Id].Alive) continue;
                    var top = Model(shown[en.Id].Pos) + new Vector2(0f, -en.Radius * U * 0.9f - 26f);
                    bool hotAim = en.Id == hoverShip;
                    shooterShots.Clear();
                    shotTargets.Clear();
                    foreach (var threat in threats)
                    {
                        if (threat.ShooterId != en.Id) continue;
                        shooterShots.Add(threat);
                        if (!shotTargets.Contains(threat.TargetId)) shotTargets.Add(threat.TargetId);
                    }
                    bool slipped = OpenAi.Slipped(battle, en);
                    if (slipped)
                        under.Dashed(P(shown[en.Id].Pos), P(shown[en.IntentTargetId].Pos), 1f, WithA(Muted, hotAim ? 0.8f : 0.4f), 4f, 8f);
                    foreach (int id in shotTargets)
                        under.Dashed(P(shown[en.Id].Pos), P(shown[id].Pos), hotAim ? 2f : 1f, new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, hotAim ? 0.9f : 0.45f), 10f, 8f);
                    if (shooterShots.Count > 0) Callout(top, (slipped ? "SLIPPED  -  NOW " : "") + GunsText(), EnemyCol);
                    else if (slipped) Callout(top, "SLIPPED  -  NO SHOT", Muted);
                    else if (en.IntentTargetId < 0 && en.IntentText != "" && en.IntentText != "CLOSING") Callout(top, en.IntentText, EnemyCol);
                    // where it has declared it will move once it has fired: a dotted track to a ring its own size
                    if (en.IntentMoves)
                    {
                        bool hot = en.Id == hoverShip;
                        var track = new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, hot ? 0.95f : 0.6f);
                        var dest = new Vector2(en.IntentPos.X, en.IntentPos.Y);
                        under.Dashed(P(shown[en.Id].Pos), P(dest), 2f, track, 4f, 6f);
                        Ring(under, dest, en.Radius, track, 2f, 2);
                    }
                }

            // End turn under the pointer: what their guns will take from each of your ships
            if (endHover && threats != null)
                foreach (var s in battle.Ships)
                {
                    if (!s.Alive || s.Side != OpenSide.Player || s.IsCraft || s.Id >= shown.Count) continue;
                    int hull = 0, sh = 0;
                    foreach (var x in threats) if (x.TargetId == s.Id) { hull += x.Hull; sh += x.Absorbed; }
                    if (hull + sh == 0) continue;
                    string what = hull >= s.Hull ? $"LOST  -{hull} HULL" : hull > 0 ? $"-{hull} HULL" : "";
                    if (sh > 0) what += what == "" ? $"SHIELDS TAKE {sh}" : $"  -{sh} SHIELD";
                    Callout(Model(shown[s.Id].Pos) + new Vector2(0f, s.Radius * U * 0.9f + 50f), (forecastApprox ? "ABOUT " : "") + what, hull > 0 ? Skin.Bad : Skin.Cyan);
                }

            // a Cantor's synapse, yours or theirs: a faint teal ring, so you can see who is one mind and who is outside it
            foreach (var cantor in battle.Ships)
            {
                if (!cantor.Alive || cantor.SynapseReach <= 0 || cantor.Id >= shown.Count) continue;
                var teal = Skin.Hex("5fffc8");
                Ring(under, shown[cantor.Id].Pos, cantor.SynapseReach, Skin.Alpha(teal, cantor.Id == hoverShip ? 0.6f : 0.28f), 2f, 3);
            }

            // what a boss has declared for its turn: a ring on the table and what it will do
            foreach (var tele in battle.Telegraphs)
            {
                if (tele.Width > 0)
                {
                    // a charged lane: a violet band from the bow as far as the weapon reaches, the warning at its middle
                    var a0 = new Vector2(tele.Pos.X, tele.Pos.Y);
                    var a1 = new Vector2(tele.To.X, tele.To.Y);
                    var along = (a1 - a0).normalized;
                    var side = new Vector2(-along.y, along.x) * (tele.Width / 2f);
                    var violet = Skin.Hex(Gloss.Hazard);
                    bool hotLane = tele.ShipId == hoverShip;
                    under.Quad(P(a0 + side), P(a1 + side), P(a1 - side), P(a0 - side), Skin.Alpha(violet, hotLane ? 0.3f : 0.18f));
                    under.Line(P(a0 + side), P(a1 + side), 2f, Skin.Alpha(violet, 0.9f));
                    under.Line(P(a0 - side), P(a1 - side), 2f, Skin.Alpha(violet, 0.9f));
                    under.Line(P(a1 + side), P(a1 - side), 2f, Skin.Alpha(violet, 0.9f));
                    under.Dashed(P(a0), P(a1), 1f, Skin.Alpha(violet, 0.5f), 6f, 6f);
                    Callout(P((a0 + a1) * 0.5f) + new Vector2(0f, -14f), tele.Text, violet);
                    continue;
                }
                var where = tele.ShipId >= 0 && tele.ShipId < shown.Count ? shown[tele.ShipId].Pos : new Vector2(tele.Pos.X, tele.Pos.Y);
                var warn = Skin.Alpha(Skin.Hex(Gloss.Hazard), 0.9f);
                Ring(under, where, tele.Radius, warn, 2f, 2);
                Ring(under, where, tele.Radius - 300f, Skin.Alpha(warn, 0.35f), 1f, 2);
                Callout(P(where + new Vector2(0f, -tele.Radius)) + new Vector2(0f, -14f), tele.Text, Skin.Hex(Gloss.Hazard));
            }
            // a shield ring closed but for one side: the open side is lit, the rest is a wall
            foreach (var ringed in battle.Ships)
            {
                if (!ringed.Alive || ringed.GapArc < 0) continue;
                var at = shown[ringed.Id].Pos;
                float r0 = ringed.Radius + 300f, r1 = ringed.Radius + 900f;
                for (int a = 0; a < 4; a++)
                {
                    // sides in the rules' order: fore, starboard, aft, port
                    int mid = ringed.Heading + a * 90;
                    Wedge(at, mid - 45, mid + 45, r0, r1, a == ringed.GapArc ? Skin.Alpha(Skin.Good, 0.35f) : Skin.Alpha(Skin.Cyan, 0.3f));
                }
                Callout(P(at) + new Vector2(0f, -ringed.Radius * U - 34f), "OPEN: " + ArcName((OpenArc)ringed.GapArc).ToUpperInvariant(), Skin.Good);
            }
            // a tether: a taut line from the ship that holds to the ship held, for as long as it lasts
            foreach (var held in battle.Ships)
            {
                if (!held.Alive || held.Tethered <= 0 || held.TetheredBy < 0 || held.TetheredBy >= shown.Count || !battle.Ships[held.TetheredBy].Alive) continue;
                var line = Skin.Alpha(Skin.Hex(Gloss.Danger), 0.7f);
                under.Dashed(P(shown[held.TetheredBy].Pos), P(shown[held.Id].Pos), 2f, line, 3f, 3f);
                Ring(under, shown[held.Id].Pos, held.Radius + 250f, line, 1f, 2);
            }

            int hunted = busy ? -1 : HuntedId();
            for (int i = 0; i < shown.Count; i++)
            {
                var sh = shown[i];
                if (!sh.Alive) continue;
                var ship = battle.Ships[i];
                var col = ship.Side == OpenSide.Player ? PlayerCol : EnemyCol;
                int heading = sh.Heading;
                if (ship.IsCraft)
                {
                    DrawCraft(sh, ship, col, i == hoverShip);
                    continue;
                }
                Ring(under, sh.Pos, ship.Radius, i == hoverShip ? Color.white : col, 2f);
                // what it is suffering, or enjoying: a row of small chips under the ship, an icon and a number each.
                // The words are in the hint line when the ship is hovered.
                if (!busy) StatusChips(P(sh.Pos) + new Vector2(0f, ship.Radius * U * KY * 1.414f + (ship.Side == OpenSide.Player ? 46f : 26f)), ship);
                if (ship.Side == OpenSide.Player && !busy)
                {
                    // its name under the base, and a bright ring and beam when one of its cards is under the pointer
                    var under0 = P(sh.Pos) + new Vector2(0f, ship.Radius * U * KY * 1.414f + 26f);
                    bool lit = i == cardShip;
                    // the commander's quarry (the ship that hurt it most last time) carries the word in the race's pink
                    Callout(under0, ship.Name.ToUpperInvariant() + (ship.Id == hunted ? $"  <color=#{Gloss.Race}>HUNTED</color>" : ""), lit ? CallSignCol : NameCol);
                    if (Waiting(ship) && mode != Mode.Target)
                        Callout(Model(sh.Pos) + new Vector2(0f, -ship.Radius * U * 0.9f - 26f), $"{ship.AP} AP", ActionCol);
                    if (lit)
                    {
                        Ring(under, sh.Pos, ship.Radius + 350f, CallSignCol, 3f);
                        Ring(under, sh.Pos, ship.Radius + 700f, new Color(CallSignCol.r, CallSignCol.g, CallSignCol.b, 0.4f), 1f, 2);
                        var top = Model(sh.Pos);
                        over.Line(P(sh.Pos), top - new Vector2(0f, 40f), 2f, new Color(CallSignCol.r, CallSignCol.g, CallSignCol.b, 0.8f));
                    }
                }
                // the beam of light the model stands on
                var foot = P(sh.Pos);
                if (!Open) under.Quad(foot + new Vector2(-3f, 0f), foot + new Vector2(3f, 0f), foot + new Vector2(1f, -Hover), foot + new Vector2(-1f, -Hover),
                    new Color(Holo.r, Holo.g, Holo.b, 0.45f), new Color(Holo.r, Holo.g, Holo.b, 0.45f), new Color(Holo.r, Holo.g, Holo.b, 0f), new Color(Holo.r, Holo.g, Holo.b, 0f));
                if (i == helm && !busy)
                {
                    Ring(under, sh.Pos, ship.Radius + 180f, new Color(col.r, col.g, col.b, 0.6f), 1f, 3);
                    Brackets(Model(sh.Pos), sh.Img.sprite != null ? sh.Img.sprite.rect.size * (scale * ClassScale(ship.Art) * 0.36f) + new Vector2(10f, 10f) : new Vector2(40f, 40f), CallSignCol);
                }
                under.Line(Polar(sh.Pos, heading, ship.Radius), Polar(sh.Pos, heading, ship.Radius + 420f), 3f, col);

                bool dragging = false;
                int speedNow = ship.Side == OpenSide.Enemy ? ship.Speed : 0;
                if (!busy && speedNow > 0)
                {
                    // Momentum: the course it sweeps when its side's turn ends, an arc if it is coming round.
                    bool mine = ship.Side == OpenSide.Player;
                    var path = new List<Vec>();
                    Stop stop;
                    var end = battle.Trace(ship, heading, heading, speedNow * OpenMath.Span, out stop, path);
                    var endP = new Vector2(end.X, end.Y);
                    // An enemy will turn and change speed before it drifts, so its line is only its present course.
                    var faint = dragging ? Color.white : new Color(col.r, col.g, col.b, mine ? 0.7f : 0.3f);
                    if (!mine) stop = Stop.None;
                    for (int k = 0; k + 1 < path.Count; k++)
                        under.Dashed(P(path[k]), P(path[k + 1]), mine ? 2f : 1f, faint, 8f, 6f);
                    Ring(under, endP, ship.Radius, Crash(stop) ? Skin.Bad : faint, Crash(stop) ? 2f : 1f, 2);
                    if (Crash(stop)) Callout(P(endP) + new Vector2(0, -22), stop == Stop.Edge ? "STOPPED" : "COLLISION", Skin.Bad);
                    else if (stop == Stop.Held) Callout(P(endP) + new Vector2(0, -22), "HOLDS FOR A FRIEND", Skin.Warn);
                }

                // Hull over shields, under the base. Aimed at, it grows and blinks the hull the shot would take.
                var b = P(sh.Pos) + new Vector2(0f, ship.Radius * U * KY * 1.414f);
                float bw = Mathf.Round(ship.Radius * U * 0.8f);
                bool previewed = !busy && preview && pTarget.Id == i;
                float bh = previewed ? 8f : 4f;
                float fullW = bw * 2, now = Mathf.Round(fullW * Mathf.Clamp01(sh.Hull / (float)ship.MaxHull));
                over.Rect(b.x - bw - 1, b.y + 7, bw * 2 + 2, bh + 2, Skin.Ink);
                if (previewed && pHit.Hull > 0)
                {
                    float after = Mathf.Round(fullW * Mathf.Clamp01((sh.Hull - pHit.Hull) / (float)ship.MaxHull));
                    over.Rect(b.x - bw, b.y + 8, after, bh, col);
                    over.Rect(b.x - bw + after, b.y + 8, now - after, bh, previewBlink ? Color.white : WithA(col, 0.35f));
                }
                else over.Rect(b.x - bw, b.y + 8, now, bh, col);

                // Shields by side: arcs round the base, one line per point; a side with none is a red dash.
                // The selected ship and the focused target show their numbers. The side a shot
                // would land on is lit white, and the points the shot would strip off it blink.
                int facing = -1;
                bool aimingAt = previewed;
                if (aimingAt) facing = (int)OpenMath.ArcOf(ship.Pos, ship.Heading, battle.Get(selected.SourceId).Pos);
                if (!busy) ShieldArcs(sh.Pos, ship.Radius, heading, sh.Arcs, i == helm || i == hoverShip || aimingAt, facing, previewed ? pHit.Absorbed : 0);
                // Armor by side, inside the shields: steel plates, one per point, only on the ships whose shield numbers show
                if (!busy && (i == helm || i == hoverShip || aimingAt)) ArmorPlates(sh.Pos, ship, heading, facing, previewed ? pHit.Armored : 0);
            }

            if (!busy && selected != null && selected.IsOrder && selected.Target != OpenTarget.None)
            {
                foreach (var t in battle.Live(selected.Target == OpenTarget.Enemy ? OpenSide.Enemy : OpenSide.Player))
                    Ring(under, shown[t.Id].Pos, t.Radius + 300f, CallSignCol, 2f, 2);
            }
            if (!busy && selected != null && selected.Kind == OpenKind.Fire && !selected.IsOrder)
            {
                var src = battle.Get(selected.SourceId);
                var focused = pTarget ?? AimTarget(src);
                foreach (var t in battle.Live(OpenSide.Enemy))
                {
                    bool clear = battle.ClearShotNow(src, selected, t);
                    if (clear) Ring(under, shown[t.Id].Pos, t.Radius + 300f, Lit, t == focused ? 3f : 1.5f, 2);
                    if (t != focused) continue;
                    var at = Model(shown[t.Id].Pos);
                    if (clear) over.Line(Model(shown[src.Id].Pos), at, 2f, Lit);
                    string prediction, detail = "";
                    Color ink = Lit;
                    if (!clear)
                    {
                        var shot = battle.CheckNow(src, selected.Weapon, t);
                        prediction = shot == Shot.OutOfArc ? "OUT OF ARC" : shot == Shot.OutOfRange ? "OUT OF RANGE" : "PATH BLOCKED";
                        ink = Skin.Warn;
                    }
                    else if (selected.Weapon.Missile)
                    {
                        int gap = Mathf.Max(0, OpenMath.Dist(src.Pos, t.Pos) - t.Radius);
                        int speed = Mathf.Max(1, selected.Weapon.Speed);
                        int turns = Mathf.Max(1, (gap + speed - 1) / speed);
                        prediction = $"EST. IMPACT IN {turns} TURN{(turns == 1 ? "" : "S")}";
                    }
                    else
                    {
                        // The same first hit drives both the blinking pips and the headline.
                        var hit = preview ? pHit : battle.PreviewShot(src, selected, t, expend);
                        prediction = Predict(src, t, hit, out detail);
                        if (hit.Hull >= t.Hull) ink = Skin.Good;
                        else if (hit.Hull == 0 && hit.Absorbed > 0) ink = Skin.Cyan;
                    }
                    ShotLabel(at + new Vector2(0, -t.Radius * U - 48), prediction, detail, ink);
                }
            }
            foreach (var kv in wakes)
            {
                var col = battle.Ships[kv.Key].Side == OpenSide.Player ? Skin.Hex("ffc46a") : Skin.Cyan;
                var list = kv.Value;
                for (int k = 0; k < list.Count; k++)
                {
                    var p = P(list[k]) - new Vector2(0f, Hover * 0.5f);
                    float a = 0.15f + 0.6f * k / Mathf.Max(1, list.Count);
                    over.Rect(Mathf.Round(p.x) - 1, Mathf.Round(p.y) - 1, 3, 2, new Color(col.r, col.g, col.b, a));
                }
            }
            DrawMissiles(busy);
            if (!busy)
            {
                foreach (var g in battle.Live(OpenSide.Player))
                {
                    if (!g.Guarding) continue;
                    // a guard fires from where it stands, the way it faces
                    var ge = g.Pos;
                    foreach (var a in g.Abilities)
                        if (a.Kind == OpenKind.Fire && !a.Weapon.Missile)
                            WeaponArcs(new Vector2(ge.X, ge.Y), g.Heading, g.Radius, a.Weapon, new Color(ActionCol.r, ActionCol.g, ActionCol.b, 0.05f), OpenBattle.Jam(g));
                    Callout(Model(shown[g.Id].Pos) + new Vector2(0, -g.Radius * U - 30), "ON GUARD", ActionCol);
                }
                foreach (var m in battle.Ships)
                    if (m.Alive && m.Marked > 0 && shown[m.Id].Alive) Ring(under, shown[m.Id].Pos, m.Radius + 450f, CallSignCol, 2f);
            }
            if (!busy && mode == Mode.Idle && helm >= 0 && shown[helm].Alive) DrawMove();
            RetireLabels(callouts, usedCallouts);
            RetireLabels(chips, usedChips);
            if (!showingShot && shotBox != null && shotBox.gameObject.activeSelf) shotBox.gameObject.SetActive(false);
        }

        // Reuse the buffer across redraws. Individual missile marks and paths stay visible.
        readonly List<(Vector2 at, OpenMissile missile, int turns, int count)> flightLabels = new List<(Vector2, OpenMissile, int, int)>();

        /// <summary>Salvos in flight: a bright mark at model height, a faint line to the target and, between turns, when they land.</summary>
        void DrawMissiles(bool busy)
        {
            flightLabels.Clear();
            foreach (var kv in flying)
            {
                var (pos, target, mine) = kv.Value;
                var col = mine ? Skin.Hex("ffc46a") : Skin.Hex("ff6a50");
                var at = Model(pos);
                flyStyle.TryGetValue(kv.Key, out string style);
                if (style == "mine")
                {
                    // a mine sits on the table: a spiked mark that blinks, inside the ring an enemy's move must stay out of
                    var on = P(pos);
                    var mw = battle.Missiles.Find(x => x.Id == kv.Key)?.Weapon;
                    Ring(over, pos, mw != null ? mw.Trigger : 2000f, new Color(col.r, col.g, col.b, 0.35f), 1f, 2);
                    for (int i = 0; i < 4; i++) over.Line(on + Dir(i * 45f) * -9f, on + Dir(i * 45f) * 9f, 2f, col);
                    over.Rect(on.x - 3, on.y - 3, 7, 7, col);
                    if (Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.6f) over.Rect(on.x - 1, on.y - 1, 3, 3, Color.white);
                    continue;
                }
                if (style == "seeker")
                {
                    // seekers: a thin dart with a wake, weaving a little
                    var wob = new Vector2(0f, Mathf.Sin(Time.unscaledTime * 9f + kv.Key) * 3f);
                    over.Quad(at + wob + new Vector2(-10, 0), at + wob + new Vector2(0, -4), at + wob + new Vector2(10, 0), at + wob + new Vector2(0, 4), col);
                    over.Quad(at + new Vector2(-16, 0), at + new Vector2(0, -7), at + new Vector2(16, 0), at + new Vector2(0, 7), new Color(col.r, col.g, col.b, 0.18f));
                    over.Rect(at.x + wob.x - 1, at.y + wob.y - 1, 3, 3, Color.white);
                }
                else if (style == "cluster")
                {
                    // a cluster torpedo: one heavy warhead with its bomblets round it
                    over.Quad(at + new Vector2(-16, 0), at + new Vector2(0, -11), at + new Vector2(16, 0), at + new Vector2(0, 11), new Color(col.r, col.g, col.b, 0.25f));
                    over.Quad(at + new Vector2(-10, 0), at + new Vector2(0, -7), at + new Vector2(10, 0), at + new Vector2(0, 7), col);
                    for (int i = 0; i < 4; i++)
                    {
                        var o = at + Dir(i * 90f + Time.unscaledTime * 120f) * 13f;
                        over.Rect(o.x - 1, o.y - 1, 3, 3, Color.white);
                    }
                }
                else
                {
                    over.Quad(at + new Vector2(-12, 0), at + new Vector2(0, -8), at + new Vector2(12, 0), at + new Vector2(0, 8), new Color(col.r, col.g, col.b, 0.25f));
                    over.Quad(at + new Vector2(-7, 0), at + new Vector2(0, -5), at + new Vector2(7, 0), at + new Vector2(0, 5), col);
                    over.Rect(at.x - 1, at.y - 1, 3, 3, Color.white);
                }
                if (target < 0 || target >= shown.Count || !shown[target].Alive) continue;
                over.Dashed(at, Model(shown[target].Pos), 1f, new Color(col.r, col.g, col.b, 0.45f), 4f, 6f);
                if (busy) continue;
                var m = battle.Missiles.Find(x => x.Id == kv.Key);
                if (m == null) continue;
                int turns = battle.TurnsToImpact(m);
                int slot = 0;
                for (; slot < flightLabels.Count; slot++)
                {
                    var group = flightLabels[slot];
                    var first = group.missile;
                    if (first.SourceId != m.SourceId || first.Side != m.Side || first.TargetId != m.TargetId ||
                        first.Name != m.Name || group.turns != turns || (at - group.at).sqrMagnitude > 24f * 24f) continue;
                    flightLabels[slot] = (group.at, first, turns, group.count + 1);
                    break;
                }
                if (slot == flightLabels.Count) flightLabels.Add((at, m, turns, 1));
            }
            foreach (var (at, missile, turns, count) in flightLabels)
            {
                bool mine = missile.Side == OpenSide.Player;
                var col = mine ? Skin.Hex("ffc46a") : Skin.Hex("ff6a50");
                string eta = mode == Mode.Target ? $"{(mine ? "IMPACT" : "INCOMING")} {Mathf.Max(1, turns)}"
                    : mine ? (turns <= 1 ? "IMPACT THIS TURN" : $"IMPACT IN {turns}") : (turns <= 1 ? "INCOMING NEXT TURN" : $"INCOMING IN {turns}");
                if (count > 1) eta = $"{count}x {eta}";
                Callout(at + new Vector2(0, -18), eta, col);
            }
        }

        /// <summary>
        /// The steered ship's move: the ring of how far it can still go, and under the pointer the straight line it would
        /// take (red, with the reason, where something is in the way). While it is being turned: the fan of headings it
        /// may face, the one under the pointer in white.
        /// </summary>
        void DrawMove()
        {
            var s = battle.Ships[helm];
            var c = shown[helm].Pos;
            if (faceMode)
            {
                DrawFacing(s, c);
                return;
            }
            // open space: while a move is being picked, the old table's lattice fades in round the ship, out past its reach
            if (Open && movePreview != null)
            {
                var b = BurnOf(s);
                DrawLocalLattice(c, s.MoveLeft + (b != null ? BurnsLeft(s) * b.Amount * OpenMath.Span : 0) + 3000f);
            }
            if (s.MoveLeft > 0)
            {
                // a faint disc and a dashed edge: everywhere it can go this turn
                var fill = new Color(PlayerCol.r, PlayerCol.g, PlayerCol.b, 0.05f);
                var center = P(c);
                for (int k = 0; k < RingSegments; k++)
                    under.Tri(center, P(c + circle[k] * s.MoveLeft), P(c + circle[k + 1] * s.MoveLeft), fill);
                Ring(under, c, s.MoveLeft, RingBack, 5f, 2);
                Ring(under, c, s.MoveLeft, new Color(PlayerCol.r, PlayerCol.g, PlayerCol.b, 0.85f), 2f, 2);
            }
            // Keep the free ring prominent. Show only the furthest paid boundary until a course is picked.
            var burnCard = BurnOf(s);
            int extra = BurnReach(s);
            if (extra > 0) Ring(under, c, s.MoveLeft + extra, WithA(BurnCol, 0.38f), 1.5f, 3);
            if (movePreview == null) return;
            var to = movePreview.Value;
            var toV = new Vec(Mathf.RoundToInt(to.x), Mathf.RoundToInt(to.y));
            var stop = battle.PathTo(s, s.Pos, toV);
            // a move that would set a mine off is allowed, and drawn as the risk it is
            bool mined = stop == Stop.None && battle.MineOnPath(s, s.Pos, toV);
            int burnsNeeded = BurnsFor(s, to);
            bool burn = burnsNeeded > 0;
            int ap = s.AP - burnsNeeded * (burnCard?.Cost ?? 0);
            int heat = s.Heat + (burnCard != null ? burnsNeeded * battle.HeatCost(burnCard) : 0);
            var col = stop != Stop.None ? Skin.Bad : mined ? Skin.Warn : burn ? BurnCol : Color.white;
            under.Dashed(P(c), P(to), 2f, col, 8f, 6f);
            Ring(under, to, s.Radius, col, 2f, 2);
            int face = dragMove != null && dragHeading >= 0 ? dragHeading : OpenMath.Bearing(s.Pos, toV);
            if (stop == Stop.None)
            {
                // the way it will face there: an arrow while dragging, and its guns' reach from there (key R)
                if (dragMove != null) under.Line(Polar(to, face, s.Radius), Polar(to, face, s.Radius + 1600f), 3f, Color.white);
                if (RangesOn)
                    foreach (var a in s.Abilities)
                        if (a.Kind == OpenKind.Fire && !a.Weapon.Missile && a.Cost <= ap && battle.WhyNot(s, a) == null)
                            WeaponArcs(to, face, s.Radius, a.Weapon, new Color(Lit.r, Lit.g, Lit.b, 0.08f), OpenBattle.Jam(s));
            }
            float spans = (to - c).magnitude / 1000f;
            if (stop == Stop.None)
            {
                // how exposed it would be there when the turn ends
                if (ghostKey != (toV, face, battle.Log.Count, s.Id))
                {
                    ghostKey = (toV, face, battle.Log.Count, s.Id);
                    ghostForecast = OpenAi.Forecast(battle, out _, s.Id, toV, face);
                }
                int guns = 0, loss = 0, soak = 0;
                bool laned = false;
                foreach (var x in ghostForecast) if (x.TargetId == s.Id) { if (x.Lane) laned = true; else guns++; loss += x.Hull; soak += x.Absorbed; }
                int available = battle.GunsAfterMove(s, toV, face, ap);
                string paid = burn ? $"Burn x{burnsNeeded}" : "Free move";
                string hot = heat >= s.HeatCap + OpenBattle.StrainMargin ? "  STRAIN" : heat > s.HeatCap ? "  REDLINE" : "";
                string direction = $"{spans:0.#} spans   {face:000}°";
                string availableText = available == 0 ? "No shots" : $"{available} gun{(available == 1 ? "" : "s")} ready";
                string song = SongChange(s, toV);
                moveHint = $"{(song == "" ? paid + "   " + direction : song)}   {ap} AP left   Heat {heat}/{s.HeatCap}{hot}   {availableText}";

                string danger = mined ? "MINE ON PATH" : laned ? "IN THE LANE"
                    : guns > 0 ? $"UNDER {guns} GUN{(guns == 1 ? "" : "S")}" : "CLEAR OF GUNS";
                if (loss > 0) danger += $"   -{loss} HULL";
                else if (soak > 0) danger += $"   -{soak} SHIELD";
                var at = P(to) + new Vector2(0f, s.Radius * U * 0.7f + 26f);
                if (at.y > ConsoleY + exY - 54f) at.y = P(to).y - s.Radius * U - 34f;
                if (burn) danger = $"BURN  -{s.AP - ap} AP  +{heat - s.Heat} HEAT    " + danger;
                Callout(at, danger, mined || loss > 0 ? Skin.Bad : burn || guns > 0 || laned ? Skin.Warn : Skin.Cyan);
            }
            else moveHint = stop == Stop.Wreck ? "Wreckage blocks this course." : stop == Stop.Edge ? "Outside the field."
                : stop == Stop.Ship ? "An enemy blocks this course." : stop == Stop.Tether ? "Tethered. Stay closer." : "Another ship occupies this spot.";
        }

        /// <summary>
        /// The table's lattice (every 2 spans, stronger every 6) and a faint surface, round a point and fading to
        /// nothing at the given radius, clipped to the field.
        /// </summary>
        void DrawLocalLattice(Vector2 c, float radius)
        {
            float w = battle.HalfWidth, h = battle.HalfHeight;
            const int n = 72;
            for (int k = 0; k < n; k++)
            {
                var a = c + Dir(k * 360f / n) * radius;
                var b = c + Dir((k + 1) * 360f / n) * radius;
                under.Quad(P(c), P(c), P(a), P(b), new Color(0.08f, 0.32f, 0.47f, 0.18f), new Color(0.08f, 0.32f, 0.47f, 0.18f),
                    new Color(0.08f, 0.32f, 0.47f, 0f), new Color(0.08f, 0.32f, 0.47f, 0f));
            }
            const float step = 500f;
            void Run(Vector2 from, Vector2 dir, float length, float strong)
            {
                for (float t = 0; t < length; t += step)
                {
                    var p0 = from + dir * t; var p1 = from + dir * Mathf.Min(t + step, length);
                    var mid = (p0 + p1) / 2f;
                    float fade = 1f - (mid - c).magnitude / radius;
                    if (fade <= 0f) continue;
                    under.Line(P(p0), P(p1), 1f, new Color(Holo.r, Holo.g, Holo.b, strong * fade));
                }
            }
            float x0 = Mathf.Max(-w, Mathf.Ceil((c.x - radius) / 2000f) * 2000f), x1 = Mathf.Min(w, c.x + radius);
            float y0 = Mathf.Max(-h, Mathf.Ceil((c.y - radius) / 2000f) * 2000f), y1 = Mathf.Min(h, c.y + radius);
            float ya = Mathf.Max(-h, c.y - radius), yb = Mathf.Min(h, c.y + radius);
            float xa = Mathf.Max(-w, c.x - radius), xb = Mathf.Min(w, c.x + radius);
            for (float x = x0; x <= x1; x += 2000f)
                Run(new Vector2(x, ya), Vector2.up, yb - ya, Mathf.Abs(x) % 6000f < 1f ? 0.45f : 0.2f);
            for (float y = y0; y <= y1; y += 2000f)
                Run(new Vector2(xa, y), Vector2.right, xb - xa, Mathf.Abs(y) % 6000f < 1f ? 0.45f : 0.2f);
        }

        /// <summary>The headings the steered ship may face: its turn either side of the way it last moved.</summary>
        void DrawFacing(OpenShip s, Vector2 c)
        {
            int limit = OpenBattle.FaceLimit(s);
            float reach = s.Radius + 2600f;
            var fan = new Color(PlayerCol.r, PlayerCol.g, PlayerCol.b, 0.09f);
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = limit >= 180 ? 180f : limit + 22.5f;
                for (float a = 0; a < edge - 0.01f; a += 5f)
                {
                    float b = Mathf.Min(edge, a + 5f);
                    float a0 = s.StartHeading + side * a, a1 = s.StartHeading + side * b;
                    under.Quad(Polar(c, a0, s.Radius), Polar(c, a1, s.Radius), Polar(c, a1, reach), Polar(c, a0, reach), fan);
                }
            }
            for (int a = s.StartHeading - limit; a <= s.StartHeading + limit; a += OpenMath.HeadingStep)
            {
                if (limit >= 180 && a == s.StartHeading + limit) break;
                bool now = OpenMath.Norm(a) == s.Heading, hover = OpenMath.Norm(a) == helmPreview;
                under.Line(Polar(c, a, s.Radius), Polar(c, a, reach), hover ? 3f : now ? 2f : 2f, hover ? Color.white : now ? CallSignCol : WithA(PlayerCol, 0.8f));
            }
            if (helmPreview >= 0)
                Callout(Polar(c, helmPreview, reach + 1400f), $"{helmPreview:000}°", Color.white);
        }

        // Keyboard and pointer have the same initial focus. Hover always wins, even for a blocked shot.
        OpenShip AimTarget(OpenShip src)
        {
            var hover = battle.Get(hoverShip);
            if (hover != null && hover.Alive && hover.Side == OpenSide.Enemy) return hover;
            OpenShip craft = null;
            foreach (var t in battle.Ships)
            {
                if (!battle.ClearShotNow(src, selected, t)) continue;
                if (!t.IsCraft) return t;
                craft ??= t;
            }
            return craft;
        }

        string NoShotReason(OpenShip ship, OpenCard gun)
        {
            bool turn = false;
            foreach (var target in battle.Live(OpenSide.Enemy))
            {
                var shot = battle.CheckNow(ship, gun.Weapon, target);
                if (shot == Shot.Blocked || shot == Shot.Clear) return "PATH BLOCKED. MOVE TO CLEAR THE LINE.";
                if (shot == Shot.OutOfArc && OpenMath.Dist(ship.Pos, target.Pos) - target.Radius <= gun.Weapon.Range + battle.Steady(ship)) turn = true;
            }
            return turn ? "OUT OF ARC. TURN TO BRING A TARGET INTO VIEW." : "OUT OF RANGE. PREVIEW A MOVE.";
        }

        /// <summary>The focused enemy's hull and shield preview.</summary>
        bool Previewing(out OpenShip target, out HitResult r)
        {
            target = null;
            r = default;
            if (mode != Mode.Target || selected == null || selected.Kind != OpenKind.Fire || selected.IsOrder || selected.Weapon.Missile) return false;
            var src = battle.Get(selected.SourceId);
            target = AimTarget(src);
            if (target == null || !battle.ClearShotNow(src, selected, target)) return false;
            r = battle.PreviewShot(src, selected, target, expend);
            return true;
        }

        /// <summary>What a critical would do through that side, for the hit preview.</summary>
        string CritWord(OpenShip target, int arc)
        {
            string what = battle.CritOutcome(target, arc, out var gun);
            return what == "ARMOR BREACHED" ? "BREACH" : what == "ENGINE HIT" ? "ENGINE HIT"
                : what == "GUN OUT" ? $"{gun.Name.ToUpperInvariant()} OUT" : "CRITICAL";
        }

        string Predict(OpenShip from, OpenShip target, HitResult r, out string detail)
        {
            var w = selected.Weapon;
            var arc = OpenMath.ArcOf(target.Pos, target.Heading, from.Pos);
            detail = (w.Shots > 1 ? "FIRST HIT  /  " : "") + ArcName(arc);
            if (r.Band != 0) detail += r.Band > 0 ? "  /  POINT BLANK" : "  /  LONG RANGE";
            if (r.Deflected) return "RING DEFLECTS";
            if (w.Type == OpenDamage.Ion)
            {
                detail += $"  /  IONISED {target.Ionised + w.Stacks}";
                return $"-{r.Absorbed} SHIELDS";
            }
            if (r.Hull > 0 && r.Absorbed > 0) detail += $"  /  -{r.Absorbed} SHIELDS";
            if (r.Armored > 0) detail += $"  /  {r.Armored} BLOCKED";
            else if (w.Type == OpenDamage.Lance && r.Past && PlateOn(target, (int)arc) > 0) detail += "  /  PAST ARMOR";
            if (w.Type == OpenDamage.Plasma && r.Past) detail += $"  /  BURNING {target.Burning + w.Stacks}";
            if (w.Push > 0 && r.Hull < target.Hull) detail += w.PullOnly || pull ? "  /  PULL" : "  /  PUSH";
            if (r.Hull == 0) return r.Absorbed > 0 ? $"-{r.Absorbed} SHIELDS" : r.Armored > 0 ? "ARMOR HOLDS" : "NO DAMAGE";
            string effect = r.Hull >= target.Hull ? "  /  LETHAL" : r.Hull >= OpenBattle.CritThreshold ? "  /  " + CritWord(target, (int)arc) : "";
            return $"{r.Hull} HULL" + effect;
        }

        Image shotBox, shotRule;
        TextMeshProUGUI shotHeadline, shotDetail;
        bool showingShot;

        void ShotLabel(Vector2 at, string headline, string detail, Color ink)
        {
            if (shotBox == null)
            {
                shotBox = Ui.Fill(labelRoot, "Shot", 0, 0, 1, 1, new Color(0.025f, 0.04f, 0.075f, 0.97f));
                shotRule = Ui.Fill(shotBox.transform, "Rule", 0, 0, 1, 2, ink);
                shotHeadline = Ui.Heading(shotBox.transform, "", 16, 0, 0, 1, 34, TextAlignmentOptions.Center);
                shotDetail = Ui.Label(shotBox.transform, "", Skin.Body, 16, Skin.Text, 0, 33, 1, 18, TextAlignmentOptions.Center);
                shotHeadline.textWrappingMode = shotDetail.textWrappingMode = TextWrappingModes.NoWrap;
            }
            showingShot = true;
            shotHeadline.text = headline;
            shotDetail.text = detail;
            shotRule.color = shotHeadline.color = ink;
            float w = Mathf.Ceil(Mathf.Max(shotHeadline.preferredWidth, shotDetail.preferredWidth) / 2) * 2 + 24;
            float h = detail.Length > 0 ? 56 : 36;
            at.x = Mathf.Clamp(at.x, w / 2 - exX + 4, Ui.RefW + exX - w / 2 - 4);
            at.y = Mathf.Clamp(at.y, TopH - exY + h / 2 + 4, ConsoleY + exY - h / 2 - 4);
            // Ship names and armor stay by their arcs. Fit the larger readout and
            // subsequent missile timers around those marks and the ship sprites.
            for (int i = 0; i < shown.Count; i++)
            {
                if (!shown[i].Alive || i == helm) continue;
                var pos = Model(shown[i].Pos);
                float r = Mathf.Max(18, battle.Ships[i].Radius * U);
                aimLabels.Add(new Rect(pos.x - r * 1.5f, pos.y - r, 3 * r, 2 * r));
            }
            at.y = AimLabelY(at, w, h + 4);
            PositionLabel(shotBox.rectTransform, Mathf.Round(at.x - w / 2), Mathf.Round(at.y - h / 2), w, h);
            if (shotRule.rectTransform.sizeDelta.x != w)
            {
                shotRule.rectTransform.sizeDelta = new Vector2(w, 2);
                shotHeadline.rectTransform.sizeDelta = new Vector2(w, 34);
                shotDetail.rectTransform.sizeDelta = new Vector2(w, 18);
            }
        }

        static string ArcName(OpenArc arc) => arc == OpenArc.Fore ? "FORE" : arc == OpenArc.Aft ? "AFT" : arc == OpenArc.Port ? "PORT" : "STARBOARD";


        /// <summary>
        /// What a Burn or a turn ability would do: Burn, the bigger ring the ship would have to move in; Hard About or
        /// Come About, every heading it could then face.
        /// </summary>
        void DrawManoeuvre(OpenCard c)
        {
            var s = c.IsOrder ? (helm >= 0 && helm < battle.Ships.Count ? battle.Ships[helm] : null) : battle.Get(c.SourceId);
            if (s == null || !s.Alive || s.Side != OpenSide.Player || s.Id >= shown.Count) return;
            var at = shown[s.Id].Pos;
            if (c.Kind == OpenKind.Burn)
            {
                // the ring it would have: what is left, and the extra
                int ring = s.MoveLeft + c.Amount * OpenMath.Span;
                Ring(under, at, ring, Color.white, 2f, 3);
                Callout(P(at + Dir(-90f) * ring) + new Vector2(0f, -18f), $"BURN: {ring / 1000f:0.#} SPANS TO MOVE", Color.white);
            }
            else if (c.Kind == OpenKind.Turn)
            {
                // the turn it would have: every heading it could then face
                int limit = System.Math.Min(180, OpenBattle.FaceLimit(s) + c.Amount);
                for (int a = s.StartHeading - limit; a <= s.StartHeading + limit; a += OpenMath.HeadingStep)
                {
                    if (limit >= 180 && a == s.StartHeading + limit) break;
                    bool had = System.Math.Abs(a - s.StartHeading) <= OpenBattle.FaceLimit(s);
                    under.Line(Polar(at, a, s.Radius), Polar(at, a, s.Radius + 2400f), had ? 1f : 3f, had ? PlayerCol : ActionCol);
                }
                Callout(Polar(at, s.StartHeading, s.Radius + 3000f), limit >= 180 ? "TURNS ANY WAY THIS TURN" : $"TURNS UP TO {limit} DEG THIS TURN", ActionCol);
            }
        }

        // Consumed synchronously by either StatusChips or StatusWords.
        readonly List<(string icon, string text, Color col, string words)> statusBuffer = new List<(string, string, Color, string)>();

        /// <summary>A ship's statuses as (icon, what the chip says, colour, the words for the hint line).</summary>
        List<(string icon, string text, Color col, string words)> Statuses(OpenShip ship)
        {
            var list = statusBuffer;
            list.Clear();
            if (ship.Burning > 0) list.Add(("st_fire", ship.Burning.ToString(), Skin.Warn, $"Burning {ship.Burning}"));
            if (ship.Ionised > 0) list.Add(("st_ion", ship.Ionised.ToString(), Skin.Cyan, $"Ionised {ship.Ionised}"));
            if (ship.Marked > 0) list.Add(("st_mark", ship.Marked.ToString(), Skin.Bad, $"Marked {ship.Marked}"));
            if (ship.Corroded > 0) list.Add(("st_acid", ship.Corroded.ToString(), AcidCol, $"Corroded {ship.Corroded}"));
            if (ship.Hushed > 0) list.Add(("st_hush", ship.Hushed.ToString(), HushCol, "Hushed"));
            if (ship.Snared > 0) list.Add(("st_snare", "", AcidCol, "Snared"));
            // no icons of their own yet: the snare's for a line that holds, the hush's for what takes control away
            if (ship.Tethered > 0) list.Add(("st_snare", ship.Tethered.ToString(), Skin.Bad, $"Tethered {ship.Tethered}"));
            if (ship.Jammed > 0) list.Add(("st_hush", ship.Jammed.ToString(), HushCol, $"Jammed {ship.Jammed}"));
            if (ship.Silenced > 0) list.Add(("st_hush", "", HushCol, "Silenced"));
            // an enemy's heat only shows once something has heated it
            if (ship.Side == OpenSide.Enemy && !ship.IsCraft && ship.Heat > 0 && ship.HeatCap > 0)
                list.Add(("st_fire", $"{ship.Heat}/{ship.HeatCap}", Skin.Hex(Gloss.Heat), OpenBattle.Overheated(ship) ? "Overheated: it holds fire on its turn" : $"Heat {ship.Heat} of {ship.HeatCap}"));
            string sides = "", names = "";
            for (int a = 0; a < 4; a++)
            {
                if (!ship.Breached[a]) continue;
                var arc = (OpenArc)a;
                string side = arc == OpenArc.Fore ? "BOW" : arc == OpenArc.Starboard ? "STBD" : ArcName(arc);
                sides += (sides == "" ? "" : "/") + side;
                names += (names == "" ? "" : ", ") + OpenNarration.SideName(arc);
            }
            if (sides != "") list.Add(("st_breach", sides, Skin.BrassLight, "Breached " + names));
            if (ship.Evading > 0) list.Add(("st_evade", "", ship.Side == OpenSide.Player ? PlayerCol : EnemyCol, "Evading"));
            return list;
        }

        /// <summary>The chips, centred on a point: dark backing, icon in the status's colour, number beside it.</summary>
        void StatusChips(Vector2 at, OpenShip ship)
        {
            var list = Statuses(ship);
            if (list.Count == 0) return;
            const float h = 18f, gap = 3f;
            float total = -gap;
            static float Width(string text) => 18f + (text.Length > 0 ? 2f + text.Length * 8f : 0f);
            foreach (var s in list) total += Width(s.text) + gap;
            float x = Mathf.Round(at.x - total / 2f), y = Mathf.Round(at.y - h / 2f);
            foreach (var s in list)
            {
                float width = Width(s.text);
                var chip = RentLabel(chips, ref usedChips, true);
                PositionLabel(chip.Box.rectTransform, x, y, width, h);
                chip.Edge.rectTransform.sizeDelta = new Vector2(width, 2);
                chip.Edge.color = s.col;
                var sprite = ArtLibrary.Instance.Sprite(s.icon);
                if (chip.Icon.sprite != sprite)
                {
                    chip.Icon.sprite = sprite;
                    chip.Icon.enabled = sprite != null;
                    if (sprite != null) chip.Icon.rectTransform.sizeDelta = sprite.rect.size;
                }
                chip.Icon.color = s.col;
                chip.Text.rectTransform.sizeDelta = new Vector2(Mathf.Max(0, width - 19), 14);
                chip.Text.text = s.text;
                chip.Text.color = s.col;
                if (mode == Mode.Target) aimLabels.Add(new Rect(x, y, width, h));
                x += width + gap;
            }
        }

        /// <summary>A ship's statuses in words, for the hint line (the rules words are coloured and explained there).</summary>
        string StatusWords(OpenShip ship)
        {
            var list = Statuses(ship);
            var words = list.Select(s => s.words).ToList();
            if (ship.Feral) words.Insert(0, ship.Side == OpenSide.Enemy ? "Feral: it fires at your nearest ship" : "Feral: an action more, and its guns pick the nearest target");
            else if (battle != null && battle.Boss != null && ship.Id == battle.Boss.CraneId) words.Insert(0, battle.Boss.Stolen.Count > 0 ? $"Destroy it to get back the {battle.Boss.Stolen.Count} it has taken" : "Destroy it and it takes nothing more");
            else if (ship.Side == OpenSide.Enemy && ship.SynapseReach > 0) words.Insert(0, $"Cantor: its synapse reaches {ship.SynapseReach / 1000} spans");
            else if (ship.Side == OpenSide.Enemy && !ship.IsCraft && battle != null && battle.InSynapse(ship)) words.Insert(0, "In synapse");
            return words.Count == 0 ? "" : string.Join(", ", words) + ".  ";
        }

        /// <summary>
        /// The race clock beside the turn: pink two turns before a long fight starts costing ground, red in the last
        /// four turns before both fleets disengage (in a gate, before the gate closes and the run is lost).
        /// </summary>
        void RaceClock()
        {
            string text = "";
            Color col = Skin.Hex(Gloss.Race);
            int left = battle.TurnLimit > 0 ? battle.TurnLimit - battle.Turn + 1 : 99;
            if (battle.Outcome == OpenOutcome.Ongoing && left <= 4)
            {
                text = battle.IsGate ? (left == 1 ? "LAST TURN: THE GATE CLOSES" : $"THE GATE CLOSES IN {left} TURNS") : (left == 1 ? "LAST TURN: BOTH FLEETS DISENGAGE" : $"BOTH FLEETS DISENGAGE IN {left} TURNS");
                col = Skin.Bad;
            }
            else if (battle.RaceDelay > 0 && battle.Turn > battle.RaceTurn)
                text = $"RAN LONG: RIVALS GAIN {battle.RaceDelay / 10f:0.0} NODE";
            else if (battle.RaceDelay > 0 && battle.Turn >= battle.RaceTurn - 1)
                text = $"WIN BY TURN {battle.RaceTurn} OR RIVALS GAIN {battle.RaceDelay / 10f:0.0} NODE";
            raceLabel.text = text;
            raceLabel.color = col;
        }

        string RaceTip()
        {
            string s = battle.RaceDelay > 0 ? $"A fight that runs past turn {battle.RaceTurn} lets both rivals gain {battle.RaceDelay / 10f:0.0} node." : "";
            if (battle.TurnLimit > 0)
                s += (s != "" ? " " : "") + (battle.IsGate ? $"At the end of turn {battle.TurnLimit} the gate closes: the rivals get through first and the run is lost."
                    : $"At the end of turn {battle.TurnLimit} both fleets disengage: nothing is won, and the rivals gain {battle.WithdrawalDelay / 10f:0.0} node.");
            return s;
        }

        /// <summary>A commander on the comms: portrait and line in a strip above the hint, for a few seconds.</summary>
        IEnumerator Comms(string line)
        {
            if (commsRoot != null) Destroy(commsRoot.gameObject);
            var plate = Ui.Plate(root, "Comms", 400, ConsoleY - 10 - 44 - 8 - 72, 1120, 72);
            commsRoot = plate.rectTransform;
            var face = ArtLibrary.Instance.Sprite(battle.CommanderPortrait);
            float x = 12f;
            if (face != null) { Ui.Img(plate.transform, "Face", face, 12, 10, 52, 52, Color.white); x = 76f; }
            Ui.Label(plate.transform, battle.CommanderName.ToUpperInvariant(), Skin.Stencil, 12, Skin.Hex(Gloss.Danger), x, 12, 1100 - x, 16, TextAlignmentOptions.Left);
            var said = Ui.Label(plate.transform, "", Skin.Body, 16, Skin.Text, x, 32, 1100 - x, 24, TextAlignmentOptions.Left);
            said.textWrappingMode = TextWrappingModes.NoWrap;
            var root0 = commsRoot;
            Sfx.Play("sfx_click", 0.6f, 0f);
            if (SettingsPanel.ReduceMotion) said.text = line;
            else
                for (int i = 1; i <= line.Length; i++)
                {
                    said.text = line.Substring(0, i);
                    yield return new WaitForSecondsRealtime(0.025f);
                }
            // real time: a commander's line is read at the same pace however fast the turn plays
            yield return new WaitForSecondsRealtime(1.2f);
            // the line stays up on its own while the fight goes on
            StartCoroutine(CloseComms(root0, 2.3f));
        }

        IEnumerator CloseComms(RectTransform which, float after)
        {
            yield return new WaitForSecondsRealtime(after);
            if (which != null && which == commsRoot) { Destroy(which.gameObject); commsRoot = null; }
        }

        /// <summary>The forecast of the enemy's guns as things stand, worked out again only when the battle has changed.</summary>
        List<OpenAi.Threat> Threats()
        {
            if (forecast == null || forecastAt != battle.Log.Count || forecastTurn != battle.Turn)
            {
                forecast = OpenAi.Forecast(battle, out forecastApprox);
                forecastAt = battle.Log.Count;
                forecastTurn = battle.Turn;
            }
            return forecast;
        }

        readonly List<OpenAi.Threat> shooterShots = new List<OpenAi.Threat>();
        readonly List<int> shotTargets = new List<int>();
        readonly System.Text.StringBuilder gunsBuffer = new System.Text.StringBuilder();

        /// <summary>One enemy's guns in the forecast, by target: "LANCE 4 + BROADSIDE 3 AT SIXTH VERDICT".</summary>
        string GunsText()
        {
            var text = gunsBuffer.Clear();
            foreach (int id in shotTargets)
            {
                if (text.Length > 0) text.Append(";  ");
                bool first = true;
                foreach (var shot in shooterShots)
                {
                    if (shot.TargetId != id) continue;
                    if (!first) text.Append(" + ");
                    text.Append(shot.Weapon);
                    if (shot.Damage > 0) text.Append(' ').Append(shot.Damage);
                    first = false;
                }
                text.Append(" AT ").Append(battle.Get(id).Name);
            }
            return text.ToString().ToUpperInvariant();
        }

        /// <summary>The ship of yours the commander hunts (its quarry from your last meeting), or -1.</summary>
        int HuntedId()
        {
            var hunter = battle.Ships.Find(x => x.IsCommander && x.Alive && x.HuntsId >= 0);
            var quarry = hunter != null ? battle.Get(hunter.HuntsId) : null;
            return quarry != null && quarry.Alive ? quarry.Id : -1;
        }

        // In target mode a missile countdown can land on top of the shot estimate.
        // Keep each label close to its anchor and use the nearest free line.
        readonly List<Rect> aimLabels = new List<Rect>();

        void ReserveAimSpace()
        {
            // Rosters, the active description, the helm ship and live ammunition.
            aimLabels.Add(new Rect(12 - exX, 52 - exY, 352, 70 + battle.Live(OpenSide.Player).Count(s => !s.IsCraft) * 80));
            int count = battle.Ships.Count(s => s.Side == OpenSide.Enemy && !s.IsCraft);
            float strip = Mathf.Min(864f, count * 156f);
            aimLabels.Add(new Rect(Ui.RefW + exX - strip - 20, 50 - exY, strip, 145));
            for (int i = 0; i < shown.Count; i++)
            {
                if (!shown[i].Alive || battle.Ships[i].IsCraft) continue;
                var at = Model(shown[i].Pos);
                // Protect the helm brackets and the center of each sprite. A larger
                // exclusion zone here would push the ship's own name out of place.
                aimLabels.Add(i == helm ? new Rect(at.x - 88, at.y - 38, 176, 74)
                    : new Rect(at.x - 42 * scale, at.y - 16 * scale, 84 * scale, 32 * scale));
            }
            foreach (var missile in flying.Values)
            {
                var at = Model(missile.Pos);
                aimLabels.Add(new Rect(at.x - 18, at.y - 9, 36, 18));
            }
            if (descRoot.Find("Description") is RectTransform pane)
                aimLabels.Add(new Rect(pane.anchoredPosition.x, exY - pane.anchoredPosition.y, pane.rect.width, pane.rect.height));
        }

        float AimLabelY(Vector2 at, float w, float height = 20f)
        {
            float x = at.x - w / 2f;
            for (int i = 0; i <= 24; i++)
            {
                float y = at.y + (i % 2 == 0 ? i / 2 : -(i + 1) / 2) * 21f;
                if (y - height / 2 < 44f - exY || y + height / 2 > ConsoleY + exY - 2f) continue;
                var rect = new Rect(x, y - height / 2, w, height);
                bool taken = false;
                foreach (var other in aimLabels)
                    if (rect.Overlaps(other)) { taken = true; break; }
                if (taken) continue;
                aimLabels.Add(rect);
                return y;
            }
            aimLabels.Add(new Rect(x, at.y - height / 2, w, height));
            return at.y;
        }

        // These belong to labelRoot for this screen's lifetime. Keep separate pools so
        // numbers never inherit an icon or edge, and preserve the original paint order.
        sealed class BattleLabel
        {
            public Image Box, Icon, Edge;
            public TextMeshProUGUI Text;
        }

        readonly List<BattleLabel> callouts = new List<BattleLabel>();
        readonly List<BattleLabel> chips = new List<BattleLabel>();
        int usedCallouts, usedChips, labelOrder;

        BattleLabel RentLabel(List<BattleLabel> pool, ref int used, bool chip)
        {
            if (used == pool.Count)
            {
                var box = Ui.Fill(labelRoot, chip ? "Status" : "Callout", 0, 0, 18, 18, new Color(0.04f, 0.05f, 0.07f, 0.9f));
                var label = new BattleLabel { Box = box };
                if (chip)
                {
                    label.Edge = Ui.Fill(box.transform, "Edge", 0, 16, 18, 2, Color.white);
                    label.Icon = Ui.Img(box.transform, "Icon", null, 3, 2, 12, 12);
                    label.Icon.enabled = false;
                }
                label.Text = Ui.Label(box.transform, "", Skin.Stencil, 12, Color.white, chip ? 17 : 0, chip ? 2 : 3,
                    18, 14, chip ? TextAlignmentOptions.Left : TextAlignmentOptions.Center);
                label.Text.textWrappingMode = TextWrappingModes.NoWrap;
                pool.Add(label);
            }
            return pool[used++];
        }

        void PositionLabel(RectTransform box, float x, float y, float w, float h)
        {
            var pos = new Vector2(x, -y);
            if (box.anchoredPosition != pos) box.anchoredPosition = pos;
            var size = new Vector2(w, h);
            if (box.sizeDelta != size) box.sizeDelta = size;
            if (box.GetSiblingIndex() != labelOrder) box.SetSiblingIndex(labelOrder);
            labelOrder++;
            if (!box.gameObject.activeSelf) box.gameObject.SetActive(true);
        }

        static void RetireLabels(List<BattleLabel> pool, int used)
        {
            for (int i = used; i < pool.Count; i++)
            {
                var obj = pool[i].Box.gameObject;
                if (!obj.activeSelf) break; // the rest of this pool is already parked
                obj.SetActive(false);
            }
        }

        void Callout(Vector2 at, string text, Color col)
        {
            int letters = text.IndexOf('<') < 0 ? text.Length : System.Text.RegularExpressions.Regex.Replace(text, "<[^>]*>", "").Length;
            float w = letters * 8f + 16f;
            // Keep the small shield numbers anchored to the arc they describe.
            if (mode == Mode.Target && text.Length > 2)
            {
                at.x = Mathf.Clamp(at.x, w / 2 - exX + 4, Ui.RefW + exX - w / 2 - 4);
                at.y = Mathf.Clamp(at.y, TopH + 12 - exY, ConsoleY + exY - 12);
                at.y = AimLabelY(at, w);
            }
            else if (mode == Mode.Target) aimLabels.Add(new Rect(at.x - w / 2f, at.y - 10, w, 20));
            var label = RentLabel(callouts, ref usedCallouts, false);
            PositionLabel(label.Box.rectTransform, Mathf.Round(at.x - w / 2f), Mathf.Round(at.y - 9f), w, 18);
            if (label.Text.rectTransform.sizeDelta.x != w) label.Text.rectTransform.sizeDelta = new Vector2(w, 14);
            label.Text.text = text;
            label.Text.color = col;
        }

        // ---------------------------------------------------------------- HUD

        int shownCrew;
        bool endReady;
        int quickVictim = -1;
        static void RememberPointer()
        {
            var button = Mouse.current?.leftButton;
            if (button != null && (button.isPressed || button.wasReleasedThisFrame))
                BattleLauncher.PointerBlockedUntil = Time.realtimeSinceStartupAsDouble + 0.35;
        }

        void RefreshCommand()
        {
            deckLabel.text = $"{battle.Command} OF {battle.MaxCommand} LEFT"
                + (shownCrew >= 0 ? $"\n<color=#{Gloss.CrewColour}>{battle.CrewName.ToUpperInvariant()} {shownCrew}</color>" : "")
                + (battle.Hangar >= 0 ? $"\n{Gloss.Craft.ToUpperInvariant()} {battle.Hangar} IN, {battle.CraftOut(OpenSide.Player)} OUT" : "");
        }

        void Refresh()
        {
            EnsureShown(false); // a ship a boss has just made is on the roster before its arrival has played
            turnLabel.text = "TURN " + battle.Turn;
            RaceClock();
            for (int i = 0; i < pips.Count; i++)
            {
                sockets[i].gameObject.SetActive(i < battle.MaxCommand);
                pips[i].gameObject.SetActive(i < battle.Command);
            }
            if (mode != Mode.Busy) shownCrew = battle.Ordinals;
            RefreshCommand();
            endTurn.interactable = mode != Mode.Busy && mode != Mode.Over;
            nextShip.interactable = mode == Mode.Idle;
            doneShip.interactable = mode == Mode.Idle && helm >= 0 && !doneShips.Contains(helm) && !battle.Get(helm).Guarding;
            UpdateEndStatus();
            PrepareCoach();
            RebuildPanels();
            RebuildHand();
            Redraw();
            ShowHint();
        }

        static Color HoloA(float a) => new Color(Holo.r, Holo.g, Holo.b, a);
        static Color WithA(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>The battle's only panel: a drawn plate with its strip lit in the edge colour, or without the drawn kit a pane of glass with a thin lit edge.</summary>
        static Image Glass(Transform parent, string name, float x, float y, float w, float h, Color edge, float fill = 0.78f)
        {
            var kit = Ui.KitPane(parent, name, x, y, w, h, edge, false);
            if (kit != null) return kit;
            var g = Ui.Fill(parent, name, x, y, w, h, new Color(0.02f, 0.06f, 0.09f, fill));
            Ui.Img(g.transform, "Edge", Skin.Frame, 0, 0, w, h, edge, true);
            return g;
        }

        /// <summary>A key of light: glass with a lit edge and the label in the edge's colour; brighter under the pointer.</summary>
        static Button HoloBtn(Transform parent, string label, float x, float y, float w, float h, System.Action onClick, float size = 12, Color? colour = null)
        {
            var c = colour ?? Holo;
            var img = Ui.KitPane(parent, "Button " + label, x, y, w, h, WithA(c, 1f), true) ?? Glass(parent, "Button " + label, x, y, w, h, WithA(c, 0.75f), 0.85f);
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.5f, 0.5f, 0.5f, 1f);
            colors.selectedColor = colors.normalColor;
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
            btn.colors = colors;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            // the wash under the pointer covers the key's face, not its metal
            var rim = Ui.KitOn ? Ui.FaceInset(img) : new Vector2(2, 2);
            var lit = Ui.Fill(img.transform, "Lit", rim.x, rim.y, w - rim.x * 2, h - rim.y * 2, WithA(c, 0.14f));
            lit.gameObject.SetActive(false);
            var t = Ui.Label(img.transform, label.ToUpperInvariant(), size >= 32 ? Skin.Heading : Skin.Stencil, size >= 32 ? 16 : 12, c, 0, 0, w, h, TextAlignmentOptions.Center);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            var relay = img.gameObject.AddComponent<PointerRelay>();
            relay.Enter = () => lit.gameObject.SetActive(btn.interactable);
            relay.Exit = () => lit.gameObject.SetActive(false);
            if (onClick != null) btn.onClick.AddListener(() => { Sfx.Play("sfx_click"); onClick(); });
            return btn;
        }

        /// <summary>A thin projected bar: a faint track and a fill, no frame.</summary>
        static void ThinBar(Transform parent, float x, float y, float w, float h, float frac, Color col)
        {
            Ui.Fill(parent, "Track", x, y, w, h, new Color(col.r * 0.22f, col.g * 0.22f, col.b * 0.22f, 0.9f));
            float f = Mathf.Round(w * Mathf.Clamp01(frac));
            if (f > 0) Ui.Fill(parent, "Fill", x, y, f, h, col);
        }

        static readonly Color PipOff = new Color(0.25f, 0.26f, 0.3f);

        void RebuildPanels()
        {
            Ui.Clear(panelRoot);
            float y = 60;
            // The fleet: a tag of glass per ship down the left edge; the steered ship's is taller and lit.
            foreach (var s in battle.Ships.Where(x => x.Side == OpenSide.Player && !x.IsCraft))
            {
                bool sel = s.Id == helm;
                var sh = shown[s.Id];
                // a drawn plate has a frame the bottom row of text must clear
                float h = (sel && sh.Alive ? 116f : 64f) + (Ui.KitOn ? 8f : 0f), w = sel ? 340f : 280f;
                var tag = Glass(panelRoot, s.Name, 20f - exX, y, w, h, sel ? HoloA(0.9f) : HoloA(0.25f), sel ? 0.86f : 0.62f);
                if (sel) Ui.Tint(tag, Holo, 0.45f);
                tag.raycastTarget = true;
                var p = tag.transform;
                int id = s.Id;
                tag.gameObject.AddComponent<PointerRelay>().Click = _ => { if (shown[id].Alive && mode == Mode.Idle) SelectHelm(id); };
                if (coach != null && s == suggestedShip) MarkOpportunity(p, w, h);
                if (sh.Alive) VeteranBadge(p, s, w - 8f, Mathf.Round(h / 2f - Insignia.Size / 2f));
                bool waiting = Waiting(s);
                if (sh.Alive)
                {
                    // what the ship is doing, as the colour of the plate's own strip (on glass, a bar down its left edge)
                    var state = waiting ? Skin.Warn : s.Guarding ? ActionCol : sel ? Holo : Skin.Good;
                    if (Ui.KitOn) Ui.Strip(tag, state);
                    else Ui.Fill(p, "Status", 0, 0, sel ? 4 : 3, h, state);
                }
                // the selected ship shows its model, and its numbers move over to make room
                float x0 = 12f;
                if (sel && sh.Alive)
                {
                    // inside the plate's frame, so the hull does not ride over the metal
                    float inset = Ui.KitOn ? 10f : 4f;
                    var clip = Ui.Box(p, "Clip", Ui.KitOn ? 12 : 6, inset, Ui.KitOn ? 86 : 92, h - inset * 2f);
                    clip.gameObject.AddComponent<RectMask2D>();
                    var model = ShipSprite(s.Art, sh.Heading);
                    if (model != null)
                        Ui.Img(clip, "Model", model, Mathf.Round(((Ui.KitOn ? 86 : 92) - model.rect.width) / 2f), Mathf.Round((h - inset * 2f - model.rect.height) / 2f), model.rect.width, model.rect.height);
                    x0 = 104f;
                }
                float tw = w - x0 - 12f, row = sel && sh.Alive ? 40f : 0f;
                var guns = s.Abilities.Where(a => a.Kind == OpenKind.Fire).ToList();
                bool hunted = sh.Alive && s.Id == HuntedId();
                var name = Ui.Label(p, (sh.Alive ? s.Name : s.Name + " - lost").ToUpperInvariant() + (hunted ? $"  <color=#{Gloss.Race}>HUNTED</color>" : ""), Skin.Stencil, 12, !sh.Alive ? Muted : sel ? Skin.Text : NameCol, x0, 8, tw - s.MaxAP * 18 - (sel ? 0 : guns.Count * 10 + 6) - 4, 18);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                if (hunted) Tip.On(tag, "Hunted", $"{battle.CommanderName} wants this ship: it hurt them most when you last met. Their guns favour it: a shot at it wins unless another would take about 3 more hull.", Gloss.Race);
                if (!sh.Alive) { y += h + 8; continue; }
                if (sel)
                {
                    Ui.Label(p, Role(s), Skin.Stencil, 12, Muted, x0, 27, 120, 16);
                    Ui.Label(p, "SELECTED", Skin.Stencil, 12, CallSignCol, x0 + 120, 27, tw - 120, 16, TextAlignmentOptions.Right);
                }
                for (int k = 0; k < s.MaxAP; k++)
                    Ui.Img(p, "AP", Skin.Pip, w - 24 - k * 18, sel ? 48 : 9, 14, 14, k < s.AP ? ActionCol : PipOff);
                if (sel) Ui.Label(p, "ACTIONS", Skin.Stencil, 12, ActionCol, x0, 47, 80, 16);
                // The same clear-shot check drives the roster, coach and weapon tiles.
                for (int k = 0; k < guns.Count; k++)
                {
                    var gun = guns[guns.Count - 1 - k];
                    var pip = Ui.Fill(p, "Gun", w - 20 - s.MaxAP * 18 - 8 - k * 10, sel ? 51 : 12, 8, 8,
                        sh.Alive && TargetList(s, gun).Count > 0 ? Skin.Good : PipOff);
                    pip.raycastTarget = true;
                    Tip.On(pip, gun.Name, "A lit square means this weapon has a clear shot now.");
                }
                ThinBar(p, x0, 32 + row, tw - 78, 6, sh.Hull / (float)s.MaxHull, Skin.Good);
                ThinBar(p, x0, 40 + row, tw - 78, 3, s.Heat / (float)s.HeatCap, Skin.Warn);
                Ui.Label(p, $"{sh.Hull}/{s.MaxHull}", Skin.Mono, 12, Skin.Good, w - 74, 28 + row, 62, 16, TextAlignmentOptions.Right);
                Ui.Label(p, $"MOVE {s.MoveLeft / 1000f:0.#}", Skin.Stencil, 12, Skin.Cyan, x0, 46 + row + (sel ? 10 : 0), 80, 16);
                Ui.Label(p, Status(s), Skin.Stencil, 12, Skin.Text, x0 + 80, 46 + row + (sel ? 10 : 0), tw - 80, 16, TextAlignmentOptions.Right);
                y += h + 8;
            }

            // The enemy: a strip of portraits along the top right, each with its hull and the ship it aims at.
            // Its plate (shields, armor, guns) is on hover, which also lights its arcs on the table.
            var enemies = battle.Ships.Where(x => x.Side == OpenSide.Enemy && !x.IsCraft).ToList();
            // as wide as a name needs, narrower when the enemy is many
            const float EH = 110f, Gap = 8f;
            // A large boss group otherwise covers the last ally in the opening formation.
            float EW = Mathf.Floor(Mathf.Clamp((856f + Gap) / Mathf.Max(1, enemies.Count) - Gap, 96f, 148f));
            float ex = Ui.RefW + exX - 20f - enemies.Count * (EW + Gap) + Gap;
            var aims = new Dictionary<int, int>();
            int echoNumber = 0;
            foreach (var s in enemies)
            {
                // The strip includes lost ships, so each Echo keeps its number after a kill.
                if (s.Echo) echoNumber++;
                var sh = shown[s.Id];
                bool aiming = sh.Alive && s.IntentTargetId >= 0 && battle.Get(s.IntentTargetId).Alive;
                bool dodged = aiming && mode != Mode.Busy && OpenAi.Slipped(battle, s);
                var box = Glass(panelRoot, s.Name, ex, 54, EW, EH, sh.Alive ? WithA(EnemyCol, s.Id == hoverShip ? 1f : 0.55f) : WithA(Muted, 0.25f), sh.Alive ? 0.72f : 0.45f);
                if (sh.Alive) Ui.Tint(box, EnemyCol, s.Id == hoverShip ? 0.75f : 0.5f);
                box.raycastTarget = true;
                var b = box.transform;
                // the portrait keeps inside a drawn plate's frame, as the fleet tags do
                float pad = Ui.KitOn ? 9f : 2f;
                var clip = Ui.Box(b, "Clip", pad, pad, EW - pad * 2f, 60 - pad);
                clip.gameObject.AddComponent<RectMask2D>();
                var model = ShipSprite(s.Art, sh.Heading);
                if (model != null)
                    Ui.Img(clip, "Model", model, Mathf.Round((EW - pad * 2f - model.rect.width) / 2f), Mathf.Round((60 - pad - model.rect.height) / 2f), model.rect.width, model.rect.height,
                        sh.Alive ? Color.white : new Color(0.3f, 0.3f, 0.34f, 0.8f));
                if (sh.Alive)
                {
                    ThinBar(b, Ui.KitOn ? 12 : 8, 64, EW - (Ui.KitOn ? 24 : 16), 5, sh.Hull / (float)s.MaxHull, EnemyCol);
                    // its name (portraits crop the big hulls), and the ship of yours it aims at
                    // a rare variant's name is in gold, the colour of what it pays
                    string caption = s.Name;
                    if (s.Echo)
                    {
                        if (caption.StartsWith("Echo of the ")) caption = caption.Substring("Echo of the ".Length);
                        else if (caption.StartsWith("Echo of ")) caption = caption.Substring("Echo of ".Length);
                        caption = $"E{echoNumber}  {caption}";
                    }
                    var nm = Ui.Label(b, caption.ToUpperInvariant(), Skin.Stencil, 12, Skin.Hex(s.Rare ? Gloss.Relic : Gloss.Plain), 4, 72, EW - 8, 18, TextAlignmentOptions.Center);
                    nm.textWrappingMode = TextWrappingModes.NoWrap;
                    nm.overflowMode = TextOverflowModes.Ellipsis;
                    if (aiming)
                    {
                        var target = battle.Get(s.IntentTargetId);
                        var at = Ui.Label(b, dodged ? "SLIPPED" : "AT " + target.Name.ToUpperInvariant(), Skin.Stencil, 12, dodged ? Muted : EnemyCol, 4, 89, EW - 8, 18, TextAlignmentOptions.Center);
                        at.textWrappingMode = TextWrappingModes.NoWrap;
                        at.overflowMode = TextOverflowModes.Ellipsis;
                        if (!dodged) aims[target.Id] = aims.TryGetValue(target.Id, out var n) ? n + 1 : 1;
                    }
                }
                else Ui.Label(b, "LOST", Skin.Stencil, 12, Muted, 0, 72, EW, 18, TextAlignmentOptions.Center);
                int id = s.Id;
                var relay = box.gameObject.AddComponent<PointerRelay>();
                relay.Enter = () => { if (!shown[id].Alive) return; hoverShip = id; Redraw(); ShowHint(); };
                relay.Exit = () => { if (hoverShip == id) { hoverShip = -1; Redraw(); ShowHint(); } };
                relay.Click = _ => { if (shown[id].Alive) Centre(id); };
                Tip.On(box, s.Name, () => EnemyPlate(s), Gloss.Danger);
                ex += EW + Gap;
            }
            int alive = enemies.Count(s => shown[s.Id].Alive);
            int craft = battle.Ships.Count(s => s.Side == OpenSide.Enemy && s.IsCraft && shown[s.Id].Alive);
            string threat = $"{alive} SHIP{(alive == 1 ? "" : "S")}" + (craft > 0 ? $" + {craft} CRAFT" : "");
            // each card already names its own target; the line only calls out focus fire
            var focus = aims.Where(kv => kv.Value >= 2).OrderByDescending(kv => kv.Value).ToList();
            if (focus.Count > 0)
                threat += "  -  " + string.Join(", ", focus.Select(kv => $"{kv.Value} AIM AT {battle.Get(kv.Key).Name.ToUpperInvariant()}"));
            Ui.Label(panelRoot, threat, Skin.Stencil, 12, EnemyCol, Ui.RefW + exX - 1000, 54 + EH + 8, 980, 14, TextAlignmentOptions.Right);
        }

        /// <summary>An enemy's plate, on hover over its portrait: hull, shields and armor by arc, speed and guns.</summary>
        string EnemyPlate(OpenShip s)
        {
            var sh = shown[s.Id];
            return $"{Hu}Hull {sh.Hull}/{s.MaxHull}{E}\n{Sh}Shields fore {sh.Arcs[0]}, starboard {sh.Arcs[1]}, aft {sh.Arcs[2]}, port {sh.Arcs[3]}{E}\n"
                + $"{Ar}Armor fore {s.Armor[0]}, starboard {s.Armor[1]}, aft {s.Armor[2]}, port {s.Armor[3]}{E}\n{Sh}Speed {s.MaxSpeed} spans{E}\n"
                + string.Join("\n", s.Weapons.Select(w => $"{w.Name}: {Dm}{w.DamageText}{E}, {w.ArcText}, range {w.Range / 1000f:0.#}" + (w.Type == OpenDamage.Lance ? ", ignores armor" : "")))
                + (s.IntentText != "" ? $"\n{Dm}{s.IntentText}{E}" : "");
        }

        /// <summary>Where a ship of yours stands this turn, in one coloured phrase.</summary>
        string Status(OpenShip s)
        {
            if (!shown[s.Id].Alive) return "<color=#8a90a0>LOST</color>";
            battle.DriftEnd(s, out var stop);
            if (Crash(stop)) return "<color=#d9573f>WILL COLLIDE</color>";
            if (Waiting(s) && Targets(s)) return "<color=#f0a040>TARGETS IN REACH</color>";
            if (s.Guarding) return A + "ON GUARD" + E;
            if (s.AP > 0 && !doneShips.Contains(s.Id)) return A + $"{s.AP} ACTION{(s.AP == 1 ? "" : "S")} LEFT" + E;
            return "<color=#8cc47a>READY</color>";
        }

        static string Role(OpenShip s) => s.Flagship ? "FLAGSHIP" : s.Art.EndsWith("frigate") ? "FRIGATE" : s.Art.EndsWith("skiff") ? "OUTRIDER" : s.Radius <= 1000 ? "ESCORT" : "CRUISER";

        // The console's layout: the steered ship on the left, then its abilities, then the fleet orders, command and
        // End Turn. An ability's explanation is a tooltip of glass that rises above its slot.
        const float AbilityX = 420f, SlotY = ConsoleY + 22f;
        /// <summary>Where the fleet orders end: just short of the Command box.</summary>
        const float OrdersEnd = 1448f;
        /// <summary>The fleet orders' slot spacing: full size for three, closer as the fleet gains more.</summary>
        float OrderStep => battle.Orders.Count <= 3 ? 100f : battle.Orders.Count == 4 ? 94f : 90f;
        /// <summary>Where the fleet orders start; the more there are, the further left, and the abilities close up to make room.</summary>
        float OrderX => Mathf.Min(1150f, OrdersEnd - Mathf.Max(1, battle.Orders.Count) * OrderStep + (OrderStep - OrderSize(OrderStep)));
        static float OrderSize(float step) => step >= 100f ? 88f : step - 8f;
        // Slots are 88 px; a ship with more than seven abilities gets smaller ones so the row ends before the orders.
        float SlotSize = 88f, SlotStep = 100f;
        const float DescW = 640f, DescH = 140f;

        /// <summary>
        /// The command bar: the steered ship's card, its abilities as a row of slots (icon, action cost, heat, rest),
        /// and the fleet's orders hand beside it. Clicking an ability or an order uses it, or asks for a target;
        /// hovering one explains it in the panel underneath.
        /// </summary>
        void RebuildHand()
        {
            Ui.Clear(handRoot);
            handViews.Clear();
            handOrder.Clear();
            slotX.Clear();
            slotW.Clear();
            bool live = mode != Mode.Busy && mode != Mode.Over;

            // ---- the steered ship: its card, then its abilities
            var ship = helm >= 0 ? battle.Ships[helm] : null;
            barOrder.Clear();
            if (ship != null && ship.Alive) barOrder.AddRange(ship.Abilities.OrderBy(GroupOf)); // a stable sort: the granted order inside a group
            // a hovered slot that is gone (another ship steered, the order played) explains nothing any more
            if (focus != null && !battle.Orders.Contains(focus) && !barOrder.Contains(focus)) { focus = null; MarkFocus(-1, -1); }
            SlotStep = 100f;
            SlotSize = 88f;
            if (ship != null && ship.Alive)
            {
                ShipCard(ship, live);
                // The abilities, grouped by what they are for: weapons first, then movement, defence and systems, each
                // under its own heading in its own colour. Slots shrink to fit; past ten the groups wrap to a second row.
                const float GroupGap = 14f;
                float Room = OrderX - AbilityX - 20f;
                int n = barOrder.Count, groups = barOrder.Select(GroupOf).Distinct().Count();
                SlotStep = n == 0 ? 100f : Mathf.Min(100f, Mathf.Floor((Room - GroupGap * (groups - 1)) / n));
                bool twoRows = SlotStep < 68f;
                if (twoRows) SlotStep = 68f;
                SlotSize = SlotStep >= 100f ? 88f : SlotStep - 4f;
                float x = AbilityX;
                int row = 0;
                for (int g = 0; g < GroupNames.Length; g++)
                {
                    var members = barOrder.Where(a => GroupOf(a) == g).ToList();
                    if (members.Count == 0) continue;
                    float width = members.Count * SlotStep - (SlotStep - SlotSize);
                    if (twoRows && row == 0 && x > AbilityX && x + width > AbilityX + Room) { row = 1; x = AbilityX; }
                    float headY = ConsoleY + (twoRows ? 4f + row * 86f : 6f), y = twoRows ? headY + 14f : SlotY;
                    // one colour for every group: red, cyan and orange already mean damage, shields and heat on this screen
                    var col = Holo;
                    string head = GroupNames[g];
                    // drawn plates reach a little above their slots: the heading moves up out of their way, and the rule
                    // that tied a group together is not needed over plates that already stand together
                    var title = Ui.Label(handRoot, head, Skin.Stencil, 12, col, x, headY - SlotRim, Mathf.Max(width, 150f), 14);
                    title.textWrappingMode = TextWrappingModes.NoWrap;
                    if (!Ui.KitOn) Ui.Fill(handRoot, "Group", x, y - 3f, width, 1f, WithA(col, 0.55f));
                    foreach (var a in members)
                    {
                        string why = AbilityWhyNot(ship, a);
                        bool fired = a.Kind == OpenKind.Fire && a.Wait > 0;
                        int targets = a.Kind == OpenKind.Fire && why == null ? TargetList(ship, a).Count : 0;
                        bool lit = why == null && live && (a.Kind != OpenKind.Fire || targets > 0);
                        var well = Slot(a, x, y, why == null && live, WithA(col, lit ? 0.85f : why == null ? 0.4f : 0.2f));
                        Ui.Fill(well.transform, "Key", 4, 4, 16, 18, ChipBg);
                        string key = BarKey(a);
                        if (key != "") Ui.Label(well.transform, key, Skin.Stencil, 12, Skin.Text, 4, 6, 16, 14, TextAlignmentOptions.Center);
                        if (coach != null && a == suggestedGun) MarkOpportunity(well.transform, SlotSize, SlotSize);
                        if (a.Kind == OpenKind.Guard) { Ui.Fill(well.transform, "All", SlotSize - 34, 4, 30, 18, ChipBg); Ui.Label(well.transform, "ALL", Skin.Stencil, 12, ActionCol, SlotSize - 34, 6, 30, 14, TextAlignmentOptions.Center); }
                        else
                            for (int k = 0; k < a.Cost; k++)
                                Ui.Img(well.transform, "AP", Skin.Pip, SlotSize - 20 - k * 16, 5, 14, 14, ActionCol);
                        Effect(well.transform, a);
                        int heat = battle.HeatCost(a);
                        if (heat > 0)
                        {
                            // it would take the ship over its heat cap: a red chip, and the plate burns red, so it reads before it is hovered
                            bool redline = why == null && ship.Heat + heat > ship.HeatCap;
                            Ui.Fill(well.transform, "Heat", 4, 24, 24, 16, redline ? Skin.Bad : ChipBg);
                            Ui.Label(well.transform, $"+{heat}", Skin.Stencil, 12, redline ? Color.white : Skin.Warn, 4, 25, 24, 14, TextAlignmentOptions.Center);
                            if (redline && well.transform.parent != handRoot)
                            {
                                var plate = well.transform.parent.GetComponent<Image>();
                                Ui.Strip(plate, Skin.Bad);
                                Ui.Tint(plate, Skin.Bad, 0.35f);
                            }
                        }
                        if (why != null)
                        {
                            // not usable now: dim the slot and say why in a word, in the colour of the cause; a spent gun is struck through
                            Ui.Fill(well.transform, "Off", 4, 4, SlotSize - 8, SlotSize - 8, new Color(0f, 0f, 0f, fired ? 0.6f : 0.45f));
                            if (fired) Ui.Fill(well.transform, "Struck", 6, Mathf.Round(SlotSize / 2f) - 1, SlotSize - 12, 2, WithA(Skin.Bad, 0.8f));
                            Chip(well.transform, Short(ship, a), a.Wait > 0 ? NameCol : a.Kind == OpenKind.Fire && a.Weapon != null && a.Weapon.Disabled > 0 ? Skin.Bad : ship.AP < System.Math.Max(1, a.Cost) ? ActionCol : Muted);
                        }
                        else if (a.Kind == OpenKind.Fire)
                        {
                            // how many enemies this weapon can hit from here, right now; none: ready, but dimmed
                            if (targets == 0) Ui.Fill(well.transform, "Dim", 4, 4, SlotSize - 8, SlotSize - 8, new Color(0f, 0f, 0f, 0.3f));
                            Chip(well.transform, targets == 0 ? "NO SHOT" : $"{targets} IN {(a.Weapon.Missile ? "RANGE" : "ARC")}|{targets} FOES", targets == 0 ? Muted : Skin.Good);
                        }
                        // names wrap onto two lines so neighbours never run together; two rows have no room for them (hover names it)
                        if (!twoRows)
                        {
                            // the smallest slots take the lighter weight, which is narrower: a word like PROJECTOR fits under them only in that
                            var name = Ui.Label(handRoot, a.Name.ToUpperInvariant(), SlotSize < 70f ? Skin.Body : Skin.Stencil, 12, why == null ? Skin.Text : Muted, x - 2, y + SlotSize + 5, SlotSize + 4, 30, TextAlignmentOptions.Top);
                            if (name.preferredWidth > SlotSize + 4 && LongNames.TryGetValue(name.text, out string broken)) name.text = broken;
                        }
                        x += SlotStep;
                    }
                    x += GroupGap - (SlotStep - SlotSize);
                }
            }

            // ---- the fleet's orders, as slots like the abilities, with the command that pays for them
            // every order the fleet has is on the bar, ending at the Command box
            int orders = battle.Orders.Count;
            SlotStep = OrderStep;
            SlotSize = OrderSize(SlotStep);
            float LabelW = Mathf.Min(96f, SlotStep + 2f); // a little wider than the slot, so a long word is not broken
            Ui.Label(handRoot, "FLEET ORDERS", Skin.Stencil, 12, CommandCol, OrderX, ConsoleY + 6 - SlotRim, 120, 14);
            if (!Ui.KitOn) Ui.Fill(handRoot, "Group", OrderX, SlotY - 3f, Mathf.Max(1, orders) * SlotStep - (SlotStep - SlotSize), 1f, WithA(CommandCol, 0.55f));
            for (int i = 0; i < orders; i++)
            {
                var c = battle.Orders[i];
                float x = OrderX + i * SlotStep, y = SlotY;
                string why = battle.WhyNot(c);
                var well = Slot(c, x, y, why == null && live);
                int cost = battle.CostOf(c);
                for (int k = 0; k < cost; k++)
                    Ui.Img(well.transform, "Cost", Skin.Pip, SlotSize - 20 - k * 16, 5, 14, 14, CommandCol);
                Effect(well.transform, c);
                if (cost == 0) Ui.Label(well.transform, "FREE", Skin.Stencil, 12, CommandCol, SlotSize - 44, 5, 38, 14, TextAlignmentOptions.Right);
                if (why != null && live)
                {
                    Ui.Fill(well.transform, "Off", 4, 4, SlotSize - 8, SlotSize - 8, new Color(0f, 0f, 0f, 0.45f));
                    Chip(well.transform, c.Wait > 0 ? (c.Wait == 1 && c.Cooldown == 0 ? "GIVEN" : $"REST {c.Wait}") : cost > battle.Command ? "NO CMD" : "SILENCED", c.Wait > 0 ? NameCol : CommandCol);
                }
                Ui.Label(handRoot, c.Name.ToUpperInvariant(), Skin.Stencil, 12, why == null ? Skin.Text : Muted, x + SlotSize / 2f - LabelW / 2f, y + SlotSize + 5, LabelW, 30, TextAlignmentOptions.Top);
                handOrder.Add(c);
            }
            DrawDescription();
        }

        /// <summary>Names of one long word, and where each breaks when its slot is too narrow for it.</summary>
        static readonly Dictionary<string, string> LongNames = new Dictionary<string, string>
        {
            { "AFTERBURNERS", "AFTER-BURNERS" }, { "AUTOCANNON", "AUTO-CANNON" }, { "CALEFACTOR", "CALE-FACTOR" },
        };

        // The ability bar's groups, in the order they are shown and numbered.
        static readonly string[] GroupNames = { "WEAPONS", "MOVEMENT", "DEFENCE", "SYSTEMS" };
        /// <summary>The steered ship's abilities in the order the bar shows them; the number keys follow it.</summary>
        readonly List<OpenCard> barOrder = new List<OpenCard>();

        static int GroupOf(OpenCard a)
        {
            switch (a.Kind)
            {
                case OpenKind.Fire: case OpenKind.Mine: case OpenKind.Spores: return 0;
                case OpenKind.Burn: case OpenKind.Brake: case OpenKind.Turn: return 1;
                case OpenKind.Shields: case OpenKind.Brace: case OpenKind.Guard: case OpenKind.Repair: case OpenKind.Flak: return 2;
                default: return 3;
            }
        }

        /// <summary>How far a slot's drawn plate reaches outside the slot itself (nothing on glass).</summary>
        static float SlotRim => Ui.KitOn ? 3f : 0f;

        /// <summary>One ability or order slot: a well with the card's picture, the selection frame, click and hover.</summary>
        Image Slot(OpenCard c, float x, float y, bool usable, Color? rim = null)
        {
            var edge = rim ?? (c.IsOrder ? WithA(CommandCol, usable ? 0.6f : 0.22f) : HoloA(usable ? 0.6f : 0.2f));
            // A drawn plate's frame is thick for a slot this small: the plate sits a little outside the slot, and what
            // is drawn on the slot (its number, its cost, its state) keeps the room it had.
            Image well;
            float rimOut = SlotRim;
            if (Ui.KitOn)
            {
                var plate = Glass(handRoot, c.Name, x - rimOut, y - rimOut, SlotSize + rimOut * 2f, SlotSize + rimOut * 2f, edge, 0.85f);
                well = Ui.Fill(plate.transform, "Face", rimOut, rimOut, SlotSize, SlotSize, new Color(0f, 0f, 0f, 0f));
            }
            else well = Glass(handRoot, c.Name, x, y, SlotSize, SlotSize, edge, 0.85f);
            well.raycastTarget = true;
            slotX[c] = x;
            float size = SlotSize; // the bar's slots and the orders' differ in size
            slotW[c] = size;
            var icon = ArtLibrary.Instance.Sprite(Skin.CardArt(c.Art));
            if (icon != null)
                Ui.Img(well.transform, "Icon", icon, Mathf.Round((SlotSize - icon.rect.width) / 2f), Mathf.Round((SlotSize - icon.rect.height) / 2f), icon.rect.width, icon.rect.height, usable ? Color.white : new Color(0.45f, 0.45f, 0.5f));
            if (c == selected) Ui.Img(handRoot, "Selected", Skin.Select, x - 3 - rimOut, y - 3 - rimOut, SlotSize + 6 + rimOut * 2f, SlotSize + 6 + rimOut * 2f, Skin.BrassLight, true);
            var relay = well.gameObject.AddComponent<PointerRelay>();
            relay.Click = _ => OnCard(c);
            relay.Enter = () =>
            {
                focus = c;
                if (coach != null && c == suggestedGun) coach.Inspected = helm;
                DrawDescription();
                MarkFocus(x, y, size);
            };
            relay.Exit = () => { if (focus == c) { focus = null; DrawDescription(); MarkFocus(-1, -1); } };
            return well;
        }

        /// <summary>The number that matters on a slot, in its colour: damage red, shields cyan, hull green, armor steel, heat orange, actions blue.</summary>
        void Effect(Transform well, OpenCard c)
        {
            string text = null; Color col = Skin.Text;
            switch (c.Kind)
            {
                case OpenKind.Fire: case OpenKind.Mine:
                    // one that only pulls, heats or lures has no damage to show
                    if (c.Weapon != null && !c.Weapon.NoDamage) { text = c.Weapon.Damage.ToString(); col = Skin.Bad; }
                    break;
                case OpenKind.Shields: text = "+" + c.Amount; col = Skin.Cyan; break;
                case OpenKind.Repair: text = "+" + c.Amount; col = Skin.Good; break;
                case OpenKind.Brace: case OpenKind.HoldLine: text = "+" + c.Amount; col = ArmorCol; break;
                case OpenKind.Vent: text = "-" + c.Amount; col = Skin.Warn; break;
                case OpenKind.Mark: case OpenKind.Overcharge: text = "+" + c.Amount; col = Skin.Bad; break;
                case OpenKind.Flak: text = c.Amount.ToString(); col = Skin.Bad; break;
                case OpenKind.Rally: text = "+" + c.Amount; col = ActionCol; break;
                case OpenKind.Launch: text = "+" + c.Amount; col = PlayerCol; break;
            }
            if (text == null) return;
            Ui.Fill(well, "Effect", SlotSize - 30, 24, 26, 18, ChipBg);
            Ui.Label(well, text, Skin.Stencil, 12, col, SlotSize - 30, 26, 26, 14, TextAlignmentOptions.Center);
        }

        /// <summary>
        /// A short state along the bottom of a slot, on a dark chip so it reads over the picture. Slots shrink as a ship
        /// gains abilities, so a long state has a shorter wording too, "ALWAYS ON|PASSIVE": the first that fits is shown.
        /// </summary>
        void Chip(Transform well, string text, Color col)
        {
            float room = SlotSize - 8;
            Ui.Fill(well, "Chip", 4, SlotSize - 24, room, 20, ChipBg);
            var t = Ui.Label(well, "", Skin.Stencil, 12, col, 0, SlotSize - 21, SlotSize, 14, TextAlignmentOptions.Center);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            foreach (string wording in text.Split('|'))
            {
                t.text = wording;
                if (t.preferredWidth <= room) break;
            }
        }

        /// <summary>The number key that uses an ability, or nothing past the tenth.</summary>
        string BarKey(OpenCard card)
        {
            int i = barOrder.IndexOf(card);
            return i >= 0 && i < 10 ? ((i + 1) % 10).ToString() : "";
        }

        /// <summary>Why an ability cannot be used, in a word or two (worded for <see cref="Chip"/>).</summary>
        string Short(OpenShip s, OpenCard a)
        {
            if (a.Stolen) return "STOLEN";
            if (a.CrewCost > 0 && a.CrewCost > battle.Ordinals) return "NO CREW";
            if (s.Silenced > 0 && a.Kind != OpenKind.Fire && a.Kind != OpenKind.Passive) return "SILENCED|SILENT";
            if (a.Kind == OpenKind.Fire && a.Weapon != null && a.Weapon.Disabled > 0) return "KNOCKED OUT|OFFLINE";
            if (a.Wait > 0) return a.Cooldown == 0 ? (a.Kind == OpenKind.Fire ? "FIRED" : "USED") : $"REST {a.Wait}";
            if (a.Kind == OpenKind.Passive) return "ALWAYS ON|PASSIVE";
            if (a.Kind == OpenKind.Guard && s.Guarding) return "ON GUARD|ACTIVE";
            if (s.AP < System.Math.Max(1, a.Cost)) return s.AP == 0 ? "NO AP" : $"NEED {a.Cost} AP|LOW AP";
            if (a.Kind == OpenKind.Burn) return "NO ROOM";
            if (a.Kind == OpenKind.Launch) return battle.Hangar <= 0 ? "EMPTY" : "MAX OUT";
            return "NOT NOW";
        }

        Image focusFrame;

        /// <summary>A light frame round the hovered slot, without rebuilding the bar.</summary>
        void MarkFocus(float x, float y, float size = 88f)
        {
            if (focusFrame == null) focusFrame = Ui.Img(descRoot, "Hover", Skin.Select, 0, 0, SlotSize + 6, SlotSize + 6, new Color(1f, 1f, 1f, 0.55f), true);
            focusFrame.gameObject.SetActive(x >= 0);
            if (x >= 0) Ui.Place(focusFrame.rectTransform, x - 3, y - 3, size + 6, size + 6);
        }

        /// <summary>The steered ship, large: its picture, hull, heat, shields, actions, where it stands, and the buttons to finish with it.</summary>
        void ShipCard(OpenShip s, bool live)
        {
            var sh = shown[s.Id];
            // straight on the console's glass: the model on the left, its numbers in a column beside it
            var card = Ui.Box(handRoot, "Ship card", 0, ConsoleY, 400, Ui.RefH - ConsoleY);
            if (compact)
            {
                CompactReadout(card, s, sh);
                ShipControls(card, live);
                return;
            }
            var model = ShipSprite(s.Art, s.Heading);
            if (model != null)
                Ui.Img(card, "Model", model, Mathf.Round(76 - model.rect.width / 2f), Mathf.Round(66 - model.rect.height / 2f), model.rect.width, model.rect.height);
            float nameX = VeteranBadge(card, s, 150, 5) != null ? 180f : 150f;
            Ui.Label(card, s.Name.ToUpperInvariant(), Skin.Stencil, 12, NameCol, nameX, 8, 390f - nameX, 18);
            Ui.Label(card, Role(s), Skin.Stencil, 12, Muted, 150, 25, 240, 16);
            Ui.Label(card, "HULL", Skin.Stencil, 12, Skin.Good, 150, 44, 44, 16);
            ThinBar(card, 196, 48, 130, 8, sh.Hull / (float)s.MaxHull, Skin.Good);
            Ui.Label(card, $"{sh.Hull}/{s.MaxHull}", Skin.Mono, 12, Skin.Good, 330, 44, 56, 16, TextAlignmentOptions.Right);
            Ui.Label(card, "HEAT", Skin.Stencil, 12, Skin.Warn, 150, 60, 44, 16);
            ThinBar(card, 196, 65, 130, 6, s.Heat / (float)s.HeatCap, Skin.Warn);
            Ui.Label(card, $"{s.Heat}/{s.HeatCap}", Skin.Mono, 12, Skin.Warn, 330, 60, 56, 16, TextAlignmentOptions.Right);
            Inspect(card, s, "heat", "Heat", HeatText(s), Gloss.Heat, 150, 60, 238, 17);
            DefenceTable(card, s, sh.Arcs, 150, 79);
            SpeedRow(card, s, live, 150, 127);
            Ui.Label(card, "ACTIONS", Skin.Stencil, 12, ActionCol, 150, 152, 70, 16);
            for (int k = 0; k < s.MaxAP; k++)
                Ui.Img(card, "AP", Skin.Pip, 222 + k * 20, 152, 16, 16, k < s.AP ? ActionCol : PipOff);
            Ui.Label(card, $"{s.AP} OF {s.MaxAP} LEFT", Skin.Stencil, 12, ActionCol, 230 + s.MaxAP * 20, 152, 130, 16);
            Inspect(card, s, "actions", "Actions", "What the ship can still do this turn: each ability costs actions, and moving is free.", Gloss.Actions, 150, 151, 238, 18);
            ShipControls(card, live);
        }

        // The roster already shows the selected ship. Spend the room on costs and state at small sizes.
        void CompactReadout(RectTransform card, OpenShip s, Shown sh)
        {
            var name = Ui.Heading(card, s.Name, 16, 14, 4, 376, 32, TextAlignmentOptions.Left, NameCol);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            Ui.Heading(card, $"Hull {sh.Hull}/{s.MaxHull}", 16, 14, 38, 184, 32, TextAlignmentOptions.Left, Skin.Good);
            Ui.Heading(card, $"Heat {s.Heat}/{s.HeatCap}", 16, 202, 38, 188, 32, TextAlignmentOptions.Left, Skin.Warn);
            ThinBar(card, 14, 72, 174, 5, sh.Hull / (float)s.MaxHull, Skin.Good);
            ThinBar(card, 202, 72, 174, 5, s.Heat / (float)s.HeatCap, Skin.Warn);
            Inspect(card, s, "heat", "Heat", HeatText(s), Gloss.Heat, 202, 38, 184, 40);
            Ui.Heading(card, $"{s.AP} AP", 16, 14, 87, 110, 32, TextAlignmentOptions.Left, ActionCol);
            Ui.Heading(card, $"Move {s.MoveLeft / 1000f:0.#}", 16, 138, 87, 160, 32, TextAlignmentOptions.Left, Skin.Cyan);
            Ui.Label(card, $"TURN {OpenBattle.FaceLimit(s)}°", Skin.Stencil, 12, Skin.Text, 296, 96, 90, 18, TextAlignmentOptions.Right);
            var sides = Ui.Label(card, "SHIELDS / ARMOR BY SIDE", Skin.Stencil, 12, Skin.Cyan, 154, 134, 230, 36, TextAlignmentOptions.Center);
            sides.raycastTarget = true;
            Tip.On(sides, "Shields / armor", () => string.Join("\n", Enumerable.Range(0, 4).Select(i =>
                $"{ArcName((OpenArc)i)}    {sh.Arcs[i]} shields   {PlateOn(s, i)} armor")), Gloss.Shield);
        }

        // Burn is an ability. Undo restores the move that followed it, never the ability.
        readonly Stack<int> undoBurns = new Stack<int>();

        void ShipControls(Transform card, bool live)
        {
            if (!live || !battle.CanUndo) return;
            var undo = HoloBtn(card, "Undo move", 12, 134, 128, 36, TakeBack, 16);
            string who = battle.Get(battle.UndoShip)?.Name ?? "the ship";
            int burns = undoBurns.Count > 0 ? undoBurns.Peek() : 0;
            string paid = burns > 0 ? $" {burns} Burn{(burns == 1 ? "" : "s")} already paid. AP and heat stay spent." : "";
            Tip.On(undo.targetGraphic, "Undo move", $"Restore {who}'s last position and facing.{paid} Backspace or Ctrl+Z.");
        }

        /// <summary>How far the ship can still move this turn and how far it can turn, with what to click.</summary>
        void SpeedRow(Transform card, OpenShip s, bool live, float x, float y)
        {
            int range = OpenBattle.MoveRange(s);
            Ui.Label(card, "MOVE", Skin.Stencil, 12, Skin.Cyan, x, y, 46, 16);
            Ui.Label(card, $"{s.MoveLeft / 1000f:0.#} OF {range / 1000f:0.#} SPANS  -  TURN {OpenBattle.FaceLimit(s)}°", Skin.Stencil, 12, s.MoveLeft > 0 ? Color.white : Muted, x + 46, y, 250, 16);
            Inspect(card, s, "move", "Move", $"Click in the ring to move there; drag to set the facing too. {range / 1000f:0.#} spans this turn, in as many moves as you like; a click just outside the ring goes as far as it can that way. It can then turn up to {OpenBattle.FaceLimit(s)} deg (A and D). Amber rings: how far each Burn would take it.", Gloss.Command, x, y, 238, 17);
        }

        static string HeatText(OpenShip s) => $"{s.Heat} of {s.HeatCap}. Most abilities add Heat. What is over the cap when your turn ends sets the ship Burning, 1 for each point over; {OpenBattle.StrainMargin} or more over costs {OpenBattle.StrainDamage} hull. Vent to cool it.";

        /// <summary>
        /// Shields and armor by side, as a small table: a column for each of fore, starboard, aft and port. A side with
        /// no shields left shows 0 in red: shots from that side go straight to the armor.
        /// </summary>
        void DefenceTable(Transform card, OpenShip s, int[] arcs, float x, float y)
        {
            string[] heads = { "FORE", "STBD", "AFT", "PORT" };
            const float Col = 44f, X0 = 74f;
            for (int a = 0; a < 4; a++)
                Ui.Label(card, heads[a], Skin.Stencil, 12, Muted, x + X0 + a * Col, y, Col, 16, TextAlignmentOptions.Center);
            Ui.Label(card, "SHIELDS", Skin.Stencil, 12, Skin.Cyan, x, y + 15, 72, 16);
            Ui.Label(card, "ARMOR", Skin.Stencil, 12, ArmorCol, x, y + 30, 72, 16);
            for (int a = 0; a < 4; a++)
            {
                Ui.Label(card, arcs[a].ToString(), Skin.Mono, 12, arcs[a] > 0 ? Skin.Cyan : Skin.Bad, x + X0 + a * Col, y + 15, Col, 16, TextAlignmentOptions.Center);
                Ui.Label(card, (s.Armor[a] + s.BraceArmor).ToString(), Skin.Mono, 12, s.BraceArmor > 0 ? Skin.Good : ArmorCol, x + X0 + a * Col, y + 30, Col, 16, TextAlignmentOptions.Center);
            }
            Inspect(card, s, "shields", "Shields", "Each side has its own shields. A hit takes them off the side facing the shooter. Each side gets 1 back at the start of your turn. Cyan lines round the base, one per point.", Gloss.Shield, x, y + 15, 250, 15);
            Inspect(card, s, "armor", "Armor", "After shields, the armor of the side hit takes that much off every hit. Lances ignore it. Brace and Hold the Line add to every side until your next turn. On the table, the steel plates inside a ship's shield lines are its armor, one per point.", "a9b0c0", x, y + 30, 250, 15);
        }

        static readonly System.Text.RegularExpressions.Regex Amounts = new System.Text.RegularExpressions.Regex(@"(?<![\w>])([+-]?\d+)(?= (dmg|damage|Heat|heat|shields?|hull|armor|actions?)(?!\w))");

        /// <summary>Colour the number before a rules word the same as the word: "8 dmg" all red, "+2 Heat" all orange.</summary>
        static string Tint(string text) => Amounts.Replace(text ?? "", m =>
        {
            string w = m.Groups[2].Value.ToLowerInvariant();
            string col = w.StartsWith("d") ? Gloss.Danger : w == "heat" ? Gloss.Heat : w.StartsWith("shield") ? Gloss.Shield : w == "hull" ? Gloss.Hull : w == "armor" ? "a9b0c0" : Gloss.Actions;
            return $"<color=#{col}>{m.Groups[1].Value}</color>";
        });

        /// <summary>The second line of the explanation: how the ability or order plays out on the table.</summary>
        static string HowItWorks(OpenCard c)
        {
            if (c.IsOrder) return "Fleet orders: every one the fleet has is here each turn, paid with Command, and rests after it is given.";
            switch (c.Kind)
            {
                case OpenKind.Launch:
                    return "When the turn ends its craft fly at the marked enemy, or the nearest, and attack from close in.";
                case OpenKind.Sortie:
                    return "Mark an enemy first to send them all at it.";
                case OpenKind.Spores:
                    return "Any arc: the pod is lobbed. The cloud blinds both sides, so a ship inside it can neither be shot nor shoot. Missiles fly through.";
                case OpenKind.Mine:
                    return "Dropped astern. Craft do not set it off. Flak destroys it.";
                case OpenKind.Fire when c.Weapon != null && c.Weapon.Seeker:
                    return $"The salvo flies {c.Weapon.Speed / 1000} spans a turn and homes in. Nothing on the table stops it but flak and a ship on guard.";
                case OpenKind.Fire when c.Weapon != null && c.Weapon.Missile && c.Weapon.Blast > 0:
                    return $"The torpedo flies {c.Weapon.Speed / 1000} spans a turn and homes in. Keep your own ships clear of where it lands.";
                case OpenKind.Fire when c.Weapon != null && c.Weapon.Missile:
                    return $"The salvo flies {c.Weapon.Speed / 1000} spans a turn and homes in. Wrecks in its path stop it.";
                case OpenKind.Fire:
                    return "It fires from where the ship is now, in the arcs it faces now: move or turn first to bring a target in. Wrecks and rocks block the line.";
                case OpenKind.Guard:
                    return "Ends this ship's turn. Until your next turn it fires once: at the first enemy that moves into its arc and range, or at a salvo aimed at it.";
                case OpenKind.Brace:
                    return "The armor lasts until your next turn.";
                case OpenKind.Turn:
                    return "Use it before or after moving: the fan of headings this ship can face widens this turn.";
                case OpenKind.Burn:
                case OpenKind.Brake:
                    return "The white ring shows how far the ship could move with it.";
                default:
                    return "";
            }
        }

        void ToggleExpend()
        {
            if (mode != Mode.Target || selected == null || selected.ExpendCost <= 0 || battle.Ordinals < selected.ExpendCost) return;
            expend = !expend;
            RefreshAim();
        }

        void TogglePull()
        {
            if (mode != Mode.Target || selected?.Weapon == null || selected.Weapon.Push <= 0 || selected.Weapon.PullOnly) return;
            pull = !pull;
            RefreshAim();
        }

        void RefreshAim()
        {
            RebuildHand(); // includes DrawDescription, even when the pointer has not moved
            Redraw();
            ShowHint();
        }

        /// <summary>
        /// The explanation panel: what the hovered (or chosen) ability or order does, what it costs, and what it can
        /// do right now; with nothing hovered, a word on the steered ship and what is left for it.
        /// </summary>
        void DrawDescription()
        {
            if (descRoot == null) return;
            foreach (Transform t in descRoot)
                if (focusFrame == null || t != focusFrame.transform) Destroy(t.gameObject);
            var ship = helm >= 0 && helm < battle.Ships.Count ? battle.Ships[helm] : null;
            var c = focus ?? selected;
            bool was = tooltipShown;
            tooltipShown = c != null && mode != Mode.Busy && mode != Mode.Over;
            if (was != tooltipShown) ShowHint();
            if (!tooltipShown) return; // with nothing hovered, the hint line says what the steered ship can do
            bool order = c.IsOrder;
            // a tooltip of glass rising from the slot, with a stem down to it; as tall as what it has to say
            float sx = slotX.TryGetValue(c, out var at) ? at : AbilityX;
            float x = Mathf.Round(Mathf.Clamp(sx - 20f, 20f, Ui.RefW - DescW - 20f));
            var edge = order ? WithA(CommandCol, 0.8f) : HoloA(0.8f);
            var stem = Ui.Fill(descRoot, "Stem", Mathf.Round(sx + (slotW.TryGetValue(c, out var sw) ? sw : SlotSize) / 2f) - 1, 0, 2, 2, WithA(edge, 0.5f));
            stem.transform.SetAsFirstSibling();
            var pane = Glass(descRoot, "Description", x, 0, DescW, DescH, edge, 0.94f);
            var well = pane.transform;
            well.SetAsFirstSibling();
            const float W = DescW - 28f;
            string why = order ? battle.WhyNot(c) : ship != null ? AbilityWhyNot(ship, c) : null;

            // the name, and what it costs on the same line when both fit; otherwise the costs go under the name
            var face = compact ? Skin.Body : Skin.Stencil;
            int size = compact ? 16 : 12;
            var name = Ui.Label(well, c.Name.ToUpperInvariant(), face, size, order ? CommandCol : NameCol, 14, 10, W, 18);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            var costs = new List<string>();
            if (order) costs.Add(Cmd + (battle.CostOf(c) == 0 ? "FREE" : $"{battle.CostOf(c)} COMMAND") + E);
            else if (c.Kind == OpenKind.Guard) costs.Add(A + "TAKES THE ACTIONS LEFT" + E);
            else if (compact) costs.Add(A + $"{c.Cost} AP" + E);
            else costs.Add(A + $"{c.Cost} ACTION{(c.Cost == 1 ? "" : "S")}" + E);
            int heat = battle.HeatCost(c);
            if (c.Heat > 0) costs.Add(Ht + $"+{heat} HEAT" + E);
            int spend = c.CrewCost + (c == selected && expend ? c.ExpendCost : 0);
            if (spend > 0 && battle.Ordinals >= 0)
            {
                string left = spend <= battle.Ordinals ? $"{battle.Ordinals - spend} LEFT" : $"{battle.Ordinals} AVAILABLE";
                costs.Add($"<color=#{Gloss.CrewColour}>-{spend} {battle.CrewName.ToUpperInvariant()}  ({left})</color>");
            }
            if (c.Kind == OpenKind.Fire) costs.Add(c.Cooldown > 0 ? $"RESTS {c.Cooldown} TURN{(c.Cooldown == 1 ? "" : "S")} AFTER" : "ONCE A TURN");
            else if (c.Cooldown > 0) costs.Add($"RESTS {c.Cooldown} TURN{(c.Cooldown == 1 ? "" : "S")} AFTER");
            string owner = compact || spend > 0 ? "" : order ? "FLEET ORDER  -  " : ship != null ? ship.Name.ToUpperInvariant() + "  -  " : "";
            var cost = Ui.Label(well, owner + string.Join("   ", costs), face, size, Muted, 14, 10, W, 18, TextAlignmentOptions.Right);
            cost.textWrappingMode = TextWrappingModes.NoWrap;
            float ty = 34f;
            if (Mathf.Ceil(name.GetPreferredValues(name.text).x) + 24f + Mathf.Ceil(cost.GetPreferredValues(cost.text).x) > W)
            {
                cost.alignment = TextAlignmentOptions.Left;
                Ui.Place(cost.rectTransform, 14, 30, W, 18);
                ty = 54f;
            }

            // what it does, then how it works, each as tall as its lines
            // A Quiet Engine changes the price printed in the ability's base text too.
            string rules = heat == c.Heat ? c.Text : c.Text?.Replace($"+{c.Heat} Heat", $"+{heat} Heat");
            ty += Fit(Ui.Body(well, Tint(rules), 16, 14, ty, W, 20), W) + 8f;
            string how = HowItWorks(c);
            if (how != "") ty += Fit(Ui.Body(well, how, 16, 14, ty, W, 20, TextAlignmentOptions.TopLeft, Muted), W) + 8f;

            // the line that says what happens now; heat past the cap gets a red band of its own above it
            int over = ship != null && !order ? ship.Heat + heat - ship.HeatCap : 0;
            bool hot = why == null && heat > 0 && over > 0;
            if (hot)
            {
                bool strain = over >= OpenBattle.StrainMargin;
                string head = strain ? "REACTOR STRAIN" : "REDLINE";
                int fire = Mathf.Max(0, over - battle.Perks.StatusWard);
                string effect = strain ? $"costs {Mathf.Min(ship.Hull, OpenBattle.StrainDamage)} hull through shields."
                    : fire > 0 ? $"adds {fire} Burning. Vent first, or end the turn cooler."
                    : "adds no Burning thanks to your protection.";
                string say = $"This takes {ship.Name} to {ship.Heat + heat} of {ship.HeatCap} Heat. Ending the turn {over} over the cap {effect}";
                var band = Ui.Fill(well, "Overheat", 8, ty, DescW - 16, 20, WithA(Skin.Bad, 0.2f));
                var bar = Ui.Fill(well, "Overheat bar", 8, ty, 4, 20, Skin.Bad);
                Ui.Label(well, "!  " + head, Skin.Stencil, 12, Color.white, 20, ty + 6, W - 8, 18);
                float sh = Fit(Ui.Body(well, say, 16, 20, ty + 28, W - 8, 20), W - 8);
                float bh = 28f + sh + 8f;
                band.rectTransform.sizeDelta = new Vector2(DescW - 16, bh);
                bar.rectTransform.sizeDelta = new Vector2(4, bh);
                ty += bh + 8f;
            }

            string line; Color col;
            if (why != null) { line = why.ToUpperInvariant(); col = Skin.Warn; }
            else if (hot) { line = c == selected && mode == Mode.Target ? "CLICK A TARGET TO USE IT ANYWAY.  ESC PUTS IT BACK." : "YOU CAN STILL USE IT: THE HEAT ONLY COUNTS WHEN THE TURN ENDS."; col = Skin.Warn; }
            else if (c == selected && mode == Mode.Target) { line = c.Target == OpenTarget.Ally ? "CLICK ONE OF YOUR SHIPS.  ESC PUTS IT BACK." : "CHOOSE A TARGET.  ESC CANCELS."; col = Skin.BrassLight; }
            else if (!order && c.Kind == OpenKind.Fire && ship != null)
            {
                var list = TargetList(ship, c);
                line = list.Count > 0 ? "CAN HIT NOW:  " + string.Join(",  ", list.Select(t => t.Name.ToUpperInvariant())) : NoShotReason(ship, c);
                col = list.Count > 0 ? Skin.Good : Muted;
            }
            else { line = "READY"; col = Skin.Good; }
            string shortcut = BarKey(c);
            if (shortcut != "" && c != selected) line = $"[{shortcut}]  " + line;

            // a toggle that rides along with the next use sits at the right of that line
            bool toggle = false;
            if (!order && c.ExpendCost > 0 && c == selected && ship != null && battle.Ordinals >= 0 && mode == Mode.Target)
            {
                // Expend: a toggle that rides along with the next use of this ability
                bool can = battle.Ordinals >= c.ExpendCost;
                var btn = HoloBtn(well, expend ? "Expend: on" : "Expend: off", W - 136, ty - 4, 150, 24, ToggleExpend, 12, Skin.Hex(Gloss.CrewColour));
                btn.interactable = can;
                Tip.On(btn.targetGraphic, "Expend", $"Spend {c.ExpendCost} {battle.CrewName} for +{c.ExpendBonus} damage{(c.ExpendIgnoresShields ? ", past shields" : "")}. You have {battle.Ordinals}. Key E.");
                toggle = true;
            }
            if (!order && c == selected && ship != null && mode == Mode.Target && c.Weapon != null && c.Weapon.Push > 0 && !c.Weapon.PullOnly)
            {
                // Push or pull: a toggle that rides along with the next shot of this weapon
                var btn = HoloBtn(well, pull ? "Pull: on" : "Pull: off", W - 136, ty - 4, 150, 24, TogglePull, 12, Skin.Hex(Gloss.Danger));
                btn.gameObject.name = "PullToggle";
                Tip.On(btn.targetGraphic, "Push or pull", $"Off: the target is shoved {c.Weapon.Push / 1000} spans away from this ship. On: it is shoved that far toward this ship. Shoved into a rock it takes {OpenBattle.ShoveRockDamage} damage. Key P.");
                toggle = true;
            }
            if (spend > 0 && spend == battle.Ordinals && why == null)
            {
                line = "NO CREW LEFT AFTER THIS.  ORDERS WILL COST +1 COMMAND.";
                col = Skin.Warn;
            }
            float lw = toggle ? W - 160 : W;
            var status = Ui.Label(well, line, Skin.Stencil, 12, col, 14, ty, lw, 18);
            ty += Mathf.Max(toggle ? 20f : 0f, Fit(status, lw)) + 12f;

            // now the height is known: the pane rises from the console by that much, and the stem reaches down to the slot
            float h = Mathf.Max(DescH - 40f, Mathf.Ceil(ty));
            float y = ConsoleY - h - 12f;
            Ui.Place(pane.rectTransform, x, y, DescW, h);
            var paneEdge = well.Find("Edge") as RectTransform;
            if (paneEdge != null && paneEdge.anchorMin == paneEdge.anchorMax) paneEdge.sizeDelta = new Vector2(DescW, h);
            Ui.Place(stem.rectTransform, stem.rectTransform.anchoredPosition.x, y + h, 2, SlotY - y - h);
            if (hot) HeatPreview(ship, heat);
            // past the cap the ship would have without them: the relics that hold the rest light up
            if (ship != null && !order && heat > 0 && ship.HeatCapFromRelics > 0 && ship.Heat + heat > ship.HeatCap - ship.HeatCapFromRelics)
                DrawSources(descRoot, SourcesOf(ship, "heat"), 20f, ConsoleY - 8f);
        }

        /// <summary>Makes a label as tall as its wrapped lines and returns that height.</summary>
        static float Fit(TextMeshProUGUI t, float w)
        {
            float h = Mathf.Max(18f, Mathf.Ceil(t.GetPreferredValues(t.text, w, 0).y));
            t.rectTransform.sizeDelta = new Vector2(w, h);
            return h;
        }

        /// <summary>
        /// While an ability that would take the steered ship over its heat cap is hovered, its heat bar on the ship card
        /// shows where the heat would go: the bar red and the number it would reach.
        /// </summary>
        void HeatPreview(OpenShip s, int heat)
        {
            int after = s.Heat + heat;
            if (compact)
            {
                Ui.Fill(descRoot, "Heat number", 200, ConsoleY + 37, 190, 42, ChipBg);
                Ui.Heading(descRoot, $"Heat {after}/{s.HeatCap}", 16, 202, ConsoleY + 38, 188, 32, TextAlignmentOptions.Left, Skin.Bad);
                return;
            }
            Ui.Fill(descRoot, "Heat over", 196, ConsoleY + 65, 130, 6, Skin.Bad);
            Ui.Fill(descRoot, "Heat number", 328, ConsoleY + 59, 60, 18, new Color(ChipBg.r, ChipBg.g, ChipBg.b, 1f));
            Ui.Label(descRoot, $"{after}/{s.HeatCap}", Skin.Mono, 12, Skin.Bad, 330, ConsoleY + 60, 56, 16, TextAlignmentOptions.Right);
        }

        /// <summary>What the steered ship can do right now, in a sentence: the hint line when no ability is hovered.</summary>
        string ShipAdvice(OpenShip ship)
        {
            battle.DriftEnd(ship, out var stop);
            var hits = ship.Abilities.Where(a => a.Kind == OpenKind.Fire && battle.WhyNot(ship, a) == null && TargetList(ship, a).Count > 0).Select(a => a.Name).ToList();
            string what = Crash(stop) && !doneShips.Contains(ship.Id)
                ? "change course to avoid a collision."
                : hits.Count > 0 && ship.AP > 0
                    ? $"it can fire now: {string.Join(", ", hits)}. Click one, then an enemy."
                    : ship.Guarding ? "on guard: it fires at the first enemy that moves into its arc, or shoots down a salvo aimed at it."
                    : ship.AP > 0 ? "no clear shot. Preview a move, choose a system or press Done."
                    : "its actions are spent. Set its course if you have not, then Tab to the next ship.";
            return $"<color=#{Gloss.Plain}>{ship.Name}</color>: {what}";
        }

        void Flash(string text, float seconds)
        {
            flash = text;
            upgradeHint = false;
            flashUntil = Time.unscaledTime + seconds;
        }

        void ShowHint()
        {
            if (hint == null) return;
            bool showCoach = false;
            if (mode != Mode.Idle || asking || logRoot != null || helpShade != null || hailing)
                hint.text = "";
            else if (faceMode)
                hint.text = "Choose a heading in the fan. A / D to turn. Esc to keep course.";
            else if (moveHint != null) hint.text = moveHint;
            else if (Time.unscaledTime < endConfirmUntil) hint.text = flash;
            else if (hoverShip >= 0 && battle.Ships[hoverShip].Side == OpenSide.Enemy)
            {
                var e = battle.Ships[hoverShip];
                hint.text = $"<color=#d9573f>{e.Name.ToUpperInvariant()}</color>  " + (battle.Boss != null && e.Id == battle.Boss.CoreId ? Bosses.Describe(battle) + "  " : "") + StatusWords(e) + string.Join("  ", e.Weapons.Select(w => $"{w.Name}: {w.DamageText}, {w.ArcText}, range {w.Range / 1000}." + (w.Type == OpenDamage.Lance ? " Ignores armor." : w.Type == OpenDamage.Plasma && w.Stacks > 0 ? $" Burning {w.Stacks} past shields." : w.Type == OpenDamage.Ion ? $" Strips shields, Ionised {w.Stacks}." : w.Type == OpenDamage.Acid && w.Stacks > 0 ? $" Corroded {w.Stacks} where it reaches the plating." : "") + (w.Missile ? $" Flies {w.Speed / 1000} spans a turn." : "") + (w.Seeker ? " Seeker: wrecks do not stop it." : "") + (w.Blast > 0 ? $" Bursts: {w.BlastDamage} to every other ship within {w.Blast / 1000} spans." : "") + EnemyFamily(w)))
                    + (e.MineEvery > 0 && e.MineWeapon != null ? $"  Minelayer: every {e.MineEvery} turns it lays a Mine astern, {e.MineWeapon.Damage} dmg to every ship within {e.MineWeapon.Blast / 1000} spans of it." : "")
                    + (e.FlakReach > 0 ? $"  Flak: each turn it shoots down one salvo and hits every craft within {e.FlakReach / 1000} spans." : "")
                    + (e.Spotter > 0 ? $"  Spotter: every third turn the ship it aims at is Marked {e.Spotter}." : "")
                    + "  It fires first, then moves to the ring it shows.";
            }
            else if (Time.unscaledTime < flashUntil) hint.text = flash;
            else if (coach != null && coachHint != null && (suggestedGun == null || coach.Inspected != helm))
            {
                hint.text = coachHint;
                showCoach = true;
            }
            else if (helm >= 0 && battle.Ships[helm].Alive) hint.text = StatusWords(battle.Ships[helm]) + ShipAdvice(battle.Ships[helm]);
            else hint.text = "Pick a ship, click in its ring to move it, then click which way it faces.";
            bool visible = hint.text != "" && !tooltipShown;
            if (cue != null) cue.gameObject.SetActive(visible && showCoach);
            skipCoach.gameObject.SetActive(showCoach);
            // Short decisions get the larger baked face. Long descriptions keep their normal size.
            float width = showCoach ? 972f : 1092f;
            hint.rectTransform.sizeDelta = new Vector2(width, 44f);
            bool prominent = visible && (showCoach || faceMode || moveHint != null || endConfirmUntil > Time.unscaledTime
                || upgradeHint && hint.text == flash && Time.unscaledTime < flashUntil);
            hint.font = Skin.ForScreen(prominent ? Skin.Heading : Skin.Body);
            hint.fontSize = Skin.Snap(prominent ? Skin.Heading : Skin.Body, 16);
            hint.fontStyle = prominent ? FontStyles.UpperCase : FontStyles.Normal;
            if (prominent && hint.GetPreferredValues(hint.text).x > width)
            {
                hint.font = Skin.ForScreen(Skin.Body);
                hint.fontSize = Skin.Snap(Skin.Body, 16);
                hint.fontStyle = FontStyles.Normal;
            }
            hint.color = showCoach ? Skin.BrassLight : Skin.Text;
            endStatus.gameObject.SetActive(!showCoach && !faceMode && moveHint == null && Time.unscaledTime >= endConfirmUntil);
            hintGlass.gameObject.SetActive(visible);
        }

        // ---------------------------------------------------------------- input

        // ---------------------------------------------------------------- feel: shake, flashes, sparks, engine light
        // Feedback only: none of it touches the battle, and all of it returns to rest. Three sizes keep a fight in
        // proportion: small (a shield tick, armor holding), medium (a hit, by its damage), large (a kill, a critical).

        /// <summary>A short-lived effect on the table: a ring spreading on the surface, or sparks thrown from a model.</summary>
        sealed class Burst
        {
            public Vector2 Plane;
            public float Born, Life, Radius;
            public Color Col;
            public bool Sparks;
            public int Count;
            /// <summary>An arc burst: a flash along one side of a ship, from A0 to A1 degrees.</summary>
            public bool Arc;
            public float A0, A1;
        }

        ShapeGraphic fx;
        RectTransform[] shaken;
        Vector2[] shakenHome;
        Vector2 shakeNow;
        float trauma, shakeClock;
        bool fxDrawn;
        readonly List<Burst> bursts = new List<Burst>();
        /// <summary>Ships under way right now: their engines are lit.</summary>
        readonly HashSet<int> thrusting = new HashSet<int>();
        readonly HashSet<(OpenEventKind kind, int id)> moving = new HashSet<(OpenEventKind, int)>();
        /// <summary>Ships tinted by a hit: until when, how long, and in what colour.</summary>
        readonly Dictionary<int, (float Until, float Life, Color Col)> flashed = new Dictionary<int, (float, float, Color)>();

        static bool ShakeOn => SettingsPanel.Shake;
        static bool FlashOn => SettingsPanel.Flash;

        /// <summary>Shake the table: hits add to it, it dies away by itself, and big hits shake far more than small ones.</summary>
        void Jolt(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        /// <summary>Knock a ship's sprite <paramref name="pixels"/> along the line from <paramref name="from"/> to it (negative: back toward it). Off with the shake.</summary>
        void Recoil(Shown sh, Vector2 from, float pixels)
        {
            if (!ShakeOn || !sh.Alive) return;
            var dir = Model(sh.Pos) - Model(from);
            if (dir.sqrMagnitude < 1f) return;
            sh.Kick = dir.normalized * pixels;
            sh.KickAt = Time.unscaledTime;
        }

        /// <summary>Play a sound panned to where it happens on the table: a shot on the left of the screen is heard on the left.</summary>
        void Hear(string clip, Vector2 plane, float volume = 1f) => Sfx.Play(clip, volume, Mathf.Clamp((P(plane).x - Cx) / 900f, -1f, 1f));

        void RingBurst(Vector2 plane, float radius, Color col, float life = 0.4f, float delay = 0f)
            => bursts.Add(new Burst { Plane = plane, Radius = radius, Col = col, Life = life, Born = Time.unscaledTime + delay });

        void SparkBurst(Vector2 plane, int count, Color col, float life = 0.35f, float delay = 0f)
            => bursts.Add(new Burst { Plane = plane, Radius = 30f + count * 2f, Col = col, Life = life, Born = Time.unscaledTime + delay, Sparks = true, Count = count });

        void Tint(int ship, Color col, float life = 0.2f)
        {
            if (FlashOn) flashed[ship] = (Time.unscaledTime + life, life, col);
        }

        /// <summary>What an enemy gun of the newer families does, in a line for the hint under its name.</summary>
        static string EnemyFamily(OpenWeapon w)
            => (w.Pierce > 0 ? $" Goes on through to the next of your ships behind within {w.Pierce / 1000} spans, for half." : "")
             + (w.Jumps > 0 ? $" Jumps to your nearest other ship within {w.JumpReach / 1000} spans for 1 less, up to {w.Jumps} times." : "")
             + (w.HeatDealt > 0 ? $" Your ship gains {w.HeatDealt} Heat." : "")
             + (w.Push > 0 ? $" Shoved {w.Push / 1000} spans {(w.PullOnly ? "toward it" : "away")}; into a rock: {OpenBattle.ShoveRockDamage} dmg." : "")
             + (w.Tether > 0 ? $" Tethered {w.Tether}." : "");

        /// <summary>
        /// A status or a boost landing on a ship. Most are a line of text; the ones that change what a ship can do get
        /// their own colour and a mark on the ship, and an enemy shutting down from heat gets the most.
        /// </summary>
        IEnumerator BoostShown(OpenEvent e, Shown sh)
        {
            string t = e.Text ?? "";
            var at = P(sh.Pos) + new Vector2(0, -60);
            float radius = battle.Ships[e.ShipId].Radius;
            Color danger = Skin.Hex(Gloss.Danger), hazard = Skin.Hex(Gloss.Hazard), heat = Skin.Hex(Gloss.Heat);
            if (t.StartsWith("BOSS  "))
            {
                // a boss changes the fight: said large, with the table shaking, and kept in the hint line
                string say = t.Substring(6);
                Floater(Model(sh.Pos) + new Vector2(0, -110), say, Skin.Hex(Gloss.Hazard), e.Amount == 1 && say.Contains("DEEPENS") ? 36 : 24, true);
                RingBurst(sh.Pos, radius + 2500f, Skin.Hex(Gloss.Hazard), 0.7f);
                RingBurst(sh.Pos, radius + 1200f, Color.white, 0.5f, 0.1f);
                Jolt(say.Contains("DEEPENS") ? 0.7f : 0.25f);
                Hear(say.Contains("DEEPENS") ? "sfx_crit" : "sfx_shield", sh.Pos);
                Flash(Bosses.Short(battle), 8f);
                hint.text = flash;
                yield return new WaitForSeconds(say.Contains("DEEPENS") ? 0.8f : 0.35f);
            }
            else if (t.StartsWith("OVERHEATED"))
            {
                Floater(Model(sh.Pos) + new Vector2(0, -70), "OVERHEATED", heat, 24, true);
                Floater(at + new Vector2(0, 26), "HOLDS FIRE", Muted, 12);
                SparkBurst(sh.Pos, 14, heat, 0.6f);
                RingBurst(sh.Pos, radius + 900f, heat, 0.5f);
                Tint(e.ShipId, new Color(1f, 0.6f, 0.25f), 0.4f);
                Jolt(0.3f);
                Hear("sfx_overheat", sh.Pos);
                yield return new WaitForSeconds(0.45f);
            }
            else if (t.StartsWith("TETHERED"))
            {
                // the line goes out from the ship that holds it and snaps taut
                Floater(at, t, danger, 12);
                if (e.TargetId >= 0 && e.TargetId < shown.Count)
                {
                    var from = shown[e.TargetId];
                    Hear("sfx_click", sh.Pos);
                    for (float k = 0; k < 0.16f; k += Time.deltaTime)
                    {
                        Redraw();
                        over.Line(Model(from.Pos), Vector2.Lerp(Model(from.Pos), Model(sh.Pos), k / 0.16f), 2f, danger);
                        yield return null;
                    }
                }
                RingBurst(sh.Pos, radius + 300f, danger, 0.3f);
                Recoil(sh, e.TargetId >= 0 && e.TargetId < shown.Count ? shown[e.TargetId].Pos : sh.Pos, -3f);
                Redraw();
                yield return new WaitForSeconds(0.2f);
            }
            else if (t.StartsWith("JAMMED") || t == "SILENCED")
            {
                Floater(at, t, hazard, 12);
                SparkBurst(sh.Pos, 8, hazard, 0.4f);
                RingBurst(sh.Pos, radius + 500f, hazard, 0.35f);
                Tint(e.ShipId, new Color(0.7f, 0.55f, 1f), 0.3f);
                Hear("sfx_type", sh.Pos);
                yield return new WaitForSeconds(0.25f);
            }
            else if (t.StartsWith("+") && t.Contains("HEAT"))
            {
                Floater(at, t, heat, 12);
                SparkBurst(sh.Pos, 6, heat, 0.35f);
                Tint(e.ShipId, new Color(1f, 0.65f, 0.3f), 0.25f);
                yield return new WaitForSeconds(0.2f);
            }
            else if (t.StartsWith("BOARDED"))
            {
                Floater(at, t, danger, 12);
                SparkBurst(sh.Pos, 10, danger, 0.4f);
                Tint(e.ShipId, new Color(1f, 0.3f, 0.25f), 0.3f);
                Jolt(0.2f);
                Hear("sfx_crit", sh.Pos, 0.6f);
                yield return new WaitForSeconds(0.3f);
            }
            else if (t.StartsWith("STRIPPED"))
            {
                // the crane takes a weapon: a line from the crane, a hard jolt, and it stays said in the hint line
                if (e.TargetId >= 0 && e.TargetId < shown.Count) under.Dashed(P(shown[e.TargetId].Pos), P(sh.Pos), 3f, Skin.Hex(Gloss.Hazard), 6f, 4f);
                Floater(at, t, danger, 24, true);
                SparkBurst(sh.Pos, 14, Skin.Brass, 0.5f);
                Tint(e.ShipId, new Color(1f, 0.3f, 0.25f), 0.4f);
                Jolt(0.45f);
                Hear("sfx_crit", sh.Pos);
                Flash("<color=#d9573f>" + t.Substring(10) + ".</color> " + Bosses.Short(battle), 8f);
                yield return new WaitForSeconds(0.6f);
            }
            else if (t.EndsWith(" RETURNED") || t.StartsWith("SALVAGE"))
            {
                Floater(at, t, t.StartsWith("SALVAGE") ? Skin.Brass : Skin.Good, t.StartsWith("SALVAGE") ? 12 : 24, !t.StartsWith("SALVAGE"));
                RingBurst(sh.Pos, radius + 400f, t.StartsWith("SALVAGE") ? Skin.Brass : Skin.Good, 0.4f);
                Hear("sfx_shield", sh.Pos);
                yield return new WaitForSeconds(0.3f);
            }
            else if (t == "LAID TO REST")
            {
                // an Echo of a ship this run lost, destroyed again: said quietly, and kept in the hint line a while
                string role = battle.Ships[e.ShipId].Role;
                string lost = role.StartsWith("fallen:") ? role.Substring(7) : battle.Ships[e.ShipId].Name;
                Floater(Model(sh.Pos) + new Vector2(0, -110), t, Skin.Text, 24, true);
                RingBurst(sh.Pos, radius + 1800f, WithA(Skin.Text, 0.5f), 1.2f);
                Flash($"The {lost} is laid to rest. " + Bosses.Short(battle), 8f);
                hint.text = flash;
                yield return new WaitForSeconds(0.9f);
            }
            else if (t == "CHARGING")
            {
                // a lead ship paints its lane: said once, and the rule kept in the hint line
                var foe = battle.Ships[e.ShipId];
                var w = foe.Weapons.Find(x => x.Charged);
                Floater(at, "CHARGING", hazard, 24, true);
                RingBurst(sh.Pos, radius + 900f, hazard, 0.6f);
                Hear("sfx_shield", sh.Pos);
                Flash($"The {foe.Name} is charging its {(w != null ? w.Name.ToLowerInvariant() : "signature weapon")}: {e.Amount} to every ship in the violet lane when you end the turn, its own too. Get clear, or put theirs in the way.", 8f);
                hint.text = flash;
                yield return new WaitForSeconds(0.35f);
            }
            else if (t == "CHARGE LOST")
            {
                Floater(at, t, Muted, 24);
                yield return new WaitForSeconds(0.3f);
            }
            else if (t.EndsWith(" FIRES") && e.From != e.To)
            {
                // the lane goes off: the whole band flares violet, then white down its middle, and thins out
                Vector2 a0 = new Vector2(e.From.X, e.From.Y), a1 = new Vector2(e.To.X, e.To.Y);
                var along = (a1 - a0).normalized;
                var violet = e.Type == OpenDamage.Plasma ? PlasmaCol : e.Type == OpenDamage.Acid ? AcidCol : hazard;
                Floater(at, t, violet, 24, true);
                Hear("sfx_lance", sh.Pos);
                Jolt(0.5f);
                for (float k = 0; k < 0.45f; k += Time.deltaTime)
                {
                    float f = k / 0.45f, half = e.Amount / 2f * (f < 0.3f ? f / 0.3f : 1f - (f - 0.3f) / 0.7f * 0.8f);
                    var side = new Vector2(-along.y, along.x) * half;
                    Redraw();
                    over.Quad(P(a0 + side), P(a1 + side), P(a1 - side), P(a0 - side), Skin.Alpha(violet, 0.55f * (1f - f * 0.6f)));
                    over.Line(P(a0), P(a1), Mathf.Max(1f, 6f * (1f - f)), Color.white);
                    yield return null;
                }
            }
            else if (t == "GRAPPLE FALLS SHORT")
            {
                Floater(at, t, Skin.Good, 12);
                yield return new WaitForSeconds(0.3f);
            }
            else if (t == "CONTAGION" || t.StartsWith("COLD OPTICS") || t.StartsWith("DAMAGE CONTROL") || t == "HEAT SINK HOLDS")
            {
                Floater(at, t, t == "CONTAGION" ? danger : Lit, 12);
                RingBurst(sh.Pos, radius + 300f, t == "CONTAGION" ? danger : Lit, 0.3f);
                yield return new WaitForSeconds(0.2f);
            }
            else
            {
                Floater(at, t, PlayerCol, 12);
                yield return new WaitForSeconds(0.2f);
            }
        }

        static bool IsBeam(string weapon)
            => weapon != null && (weapon.IndexOf("lance", System.StringComparison.OrdinalIgnoreCase) >= 0 || weapon.IndexOf("beam", System.StringComparison.OrdinalIgnoreCase) >= 0);

        /// <summary>Plasma: a slow, fat bolt that glows and leaves its heat hanging in the air behind it.</summary>
        IEnumerator PlasmaShot(Shown from, Shown target) => Bolt(from, target, PlasmaCol, "sfx_plasma");

        /// <summary>Acid: the same slow bolt in bilious green, splashing where it lands.</summary>
        IEnumerator AcidShot(Shown from, Shown target) => Bolt(from, target, AcidCol, "sfx_acid");

        IEnumerator Bolt(Shown from, Shown target, Color boltCol, string sound)
        {
            Hear(sound, from.Pos);
            SparkBurst(from.Pos, 5, boltCol, 0.2f);
            const float life = 0.42f;
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                Redraw();
                Vector2 a = Model(from.Pos), b = Model(target.Pos);
                float k = t / life;
                for (int i = 5; i >= 0; i--)
                {
                    // the trail: smaller and fainter the further back
                    float kk = k - i * 0.035f;
                    if (kk < 0f) continue;
                    var p = Vector2.Lerp(a, b, kk);
                    float r = (i == 0 ? 15f + Mathf.Sin(t * 60f) * 3f : 12f - i * 1.6f) * scale;
                    var c = i == 0 ? boltCol : WithA(boltCol, 0.5f - i * 0.08f);
                    over.Quad(p + new Vector2(-r, 0), p + new Vector2(0, -r * 0.7f), p + new Vector2(r, 0), p + new Vector2(0, r * 0.7f), c);
                    if (i == 0) over.Quad(p + new Vector2(-r * 0.45f, 0), p + new Vector2(0, -r * 0.3f), p + new Vector2(r * 0.45f, 0), p + new Vector2(0, r * 0.3f), Color.white);
                }
                yield return null;
            }
            RingBurst(target.Pos, 1100f, boltCol, 0.5f);
            SparkBurst(target.Pos, 10, boltCol, 0.6f);
        }

        /// <summary>
        /// Ion: a crackling arc that jumps to the target and crawls over its shields. A storm coil discharges all round
        /// the ship first, and forks where it lands.
        /// </summary>
        IEnumerator IonShot(Shown from, Shown target, int radius, bool coil)
        {
            Hear("sfx_ion", from.Pos);
            if (coil) RingBurst(from.Pos, radius + 1600f, IonCol, 0.3f);
            const float life = 0.34f;
            float next = 0f;
            var bends = new Vector2[coil ? 3 : 2][];
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                Redraw();
                Vector2 a = Model(from.Pos), b = Model(target.Pos);
                var side = new Vector2(-(b - a).y, (b - a).x).normalized;
                if (t >= next)
                {
                    // the arc finds a new path a dozen times a second: that is the crackle
                    next = t + 0.045f;
                    for (int s = 0; s < bends.Length; s++)
                    {
                        bends[s] = new Vector2[9];
                        for (int i = 0; i < 9; i++)
                        {
                            float along = i / 8f, spread = Mathf.Sin(along * Mathf.PI) * Mathf.Max(14f * scale, (b - a).magnitude * 0.07f) * (s == 0 ? 1f : 1.8f);
                            bends[s][i] = Vector2.Lerp(a, b, along) + side * UnityEngine.Random.Range(-spread, spread);
                        }
                    }
                }
                float fade = 1f - t / life;
                for (int s = 0; s < bends.Length; s++)
                    for (int i = 0; i < 8; i++)
                    {
                        over.Line(bends[s][i], bends[s][i + 1], s == 0 ? 5f : 2f, WithA(IonCol, s == 0 ? 1f : 0.7f * fade));
                        if (s == 0) over.Line(bends[s][i], bends[s][i + 1], 2f, Color.white);
                    }
                if (coil)
                    for (int i = 0; i < 5; i++)
                    {
                        // forks crawling off the target
                        var d = Dir(i * 72f + t * 300f);
                        over.Line(b + d * 6f * scale, b + d * (14f + UnityEngine.Random.Range(0f, 14f)) * scale, 1f, IonCol);
                    }
                yield return null;
            }
            RingBurst(target.Pos, 1500f, IonCol, 0.45f);
            RingBurst(target.Pos, 900f, Color.white, 0.3f, 0.08f);
        }

        /// <summary>A mass driver: one slug, too fast to follow, with the shock of the muzzle behind it and a streak that hangs.</summary>
        IEnumerator SlugShot(Shown from, Shown target, Color col)
        {
            Hear("sfx_slug", from.Pos);
            RingBurst(from.Pos, 1400f, Color.white, 0.25f);
            SparkBurst(from.Pos, 8, col, 0.2f);
            Jolt(0.15f);
            const float life = 0.3f;
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                Redraw();
                Vector2 a = Model(from.Pos), b = Model(target.Pos);
                float k = t / life;
                if (k < 0.2f)
                {
                    var head = Vector2.Lerp(a, b, k / 0.2f);
                    over.Line(a, head, 5f, Color.white);
                }
                else
                {
                    // the streak thins and breaks up
                    float w = Mathf.Lerp(4f, 1f, (k - 0.2f) / 0.8f);
                    over.Dashed(a, b, w, WithA(col, 1f - (k - 0.2f) / 0.8f), 18f, 4f + 20f * (k - 0.2f));
                }
                yield return null;
            }
        }

        /// <summary>What a shot does where it lands: shields ripple on the table, hull throws sparks and tints the ship, and the table shakes by the damage.</summary>
        void Impact(OpenEvent e, Shown target, bool critical, bool grouped)
        {
            var ship = battle.Ships[e.TargetId];
            // the hit knocks the ship back along the line of fire: further the harder it lands, a nudge if shields or armor take it
            Recoil(target, shown[e.ShipId].Pos, e.Amount > 0 ? Mathf.Min(8f, 3f + 0.5f * e.Amount) : 2f);
            if (e.Absorbed > 0)
            {
                RingBurst(target.Pos, ship.Radius + 900f, Skin.Cyan, 0.35f);
                RingBurst(target.Pos, ship.Radius + 500f, WithA(Skin.Cyan, 0.7f), 0.3f, 0.06f);
            }
            if (e.Missile) RingBurst(target.Pos, ship.Radius + 1400f, Skin.Hex("ffc46a"), 0.45f);
            if (e.Amount > 0)
            {
                SparkBurst(target.Pos, Mathf.Min(16, 5 + e.Amount), Skin.Hex("ffc46a"));
                Tint(e.TargetId, new Color(1f, 0.35f, 0.3f));
                Jolt(Mathf.Min(0.7f, 0.22f + 0.05f * e.Amount));
                Hear(e.Amount >= OpenBattle.CritThreshold ? "sfx_hit_heavy" : "sfx_hit", target.Pos, grouped ? 0.55f : 1f);
                if (critical) Hear("sfx_crit", target.Pos, 0.7f);
                if (e.Absorbed > 0 && !critical && !grouped) Hear("sfx_shield", target.Pos, 0.5f);
            }
            else
            {
                if (e.Absorbed == 0) SparkBurst(target.Pos, 4, Muted, 0.25f);
                Jolt(0.12f);
                Hear(critical ? "sfx_crit" : e.Absorbed > 0 ? "sfx_shield" : "sfx_armor", target.Pos, grouped ? 0.55f : 1f);
            }
            if (e.PlateBlocked > 0)
            {
                // the plating on that side takes some of it: a steel flash along the struck side
                int a = (int)e.Arc;
                bursts.Add(new Burst { Plane = target.Pos, Radius = ship.Radius + 250f, Col = ArmorCol, Life = 0.55f, Born = Time.unscaledTime, Arc = true,
                    A0 = target.Heading + ArcFrom[a] + 6f, A1 = target.Heading + ArcTo[a] - 6f });
                bursts.Add(new Burst { Plane = target.Pos, Radius = ship.Radius + 250f, Col = Color.white, Life = 0.18f, Born = Time.unscaledTime, Arc = true,
                    A0 = target.Heading + ArcFrom[a] + 6f, A1 = target.Heading + ArcTo[a] - 6f });
                if (e.Amount > 0 && !critical && !grouped) Hear("sfx_armor", target.Pos, 0.4f);
            }
            if (e.Absorbed > 0 && target.Arcs[(int)e.Arc] == 0)
            {
                // that side's shield is gone: it shatters outward
                SparkBurst(target.Pos, 14, Skin.Cyan, 0.5f);
                SparkBurst(target.Pos, 8, Color.white, 0.3f, 0.04f);
                RingBurst(target.Pos, ship.Radius + 1800f, WithA(Skin.Cyan, 0.8f), 0.5f, 0.03f);
            }
        }

        /// <summary>Every frame: let the shake die away, fade the tints, and draw what is still burning.</summary>
        void TickFeel()
        {
            if (fx == null || battle == null) return;
            float now = Time.unscaledTime;
            var off = Vector2.zero;
            if (trauma > 0f)
            {
                trauma = Mathf.Max(0f, trauma - 1.6f * Time.unscaledDeltaTime);
                float k = ShakeOn ? trauma * trauma : 0f; // squared: a tick barely moves the table, a kill punches it
                shakeClock += Time.unscaledDeltaTime * 34f;
                off = new Vector2(Mathf.Round(9f * k * Mathf.Sin(shakeClock * 1.7f)), Mathf.Round(6f * k * Mathf.Sin(shakeClock * 2.3f)));
            }
            if (off != shakeNow)
            {
                shakeNow = off;
                for (int i = 0; i < shaken.Length; i++) shaken[i].anchoredPosition = shakenHome[i] + off;
            }
            // recoil: out in a few frames, then eased home, in whole pixels
            foreach (var sh in shown)
            {
                if (sh.KickAt < 0f) continue;
                float t = now - sh.KickAt;
                float k = t < 0.04f ? t / 0.04f : Mathf.Pow(Mathf.Max(0f, 1f - (t - 0.04f) / 0.2f), 2f);
                var kick = new Vector2(Mathf.Round(sh.Kick.x * k), Mathf.Round(sh.Kick.y * k));
                if (t >= 0.24f) { kick = Vector2.zero; sh.KickAt = -1f; }
                if (kick == sh.KickNow) continue;
                var d = kick - sh.KickNow;
                sh.KickNow = kick;
                sh.Img.rectTransform.anchoredPosition += new Vector2(d.x, -d.y);
            }
            if (flashed.Count > 0)
            {
                // no copy of the keys each frame: note the finished ones, drop them after the pass
                flashDone.Clear();
                foreach (var pair in flashed)
                {
                    int id = pair.Key;
                    var f = pair.Value;
                    bool done = now >= f.Until || id >= shown.Count || !shown[id].Alive;
                    if (id < shown.Count && shown[id].Alive) shown[id].Img.color = done ? Color.white : Color.Lerp(Color.white, f.Col, (f.Until - now) / f.Life);
                    if (done) flashDone.Add(id);
                }
                foreach (int id in flashDone) flashed.Remove(id);
            }
            for (int i = bursts.Count - 1; i >= 0; i--)
                if (now >= bursts[i].Born + bursts[i].Life) bursts.RemoveAt(i);
            if (bursts.Count == 0 && thrusting.Count == 0)
            {
                if (fxDrawn) { fx.Clear(); fxDrawn = false; }
                return;
            }
            fx.Clear();
            fxDrawn = true;
            foreach (var b in bursts)
            {
                if (now < b.Born) continue;
                float t = (now - b.Born) / b.Life, ease = 1f - (1f - t) * (1f - t);
                var col = WithA(b.Col, b.Col.a * (1f - t));
                if (b.Arc)
                {
                    // the struck side's plating: thick, then thinning as it fades
                    float w = t < 0.4f ? 6f : t < 0.75f ? 4f : 2f;
                    for (float d = b.A0; d < b.A1 - 0.01f; d += 4f)
                        fx.Line(Polar(b.Plane, d, b.Radius), Polar(b.Plane, Mathf.Min(b.A1, d + 4f), b.Radius), w, col);
                    continue;
                }
                if (!b.Sparks)
                {
                    Ring(fx, b.Plane, b.Radius * (0.35f + 0.65f * ease), col, t < 0.5f ? 3f : 2f);
                    continue;
                }
                var at = Model(b.Plane);
                for (int i = 0; i < b.Count; i++)
                {
                    // thrown every way, each its own length, the same every frame
                    var dir = Dir(i * 137.5f + b.Born * 90f);
                    float reach = b.Radius * (0.6f + 0.4f * ((i * 7) % 5) / 4f) * ease * scale;
                    fx.Line(at + dir * reach * 0.55f, at + dir * reach, 2f, col);
                }
            }
            foreach (int id in thrusting)
            {
                if (id >= shown.Count || !shown[id].Alive) continue;
                var sh = shown[id];
                var ship = battle.Ships[id];
                var stern = Iso(Dir(sh.Heading) * ship.Radius * 0.85f);
                if (stern.sqrMagnitude < 0.01f) continue;
                Vector2 back = -stern.normalized, side = new Vector2(-back.y, back.x), from = Model(sh.Pos) - stern;
                float flick = 0.75f + 0.25f * Mathf.Sin(now * 47f + id * 1.3f), len = (10f + ship.Radius * 0.012f) * scale * flick, wide = (2f + ship.Radius * 0.002f) * scale;
                var glow = ship.Side == OpenSide.Player ? Skin.Hex("ffc46a") : Skin.Cyan;
                fx.Quad(from - side * wide, from + side * wide, from + back * len, from + back * len, WithA(glow, 0.85f), WithA(glow, 0.85f), WithA(glow, 0f), WithA(glow, 0f));
                fx.Quad(from - side * wide * 0.4f, from + side * wide * 0.4f, from + back * len * 0.5f, from + back * len * 0.5f, Color.white, Color.white, WithA(Color.white, 0f), WithA(Color.white, 0f));
            }
        }

        void Update()
        {
            TickFeel();
            TickActs();
            if (finishedField != null && (mode == Mode.Busy || mode == Mode.Over)) RememberPointer();
            var kb = Keyboard.current;
            if (kb == null || battle == null || helpShade != null) return;
            // the opening hail holds the keys: any of them skips ahead
            if (hailing)
            {
                if (kb.anyKey.wasPressedThisFrame) hailClick = true;
                return;
            }
            // a previewed shot blinks what it would take, four times a second
            if (Time.unscaledTime >= previewBlinkAt && Previewing(out _, out _))
            {
                previewBlinkAt = Time.unscaledTime + 0.25f;
                previewBlink = !previewBlink;
                Redraw();
            }
            if (kb.escapeKey.wasPressedThisFrame && !asking && logRoot == null) Cancel();
            // hold Space while they act to play it at 4x (read before the busy return; Space centres the helm otherwise)
            if (mode == Mode.Busy) ApplySpeed();
            if (kb.lKey.wasPressedThisFrame && !asking)
            {
                if (logRoot == null) ShowLog();
                else CloseLog();
            }
            if (mode == Mode.Over && endReady && logRoot == null && kb.enterKey.wasPressedThisFrame)
            {
                Continue();
                return;
            }
            if (mode == Mode.Busy || mode == Mode.Over || asking || logRoot != null) return;
            if (kb.rKey.wasPressedThisFrame) ToggleRanges();
            if (kb.enterKey.wasPressedThisFrame) { OnEndTurn(); return; }
            if (Debug.isDebugBuild && kb.f9Key.wasPressedThisFrame) { BotTurn(); return; }
            bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            if (kb.backspaceKey.wasPressedThisFrame || (ctrl && kb.zKey.wasPressedThisFrame)) TakeBack();
            else if (kb.zKey.wasPressedThisFrame) Zoom(new Vector2(Cx, Cy));
            if (kb.spaceKey.wasPressedThisFrame) Centre(helm);
            if (kb.eKey.wasPressedThisFrame) ToggleExpend();
            if (kb.pKey.wasPressedThisFrame) TogglePull();
            var pan = new Vector2((kb.rightArrowKey.isPressed ? 1 : 0) - (kb.leftArrowKey.isPressed ? 1 : 0), (kb.downArrowKey.isPressed ? 1 : 0) - (kb.upArrowKey.isPressed ? 1 : 0));
            if (pan != Vector2.zero)
            {
                camF += pan * 900f * Time.unscaledDeltaTime;
                ClampCam();
                ViewChanged();
            }
            if (mode == Mode.Idle && helm >= 0)
            {
                var h = battle.Ships[helm];
                if (kb.aKey.wasPressedThisFrame) Turn(h.Heading - OpenMath.HeadingStep);
                if (kb.dKey.wasPressedThisFrame) Turn(h.Heading + OpenMath.HeadingStep);
                if (kb.tabKey.wasPressedThisFrame) NextHelm();
                if (kb.fKey.wasPressedThisFrame) DoneWithShip();
            }
            // 1 to 9 and then 0: the abilities as the bar shows them, weapons first
            for (int i = 0; i < 10; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame && helm >= 0 && i < barOrder.Count) OnCard(barOrder[i]);
            if (endConfirmUntil > 0 && Time.unscaledTime >= endConfirmUntil)
            {
                endConfirmUntil = 0;
                ShowHint();
            }
            if (flashUntil > 0 && Time.unscaledTime >= flashUntil)
            {
                flashUntil = 0;
                ShowHint();
            }
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && dragMove != null) Cancel();
        }

        void Cancel()
        {
            if (mode != Mode.Target && !(mode == Mode.Idle && (faceMode || dragMove != null))) return;
            ResetDecision();
            mode = Mode.Idle;
            Refresh();
        }

        void OnPointer(PointerEventData e, bool click)
        {
            if (battle == null || mode == Mode.Busy || mode == Mode.Over || asking || dragMove != null) return;
            if (click && coach != null) coach.OpeningPointer = null;
            if (!click && mode == Mode.Idle && !faceMode && ParkedPointer(e.position)) return;
            if (click && e.button == PointerEventData.InputButton.Right)
            {
                Cancel();
                return;
            }
            pointer = ToPlane(Layout(e.position));

            int hit = -1;
            float best = float.MaxValue;
            for (int i = 0; i < shown.Count; i++)
            {
                if (!shown[i].Alive) continue;
                float d = (shown[i].Pos - pointer).magnitude;
                if (d > battle.Ships[i].Radius * 1.5f + 150f || d >= best) continue;
                best = d;
                hit = i;
            }
            // the steered ship only claims its core while a move can be picked: round it is the (maybe tiny) move ring
            if (mode == Mode.Idle && hit == helm && !faceMode && best > HelmCore(battle.Ships[helm]) && MoveAt(pointer) != null) hit = -1;
            bool changed = hit != hoverShip;
            hoverShip = hit;

            if (mode == Mode.Idle)
            {
                if (click && hit >= 0 && battle.Ships[hit].Side == OpenSide.Player && !battle.Ships[hit].IsCraft)
                {
                    // a click on the steered ship turns it; on another of yours, steers that one
                    bool chooseFacing = hit == helm && !faceMode;
                    ResetDecision();
                    faceMode = chooseFacing;
                    helm = hit;
                    Refresh();
                    return;
                }
                bool mine = helm >= 0 && helm < shown.Count && shown[helm].Alive;
                int preview = mine && faceMode && hit < 0 ? HelmHeadingAt(pointer) : -1;
                Vector2? move = mine && !faceMode && hit < 0 ? MoveAt(pointer) : null;
                if (preview != helmPreview || move != movePreview) changed = true;
                helmPreview = preview;
                if (move != movePreview)
                {
                    movePreview = move;
                    PlaceShips();
                }
                if (click && preview >= 0)
                {
                    Turn(preview);
                    return;
                }
                if (click && move != null)
                {
                    movePreview = null;
                    MoveHelm(move.Value, -1);
                    return;
                }
            }
            else if (mode == Mode.Target && click && hit >= 0)
            {
                bool wantsAlly = selected.Target == OpenTarget.Ally;
                if ((battle.Ships[hit].Side == OpenSide.Player) == wantsAlly)
                {
                    Act(selected.IsOrder ? battle.Play(selected.Id, OpenChoice.At(hit)) : battle.Use(selected.SourceId, selected, new OpenChoice { TargetId = hit, Expend = expend && selected.ExpendCost > 0, Pull = pull && selected.Weapon != null && selected.Weapon.Push > 0 }));
                    return;
                }
            }
            if (changed)
            {
                Redraw();
                ShowHint();
            }
        }

        void OnBeginDrag(PointerEventData e)
        {
            dragMove = null;
            if (battle == null || mode != Mode.Idle || asking || faceMode || e.button != PointerEventData.InputButton.Left) return;
            if (helm < 0 || helm >= shown.Count || !shown[helm].Alive) return;
            var at = ToPlane(Layout(e.pressPosition));
            // pressed on a ship: that is a pan (or a select), not a move
            var dest = MoveAt(at);
            for (int i = 0; i < shown.Count; i++)
            {
                if (!shown[i].Alive) continue;
                float d = (shown[i].Pos - at).magnitude;
                if (d > battle.Ships[i].Radius * 1.5f + 150f) continue;
                if (i == helm && dest != null && d > HelmCore(battle.Ships[i])) continue;
                return;
            }
            if (dest == null) return;
            if (coach != null) coach.OpeningPointer = null;
            dragMove = dest;
            movePreview = dest;
            dragHeading = -1;
            DragFacing(e);
        }

        void DragFacing(PointerEventData e)
        {
            var s = battle.Ships[helm];
            pointer = ToPlane(Layout(e.position));
            int h = FaceToward(s, dragMove.Value, pointer);
            if (h == dragHeading && moveHint != null) return;
            dragHeading = h;
            PlaceShips();
            Redraw();
            ShowHint();
        }

        void OnEndDrag(PointerEventData e)
        {
            if (dragMove == null) return;
            var dest = dragMove.Value;
            int face = dragHeading;
            dragMove = null;
            dragHeading = -1;
            movePreview = null;
            if (mode == Mode.Idle && helm >= 0) MoveHelm(dest, face);
        }

        /// <summary>The heading the helm ship would take toward a point in its fan, or -1 when the point is outside it.</summary>
        int HelmHeadingAt(Vector2 plane)
        {
            if (helm < 0 || !shown[helm].Alive) return -1;
            var s = battle.Ships[helm];
            var rel = plane - shown[helm].Pos;
            if (rel.magnitude < s.Radius * 0.5f) return -1;
            int limit = OpenBattle.FaceLimit(s);
            float want = Mathf.Atan2(rel.y, rel.x) * Mathf.Rad2Deg;
            int turn = Mathf.RoundToInt(Mathf.DeltaAngle(s.StartHeading, want) / OpenMath.HeadingStep) * OpenMath.HeadingStep;
            return OpenMath.Norm(s.StartHeading + Mathf.Clamp(turn, -limit, limit));
        }

        /// <summary>
        /// Where a click would move the helm ship: the point under the pointer, if it is inside the ring of what the ship
        /// has left to move, or of what it would have after a Burn it can use now.
        /// </summary>
        Vector2? MoveAt(Vector2 plane)
        {
            var s = battle.Ships[helm];
            int reach = s.MoveLeft + BurnReach(s);
            if (reach <= 0) return null;
            var c = shown[helm].Pos;
            var rel = plane - c;
            float d = rel.magnitude;
            // a small ring sits under the ship itself: the dead middle shrinks with it, and a click anywhere in a band
            // round the ring (at least out past the ship's own click area) snaps to the ring, on the real range
            if (d < Mathf.Min(s.Radius * 0.5f, reach * 0.5f)) return null;
            float snap = Mathf.Max(reach, s.Radius * 1.5f + 150f) + SnapPixels / U;
            if (d > snap) return null;
            return d <= reach ? plane : c + rel / d * (reach - 2f);
        }

        /// <summary>How far past the move ring, in screen pixels, a click still snaps onto it.</summary>
        const float SnapPixels = 36f;

        /// <summary>The middle of the steered ship that a click selects (to turn it) even while a move ring lies round it.</summary>
        static float HelmCore(OpenShip s) => s.Radius * 0.6f;

        /// <summary>The ship's Burn, if it can use one now.</summary>
        OpenCard BurnOf(OpenShip s) => s.Abilities.FirstOrDefault(a => a.Kind == OpenKind.Burn && battle.WhyNot(s, a) == null);

        /// <summary>How many Burns it can use now, one after another: as many as its actions pay for (one, if it has a cooldown).</summary>
        int BurnsLeft(OpenShip s)
        {
            var b = BurnOf(s);
            if (b == null) return 0;
            return b.Cooldown > 0 || b.Cost <= 0 ? 1 : s.AP / b.Cost;
        }

        /// <summary>How much further every Burn it can use now would let it move (0: none).</summary>
        int BurnReach(OpenShip s)
        {
            var b = BurnOf(s);
            return b != null ? BurnsLeft(s) * b.Amount * OpenMath.Span : 0;
        }

        /// <summary>How many Burns a move to here needs first (0: it is within what the ship has left).</summary>
        int BurnsFor(OpenShip s, Vector2 to)
        {
            float past = (to - shown[s.Id].Pos).magnitude - s.MoveLeft;
            var b = BurnOf(s);
            if (past <= 0f || b == null || b.Amount <= 0) return past <= 0f ? 0 : 1;
            return Mathf.CeilToInt(past / (b.Amount * OpenMath.Span));
        }

        bool NeedsBurn(OpenShip s, Vector2 to) => BurnsFor(s, to) > 0;

        /// <summary>The heading a ship moving to a point could face toward another point: the nearest it may turn to from the way it went.</summary>
        int FaceToward(OpenShip s, Vector2 dest, Vector2 look)
        {
            var to = new Vec(Mathf.RoundToInt(dest.x), Mathf.RoundToInt(dest.y));
            int went = OpenMath.Bearing(s.Pos, to);
            var rel = look - dest;
            if (rel.magnitude < 200f) return went;
            int limit = OpenBattle.FaceLimit(s);
            float want = Mathf.Atan2(rel.y, rel.x) * Mathf.Rad2Deg;
            int turn = Mathf.RoundToInt(Mathf.DeltaAngle(went, want) / OpenMath.HeadingStep) * OpenMath.HeadingStep;
            return OpenMath.Norm(went + Mathf.Clamp(turn, -limit, limit));
        }

        /// <summary>
        /// Move the helm ship to a point, burning first if it must (asking, unless the player has said not to or holds
        /// Shift), then face a heading (-1: pick it next, with a click).
        /// </summary>
        void MoveHelm(Vector2 dest, int face)
        {
            var s = battle.Ships[helm];
            var to = new Vec(Mathf.RoundToInt(dest.x), Mathf.RoundToInt(dest.y));
            if (battle.PathTo(s, s.Pos, to) != Stop.None)
            {
                Act(battle.MoveTo(helm, to)); // refused: it says why
                return;
            }
            int burns = BurnsFor(s, dest);
            if (burns > 0)
            {
                var burn = BurnOf(s);
                if (burn == null || burns > BurnsLeft(s)) { Act($"{s.Name} cannot reach that far this turn."); return; }
                bool shift = Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
                if (BurnAsk && !shift)
                {
                    AskBurn(s, burn, burns, () => MoveHelmNow(s, burn, burns, to, face));
                    return;
                }
                MoveHelmNow(s, burn, burns, to, face);
                return;
            }
            MoveHelmNow(s, null, 0, to, face);
        }

        void MoveHelmNow(OpenShip s, OpenCard burn, int burns, Vec to, int face)
        {
            for (int i = 0; i < burns && burn != null; i++)
            {
                string no = battle.Use(s.Id, burn, OpenChoice.None);
                if (no != null) { Act(no); return; }
            }
            if (!battle.CanUndo) undoBurns.Clear();
            string why = battle.MoveTo(s.Id, to);
            if (why == null)
            {
                if (battle.CanUndo) undoBurns.Push(burns);
                bool faced = face >= 0 && battle.Face(s.Id, face) == null;
                faceMode = !faced && s.Alive && OpenBattle.FaceLimit(s) > 0;
                if (coach != null)
                {
                    coach.Moved = true;
                    coach.Faced |= faced;
                }
            }
            Act(why);
        }

        /// <summary>The question before a move that needs a Burn: what it costs, with a way never to be asked again.</summary>
        void AskBurn(OpenShip s, OpenCard burn, int burns, System.Action go)
        {
            asking = true;
            ShowHint();
            var shade = Shade("BurnAsk", 0.45f);
            var d = Glass(shade, "Ask", 710, 380, 500, 220, HoloA(0.8f), 0.95f).transform;
            Ui.Heading(d, burns > 1 ? $"Burn {burns} times to get there?" : "Burn to get there?", 16, 0, 20, 500, 32, TextAlignmentOptions.Center, Skin.Cyan);
            int costHeat = battle.HeatCost(burn);
            int heat = s.Heat + burns * costHeat;
            string strain = s.HeatCap > 0 && heat >= s.HeatCap + OpenBattle.StrainMargin ? " Reactor strain if the turn ends there." : "";
            string cost = burns > 1
                ? $"{burns} Burns give {burns * burn.Amount} more: {burns * burn.Cost} actions, +{burns * costHeat} Heat."
                : $"A Burn gives {burn.Amount} more: {burn.Cost} action, +{costHeat} Heat.";
            if (heat > s.HeatCap && strain == "") strain = " Above the heat cap.";
            Ui.Body(d, $"{cost} {s.AP - burns * burn.Cost} AP left. Heat {heat}/{s.HeatCap}.{strain}", 16, 30, 55, 440, 62, TextAlignmentOptions.Top);
            void Close() { asking = false; Destroy(shade.gameObject); }
            HoloBtn(d, "Burn and move", 30, 120, 210, 44, () => { Close(); go(); }, 16, Skin.Cyan);
            Ui.Hotkey(HoloBtn(d, "Cancel", 260, 120, 210, 44, () => { Close(); Refresh(); }, 16), Key.Escape);
            Button never = null;
            never = HoloBtn(d, "Don't ask again", 130, 176, 240, 28, () => { PlayerPrefs.SetInt(SettingsPanel.BurnAskKey, 0); Close(); go(); }, 12);
            Tip.On(never.targetGraphic, "Don't ask again", "Burn without asking whenever a move needs it. Shift-click does the same for one move. Turn the question back on in Help.");
        }

        void ToggleRanges()
        {
            PlayerPrefs.SetInt(RangesKey, RangesOn ? 0 : 1);
            if (rangesBtn != null) Ui.SetButtonLabel(rangesBtn, RangesOn ? "Ranges: on" : "Ranges: off");
            Redraw();
        }

        /// <summary>Turn the helm ship to face a heading, now: free, within its turn from the way it last moved.</summary>
        void Turn(int heading)
        {
            if (helm < 0 || mode != Mode.Idle) return;
            string why = battle.Face(helm, heading);
            if (why == null)
            {
                faceMode = false;
                if (coach != null) coach.Faced = true;
            }
            Act(why);
        }

        void PickHelm()
        {
            if (helm >= 0 && helm < shown.Count && battle.Ships[helm].Alive) return;
            var flag = battle.Ships.FirstOrDefault(x => x.Alive && x.Side == OpenSide.Player && x.Flagship) ?? battle.Ships.FirstOrDefault(x => x.Alive && x.Side == OpenSide.Player && !x.IsCraft);
            helm = flag != null ? flag.Id : -1;
        }

        /// <summary>Did the course run into something? (Holding short of a friend costs nothing.)</summary>
        static bool Crash(Stop stop) => stop != Stop.None && stop != Stop.Held && stop != Stop.Tether;

        /// <summary>A ship still to act this turn: alive, yours, with actions left, not on guard, not marked Done, and with something it can do.</summary>
        bool Waiting(OpenShip s)
        {
            if (!s.Alive || s.Side != OpenSide.Player || s.IsCraft || s.Guarding || doneShips.Contains(s.Id)) return false;
            battle.DriftEnd(s, out var stop);
            if (Crash(stop)) return true; // its course runs into something
            if (s.AP >= s.MaxAP && s.MoveLeft > 0 && s.MoveLeft >= OpenBattle.MoveRange(s)) return true; // not moved, nothing spent
            return Targets(s);
        }

        bool Targets(OpenShip s) => battle.ReadyGun(s) != null;

        List<OpenShip> TargetList(OpenShip s, OpenCard a)
            => battle.Live(OpenSide.Enemy).Where(t => battle.ClearShotNow(s, a, t)).ToList();

        // Reuse the exact destination for the coach's Tab hint and the key itself.
        OpenShip NextInCycle()
        {
            var mine = battle.Live(OpenSide.Player).Where(x => !x.IsCraft).ToList();
            if (mine.Count == 0) return null;
            int i = Mathf.Max(0, mine.FindIndex(x => x.Id == helm));
            for (int k = 1; k < mine.Count; k++)
            {
                var other = mine[(i + k) % mine.Count];
                if (Waiting(other)) return other;
            }
            return mine[(i + 1) % mine.Count];
        }

        void ResetDecision()
        {
            faceMode = false;
            helmPreview = hoverShip = dragHeading = -1;
            dragMove = movePreview = null;
            selected = focus = null;
            MarkFocus(-1, -1);
            endConfirmUntil = flashUntil = 0f;
        }

        void SelectHelm(int id)
        {
            ResetDecision();
            helm = id;
            Refresh();
        }

        void NextHelm()
        {
            if (mode == Mode.Idle && NextInCycle() is OpenShip ship) SelectHelm(ship.Id);
        }

        /// <summary>Why an ability cannot be used now, as the console shows it.</summary>
        string AbilityWhyNot(OpenShip ship, OpenCard a) => battle.WhyNot(ship, a);

        /// <summary>
        /// A ship of yours that can still do something this turn: an action to spend or ring left to move in.
        /// Waiting flags a decision worth confirming. HasLeft also counts optional movement or support.
        /// </summary>
        bool HasLeft(OpenShip s)
            => s.Alive && s.Side == OpenSide.Player && !s.IsCraft && !s.Guarding && !doneShips.Contains(s.Id)
               && (s.AP > 0 || s.MoveLeft >= OpenMath.Span / 2);

        /// <summary>
        /// After an action: stay on the steered ship while it has an action or move left, so one shot never takes
        /// the helm away. Only when it is spent does the helm go on, first to a ship with a shot, then to any with
        /// something left.
        /// </summary>
        void AdvanceIfDone()
        {
            if (helm >= 0 && HasLeft(battle.Ships[helm])) return;
            int n = battle.Ships.Count;
            var next = battle.Ships.Where(x => Waiting(x)).OrderBy(x => (x.Id - helm + n) % n).FirstOrDefault()
                       ?? battle.Ships.Where(x => HasLeft(x)).OrderBy(x => (x.Id - helm + n) % n).FirstOrDefault();
            if (next != null) helm = next.Id;
        }

        /// <summary>Take back the last move (Backspace, Ctrl+Z): the ship slides back and takes the helm again.</summary>
        void TakeBack()
        {
            if (mode != Mode.Idle || !battle.CanUndo) return;
            int id = battle.UndoShip;
            string why = battle.UndoMove();
            if (why == null)
            {
                if (undoBurns.Count > 0) undoBurns.Pop();
                helm = id;
                doneShips.Remove(id);
                faceMode = false;
            }
            Act(why);
        }

        /// <summary>Done: this ship is finished for the turn (its actions are left unspent).</summary>
        void DoneWithShip()
        {
            if (helm < 0 || mode != Mode.Idle) return;
            if (battle.Get(helm).Guarding || doneShips.Contains(helm)) return;
            ResetDecision();
            doneShips.Add(helm);
            AdvanceIfDone();
            Refresh();
        }

        void OnCard(OpenCard card)
        {
            if (mode == Mode.Busy || mode == Mode.Over) return;
            if (card == selected)
            {
                Cancel();
                return;
            }
            string why = card.IsOrder ? battle.WhyNot(card) : battle.WhyNot(battle.Get(card.SourceId), card);
            if (why != null)
            {
                Flash($"<color=#f0a040>{why}</color>", 3f);
                ShowHint();
                return;
            }
            faceMode = false;
            movePreview = null;
            helmPreview = -1;
            if (focus != card) { focus = null; MarkFocus(-1, -1); }
            if (coach != null)
            {
                coach.OpeningPointer = null;
                if (card.Kind == OpenKind.Fire) coach.Inspected = helm;
            }
            // a Feral ship's gun picks its own target: fire at once
            var src = card.IsOrder ? null : battle.Get(card.SourceId);
            if (src != null && src.Feral && card.Kind == OpenKind.Fire && card.Target == OpenTarget.Enemy)
            {
                var prey = battle.FeralTarget(src, card);
                if (prey == null) { Flash($"<color=#f0a040>{src.Name} is Feral and nothing is in reach.</color>", 3f); ShowHint(); return; }
                selected = card;
                Act(battle.Use(card.SourceId, card, OpenChoice.At(prey.Id)));
                return;
            }
            if (card.Target != OpenTarget.None)
            {
                expend = false;
                pull = false;
                selected = card;
                mode = Mode.Target;
                Refresh();
                return;
            }
            selected = card;
            Act(card.IsOrder ? battle.Play(card.Id, OpenChoice.None) : battle.Use(card.SourceId, card, OpenChoice.None));
        }

        /// <summary>After a rules call: say why it was refused, or play back what happened.</summary>
        void Act(string refused)
        {
            if (refused != null)
            {
                Flash($"<color=#f0a040>{refused}</color>", 3f);
                ShowHint();
                return;
            }
            if (coach != null && selected != null)
            {
                if (selected.Kind == OpenKind.Fire) coach.Fired = true;
                else if (selected.Kind == OpenKind.Launch) coach.Launched = true;
                else coach.UsedAbility = true;
            }
            var used = selected;
            selected = null;
            StartCoroutine(Playback(used));
        }

        // An accepted use, once per fitted copy per fight. No bonus is inferred from a hit or a name.
        readonly HashSet<int> shownUpgrades = new HashSet<int>();

        string UpgradeReadout(OpenCard a)
        {
            if (a == null || a.ItemId < 0 || a.Weapon == null || string.IsNullOrEmpty(a.ItemMark)
                || !shownUpgrades.Add(a.ItemId)) return null;
            var w = a.Weapon;
            string benefit;
            switch (a.LastUpgrade)
            {
                case "cool": benefit = $"+{battle.HeatCost(a)} heat"; break;
                case "range": benefit = $"range {w.Range / 1000f:0.#}"; break;
                case "stacks": benefit = $"{w.Stacks} " + (w.Type == OpenDamage.Ion ? "Ionised" : w.Type == OpenDamage.Acid ? "Corroded" : "Burning"); break;
                case "quick": benefit = a.Cooldown == 1 ? "rests 1 turn" : $"rests {a.Cooldown} turns"; break;
                case "damage": benefit = w.Type == OpenDamage.Ion ? $"up to {2 * w.Damage} shields" : $"{w.Damage} base damage"; break;
                default: return null;
            }
            return $"{a.Name} {a.ItemMark}   /   {benefit}";
        }

        OpenShip ImminentCrash()
        {
            foreach (var ship in battle.Live(OpenSide.Player))
            {
                if (ship.IsCraft) continue;
                battle.DriftEnd(ship, out var stop);
                if (Crash(stop)) return ship;
            }
            return null;
        }

        OpenShip FirstShooter() => battle.Ships.FirstOrDefault(s => HasLeft(s) && Targets(s));
        int OptionalActions() => battle.Ships.Where(HasLeft).Sum(s => s.AP);

        void UpdateEndStatus()
        {
            bool idle = mode == Mode.Idle && !faceMode;
            var risk = idle ? ImminentCrash() : null;
            var shooter = idle ? FirstShooter() : null;
            int actions = idle ? OptionalActions() : 0;
            bool ready = idle && risk == null && !battle.Ships.Any(Waiting);
            endGlow.gameObject.SetActive(ready && actions == 0);
            endStatus.text = !idle ? "" : risk != null ? "COLLISION ON COURSE"
                : shooter != null ? $"{shooter.Name.ToUpperInvariant()} CAN FIRE"
                : actions > 0 ? $"NO SHOTS   {actions} AP LEFT" : "END TURN WHEN READY";
            endStatus.overflowMode = TextOverflowModes.Ellipsis;
            endStatus.color = risk != null ? Skin.Bad : ready ? Skin.Good : Skin.Warn;
        }

        void OnEndTurn()
        {
            if (mode == Mode.Busy || mode == Mode.Over || asking || logRoot != null || helpShade != null) return;
            if (Time.unscaledTime >= endConfirmUntil)
            {
                ResetDecision();
                mode = Mode.Idle;
                var risk = ImminentCrash();
                if (risk != null)
                {
                    battle.DriftEnd(risk, out var stop);
                    endConfirmUntil = Time.unscaledTime + 4f;
                    helm = risk.Id;
                    Centre(helm);
                    string danger = stop == Stop.Edge ? "reaches the edge" : stop == Stop.Wreck ? "hits wreckage (-3 hull)" : "hits a ship (-1 hull)";
                    Flash($"<color=#ffad58>{risk.Name} {danger}. End turn again to accept.</color>", 4f);
                    Refresh();
                    return;
                }
                var shooter = FirstShooter();
                var waiting = shooter ?? battle.Ships.FirstOrDefault(Waiting);
                if (waiting != null)
                {
                    endConfirmUntil = Time.unscaledTime + 4f;
                    string reason = shooter != null ? $"{shooter.Name} can still fire {battle.ReadyGun(shooter).Name}."
                        : $"{waiting.Name} has not acted yet.";
                    Flash($"<color=#f0a040>{reason} End turn again to continue.</color>", 4f);
                    Refresh();
                    return;
                }
            }
            ResetDecision();
            if (coach != null) coach.EndedTurn = true;
            battle.EndTurn();
            StartCoroutine(Playback());
        }

        /// <summary>F9, and play-test scripts: the bot plays the player's turn.</summary>
        public void BotTurn()
        {
            if (mode == Mode.Busy || mode == Mode.Over) return;
            selected = null;
            OpenBot.PlayTurn(battle);
            StartCoroutine(Playback());
        }

        public OpenBattle State => battle;
        public bool IsBusy => mode == Mode.Busy;
        /// <summary>Waiting for the player's orders (the autopilot plays the turn then).</summary>
        public bool IsIdle => mode == Mode.Idle && !hailing;
        public bool IsOver => mode == Mode.Over;

        /// <summary>The end-of-fight Continue: a run's battle goes back to the map with its result.</summary>
        public void Continue()
        {
            // once only: a second click (or the autopilot) while the map loads must not finish the battle twice
            if (mode != Mode.Over || finishedField == null) return;
            RememberPointer();
            var finish = finishedField;
            finishedField = null;
            finish(battle);
        }

        // ---------------------------------------------------------------- playback

        IEnumerator Playback(OpenCard used = null)
        {
            string upgrade = UpgradeReadout(used);
            string result = null;
            bool pendingFace = faceMode && battle.Turn == doneTurn;
            ResetDecision();
            faceMode = pendingFace;
            mode = Mode.Busy;
            Refresh();
            // Resolve each shot's strongest visible consequence before the first tracer leaves.
            // All events still reach playback and the Log in their original order.
            var consequences = new Dictionary<int, OpenEvent>();
            for (int i = logCursor; i < battle.Log.Count; i++)
            {
                var effect = battle.Log[i];
                if (effect.CriticalMarker || (effect.Effect == OpenEffect.None && effect.Kind != OpenEventKind.Destroyed)) continue;
                if (!OpenFightReport.LinkedHit(battle, effect, i, out _)) continue;
                if (!consequences.ContainsKey(effect.HitRef) || effect.Kind == OpenEventKind.Destroyed)
                    consequences[effect.HitRef] = effect;
            }
            // Only the decisive hit overlaps its own breakup. Earlier kills and multi-hit timing stay intact.
            quickVictim = -1;
            if (finishedField != null && battle.Outcome == OpenOutcome.Victory && BattleLauncher.CondenseVictory != null)
            {
                int last = battle.Log.FindLastIndex(e => e.Kind == OpenEventKind.Destroyed);
                if (last >= logCursor && OpenFightReport.LinkedHit(battle, battle.Log[last], last, out var shot)
                    && battle.Get(shot.TargetId).Side == OpenSide.Enemy && !battle.Get(shot.TargetId).IsCraft
                    && shot.ShipId != shot.TargetId && BattleLauncher.CondenseVictory(battle))
                    quickVictim = shot.TargetId;
            }
            while (logCursor < battle.Log.Count)
            {
                if (battle.TheirTurnsFrom.Contains(logCursor)) theirPlayback = true;
                var e = battle.Log[logCursor++];
                if (e.Kind == OpenEventKind.TurnStarted) theirPlayback = false;
                ApplySpeed();
                EnsureShown(false);
                var sh = e.ShipId >= 0 ? shown[e.ShipId] : null;
                ShowActs(e.Kind == OpenEventKind.Fired ? logCursor - 2 : logCursor - 1); // a hit's own come up as it lands
                switch (e.Kind)
                {
                    case OpenEventKind.CrewPaid:
                        shownCrew = e.RemainingCrew;
                        RefreshCommand();
                        ShowContact(e.ShipId, $"-{e.Amount} {battle.CrewName.ToUpperInvariant()}",
                            $"{e.RemainingCrew + e.Amount} > {e.RemainingCrew}", Skin.Hex(Gloss.CrewColour), true);
                        break;
                    case OpenEventKind.Moved when e.Text == "UNDO":
                    {
                        // a move taken back: no engines and no turn, it just slides back where it was
                        Vector2 a = new Vector2(e.From.X, e.From.Y), b = new Vector2(e.To.X, e.To.Y);
                        float slide = SettingsPanel.ReduceMotion ? 0f : 0.18f;
                        for (float t = 0; t < slide; t += Time.unscaledDeltaTime)
                        {
                            float x = t / slide, f = 1f - (1f - x) * (1f - x);
                            sh.Pos = Vector2.Lerp(a, b, f);
                            PlaceShips();
                            Redraw();
                            yield return null;
                        }
                        sh.Pos = b;
                        PlaceShips();
                        Redraw();
                        break;
                    }
                    case OpenEventKind.Moved when e.Text == "SHOVED":
                    {
                        // shoved: no engines and no turn, just thrown along the line, fast at first and settling
                        Vector2 a = new Vector2(e.From.X, e.From.Y), b = new Vector2(e.To.X, e.To.Y);
                        var grav = Skin.Hex("b48cff");
                        Hear("sfx_shield", a, 0.7f);
                        RingBurst(a, battle.Ships[e.ShipId].Radius + 400f, grav, 0.3f);
                        for (float t = 0; t < 0.24f; t += Time.deltaTime)
                        {
                            float x = t / 0.24f, f = 1f - (1f - x) * (1f - x) * (1f - x);
                            sh.Pos = Vector2.Lerp(a, b, f);
                            PlaceShips();
                            Redraw();
                            // the streak it leaves, thinning as it slows
                            over.Line(Model(Vector2.Lerp(a, b, Mathf.Max(0f, f - 0.35f))), Model(sh.Pos), Mathf.Lerp(5f, 1f, x), Skin.Alpha(grav, 1f - x * 0.6f));
                            yield return null;
                        }
                        sh.Pos = b;
                        PlaceShips();
                        bool rock = logCursor < battle.Log.Count && battle.Log[logCursor].Kind == OpenEventKind.Collision && battle.Log[logCursor].ShipId == e.ShipId && battle.Log[logCursor].Amount > 0;
                        if (rock)
                        {
                            // into a rock: the hardest part of a shove, so it gets the weight
                            var hit = battle.Log[logCursor++];
                            sh.Hull -= hit.Amount;
                            Floater(Model(b) + new Vector2(0, -70), $"INTO THE ROCK  -{hit.Amount}", Skin.Bad, 24, true);
                            SparkBurst(b, 14, Skin.Hex("c8c0b0"), 0.45f);
                            RingBurst(b, battle.Ships[e.ShipId].Radius + 500f, Color.white, 0.25f);
                            Tint(e.ShipId, new Color(1f, 0.3f, 0.25f), 0.3f);
                            Recoil(sh, a, -5f);
                            Jolt(0.4f);
                            Hear("sfx_hit", b);
                            RebuildPanels();
                            Redraw();
                            if (!Fast) yield return new WaitForSecondsRealtime(0.08f);
                            yield return new WaitForSeconds(0.3f);
                        }
                        else
                        {
                            Floater(Model(b) + new Vector2(0, -60), "SHOVED", grav, 12);
                            Redraw();
                            yield return new WaitForSeconds(0.12f);
                        }
                        break;
                    }
                    case OpenEventKind.Moved:
                    case OpenEventKind.MissileMoved:
                    {
                        // A ship cannot turn toward two paths at once. Leave its next leg for
                        // the next group, while distinct ships and missiles still move together.
                        moving.Clear();
                        var group = new List<OpenEvent>();
                        var held = new List<OpenEvent>();
                        static (OpenEventKind, int) Mover(OpenEvent move) =>
                            (move.Kind, move.Kind == OpenEventKind.Moved ? move.ShipId : move.Amount);
                        moving.Add(Mover(e));
                        group.Add(e);
                        while (logCursor < battle.Log.Count)
                        {
                            var next = battle.Log[logCursor];
                            if (next.Kind == OpenEventKind.Collision) held.Add(next);
                            else if (next.Kind == OpenEventKind.Moved || next.Kind == OpenEventKind.MissileMoved)
                            {
                                if (next.Text == "UNDO" || !moving.Add(Mover(next))) break;
                                group.Add(next);
                            }
                            else break;
                            logCursor++;
                        }
                        var turns = new List<(int, int)>();
                        foreach (var g in group)
                            if (g.Kind == OpenEventKind.Moved && g.Path != null && g.Path.Length >= 2 && g.Path[0] != g.Path[1])
                                turns.Add((g.ShipId, OpenMath.Norm(Mathf.RoundToInt(Mathf.Atan2(g.Path[1].Y - g.Path[0].Y, g.Path[1].X - g.Path[0].X) * Mathf.Rad2Deg))));
                        yield return TurnShown(turns);
                        float longest = 0f;
                        foreach (var g in group) longest = Mathf.Max(longest, PathLength(g));
                        float seconds = Mathf.Clamp(longest / 12000f, 0.4f, 1f);
                        foreach (var g in group)
                            if (g.Kind == OpenEventKind.Moved) thrusting.Add(g.ShipId);
                        if (thrusting.Count > 0) Hear("sfx_engine", shown[thrusting.First()].Pos, Mathf.Min(1f, 0.6f + 0.1f * thrusting.Count));
                        for (float t = 0; t < seconds; t += Time.deltaTime)
                        {
                            // away at once, then easing to a stop: nothing drifts on, so a move ends by settling
                            float x = t / seconds, f = 1f - (1f - x) * (1f - x);
                            if (x > 0.8f) thrusting.Clear(); // engines cut as it settles
                            foreach (var g in group) Follow(g, g.Kind == OpenEventKind.Moved ? f : x);
                            PlaceShips();
                            Redraw();
                            yield return null;
                        }
                        thrusting.Clear();
                        foreach (var g in group) Follow(g, 1f);
                        foreach (var c in held)
                        {
                            var csh = shown[c.ShipId];
                            csh.Hull -= c.Amount;
                            if (c.Amount > 0) Floater(Model(csh.Pos) + new Vector2(0, -40), $"HIT {c.Text.ToUpperInvariant()}  -{c.Amount}", Skin.Bad, 12);
                        }
                        if (held.Any(c => c.Amount > 0))
                        {
                            Hear("sfx_hit", shown[held.First(c => c.Amount > 0).ShipId].Pos);
                            yield return new WaitForSeconds(0.3f);
                        }
                        break;
                    }
                    case OpenEventKind.Launched:
                        flying[e.Amount] = (new Vector2(e.From.X, e.From.Y), e.TargetId, battle.Ships[e.ShipId].Side == OpenSide.Player);
                        if (e.Style != null) flyStyle[e.Amount] = e.Style;
                        bool volley = logCursor >= 2 && battle.Log[logCursor - 2].Kind == OpenEventKind.Launched && battle.Log[logCursor - 2].ShipId == e.ShipId && battle.Log[logCursor - 2].Text == e.Text;
                        Hear("sfx_missile", sh.Pos, volley ? 0.5f : 1f);
                        if (volley)
                        {
                            // the rest of a swarm: each leaves on the heels of the last, under the one callout
                            Redraw();
                            yield return new WaitForSeconds(0.05f);
                            break;
                        }
                        Floater(Model(sh.Pos) + new Vector2(0, -40), e.Style == "seeker" ? "SEEKERS AWAY" : e.Style == "cluster" ? "TORPEDO AWAY" : "MISSILES AWAY", battle.Ships[e.ShipId].Side == OpenSide.Player ? Skin.Hex("ffc46a") : Skin.Bad, 12);
                        Redraw();
                        yield return new WaitForSeconds(0.2f);
                        break;
                    case OpenEventKind.MineLaid:
                        flying[e.Amount] = (new Vector2(e.To.X, e.To.Y), -1, battle.Ships[e.ShipId].Side == OpenSide.Player);
                        flyStyle[e.Amount] = "mine";
                        Floater(P(new Vector2(e.To.X, e.To.Y)) + new Vector2(0, -30), "MINE LAID", battle.Ships[e.ShipId].Side == OpenSide.Player ? Skin.Hex("ffc46a") : Skin.Bad, 12);
                        Sfx.Play("sfx_click");
                        Redraw();
                        yield return new WaitForSeconds(0.2f);
                        break;
                    case OpenEventKind.Blast:
                    {
                        // a warhead bursts: the ring it reaches, a second inside it, sparks, and the table jumps
                        var where = new Vector2(e.From.X, e.From.Y);
                        var bc = Skin.Hex("ffb040");
                        RingBurst(where, e.Amount, bc, 0.5f);
                        RingBurst(where, e.Amount * 0.6f, Color.white, 0.35f, 0.05f);
                        RingBurst(where, e.Amount * 0.3f, bc, 0.3f, 0.1f);
                        bool pyre = e.Style == "detonate" || e.Style == "pulse";
                        if (e.Style == "pulse") bc = Skin.Hex(Gloss.Hazard);
                        SparkBurst(where, pyre ? 34 : 16, bc, pyre ? 0.8f : 0.5f);
                        if (pyre)
                        {
                            RingBurst(where, e.Amount * 1.15f, Color.white, 0.6f, 0.08f);
                            SparkBurst(where, 20, Color.white, 0.5f, 0.06f);
                        }
                        Jolt(pyre ? 0.9f : 0.45f);
                        Hear("sfx_blast", where);
                        Floater(P(where) + new Vector2(0, -44), e.Style == "pulse" ? "LENS PULSE" : pyre ? "DETONATION" : e.Style == "mine" ? "MINE" : "BURST", pyre ? Color.white : bc, pyre ? 36 : 12, pyre);
                        Redraw();
                        if (pyre && !Fast) yield return new WaitForSecondsRealtime(0.12f);
                        yield return new WaitForSeconds(0.25f);
                        break;
                    }
                    case OpenEventKind.MissileLost when e.Text != null && e.Text.StartsWith("set off"):
                        flying.Remove(e.Amount);
                        flyStyle.Remove(e.Amount);
                        break;
                    case OpenEventKind.MissileLost:
                        flying.Remove(e.Amount);
                        flyStyle.Remove(e.Amount);
                        Floater(P(new Vector2(e.From.X, e.From.Y)) + new Vector2(0, -30), e.Text == "target gone" ? "MISSILES ADRIFT" : "MISSILES LOST ON " + e.Text.ToUpperInvariant(), Muted, 12);
                        Redraw();
                        yield return new WaitForSeconds(0.15f);
                        break;
                    case OpenEventKind.Pivoted:
                    case OpenEventKind.Turned:
                    {
                        // the model swings round through its facings rather than snapping; ships that turn one after
                        // another (the enemy fleet coming round to face) swing together
                        var swing = new List<(int, int)> { (e.ShipId, e.Absorbed) };
                        while (logCursor < battle.Log.Count && battle.Log[logCursor].Kind == OpenEventKind.Turned)
                        {
                            var next = battle.Log[logCursor++];
                            swing.RemoveAll(x => x.Item1 == next.ShipId);
                            swing.Add((next.ShipId, next.Absorbed));
                        }
                        yield return TurnShown(swing);
                        break;
                    }
                    case OpenEventKind.Speed:
                        if (battle.Ships[e.ShipId].Side == OpenSide.Enemy) Floater(Model(sh.Pos) + new Vector2(0, -40), "SPEED " + e.Amount, Skin.Cyan, 12);
                        yield return new WaitForSeconds(0.02f);
                        break;
                    case OpenEventKind.Fired:
                    {
                        var target = shown[e.TargetId];
                        var col = battle.Ships[e.ShipId].Side == OpenSide.Player ? Skin.Hex("ffc46a") : Skin.Cyan;
                        // a rail shot going on through, or an arc jumping: it comes from the ship struck last, not from the gun
                        var gun = e.Chain ? new Shown { Pos = lastStruck, Alive = true } : sh;
                        // guns and drivers kick the ship that fires them; a beam or a launched missile does not
                        if (!e.Chain && !e.Missile && !IsBeam(e.Text) && e.Style != "graviton" && e.Style != "thermal" && e.Style != "arc") Recoil(sh, target.Pos, e.Style == "rail" ? 5f : 2f);
                        if (!e.Chain && e.Style == "rail") Jolt(0.15f); // a rail gun is felt when it fires
                        if (e.Missile)
                        {
                            Hear("sfx_blast", target.Pos, 0.8f);
                            int landed = -1;
                            foreach (var k in flying.Keys)
                                if (flying[k].Target == e.TargetId && (flying[k].Pos - target.Pos).sqrMagnitude < 4e6f) { landed = k; break; }
                            if (landed >= 0) { flying.Remove(landed); flyStyle.Remove(landed); }
                        }
                        else if (e.Type == OpenDamage.Plasma) yield return PlasmaShot(gun, target);
                        else if (e.Type == OpenDamage.Acid) yield return AcidShot(gun, target);
                        else if (e.Style == "arc") yield return IonShot(gun, target, battle.Ships[e.ShipId].Radius, true);
                        else if (e.Style == "rail") yield return SlugShot(gun, target, Color.white);
                        else if (e.Type == OpenDamage.Ion) yield return IonShot(gun, target, battle.Ships[e.ShipId].Radius, e.Text != null && e.Text.IndexOf("coil", System.StringComparison.OrdinalIgnoreCase) >= 0);
                        else if (e.Text != null && e.Text.IndexOf("driver", System.StringComparison.OrdinalIgnoreCase) >= 0) yield return SlugShot(gun, target, col);
                        else if (IsBeam(e.Text) || e.Style == "graviton" || e.Style == "thermal")
                        {
                            if (e.Style == "graviton") col = Skin.Hex("b48cff");
                            else if (e.Style == "thermal") col = Skin.Hex(Gloss.Heat);
                            // a lance: light gathers at the bow, then the beam opens wide, holds a beat and thins out
                            Hear("sfx_lance", gun.Pos);
                            for (float t = 0; t < 0.14f; t += Time.deltaTime)
                            {
                                Redraw();
                                var bow = Model(gun.Pos);
                                float r = (1f - t / 0.14f) * 16f * scale + 2f;
                                for (int i = 0; i < 6; i++) over.Line(bow + Dir(i * 60f + t * 400f) * r, bow + Dir(i * 60f + t * 400f) * (r * 0.4f), 2f, col);
                                yield return null;
                            }
                            for (float t = 0; t < 0.26f; t += Time.deltaTime)
                            {
                                float k = t / 0.26f, w = k < 0.25f ? Mathf.Lerp(2f, 7f, k / 0.25f) : Mathf.Lerp(7f, 1f, (k - 0.25f) / 0.75f);
                                Redraw();
                                over.Line(Model(gun.Pos), Model(target.Pos), w, col);
                                over.Line(Model(gun.Pos), Model(target.Pos), Mathf.Max(1f, w - 3f), Color.white);
                                yield return null;
                            }
                        }
                        else
                        {
                            // guns: a flash at the muzzle and three tracers, one after another
                            Hear("sfx_battery", gun.Pos, speedSet >= 4f ? 0.65f : 1f);
                            SparkBurst(gun.Pos, 4, col, 0.15f);
                            for (float t = 0; t < 0.26f; t += Time.deltaTime)
                            {
                                Redraw();
                                Vector2 a = Model(gun.Pos), b = Model(target.Pos);
                                for (int i = 0; i < 3; i++)
                                {
                                    float k = (t - i * 0.05f) / 0.14f;
                                    if (k < 0f || k > 1f) continue;
                                    Vector2 head = Vector2.Lerp(a, b, k), tail = Vector2.Lerp(a, b, Mathf.Max(0f, k - 0.16f));
                                    over.Line(tail, head, 3f, col);
                                    over.Line(Vector2.Lerp(tail, head, 0.5f), head, 1f, Color.white);
                                }
                                yield return null;
                            }
                        }
                        target.Hull -= e.Amount;
                        target.Arcs[(int)e.Arc] = Mathf.Max(0, target.Arcs[(int)e.Arc] - e.Absorbed);
                        consequences.TryGetValue(logCursor, out var effect);
                        bool grouped = ShowHit(e, effect);
                        Impact(e, target, effect.Effect != OpenEffect.None, grouped);
                        ShowActs(logCursor - 1);
                        string summary = grouped && contacts.TryGetValue(e.TargetId, out var cluster)
                            ? $"{battle.Get(e.TargetId).Name}   {cluster.Label.text}" : OpenNarration.Describe(battle, e);
                        if (upgrade != null && used.SourceId == e.ShipId && !e.Chain)
                            result = $"{battle.Get(e.TargetId).Name}   {HitWords(e.Amount, e.Absorbed, e.Deflected)}";
                        Flash(summary, 3f);
                        hint.text = flash;
                        Redraw();
                        RebuildPanels();
                        // the hit holds for a few frames before anything else happens: longer for a hard one
                        lastStruck = target.Pos;
                        if (e.Amount > 0 && !Fast) yield return new WaitForSecondsRealtime(e.Amount >= OpenBattle.CritThreshold ? 0.1f : 0.06f);
                        // one weapon landing again at once (an autocannon's second shot, a sweep, a jump, a shot going through) follows on quickly
                        bool more = logCursor < battle.Log.Count && battle.Log[logCursor].Kind == OpenEventKind.Fired && battle.Log[logCursor].ShipId == e.ShipId && battle.Log[logCursor].Text == e.Text && !e.Missile;
                        if (quickVictim < 0 || effect.Kind != OpenEventKind.Destroyed || effect.ShipId != quickVictim)
                            yield return new WaitForSeconds(more ? 0.1f : 0.38f);
                        break;
                    }
                    case OpenEventKind.Shields:
                        for (int a = 0; a < 4; a++) sh.Arcs[a] += e.Amount;
                        Floater(P(sh.Pos) + new Vector2(0, -60), $"+{e.Amount} SHIELDS", Skin.Cyan, 12);
                        // the shield comes up: rings closing in on the ship
                        RingBurst(sh.Pos, battle.Ships[e.ShipId].Radius + 700f, Skin.Cyan, 0.4f);
                        RingBurst(sh.Pos, battle.Ships[e.ShipId].Radius + 300f, Skin.Cyan, 0.4f, 0.1f);
                        Hear("sfx_shield", sh.Pos);
                        yield return new WaitForSeconds(0.2f);
                        break;
                    case OpenEventKind.Boost:
                        if (e.CriticalMarker || (e.Effect != OpenEffect.None && consequences.ContainsKey(e.HitRef))) break;
                        if (e.Text == "SEEKER LOCKS ON" && flying.TryGetValue(e.Amount, out var seeking)) flying[e.Amount] = (seeking.Pos, e.ShipId, seeking.Mine);
                        yield return BoostShown(e, sh);
                        break;
                    case OpenEventKind.Burned:
                        // a fire takes its hull as the ship's turn begins
                        sh.Hull -= e.Amount;
                        Floater(Model(sh.Pos) + new Vector2(0, -70), $"FIRE  -{e.Amount}", Skin.Warn, 24);
                        SparkBurst(sh.Pos, 8, Skin.Warn, 0.5f);
                        Tint(e.ShipId, new Color(1f, 0.6f, 0.25f), 0.3f);
                        Jolt(0.2f);
                        Hear("sfx_fire", sh.Pos);
                        RebuildPanels();
                        yield return new WaitForSeconds(0.35f);
                        break;
                    case OpenEventKind.Vented:
                        Floater(P(sh.Pos) + new Vector2(0, -60), $"-{e.Amount} HEAT", Skin.Warn, 12);
                        yield return new WaitForSeconds(0.2f);
                        break;
                    case OpenEventKind.Collision:
                        sh.Hull -= e.Amount;
                        Floater(P(sh.Pos) + new Vector2(0, -70), e.Amount > 0 ? $"HIT {e.Text.ToUpperInvariant()}  -{e.Amount}" : e.Text == "a friendly ship" ? "HOLDS FOR A FRIEND" : "STOPPED AT THE EDGE", e.Amount > 0 ? Skin.Bad : Skin.Warn, 12);
                        if (e.Amount > 0)
                        {
                            Hear("sfx_hit", sh.Pos);
                            SparkBurst(sh.Pos, 8, Skin.Hex("c8c0b0"), 0.35f);
                            Tint(e.ShipId, new Color(1f, 0.3f, 0.25f), 0.25f);
                            Jolt(0.25f);
                        }
                        yield return new WaitForSeconds(0.4f);
                        break;
                    case OpenEventKind.Spawned:
                        sh.Pos = new Vector2(e.To.X, e.To.Y);
                        sh.Hull = battle.Ships[e.ShipId].MaxHull;
                        sh.Alive = true;
                        Floater(P(sh.Pos) + new Vector2(0, -30), battle.Ships[e.ShipId].IsCraft ? "LAUNCHED" : battle.Ships[e.ShipId].Echo ? "ECHO" : "ARRIVES", battle.Ships[e.ShipId].Side == OpenSide.Player ? PlayerCol : Skin.Bad, 12);
                        Redraw();
                        yield return new WaitForSeconds(0.12f);
                        break;
                    case OpenEventKind.Critical:
                        // The linked shot has already shown the changed side or system at contact.
                        break;
                    case OpenEventKind.Overheat:
                        sh.Hull -= e.Amount;
                        Floater(Model(sh.Pos) + new Vector2(0, -80), e.Amount > 0 ? $"{e.Text}  -{e.Amount}" : e.Text, Skin.Warn, 12);
                        Flash($"{battle.Ships[e.ShipId].Name} ended the turn {OpenBattle.StrainMargin} or more over its heat cap: reactor strain, -{e.Amount} hull.", 5f);
                        hint.text = flash;
                        Hear("sfx_overheat", sh.Pos);
                        yield return new WaitForSeconds(0.45f);
                        break;
                    case OpenEventKind.Comms:
                        yield return Comms(e.Text);
                        break;
                    case OpenEventKind.Escaped:
                        Floater(P(sh.Pos) + new Vector2(0, -40), "BREAKS OFF", Skin.Warn, 24);
                        Flash($"{battle.Ships[e.ShipId].Name} breaks off with {e.Amount} hull left. They will be back.", 6f);
                        hint.text = flash;
                        for (float t = 0; t < 0.6f; t += Time.deltaTime)
                        {
                            sh.Img.color = new Color(1f, 1f, 1f, 1f - t / 0.6f);
                            yield return null;
                        }
                        sh.Alive = false;
                        sh.Img.color = Color.white;
                        PlaceShips();
                        break;
                    case OpenEventKind.Destroyed:
                        if (!consequences.ContainsKey(e.HitRef))
                            Floater(P(sh.Pos) + new Vector2(0, -40), "DESTROYED", Skin.Bad, 24);
                        Hear(battle.Ships[e.ShipId].IsCraft ? "sfx_pop" : "sfx_explosion", sh.Pos);
                        // it breaks up: the table jumps, blasts spread across it one after another, and the hull burns out
                        flashed.Remove(e.ShipId);
                        Jolt(battle.Ships[e.ShipId].IsCraft ? 0.3f : 0.9f);
                        {
                            float big = battle.Ships[e.ShipId].Radius;
                            RingBurst(sh.Pos, big + 1200f, Skin.Hex("ffc46a"), 0.5f);
                            RingBurst(sh.Pos, big + 2200f, Skin.Bad, 0.6f, 0.12f);
                            RingBurst(sh.Pos, big + 3200f, WithA(Skin.Bad, 0.6f), 0.7f, 0.24f);
                            SparkBurst(sh.Pos, 16, Skin.Hex("ffc46a"), 0.6f);
                            SparkBurst(sh.Pos, 12, Color.white, 0.4f, 0.1f);
                            if (!battle.Ships[e.ShipId].IsCraft)
                            {
                                // and the wreck: slow grey debris drifting out long after the flash
                                SparkBurst(sh.Pos, 20, WithA(Muted, 0.9f), 1.6f, 0.15f);
                                SparkBurst(sh.Pos, 10, Skin.Warn, 1.1f, 0.3f);
                            }
                        }
                        bool decisive = e.ShipId == quickVictim;
                        if (decisive)
                        {
                            var banner = Glass(root, "Victory", 764, 112, 392, 64, Skin.BrassLight, 0.94f);
                            Ui.Heading(banner.transform, "Victory", 32, 0, 4, 392, 56, TextAlignmentOptions.Center, Skin.BrassLight);
                            if (logRoot != null) logRoot.SetAsLastSibling();
                            Sfx.Play("sfx_victory");
                        }
                        if (!Fast) yield return new WaitForSecondsRealtime(0.08f);
                        float burn = decisive ? 0.38f : 0.55f;
                        for (float t = 0; t < burn; t += Time.deltaTime)
                        {
                            // flickers white and red as it goes
                            bool hot = FlashOn && Mathf.FloorToInt(t * 6f) % 2 == 0 && t < 0.34f;
                            sh.Img.color = hot ? new Color(1f, 0.85f, 0.6f, 1f) : new Color(1f, 1f - t * 1.6f, 1f - t * 1.6f, 1f - t / burn);
                            yield return null;
                        }
                        sh.Alive = false;
                        sh.Img.color = Color.white;
                        PlaceShips();
                        break;
                }
            }
            theirPlayback = false;
            ApplySpeed();
            ShowActs(battle.Log.Count);
            SyncShown();
            selected = null;
            helmPreview = -1;
            wakes.Clear();
            PickHelm();
            bool newTurn = battle.Turn != doneTurn;
            if (newTurn)
            {
                // a new turn: everyone is to act again, starting from the flagship
                doneShips.Clear();
                doneTurn = battle.Turn;
                helm = -1;
                PickHelm();
            }
            // A free facing decision belongs to the mover even after spending the last AP.
            if (!faceMode) AdvanceIfDone();
            mode = battle.Outcome == OpenOutcome.Ongoing ? Mode.Idle : Mode.Over;
            if (coach != null && (coach.EndedTurn || newTurn || mode == Mode.Over)) EndCoach();
            Refresh();
            if (mode == Mode.Over)
            {
                // Help (including its Settings) and the Log must stay reachable when a hit ends the fight.
                while (helpShade != null || logRoot != null) yield return null;
                ShowEnd();
            }
            else if (upgrade != null)
            {
                Flash(result == null ? upgrade : $"{upgrade}   /   {result}", 3f);
                upgradeHint = true;
                ShowHint();
            }
        }

        static float PathLength(OpenEvent g)
        {
            if (g.Kind == OpenEventKind.MissileMoved || g.Path == null || g.Path.Length < 2) return OpenMath.Dist(g.From, g.To);
            float len = 0f;
            for (int i = 0; i + 1 < g.Path.Length; i++) len += OpenMath.Dist(g.Path[i], g.Path[i + 1]);
            return len;
        }

        /// <summary>Put a moving ship or salvo a fraction f of the way along its path.</summary>
        void Follow(OpenEvent g, float f)
        {
            if (g.Kind == OpenEventKind.MissileMoved)
            {
                if (flying.TryGetValue(g.Amount, out var m))
                    flying[g.Amount] = (Vector2.Lerp(new Vector2(g.From.X, g.From.Y), new Vector2(g.To.X, g.To.Y), f), m.Target, m.Mine);
                return;
            }
            var sh = shown[g.ShipId];
            if (g.Path == null || g.Path.Length < 2)
            {
                sh.Pos = Vector2.Lerp(new Vector2(g.From.X, g.From.Y), new Vector2(g.To.X, g.To.Y), f);
                return;
            }
            float want = PathLength(g) * f, run = 0f;
            for (int i = 0; i + 1 < g.Path.Length; i++)
            {
                float seg = OpenMath.Dist(g.Path[i], g.Path[i + 1]);
                if (run + seg >= want || i + 2 == g.Path.Length)
                {
                    float k = seg > 0f ? Mathf.Clamp01((want - run) / seg) : 1f;
                    var a = new Vector2(g.Path[i].X, g.Path[i].Y);
                    var b = new Vector2(g.Path[i + 1].X, g.Path[i + 1].Y);
                    sh.Pos = Vector2.Lerp(a, b, k);
                    // the model faces the way it is going on this piece of the arc, so it sweeps round as it moves
                    if ((b - a).sqrMagnitude > 1f)
                        sh.Heading = OpenMath.Norm(Mathf.RoundToInt(Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg));
                    AddWake(g.ShipId, sh.Pos);
                    return;
                }
                run += seg;
            }
        }

        /// <summary>
        /// Swing models round to new headings together, 15 degrees a step, so a turn passes through the facings in
        /// between instead of snapping. A turn of under 10 degrees just sets the heading.
        /// </summary>
        IEnumerator TurnShown(List<(int Id, int To)> turns)
        {
            bool any = true;
            while (any)
            {
                any = false;
                foreach (var (id, to) in turns)
                {
                    var sh = shown[id];
                    int left = Mathf.RoundToInt(Mathf.DeltaAngle(sh.Heading, to));
                    if (left == 0) continue;
                    if (Mathf.Abs(left) < 10) { sh.Heading = OpenMath.Norm(to); continue; }
                    sh.Heading = OpenMath.Norm(sh.Heading + System.Math.Sign(left) * Mathf.Min(Mathf.Abs(left), 15));
                    any = true;
                }
                if (!any) break;
                PlaceShips();
                Redraw();
                yield return new WaitForSeconds(0.035f);
            }
            PlaceShips();
        }

        void AddWake(int ship, Vector2 at)
        {
            if (!wakes.TryGetValue(ship, out var list)) wakes[ship] = list = new List<Vector2>();
            if (list.Count > 0 && (list[list.Count - 1] - at).sqrMagnitude < 90000f) return; // a point every 0.3 spans
            list.Add(at);
            if (list.Count > 16) list.RemoveAt(0);
        }

        /// <summary>Labels still floating: where each started and its size, so a new one that would touch them goes above.</summary>
        readonly List<(TextMeshProUGUI Label, Vector2 At, float Width, float Size)> floating = new List<(TextMeshProUGUI, Vector2, float, float)>();

        readonly List<int> flashDone = new List<int>();

        // One outlined material per font, shared by every floating number: asking a label for its own material makes a
        // new one each time, which is never freed and stops the labels drawing together.
        static readonly Dictionary<Material, Material> outlined = new Dictionary<Material, Material>();

        static Material Outlined(Material plain)
        {
            if (plain == null) return null;
            if (outlined.TryGetValue(plain, out var m) && m != null) return m;
            m = new Material(plain) { name = plain.name + " outlined" };
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 1f));
            outlined[plain] = m;
            return m;
        }

        // One contact per target. At 4x, update a single short-lived total for successive light hits.
        sealed class Contact
        {
            public Image Plate;
            public TextMeshProUGUI Label, Detail;
            public Image Edge;
            public int Hull, Shields, Count;
            public float Last;
            public bool Groupable, Important;
        }

        readonly Dictionary<int, Contact> contacts = new Dictionary<int, Contact>();

        static string HitWords(int hull, int shields, bool deflected, int count = 1)
        {
            if (count > 1)
            {
                string total = hull > 0 && shields > 0 ? $"{hull} HULL + {shields} SHIELDS"
                    : hull > 0 ? $"{hull} HULL" : shields > 0 ? $"{shields} SHIELDS" : "BLOCKED";
                return $"{count} HITS  /  {total}";
            }
            if (hull > 0) return $"{hull} HULL";
            if (shields > 0) return shields == 1 ? "1 SHIELD STRIPPED" : $"{shields} SHIELDS STRIPPED";
            return deflected ? "DEFLECTED" : "BLOCKED";
        }

        bool ShowHit(OpenEvent e, OpenEvent effect)
        {
            bool kill = effect.Kind == OpenEventKind.Destroyed;
            bool big = kill || effect.Effect != OpenEffect.None;
            bool minor = !big && e.Amount < OpenBattle.CritThreshold;
            bool groupable = speedSet >= 4f && minor;
            var tone = e.Amount > 0 ? HullTone : e.Absorbed > 0 ? Skin.Cyan : Skin.Text;
            if (contacts.TryGetValue(e.TargetId, out var prev) && prev.Plate != null)
            {
                if (groupable && prev.Groupable && Time.unscaledTime - prev.Last < 0.65f)
                {
                    prev.Hull += e.Amount;
                    prev.Shields += e.Absorbed;
                    prev.Last = Time.unscaledTime;
                    prev.Label.text = HitWords(prev.Hull, prev.Shields, false, ++prev.Count);
                    prev.Label.color = prev.Hull > 0 ? HullTone : prev.Shields > 0 ? Skin.Cyan : Skin.Text;
                    FitContact(prev, e.TargetId);
                    return true;
                }
                // Let the previous breach remain legible through a rapid follow-up.
                if (minor && prev.Important && Time.unscaledTime - prev.Last < 0.85f) return false;
            }
            string sub = kill ? "FINISHED BY " + battle.Get(e.ShipId).Name.ToUpperInvariant()
                : OpenFightReport.EffectText(effect).ToUpperInvariant();
            string main = big && e.Amount == 0 && e.Absorbed == 0 ? battle.Get(e.TargetId).Name.ToUpperInvariant()
                : HitWords(e.Amount, e.Absorbed, e.Deflected);
            var cue = ShowContact(e.TargetId, main, sub, tone, big);
            cue.Groupable = groupable;
            cue.Hull = e.Amount;
            cue.Shields = e.Absorbed;
            return false;
        }

        Contact ShowContact(int id, string main, string detail, Color tone, bool important)
        {
            if (contacts.TryGetValue(id, out var prior) && prior.Plate != null)
            {
                prior.Plate.gameObject.SetActive(false);
                Destroy(prior.Plate.gameObject);
            }
            var plate = Ui.Fill(overlayRoot, "Contact", 0, 0, 400, 0, new Color(0.012f, 0.026f, 0.06f, 0.98f));
            var label = Ui.Label(plate.transform, main, Skin.Mono, 32, tone, 0, 0, 400, 44, TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var cue = new Contact { Plate = plate, Label = label, Count = 1, Important = important, Last = Time.unscaledTime };
            if (important)
            {
                cue.Detail = Ui.Label(plate.transform, detail, Skin.Body, 32, Skin.BrassLight, 0, 35, 400, 42, TextAlignmentOptions.Center);
                cue.Detail.textWrappingMode = TextWrappingModes.NoWrap;
                cue.Edge = Ui.Fill(plate.transform, "Edge", 0, 82, 400, 3, Skin.BrassLight);
            }
            FitContact(cue, id);
            contacts[id] = cue;
            StartCoroutine(FadeContact(id, cue));
            return cue;
        }

        static Color HullTone => Skin.Hex("ff957b");

        // Prefer the space over the ship, then below or alongside it if another hull is there.
        void FitContact(Contact cue, int id)
        {
            float w = Mathf.Ceil(Mathf.Max(cue.Label.preferredWidth, cue.Detail != null ? cue.Detail.preferredWidth : 0) + 32);
            float h = cue.Important ? 85 : 44;
            cue.Label.rectTransform.sizeDelta = new Vector2(w, 44);
            if (cue.Important)
            {
                cue.Detail.rectTransform.sizeDelta = new Vector2(w, 42);
                cue.Edge.rectTransform.sizeDelta = new Vector2(w, 3);
            }
            var at = Model(shown[id].Pos);
            float left = Mathf.Clamp(at.x - w / 2, 12, Ui.RefW - w - 12);
            var box = new Rect(left, at.y - h - 60, w, h);
            bool Clear(Rect test)
            {
                if (test.y < 52 || test.yMax > 842 || test.x < 8 || test.xMax > Ui.RefW - 8) return false;
                foreach (var ship in battle.Ships)
                {
                    if (ship.Id == id || !shown[ship.Id].Alive) continue;
                    var p = Model(shown[ship.Id].Pos);
                    if (test.Overlaps(new Rect(p.x - 54, p.y - 38, 108, 84))) return false;
                }
                foreach (var other in contacts.Values)
                {
                    if (other == cue || other.Plate == null || !other.Plate.gameObject.activeSelf) continue;
                    var r = other.Plate.rectTransform;
                    if (test.Overlaps(new Rect(r.anchoredPosition.x, -r.anchoredPosition.y, r.rect.width, r.rect.height))) return false;
                }
                return true;
            }
            if (!Clear(box))
            {
                var below = new Rect(left, at.y + 74, w, h);
                var side = new Rect(at.x - w - 92, at.y - h / 2, w, h);
                var right = new Rect(at.x + 92, at.y - h / 2, w, h);
                if (Clear(below)) box = below;
                else if (Clear(side)) box = side;
                else if (Clear(right)) box = right;
                else box.y = Mathf.Clamp(box.y, 52, 842 - h);
            }
            cue.Plate.rectTransform.sizeDelta = box.size;
            cue.Plate.rectTransform.anchoredPosition = new Vector2(Mathf.Round(box.x), -Mathf.Round(box.y));
        }

        IEnumerator FadeContact(int id, Contact cue)
        {
            var group = cue.Plate.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            float hold = cue.Important ? 1.25f : 0.78f;
            while (cue.Plate != null)
            {
                float age = Time.unscaledTime - cue.Last;
                if (age > hold + 0.2f) break;
                group.alpha = Mathf.Clamp01((hold + 0.2f - age) / 0.2f);
                yield return null;
            }
            if (contacts.TryGetValue(id, out var current) && current == cue) contacts.Remove(id);
            if (cue.Plate != null) Destroy(cue.Plate.gameObject);
        }

        void Floater(Vector2 at, string text, Color col, float size, bool hot = false)
        {
            var t = Ui.Label(overlayRoot, text, size >= 24 ? Skin.Mono : Skin.Stencil, size, col, at.x - 200, at.y - size / 2f, 400, size + 4, TextAlignmentOptions.Center);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            var shared = Outlined(t.fontSharedMaterial);
            if (shared != null) t.fontSharedMaterial = shared;
            float width = t.preferredWidth;
            floating.RemoveAll(f => f.Label == null);
            // labels at once over one ship ("SPEED 1", "LAUNCHED") would print into each other: any that would touch go above
            for (bool moved = true; moved;)
            {
                moved = false;
                foreach (var f in floating)
                    if (Mathf.Abs(f.At.x - at.x) < (f.Width + width) / 2f + 8f && Mathf.Abs(f.At.y - at.y) < (f.Size + size) / 2f + 4f)
                    {
                        at.y = f.At.y - (f.Size + size) / 2f - 4f;
                        moved = true;
                    }
            }
            floating.Add((t, at, width, size));
            StartCoroutine(FloatUp(t, at, size, hot && FlashOn ? col : (Color?)null));
        }

        IEnumerator FloatUp(TextMeshProUGUI t, Vector2 at, float size, Color? cool = null)
        {
            // real time: at 2x or 4x a number still stays up long enough to read
            for (float s = 0; s < 1.1f; s += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
            {
                if (t == null) yield break;
                if (cool != null) t.color = s < 0.18f ? Color.Lerp(Color.white, cool.Value, s / 0.18f) : cool.Value;
                // it jumps up out of the hit and drops back before it drifts away (big numbers jump further)
                float pop = s < 0.2f ? Mathf.Sin(s / 0.2f * Mathf.PI) * (size >= 24 ? size / 2f : 5f) : 0f;
                t.rectTransform.anchoredPosition = new Vector2(Mathf.Round(at.x - 200), -Mathf.Round(at.y - size / 2f - (SettingsPanel.ReduceMotion ? 0 : s * 26f + pop)));
                t.alpha = s < 0.8f ? 1f : 1f - (s - 0.8f) / 0.3f;
                yield return null;
            }
            if (t != null) Destroy(t.gameObject);
        }

        // ---------------------------------------------------------------- dialogs

        void ShowEnd()
        {
            if (finishedField != null)
            {
                StartCoroutine(EndSequence());
                return;
            }
            var shade = Shade("Shade", 0.6f);
            var d = Glass(shade, "End", 660, 340, 600, 300, HoloA(0.8f), 0.94f).transform;
            bool won = battle.Outcome == OpenOutcome.Victory;
            Ui.Heading(d, won ? "The yard is yours" : "Fleet lost", 32, 0, 40, 600, 40, TextAlignmentOptions.Center, won ? Skin.BrassLight : Skin.Bad);
            Ui.Body(d, $"Turn {battle.Turn}. This is a prototype of battle without a grid: one fight, no rewards.", 16, 50, 110, 500, 60, TextAlignmentOptions.Top, Skin.Dim);
            HoloBtn(d, "Again", 60, 200, 220, 60, () => Begin(seed + 1), 32);
            HoloBtn(d, "Menu", 320, 200, 220, 60, () => SceneManager.LoadScene("Menu"), 32);
        }

        /// <summary>
        /// Up to two lines on a lost fight: the enemy gun that took the most hull, and (only past 40%) how much came in
        /// through sides with no armor left.
        /// </summary>
        List<string> Debrief()
        {
            var lines = new List<string>();
            var db = OpenDebrief.Of(battle);
            if (db.KillerId < 0) return lines;
            string ship = db.KillerShip.StartsWith("The ") ? "the " + db.KillerShip.Substring(4) : "the " + db.KillerShip;
            lines.Add(string.IsNullOrEmpty(db.KillerWeapon)
                ? $"Most of it came from {ship}: {db.KillerHull} hull."
                : $"Most of it came from {ship}'s {db.KillerWeapon}: {db.KillerHull} hull.");
            if (db.BareArcPercent > 40) lines.Add($"{db.BareArcPercent}% came through sides with no armor left.");
            return lines;
        }

        // ---------------------------------------------------------------- the Log

        RectTransform logRoot;
        /// <summary>Which page of the Log is open: 0 is the newest.</summary>
        int logPage;
        const int LogRows = 20;

        /// <summary>The fight in plain sentences, newest turn first: each half-round under its own heading, its lines in order.</summary>
        void ShowLog()
        {
            logPage = 0;
            OpenLog();
        }

        void OpenLog()
        {
            if (battle == null) return;
            if (logRoot != null) CloseLog();
            // newest half-round first; within one, what happened in the order it happened
            var groups = new List<(int Turn, bool Theirs, List<string> Lines)>();
            foreach (var l in OpenNarration.Lines(battle))
            {
                if (groups.Count == 0 || groups[groups.Count - 1].Turn != l.Turn || groups[groups.Count - 1].Theirs != l.Theirs)
                    groups.Add((l.Turn, l.Theirs, new List<string>()));
                groups[groups.Count - 1].Lines.Add(l.Text);
            }
            groups.Reverse();
            var rows = new List<(bool Head, bool Theirs, string Text)>();
            foreach (var g in groups)
            {
                if (rows.Count % LogRows == LogRows - 1) rows.Add((false, false, null)); // a heading never ends a page
                rows.Add((true, g.Theirs, $"Turn {g.Turn}  -  {(g.Theirs ? "theirs" : "yours")}"));
                foreach (string line in g.Lines) rows.Add((false, g.Theirs, line));
            }
            int pages = Mathf.Max(1, (rows.Count + LogRows - 1) / LogRows);
            logPage = Mathf.Clamp(logPage, 0, pages - 1);

            var shade = Shade("LogShade", 0.7f);
            logRoot = (RectTransform)shade;
            ShowHint();
            const float W = 1240f;
            var d = Ui.Plate(shade, "Log", (Ui.RefW - W) / 2f, 80, W, 900).rectTransform;
            Ui.PopHeader(d, "This fight", "Log", closable: true);
            Ui.PopClose(d, "Close", CloseLog);
            float y = 106f;
            if (rows.Count == 0)
            {
                Ui.Body(d, "Nothing has happened yet.", 16, Ui.PopPad, y, W - 2 * Ui.PopPad, 22, TextAlignmentOptions.TopLeft, Skin.Dim);
                y += 26f;
            }
            for (int i = logPage * LogRows; i < rows.Count && i < (logPage + 1) * LogRows; i++)
            {
                var row = rows[i];
                if (row.Text == null) continue;
                if (row.Head)
                {
                    if (i > logPage * LogRows) y += 6f;
                    Ui.Stamp(d, row.Text, 12, Ui.PopPad, y + 6, W - 2 * Ui.PopPad, 14, TextAlignmentOptions.Left, row.Theirs ? Skin.Hex(Gloss.Danger) : Skin.BrassLight);
                    Ui.Fill(d, "Rule", Ui.PopPad, y + 24, W - 2 * Ui.PopPad, 1, WithA(Holo, 0.18f));
                }
                else
                {
                    var t = Ui.Body(d, row.Text, 16, Ui.PopPad + 16, y + 2, W - 2 * Ui.PopPad - 16, 22, TextAlignmentOptions.TopLeft, Skin.Text);
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    t.overflowMode = TextOverflowModes.Ellipsis;
                }
                y += 26f;
            }
            if (pages > 1)
            {
                Ui.Stamp(d, $"Page {logPage + 1} of {pages}", 12, Ui.PopPad, y + 40, 300, 14, TextAlignmentOptions.Left, Skin.Dim);
                Ui.PopFooterPlain(d, y,
                    ("Older", () => { if (logPage < pages - 1) { logPage++; OpenLog(); } }),
                    ("Newer", () => { if (logPage > 0) { logPage--; OpenLog(); } }));
            }
            else Ui.PopFooter(d, y);
        }

        void CloseLog()
        {
            if (logRoot == null) return;
            Destroy(logRoot.gameObject);
            logRoot = null;
            ShowHint();
        }

        /// <summary>Bring the verdict down over the field, count through the fight, then name the top gun.</summary>
        IEnumerator VictorySequence()
        {
            var report = OpenFightReport.Of(battle);
            var shade = Shade("Shade", 0f);
            if (logRoot != null) logRoot.SetAsLastSibling();
            var dim = shade.GetChild(0).GetComponent<Image>();
            int opened = Time.frameCount;
            bool skipped = SettingsPanel.ReduceMotion;
            bool Skip()
            {
                if (skipped || logRoot != null || helpShade != null) return skipped = true;
                if (Time.frameCount == opened) return false;
                var kb = Keyboard.current;
                return skipped = Mouse.current?.leftButton.wasPressedThisFrame == true ||
                    kb?.enterKey.wasPressedThisFrame == true || kb?.spaceKey.wasPressedThisFrame == true;
            }

            for (float t = 0; t < 0.30f && !Skip(); t += Time.unscaledDeltaTime)
            {
                dim.color = WithA(Color.black, 0.65f * t / 0.30f);
                yield return null;
            }
            dim.color = WithA(Color.black, 0.65f);

            const float W = 928, H = 800, pad = 56, inner = W - 2 * pad;
            var pane = Glass(shade, "End", (Ui.RefW - W) / 2, (Ui.RefH - H) / 2, W, H, Skin.BrassLight, 0.985f);
            pane.raycastTarget = true;
            var d = pane.transform;
            var title = Ui.Box(d, "Verdict", 0, 18, W, 72);
            title.pivot = new Vector2(0.5f, 0.5f);
            title.anchoredPosition += new Vector2(W / 2, -36);
            Ui.Heading(title, "Victory", 48, 0, 0, W, 72, TextAlignmentOptions.Center, Skin.BrassLight);
            var hint = Ui.Label(d, "Click or press Enter to reveal all", Skin.Body, 16, Skin.Dim,
                pad, H - 86, inner, 46, TextAlignmentOptions.Center);
            Sfx.Play("sfx_victory");
            // Keep the pixel type on whole scales, as in the original verdict.
            for (int k = 3; k >= 1 && !Skip(); k--)
            {
                title.localScale = new Vector3(k, k, 1);
                if (k == 1 && ShakeOn) Jolt(0.35f);
                for (float t = 0; t < 0.06f && !Skip(); t += Time.unscaledDeltaTime) yield return null;
            }
            title.localScale = Vector3.one;
            if (FlashOn && !Skip())
            {
                var sweep = Ui.Fill(d, "Sweep", 0, 18, 6, 72, WithA(Color.white, 0.7f));
                for (float t = 0; t < 0.35f && !Skip(); t += Time.unscaledDeltaTime)
                {
                    sweep.rectTransform.anchoredPosition = new Vector2(Mathf.Round((W - 6) * t / 0.35f), -18);
                    sweep.color = WithA(Color.white, 0.7f * (1 - t / 0.35f));
                    yield return null;
                }
                Destroy(sweep.gameObject);
            }

            string turns = battle.Turn == 1 ? "1 turn" : $"{battle.Turn} turns";
            string encounter = string.IsNullOrEmpty(battle.Title) ? turns : $"{battle.Title}   /   {turns}";
            var subtitle = Ui.Label(d, encounter, Skin.Body, 32, Skin.Text, pad, 88, inner, 44, TextAlignmentOptions.Center);
            if (subtitle.preferredWidth > inner) subtitle.fontSize = Skin.Snap(Skin.Body, 16);
            var boss = battle.Ships.Find(s => s.IsCommander);
            string moment = report.Moment == "" ? "The field is yours." : report.Moment;
            if (boss != null && boss.Escaped) moment += $" {boss.Name} broke off and will return.";
            else if (boss != null && !boss.Alive) moment += $" {battle.Title} is dead.";
            var line = Ui.Label(d, moment, Skin.Body, 32, Skin.Text, pad, 132, inner, 76, TextAlignmentOptions.Center);
            if (line.GetPreferredValues(moment, inner, 0).y > 76) line.fontSize = Skin.Snap(Skin.Body, 16);
            Ui.Fill(d, "Rule", pad, 214, inner, 2, WithA(Skin.BrassLight, 0.35f));
            for (float t = 0; t < 0.2f && !Skip(); t += Time.unscaledDeltaTime) yield return null;

            var rows = new (string label, int value, string suffix, Color tone)[]
            {
                ("Enemies destroyed", report.Kills, $" / {report.Enemies}", Skin.Bad),
                ("Hull damage dealt", report.Dealt, "", Skin.Bad),
                ("Shields stripped", report.Stripped, "", Skin.Cyan),
                ("Critical hits", report.Crits, "", Skin.Warn),
                (report.Best > 0 ? $"Biggest hit   /   {report.BestBy}" : "Biggest hit", report.Best, "", Lit),
                ("Hull damage taken", report.Taken, "", Skin.Good),
                ("Ships lost", report.Lost, $" / {report.Fleet}", report.Lost == 0 ? Skin.Good : Skin.Bad),
                ($"{battle.CrewName} spent", report.Paid, "", Skin.BrassLight)
            };
            var tally = Ui.Box(d, "Tally", pad, 224, inner, rows.Length * 48);
            float y = 0;
            foreach (var row in rows)
            {
                var label = Ui.Label(tally, row.label, Skin.Body, 32, Skin.Text, 0, y, inner - 200, 46, TextAlignmentOptions.Left);
                if (label.preferredWidth > inner - 200) label.fontSize = Skin.Snap(Skin.Body, 16);
                var num = Ui.Label(tally, "0", Skin.Mono, 32, Color.Lerp(row.tone, Color.white, 0.25f),
                    inner - 192, y, 192, 46, TextAlignmentOptions.Right);
                Ui.Fill(tally, "Rule", 0, y + 46, inner, 1, WithA(Holo, 0.18f));
                if (!Skip()) Sfx.Play("sfx_pop", 0.6f);
                int shown = 0;
                for (float t = 0; t < 0.30f && row.value > 0 && !Skip(); t += Time.unscaledDeltaTime)
                {
                    int value = Mathf.RoundToInt(row.value * t / 0.30f);
                    if (value != shown)
                    {
                        // Cap ticks even for a large hit total or a slow frame.
                        int step = Mathf.Max(1, Mathf.CeilToInt(row.value / 6f));
                        if (value / step != shown / step) Sfx.Play("sfx_click", 0.25f);
                        shown = value;
                        num.text = value.ToString();
                    }
                    yield return null;
                }
                num.text = row.value + row.suffix;
                y += 48;
                for (float t = 0; t < 0.12f && !Skip(); t += Time.unscaledDeltaTime) yield return null;
            }

            if (report.TopDamage > 0)
            {
                string top = $"{BattleLauncher.TopShipTitle}   /   {report.TopShip}   /   {report.TopDamage} hull damage";
                var gun = Ui.Label(d, top, Skin.BodyBold, 32, Skin.BrassLight, pad, 620, inner, 60, TextAlignmentOptions.Center);
                if (gun.preferredWidth > inner) gun.fontSize = Skin.Snap(Skin.BodyBold, 16);
                if (!Skip()) Sfx.Play("sfx_coin", 0.7f);
                for (float t = 0; t < 0.2f && !Skip(); t += Time.unscaledDeltaTime) yield return null;
            }
            hint.gameObject.SetActive(false);
            HoloBtn(d, "Log", pad, H - 92, 152, 58, ShowLog, 32);
            var next = HoloBtn(d, battle.IsGate ? "Continue" : "Continue to salvage", W - pad - 424, H - 96, 424, 66, Continue, 32, Skin.BrassLight);
            if (!skipped) Sfx.Play("sfx_click", 0.5f);
            yield return ArmContinue(next);
        }

        IEnumerator ArmContinue(Button next)
        {
            // Revealing the last row must never also dismiss the result.
            next.interactable = false;
            yield return null;
            while (Keyboard.current?.enterKey.isPressed == true || Mouse.current?.leftButton.isPressed == true) yield return null;
            if (next != null) next.interactable = endReady = true;
        }



        /// <summary>Victories count up on the field. Losses and withdrawals lead with what happened.</summary>
        IEnumerator EndSequence()
        {
            if (quickVictim >= 0)
            {
                Continue();
                yield break;
            }
            if (battle.Outcome == OpenOutcome.Victory)
            {
                yield return VictorySequence();
                yield break;
            }
            bool standoff = battle.Outcome == OpenOutcome.Withdrawal;
            var accent = standoff ? Skin.Warn : Skin.Bad;
            var shade = Shade("Shade", 0.72f);
            if (logRoot != null) logRoot.SetAsLastSibling();
            const float W = 1024, H = 496;
            var pane = Glass(shade, "End", (Ui.RefW - W) / 2, (Ui.RefH - H) / 2, W, H, WithA(accent, 0.8f), 0.985f);
            pane.raycastTarget = true;
            var d = pane.transform;
            var report = OpenFightReport.Of(battle);
            string verdict = standoff ? "Disengaged" : "Fleet lost";
            string turns = battle.Turn == 1 ? "1 turn" : $"{battle.Turn} turns";
            Ui.Heading(d, verdict, 48, 0, 18, W, 72, TextAlignmentOptions.Center, accent);
            Ui.Label(d, battle.Title == "" ? turns : $"{battle.Title}   /   {turns}",
                Skin.Body, 32, Skin.Text, 24, 86, W - 48, 44, TextAlignmentOptions.Center);
            Ui.Fill(d, "Rule", 56, 138, W - 112, 2, WithA(accent, 0.35f));
            Sfx.Play("sfx_defeat");

            var story = Ui.Box(d, "Moment", 48, 148, W - 96, 228);
            string moment = report.Moment != "" ? report.Moment : standoff ? "Neither fleet broke through."
                : "Your fleet fell.";
            Ui.Label(story, moment, Skin.Body, 32, Skin.Text, 0, 0, W - 96, 84, TextAlignmentOptions.Center);
            string detail = "";
            var boss = battle.Ships.Find(s => s.IsCommander);
            if (boss != null && boss.Escaped) detail = $"{boss.Name} broke off and will return.";
            else if (boss != null && !boss.Alive) detail = $"{battle.Title} is dead.";
            else if (standoff) detail = "Time lost. No salvage recovered.";
            else detail = string.Join(" ", Debrief());
            var caption = Ui.Label(story, detail, Skin.Body, 32, Skin.Text, 12, 82, W - 120, 62, TextAlignmentOptions.Center);
            if (caption.preferredWidth > W - 120) caption.fontSize = Skin.Snap(Skin.Body, 16);
            string lost = report.Lost == 0 ? "No ships lost" : report.Lost == 1 ? "1 ship lost" : $"{report.Lost} ships lost";
            string cost = report.Paid > 0 ? $"{report.Paid} {battle.CrewName} spent   /   " : "";
            Ui.Label(story, cost + lost, Skin.Body, 32, report.Lost == 0 ? Skin.Good : Skin.Warn, 0, 160, W - 96, 48, TextAlignmentOptions.Center);

            var stats = Ui.Box(d, "Tally", 56, 152, W - 112, 222);
            void Row(int col, int row, string name, string value)
            {
                float x = col * 472, y = row * 52;
                var text = Ui.Label(stats, name, Skin.Body, 32, Skin.Text, x, y, 330, 48, TextAlignmentOptions.Left);
                if (text.preferredWidth > 330) text.fontSize = Skin.Snap(Skin.Body, 16);
                Ui.Label(stats, value, Skin.Mono, 32, Skin.BrassLight, x + 330, y, 110, 48, TextAlignmentOptions.Right);
                Ui.Fill(stats, "Rule", x, y + 49, 440, 1, WithA(Holo, 0.2f));
            }
            Row(0, 0, "Enemies destroyed", $"{report.Kills} / {report.Enemies}");
            Row(0, 1, "Hull damage dealt", report.Dealt.ToString());
            Row(0, 2, "Shields stripped", report.Stripped.ToString());
            Row(0, 3, "Critical hits dealt", report.Crits.ToString());
            Row(1, 0, report.Best > 0 ? $"Best hit / {report.BestBy}" : "Best hit", report.Best.ToString());
            Row(1, 1, "Enemy fire to hull", report.Taken.ToString());
            Row(1, 2, "Ships lost", $"{report.Lost} / {report.Fleet}");
            Row(1, 3, $"{battle.CrewName} spent", report.Paid.ToString());
            stats.gameObject.SetActive(false);

            Ui.Fill(d, "Rule", 56, 382, W - 112, 2, WithA(accent, 0.35f));
            var toggle = HoloBtn(d, "Breakdown", 56, 410, 220, 54, null, 32);
            toggle.onClick.AddListener(() =>
            {
                Sfx.Play("sfx_click");
                bool show = !stats.gameObject.activeSelf;
                stats.gameObject.SetActive(show);
                story.gameObject.SetActive(!show);
                toggle.GetComponentInChildren<TextMeshProUGUI>().text = show ? "SUMMARY" : "BREAKDOWN";
            });
            HoloBtn(d, "Log", 292, 410, 144, 54, ShowLog, 32);
            var next = HoloBtn(d, "Continue", 544, 404, 424, 66, Continue, 32, accent);
            yield return ArmContinue(next);
        }

        /// <summary>The battle rules, one topic to a page: the list on the left, the page in a column narrow enough to read.</summary>
        static readonly (string title, string text)[] HelpTopics =
        {
            ("Basics", "Ships stand on round bases anywhere on the field and face one of eight headings."),
            ("Actions", "Each ship has its own abilities, from its modules and hull, and 2 actions a turn (the flagship 3). Abilities cost actions and heat; each weapon fires once a turn and some abilities must rest. Actions left at the end can go on Guard: the ship fires at the first enemy that moves into its arc, or shoots down a salvo aimed at it."),
            ("Fleet orders", "Paid with command, 3 a turn. Every order the fleet has is on the bar each turn and rests after use. Every fleet has Concentrate Fire, Hold the Line, Rally and Emergency Burn; others are won."),
            ("Moving", "The ring round each ship is how far it can still move this turn: its speed in spans. Click inside it and the ship goes there in a straight line, as many times as the ring allows. Wrecks, enemy ships and the edge block it; it passes your own ships but cannot stop on them. Amber rings: how far each Burn would take it. Click out there to burn (Shift-click: no question). Tab or click a ship to switch."),
            ("Facing", "A ship ends a move facing the way it went. Press on the spot and drag to move and face in one go; or click, then pick from the fan, up to its agility either side, or press A and D. Turning is free and takes effect at once, so move, face, then fire. With Ranges on (key R) a planned move shows where the ship's guns would reach from there. Hard About and Come About let the ship turn 90 or 45 further this turn. Nothing of yours drifts when the turn ends."),
            ("Missiles", "A salvo can be launched at anything in range, whatever the arc, and flies its speed, 8 to 12 spans, each time your turn ends until it hits (the card says how far). Wrecks and rocks in its path stop it. Enemy cruisers and the battleship launch too: watch for INCOMING marks."),
            ("Guns", "Guns need the target in arc, in range and in sight. Pick a weapon and its arcs light up; where a wreck or rock stands in the way the arc goes dark behind it."),
            ("Flanking", "A hit lands on the side of the target that faces the shooter. Shields soak first, then the armor of that arc. Most ships have none aft. Each ship's shields are the cyan arcs round its base, one line per point; a red dash is a side with none."),
            ("The enemy", "When you end the turn each enemy fires every gun that bears from where it sits (the callout over it lists them), then moves as your ships do: a dotted track shows the ring it will move to, and it goes there whatever you do (unless Hushed or Snared), then turns to face. Hover an enemy to see where its guns bear, and end your turn outside those arcs or behind a wreck. Hover End turn to see what their guns will take from each of your ships; a move under the pointer says how many guns it will be under there. If the ship an enemy aimed at gets clear of all its guns, its line turns grey: SLIPPED."),
            ("Range and focus", "A gun inside a third of its range is point blank, +2; past two thirds it is at long range, -1. Every hit on a ship after the first in a turn does +1. A ship that has not moved reaches a span further; one that moved its whole ring is evading, +1 armor until its next turn."),
            ("Breaches, marks and flak", "A critical hit leaves the side it came through Breached: its armor counts as 0 until the ship is repaired. A Marked ship takes 1 more from each of the next so many hits; marks stack. Flak hits every enemy craft near the ship and shoots down every salvo there. In an elite, gate or nemesis fight the enemy has both: its lead ship marks the ship it aims at every third turn, and its smallest ship is a picket whose flak takes one of your salvoes a turn and hits your craft within 4 spans."),
            ("Ordnance", "A salvo flies a set distance each turn and homes in; a wreck or rock in its path stops it. A Seeker steers round them, and takes the nearest enemy if its target is gone. A cluster torpedo Bursts where it lands: every other ship within 3 spans is hit, yours too. A Mine is laid astern and waits: it goes off when an enemy ship's move passes within 2 spans, and does its damage to every ship within 3 spans, yours too. Craft do not set mines off. At a gate, or against a commander, the enemy brings its own: seeker and cluster torpedoes, and a picket that lays mines astern. A move that would set one off is drawn in orange. Flak and a ship on guard stop salvoes."),
            ("Fire and ion", "Plasma past the shields leaves a ship Burning: it loses that much hull as each of its turns begins, 1 less each time; Vent Plasma or repairs put it out. Ion takes shields, not hull, and leaves a ship Ionised: no shields come back while it lasts, and a ship of yours has an action fewer. Only an elite's lead ship, a gate's or a nemesis uses either on you. A lance ignores armor."),
            ("Controls", "Drag or the arrow keys pan the field; the wheel or Z zooms; Space centres on the ship you are steering. Tab goes to the next ship that can still act, F is done with this ship, Enter ends the turn. L opens the Log: every shot of the fight in words. The enemy's turn plays at the speed set in Settings; hold Space while it plays for 4x."),
        };

        Transform helpShade;

        void CloseHelp()
        {
            Destroy(helpShade.gameObject);
            helpShade = null;
            ShowHint();
        }

        void ShowHelp() => ShowHelp(0);

        void ShowHelp(int topic)
        {
            var shade = helpShade = Shade("HelpShade", 0.7f);
            ShowHint();
            var d = Glass(shade, "Help", 410, 150, 1100, 780, HoloA(0.8f), 0.95f).transform;
            Ui.Heading(d, "Battle rules", 32, 40, 34, 400, 40);
            Ui.Hotkey(HoloBtn(d, "Close", 910, 30, 150, 40, CloseHelp, 16), Key.Escape);
            var page = Ui.Box(d, "Page", 330, 106, 730, 570);
            var mark = Ui.Fill(d, "Mark", 32, 0, 4, 36, Holo);
            void Open(int i)
            {
                Ui.Clear(page);
                Ui.Place(mark.rectTransform, 32, 106 + i * 42, 4, 36);
                Ui.Heading(page, HelpTopics[i].title, 32, 0, 0, 700, 40, TextAlignmentOptions.Left, Skin.BrassLight);
                Ui.Body(page, HelpTopics[i].text, 16, 2, 56, 580, 500);
            }
            for (int i = 0; i < HelpTopics.Length; i++)
            {
                int k = i;
                HoloBtn(d, HelpTopics[i].title, 44, 106 + i * 42, 250, 36, () => Open(k), 16);
            }
            Open(Mathf.Clamp(topic, 0, HelpTopics.Length - 1));
            var again = HoloBtn(d, "Replay tips", 630, 710, 200, 40, () => { CloseHelp(); StartCoach(); }, 16);
            again.interactable = mode != Mode.Over;
            Tip.On(again.targetGraphic, "Replay tips", "Show opening suggestions until the end of this turn.");
            // shake, flashes and the burn question are settings, and live with the rest of them
            HoloBtn(d, "Settings", 850, 710, 210, 40, () => SettingsPanel.Show(shade), 16);
        }
    }

    /// <summary>Pointer events on the field: click, move, drag to pan and the wheel to zoom.</summary>
    public sealed class BoardInput : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        public System.Action<PointerEventData> Click, Move, Drag, Scroll, BeginDrag, EndDrag;
        public System.Action Exit;

        public void OnPointerClick(PointerEventData e) => Click?.Invoke(e);
        public void OnPointerMove(PointerEventData e) => Move?.Invoke(e);
        public void OnPointerExit(PointerEventData e) => Exit?.Invoke();
        public void OnBeginDrag(PointerEventData e) => BeginDrag?.Invoke(e);
        public void OnDrag(PointerEventData e) => Drag?.Invoke(e);
        public void OnEndDrag(PointerEventData e) => EndDrag?.Invoke(e);
        public void OnScroll(PointerEventData e) => Scroll?.Invoke(e);
    }
}
