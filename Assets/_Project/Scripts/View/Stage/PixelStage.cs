using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Silence.View
{
    /// <summary>
    /// The battle's ships as 3D models drawn live as pixel art (Docs/PixelModelPlan.md). A flat camera that matches the
    /// battle screen's isometric view (turned 45 degrees, tilted 30) draws them small, through one palette with
    /// one-pixel outlines, into a picture that sits where the ship sprites were. It only shows what it is told; the
    /// screen still owns the battle.
    /// </summary>
    public sealed class PixelStage : MonoBehaviour
    {
        /// <summary>The layer the models live on, seen by the stage's camera and nothing else.</summary>
        public const int Layer = 31;
        /// <summary>The table's layer: its own camera draws it into a picture under the interface's rings and arcs.</summary>
        public const int TableLayer = 30;
        /// <summary>The ship art that has a model, and the model (a prefab in Resources/Stage).</summary>
        static readonly Dictionary<string, string> Models = new Dictionary<string, string>
        {
            ["con_longpromise"] = "drum", ["con_frigate"] = "drum_low", ["con_skiff"] = "drum_low",
            ["asc_battleship"] = "crescent", ["asc_cruiser"] = "crescent_low", ["asc_escort"] = "crescent_low", ["asc_blade"] = "crescent_low",
        };
        /// <summary>Terrain art and its models; a field with several of one kind takes them in turn.</summary>
        static readonly Dictionary<string, string[]> Props = new Dictionary<string, string[]>
        {
            ["iso_rock_a"] = new[] { "rock_0", "rock_1" }, ["iso_rock_b"] = new[] { "rock_2", "rock_1" },
            ["iso_wreck"] = new[] { "wreck_drum", "wreck_crescent" },
        };
        /// <summary>The faction palettes (FleetAndAssetPlan.md), the table and the interface: every colour the stage may use.</summary>
        const string Palette =
            "#06070a #14161c #2b2f3b #4f5668 #7c8499 #a9b0c0 #d3d8e2 #f4f6fa #4a3712 #8a6a24 #c89e40 #e8c870 #fff0b8 #1f6276 #3aa0bc #7fdcf2 #c8f6ff " +
            "#070b16 #121b33 #26375e #4f6898 #7f98c4 #7a6c50 #bfb08c #ebe0c6 #fffaf0 #3a1c0a #8a4a20 #d0864a #ffd09a #a0600c #ffc46a #fff6dc " +
            "#0d0a14 #1c1726 #2c2440 #3d3357 #514672 #6b5f8f #8e83ad #0f5c48 #1c9474 #44d8aa #98ffdc " +
            "#020a0d #04161c #08232b #0d313b #13424e #1c5765 #276e7e #3a8ea0 #5cdbff #b6f2ff #d9573f #ff7a5c #8cc47a #4fc95a";

        sealed class Entry
        {
            public StageShip Ship, Ghost;
            public Image Tint;
            public bool Enemy, Alive;
            public int Speed, MaxSpeed;
            public Vector3 World;
        }

        StageKit kit;
        Camera cam, tableCam;
        Light sun;
        RenderTexture picture, tablePicture;
        RawImage shown, tableShown;
        Transform world;
        Renderer table;
        readonly List<GameObject> props = new List<GameObject>();
        static Texture3D lut;
        readonly Dictionary<int, Entry> ships = new Dictionary<int, Entry>();
        readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        float pxPerUnit = 33f, hover;

        /// <summary>
        /// A stage for the battle screen, or null when the models are not built: the ships' picture goes in
        /// <paramref name="layer"/>, the table's just above <paramref name="floor"/>.
        /// </summary>
        public static PixelStage Create(Transform owner, RectTransform layer, Transform floor)
        {
            var kit = StageKit.Load();
            if (kit == null) return null;
            var s = new GameObject("Pixel stage").AddComponent<PixelStage>();
            s.transform.SetParent(owner, false);
            s.kit = kit;
            s.Build(layer, floor);
            return s;
        }

        Camera MakeCamera(string name, int layer, float depth, bool shadows)
        {
            var c = new GameObject(name).AddComponent<Camera>();
            c.transform.SetParent(transform, false);
            c.orthographic = true;
            c.cullingMask = 1 << layer;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Color.clear;
            c.nearClipPlane = 1f;
            c.farClipPlane = 400f;
            c.depth = depth;
            var data = c.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.SetRenderer(kit.RendererIndex);
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            data.volumeLayerMask = 1 << layer;
            data.renderShadows = shadows;
            return c;
        }

        static RawImage Picture(string name, Transform parent, Material m)
        {
            var r = new GameObject(name, typeof(RectTransform)).AddComponent<RawImage>();
            r.rectTransform.SetParent(parent, false);
            r.raycastTarget = false;
            r.material = m;
            r.rectTransform.anchorMin = r.rectTransform.anchorMax = new Vector2(0f, 1f);
            r.rectTransform.pivot = new Vector2(.5f, .5f);
            return r;
        }

        void Build(RectTransform layer, Transform floor)
        {
            world = new GameObject("World").transform;
            world.SetParent(transform, false);
            var main = Camera.main;
            if (main != null) main.cullingMask &= ~(1 << Layer | 1 << TableLayer);
            float depth = (main != null ? main.depth : 0f) - 1f;
            cam = MakeCamera("Stage camera", Layer, depth, true);
            if (kit.Table != null && floor != null)
            {
                tableCam = MakeCamera("Table camera", TableLayer, depth - 1f, false);
                tableShown = Picture("Table", floor.parent, kit.Picture);
                tableShown.transform.SetSiblingIndex(floor.GetSiblingIndex() + 1);
            }

            sun = new GameObject("Stage sun").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional;
            sun.cullingMask = 1 << Layer;
            sun.shadows = LightShadows.Soft;
            sun.shadowNormalBias = .3f;
            // from the upper left of the screen, a little behind the viewer
            sun.transform.rotation = Quaternion.Euler(52f, 170f, 0f);

            var vol = new GameObject("Stage glow").AddComponent<Volume>();
            vol.gameObject.layer = Layer;
            vol.transform.SetParent(transform, false);
            vol.isGlobal = true;
            vol.sharedProfile = kit.Glow;

            shown = Picture("Ships", layer, kit.Picture);
        }

        /// <summary>Whether the table is drawn here (then the screen draws only its soft light around it).</summary>
        public bool HasTable => tableCam != null;

        /// <summary>The table: its half size on the plane and the point its range rings circle (both in plane units).</summary>
        public void Table(Vector2 half, Vector2 rings)
        {
            if (tableCam == null) return;
            if (table == null)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "Table";
                q.layer = TableLayer;
                q.transform.SetParent(world, false);
                q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                table = q.GetComponent<Renderer>();
                table.sharedMaterial = new Material(kit.Table);
                table.shadowCastingMode = ShadowCastingMode.Off;
            }
            // a little larger than the table, for the edge line; the shader cuts the rest
            table.transform.localScale = new Vector3(half.y / 500f + 1f, half.x / 500f + 1f, 1f);
            table.sharedMaterial.SetVector("_Half", new Vector4(half.x / 1000f, half.y / 1000f));
            table.sharedMaterial.SetVector("_Centre", new Vector4(rings.x / 1000f, rings.y / 1000f));
        }

        /// <summary>Whether this terrain art has a model; the others stay sprites.</summary>
        public bool HasProp(string art) => !string.IsNullOrEmpty(art) && Props.TryGetValue(art, out var m) && Prefab(m[0]) != null;

        /// <summary>
        /// A rock or wreck at a point on the plane, as wide as its radius says. <paramref name="index"/> picks the model
        /// and turns it, so the same field always looks the same.
        /// </summary>
        public void Prop(int index, string art, Vector2 plane, int radius)
        {
            var names = Props[art];
            var prefab = Prefab(names[index % names.Length]) ?? Prefab(names[0]);
            var go = Instantiate(prefab, world);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            go.transform.SetPositionAndRotation(World(plane), Quaternion.Euler(0f, (index * 137 + radius) % 360, 0f));
            var b = new Bounds();
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            // rocks a little past their ring, as the drawn ones were; a wreck lies further out, as a dead ship's length would
            bool wreck = art == "iso_wreck";
            float wide = Mathf.Max(b.size.x, b.size.z), want = 2f * radius / 1000f * (wreck ? 1.6f : 1.15f);
            go.transform.localScale = Vector3.one * (want / Mathf.Max(.01f, wide));
            props.Add(go);
            if (wreck) return;
            // and a few smaller stones around it, so a field reads as rubble rather than single boulders
            uint h = (uint)(index * 2654435761u + 977u);
            int n = 2 + (int)(h % 3);
            for (int i = 0; i < n; i++)
            {
                h = h * 1664525u + 1013904223u;
                float a = (h >> 8) % 360 * Mathf.Deg2Rad, d = radius / 1000f * (1.05f + (h >> 20) % 50 / 100f);
                float s = want * (.22f + (h >> 4) % 24 / 100f);
                var stone = Instantiate(Prefab(Props[art][(i + 1) % Props[art].Length]) ?? prefab, world);
                foreach (var t in stone.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                stone.transform.SetPositionAndRotation(World(plane) + new Vector3(Mathf.Cos(a) * d, ((h >> 12) % 30 - 15) / 100f, Mathf.Sin(a) * d),
                    Quaternion.Euler((h >> 3) % 360, (h >> 7) % 360, 0f));
                stone.transform.localScale = Vector3.one * (s / Mathf.Max(.01f, wide));
                props.Add(stone);
            }
        }

        /// <summary>Whether this ship art has a model; the others stay sprites.</summary>
        public bool Has(string art) => !string.IsNullOrEmpty(art) && Models.TryGetValue(art, out var m) && Prefab(m) != null;

        GameObject Prefab(string model)
        {
            if (!prefabs.TryGetValue(model, out var p)) prefabs[model] = p = Resources.Load<GameObject>("Stage/" + model);
            return p;
        }

        public void Clear()
        {
            foreach (var e in ships.Values)
            {
                if (e.Ship != null) Destroy(e.Ship.gameObject);
                if (e.Ghost != null) Destroy(e.Ghost.gameObject);
            }
            ships.Clear();
            foreach (var p in props)
                if (p != null) Destroy(p);
            props.Clear();
        }

        StageShip Spawn(string art, bool ghost)
        {
            var go = Instantiate(Prefab(Models[art]), world);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            var s = go.GetComponent<StageShip>();
            if (!ghost) return s;
            foreach (var p in s.Plumes) p.gameObject.SetActive(false);
            if (s.Held != null) s.Held.gameObject.SetActive(false);
            // the ship's own paint, pale cyan and with every other pixel gone: the old pixel-art way of drawing glass
            var block = new MaterialPropertyBlock();
            block.SetFloat("_Ghost", 1f);
            block.SetFloat("_Dissolve", .5f);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.SetPropertyBlock(block);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            s.enabled = false;
            return s;
        }

        /// <summary>
        /// A ship as the battle screen shows it: on the plane (thousandths of a span), facing a heading (degrees), at a
        /// size from its radius; <paramref name="tint"/> is the sprite whose colour carries hits and fading.
        /// </summary>
        public void Ship(int id, string art, bool alive, Vector2 plane, int heading, int speed, int maxSpeed, bool enemy, int radius, Image tint)
        {
            if (!ships.TryGetValue(id, out var e))
            {
                ships[id] = e = new Entry { Ship = Spawn(art, false), Ghost = Spawn(art, true) };
                float k = radius * e.Ship.LengthPerRadius / 1000f / Mathf.Max(.01f, e.Ship.Length);
                e.Ship.transform.localScale = e.Ghost.transform.localScale = Vector3.one * k;
            }
            e.Alive = alive;
            e.Enemy = enemy;
            e.Speed = speed;
            e.MaxSpeed = maxSpeed;
            e.Tint = tint;
            e.Ship.gameObject.SetActive(alive || tint.color.a < 1f);
            e.World = World(plane);
            e.Ship.transform.SetPositionAndRotation(e.World + Vector3.up * hover, Facing(heading));
        }

        /// <summary>Where a ship of yours ends its turn: a pale copy there, or none.</summary>
        public void Ghost(int id, bool show, Vector2 plane, int heading)
        {
            if (!ships.TryGetValue(id, out var e)) return;
            e.Ghost.gameObject.SetActive(show);
            if (show) e.Ghost.transform.SetPositionAndRotation(World(plane) + Vector3.up * hover, Facing(heading));
        }

        /// <summary>A point on the plane in the stage's world: one unit is a thousand, x and y swapped so the view matches the screen's.</summary>
        static Vector3 World(Vector2 plane) => new Vector3(plane.y / 1000f, 0f, plane.x / 1000f);

        /// <summary>A heading on the plane as a model's turn (models point along -X).</summary>
        static Quaternion Facing(int heading)
        {
            float a = heading * Mathf.Deg2Rad;
            return Quaternion.LookRotation(new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a))) * Quaternion.Euler(0f, 90f, 0f);
        }

        /// <summary>
        /// The screen's view: the point on the plane under the middle of the screen, the plane's scale (layout pixels per
        /// thousand along a diagonal, the screen's U times 1100), and how high models float, in layout pixels.
        /// </summary>
        public void View(Vector2 centre, float u, float hoverPixels)
        {
            pxPerUnit = 1100f * u;
            hover = hoverPixels / (Mathf.Cos(30f * Mathf.Deg2Rad) * pxPerUnit);
            int scale = Ui.PixelScale;
            // one art pixel is this many screen pixels: 960x540 at 1080p, the same detail at 1440p and 4K
            int k = Mathf.Max(1, Mathf.RoundToInt(Screen.height / 540f));
            int w = 2 * Mathf.CeilToInt(Screen.width / (2f * k)) + 2, h = 2 * Mathf.CeilToInt(Screen.height / (2f * k)) + 2;
            Target(ref picture, cam, shown, w, h);
            if (tableCam != null) Target(ref tablePicture, tableCam, tableShown, w, h);
            // layout pixels per world unit on screen, and the camera's height in world units
            float layoutH = h * k / (float)scale;
            cam.orthographicSize = layoutH / 2f / pxPerUnit;
            if (tableCam != null) tableCam.orthographicSize = cam.orthographicSize;
            var rot = Quaternion.Euler(30f, 225f, 0f);
            var at = World(centre);
            // move only by whole art pixels; the picture moves back by what is left, so the ships stay on their bases
            float texel = cam.orthographicSize * 2f / h;
            Vector3 right = rot * Vector3.right, up = rot * Vector3.up;
            float a = Vector3.Dot(at, right), b = Vector3.Dot(at, up);
            float ra = Mathf.Round(a / texel) * texel - a, rb = Mathf.Round(b / texel) * texel - b;
            cam.transform.SetPositionAndRotation(at + right * ra + up * rb - rot * Vector3.forward * 45f, rot);   // near enough for the shadows (they reach 50)
            if (tableCam != null) tableCam.transform.SetPositionAndRotation(cam.transform.position, rot);
            float lw = w * k / (float)scale;
            foreach (var r in new[] { shown, tableShown })
            {
                if (r == null) continue;
                r.rectTransform.sizeDelta = new Vector2(lw, layoutH);
                r.rectTransform.anchoredPosition = new Vector2(Ui.RefW / 2f + ra * pxPerUnit, -Ui.RefH / 2f + rb * pxPerUnit);
            }
            shown.transform.SetAsLastSibling();
        }

        static void Target(ref RenderTexture rt, Camera c, RawImage show, int w, int h)
        {
            if (rt != null && rt.width == w && rt.height == h) return;
            if (rt != null) rt.Release();
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { filterMode = FilterMode.Point, name = c.name };
            c.targetTexture = rt;
            show.texture = rt;
        }

        void LateUpdate()
        {
            Shader.SetGlobalFloat("_InkOn", 0f);
            Shader.SetGlobalFloat("_InkPixel", 1f);
            Shader.SetGlobalFloat("_InkClock", Time.time);
            Shader.SetGlobalFloat("_InkWeight", 1f);
            Shader.SetGlobalFloat("_InkLift", .4f);
            Shader.SetGlobalVector("_InkSun", -sun.transform.forward);
            if (lut == null) lut = MakeLut();
            Shader.SetGlobalTexture("_InkLut", lut);
            foreach (var e in ships.Values)
            {
                if (e.Tint != null) e.Ship.Tint(e.Tint.color);
                Vector3? aim = null;
                float best = float.MaxValue;
                foreach (var o in ships.Values)
                {
                    if (o.Enemy == e.Enemy || !o.Alive) continue;
                    float d = (o.World - e.World).sqrMagnitude;
                    if (d < best) { best = d; aim = o.World + Vector3.up * hover; }
                }
                e.Ship.Animate(Time.time, e.Speed, e.MaxSpeed, aim);
            }
        }

        void OnDestroy()
        {
            if (picture != null) picture.Release();
            if (tablePicture != null) tablePicture.Release();
            if (tableShown != null) Destroy(tableShown.gameObject);
            if (table != null) Destroy(table.sharedMaterial);
        }

        /// <summary>For every colour, the nearest one in the palette, in a perceptual space, hue weighted over lightness.</summary>
        static Texture3D MakeLut()
        {
            var hex = Palette.Split(' ');
            var pal = new Vector3[hex.Length];
            var cols32 = new Color32[hex.Length];
            for (int i = 0; i < hex.Length; i++)
            {
                ColorUtility.TryParseHtmlString(hex[i], out var c);
                pal[i] = Lab(c.r, c.g, c.b);
                cols32[i] = c;
            }
            const int n = 32;
            var cols = new Color32[n * n * n];
            for (int z = 0; z < n; z++)
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        var q = Lab(x / (n - 1f), y / (n - 1f), z / (n - 1f));
                        int best = 0;
                        float d = float.MaxValue;
                        for (int i = 0; i < pal.Length; i++)
                        {
                            var e = pal[i] - q;
                            float k = e.x * e.x + 3f * (e.y * e.y + e.z * e.z);
                            if (k < d) { d = k; best = i; }
                        }
                        cols[x + y * n + z * n * n] = cols32[best];
                    }
            var t = new Texture3D(n, n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Palette" };
            t.SetPixels32(cols);
            t.Apply();
            return t;
        }

        /// <summary>sRGB to OKLab.</summary>
        static Vector3 Lab(float r, float g, float b)
        {
            float L(float c) => c <= .04045f ? c / 12.92f : Mathf.Pow((c + .055f) / 1.055f, 2.4f);
            r = L(r); g = L(g); b = L(b);
            float l = Mathf.Pow(.4122f * r + .5363f * g + .0514f * b, 1 / 3f), m = Mathf.Pow(.2119f * r + .6807f * g + .1074f * b, 1 / 3f), s = Mathf.Pow(.0883f * r + .2817f * g + .63f * b, 1 / 3f);
            return new Vector3(.2105f * l + .7936f * m - .0041f * s, 1.978f * l - 2.4286f * m + .4506f * s, .0259f * l + .7828f * m - .8087f * s);
        }
    }
}
