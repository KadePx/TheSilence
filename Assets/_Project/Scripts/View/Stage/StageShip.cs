using UnityEngine;

namespace Silence.View
{
    /// <summary>
    /// One ship model on the stage, set up by Silence > Build Stage: what turns, what glows and where its engines burn.
    /// Models point their bow along -X, as they come out of Blender.
    /// </summary>
    public sealed class StageShip : MonoBehaviour
    {
        /// <summary>The model's length along its keel, in its own units (the stage scales it to the ship's size).</summary>
        public float Length = 1f;
        /// <summary>Concord ships are drawn shorter for their size than Ascendancy ones, as their sprites were.</summary>
        public float LengthPerRadius = 2.6f;
        public Transform[] Turrets = new Transform[0];
        /// <summary>A part that turns about the keel (the Drum's ring).</summary>
        public Transform Spin;
        /// <summary>The light a Chorus ship holds between its prongs.</summary>
        public Renderer Held;
        public Transform[] Plumes = new Transform[0];
        public Vector3[] PlumeScale = new Vector3[0];

        Renderer[] hull;
        MaterialPropertyBlock block;
        float flash = -1f, dissolve = -1f;

        Renderer[] Hull()
        {
            if (hull != null) return hull;
            var all = GetComponentsInChildren<Renderer>(true);
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in all)
                if (r != Held && System.Array.IndexOf(Plumes, r.transform) < 0) list.Add(r);
            return hull = list.ToArray();
        }

        /// <summary>Exhaust as long as the ship is fast (0 at rest), the ring turning, turrets on a point in the world.</summary>
        public void Animate(float time, int speed, int maxSpeed, Vector3? aim)
        {
            if (Spin != null) Spin.localRotation = Quaternion.Euler(time * 14f, 0f, 0f);
            float burn = speed <= 0 ? 0f : 0.35f + 0.65f * speed / Mathf.Max(1f, maxSpeed);
            for (int i = 0; i < Plumes.Length; i++)
            {
                Plumes[i].gameObject.SetActive(burn > 0f);
                var s = PlumeScale[i];
                Plumes[i].localScale = new Vector3(s.x * burn, s.y, s.z);
            }
            if (aim == null) return;
            foreach (var g in Turrets)
            {
                var local = transform.InverseTransformPoint(aim.Value) - g.localPosition;
                g.localRotation = Quaternion.Euler(0f, Mathf.Atan2(local.z, -local.x) * Mathf.Rad2Deg, 0f);
            }
        }

        /// <summary>Hit (red, 0 to 1) and gone (0 whole, 1 gone, in whole pixels), from the tint the battle screen gives the ship.</summary>
        public void Tint(Color c)
        {
            float f = Mathf.Clamp01(1f - c.g), d = Mathf.Clamp01(1f - c.a);
            if (Mathf.Approximately(f, flash) && Mathf.Approximately(d, dissolve)) return;
            flash = f;
            dissolve = d;
            block ??= new MaterialPropertyBlock();
            foreach (var r in Hull())
            {
                r.GetPropertyBlock(block);
                block.SetFloat("_Flash", f);
                block.SetFloat("_Dissolve", d);
                r.SetPropertyBlock(block);
            }
        }
    }
}
