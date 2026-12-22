using System.Runtime.CompilerServices;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    public sealed partial class MapScreen
    {
        // A course and its wake use the same coordinates as the lane, including the
        // bowed line that skips a layer. All decoration lets node and spoil clicks through.
        static Vector2 LanePoint(Vector2 a, Vector2 b, float t, bool jump)
        {
            var p = Vector2.Lerp(a, b, t);
            if (jump) p.y -= 140f * t * (1f - t);
            return p;
        }

        Vector2 FlagshipPosition() => run.Current == null ? new Vector2(358, 590) : NodePos(run.Current);

        ShapeGraphic course, beacon, wake;
        MapNode preview;
        Image miniature;
        Sprite moored;
        Flight flight;
        float nextSweep;
        Vector2 courseFrom, courseTo;
        bool bypass;
        Color routeInk;

        void PrepareChart()
        {
            preview = null;
            miniature = null;
            beacon = wake = null;
            nextSweep = 0;
            course = ShapeGraphic.Create(mapRoot, "Course");
        }

        void DrawGate(Vector2 p, int layer)
        {
            // The signal builds from broken red marks into a complete set of bearings.
            float near = Mathf.Clamp01(((run.Current?.Layer ?? -1) + 1f) / Mathf.Max(1, layer));
            beacon = ShapeGraphic.Create(mapRoot, "Gate signal");
            Color ember = Skin.Hex("ff533a");
            for (int i = 0; i < 60; i++)
            {
                float a = i * Mathf.PI / 30;
                Vector2 v = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 u = new Vector2(-v.y, v.x);
                Vector2 at = p + v * 76;
                if (i % 10 <= 6)
                {
                    beacon.Line(at - u * 4, at + u * 4, 3f, Skin.Alpha(ember, .23f + .62f * near));
                    beacon.Line(at - u * 4, at + u * 4, 16f, Skin.Alpha(ember, .025f + .10f * near));
                }
                if (i % 5 == 0 || near > .6f)
                {
                    float len = i % 10 == 0 ? 7 + 12 * near : i % 5 == 0 ? 6 : 2;
                    beacon.Line(p + v * 83, p + v * (83 + len), i % 10 == 0 ? 4 : 2, Skin.Alpha(ember, .35f + .55f * near));
                }
            }
        }

        void PreviewLane(MapNode node, bool jump, bool mines)
        {
            if (run.Phase != RunPhase.Map || flight != null) return;
            preview = node;
            courseFrom = FlagshipPosition();
            courseTo = NodePos(node);
            bypass = jump;
            routeInk = jump ? Skin.Cyan : mines ? Skin.Bad : Skin.BrassLight;
            PaintLane(SettingsPanel.ReduceMotion ? .5f : 0f);
        }

        void ClearLane(MapNode node)
        {
            if (node != preview || course == null) return;
            preview = null;
            course.Clear();
        }

        void PaintLane(float phase)
        {
            course.Clear();
            int parts = bypass ? 26 : 1;
            for (int i = 0; i < parts; i++)
            {
                var a = LanePoint(courseFrom, courseTo, i / (float)parts, bypass);
                var b = LanePoint(courseFrom, courseTo, (i + 1f) / parts, bypass);
                course.Line(a, b, 15, Skin.Alpha(routeInk, .13f));
                course.Line(a, b, 7, Skin.Alpha(routeInk, .27f));
                if (!bypass) course.Line(a, b, 3, routeInk);
            }
            // Two arrowheads travel together, away from the costs at each end.
            // Leave enough room for the rings even on the shortest horizontal lane.
            float inset = Mathf.Clamp(68f / Vector2.Distance(courseFrom, courseTo), .17f, .5f);
            float t = Mathf.Lerp(inset, 1f - inset, phase);
            var tip = LanePoint(courseFrom, courseTo, t, bypass);
            var v = (tip - LanePoint(courseFrom, courseTo, t - .01f, bypass)).normalized;
            var arm = new Vector2(-v.y, v.x) * 7;
            for (int i = 0; i < 2; i++)
            {
                var head = tip + v * (6 - i * 12);
                var tail = head - v * 7;
                Color ink = i == 0 ? Color.white : routeInk;
                course.Line(tail - arm, head, 7, Skin.Alpha(Skin.Ink, .8f));
                course.Line(tail + arm, head, 7, Skin.Alpha(Skin.Ink, .8f));
                course.Line(tail - arm, head, 4, ink);
                course.Line(tail + arm, head, 4, ink);
            }
        }

        static Vector2 Pixel(Vector2 p) => new Vector2(Mathf.Round(p.x), -Mathf.Round(p.y));

        void PlaceFlagship()
        {
            if (run.Flagship == null || !run.Flagship.Alive || run.Phase == RunPhase.Over) return;
            string art = "iso_" + FieldBattle.HullArt(Fleet.HullOf(content, run.Flagship)) + "_";
            moored = ArtLibrary.Instance.Sprite(art + "east");
            if (moored == null) return;

            var p = FlagshipPosition();
            bool entering = run.Current == null;
            // Keep the encounter glyph visible as a landing target during the approach.
            if (flight == null && !entering)
            {
                var disc = Skin.HexFill(54);
                var backing = Ui.Img(mapRoot, "Mooring", disc, 0, 0, disc.rect.width, disc.rect.height, Skin.Hex("081423"));
                backing.rectTransform.pivot = Vector2.one * .5f;
                backing.rectTransform.anchoredPosition = Pixel(p);
                var dock = ShapeGraphic.Create(mapRoot, "Engine berth");
                Color glow = Color.Lerp(Skin.Cyan, Ui.Tone, .5f);
                for (int i = 0; i < 32; i++)
                {
                    float angle = i * Mathf.PI / 16;
                    var a = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var b = new Vector2(Mathf.Cos(angle + Mathf.PI / 16), Mathf.Sin(angle + Mathf.PI / 16));
                    dock.Quad(p, p + a * 44, p + b * 44, p, Skin.Alpha(glow, .24f), Color.clear, Color.clear, Skin.Alpha(glow, .24f));
                    if (i % 4 != 0 && Mathf.Abs(a.y) > .55f)
                        dock.Line(p + a * 35, p + a * 39, 2, Skin.Alpha(glow, .55f));
                }
                dock.Tri(p + new Vector2(-6, 39), p + new Vector2(0, 32), p + new Vector2(6, 39), Ui.Tone);
            }
            miniature = Ui.Img(mapRoot, "Flagship marker", moored, 0, 0, 1, 1);
            miniature.rectTransform.pivot = Vector2.one * .5f;
            if (flight == null)
            {
                Sail(moored, p, entering ? 76 : 94);
                return;
            }

            Vector2 d = flight.To - flight.From;
            int heading = (Mathf.RoundToInt(Mathf.Atan2(d.y, d.x) * 8 / Mathf.PI) + 16) % 16;
            Sprite moving = ArtLibrary.Instance.Sprite(art + Facing16[heading]);
            if (moving == null) moving = ArtLibrary.Instance.Sprite(art + Facing16[heading & ~1]);
            wake = ShapeGraphic.Create(mapRoot, "Engine wake");
            miniature.transform.SetAsLastSibling();
            Sail(moving != null ? moving : moored, flight.From, 88);
        }

        void Sail(Sprite sprite, Vector2 pos, float width)
        {
            miniature.sprite = sprite;
            float scale = width / Mathf.Max(sprite.rect.width, sprite.rect.height);
            miniature.rectTransform.sizeDelta = Vector2Int.RoundToInt(sprite.rect.size * scale);
            miniature.rectTransform.anchoredPosition = Pixel(pos);
        }

        // Travel has already succeeded and been saved. A normal dialog can develop over
        // the flight. An incoming hail or animated arrival owns its own fade instead.
        sealed class Flight
        {
            public readonly Vector2 From, To;
            public readonly bool Jump;
            public readonly int Frame = Time.frameCount;
            public bool Launched;
            public float Elapsed;
            Image dim;
            float opacity;
            CanvasGroup panel;

            public Flight(Vector2 from, Vector2 to, bool jump) { From = from; To = to; Jump = jump; }

            public void FadeIn(Image plate, Image shade)
            {
                dim = shade;
                opacity = dim.color.a;
                if (!plate.TryGetComponent(out panel)) panel = plate.gameObject.AddComponent<CanvasGroup>();
                Reveal(0);
            }

            public void Reveal(float t)
            {
                if (panel == null || dim == null) return;
                float f = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, 1, t));
                dim.color = Skin.Alpha(dim.color, opacity * f);
                panel.alpha = f;
                // The dim layer catches a rush click. A hidden button can never buy or choose.
                panel.interactable = panel.blocksRaycasts = f >= .5f;
            }
        }

        void DrawFlight(float t)
        {
            flight.Reveal(t);
            if (miniature == null || wake == null) return;
            float travel = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.04f, .86f, t));
            Vector2 At(float k) => LanePoint(flight.From, flight.To, k, flight.Jump);
            Vector2 p = At(travel);
            miniature.rectTransform.anchoredPosition = Pixel(p);
            if (travel >= 1) Sail(moored, p, 94);
            wake.Clear();
            var exhaust = flight.Jump ? Skin.Cyan : Color.Lerp(Skin.Cyan, Ui.Tone, .35f);
            float fade = 1 - Mathf.InverseLerp(.72f, 1, t);
            var axis = (At(Mathf.Min(1, travel + .01f)) - At(Mathf.Max(0, travel - .01f))).normalized;
            var across = new Vector2(-axis.y, axis.x);
            Vector2 engine = p - axis * 27;
            for (int i = 0; i < 20; i++)
            {
                float q = i / 20f;
                float u = travel - q * .54f;
                var tail = At(u) - axis * (27 + q * 18);
                int size = 2 + Mathf.RoundToInt((1 - q) * 5);
                var grain = tail + across * (((i * 13 % 11) - 5) * (1 + 2 * q));
                wake.Rect(Mathf.Round(grain.x), Mathf.Round(grain.y), size, size, Skin.Alpha(exhaust, (1 - q) * fade));
                if (u <= 0) break;
                wake.Line(tail, At(u - .03f) - axis * (28 + q * 18), 7, Skin.Alpha(exhaust, .5f * fade * (1 - q)));
            }
            wake.Line(engine, engine - axis * 27, 15, Skin.Alpha(exhaust, .35f * fade));
            wake.Line(engine, engine - axis * 23, 5, Skin.Alpha(Color.white, fade));
        }

        void FinishFlight()
        {
            flight.Reveal(1);
            if (wake != null) wake.Clear();
            if (miniature != null) Sail(moored, flight.To, 94);
            flight = null;
        }

        // Keep only the last visible positions, keyed to the live run. This survives
        // a battle scene change without replaying an overtake on reload or in a new sector.
        sealed class Standings
        {
            public int Sector;
            public Vector3 Steps;
        }
        static readonly ConditionalWeakTable<RunState, Standings> standings = new ConditionalWeakTable<RunState, Standings>();
        RectTransform distance, playerPin, rivalPin, thirdPin;
        Vector3 raceStart, raceEnd;
        float raceOrigin, raceTime, raceDuration;

        static RectTransform RacePin(Transform t, string label, Color color, int bearing, int row)
        {
            var pin = Ui.Box(t, "Marker " + label, 0, 0, 0, 100);
            // Two separate chevrons still read as two fleets when they share a position.
            var arrow = ShapeGraphic.Create(pin, label);
            Ui.Place(arrow.rectTransform, -12, bearing, 24, 12);
            bool above = bearing < 46;
            if (above) arrow.Tri(new Vector2(1, 0), new Vector2(23, 0), new Vector2(12, 12), color);
            else
            {
                var tip = new Vector2(12, 2);
                arrow.Line(new Vector2(2, 8), tip, 4, color);
                arrow.Line(new Vector2(22, 8), tip, 4, color);
            }
            Ui.Stamp(pin, label, 12, -70, row, 140, 14, TextAlignmentOptions.Center, color);
            return pin;
        }

        void DrawRace(Transform parent, RectTransform bar, float start, float end, int length, string rival, string third)
        {
            distance = bar;
            raceOrigin = start;
            Color FleetColor(string fleet) => fleet == "Concord" ? Skin.Hex("ffc46a") :
                fleet == "Chorus" ? Skin.Hex("5fffc8") : Skin.Hex("e8eef8");
            rivalPin = RacePin(parent, rival, FleetColor(rival), 48, 66);
            thirdPin = RacePin(parent, third, FleetColor(third), 56, 80);
            playerPin = RacePin(parent, "You", Color.white, 30, 7);

            var saved = standings.GetValue(run, _ => new Standings());
            var now = new Vector3(run.PlayerProgress, run.ConcordProgress, run.ChorusProgress);
            bool visible = flight != null || (run.Phase == RunPhase.Map && Veterancy.Waiting(run) < 0);
            var was = visible && saved.Sector == run.Sector ? saved.Steps : now;
            if (visible || saved.Sector != run.Sector)
            {
                saved.Sector = run.Sector;
                saved.Steps = now;
            }
            // Two fleets crossing at once make just one quiet warning.
            if ((was.y <= was.x && now.y > now.x) || (was.z <= was.x && now.z > now.x))
                Sfx.Play("sfx_overheat", .30f, 0f, 0f);

            float X(float step) => Mathf.Lerp(start, end, step / length);
            raceStart = new Vector3(X(was.x), X(was.y), X(was.z));
            raceEnd = new Vector3(X(now.x), X(now.y), X(now.z));
            raceTime = 0;
            raceDuration = SettingsPanel.ReduceMotion || raceStart == raceEnd ? 0 : flight != null ? .29f : .46f;
            MovePins(raceDuration > 0 ? raceStart : raceEnd);
        }

        void MovePins(Vector3 x)
        {
            playerPin.anchoredPosition = new Vector2(Mathf.Round(x.x), 0);
            rivalPin.anchoredPosition = new Vector2(Mathf.Round(x.y), 0);
            thirdPin.anchoredPosition = new Vector2(Mathf.Round(x.z), 0);
            distance.sizeDelta = new Vector2(Mathf.Round(x.x - raceOrigin), 4);
        }

        void AnimateNavigation(bool still)
        {
            bool rush = flight != null && flight.Frame != Time.frameCount && Typewriter.AnyPress();
            if (raceTime < raceDuration)
            {
                raceTime = still || rush ? raceDuration : Mathf.Min(raceTime + Dt, raceDuration);
                MovePins(Vector3.Lerp(raceStart, raceEnd, Mathf.SmoothStep(0, 1, raceTime / raceDuration)));
            }
            if (flight != null)
            {
                if (flight.Frame == Time.frameCount) return;
                flight.Elapsed += Dt;
                float t = flight.Elapsed / (flight.Jump ? .43f : .36f);
                if (t >= 1 || still || rush) FinishFlight();
                else DrawFlight(t);
                return;
            }
            if (overlay.gameObject.activeSelf || Time.unscaledTime < nextSweep) return;
            nextSweep = Time.unscaledTime + 1f / 30f;
            if (beacon != null)
            {
                float pulse = still || !SettingsPanel.Flash ? 1 : .8f + .2f * Mathf.Cos(Time.unscaledTime * 2.4f);
                beacon.canvasRenderer.SetAlpha(pulse);
            }
            if (!still && preview != null) PaintLane(Mathf.Repeat(Time.unscaledTime, .95f) / .95f);
        }
    }
}
