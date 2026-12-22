using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Silence.View
{
    /// <summary>
    /// Flat coloured shapes drawn straight into the canvas: lines, rings and wedges for the gridless board.
    /// Points are in layout pixels from the top-left of the 1920x1080 root, y down, like <see cref="Ui.Box"/>.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ShapeGraphic : MaskableGraphic
    {
        // Flat shapes need only a point and a tint until the canvas requests the mesh.
        // A quad shares its diagonal endpoints while retaining the original triangle order.
        readonly List<(Vector2 point, Color32 tint)> verts = new List<(Vector2, Color32)>();
        readonly List<(int a, int b, int c)> triangles = new List<(int, int, int)>();

        // Marked dirty once per rebuild, not once per triangle: a redraw adds thousands.
        bool touched;

        void Touch()
        {
            if (touched) return;
            touched = true;
            SetVerticesDirty();
        }

        public void Clear()
        {
            verts.Clear();
            triangles.Clear();
            Touch();
        }

        public void Tri(Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            int start = verts.Count;
            Color32 tint = col;
            verts.Add((a, tint));
            verts.Add((b, tint));
            verts.Add((c, tint));
            triangles.Add((start, start + 1, start + 2));
            Touch();
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            Color32 tint = col;
            AddQuad(a, b, c, d, tint, tint, tint, tint);
        }

        /// <summary>A quad with a colour at each corner, for gradients such as light rising off an edge.</summary>
        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
            => AddQuad(a, b, c, d, ca, cb, cc, cd);

        void AddQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 ca, Color32 cb, Color32 cc, Color32 cd)
        {
            int start = verts.Count;
            verts.Add((a, ca));
            verts.Add((b, cb));
            verts.Add((c, cc));
            verts.Add((d, cd));
            triangles.Add((start, start + 1, start + 2));
            triangles.Add((start, start + 2, start + 3));
            Touch();
        }

        public void Rect(float x, float y, float w, float h, Color col)
            => Quad(new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h), col);

        public void Line(Vector2 a, Vector2 b, float width, Color col)
        {
            var d = b - a;
            if (d.sqrMagnitude < 0.0001f) return;
            var n = new Vector2(-d.y, d.x).normalized * (width / 2f);
            Quad(a + n, b + n, b - n, a - n, col);
        }

        public void Dashed(Vector2 a, Vector2 b, float width, Color col, float on = 10f, float off = 8f)
        {
            float len = (b - a).magnitude;
            if (len < 0.01f) return;
            var dir = (b - a) / len;
            for (float t = 0; t < len; t += on + off)
                Line(a + dir * t, a + dir * Mathf.Min(len, t + on), width, col);
        }

        protected override void OnEnable()
        {
            // a mark made while switched off never reached the canvas: start clean (enabling redraws everything anyway)
            touched = false;
            base.OnEnable();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            touched = false;
            vh.Clear();
            foreach (var v in verts)
                vh.AddVert(new Vector3(v.point.x, -v.point.y, 0), v.tint, Vector2.zero);
            foreach (var t in triangles) vh.AddTriangle(t.a, t.b, t.c);
        }

        public static ShapeGraphic Create(Transform parent, string name)
        {
            var rt = Ui.Box(parent, name, 0, 0, Ui.RefW, Ui.RefH);
            var g = rt.gameObject.AddComponent<ShapeGraphic>();
            g.raycastTarget = false;
            return g;
        }
    }
}
