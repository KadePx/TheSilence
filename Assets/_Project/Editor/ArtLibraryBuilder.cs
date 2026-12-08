using System.Collections.Generic;
using System.IO;
using System.Linq;
using Silence.Data;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Silence.Editor
{
    /// <summary>
    /// Builds Resources/ArtLibrary.asset from the Art, Fonts and Audio folders, and bakes the TextMeshPro
    /// font assets from the TTF files (static atlases, so playing the game never dirties them).
    /// </summary>
    public static class ArtLibraryBuilder
    {
        const string LibraryPath = "Assets/_Project/Resources/ArtLibrary.asset";
        const string FontDir = "Assets/_Project/Fonts";
        const string Charset = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~°·×–—’“”•…";

        [MenuItem("Silence/Rebuild Art Library")]
        public static void Rebuild()
        {
            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>(LibraryPath);
            if (lib == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LibraryPath));
                lib = ScriptableObject.CreateInstance<ArtLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }

            lib.Sprites = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/_Project/Art" })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p)
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<Sprite>()).ToList();

            lib.Clips = Directory.Exists("Assets/_Project/Audio")
                ? AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/_Project/Audio" })
                    .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
                    .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToList()
                : new List<AudioClip>();

            lib.Fonts = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { FontDir })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>).ToList();

            lib.Reindex();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ArtLibrary] {lib.Sprites.Count} sprites, {lib.Fonts.Count} fonts, {lib.Clips.Count} clips");
        }

        /// <summary>Native glyph size of a pixel font, or 0 for a smooth font.</summary>
        public static int PixelSize(string path)
        {
            if (!path.Contains("/Fonts/Pixel/")) return 0;
            string n = Path.GetFileNameWithoutExtension(path);
            return n.Contains("Logo") ? 32 : n.Contains("Label") ? 12 : 16;
        }

        [MenuItem("Silence/Bake Fonts")]
        public static void BakeFonts()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Font", new[] { FontDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                // Pixel fonts (Fonts/Pixel) are baked as 1-bit bitmaps at their native size and drawn only at
                // whole multiples of it; everything else is a smooth SDF font.
                int px = PixelSize(path);
                string outPath = Path.ChangeExtension(path, null) + (px > 0 ? " PX.asset" : " SDF.asset");
                if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outPath) != null) continue;

                var font = AssetDatabase.LoadAssetAtPath<Font>(path);
                var fa = px > 0
                    ? TMP_FontAsset.CreateFontAsset(font, px, 2, GlyphRenderMode.RASTER, 512, 512, AtlasPopulationMode.Dynamic)
                    : TMP_FontAsset.CreateFontAsset(font, 72, 7, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
                fa.name = Path.GetFileNameWithoutExtension(outPath);
                fa.TryAddCharacters(Charset, out string missing);
                fa.atlasPopulationMode = AtlasPopulationMode.Static;
                if (px > 0) fa.atlasTexture.filterMode = FilterMode.Point;
                AssetDatabase.CreateAsset(fa, outPath);
                fa.material.name = fa.name + " Material";
                fa.atlasTexture.name = fa.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
                AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
                EditorUtility.SetDirty(fa);
                Debug.Log($"[Fonts] baked {outPath}" + (string.IsNullOrEmpty(missing) ? "" : $" (missing: {missing})"));
            }
            BakeSmoothTwins();
            AssetDatabase.SaveAssets();
            Rebuild();
        }

        /// <summary>
        /// Give the twin the bitmap font's spacing exactly (advances, bearings, line metrics, times <paramref name="k"/>),
        /// so a label lays out the same whichever of the two draws it.
        /// </summary>
        static void MatchMetrics(TMP_FontAsset twin, TMP_FontAsset px, float k)
        {
            if (px == null) return;
            var f = px.faceInfo;
            var t = twin.faceInfo;
            t.lineHeight = f.lineHeight * k; t.ascentLine = f.ascentLine * k; t.descentLine = f.descentLine * k;
            t.capLine = f.capLine * k; t.meanLine = f.meanLine * k; t.baseline = f.baseline * k;
            t.underlineOffset = f.underlineOffset * k; t.underlineThickness = f.underlineThickness * k;
            t.superscriptOffset = f.superscriptOffset * k; t.subscriptOffset = f.subscriptOffset * k;
            t.tabWidth = f.tabWidth * k;
            twin.faceInfo = t;
            foreach (var ch in twin.characterTable)
            {
                if (!px.characterLookupTable.TryGetValue(ch.unicode, out var pc) || pc.glyph == null || ch.glyph == null) continue;
                var m = ch.glyph.metrics;
                var pm = pc.glyph.metrics;
                // keep the outline's own size; take the bitmap's placement and advance
                float cx = pm.horizontalBearingX + pm.width / 2f, cy = pm.horizontalBearingY - pm.height / 2f;
                ch.glyph.metrics = new UnityEngine.TextCore.GlyphMetrics(m.width, m.height, cx * k - m.width / 2f, cy * k + m.height / 2f, pm.horizontalAdvance * k);
            }
        }

        /// <summary>
        /// A smooth (SDF) twin of every pixel font, "<name> PXS": the same square pixels as outlines, drawn when the
        /// layout is scaled by a fraction (1.33 at 1440p), where the bitmap would come out with uneven rows.
        /// </summary>
        static void BakeSmoothTwins()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Font", new[] { FontDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                int px = PixelSize(path);
                if (px <= 0) continue;
                string outPath = Path.ChangeExtension(path, null) + " PXS.asset";
                if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outPath) != null) continue;
                var font = AssetDatabase.LoadAssetAtPath<Font>(path);
                var fa = TMP_FontAsset.CreateFontAsset(font, px * 4, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
                fa.name = Path.GetFileNameWithoutExtension(outPath);
                fa.TryAddCharacters(Charset, out string missing);
                fa.atlasPopulationMode = AtlasPopulationMode.Static;
                MatchMetrics(fa, AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Path.ChangeExtension(path, null) + " PX.asset"), 4f);
                AssetDatabase.CreateAsset(fa, outPath);
                fa.material.name = fa.name + " Material";
                fa.atlasTexture.name = fa.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
                AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
                EditorUtility.SetDirty(fa);
                Debug.Log($"[Fonts] baked {outPath}" + (string.IsNullOrEmpty(missing) ? "" : $" (missing: {missing})"));
            }
        }
    }
}
