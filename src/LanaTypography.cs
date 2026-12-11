using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace RTLC.YouWillNotRemain.RussianTranslate
{
    internal sealed class LanaTypography : IDisposable
    {
        private const string Capitals = "HOXEAM";
        private const string Lowercase = "oaenx";
        private const string AdvanceSample = Capitals + "honaxewiz";
        private const int PointSize = 88;
        private const int Padding = 8;
        private const int AtlasSize = 1024;
        private const uint Ellipsis = 0x2026;
        private const string ThoughtsFont = "thoughts - Apple ][ SDF";
        private const GlyphRenderMode RenderMode = GlyphRenderMode.SDFAA;
        private readonly Texture2D atlas;
        private readonly FaceInfo face;
        private readonly Dictionary<uint, Glyph> glyphs;
        private readonly Dictionary<char, uint> glyphIndices;
        private readonly Dictionary<TMP_FontAsset, TMP_FontAsset> profiles = new Dictionary<TMP_FontAsset, TMP_FontAsset>();
        private readonly Dictionary<TMP_FontAsset, TMP_Character> originalEllipses = new Dictionary<TMP_FontAsset, TMP_Character>();

        private delegate bool PackGlyphs(List<uint> indices, int padding, GlyphPackingMode packing,
            List<GlyphRect> free, List<GlyphRect> used, GlyphRenderMode mode, Texture2D texture, out Glyph[] glyphs);

        public LanaTypography(string path, IEnumerable<string> translations)
        {
            var translated = translations.SelectMany(line => line).Where(ch => !char.IsControl(ch));
            var characters = translated.Concat(translated.Select(char.ToUpperInvariant)).Concat(AdvanceSample).Append((char)Ellipsis).Distinct();
            FontEngine.InitializeFontEngine();
            var result = FontEngine.LoadFontFace(File.ReadAllBytes(path), PointSize);
            if (result != FontEngineError.Success)
                throw new InvalidDataException($"TextCore could not load LanaPixel: {result}.");
            face = FontEngine.GetFaceInfo();
            glyphIndices = new Dictionary<char, uint>();
            foreach (var ch in characters)
            {
                if (!FontEngine.TryGetGlyphIndex(ch, out var index))
                    throw new InvalidDataException($"LanaPixel is missing U+{(int)ch:X4}.");
                glyphIndices.Add(ch, index);
            }

            // Unity 2020 exposes font loading publicly, but atlas packing is internal.
            var pack = AccessTools.MethodDelegate<PackGlyphs>(AccessTools.DeclaredMethod(typeof(FontEngine), "TryAddGlyphsToTexture",
                new[] { typeof(List<uint>), typeof(int), typeof(GlyphPackingMode), typeof(List<GlyphRect>),
                    typeof(List<GlyphRect>), typeof(GlyphRenderMode), typeof(Texture2D), typeof(Glyph[]).MakeByRefType() }));
            var indices = glyphIndices.Values.Distinct().ToList();
            atlas = new Texture2D(AtlasSize, AtlasSize, TextureFormat.Alpha8, false)
            {
                name = "RTLC LanaPixel Atlas",
                wrapMode = TextureWrapMode.Clamp
            };
            var free = new List<GlyphRect> { new GlyphRect(0, 0, AtlasSize - 1, AtlasSize - 1) };
            try
            {
                if (!pack(indices, Padding, GlyphPackingMode.BestShortSideFit, free, new List<GlyphRect>(), RenderMode, atlas, out var packed))
                    throw new InvalidDataException("The LanaPixel glyphs did not fit in their atlas.");
                glyphs = packed.TakeWhile(glyph => glyph != null).ToDictionary(glyph => glyph.index);
                if (glyphs.Count != indices.Count)
                    throw new InvalidDataException("TextCore did not pack every LanaPixel glyph.");
            }
            catch
            {
                Object.Destroy(atlas);
                throw;
            }
        }

        public string Family => face.familyName;

        public void Apply(TMP_Text label)
        {
            var original = label == null ? null : label.font;
            if (original == null)
                return;
            if (!profiles.TryGetValue(original, out var fitted))
            {
                fitted = CreateProfile(original);
                profiles.Add(original, fitted);
            }
            var fallbacks = original.fallbackFontAssetTable ?? new List<TMP_FontAsset>();
            if (!fallbacks.Contains(fitted))
            {
                fallbacks.Insert(0, fitted);
                original.fallbackFontAssetTable = fallbacks;
            }

            // The Apple font has an incorrect ellipsis that takes priority over fallbacks.
            if (original.name == ThoughtsFont && original.characterLookupTable.TryGetValue(Ellipsis, out var existing) && existing.textAsset == original)
            {
                originalEllipses[original] = existing;
                original.characterLookupTable[Ellipsis] = fitted.characterLookupTable[Ellipsis];
            }
        }

        private TMP_FontAsset CreateProfile(TMP_FontAsset original)
        {
            var fitted = ScriptableObject.CreateInstance<TMP_FontAsset>();
            fitted.name = $"RTLC LanaPixel for {original.name}";
            AccessTools.FieldRefAccess<TMP_FontAsset, string>(fitted, "m_Version") = "1.1.0";
            AccessTools.FieldRefAccess<TMP_FontAsset, int>(fitted, "m_AtlasWidth") = AtlasSize;
            AccessTools.FieldRefAccess<TMP_FontAsset, int>(fitted, "m_AtlasHeight") = AtlasSize;
            AccessTools.FieldRefAccess<TMP_FontAsset, int>(fitted, "m_AtlasPadding") = Padding;
            AccessTools.FieldRefAccess<TMP_FontAsset, GlyphRenderMode>(fitted, "m_AtlasRenderMode") = RenderMode;
            fitted.atlasPopulationMode = AtlasPopulationMode.Static;
            fitted.atlasTextures = new[] { atlas };
            fitted.material = new Material(original.material) { name = fitted.name + " Material", mainTexture = atlas };
            fitted.material.SetFloat(ShaderUtilities.ID_TextureWidth, AtlasSize);
            fitted.material.SetFloat(ShaderUtilities.ID_TextureHeight, AtlasSize);
            fitted.material.SetFloat(ShaderUtilities.ID_GradientScale, Padding + 1);
            fitted.normalSpacingOffset = original.normalSpacingOffset;

            var source = original.faceInfo;
            var lana = face;
            var sourceUnit = source.scale / source.pointSize;
            var originals = original.characterLookupTable;
            var originalCaps = Measure(Capitals, ch => originals.TryGetValue(ch, out var entry) ? entry.glyph.metrics.horizontalBearingY : 0f);
            var targetCap = MedianOr(originalCaps, source.capLine);
            var lanaCap = MedianOr(Measure(Capitals, ch => glyphs[glyphIndices[ch]].metrics.horizontalBearingY), lana.capLine);
            var heightScale = lanaCap > 0 && targetCap > 0 ? targetCap * sourceUnit * lana.pointSize / lanaCap : lana.scale;
            var toLanaUnits = sourceUnit * lana.pointSize / heightScale;
            var xHeight = MedianOr(Measure(Lowercase, ch => glyphs[glyphIndices[ch]].metrics.horizontalBearingY), lana.meanLine);
            var targetXHeight = MedianOr(Measure(Lowercase, ch => originals.TryGetValue(ch, out var entry) ? entry.glyph.metrics.horizontalBearingY : 0f), source.meanLine);
            var rise = xHeight > 0 && targetXHeight > 0 ? targetXHeight * toLanaUnits - xHeight : 0f;
            var originalWidths = Measure(AdvanceSample, ch => originals.TryGetValue(ch, out var entry) ? entry.glyph.metrics.horizontalAdvance : 0f);
            var lanaWidths = Measure(AdvanceSample, ch => glyphs[glyphIndices[ch]].metrics.horizontalAdvance);
            var cell = MedianOr(originalWidths, source.pointSize * 0.6f) * toLanaUnits;
            var mono = originalWidths.Length > 1 && Mathf.Approximately(originalWidths[0], originalWidths[originalWidths.Length - 1]);
            var widthScale = mono ? 1f : Mathf.Clamp(cell / MedianOr(lanaWidths, lana.pointSize * 0.5f), 0.75f, 1.4f);

            var fittedGlyphs = new Dictionary<uint, Glyph>();
            foreach (var entry in glyphs)
            {
                var glyph = new Glyph(entry.Value);
                var metrics = glyph.metrics;
                var x = mono && metrics.width > cell ? cell / metrics.width : widthScale;
                var advance = mono ? cell : metrics.horizontalAdvance * x;
                var bearing = metrics.horizontalBearingX * x;
                if (mono)
                    bearing += (cell - metrics.horizontalAdvance * x) * 0.5f;
                var shift = Mathf.Abs(metrics.horizontalBearingY - xHeight) < 0.5f ? rise : 0f;
                glyph.metrics = new GlyphMetrics(metrics.width * x, metrics.height + shift, bearing,
                    metrics.horizontalBearingY + shift, advance);
                fittedGlyphs.Add(entry.Key, glyph);
                fitted.glyphTable.Add(glyph);
            }
            foreach (var entry in glyphIndices)
                fitted.characterTable.Add(new TMP_Character(entry.Key, fitted, fittedGlyphs[entry.Value]));

            lana.scale = heightScale;
            lana.baseline = source.baseline * toLanaUnits / heightScale;
            lana.ascentLine = source.ascentLine * toLanaUnits;
            lana.descentLine = source.descentLine * toLanaUnits;
            lana.capLine = source.capLine * toLanaUnits;
            lana.meanLine = source.meanLine * toLanaUnits;
            lana.lineHeight = source.lineHeight * toLanaUnits;
            fitted.faceInfo = lana;
            fitted.ReadFontAssetDefinition();
            return fitted;
        }

        private static float[] Measure(string sample, Func<char, float> value)
        {
            return sample.Select(value).Where(n => n > 0).OrderBy(n => n).ToArray();
        }

        private static float MedianOr(float[] sorted, float fallback)
        {
            return sorted.Length == 0 ? fallback : (sorted[sorted.Length / 2] + sorted[(sorted.Length - 1) / 2]) * 0.5f;
        }

        public void Dispose()
        {
            foreach (var profile in profiles)
            {
                if (profile.Key != null)
                {
                    if (originalEllipses.TryGetValue(profile.Key, out var previous) &&
                        profile.Key.characterLookupTable.TryGetValue(Ellipsis, out var current) && current.textAsset == profile.Value)
                        profile.Key.characterLookupTable[Ellipsis] = previous;
                    profile.Key.fallbackFontAssetTable?.Remove(profile.Value);
                }
                Object.Destroy(profile.Value.material);
                Object.Destroy(profile.Value);
            }
            profiles.Clear();
            originalEllipses.Clear();
            Object.Destroy(atlas);
        }
    }
}
