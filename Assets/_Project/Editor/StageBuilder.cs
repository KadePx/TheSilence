using System.IO;
using System.Linq;
using Silence.View;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Silence.Editor
{
    /// <summary>
    /// Builds what <see cref="PixelStage"/> loads: Resources/Stage/StageKit and one prefab per ship model, each a model
    /// with its paint, its moving parts found by name, and its exhaust. Safe to run again.
    /// </summary>
    public static class StageBuilder
    {
        const string Stage = "Assets/_Project/Art/Stage/";
        const string Out = Stage + "Resources/Stage/";

        /// <summary>Prefab name, model, paint, exhaust (amber or cyan), the bells (stern x, up, across, radius) and the plume length in bell radii.</summary>
        static readonly (string Name, string Model, string Paint, bool Amber, Vector4[] Bells, float Plume, float PerRadius)[] Ships =
        {
            ("drum", "fine_drum", "Painted_fine_drum", true, DrumBells, 7f, 3f),
            ("drum_low", "fine_drum_low", "Painted_fine_drum", true, DrumBells, 7f, 3f),
            ("crescent", "fine_crescent", "Painted_fine_crescent", false, CrescentBells, 9f, 3.8f),
            ("crescent_low", "fine_crescent_low", "Painted_fine_crescent", false, CrescentBells, 9f, 3.8f),
        };
        /// <summary>Terrain prefabs: name, model, paint (null: the plain rock paint), and how burnt (wrecks).</summary>
        static readonly (string Name, string Model, string Paint)[] Props =
        {
            ("rock_0", "stone_0", null), ("rock_1", "stone_1", null), ("rock_2", "stone_2", null),
            ("wreck_drum", "wreck_drum", "Painted_fine_drum"), ("wreck_crescent", "wreck_crescent", "Painted_fine_crescent"),
        };
        static Vector4[] DrumBells => new[] { new Vector4(3.82f, .74f, -.04f, .20f), new Vector4(3.84f, .36f, -.23f, .18f), new Vector4(3.84f, .39f, .21f, .18f), new Vector4(3.86f, -.13f, -.01f, .26f) };
        static Vector4[] CrescentBells => new[] { new Vector4(4.72f, 0, .03f, .20f), new Vector4(4.6f, 0, -.54f, .18f), new Vector4(4.6f, 0, .58f, .18f) };

        [MenuItem("Silence/Build Stage")]
        public static void Build()
        {
            Directory.CreateDirectory(Out);
            AssetDatabase.Refresh();
            var kit = AssetDatabase.LoadAssetAtPath<StageKit>(Out + "StageKit.asset");
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<StageKit>();
                AssetDatabase.CreateAsset(kit, Out + "StageKit.asset");
            }
            kit.Glow = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Stage + "InkGlow.asset");
            kit.Picture = Mat(Out + "StagePicture.mat", "Silence/StageUI");
            kit.Ghost = Mat(Out + "StageGhost.mat", "Silence/InkGlow");
            kit.Ghost.SetColor("_Color", new Color(.45f, .9f, 1f, .55f));
            kit.Ghost.SetFloat("_Rim", 0);
            EditorUtility.SetDirty(kit.Ghost);
            kit.Table = Mat(Out + "StageTable.mat", "Silence/StageTable");
            kit.RendererIndex = RendererIndex();
            EditorUtility.SetDirty(kit);

            var plume = AssetDatabase.LoadAssetAtPath<Mesh>(Stage + "Plume.asset");
            var amber = AssetDatabase.LoadAssetAtPath<Material>(Stage + "ExhaustAmber.mat");
            var cyan = AssetDatabase.LoadAssetAtPath<Material>(Stage + "ExhaustCyan.mat");
            foreach (var s in Ships)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(Stage + "Models/" + s.Model + ".fbx");
                var paint = AssetDatabase.LoadAssetAtPath<Material>(Stage + s.Paint + ".mat");
                if (model == null || paint == null) { Debug.LogWarning($"Stage: {s.Name} needs {s.Model}.fbx and {s.Paint}.mat"); continue; }
                var root = new GameObject(s.Name);
                var body = (GameObject)PrefabUtility.InstantiatePrefab(model);
                body.transform.SetParent(root.transform, false);
                foreach (var r in body.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = paint;
                var ship = root.AddComponent<StageShip>();
                ship.LengthPerRadius = s.PerRadius;
                var b = new Bounds();
                bool first = true;
                foreach (var r in body.GetComponentsInChildren<Renderer>())
                {
                    if (first) { b = r.bounds; first = false; }
                    else b.Encapsulate(r.bounds);
                }
                ship.Length = b.size.x;
                ship.Spin = body.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.StartsWith("mov_drum"));
                ship.Turrets = body.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("turret")).ToArray();
                foreach (var g in ship.Turrets) g.SetParent(root.transform, true);
                ship.Plumes = new Transform[s.Bells.Length];
                ship.PlumeScale = new Vector3[s.Bells.Length];
                for (int i = 0; i < s.Bells.Length; i++)
                {
                    var bell = s.Bells[i];
                    var go = new GameObject("Plume");
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = new Vector3(bell.x - bell.w * 1.2f, bell.y, bell.z); // it starts inside the bell
                    go.transform.localScale = new Vector3(bell.w * s.Plume, bell.w, bell.w);
                    go.AddComponent<MeshFilter>().sharedMesh = plume;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = s.Amber ? amber : cyan;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    ship.Plumes[i] = go.transform;
                    ship.PlumeScale[i] = go.transform.localScale;
                }
                PrefabUtility.SaveAsPrefabAsset(root, Out + s.Name + ".prefab");
                Object.DestroyImmediate(root);
            }
            BuildProps();
            AssetDatabase.SaveAssets();
            Debug.Log("Stage built: " + string.Join(", ", Ships.Select(s => s.Name).Concat(Props.Select(p => p.Name))));
        }

        static void BuildProps()
        {
            var rock = Mat(Stage + "Rock.mat", "Silence/InkHull");
            foreach (var p in Props)
            {
                string path = Stage + "Models/" + p.Model + ".fbx";
                if (AssetImporter.GetAtPath(path) is ModelImporter mi && mi.materialImportMode != ModelImporterMaterialImportMode.None)
                {
                    // as the refined ships are imported: our normals, tangents for a baked normal map, no materials
                    mi.importNormals = ModelImporterNormals.Import;
                    mi.importTangents = ModelImporterTangents.CalculateMikk;
                    mi.materialImportMode = ModelImporterMaterialImportMode.None;
                    mi.importAnimation = false;
                    mi.animationType = ModelImporterAnimationType.None;
                    mi.SaveAndReimport();
                }
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var paint = rock;
                if (p.Paint != null)
                {
                    var ship = AssetDatabase.LoadAssetAtPath<Material>(Stage + p.Paint + ".mat");
                    if (ship == null) { Debug.LogWarning($"Stage: {p.Name} needs {p.Paint}.mat"); continue; }
                    paint = AssetDatabase.LoadAssetAtPath<Material>(Stage + "Paint_" + p.Name + ".mat");
                    if (paint == null)
                    {
                        paint = new Material(ship);
                        AssetDatabase.CreateAsset(paint, Stage + "Paint_" + p.Name + ".mat");
                    }
                    paint.CopyPropertiesFromMaterial(ship);
                    paint.SetFloat("_Char", 1f);
                    EditorUtility.SetDirty(paint);
                }
                if (model == null) { Debug.LogWarning($"Stage: {p.Name} needs {p.Model}.fbx"); continue; }
                var root = new GameObject(p.Name);
                var body = (GameObject)PrefabUtility.InstantiatePrefab(model);
                body.transform.SetParent(root.transform, false);
                foreach (var r in body.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = paint;
                PrefabUtility.SaveAsPrefabAsset(root, Out + p.Name + ".prefab");
                Object.DestroyImmediate(root);
            }
        }

        static Material Mat(string path, string shader)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Where the stage's renderer (outlines, palette, glow) sits in the pipeline's list of renderers.</summary>
        static int RendererIndex()
        {
            var rd = AssetDatabase.LoadAssetAtPath<ScriptableObject>(Stage + "InkRenderer.asset");
            var so = new SerializedObject(GraphicsSettings.currentRenderPipeline);
            var list = so.FindProperty("m_RendererDataList");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == rd) return i;
            Debug.LogError("Stage: the stage renderer is not in the pipeline's list (run Silence > Ink Test > Build Scene once)");
            return 1;
        }
    }
}
