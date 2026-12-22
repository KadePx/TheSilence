using System;
using System.Collections;
using System.Collections.Generic;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Silence.Meta
{
    /// <summary>
    /// The ending as a scene, played from separate pieces so each can move: a drifting starfield, the fleet's own ship
    /// sprites, and one set piece (the Silence's eye, or the gate). The Silence is shot and breaks into its plates; the
    /// flagship is hit and comes apart; the other fleet goes into the gate and the gate goes dark. Then the title
    /// lands, the story is typed, and the player goes on to the score sheet. A press hurries the scene to its end.
    /// Everything sits on one pixel grid, three screen pixels to one (the stage is 400 by 224 of those).
    /// </summary>
    public sealed partial class MapScreen
    {
        /// <summary>True once the ending's scene has been shown and passed, so the score sheet comes next.</summary>
        bool endSceneSeen;
        /// <summary>The ending scene owns the overlay while this is set.</summary>
        bool endScenePlaying;

        const float EndPx = 3f, EndW = 1200f, EndH = 672f, EndX = (Ui.RefW - EndW) / 2f, EndY = 150f;
        const int EndCols = 400, EndRows = 224;

        enum Ending { Silence, Lost, Outpaced }

        /// <summary>One moving thing on the stage, placed by its centre in stage pixels.</summary>
        sealed class EndBit
        {
            public RectTransform Rt;
            public Image Img;
            public Vector2 Pos, Vel;
            public float Age, Life, Drag;
            public Color From, To;
            public bool Pooled;
        }

        /// <summary>The scene being played: its layers, its clock, and everything that moves on it.</summary>
        sealed class EndStage
        {
            public RectTransform Root, Sky, Back, Mid, Front;
            public Image Flash;
            public readonly List<EndBit> Bits = new List<EndBit>();
            public readonly Stack<EndBit> Idle = new Stack<EndBit>();
            public readonly List<Func<float, bool>> Acts = new List<Func<float, bool>>();
            public float Speed = 1f, Shake, Clock;
            public bool Rushed;
        }

        static readonly Color EndCyan = Skin.Hex("60e0f0"), EndPale = Skin.Hex("e8f0f8"), EndEmber = Skin.Hex("f08030"), EndRed = Skin.Hex("c83830"), EndGold = Skin.Hex("f0d078");

        /// <summary>Which ending this run has a scene for, if any (a gate won in the old hex game has none).</summary>
        static bool EndingFor(RunState r, bool silenced, out Ending e)
        {
            e = silenced ? Ending.Silence : r.Result == RunResult.Outpaced ? Ending.Outpaced : Ending.Lost;
            if (r.Result == RunResult.Victory && !silenced) return false;
            return ArtLibrary.Instance.Sprite(e == Ending.Silence ? "ending_eye" : e == Ending.Outpaced ? "ending_gate" : EndShipArt(r.Faction, 0) + "_east") != null;
        }

        /// <summary>The field sprite, less its facing, of a faction's flagship (0) or escort (1).</summary>
        static string EndShipArt(string faction, int which)
        {
            switch (faction)
            {
                case "concord": return which == 0 ? "iso_con_frigate" : "iso_con_skiff";
                case "chorus": return which == 0 ? "iso_cho_cantor" : "iso_cho_chorister";
                default: return which == 0 ? "iso_asc_cruiser" : "iso_asc_blade";
            }
        }

        /// <summary>The fleet that beat this one to it.</summary>
        static string EndRival(string faction) => faction == "ascendancy" ? "concord" : "ascendancy";

        void ShowEndScene(Ending ending, string title, Color color, string story)
        {
            endScenePlaying = true;
            StartCoroutine(EndScene(ending, title, color, story));
        }

        // ---------------------------------------------------------------- the stage

        static Image EndPut(RectTransform layer, Sprite s, float cx, float cy, Color? tint = null)
        {
            float w = s != null ? s.rect.width : 1f, h = s != null ? s.rect.height : 1f;
            var img = Ui.Img(layer, s != null ? s.name : "Bit", s != null ? s : Skin.Pixel, 0, 0, w * EndPx, h * EndPx, tint ?? Color.white);
            img.raycastTarget = false;
            EndMove(img.rectTransform, cx, cy);
            return img;
        }

        /// <summary>Puts something's centre on a whole stage pixel.</summary>
        static void EndMove(RectTransform rt, float cx, float cy)
        {
            rt.anchoredPosition = new Vector2(Mathf.Round(cx - rt.sizeDelta.x / EndPx / 2f) * EndPx, -Mathf.Round(cy - rt.sizeDelta.y / EndPx / 2f) * EndPx);
        }

        static EndBit EndSpark(EndStage st, RectTransform layer, Vector2 pos, Vector2 vel, float life, Color from, Color to, int size = 1, float drag = 0f)
        {
            var b = st.Idle.Count > 0 ? st.Idle.Pop() : null;
            if (b == null)
            {
                b = new EndBit { Img = Ui.Fill(layer, "Spark", 0, 0, EndPx, EndPx, Color.white), Pooled = true };
                b.Img.raycastTarget = false;
                b.Rt = b.Img.rectTransform;
            }
            if (b.Rt.parent != layer) b.Rt.SetParent(layer, false);
            b.Rt.gameObject.SetActive(true);
            b.Rt.sizeDelta = new Vector2(size * EndPx, size * EndPx);
            b.Pos = pos; b.Vel = vel; b.Age = 0f; b.Life = life; b.From = from; b.To = to; b.Drag = drag;
            b.Img.color = from;
            EndMove(b.Rt, pos.x, pos.y);
            st.Bits.Add(b);
            return b;
        }

        static void EndBurst(EndStage st, RectTransform layer, Vector2 at, int count, float speed, Color hot, Color cool, float life = 1.2f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                EndSpark(st, layer, at + dir * Random.Range(0f, 4f), dir * speed * Random.Range(0.2f, 1f), life * Random.Range(0.5f, 1.2f), i % 4 == 0 ? EndPale : hot, Skin.Alpha(cool, 0f), Random.value < 0.25f ? 2 : 1, 1.6f);
            }
        }

        /// <summary>A line of light from one point to another that is gone in a moment.</summary>
        static void EndBeam(EndStage st, RectTransform layer, Vector2 a, Vector2 b, Color c, float life = 0.22f)
        {
            int n = Mathf.CeilToInt(Vector2.Distance(a, b));
            for (int i = 0; i <= n; i++)
                EndSpark(st, layer, Vector2.Lerp(a, b, i / (float)Mathf.Max(1, n)), Vector2.zero, life * Random.Range(0.7f, 1.2f), i % 3 == 0 ? EndPale : c, Skin.Alpha(c, 0f), i % 5 == 0 ? 2 : 1);
        }

        void EndSound(EndStage st, string clip, float volume = 1f)
        {
            if (!st.Rushed) Sfx.Play(clip, volume);
        }

        /// <summary>Runs the stage: its clock, whatever is acting on it, its sparks and its shake, until it is torn down.</summary>
        IEnumerator EndDrive(EndStage st)
        {
            while (st.Root != null)
            {
                float dt = Dt * st.Speed;
                st.Clock += dt;
                for (int i = st.Acts.Count - 1; i >= 0; i--)
                    if (!st.Acts[i](dt)) st.Acts.RemoveAt(i);
                for (int i = st.Bits.Count - 1; i >= 0; i--)
                {
                    var b = st.Bits[i];
                    b.Age += dt;
                    if (b.Age >= b.Life)
                    {
                        b.Rt.gameObject.SetActive(false);
                        st.Bits.RemoveAt(i);
                        st.Idle.Push(b);
                        continue;
                    }
                    if (b.Drag > 0f) b.Vel *= Mathf.Max(0f, 1f - b.Drag * dt);
                    b.Pos += b.Vel * dt;
                    EndMove(b.Rt, b.Pos.x, b.Pos.y);
                    b.Img.color = Color.Lerp(b.From, b.To, Step(b.Age / b.Life, 5));
                }
                st.Shake = Mathf.Max(0f, st.Shake - 26f * dt);
                int s = Mathf.RoundToInt(st.Shake);
                if (!SettingsPanel.Shake) s = 0; // the comfort switches hold for the endings too
                Ui.Place(st.Root, s > 0 ? Random.Range(-s, s + 1) * EndPx : 0, s > 0 ? Random.Range(-s, s + 1) * EndPx : 0, EndW, EndH);
                yield return null;
            }
        }

        /// <summary>Waits on the stage's own clock, so a hurried scene hurries its waits too.</summary>
        static IEnumerator EndHold(EndStage st, float seconds)
        {
            float until = st.Clock + seconds;
            while (st.Root != null && st.Clock < until) yield return null;
        }

        /// <summary>The white that covers the stage for a moment and steps away.</summary>
        static void EndFlash(EndStage st, Color c, float seconds)
        {
            float t = 0f;
            st.Acts.Add(dt =>
            {
                t += dt;
                // with hit flashes off the stage only brightens a little, never to white
                st.Flash.color = Skin.Alpha(c, c.a * (SettingsPanel.Flash ? 1f : 0.2f) * Step(1f - t / seconds, 6));
                return t < seconds;
            });
        }

        /// <summary>Stars in three depths, drifting left at three speeds, a few of them blinking.</summary>
        static void EndStars(EndStage st)
        {
            for (int layer = 0; layer < 3; layer++)
            {
                float speed = 0.5f + layer * 0.9f, light = 0.3f + layer * 0.3f;
                for (int i = 0; i < 46 - layer * 10; i++)
                {
                    var img = Ui.Fill(st.Sky, "Star", 0, 0, EndPx, EndPx, Color.white);
                    img.raycastTarget = false;
                    var rt = img.rectTransform;
                    float x = Random.Range(0f, EndCols), y = Random.Range(0f, EndRows), phase = Random.Range(0f, 20f);
                    bool blinks = Random.value < 0.3f;
                    var tone = Random.value < 0.25f ? EndCyan : EndPale;
                    st.Acts.Add(dt =>
                    {
                        if (rt == null) return false;
                        x -= speed * dt;
                        if (x < 0f) { x += EndCols; y = Random.Range(0f, EndRows); }
                        EndMove(rt, x, y);
                        float k = blinks ? 0.5f + 0.5f * Step(0.5f + 0.5f * Mathf.Sin(st.Clock * 2.2f + phase), 2) : 1f;
                        img.color = Skin.Alpha(tone, light * k);
                        return true;
                    });
                }
            }
        }

        /// <summary>Moves a picture from where it is to a point over some seconds, easing out, on whole pixels.</summary>
        static void EndGlide(EndStage st, Image img, Vector2 from, Vector2 to, float seconds, Action then = null)
        {
            float t = 0f;
            st.Acts.Add(dt =>
            {
                if (img == null) return false;
                t += dt;
                float k = Mathf.Clamp01(t / seconds);
                var p = Vector2.Lerp(from, to, 1f - (1f - k) * (1f - k));
                EndMove(img.rectTransform, p.x, p.y);
                if (k >= 1f) then?.Invoke();
                return k < 1f;
            });
        }

        /// <summary>Keeps something drifting at a steady rate for as long as the stage stands.</summary>
        static void EndDrift(EndStage st, RectTransform rt, Vector2 at, Vector2 vel)
        {
            st.Acts.Add(dt =>
            {
                if (rt == null) return false;
                at += vel * dt;
                EndMove(rt, at.x, at.y);
                return true;
            });
        }

        /// <summary>
        /// Cuts a readable sprite into its plates: rings out from the middle, each ring cut into wedges. Each piece is
        /// its own small picture, returned with where its centre sat in the whole and which way is out.
        /// </summary>
        static List<(Sprite piece, Vector2 centre, Vector2 outward)> EndShatter(Sprite whole, float[] rings, int[] wedges)
        {
            var list = new List<(Sprite, Vector2, Vector2)>();
            var tex = whole.texture;
            if (tex == null || !tex.isReadable) return list;
            int w = (int)whole.rect.width, h = (int)whole.rect.height, ox = (int)whole.rect.x, oy = (int)whole.rect.y;
            var px = tex.GetPixels32();
            int tw = tex.width;
            var twist = new float[rings.Length];
            for (int i = 0; i < twist.Length; i++) twist[i] = Random.Range(0f, Mathf.PI * 2f);
            int Piece(int x, int y, out int ring)
            {
                float dx = x + 0.5f - w / 2f, dy = y + 0.5f - h / 2f, r = Mathf.Sqrt(dx * dx + dy * dy);
                ring = rings.Length - 1;
                for (int i = 0; i < rings.Length; i++) if (r < rings[i]) { ring = i; break; }
                float a = Mathf.Repeat(Mathf.Atan2(dy, dx) + twist[ring], Mathf.PI * 2f);
                return Mathf.Min(wedges[ring] - 1, (int)(a / (Mathf.PI * 2f) * wedges[ring]));
            }
            for (int ring = 0; ring < rings.Length; ring++)
                for (int wedge = 0; wedge < wedges[ring]; wedge++)
                {
                    int x0 = w, y0 = h, x1 = -1, y1 = -1;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            if (px[(oy + y) * tw + ox + x].a < 8) continue;
                            if (Piece(x, y, out int r) != wedge || r != ring) continue;
                            if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                        }
                    if (x1 < x0) continue;
                    int pw = x1 - x0 + 1, ph = y1 - y0 + 1;
                    var cut = new Texture2D(pw, ph, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                    var outPx = new Color32[pw * ph];
                    for (int y = 0; y < ph; y++)
                        for (int x = 0; x < pw; x++)
                        {
                            var c = px[(oy + y0 + y) * tw + ox + x0 + x];
                            outPx[y * pw + x] = c.a >= 8 && Piece(x0 + x, y0 + y, out int r) == wedge && r == ring ? c : new Color32(0, 0, 0, 0);
                        }
                    cut.SetPixels32(outPx);
                    cut.Apply();
                    var sprite = Sprite.Create(cut, new Rect(0, 0, pw, ph), new Vector2(0.5f, 0.5f), 1f);
                    sprite.name = "Shard";
                    // texture rows run bottom up; the stage runs top down
                    var centre = new Vector2(x0 + pw / 2f, h - (y0 + ph / 2f));
                    var outward = centre - new Vector2(w / 2f, h / 2f);
                    list.Add((sprite, centre, outward.sqrMagnitude > 0.01f ? outward.normalized : Random.insideUnitCircle.normalized));
                }
            return list;
        }

        // ---------------------------------------------------------------- the scene

        IEnumerator EndScene(Ending ending, string title, Color color, string story)
        {
            Ui.Clear(overlay);
            overlay.gameObject.SetActive(true);
            var group = overlay.gameObject.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 1f;
            Ui.Fill(overlay, "Dark", -Ui.RefW, -Ui.RefH, Ui.RefW * 3, Ui.RefH * 3, Color.black).raycastTarget = true;

            // the stage sits in the same window frame as every dialog, its metal and strip in the ending's colour
            Image frame;
            if (Ui.KitOn)
            {
                frame = Ui.Plate(overlay, "Frame", EndX - 22, EndY - 22, EndW + 44, EndH + 44);
                Ui.Tint(frame, color, 0.45f);
                Ui.Strip(frame, color);
            }
            else frame = Ui.Fill(overlay, "Frame", EndX - 4, EndY - 4, EndW + 8, EndH + 8, Skin.Alpha(color, 0.5f));
            var clip = Ui.Box(overlay, "Clip", EndX, EndY, EndW, EndH);
            clip.gameObject.AddComponent<RectMask2D>();
            Ui.Fill(clip, "Space", 0, 0, EndW, EndH, Skin.Hex("05071c"));
            var st = new EndStage { Root = Ui.Box(clip, "Stage", 0, 0, EndW, EndH) };
            st.Sky = Ui.Box(st.Root, "Sky", 0, 0, EndW, EndH);
            st.Back = Ui.Box(st.Root, "Back", 0, 0, EndW, EndH);
            st.Mid = Ui.Box(st.Root, "Mid", 0, 0, EndW, EndH);
            st.Front = Ui.Box(st.Root, "Front", 0, 0, EndW, EndH);
            st.Flash = Ui.Fill(clip, "Flash", 0, 0, EndW, EndH, new Color(1f, 1f, 1f, 0f));
            st.Flash.raycastTarget = false;
            var curtain = Ui.Fill(clip, "Curtain", 0, 0, EndW, EndH, Color.black);
            curtain.raycastTarget = false;

            var head = Ui.Box(overlay, "Title", 0, 44, Ui.RefW, 80);
            head.pivot = new Vector2(0.5f, 0.5f);
            head.anchoredPosition += new Vector2(Ui.RefW / 2f, -40f);
            var heading = Ui.Label(head, title, Skin.Logo, 64, color, 0, 0, Ui.RefW, 80, TextAlignmentOptions.Center);
            heading.alpha = 0f;
            var told = Ui.Body(overlay, story, 22, EndX, EndY + EndH + 28, EndW, 120, TextAlignmentOptions.Top);
            told.maxVisibleCharacters = 0;

            EndStars(st);
            StartCoroutine(EndDrive(st));
            // a press hurries the whole scene to where it ends
            st.Acts.Add(_ =>
            {
                if (!st.Rushed && st.Clock > 0.3f && Typewriter.AnyPress()) { st.Rushed = true; st.Speed = 14f; }
                return true;
            });
            // the curtain lifts in steps
            float lift = 0f;
            st.Acts.Add(dt =>
            {
                lift += dt;
                curtain.color = new Color(0f, 0f, 0f, Step(1f - lift / 1.4f, 8));
                return lift < 1.4f;
            });

            switch (ending)
            {
                case Ending.Silence: yield return EndOfSilence(st); break;
                case Ending.Outpaced: yield return EndOutpaced(st); break;
                default: yield return EndLost(st); break;
            }

            // the title lands: three times its size, then two, then home, with a sweep of light and a jolt
            heading.alpha = 1f;
            EndSound(st, ending == Ending.Silence ? "sfx_victory" : "sfx_defeat");
            foreach (int k in new[] { 3, 2, 1 })
            {
                head.localScale = new Vector3(k, k, 1f);
                if (k == 1) st.Shake = 3f;
                yield return EndHold(st, 0.07f);
            }
            head.localScale = Vector3.one;
            var sweep = Ui.Fill(overlay, "Sweep", 0, 44, 6, 80, Skin.Alpha(Color.white, 0.7f));
            float swept = 0f;
            st.Acts.Add(dt =>
            {
                swept += dt;
                if (sweep == null) return false;
                Ui.Place(sweep.rectTransform, Mathf.Round(460f + 1000f * swept / 0.45f), 44, 6, 80);
                sweep.color = Skin.Alpha(Color.white, 0.7f * (1f - swept / 0.45f));
                if (swept >= 0.45f) Destroy(sweep.gameObject);
                return swept < 0.45f;
            });
            yield return EndHold(st, 0.7f);

            // the story, typed; the scene goes on moving behind it at its own pace
            bool rushed = st.Rushed;
            st.Speed = 1f;
            if (rushed) told.maxVisibleCharacters = 99999;
            else
            {
                yield return null;
                yield return Typewriter.Play(told, 55f, Typewriter.AnyPress);
            }
            told.maxVisibleCharacters = 99999;

            var go = Ui.Btn(overlay, "Continue", EndX + EndW - 280, 984, 280, 64, () =>
            {
                endScenePlaying = false;
                endSceneSeen = true;
                GuardInput(Time.realtimeSinceStartupAsDouble + 0.20);
                Refresh();
            }, 26);
            var goGroup = go.gameObject.AddComponent<CanvasGroup>();
            for (float t = 0; t < 0.3f && goGroup != null; t += Dt)
            {
                goGroup.alpha = t / 0.3f;
                yield return null;
            }
            if (goGroup != null)
            {
                goGroup.alpha = 1f;
                Ui.Hotkey(go, UnityEngine.InputSystem.Key.Enter);
            }
        }

        /// <summary>The Silence is shot three times, the third breaks it, and its plates go out into the dark.</summary>
        IEnumerator EndOfSilence(EndStage st)
        {
            var eyeArt = ArtLibrary.Instance.Sprite("ending_eye");
            var centre = new Vector2(232, 96);
            var eye = EndPut(st.Back, eyeArt, centre.x, centre.y, new Color(0.55f, 0.6f, 0.7f));
            // it looms: a slow swell of light, and nothing shines near it
            bool whole = true;
            st.Acts.Add(_ =>
            {
                if (!whole || eye == null) return false;
                float k = 0.55f + 0.2f * Step(0.5f + 0.5f * Mathf.Sin(st.Clock * 1.6f), 3);
                eye.color = new Color(k, k * 1.05f, k * 1.2f);
                return true;
            });

            var ship = ArtLibrary.Instance.Sprite(EndShipArt(run.Faction, 0) + "_north_east");
            var shipAt = new Vector2(80, 164);
            var mine = EndPut(st.Front, ship, -70, 250);
            EndGlide(st, mine, new Vector2(-70, 250), shipAt, 2.2f);
            EndSound(st, "sfx_engine", 0.6f);
            yield return EndHold(st, 2.6f);

            var nose = shipAt + new Vector2(30, -22);
            for (int shot = 0; shot < 3; shot++)
            {
                var hit = centre + new Vector2(Random.Range(-10f, 10f), Random.Range(-10f, 10f));
                EndSound(st, "sfx_lance", 0.9f);
                EndBeam(st, st.Front, nose, hit, EndCyan, 0.3f);
                EndBurst(st, st.Front, hit, 26 + shot * 14, 46f, EndCyan, EndCyan);
                EndFlash(st, new Color(0.85f, 1f, 1f, 0.35f + shot * 0.2f), 0.25f);
                st.Shake = 2f + shot * 2f;
                EndSound(st, "sfx_hit_heavy", 0.8f);
                yield return EndHold(st, shot == 2 ? 0.35f : 0.8f);
            }

            // it breaks: white over everything, and where it was there are only its plates, going outward
            whole = false;
            EndSound(st, "sfx_explosion", 1f);
            EndSound(st, "sfx_ion", 0.9f);
            EndFlash(st, new Color(0.9f, 1f, 1f, 1f), 1.1f);
            st.Shake = 9f;
            var shards = EndShatter(eyeArt, new[] { 36f, 66f, 200f }, new[] { 5, 9, 13 });
            if (shards.Count > 0) Destroy(eye.gameObject);
            else eye.color = new Color(0.2f, 0.2f, 0.25f);
            Vector2 corner = centre - new Vector2(eyeArt.rect.width, eyeArt.rect.height) / 2f;
            foreach (var (piece, at, outward) in shards)
            {
                var img = EndPut(st.Back, piece, corner.x + at.x, corner.y + at.y);
                var pos = corner + at;
                var vel = outward * Random.Range(14f, 44f) + Random.insideUnitCircle * 5f;
                float age = 0f, dim = Random.Range(0.3f, 0.55f);
                st.Acts.Add(dt =>
                {
                    if (img == null) return false;
                    age += dt;
                    // thrown hard, then slowing to a drift that never quite stops
                    vel = Vector2.Lerp(vel, vel.normalized * 2.2f, 0.9f * dt);
                    pos += vel * dt;
                    EndMove(img.rectTransform, pos.x, pos.y);
                    float k = Mathf.Lerp(1f, dim, Step(age / 5f, 6));
                    img.color = new Color(k, k, k * 1.1f, 1f);
                    return true;
                });
            }
            EndBurst(st, st.Front, centre, 90, 70f, EndCyan, EndCyan, 2.6f);
            yield return EndHold(st, 1.6f);

            // and the stars come back, one at a time, where it stood
            float next = 0f;
            int back = 0;
            st.Acts.Add(dt =>
            {
                next -= dt;
                if (next > 0f) return true;
                next = back < 40 ? Random.Range(0.05f, 0.22f) : Random.Range(0.4f, 1.2f);
                back++;
                var at = centre + Random.insideUnitCircle * 90f;
                var star = Ui.Fill(st.Sky, "Star", 0, 0, EndPx, EndPx, EndPale);
                star.raycastTarget = false;
                EndMove(star.rectTransform, at.x, at.y);
                EndSpark(st, st.Sky, at, Vector2.zero, 0.5f, EndPale, Skin.Alpha(EndCyan, 0f), 2);
                star.color = Skin.Alpha(Random.value < 0.3f ? EndCyan : EndPale, Random.Range(0.4f, 0.9f));
                return back < 70;
            });
            yield return EndHold(st, 2.2f);
        }

        /// <summary>The flagship takes three hits, the last one breaks its back, and the halves drift apart burning.</summary>
        IEnumerator EndLost(EndStage st)
        {
            var art = ArtLibrary.Instance.Sprite(EndShipArt(run.Faction, 0) + "_east");
            float w = art.rect.width, h = art.rect.height;
            var at = new Vector2(190, 118);
            // the ship is drawn twice, each copy behind a window on one half of it, so the halves can part
            var halves = new RectTransform[2];
            var hulls = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                halves[i] = Ui.Box(st.Mid, i == 0 ? "Stern" : "Bow", 0, 0, Mathf.Round(w / 2f) * EndPx, h * EndPx);
                halves[i].gameObject.AddComponent<RectMask2D>();
                hulls[i] = Ui.Img(halves[i], "Hull", art, i == 0 ? 0 : -Mathf.Round(w / 2f) * EndPx, 0, w * EndPx, h * EndPx);
                hulls[i].raycastTarget = false;
            }
            var pos = new[] { at + new Vector2(-w / 4f, 0), at + new Vector2(w / 4f, 0) };
            var vel = new[] { new Vector2(1.5f, 0), new Vector2(1.5f, 0) };
            st.Acts.Add(dt =>
            {
                for (int i = 0; i < 2; i++)
                {
                    if (halves[i] == null) return false;
                    pos[i] += vel[i] * dt;
                    EndMove(halves[i], pos[i].x, pos[i].y);
                }
                return true;
            });
            EndSound(st, "sfx_engine", 0.5f);
            yield return EndHold(st, 1.8f);

            for (int shot = 0; shot < 3; shot++)
            {
                var mid = (pos[0] + pos[1]) / 2f;
                var hit = mid + new Vector2(Random.Range(-18f, 18f), Random.Range(-8f, 8f));
                var from = new Vector2(EndCols + 10, Random.Range(20f, 200f));
                EndSound(st, "sfx_battery", 0.8f);
                EndBeam(st, st.Front, from, hit, EndRed, 0.28f);
                EndBurst(st, st.Front, hit, 30 + shot * 20, 52f, EndEmber, EndRed);
                EndFlash(st, new Color(1f, 0.5f, 0.25f, 0.3f + shot * 0.15f), 0.25f);
                st.Shake = 3f + shot * 2f;
                EndSound(st, "sfx_hit_heavy", 0.9f);
                float k = 0.85f - shot * 0.15f;
                foreach (var hull in hulls) hull.color = new Color(k, k * 0.92f, k * 0.9f);
                yield return EndHold(st, shot == 2 ? 0.3f : 0.75f);
            }

            // her back breaks: the halves part, slowly, and go dark; what is left of the fire goes with them
            EndSound(st, "sfx_explosion", 1f);
            EndFlash(st, new Color(1f, 0.85f, 0.6f, 1f), 0.9f);
            st.Shake = 10f;
            var breakAt = (pos[0] + pos[1]) / 2f;
            EndBurst(st, st.Front, breakAt, 110, 80f, EndEmber, EndRed, 2.4f);
            vel[0] = new Vector2(-4.5f, 1.6f);
            vel[1] = new Vector2(5.5f, -1.2f);
            float cold = 0f, ember = 0f;
            st.Acts.Add(dt =>
            {
                if (hulls[0] == null) return false;
                cold += dt;
                float k = Mathf.Lerp(0.55f, 0.28f, Step(cold / 6f, 6));
                float fire = 0.12f * Step(0.5f + 0.5f * Mathf.Sin(st.Clock * 7f) * Mathf.Sin(st.Clock * 2.3f), 3) * Mathf.Clamp01(1.4f - cold / 8f);
                foreach (var hull in hulls) hull.color = new Color(k + fire, k * 0.9f + fire * 0.5f, k * 0.95f);
                ember -= dt;
                if (ember <= 0f)
                {
                    ember = Random.Range(0.03f, 0.12f);
                    int i = Random.value < 0.5f ? 0 : 1;
                    var edge = pos[i] + new Vector2(i == 0 ? w / 4f - 4f : -w / 4f + 4f, Random.Range(-14f, 14f));
                    EndSpark(st, st.Front, edge, vel[i] + new Vector2(Random.Range(-5f, 5f), Random.Range(-11f, -1f)), Random.Range(1.5f, 4.5f), Random.value < 0.25f ? EndGold : EndEmber, Skin.Alpha(EndRed, 0f), Random.value < 0.12f ? 2 : 1);
                }
                return true;
            });
            // plating, thrown clear and tumbling off
            for (int i = 0; i < 16; i++)
            {
                var chunk = Ui.Fill(st.Mid, "Plate", 0, 0, Random.Range(1, 4) * EndPx, Random.Range(1, 3) * EndPx, new Color(0.3f, 0.3f, 0.36f));
                chunk.raycastTarget = false;
                EndDrift(st, chunk.rectTransform, breakAt + Random.insideUnitCircle * 10f, Random.insideUnitCircle * Random.Range(3f, 13f));
            }
            yield return EndHold(st, 1.2f);

            // the fleet that did it passes over the wreck and does not slow
            var rival = ArtLibrary.Instance.Sprite(EndShipArt(EndRival(run.Faction), 0) + "_west");
            if (rival != null)
            {
                var foe = EndPut(st.Front, rival, EndCols + 80, 40, new Color(0.2f, 0.22f, 0.3f));
                EndDrift(st, foe.rectTransform, new Vector2(EndCols + 80, 40), new Vector2(-34f, 4f));
                EndSound(st, "sfx_engine", 0.5f);
            }
            yield return EndHold(st, 2.4f);
        }

        /// <summary>
        /// The race lost by a length: your ships burn for the open gate, the rival fleet comes past above you and goes
        /// through ship by ship, and the ring shuts while you are still short of it. You coast up to a dead gate.
        /// </summary>
        IEnumerator EndOutpaced(EndStage st)
        {
            var gateArt = ArtLibrary.Instance.Sprite("ending_gate");
            var gateAt = new Vector2(296, 96);
            var gate = EndPut(st.Back, gateArt, gateAt.x, gateAt.y);
            float lit = 1f, pulse = 0f;
            st.Acts.Add(dt =>
            {
                if (gate == null) return false;
                pulse = Mathf.Max(0f, pulse - 2.5f * dt);
                float k = lit * (0.8f + 0.12f * Step(0.5f + 0.5f * Mathf.Sin(st.Clock * 1.8f), 3)) + pulse * 0.5f;
                gate.color = new Color(Mathf.Min(1f, k), Mathf.Min(1f, k * 1.05f), Mathf.Min(1f, k * 1.1f));
                return true;
            });
            // its throat: light falling inward while it is open
            float mote = 0f;
            st.Acts.Add(dt =>
            {
                mote -= dt;
                if (mote > 0f || lit < 0.5f) return true;
                mote = Random.Range(0.03f, 0.1f);
                float a = Random.Range(0f, Mathf.PI * 2f);
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                EndSpark(st, st.Back, gateAt + dir * Random.Range(40f, 58f), -dir * Random.Range(14f, 26f), Random.Range(1f, 2.2f), Skin.Alpha(EndCyan, 0.9f), Skin.Alpha(EndPale, 0f));
                return true;
            });

            // the run for the gate: space going by fast, until there is nothing left to run for
            bool racing = true;
            float streak = 0f;
            st.Acts.Add(dt =>
            {
                streak -= dt;
                if (!racing || streak > 0f) return true;
                streak = Random.Range(0.03f, 0.08f);
                EndSpark(st, st.Sky, new Vector2(EndCols + 4f, Random.Range(0f, EndRows)), new Vector2(-Random.Range(180f, 260f), 0f), 2.2f, Skin.Alpha(EndPale, 0.3f), Skin.Alpha(EndPale, 0.12f), Random.value < 0.2f ? 2 : 1);
                return true;
            });

            // A ship under way: it holds its course, trails its engines while it burns, and coasts down once they are cut.
            Image Fly(Sprite art, Vector2 at, Vector2 vel, Color flame, Vector2 engine, System.Func<bool> burning, System.Func<Vector2, bool> gone = null)
            {
                if (art == null) return null;
                var img = EndPut(st.Front, art, at.x, at.y);
                float puff = 0f;
                st.Acts.Add(dt =>
                {
                    if (img == null) return false;
                    bool lit2 = burning();
                    if (!lit2) vel *= Mathf.Max(0f, 1f - 1.3f * dt);
                    at += vel * dt;
                    EndMove(img.rectTransform, at.x, at.y);
                    puff -= dt;
                    if (lit2 && puff <= 0f)
                    {
                        puff = 0.025f;
                        EndSpark(st, st.Mid, at + engine + Random.insideUnitCircle * 2.5f, new Vector2(-vel.x * 0.35f - 14f, Random.Range(-3f, 3f)), Random.Range(0.35f, 0.7f), flame, Skin.Alpha(flame, 0f), Random.value < 0.3f ? 2 : 1);
                    }
                    if (gone != null && gone(at)) { Destroy(img.gameObject); return false; }
                    return true;
                });
                return img;
            }

            // you and your escort, flat out, a long way back
            bool burn = true;
            var mineArt = ArtLibrary.Instance.Sprite(EndShipArt(run.Faction, 0) + "_east");
            var wingArt = ArtLibrary.Instance.Sprite(EndShipArt(run.Faction, 1) + "_east");
            float mineBack = mineArt != null ? -mineArt.rect.width * 0.42f : -30f, wingBack = wingArt != null ? -wingArt.rect.width * 0.42f : -18f;
            Fly(mineArt, new Vector2(-80f, 154f), new Vector2(22f, -3.4f), EndEmber, new Vector2(mineBack, 2f), () => burn);
            Fly(wingArt, new Vector2(-178f, 202f), new Vector2(22f, -3.4f), EndEmber, new Vector2(wingBack, 1f), () => burn);
            EndSound(st, "sfx_engine", 0.5f);
            yield return EndHold(st, 1.3f);

            // their fleet comes up from behind on the inside line, faster, and does not look round
            string rival = EndRival(run.Faction);
            var leadArt = ArtLibrary.Instance.Sprite(EndShipArt(rival, 0) + "_east");
            var tailArt = ArtLibrary.Instance.Sprite(EndShipArt(rival, 1) + "_east");
            int through = 0;
            System.Func<Vector2, bool> Reach(bool first) => at =>
            {
                if (at.x < gateAt.x - 6f) return false;
                // through: the ring takes the ship and flares for it
                through++;
                pulse = first ? 1.6f : 1f;
                EndBurst(st, st.Back, gateAt, first ? 40 : 18, first ? 46f : 30f, EndCyan, EndCyan, 0.9f);
                if (first) { EndFlash(st, new Color(0.7f, 1f, 1f, 0.45f), 0.4f); st.Shake = 3f; EndSound(st, "sfx_ion", 0.7f); }
                else EndSound(st, "sfx_shield", 0.5f);
                return true;
            };
            float leadBack = leadArt != null ? -leadArt.rect.width * 0.42f : -30f, tailBack = tailArt != null ? -tailArt.rect.width * 0.42f : -18f;
            Fly(leadArt, new Vector2(-90f, 92f), new Vector2(150f, 1.5f), EndCyan, new Vector2(leadBack, 1f), () => true, Reach(true));
            Fly(tailArt, new Vector2(-200f, 44f), new Vector2(150f, 15.5f), EndCyan, new Vector2(tailBack, 1f), () => true, Reach(false));
            Fly(tailArt, new Vector2(-250f, 132f), new Vector2(150f, -9.5f), EndCyan, new Vector2(tailBack, 1f), () => true, Reach(false));
            EndSound(st, "sfx_jump", 0.7f);
            yield return EndHold(st, 0.75f);
            st.Shake = 2f; // the wash as they go by
            yield return EndHold(st, 2.6f);

            // the rest of them, small with distance, in one after another; it flares for each
            for (int i = 0; i < 5; i++)
            {
                var from = new Vector2(Random.Range(-20f, 60f), Random.Range(30f, 80f));
                var to = gateAt + Random.insideUnitCircle * 8f;
                float life = Random.Range(1.1f, 1.5f);
                var v = (to - from) / life;
                EndSpark(st, st.Mid, from, v, life, EndPale, EndPale, 2);
                EndSpark(st, st.Mid, from - v * 0.04f, v, life, Skin.Alpha(EndCyan, 0.8f), Skin.Alpha(EndCyan, 0.5f));
                EndSpark(st, st.Mid, from - v * 0.08f, v, life, Skin.Alpha(EndCyan, 0.5f), Skin.Alpha(EndCyan, 0.2f));
                float wait = life;
                bool done = false;
                st.Acts.Add(dt =>
                {
                    wait -= dt;
                    if (wait > 0f || done) return !done;
                    done = true;
                    pulse = 1f;
                    EndBurst(st, st.Back, to, 12, 28f, EndCyan, EndCyan, 0.8f);
                    EndSound(st, "sfx_shield", 0.4f);
                    return false;
                });
                yield return EndHold(st, Random.Range(0.22f, 0.4f));
            }
            yield return EndHold(st, 1.5f);

            // and it shuts in your face: one last flare, then the ring goes dark a step at a time
            EndSound(st, "sfx_ion", 0.8f);
            EndFlash(st, new Color(0.7f, 1f, 1f, 0.6f), 0.5f);
            pulse = 1.6f;
            st.Shake = 3f;
            float shut = 0f;
            st.Acts.Add(dt =>
            {
                shut += dt;
                lit = Mathf.Lerp(1f, 0.16f, Step(shut / 1.8f, 6));
                return shut < 1.8f;
            });
            yield return EndHold(st, 1.9f);

            // nothing to run for: the engines are cut and you coast up to a dead gate
            burn = false;
            racing = false;
            yield return EndHold(st, 2.6f);
        }

        /// <summary>A value cut to a few flat steps, so fades move like pixel art and not like video.</summary>
        static float Step(float v, int steps) => Mathf.Round(Mathf.Clamp01(v) * steps) / steps;
    }
}
