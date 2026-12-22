using System;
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
    /// <summary>
    /// The sector map: branching nodes, the race track along the top, the fleet on the left. Whatever the run
    /// is waiting for (a fight to start, a reward, an event, a shipyard visit, the end) opens as a dialog
    /// over it. Every click goes through <see cref="RunRules"/> and is saved straight away.
    /// </summary>
    public sealed partial class MapScreen : MonoBehaviour
    {
        const float LeftW = 330f, TopH = 52f, FleetW = 300f;

        RunState run;
        RunContent content;
        RectTransform root, mapRoot, fleetRoot, trackRoot, topRoot, overlay;
        TextMeshProUGUI infoText;
        readonly List<Image> pulsing = new List<Image>();
        string notice = "";
        List<MapNode> exits;
        // Cosmetic only. Commit still saves the real fitted/loose item before the map is drawn.
        int salvageItem = -1;
        bool animateReceipt;
        bool familiarMap;

        public RunState Run => run;

        void Awake()
        {
            run = Game.Run ?? Game.EnsureRun();
            content = Game.Content; // after the run: the save says which faction's content
            // The first briefing marks itself read when closed. Keep the ring explanation
            // through that first departure, even after the Edict refreshes the map.
            familiarMap = run.Sector > 1 || Game.Profile.BriefedFactions?.Contains(run.Faction) == true;
            Ui.SetTone(run.Faction);
            Ui.SetLook(run.Faction);
            Music.Play("music_map");
            Gloss.Rival = content.Faction.RivalName;
            Gloss.Crew = content.Faction.CrewName;
            Gloss.Craft = content.Faction.CraftName;
            Gloss.ArtPrefix = content.Faction.Id == ContentLoader.Ascendancy ? "" : content.Faction.Id.Substring(0, 3) + "_";

            var cam = Camera.main;
            if (cam != null) cam.backgroundColor = Skin.Ink;
            var canvas = Ui.Canvas("Map");
            canvas.transform.SetParent(transform, false);
            root = Ui.Root(canvas);
            root.gameObject.AddComponent<ChoiceAudio>();
            shownSector = run.Sector;
            string mapArt = content.Faction.SectorInfo(run.Sector).MapArt;
            // The Drift's broken world is bright: it is held back further so the nodes still read against it.
            Ui.Backdrop(root, ArtLibrary.Instance.Sprite(mapArt) != null ? mapArt : "starmap_bg_sector1", run.Sector > 1 ? new Color(0.56f, 0.56f, 0.64f) : new Color(0.72f, 0.72f, 0.8f));

            mapRoot = Ui.Box(root, "Map", 0, 0, Ui.RefW, Ui.RefH);
            var top = Ui.Img(root, "TopBar", Skin.Header, 0, 0, Ui.RefW, TopH, Color.white, true);
            top.raycastTarget = true;
            topRoot = Ui.Box(top.transform, "Content", 0, 0, Ui.RefW, TopH);
            // The fleet is a few compact cards floating over the map, not a wall down the left side.
            fleetRoot = Ui.Box(root, "Fleet", 12, TopH + 12, FleetW, Ui.RefH - TopH - 24);
            // tall enough that the second rival's name under the track clears the frame
            var track = Ui.Panel(root, "Race", LeftW + 10, TopH + 12, Ui.RefW - LeftW - 22, 108);
            trackRoot = Ui.Box(track.transform, "Content", 0, 4, Ui.RefW - LeftW - 22, 100); // centred in the taller bar
            var info = Ui.Img(root, "Info", Skin.Slot, LeftW + 10, Ui.RefH - 68, Ui.RefW - LeftW - 22, 56, Color.white, true);
            infoText = Ui.Body(info.transform, "", 16, 18, 6, Ui.RefW - LeftW - 60, 44, TextAlignmentOptions.Left);
            Ui.Glossed(infoText, true);
            infoText.overflowMode = TextOverflowModes.Ellipsis;

            overlay = Ui.Box(root, "Overlay", 0, 0, Ui.RefW, Ui.RefH);
            overlay.gameObject.SetActive(false);
            if (run.Phase == RunPhase.Reward || Game.MapInputAfter > Time.realtimeSinceStartupAsDouble)
                GuardInput(Game.MapInputAfter);
            Refresh();
        }

        // the battle and the menu keep the plain kit
        void OnDestroy() => Ui.SetLook("");

        // Resolve a skip after UI input. The press that reveals a hidden dialog must
        // never double as a hotkey or click on one of its choices.
        void LateUpdate()
        {
            bool still = SettingsPanel.ReduceMotion;
            AnimateNavigation(still);
            if (overlay.gameObject.activeSelf)
            {
                dialogFrame = Time.frameCount;
                return;
            }
            float a = still || !SettingsPanel.Flash ? 1f : 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.2f));
            foreach (var img in pulsing)
                if (img != null) img.color = Skin.Alpha(img.color, a);
        }

        // ---------------------------------------------------------------- refresh

        void Commit(string error, string denial = "sfx_deny")
        {
            if (error != null)
            {
                notice = char.ToUpperInvariant(error[0]) + error.Substring(1) + ".";
                Sfx.Play(denial);
            }
            else
            {
                notice = "";
                Game.Save();
            }
            Refresh();
        }

        int shownSector, dialogFrame = -9;

        public void Refresh()
        {
            if (flight != null && flight.Launched) FinishFlight();
            Ui.SetLook(run.Faction);
            if (run.Phase != RunPhase.Reward) simReport = "";
            // A new sector has its own sky: load the map again rather than repaint this one.
            if (run.Sector != shownSector)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(Game.MapScene);
                return;
            }
            RefreshTop();
            RefreshFleet();
            RefreshTrack();
            RefreshMap();
            SetInfo(DefaultInfo());
            if (arrivalPlaying || endScenePlaying) return; // the arrival scene, or the ending, owns the overlay until it hands over to the dialog
            Ui.Clear(overlay);
            overlay.gameObject.SetActive(false);
            switch (run.Phase)
            {
                case RunPhase.Hail: ShowHail(); break;
                case RunPhase.Battle: ShowBattlePrompt(); break;
                case RunPhase.Reward: ShowReward(); break;
                case RunPhase.Event: ArriveAtEvent(content.Event(run.EventId), ShowEvent); break;
                case RunPhase.EventResult: ShowEventResult(); break;
                case RunPhase.Shipyard: ArriveAtShipyard(ShowShipyard); break;
                case RunPhase.Over: ShowRunOver(); break;
                case RunPhase.SectorClear:
                    if (Veterancy.Waiting(run) >= 0) ShowPerkChoice();
                    else ShowSectorClear();
                    break;
                case RunPhase.Map:
                    if (Veterancy.Waiting(run) >= 0) ShowPerkChoice();
                    else if (!run.BriefingSeen && run.CurrentNode < 0) ShowBriefing();
                    else if (run.EdictChoices.Count > 0) ShowEdictChoice();
                    break;
            }
            if (run.Phase == RunPhase.Map && !overlay.gameObject.activeSelf) SettleHonours();
        }

        string DefaultInfo()
        {
            if (run.Phase == RunPhase.Map)
            {
                if (exits.Count == 1)
                    return LaneInfo(exits[0], true) + $"Only route   /   {RouteName(exits[0])}. Refit or click to travel.";
                if (RunRules.LanesMined(run, content))
                {
                    var jump = exits.Find(n => RunRules.IsJump(run, n.Id));
                    return $"<color=#ff906e>{content.Faction.RivalName} mines   /   up to {content.Config.MineDamage} hull per ship on normal lanes.</color>   " +
                        (jump == null ? "Ships keep at least 1 hull." : LaneInfo(jump));
                }
            }
            if (!string.IsNullOrEmpty(notice)) return $"<color=#f0a040>{notice}</color>";
            if (run.Phase != RunPhase.Map) return "";
            var bypass = exits.Find(n => RunRules.IsJump(run, n.Id));
            if (bypass != null) return LaneInfo(bypass);
            if (run.CurrentNode >= 0) return "Choose the next node. Rivals advance when you travel.";
            const string guide = "Choose an entry point. The rings mark your options.";
            if (!familiarMap || exits.Count < 2) return guide;

            string voice, line;
            switch (run.Faction)
            {
                case ContentLoader.Ascendancy:
                    voice = "LUMEN";
                    line = "Choose an entry point. Account for every Ordinal.";
                    break;
                case ContentLoader.Concord:
                    var officer = run.Officers.Find(o => !o.Wounded && content.Officer(o.Id).Role == "Navigator");
                    if (officer == null) return guide;
                    voice = content.Officer(officer.Id).Name.ToUpperInvariant();
                    line = exits.Count == 3 ? "I've marked three ways in, Captain. Pick a route."
                        : "I've marked the ways in, Captain. Pick a route.";
                    break;
                case ContentLoader.Chorus:
                    voice = "THE CHORUS";
                    line = "We hear the signal along every path. Choose where we enter.";
                    break;
                default: return guide;
            }
            return $"<color=#{ColorUtility.ToHtmlStringRGB(Ui.Tone)}>{voice}</color>   /   {line}";
        }

        string RouteName(MapNode n)
        {
            string kind = n.Kind == NodeKind.Nemesis && !NemesisHere(n) ? "Battle" : KindName(n.Kind);
            string spoil = SpoilOf(n);
            return string.IsNullOrEmpty(spoil) ? kind : $"{kind} / {RunRules.SpoilName(spoil)}";
        }

        string LaneInfo(MapNode n, bool compact = false)
        {
            var (jump, smuggled, hull) = RunRules.LaneCost(run, content, n.Id);
            if (compact)
            {
                if (smuggled) return "<color=#59d0e0>Smuggler's lane / Free jump. No rival advance.</color>   ";
                if (jump) return $"<color=#59d0e0>Jump / {(hull == 0 ? "No hull lost" : $"Up to {hull} hull per ship")}</color>   ";
                if (hull > 0) return $"<color=#ff906e>{content.Faction.RivalName} mines / Up to {hull} hull per ship</color>   ";
            }
            if (smuggled) return "<color=#59d0e0>Smuggler's lane   /   Free jump. Skip a node and the normal rival advance.</color>   ";
            if (jump) return $"<color=#59d0e0>Jump   /   {(hull == 0 ? "No hull lost" : $"Up to {hull} hull per ship")}. Skip one node. Rivals move once.</color>   ";
            if (hull > 0) return $"<color=#ff906e>{content.Faction.RivalName} mines   /   Up to {hull} hull per ship. Ships keep at least 1.</color>   ";
            return "";
        }

        void SetInfo(string text)
        {
            if (infoText == null) return;
            infoText.text = Gloss.Mark(text);
            infoText.fontSize = Skin.Snap(Skin.Body, 32);
            if (infoText.preferredWidth > infoText.rectTransform.rect.width)
                infoText.fontSize = Skin.Snap(Skin.Body, 16);
        }

        void RefreshTop()
        {
            Ui.Clear(topRoot);
            var f = content.Faction;
            Ui.Heading(topRoot, f.SectorInfo(run.Sector).Name, 16, 28, 18, 520, 20);
            float x = 560;
            x = Resource(x, ScrapIcon, Cap(content.Faction.ScrapName), run.Scrap.ToString(), Skin.Brass);
            x = Resource(x, CrewIcon, f.CrewName, $"{run.Ordinals}/{run.MaxOrdinals}", Skin.Cyan);
            x = Resource(x, CraftIcon, Cap(f.CraftName), $"{run.Darts}/{run.MaxDarts}", Skin.Text);
            // junk is not drawn on the field, so a field run has nothing to count
            if (f.HasCouncil) Resource(x, ArtOr("res_approval", "icon_relic"), "Approval", $"{run.Approval}/{f.MaxApproval}", Skin.Brass);
            else Ui.Stamp(topRoot, $"Seed {run.Seed}", 12, 1440, 20, 170, 14, TextAlignmentOptions.Right, Skin.Faint);
            Ui.Btn(topRoot, "Fleet", 1630, 8, 130, 37, ShowDeck, 16);
            Ui.Btn(topRoot, "Menu", 1768, 8, 134, 37, ShowPause, 16);
        }

        float Resource(float x, string icon, string label, string value, Color color)
        {
            var art = Ui.Art(topRoot, icon, x, 2, 1f);
            float w = art.rectTransform.sizeDelta.x;
            // what the run is spent in is read at a glance: the number at heading size, its name small beside it
            var n = Ui.Number(topRoot, value, 32, x + w + 8, 8, 130, 36, TextAlignmentOptions.Left, color);
            n.ForceMeshUpdate();
            Ui.Stamp(topRoot, label, 12, x + w + 16 + Mathf.Ceil(n.preferredWidth), 22, 120, 14);
            return x + 270;
        }

        void RefreshFleet()
        {
            Ui.Clear(fleetRoot);
            ClearHonours();
            float y = 0;
            for (int i = 0; i < run.Ships.Count; i++)
            {
                var ship = run.Ships[i];
                bool flag = i == 0;
                // a field run's flagship is its hull and hardpoints (the fleet screen), not the old modules
                float h = !ship.Alive ? 66 : 70;
                var card = Ui.Panel(fleetRoot, "Ship " + ship.Name, 0, y, FleetW, h);
                var t = card.transform;
                int rank = Veterancy.Rank(content, ship);
                var nameLabel = Ui.Label(t, ship.Name.ToUpperInvariant(), Skin.Stencil, 12, ship.Alive ? Skin.Text : Skin.Dim, 16, 14, 170, 18);
                if (ship.Alive) Tip.On(nameLabel, rank > 1 ? $"{ship.Name} - Veteran {Veterancy.Numeral(rank)}" : ship.Name, () => VeteranText(ship));
                Ui.Stamp(t, flag ? "Flagship" : Silence.Core.Run.Fleet.HullOf(content, ship).Class, 12, 190, 16, 94, 14, TextAlignmentOptions.Right, Skin.BrassDark);
                // the badge is pinned to the edge of the card once the crew has picked its perk
                var badge = ship.Alive && ship.PerkChoices.Count == 0 ? Insignia.Draw(t, run.Faction, rank, FleetW - 8, Mathf.Round(h / 2f) - 12) : null;
                if (badge != null)
                {
                    badges[i] = (badge, fleetRoot.anchoredPosition * new Vector2(1f, -1f) + new Vector2(FleetW + 4, y + Mathf.Round(h / 2f)));
                    badge.enabled = !promoted.Contains(i);
                    Tip.On(badge, $"{ship.Name} - Veteran {Veterancy.Numeral(rank)}", () => VeteranText(ship));
                }
                y += h + 8;
                if (!ship.Alive)
                {
                    Ui.Stamp(t, "Lost - rebuild at a shipyard", 12, 16, 40, 270, 14, TextAlignmentOptions.Left, Skin.Bad);
                    continue;
                }
                float frac = Mathf.Clamp01(ship.Hull / (float)ship.MaxHull);
                Ui.Stamp(t, "Hull", 12, 16, 43, 36, 14, TextAlignmentOptions.Left, Skin.Dim);
                Ui.Bar(t, "Hull", 54, 40, 168, 18, frac, frac > 0.34f ? Skin.Good : Skin.Bad);
                Ui.Number(t, $"{ship.Hull}/{ship.MaxHull}", 12, 224, 43, 62, 14, TextAlignmentOptions.Right);
            }

            if (salvageItem >= 0 && run.Phase == RunPhase.Map && Veterancy.Waiting(run) < 0 &&
                run.EdictChoices.Count == 0 && (run.BriefingSeen || run.CurrentNode >= 0))
                y = ShowReceipt(y);
            y = EdictPanel(y);
            y = OfficerPanel(y);
            y = RelicShelf(y);
            // Fleet is always in the top bar. Surface a second shortcut only for loose equipment.
            int loose = Fleet.Loose(run).Count;
            if (loose > 0) Ui.Btn(fleetRoot, $"Fleet / {loose} in hold", 0, y, FleetW, 40, ShowDeck, 16);

            // the journal is not kept on screen: what happened is in the run-over screen and on hover here
        }

        float ShowReceipt(float y)
        {
            var item = Fleet.Item(run, salvageItem);
            if (item == null) return y;
            var (ship, slot) = Fleet.Where(run, item.Id);
            var card = Ui.Panel(fleetRoot, "Salvage receipt", 0, y, FleetW, 132);
            var a = Fleet.Ability(item);
            string name = a.Name + (item.Upgrades.Count > 0 ? " " + Fleet.Mark(item) : "");
            RewardText(card.transform, name, Skin.BrassLight, 16, 6, FleetW - 80, 42);
            EquipmentMotion.Receipt(card.rectTransform, ship < 0, animateReceipt);
            animateReceipt = false;
            string where = ship < 0 ? "Stored in hold" : $"Fitted to {run.Ships[ship].Name} / slot {slot + 1}";
            Ui.Label(card.transform, where, Skin.Body, 16, Skin.Text, 16, 44, FleetW - 32, 32, TextAlignmentOptions.Left);
            string action = ship < 0 ? "Compare in hangar" : "View in hangar";
            var button = Ui.Btn(card.transform, "", 10, 78, FleetW - 20, 44, ShowDeck, 16);
            button.name = "Button " + action;
            RewardText(button.transform, action, Skin.BrassLight, 10, 0, FleetW - 40, 44, TextAlignmentOptions.Center);
            return y + 140;
        }

        // ---------------------------------------------------------------- race track

        void RefreshTrack()
        {
            Ui.Clear(trackRoot);
            var t = trackRoot;
            float w = Ui.RefW - LeftW - 22;
            Ui.Label(t, "RACE TO THE GATE", Skin.Stencil, 12, Skin.BrassDark, 18, 14, 300, 14, TextAlignmentOptions.Left);
            float x0 = 320, x1 = w - 130, yLine = 46;
            int length = RunRules.TrackLength(run);
            Ui.Fill(t, "Line", x0, yLine - 1, x1 - x0, 3, Skin.Faint);
            var travelled = Ui.Fill(t, "Distance", x0, yLine - 2, 0, 4, Ui.Tone).rectTransform;
            for (int i = 0; i <= run.BossLayer + 1; i++)
            {
                float x = x0 + (x1 - x0) * i / (run.BossLayer + 1);
                Ui.Fill(t, "Tick", x - 1, yLine - 6, 2, 13, Skin.Faint);
            }
            Ui.Art(t, "node_boss", x1 + 14, yLine - 24, 1f);
            Ui.Stamp(t, "Gate", 12, x1 + 66, yLine - 6, 60, 14);

            string rival = content.Faction.RivalName, third = content.Faction.ThirdName;
            DrawRace(t, travelled, x0, x1, length, rival, third);

            var raceTip = Ui.Catcher(t, "RaceTip", 310, 0, x1 - 250, 100);
            Tip.On(raceTip.GetComponent<Image>(), "The race", () => Gloss.Explain(Gloss.Find("race")) +
                $"\n\nNow: {rival} {(run.ConcordProgress - run.PlayerProgress) / 10f:+0.0;-0.0;0.0} node, {third} {(run.ChorusProgress - run.PlayerProgress) / 10f:+0.0;-0.0;0.0} node, relative to you.", Gloss.Race);
            raceTip.transform.SetAsFirstSibling();
            // one line: are you ahead or behind; the numbers are on hover
            int worst = Math.Max(run.ConcordProgress, run.ChorusProgress) - run.PlayerProgress;
            Ui.Label(t, worst > 0 ? "<color=#d9573f>BEHIND</color>" : worst == 0 ? "<color=#f0a040>LEVEL</color>" : "<color=#8cc47a>AHEAD</color>", Skin.Heading, 16, Skin.Text, 18, 36, 140, 20, TextAlignmentOptions.Left);
            if (run.Nemesis.Hunting)
                Ui.Stamp(t, $"Hunted by {content.Nemesis(run.Nemesis.Id).Name.Split(' ').Last()}", 12, 130, 40, 180, 14, TextAlignmentOptions.Left, Skin.Bad);
        }

        string Lead(string name, int progress)
        {
            int d = progress - run.PlayerProgress;
            if (d == 0) return $"<color=#f0a040>{name} level with you</color>";
            string amount = (Math.Abs(d) / 10f).ToString("0.0");
            return d > 0
                ? $"<color=#d9573f>{name} {amount} node{(Math.Abs(d) == 10 ? "" : "s")} ahead</color>"
                : $"<color=#8cc47a>{name} {amount} behind</color>";
        }

        // ---------------------------------------------------------------- map

        Vector2 NodePos(MapNode n)
        {
            float x0 = LeftW + 130, x1 = Ui.RefW - 120;
            float y0 = 270, y1 = Ui.RefH - 170;
            return new Vector2(x0 + (x1 - x0) * n.Layer / run.BossLayer, y0 + (y1 - y0) * n.Lane / 30f);
        }

        /// <summary>The currency's name for this faction: scrap, or biomass for the Chorus.</summary>
        string Scrap => content.Faction.ScrapName;

        string KindName(NodeKind k) => k == NodeKind.Shipyard ? content.Faction.YardName : k == NodeKind.Boss ? "Sector boss" : k.ToString();

        /// <summary>The hunting commander only shows on the map where they actually wait.</summary>
        bool NemesisHere(MapNode n) => n.Kind == NodeKind.Nemesis && run.Nemesis.Hunting && run.Nemesis.Node == n.Id;

        static string KindIcon(NodeKind k)
        {
            switch (k)
            {
                case NodeKind.Battle: return "node_battle";
                case NodeKind.Elite: return "node_elite";
                case NodeKind.Nemesis: return "node_nemesis";
                case NodeKind.Event: return "node_event";
                case NodeKind.Shipyard: return "node_shipyard";
                default: return "node_boss";
            }
        }

        string Describe(MapNode n)
        {
            switch (n.Kind)
            {
                case NodeKind.Event: return "<color=#c9a24a>EVENT</color>  A choice. Some choices start a fight.";
                case NodeKind.Shipyard: return $"<color=#c9a24a>{content.Faction.YardName.ToUpperInvariant()}</color>  Rivals gain {content.Config.ShipyardDelayPerPurchase / 10f:0.0} node per timed purchase. Repair, buy abilities and ships, or refit a module.";
                case NodeKind.Nemesis:
                    return NemesisHere(n) ? "<color=#d9573f>NEMESIS</color>  " + NemesisSummary() : "<color=#8a90a0>The commander who waited here has moved on.</color>";
                default:
                {
                    var enc = content.Encounter(n.Encounter);
                    string tag = n.Kind == NodeKind.Boss ? "SECTOR BOSS" : n.Kind == NodeKind.Elite ? "ELITE" : "BATTLE";
                    string color = n.Kind == NodeKind.Battle ? "c9a24a" : "d9573f";
                    string hazard = string.IsNullOrEmpty(n.Hazard) ? "" : $"   <color=#b48cf0>{Hazards.Name(n.Hazard).ToUpperInvariant()}:</color> {Hazards.Text(n.Hazard)} Salvage x{content.Config.HazardScrapPercent / 100f:0.0}.";
                    string relics = n.Kind == NodeKind.Elite ? "   <color=#ffc46a>Carries a relic.</color>" : "";
                    string spoil = SpoilOf(n);
                    string spoils = spoil == "" ? "" : $"   Spoils: {RunRules.SpoilName(spoil)}, {RunRules.SpoilText(content, spoil)}.";
                    return $"<color=#{color}>{tag}</color>  {enc.Name}: {FieldBattle.Intro(run, content, enc)}{relics}{spoils}{hazard}";
                }
            }
        }

        /// <summary>Everything worth knowing about a node before going there, for its tooltip.</summary>
        string NodeTip(MapNode n, bool can, bool here)
        {
            string text = System.Text.RegularExpressions.Regex.Replace(Describe(n), @"^<color=#\w+>[^<]*</color>\s*", "");
            switch (n.Kind)
            {
                case NodeKind.Battle:
                    text += SpoilOf(n) != ""
                        ? $"\n\nWin for {Scrap} and a pick of what they carried, or field repairs instead, or strip the wrecks for {RunRules.SkipScrap(run, content)} {Scrap}."
                        : $"\n\nWin for {Scrap} and one ability out of three, or field repairs instead.";
                    break;
                case NodeKind.Elite: text += $"\n\nA harder fight: one more ability on offer, and two relics to choose between."; break;
                case NodeKind.Boss: text += "\n\nThe gate out of this sector. If the " + content.Faction.RivalName + " fleet is ahead of you when you arrive, the guard is reinforced. Fail to win before the turn limit and the rivals pass you: the run ends."; break;
                case NodeKind.Event: text += "\n\nEach choice shows what it costs and gives before you take it."; break;
            }
            if (can)
            {
                string toll = LaneInfo(n);
                if (toll != "") text = toll.TrimEnd() + "\n\n" + text;
            }
            text += can ? "\n\nClick to jump here." : here ? "\n\nYou are here." : n.Visited ? "\n\nAlready visited." : "\n\nNot reachable from where you are: the map only goes forward along its lanes.";
            return text;
        }

        // The tooltip keeps the encounter story and full rules. The strip prioritizes
        // travel costs, destination and hazards even when a long introduction is present.
        string RouteSummary(MapNode node, bool can, bool here)
        {
            string text = can ? LaneInfo(node, true) : here ? "You are here.   " : node.Visited ? "Visited.   " : "";
            if (node.Kind == NodeKind.Shipyard)
                return text + $"<color=#ffc46a>{content.Faction.YardName.ToUpperInvariant()}</color>   Rivals gain {content.Config.ShipyardDelayPerPurchase / 10f:0.0} node per timed purchase.";
            if (node.Kind == NodeKind.Event || node.Kind == NodeKind.Nemesis) return text + Describe(node);
            text += $"<color=#ffc46a>{RouteName(node).ToUpperInvariant()}</color>   {content.Encounter(node.Encounter).Name}";
            if (node.Kind == NodeKind.Elite) text += "   /   Carries a relic";
            if (!string.IsNullOrEmpty(node.Hazard))
                text += $"   /   <color=#b48cf0>{Hazards.Name(node.Hazard)}</color>   Salvage x{content.Config.HazardScrapPercent / 100f:0.0}";
            return text;
        }

        void RouteLabel(Vector2 p, float offset, string text, Color ink)
        {
            // Fit the backing to the words. Both children pass clicks through to the map.
            float width = Mathf.Max(72, text.Length * 8 + 16);
            var plate = Ui.Fill(mapRoot, "Route", Mathf.Round(p.x - width / 2), Mathf.Round(p.y + offset), width, 22,
                new Color(0.025f, 0.04f, 0.075f, 0.96f));
            Ui.Label(plate.transform, text.ToUpperInvariant(), Skin.Stencil, 12, ink, 0, 1, width, 20,
                TextAlignmentOptions.Center).textWrappingMode = TextWrappingModes.NoWrap;
        }

        void RefreshMap()
        {
            Ui.Clear(mapRoot);
            pulsing.Clear();
            var choices = exits = RunRules.Choices(run);
            bool mined = RunRules.LanesMined(run, content);
            var visited = new HashSet<int>(run.Nodes.Where(n => n.Visited).Select(n => n.Id));

            foreach (var n in run.Nodes)
            {
                foreach (int id in n.Next)
                {
                    var m = run.Node(id);
                    bool walked = visited.Contains(n.Id) && visited.Contains(m.Id);
                    bool open = n.Id == run.CurrentNode && choices.Contains(m);
                    Line(mapRoot, NodePos(n), NodePos(m), walked ? Skin.Brass : open ? Skin.Alpha(mined ? Skin.Bad : Skin.Brass, 0.65f) : new Color(0.55f, 0.6f, 0.75f, 0.28f), walked || open ? 4f : 2f);
                }
            }

            // Jump lanes: a long dotted arc over the layer they skip.
            foreach (var n in run.Nodes)
            {
                foreach (int id in n.Jumps)
                {
                    var m = run.Node(id);
                    bool open = n.Id == run.CurrentNode && choices.Contains(m);
                    bool walked = visited.Contains(n.Id) && visited.Contains(m.Id) && !n.Next.Contains(id);
                    Dotted(mapRoot, NodePos(n), NodePos(m), open ? Skin.Cyan : walked ? Skin.Alpha(Skin.Cyan, 0.7f) : Skin.Alpha(Skin.Cyan, 0.35f), open ? 6f : 4f);
                }
            }

            PrepareChart();
            foreach (var n in run.Nodes)
            {
                var p = NodePos(n);
                if (n.Kind == NodeKind.Boss) DrawGate(p, n.Layer);
                bool can = choices.Contains(n);
                bool here = n.Id == run.CurrentNode;
                bool jumpTo = can && RunRules.IsJump(run, n.Id);
                float size = n.Kind == NodeKind.Boss ? 144f : 96f;
                if (can || here)
                {
                    // A pixel hexagon around the hexagonal node icon, drawn 1:1.
                    var hex = Skin.HexOutline(Mathf.RoundToInt(size * 0.62f), 4);
                    var ring = Ui.Img(mapRoot, "Ring", hex, 0, 0, hex.rect.width, hex.rect.height, here ? Color.white : jumpTo ? Skin.Cyan : Skin.BrassLight);
                    ring.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    ring.rectTransform.anchoredPosition = new Vector2(Mathf.Round(p.x), -Mathf.Round(p.y));
                    if (can) pulsing.Add(ring);
                }
                var sprite = ArtLibrary.Instance.Sprite(KindIcon(n.Kind == NodeKind.Nemesis && !NemesisHere(n) ? NodeKind.Battle : n.Kind)) ?? ArtLibrary.Instance.Sprite("node_elite");
                var tint = here ? Color.white : n.Visited ? new Color(0.4f, 0.4f, 0.45f) : can ? Color.white : new Color(0.72f, 0.72f, 0.78f);
                var img = Ui.Img(mapRoot, $"Node {n.Id}", sprite ?? Skin.Pip, p.x - size / 2f, p.y - size / 2f, size, size, tint);
                img.raycastTarget = true;
                var relay = img.gameObject.AddComponent<PointerRelay>();
                var node = n;
                relay.Enter = () =>
                {
                    SetInfo(RouteSummary(node, can, here));
                    if (can) PreviewLane(node, jumpTo, mined);
                };
                relay.Exit = () => { ClearLane(node); SetInfo(DefaultInfo()); };
                relay.Click = _ => ClickNode(node.Id);
                string label = can ? RouteName(n) : n.Kind == NodeKind.Nemesis && !NemesisHere(n) ? "Battle" : KindName(n.Kind);
                Tip.On(img, label, () => NodeTip(node, can, here), node.Kind == NodeKind.Battle || node.Kind == NodeKind.Event || node.Kind == NodeKind.Shipyard ? Gloss.Command : Gloss.Danger);
                bool hazardous = !string.IsNullOrEmpty(n.Hazard) && !NemesisHere(n) && (n.Kind == NodeKind.Battle || n.Kind == NodeKind.Elite || n.Kind == NodeKind.Nemesis);
                // only the nodes you can go to, and the ones that stand out, are labelled; the icon says the rest
                bool special = n.Kind == NodeKind.Boss || NemesisHere(n) || n.Kind == NodeKind.Elite;
                bool sole = can && choices.Count == 1;
                if (can)
                {
                    var cost = RunRules.LaneCost(run, content, n.Id);
                    bool capped = cost.hull > 0 && run.Ships.Any(s => s.Alive && s.Hull <= cost.hull);
                    string loss = capped ? $"up to {cost.hull} hull" : $"-{cost.hull} hull";
                    string tag = jumpTo ? (cost.hull == 0 ? "Free jump" : $"Jump / {loss}") :
                        cost.hull > 0 ? $"Mines / {loss}" : "";
                    if (sole) tag = tag == "" ? "Only route" : "Only route / " + (jumpTo ? "Jump" : "Mines");
                    if (tag != "") RouteLabel(p, -size / 2f - 34, tag,
                        jumpTo ? Skin.Cyan : cost.hull > 0 ? Skin.Warn : Skin.BrassLight);
                }
                if (!n.Visited && SpoilOf(n) != "") SpoilGlyph(n, p, size, relay);
                if (hazardous && !n.Visited && (can || special)) Ui.Stamp(mapRoot, Hazards.Name(n.Hazard), 12, p.x - 80, p.y + size / 2f + 36, 160, 16, TextAlignmentOptions.Center, Skin.Hex("b48cf0"));
                if (can) RouteLabel(p, size / 2f + 12, label, jumpTo ? Skin.Cyan : NemesisHere(n) ? Skin.Bad : Skin.BrassLight);
                else if (special)
                    Ui.Label(mapRoot, label.ToUpperInvariant(), Skin.Stencil, 12,
                        NemesisHere(n) ? Skin.Bad : Skin.Dim,
                        p.x - 84, p.y + size / 2f + 12, 168, 18, TextAlignmentOptions.Center);
            }
            PlaceFlagship();
        }

        /// <summary>A battle node's spoil (empty where the commander waits).</summary>
        string SpoilOf(MapNode n) => RunRules.SpoilAt(n);

        /// <summary>
        /// The spoil as a small glyph at the node's lower right: a pair of guns for Arms, a double chevron for Upgrade,
        /// a heap of scrap for Salvage. Its tip says what the fight pays.
        /// </summary>
        void SpoilGlyph(MapNode n, Vector2 p, float size, PointerRelay node)
        {
            string spoil = SpoilOf(n);
            // a dark chip at the corner, so the glyph reads against the node's own art
            const float chip = 34;
            float cx = Mathf.Round(p.x + size / 2f - chip + 4), cy = Mathf.Round(p.y + size / 2f - chip);
            var hit = Ui.Fill(mapRoot, "Spoil", cx, cy, chip, chip, new Color(0.03f, 0.035f, 0.06f, 0.9f));
            float gx = cx + (chip - 24) / 2f, gy = cy + (chip - 24) / 2f;
            switch (spoil)
            {
                case "arms":
                    // a gun card's picture at half size (the red gunsight is the commander's mark)
                    Ui.Art(mapRoot, "card_escort_guns", cx + 1, cy + 1, 0.5f).raycastTarget = false;
                    break;
                case "salvage":
                    Ui.Art(mapRoot, ScrapIcon, gx, gy, 0.5f).raycastTarget = false;
                    break;
                default:
                    // two stacked chevrons, 3 px cells, in the upgrade green
                    for (int k = 0; k < 2; k++)
                        for (int i = 0; i < 4; i++)
                        {
                            float y = gy + 3 + k * 9 + i * 3;
                            Ui.Fill(mapRoot, "Chevron", gx + 9 - i * 3, y, 6, 3, Skin.Good).raycastTarget = false;
                            Ui.Fill(mapRoot, "Chevron", gx + 9 + i * 3, y, 6, 3, Skin.Good).raycastTarget = false;
                        }
                    break;
            }
            hit.raycastTarget = true;
            // The badge covers part of the node. It shares the same travel click and cost preview.
            var relay = hit.gameObject.AddComponent<PointerRelay>();
            relay.Click = node.Click;
            relay.Enter = node.Enter;
            relay.Exit = node.Exit;
            Tip.On(hit, $"Spoils: {RunRules.SpoilName(spoil)}",
                () => $"Win here and the pick is {RunRules.SpoilText(content, spoil)}. Or turn it down and strip the wrecks for {RunRules.SkipScrap(run, content)} {Scrap}.", Gloss.Scrap);
        }

        static void Dotted(Transform parent, Vector2 a, Vector2 b, Color color, float size)
        {
            // Bowed upward so the lane reads as leaving the map plane, and never hides an ordinary lane.
            const int dots = 26;
            for (int i = 1; i < dots; i++)
            {
                float t = i / (float)dots;
                var p = LanePoint(a, b, t, true);
                Ui.Fill(parent, "Jump", Mathf.Round(p.x - size / 2f), Mathf.Round(p.y - size / 2f), size, size, color);
            }
        }

        static void Line(Transform parent, Vector2 a, Vector2 b, Color color, float thickness)
        {
            var d = b - a;
            var img = Ui.Fill(parent, "Lane", a.x, a.y, d.magnitude, thickness, color);
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(a.x, -a.y);
            rt.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        // ---------------------------------------------------------------- actions (also used by play-test scripts)

        public void ClickNode(int id)
        {
            if (run.Phase != RunPhase.Map) return;
            var node = run.Node(id);
            if (node == null) return;
            if (!exits.Contains(node))
            {
                if (!node.Visited && node.Id != run.CurrentNode) { notice = "That node is not connected to where you are."; SetInfo(DefaultInfo()); }
                return;
            }
            Vector2 from = FlagshipPosition();
            bool jump = RunRules.IsJump(run, id);
            string error = RunRules.Travel(run, content, id);
            if (error == null)
            {
                Sfx.Play("sfx_jump");
                salvageItem = -1;
                animateReceipt = false;
                if (!SettingsPanel.ReduceMotion) flight = new Flight(from, NodePos(node), jump);
            }
            Commit(error);
            if (flight != null) flight.Launched = true;
            if (error == null && !string.IsNullOrEmpty(run.TravelNote))
            {
                notice = run.TravelNote + ".";
                SetInfo(DefaultInfo());
            }
        }

        public void Engage() => Game.StartBattle();

        /// <summary>A test aid, in the editor and development builds only: Simulate on the battle prompt.</summary>
        static bool CanSimulate => Debug.isDebugBuild;
        /// <summary>What the last simulated fight came to, shown on the salvage screen after it.</summary>
        string simReport = "";

        /// <summary>Let the bot fight the pending field battle with no screen, and take its outcome as if it had been played.</summary>
        public void Simulate()
        {
            if (run.Phase != RunPhase.Battle) return;
            Sfx.Play("sfx_click");
            var before = run.Ships.Select(s => (s.Alive, s.Hull)).ToList();
            var b = FieldBattle.Simulate(run, content);
            if (FleetLog.Finish(Game.Profile, b)) Game.SaveProfile(); // as a played fight does
            RunRules.FinishBattle(run, content, FieldBattle.Result(b, run));
            var hurt = new List<string>();
            for (int i = 0; i < before.Count && i < run.Ships.Count; i++)
            {
                var s = run.Ships[i];
                if (!before[i].Alive) continue;
                if (!s.Alive) hurt.Add($"{s.Name} lost");
                else if (s.Hull < before[i].Hull) hurt.Add($"{s.Name} -{before[i].Hull - s.Hull} hull");
            }
            string how = b.Outcome == Silence.Core.Open.OpenOutcome.Victory ? "won" : b.Outcome == Silence.Core.Open.OpenOutcome.Defeat ? "lost"
                : b.Outcome == Silence.Core.Open.OpenOutcome.Withdrawal ? "ended in a withdrawal" : "was called off";
            simReport = $"Simulated: {how} in {b.Turn} turns. {(hurt.Count == 0 ? "No damage." : string.Join(", ", hurt) + ".")}";
            Commit(null);
            notice = simReport;
            SetInfo(DefaultInfo());
        }

        public void PickReward(int index)
        {
            string error = RunRules.TakeFieldReward(run, content, index, out var receipt);
            if (error == null)
            {
                salvageItem = receipt.item;
                animateReceipt = salvageItem >= 0;
                // The receipt is authoritative, including upgrades to an item already in the hold.
                if (receipt.item >= 0) Sfx.Play(receipt.ship >= 0 ? "sfx_ui_fit" : "sfx_ui_stow");
                else if (index < 0) Sfx.Play("sfx_coin", 0.5f);
                else Sfx.Play("sfx_card");
            }
            Commit(error);
        }

        public void FieldRepair()
        {
            string error = RunRules.TakeFieldRepair(run, content);
            if (error == null) Sfx.Play("sfx_click");
            Commit(error);
        }

        public void Choose(int index)
        {
            if (run.Phase != RunPhase.Event) return;
            var before = new EventBefore(run);
            string error = RunRules.ChooseEvent(run, content, index);
            if (error == null)
            {
                eventBefore = run.Phase == RunPhase.EventResult ? before : null;
                eventPick = index;
                animateEvent = true;
                Sfx.Play("sfx_click");
            }
            Commit(error);
        }

        public void CloseEvent()
        {
            if (run.Phase != RunPhase.EventResult) return;
            eventBefore = null;
            Commit(RunRules.CloseEvent(run));
        }

        public void LeaveShipyard() => Commit(RunRules.LeaveShipyard(run, content));

        /// <summary>The map's menu: settings, or save and leave. It sits over whatever dialog is open and leaves it as it was.</summary>
        void ShowPause()
        {
            var shade = Ui.Fill(root, "PauseShade", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.8f));
            shade.raycastTarget = true;
            const float w = 520;
            var d = Ui.Plate(shade.transform, "Pause", (Ui.RefW - w) / 2f, 380, w, 320).rectTransform;
            Ui.PopHeader(d, "", "Menu", closable: true);
            Ui.PopClose(d, "Back", () => Destroy(shade.gameObject));
            Ui.Btn(d, "Settings", 40, 116, w - 80, 56, () => SettingsPanel.Show(root), 16);
            FleetLogScreen.Watch(Ui.Btn(d, "Fleet log", 40, 184, w - 80, 56, () => FleetLogScreen.Show(root), 16), w - 80);
            Ui.Btn(d, "Save and quit to title", 40, 252, w - 80, 56, () => { Game.Save(); Game.ToMenu(); }, 16);
            Ui.PopFooter(d, 308);
        }

        // ---------------------------------------------------------------- shared dialog helpers

        /// <summary>
        /// Clear the overlay and open a dialog on it. The map behind is dimmed until it is out of the way: a dialog is the
        /// only thing to read while it is up. <paramref name="doc"/>: words from someone (see <see cref="Ui.Document"/>).
        /// </summary>
        /// <param name="plain">The plain kit with no faction dressing: the reward menus, which keep the look they were made with.</param>
        RectTransform OpenDialog(float w, float h, float dim = 0.74f, string backdrop = null, bool doc = false, bool plain = false)
        {
            Ui.SetLook(plain ? "" : run.Faction);
            // the same dialog drawn again after a purchase or a vote is not opened a second time
            bool opening = Time.frameCount - dialogFrame > 2;
            dialogFrame = Time.frameCount;
            Ui.Clear(overlay);
            overlay.gameObject.SetActive(true);
            var shade = Ui.Fill(overlay, "Dim", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, Mathf.Max(dim, 0.9f)));
            shade.raycastTarget = true;
            if (backdrop != null && ArtLibrary.Instance.Sprite(backdrop) != null)
            {
                Ui.Backdrop(overlay, backdrop, new Color(0.55f, 0.55f, 0.6f));
                Ui.Fill(overlay, "Dim2", 0, 0, Ui.RefW, Ui.RefH, new Color(0f, 0f, 0f, 0.35f));
            }
            var plate = Ui.Plate(overlay, "Dialog", (Ui.RefW - w) / 2f, (Ui.RefH - h) / 2f, w, h);
            if (doc) Ui.Document(plate);
            WindowDress.On(plate, opening);
            if (flight != null && !flight.Launched && run.Phase != RunPhase.Hail)
                flight.FadeIn(plate, shade);
            return plate.rectTransform;
        }

        /// <summary>The whole deck at full size (cards are never scaled). Rows close up when the deck outgrows three of them.</summary>
        /// <summary>
        /// A field run's deck as it plays: each ship's abilities and the fleet's orders, a card once however many copies,
        /// without junk (not drawn on the field) or cards that have no field version.
        /// </summary>
        /// <summary>Where an item is, with its mark first once it has one (the footer is short).</summary>
        static string Marked(Silence.Core.Run.ItemState item, string where) => item.Upgrades.Count > 0 ? $"{Silence.Core.Run.Fleet.Mark(item)} {where}" : where;

        void ShowDeck()
        {
            var item = salvageItem >= 0 ? Fleet.Item(run, salvageItem) : null;
            salvageItem = -1;
            animateReceipt = false;
            if (item != null)
            {
                var (ship, socket) = Fleet.Where(run, item.Id);
                if (ship < 0)
                {
                    var places = Fleet.Places(run, content, item.Card);
                    fleetShip = places.Count > 0 ? places[0].ship : run.Ships.FindIndex(s => s.Alive);
                    fleetPick = item.Id;
                    holdPage = Fleet.Loose(run).FindIndex(i => i.Id == item.Id) / HoldPageSize;
                }
                else
                {
                    fleetPick = -1;
                    fleetShip = fittedShip = ship;
                    fittedSocket = socket;
                }
            }
            ShowFleet();
        }
    }
}
