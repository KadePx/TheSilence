using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.View
{
    /// <summary>
    /// The badge a ship wears from Veteran II on, in its fleet's own metal: the Prime's gilt shield, the Concord's
    /// service plate, the Chorus's living seed. 24 px, the same mark wherever the ship's name is.
    /// </summary>
    public static class Insignia
    {
        public const float Size = 24f;

        /// <summary>The badge's art, or null below Veteran II. <paramref name="fleet"/> is a faction's prefix ("asc") or its whole name.</summary>
        public static string ArtOf(string fleet, int rank)
            => rank < 2 || string.IsNullOrEmpty(fleet) || fleet.Length < 3 ? null : $"insignia_{fleet.Substring(0, 3)}_{Mathf.Min(rank, Veterancy.MaxRank)}";

        /// <summary>Draw it at a whole multiple of its own size. Null when the ship has not earned one.</summary>
        public static Image Draw(Transform parent, string fleet, int rank, float x, float y, float scale = 1f)
        {
            string art = ArtOf(fleet, rank);
            var sprite = art == null ? null : ArtLibrary.Instance.Sprite(art);
            if (sprite == null) return null;
            var img = Ui.Img(parent, "Insignia", sprite, x, y, Size * scale, Size * scale);
            img.raycastTarget = false;
            return img;
        }

        /// <summary>A veteran's perks, a line each, for the badge's tooltip.</summary>
        public static string Perks(System.Collections.Generic.IEnumerable<string> ids)
            => string.Join("\n", ids.Select(id => $"{Veterancy.Perk(id).Name}: {Veterancy.Perk(id).Text}"));
    }
}
