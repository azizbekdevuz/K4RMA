using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace KarmaPrototype.EditorTools
{
    // Match the painted armour and fabric of each drawing to its own Idle.
    // Works on the imported texture so every renderer, including cut-out
    // equipment and afterimages, samples the same colours.
    sealed class KarmaSwordBodyPaletteImport : AssetPostprocessor
    {
        const string Root = "Assets/Arts/SwordWave/";
        static readonly Dictionary<string, (DateTime stamp, Swatches palette)> references = new();

        string SwordForm()
        {
            // The final aerial cast is stored with its Resources binding.
            if (assetPath == Root + "Resources/SwordWave/WaveFinal/SW05.png") return "WaveFinal";
            if (!assetPath.StartsWith(Root, StringComparison.Ordinal)) return null;
            string directory = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            if (directory.Length <= Root.Length || directory.IndexOf('/', Root.Length) >= 0) return null;
            string form = directory.Substring(Root.Length);
            return form is "Wave" or "WaveRise" or "WaveWard" or "WaveFinal" ? form : null;
        }

        static string ReferencePath(string form, string motion)
        {
            if (form == null || motion is "FinalDefeat" or "GroundShieldInside" or "Wave_SW02_Transitions") return null;
            return "Assets/Arts/Reference/" + form + "_Idle.png";
        }

        public override uint GetVersion() => 5;

        static bool IsAttackSheet(string motion) => motion is "BasicDowncut" or "RangedFootwork" or "SW01Cast"
            or "CastDowncut" or "SW02Downcut" or "CastWindup" or "GroundLift" or "GroundReverse"
            or "GroundPlunge" or "ShieldRaise" or "SW05";

        void OnPreprocessTexture()
        {
            string form = SwordForm();
            if (form == null) return;
            string motion = Path.GetFileNameWithoutExtension(assetPath);
            string path = ReferencePath(form, motion);
            if (path != null) context.DependsOnSourceAsset(path);
            // The thin steel highlight falls below one pixel at the gameplay camera scale.
            if (motion is "Idle" or "Move" or "Backstep" or "Guard" or "Windup" or "FollowThrough" || IsAttackSheet(motion))
            {
                var importer = (TextureImporter)assetImporter;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
            }
        }

        void OnPostprocessTexture(Texture2D texture)
        {
            string form = SwordForm();
            string motion = Path.GetFileNameWithoutExtension(assetPath);
            string path = ReferencePath(form, motion);
            if (path == null) return;
            GradeTexture(texture, (TextureImporter)assetImporter, motion, path);
        }

        internal static void GradeTexture(Texture2D texture, TextureImporter importer, string motion, string referencePath)
        {
            var pixels = texture.GetPixels32();
            var target = ReferenceSwatches(referencePath);
            // These sheets carry a hilt only. Their steel is a separate sprite.
            bool paintedBlade = motion is not ("BasicDowncut" or "CastDowncut" or "SW02Downcut"
                or "CastWindup" or "GroundLift" or "GroundReverse" or "GroundPlunge");
            if (importer.spriteImportMode == SpriteImportMode.Single)
                GradeFrame(pixels, texture.width, new RectInt(0, 0, texture.width, texture.height), target, paintedBlade);
            else
            {
                var factory = new SpriteDataProviderFactories();
                factory.Init();
                var data = factory.GetSpriteEditorDataProviderFromObject(importer);
                data.InitSpriteEditorDataProvider();
                importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                var sprites = data.GetSpriteRects();
                var regions = new RectInt[sprites.Length];
                var bodyRegions = new List<RectInt>(sprites.Length);
                for (int i = 0; i < sprites.Length; i++)
                {
                    Rect rect = sprites[i].rect;
                    int left = Mathf.RoundToInt(rect.xMin * texture.width / width);
                    int bottom = Mathf.RoundToInt(rect.yMin * texture.height / height);
                    int right = Mathf.RoundToInt(rect.xMax * texture.width / width);
                    int top = Mathf.RoundToInt(rect.yMax * texture.height / height);
                    regions[i] = new RectInt(left, bottom, right - left, top - bottom);
                    if (sprites[i].name != "BasicBlade") bodyRegions.Add(regions[i]);
                }
                // A lifted shield, an exposed boot or a raised blade changes the visible area of each
                // material. Identical paint on successive drawings must still map to identical RGB.
                var sheet = IsAttackSheet(motion) ? new Swatches(pixels, texture.width, bodyRegions, paintedBlade, stabilizeGold: true) : null;
                for (int i = 0; i < sprites.Length; i++)
                {
                    bool bladeOnly = sprites[i].name == "BasicBlade";
                    GradeFrame(pixels, texture.width, regions[i], target, paintedBlade, bladeOnly, bladeOnly ? null : sheet);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: texture.mipmapCount > 1, makeNoLongerReadable: false);
        }

        static Swatches ReferenceSwatches(string path)
        {
            var stamp = File.GetLastWriteTimeUtc(path);
            if (references.TryGetValue(path, out var cached) && cached.stamp == stamp) return cached.palette;
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(image, File.ReadAllBytes(path)))
                    throw new InvalidDataException("Cannot read SwordWave reference " + path);
                var pixels = image.GetPixels32();
                var palette = new Swatches(pixels, image.width, new RectInt(0, 0, image.width, image.height), false);
                // Sample the exposed section of steel below the ribbons and left of the hem.
                var rect = new RectInt(image.width / 12, image.height / 10, image.width / 5, image.height / 5);
                var blade = new Swatches(pixels, image.width, rect, false, true);
                palette.count[3] = blade.count[3];
                for (int channel = 0; channel < 3; channel++)
                for (int key = 0; key < 3; key++)
                    palette.levels[3, channel, key] = blade.levels[3, channel, key];
                references[path] = (stamp, palette);
                return palette;
            }
            finally { UnityEngine.Object.DestroyImmediate(image); }
        }

        // Gold metal, indigo cloth and teal streamers. Leave neutral steel
        // and ink alone. Feather near-neutral edges into the original colour.
        static int FabricOrMetal(Color32 p, out int strength)
        {
            int gold = Math.Min(p.r - p.g, p.g - p.b);
            int indigo = Math.Min(p.b - p.g, p.b - p.r);
            int teal = Math.Min(p.g - p.r, p.b - p.r) - Math.Max(0, p.b - p.g);
            strength = Math.Max(gold, Math.Max(indigo, teal));
            return strength == gold ? 0 : strength == indigo ? 1 : 2;
        }

        static int MaterialGroup(Color32 p, bool paintedBlade, bool bladeOnly, out int strength)
        {
            if (bladeOnly) { strength = 12; return 3; }
            int material = FabricOrMetal(p, out strength);
            if (paintedBlade && strength < 8)
            {
                int low = Math.Min(p.r, Math.Min(p.g, p.b));
                int chroma = Math.Max(p.r, Math.Max(p.g, p.b)) - low;
                // Keep dark ink, indigo fabric and saturated wood outside the steel mask.
                int steel = Math.Min(low - 84, 26 - chroma);
                if (steel > 0) { strength = steel; return 3; }
            }
            return material;
        }

        sealed class Swatches
        {
            // Three channel values at the shadow, midtone and highlight of each material.
            public readonly int[,,] levels = new int[4, 3, 3];
            public readonly int[] count = new int[4];
            readonly int[] darkestGold = { 255, 255, 255 };
            readonly int[] lightestGold = new int[3];

            public Swatches(Color32[] pixels, int width, RectInt rect, bool paintedBlade, bool bladeOnly = false)
                : this(pixels, width, new[] { rect }, paintedBlade, bladeOnly) { }

            public Swatches(Color32[] pixels, int width, IEnumerable<RectInt> regions, bool paintedBlade, bool bladeOnly = false, bool stabilizeGold = false)
            {
                var bins = new int[4, 3, 256];
                var gold = stabilizeGold ? new int[3, 256] : null;
                foreach (var rect in regions)
                {
                    int samples = 0;
                    if (gold != null) Array.Clear(gold, 0, gold.Length);
                    // Sampling alternate rows of a narrow blade can miss its dark edge
                    // or its polished ridge entirely. Measure all of the separate steel.
                    int step = bladeOnly && Math.Min(rect.width, rect.height) < 64 ? 1 : 2;
                    for (int y = rect.yMin; y < rect.yMax; y += step)
                    for (int x = rect.xMin; x < rect.xMax; x += step)
                    {
                        var p = pixels[y * width + x];
                        if (p.a < 224) continue;
                        int group = MaterialGroup(p, paintedBlade, bladeOnly, out int strength);
                        if (strength < 8) continue;
                        count[group]++;
                        bins[group, 0, p.r]++;
                        bins[group, 1, p.g]++;
                        bins[group, 2, p.b]++;
                        if (gold == null || group != 0 || strength < 12) continue;
                        gold[0, p.r]++; gold[1, p.g]++; gold[2, p.b]++;
                        samples++;
                    }
                    if (samples < 64) continue;
                    for (int c = 0; c < 3; c++)
                    {
                        int sum = 0, median = 0;
                        while (2 * (sum + gold[c, median]) < samples)
                        {
                            sum += gold[c, median];
                            median++;
                        }
                        darkestGold[c] = Math.Min(darkestGold[c], median);
                        lightestGold[c] = Math.Max(lightestGold[c], median);
                    }
                }
                for (int group = 0; group < count.Length; group++)
                for (int channel = 0; channel < 3; channel++)
                {
                    int sum = 0, key = 0;
                    for (int value = 0; value < 256 && key < 3; value++)
                    {
                        sum += bins[group, channel, value];
                        while (key < 3 && sum * 100 >= count[group] * (20 + 30 * key))
                            levels[group, channel, key++] = value;
                    }
                }
            }

            // A wide sweep can expose much more polished armour than a crouch. Keep the
            // darkest and lightest frame midtones near standing gold, using one curve for all poses.
            public void StabilizeGold(byte[,,] curves, Swatches target)
            {
                for (int c = 0; c < 3; c++)
                {
                    if (darkestGold[c] >= lightestGold[c]) continue;
                    int mid = target.levels[0, c, 1];
                    int below = mid - curves[0, c, darkestGold[c]];
                    int above = curves[0, c, lightestGold[c]] - mid;
                    const int spread = 8;
                    for (int i = 0; i < 256; i++)
                    {
                        int delta = curves[0, c, i] - mid;
                        int extent = delta < 0 ? below : above;
                        if (extent <= spread) continue;
                        int distance = Math.Abs(delta);
                        int end = delta < 0 ? mid : 255 - mid;
                        int toned = distance <= extent ? distance * spread / extent
                            : spread + (distance - extent) * (end - spread) / (end - extent);
                        curves[0, c, i] = (byte)(delta < 0 ? mid - toned : mid + toned);
                    }
                }
            }
        }

        static void GradeFrame(Color32[] pixels, int width, RectInt rect, Swatches target, bool paintedBlade, bool bladeOnly = false, Swatches source = null)
        {
            source ??= new Swatches(pixels, width, rect, paintedBlade, bladeOnly);
            var curves = new byte[source.count.Length, 3, 256];
            for (int group = 0; group < source.count.Length; group++)
            for (int channel = 0; channel < 3; channel++)
            {
                int left = 0, start = 0;
                for (int key = 0; key <= 3; key++)
                {
                    int right = key == 3 ? 255 : source.levels[group, channel, key];
                    int end = key == 3 ? 255 : target.levels[group, channel, key];
                    if (right <= left) continue;
                    for (int value = left; value <= right; value++)
                        curves[group, channel, value] = (byte)(start + (end - start) * (value - left) / (right - left));
                    left = right;
                    start = end;
                }
            }
            source.StabilizeGold(curves, target);
            for (int y = rect.yMin; y < rect.yMax; y++)
            for (int x = rect.xMin; x < rect.xMax; x++)
            {
                int index = y * width + x;
                var p = pixels[index];
                if (p.a == 0) continue;
                int group = MaterialGroup(p, paintedBlade, bladeOnly, out int strength);
                if (strength <= 0 || source.count[group] < 64 || target.count[group] < 64) continue;
                int weight = Math.Min(12, strength);
                p.r = Blend(p.r, curves[group, 0, p.r], weight);
                p.g = Blend(p.g, curves[group, 1, p.g], weight);
                p.b = Blend(p.b, curves[group, 2, p.b], weight);
                pixels[index] = p;
            }
        }

        static byte Blend(int original, int corrected, int weight)
            => (byte)((original * (12 - weight) + corrected * weight + 6) / 12);
    }
}
