using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Silence.Core.Open;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.View
{
    /// <summary>
    /// What the relics and the veterans' perks do, shown where they do it. When one acts, its icon comes up beside the
    /// ship for a moment with what it gave (gold) or what it kept off (cyan, with a slow pulse). It never holds the
    /// fight up and never takes the pointer. Point at a number on the ship card and the relics and perks behind it light.
    /// </summary>
    public sealed partial class OpenScreen
    {
        const float ActLife = 1.35f, ActH = 52f;
        const int MaxActs = 3; // beside one ship at a time

        /// <summary>One relic's or perk's icon beside a ship.</summary>
        sealed class RelicCue
        {
            public string Key;
            public int Ship, Total;
            public bool Prevented, Left;
            public float Born, Width;
            public Image Plate;
            public TextMeshProUGUI Label;
            public CanvasGroup Group;
            public ShapeGraphic Pulse;
        }

        readonly List<RelicCue> acts = new List<RelicCue>();
        int actCursor;

        static Color RelicTone => Skin.Hex(Gloss.Relic);

        void OpeningNotes()
        {
            ShowActs(logCursor - 1);
            if (coach == null) ContactNotice.Show(overlayRoot, BattleLauncher.NewContacts, Ui.RefW + exX - 20f, 200f - exY);
            BattleLauncher.NewContacts = null;
        }

        /// <summary>Show everything the relics did up to this event of the log.</summary>
        void ShowActs(int upTo)
        {
            while (actCursor < battle.Activations.Count && battle.Activations[actCursor].At <= upTo) ShowAct(battle.Activations[actCursor++]);
        }

        void ShowAct(OpenActivation a)
        {
            if (a.ShipId < 0 || a.ShipId >= shown.Count) return;
            var same = acts.Find(x => x.Ship == a.ShipId && x.Key == a.Key);
            if (same != null)
            {
                // again before it has gone: what is kept off adds up, a bonus is said as it was for this hit
                same.Total = a.Prevented ? same.Total + a.Amount : a.Amount;
                if (Time.unscaledTime - same.Born > 0.2f) same.Born = Time.unscaledTime - 0.12f;
                same.Label.text = ActWords(a.Key, same.Total, a.Prevented);
                FitAct(same);
                return;
            }
            var icons = ActIcons(a.Key);
            if (icons.Count == 0) return;
            var here = acts.Where(x => x.Ship == a.ShipId).ToList();
            if (here.Count >= MaxActs) DropAct(here[0]);
            var tone = a.Prevented ? Skin.Cyan : RelicTone;
            var plate = Ui.Fill(overlayRoot, "Relic " + a.Key, 0, 0, ActH, ActH, new Color(0.012f, 0.026f, 0.06f, 0.94f));
            plate.raycastTarget = false;
            var act = new RelicCue { Key = a.Key, Ship = a.ShipId, Total = a.Amount, Prevented = a.Prevented, Born = Time.unscaledTime, Plate = plate };
            act.Group = plate.gameObject.AddComponent<CanvasGroup>();
            act.Group.blocksRaycasts = false;
            for (int i = 0; i < icons.Count; i++)
                Ui.Img(plate.transform, "Icon", ArtLibrary.Instance.Sprite(icons[i]), 4 + i * 50, 2, 48, 48).raycastTarget = false;
            Ui.Fill(plate.transform, "Edge", 0, 0, 3, ActH, tone).raycastTarget = false;
            act.Label = Ui.Label(plate.transform, ActWords(a.Key, a.Amount, a.Prevented), Skin.Stencil, 12, tone, 10 + icons.Count * 50, 0, 200, ActH, TextAlignmentOptions.Left);
            act.Label.textWrappingMode = TextWrappingModes.NoWrap;
            act.Label.raycastTarget = false;
            if (a.Prevented && !SettingsPanel.ReduceMotion) act.Pulse = ShapeGraphic.Create(plate.transform, "Pulse");
            FitAct(act);
            act.Left = here.Count > 0 ? here[0].Left : ActSide(act);
            acts.Add(act);
            PlaceActs();
        }

        /// <summary>The plate is as wide as its icons and what it says.</summary>
        static void FitAct(RelicCue a)
        {
            float text = a.Label.text == "" ? 0f : Mathf.Ceil(a.Label.preferredWidth) + 10f;
            a.Width = a.Label.rectTransform.anchoredPosition.x - 4f + text;
            a.Plate.rectTransform.sizeDelta = new Vector2(a.Width, ActH);
        }

        void DropAct(RelicCue a)
        {
            acts.Remove(a);
            if (a.Plate != null) Destroy(a.Plate.gameObject);
        }

        /// <summary>How far from the middle of a ship its icons begin.</summary>
        float ActReach(int ship) => Mathf.Max(56f, shown[ship].Img != null ? shown[ship].Img.rectTransform.rect.width * 0.42f : 0f);

        /// <summary>Whether it goes on the left of its ship: the right, unless a ship, a damage number or the edge of the screen is there and not on the left.</summary>
        bool ActSide(RelicCue a)
        {
            var at = Model(shown[a.Ship].Pos);
            int InTheWay(bool left)
            {
                var box = ActBox(a, at, left, 0f);
                int n = box.x < 8 - exX || box.xMax > Ui.RefW + exX - 8 ? 4 : 0;
                foreach (var s in battle.Ships)
                {
                    if (s.Id == a.Ship || s.Id >= shown.Count || !shown[s.Id].Alive) continue;
                    var p = Model(shown[s.Id].Pos);
                    if (box.Overlaps(new Rect(p.x - 54, p.y - 38, 108, 84))) n++;
                }
                foreach (var c in contacts.Values)
                    if (c.Plate != null && c.Plate.gameObject.activeSelf)
                    {
                        var r = c.Plate.rectTransform;
                        if (box.Overlaps(new Rect(r.anchoredPosition.x, -r.anchoredPosition.y, r.rect.width, r.rect.height))) n += 2;
                    }
                foreach (var o in acts)
                    if (o.Ship != a.Ship && box.Overlaps(new Rect(o.Plate.rectTransform.anchoredPosition.x, -o.Plate.rectTransform.anchoredPosition.y, o.Width, ActH))) n += 2;
                return n;
            }
            return InTheWay(true) < InTheWay(false);
        }

        Rect ActBox(RelicCue a, Vector2 at, bool left, float dy)
        {
            float reach = ActReach(a.Ship);
            return new Rect(left ? at.x - reach - a.Width : at.x + reach, Mathf.Clamp(at.y - ActH / 2f + dy, 58f - exY, ConsoleY + exY - ActH - 8f), a.Width, ActH);
        }

        /// <summary>Keep each beside its ship as it moves, one under another.</summary>
        void PlaceActs()
        {
            foreach (var group in acts.GroupBy(a => a.Ship))
            {
                var at = Model(shown[group.Key].Pos);
                int n = group.Count(), i = 0;
                foreach (var a in group)
                {
                    float age = Time.unscaledTime - a.Born;
                    float rise = SettingsPanel.ReduceMotion ? 0f : 10f * (1f - Mathf.Clamp01(age / 0.14f));
                    var box = ActBox(a, at, a.Left, (i++ - (n - 1) / 2f) * (ActH + 4f) + rise);
                    a.Plate.rectTransform.anchoredPosition = new Vector2(Mathf.Round(box.x), -Mathf.Round(box.y));
                }
            }
        }

        void TickActs()
        {
            if (acts.Count == 0) return;
            for (int i = acts.Count - 1; i >= 0; i--)
            {
                var a = acts[i];
                float age = Time.unscaledTime - a.Born;
                if (a.Plate == null || age >= ActLife) { DropAct(a); continue; }
                a.Group.alpha = Mathf.Min(Mathf.Clamp01(age / 0.1f + 0.2f), Mathf.Clamp01((ActLife - age) / 0.25f));
                if (a.Pulse == null) continue;
                // two slow pulses outward from what held
                a.Pulse.Clear();
                float beat = age / 0.45f;
                if (beat >= 2f) continue;
                float k = beat % 1f, d = Mathf.Round(2f + 10f * k), w = a.Width + d * 2f, h = ActH + d * 2f;
                var c = Skin.Alpha(Skin.Cyan, 0.8f * (1f - k));
                a.Pulse.Rect(-d, -d, w, 2, c);
                a.Pulse.Rect(-d, -d + h - 2, w, 2, c);
                a.Pulse.Rect(-d, -d + 2, 2, h - 4, c);
                a.Pulse.Rect(-d + w - 2, -d + 2, 2, h - 4, c);
            }
            PlaceActs();
        }

        /// <summary>The icons of what acted: every relic aboard that does this, or the perk.</summary>
        List<string> ActIcons(string key)
        {
            var list = battle.Keepsakes.Where(k => k.Keys.Contains(key)).Select(k => k.Icon).Where(i => ArtLibrary.Instance.Sprite(i) != null).Take(3).ToList();
            if (list.Count == 0 && ArtLibrary.Instance.Sprite("perk_" + key) != null) list.Add("perk_" + key);
            return list;
        }

        /// <summary>What it gave or kept off, in as few letters as will say it.</summary>
        static string ActWords(string key, int n, bool prevented)
        {
            if (prevented)
                switch (key)
                {
                    case "speakers_gavel": return "STRUCK OUT";
                    case "last_light": case "anchor_stone": case ActKey.HeatCap: return "HOLDS";
                    default: return n > 0 ? $"STOPS {n}" : "HOLDS";
                }
            switch (key)
            {
                case ActKey.FirstCommand: case "quorum_bell": case "paper_trail": case "unwritten_order": return $"+{n} COMMAND";
                case ActKey.ReadyCrew: case "lone_star": return $"+{n} ACTION{(n == 1 ? "" : "S")}";
                case ActKey.Mend: return $"+{n} HULL";
                case "patient_hull": return $"+{n} SHIELDS";
                case ActKey.PlasmaStacks: case ActKey.BurnSpread: case "kindling_doctrine": return $"+{n} BURNING";
                case ActKey.IonStacks: return $"+{n} IONISED";
                case ActKey.IonMarks: case "ninth_seal": return $"MARKED {n}";
                case "feverglass": return $"+{n} HEAT";
                case "wide_racks": return $"+{n} ROCKETS";
                case "lodestone": case "tow_charts": return $"+{n} SPANS";
                case "copper_halo": return "+1 JUMP";
                case "cranes_tally": return "GUN TAKEN";
                case "bleed_valves": return $"{n} TO EACH NEAR";
                case "contagion_logic": return "PASSED ON";
                case ActKey.SteadyReach: return "+REACH";
                default: return n > 0 ? $"+{n}" : "";
            }
        }

        // ---------------------------------------------------------------- what is behind a number on the ship card

        /// <summary>A relic or perk behind a number: what it gives, and whether it is giving it now.</summary>
        struct Source
        {
            public string Icon, Name, Gives;
            public bool On;
        }

        /// <summary>The relics and perks that have a part in a ship's "heat", "shields", "armor", "move" or "actions".</summary>
        List<Source> SourcesOf(OpenShip s, string what)
        {
            var list = new List<Source>();
            void Relic(string key, System.Func<OpenKeepsake, string> gives, bool on = true)
            {
                foreach (var k in battle.Keepsakes.Where(k => k.Keys.Contains(key)))
                    list.Add(new Source { Icon = k.Icon, Name = k.Name, Gives = gives(k), On = on });
            }
            void Perk(string id, string gives, bool on = true)
            {
                if (s.PerkIds.Contains(id)) list.Add(new Source { Icon = "perk_" + id, Name = Veterancy.Perk(id).Name, Gives = gives, On = on });
            }
            switch (what)
            {
                case "heat":
                    if (s.HeatCapFromRelics > 0) Relic(ActKey.HeatCap, k => $"+{k.HeatCap} heat cap");
                    Relic("quiet_engine", _ => "No heat from abilities");
                    break;
                case "shields":
                    if (s.ShieldsFromRelics > 0) Relic(ActKey.Shields, k => $"+{k.Shields} on every side");
                    Perk(ActKey.HardenedShields, "+1 on every side");
                    Relic("patient_hull", _ => "+2 if it fires nothing");
                    break;
                case "armor":
                    Relic(ActKey.LowHullArmor, _ => s.LastDitch > 0 ? $"+{s.LastDitch} now" : $"+{s.LowHullArmor} below half hull", s.LastDitch > 0);
                    int teeth = battle.TeethOf(s);
                    Relic("grapnel_teeth", _ => teeth > 0 ? $"+{teeth} now" : "+1 with an enemy near", teeth > 0);
                    Relic(ActKey.Evading, _ => s.Evading > 0 ? $"+{Mathf.Min(s.Evading, battle.Perks.Evading)} now" : $"+{battle.Perks.Evading} while evading", s.Evading > 0);
                    break;
                case "move":
                    Perk("fleet_footed", $"+{Veterancy.FleetFooted} move");
                    break;
                case "actions":
                    if (s.Flagship) Relic("hollow_crown", _ => "+1 each turn");
                    bool alone = s.Flagship && battle.Ships.Count(x => x.Alive && x.Side == OpenSide.Player && !x.IsCraft) == 1;
                    if (s.Flagship) Relic("lone_star", _ => alone ? "+2 now" : "+2 when alone", alone);
                    Perk(ActKey.ReadyCrew, battle.Turn == 1 ? "+1 this turn" : "+1 on the first turn", battle.Turn == 1);
                    break;
            }
            return list;
        }

        /// <summary>Make a row of the ship card answer the pointer: its explanation, and above the console what is behind the number.</summary>
        void Inspect(Transform card, OpenShip s, string what, string title, string text, string colour, float x, float y, float w, float h)
        {
            var row = Ui.Fill(card, "Inspect " + what, x, y, w, h, Color.clear);
            Tip.On(row, title, text, colour);
            if (SourcesOf(s, what).Count == 0) return;
            RectTransform lit = null;
            var relay = row.gameObject.AddComponent<PointerRelay>();
            relay.Enter = () =>
            {
                if (lit != null) Destroy(lit.gameObject);
                lit = DrawSources(card, SourcesOf(s, what), 20f, -8f);
            };
            relay.Exit = () => { if (lit != null) Destroy(lit.gameObject); };
        }

        /// <summary>The lit icons, one above another, each with its name and what it gives. One that is not giving it now is dim.</summary>
        static RectTransform DrawSources(Transform parent, List<Source> list, float x, float bottom)
        {
            const float RowH = 56f;
            var holder = Ui.Box(parent, "Sources", x, bottom - list.Count * RowH, 360, list.Count * RowH);
            for (int i = 0; i < list.Count; i++)
            {
                var src = list[i];
                var plate = Ui.Fill(holder, src.Name, 0, i * RowH, 200, RowH - 4, new Color(0.012f, 0.026f, 0.06f, 0.96f));
                plate.raycastTarget = false;
                var icon = Ui.Img(plate.transform, "Icon", ArtLibrary.Instance.Sprite(src.Icon), 2, 2, 48, 48, src.On ? Color.white : new Color(0.45f, 0.47f, 0.52f));
                icon.raycastTarget = false;
                if (src.On) Ui.Img(plate.transform, "Lit", Skin.Select, 0, 0, 52, 52, RelicTone, true).raycastTarget = false;
                var name = Ui.Label(plate.transform, src.Name.ToUpperInvariant(), Skin.Stencil, 12, src.On ? RelicTone : Skin.Dim, 60, 7, 290, 18);
                var gives = Ui.Label(plate.transform, src.Gives.ToUpperInvariant(), Skin.Stencil, 12, src.On ? Skin.Text : Skin.Dim, 60, 27, 290, 18);
                name.textWrappingMode = gives.textWrappingMode = TextWrappingModes.NoWrap;
                name.raycastTarget = gives.raycastTarget = false;
                plate.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(Mathf.Max(name.preferredWidth, gives.preferredWidth)) + 72f, RowH - 4);
            }
            return holder;
        }

        // ---------------------------------------------------------------- the veterans

        /// <summary>The fleet whose insignia your ships wear: the flagship's own, on a captured hull too.</summary>
        string FleetPrefix()
        {
            var flag = battle.Ships.Find(s => s.Side == OpenSide.Player && !s.IsCraft);
            return flag == null || flag.Art == null || flag.Art.Length < 3 ? "" : flag.Art.Substring(0, 3);
        }

        /// <summary>A veteran's badge with its perks on hover; null for a ship that has not earned one.</summary>
        Image VeteranBadge(Transform parent, OpenShip s, float x, float y)
        {
            var badge = Insignia.Draw(parent, FleetPrefix(), s.Rank, x, y);
            if (badge == null) return null;
            string perks = Insignia.Perks(s.PerkIds);
            Tip.On(badge, $"{s.Name} - Veteran {Veterancy.Numeral(s.Rank)}", (perks == "" ? "" : perks + "\n\n") + "Its rank's extra hull and damage are in its numbers already.");
            return badge;
        }
    }
}
