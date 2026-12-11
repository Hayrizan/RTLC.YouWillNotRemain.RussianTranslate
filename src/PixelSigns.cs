using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RTLC.YouWillNotRemain.RussianTranslate
{
    internal sealed class PixelSigns
    {
        private static readonly string[] Exit =
        {
            "####. #...# #...# .###. ..##.",
            "#...# #...# #...# #...# .#.#.",
            "#...# #...# .#.#. #...# .#.#.",
            "####. ###.# ..#.. #...# .#.#.",
            "#...# #.#.# ..#.. #...# .#.#.",
            "#...# #.#.# .#.#. #...# .#.#.",
            "####. ###.# #...# .###. #####",
            "..... ..... ..... ..... #...#"
        };

        private static readonly string[] Stairs =
        {
            "...## ### ### ### #.# #..# #.#. .#..",
            "...## ##. #.. .#. ### #.## #.#. #.#.",
            "...## #.. #.. .#. #.# ##.# #### ###.",
            ".##.# ### ### .#. #.# #..# ...# #.#."
        };

        private const string StairsName = "hallway-sign-bg";
        private const int StairsSeam = 24;
        private const int StairsExtension = 14;
        private readonly HashSet<Texture2D> patched = new HashSet<Texture2D>();
        private Sprite originalStairs;
        private Sprite wideStairs;

        public void Apply(GameObject[] roots)
        {
            if ((SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) == 0)
                return;

            patched.RemoveWhere(texture => texture == null);
            foreach (var texture in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (texture.format != TextureFormat.RGBA32 || patched.Contains(texture))
                    continue;
                switch (texture.name)
                {
                    case "hallway-exit-highlighted" when texture.width == 126 && texture.height == 78:
                        CopyPatch(texture, Exit, 45, 5, new Color32(168, 148, 249, 255), Color.white);
                        break;
                    case "hallway-exit-nonhighlighted" when texture.width == 126 && texture.height == 78:
                        CopyPatch(texture, Exit, 45, 5, Color.black, Color.white);
                        break;
                    default:
                        continue;
                }
                patched.Add(texture);
            }

            foreach (var root in roots)
            foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                var sprite = renderer.sprite;
                if (sprite == null || sprite.name != StairsName || sprite.texture.name != StairsName ||
                    sprite.rect != new Rect(0, 0, 43, 14) || sprite.texture.format != TextureFormat.RGBA32)
                    continue;

                if (wideStairs == null)
                {
                    originalStairs = sprite;
                    wideStairs = CreateWideStairs(sprite);
                }
                renderer.sprite = wideStairs;
            }
        }

        private static Sprite CreateWideStairs(Sprite sprite)
        {
            var source = sprite.texture;
            var width = source.width + StairsExtension;
            var height = source.height;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = StairsName + "-ru",
                filterMode = source.filterMode,
                wrapMode = source.wrapMode
            };
            try
            {
                texture.Apply(false, true);
                // Insert pixels through an empty column to preserve the original frame and arrow.
                Graphics.CopyTexture(source, 0, 0, 0, 0, StairsSeam, height, texture, 0, 0, 0, 0);
                for (var x = StairsSeam; x < StairsSeam + StairsExtension; x++)
                    Graphics.CopyTexture(source, 0, 0, StairsSeam, 0, 1, height, texture, 0, 0, x, 0);
                Graphics.CopyTexture(source, 0, 0, StairsSeam, 0, source.width - StairsSeam, height,
                    texture, 0, 0, StairsSeam + StairsExtension, 0);
                CopyPatch(texture, Stairs, 2, 6, Color.white, Color.black);
                var pivot = new Vector2((sprite.pivot.x + StairsExtension * 0.5f) / width, sprite.pivot.y / height);
                var replacement = Sprite.Create(texture, new Rect(0, 0, width, height), pivot, sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                replacement.name = texture.name;
                return replacement;
            }
            catch
            {
                Object.Destroy(texture);
                throw;
            }
        }

        public void Dispose()
        {
            if (wideStairs == null)
                return;
            foreach (var renderer in Resources.FindObjectsOfTypeAll<SpriteRenderer>())
                if (renderer.sprite == wideStairs)
                    renderer.sprite = originalStairs;
            Object.Destroy(wideStairs.texture);
            Object.Destroy(wideStairs);
        }

        private static void CopyPatch(Texture2D destination, string[] bitmap, int x, int top, Color32 background, Color32 foreground)
        {
            var width = bitmap[0].Length;
            var height = bitmap.Length;
            var pixels = new Color32[width * height];
            for (var row = 0; row < height; row++)
                for (var column = 0; column < width; column++)
                    pixels[(height - 1 - row) * width + column] = bitmap[row][column] == '#' ? foreground : background;

            var patch = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                patch.SetPixels32(pixels);
                patch.Apply(false, true);
                Graphics.CopyTexture(patch, 0, 0, 0, 0, width, height, destination, 0, 0, x, destination.height - top - height);
            }
            finally
            {
                Object.Destroy(patch);
            }
        }
    }
}
