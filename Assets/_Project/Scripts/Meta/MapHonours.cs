using System.Collections.Generic;
using System.Linq;
using Silence.Core.Run;
using Silence.Data;
using Silence.View;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.Meta
{
    /// <summary>
    /// What a run has earned, taking its place on the map: a new relic flies to its slot on the shelf, and a ship that has
    /// made Veteran has its badge pressed onto its card. Both are already the run's and saved; this only plays how they got
    /// there, once the map is clear of dialogs. Any press puts them in place at once, and Reduce motion never moves them.
    /// </summary>
    public sealed partial class MapScreen
    {
        /// <summary>The relics on the shelf and the badges on the fleet cards, as drawn last, with where the middle of each is on screen.</summary>
        readonly List<(Image Icon, Vector2 At)> shelf = new List<(Image, Vector2)>();
        readonly Dictionary<int, (Image Icon, Vector2 At)> badges = new Dictionary<int, (Image, Vector2)>();
        /// <summary>Ships whose crew has just picked its perk: their badge is still to be pressed on.</summary>
        readonly List<int> promoted = new List<int>();
        RectTransform honours;

        void ClearHonours()
        {
            if (honours != null) Destroy(honours.gameObject);
            honours = null;
            shelf.Clear();
            badges.Clear();
        }

        /// <summary>Whether this relic has yet to land on the shelf. A run saved before the shelf kept count has them all there.</summary>
        bool RelicWaiting(int index) => run.RelicsShown >= 0 && index >= run.RelicsShown;

        /// <summary>The map is clear: bring in whatever has been earned since it last was.</summary>
        void SettleHonours()
        {
            var relics = Enumerable.Range(0, shelf.Count).Where(RelicWaiting).ToList();
            var ships = promoted.Where(badges.ContainsKey).ToList();
            promoted.Clear();
            if (run.RelicsShown != run.Relics.Count)
            {
                run.RelicsShown = run.Relics.Count;
                Game.Save();
            }
            if (relics.Count == 0 && ships.Count == 0) return;
            honours = Ui.Box(root, "Honours", 0, 0, Ui.RefW, Ui.RefH);
            honours.SetSiblingIndex(overlay.GetSiblingIndex());
            var group = honours.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var motion = YardMotion.On(honours);
            float at = 0.1f;
            foreach (int s in ships)
            {
                var (icon, middle) = badges[s];
                Press(motion, icon, middle, at);
                at += 0.45f;
            }
            foreach (int i in relics)
            {
                var (icon, to) = shelf[i];
                motion.Carry(honours, icon.sprite, new Vector2(LeftW + (Ui.RefW - LeftW) / 2f, Ui.RefH / 2f), to, icon, at, 0.55f, null, 48f);
                motion.Sound(at + 0.55f, "sfx_ui_fit", 0.9f, -0.6f);
                Halo(motion, to, 27f, at + 0.55f, Skin.Hex(Gloss.Relic));
                at += 0.3f;
            }
        }

        /// <summary>A badge comes down onto its card: large, then its own size, in whole steps so its pixels stay square.</summary>
        void Press(YardMotion motion, Image badge, Vector2 at, float from)
        {
            var stamp = Ui.Img(honours, "Pressed", badge.sprite, 0, 0, 24, 24);
            motion.Add(from, 0.3f, t =>
            {
                int k = t < 0.34f ? 4 : t < 0.67f ? 3 : 2;
                float size = Insignia.Size * k;
                Ui.Place(stamp.rectTransform, Mathf.Round(at.x - size / 2f), Mathf.Round(at.y - size / 2f), size, size);
                stamp.color = Skin.Alpha(Color.white, Mathf.Clamp01(t * 4f));
                stamp.enabled = t > 0f && t < 1f;
                badge.enabled = t >= 1f;
            });
            motion.Sound(from + 0.3f, "sfx_yard_stamp", 0.8f, -0.6f);
            Halo(motion, at, 14f, from + 0.3f, Skin.Hex(Gloss.Command));
        }

        /// <summary>A ring opening from round a thing that has just landed, with a few sparks off its corners.</summary>
        void Halo(YardMotion motion, Vector2 at, float half, float from, Color ink)
        {
            var g = ShapeGraphic.Create(honours, "Halo");
            Ui.Place(g.rectTransform, 0, 0, Ui.RefW, Ui.RefH);
            motion.Add(from, 0.6f, t =>
            {
                g.Clear();
                if (t <= 0f || t >= 1f) return;
                float k = 1f - (1f - t) * (1f - t), r = Mathf.Round(half + 14f * k);
                var c = Skin.Alpha(ink, 0.9f * (1f - t));
                g.Rect(at.x - r, at.y - r, r * 2f, 2, c);
                g.Rect(at.x - r, at.y + r - 2, r * 2f, 2, c);
                g.Rect(at.x - r, at.y - r + 2, 2, r * 2f - 4, c);
                g.Rect(at.x + r - 2, at.y - r + 2, 2, r * 2f - 4, c);
                for (int i = 0; i < 12; i++)
                {
                    float turn = i * 0.5236f + 0.26f, d = half + 6f + (18f + i * 7 % 13) * k;
                    int px = i % 3 == 0 ? 4 : 2;
                    g.Rect(Mathf.Round(at.x + Mathf.Cos(turn) * d), Mathf.Round(at.y + Mathf.Sin(turn) * d), px, px, c);
                }
            });
        }
    }
}
