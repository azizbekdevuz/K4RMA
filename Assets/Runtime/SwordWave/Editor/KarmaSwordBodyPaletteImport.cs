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
    sealed partial class KarmaSwordBodyPaletteImport : AssetPostprocessor
    {
        const string Root = "Assets/Arts/SwordWave/";
        static readonly Dictionary<string, (DateTime stamp, Swatches palette)> references = new();

        const string FinalCast = Root + "WaveFinal/CastDowncut.png";
        const string WardCast = Root + "WaveWard/CastDowncut.png";
        const string BareCast = Root + "WaveRise/CastDowncut.png";
        const string ShieldInterior = Root + "WaveFinal/GroundShieldInside.png";
        const string RainSheet = Root + "Resources/SwordWave/WaveFinal/SW05.png";

        // Top-left cell coordinates. Register the tassets to the belt and both
        // planted boots so each rain drawing keeps its own stance.
        static readonly (string name, Vector2 belt, float floor, float left, float right)[] rainTassets = {
            ("SwordRain_07", new(242,204), 420, 114,348),
            ("SwordRain_08", new(264,202), 419, 136,349),
            ("SwordRain_09", new(266,205), 419, 138,355),
            ("SwordRain_10", new(275,205), 419, 148,374),
            ("SwordRain_14", new(325,205), 412, 191,419)
        };

        // Lower edge of the raised-sword drawing's coat where it crosses the
        // greaves. Elsewhere the source alpha already describes the edge.
        static readonly Vector2[] rainHem = {
            new(154,403),new(176,427),new(199,435),new(208,419),new(215,413),
            new(223,412),new(238,415),new(249,424),new(259,435),new(271,447),
            new(282,457),new(385,456),new(396,443),new(407,435),new(422,423),
            new(434,418),new(441,425),new(454,416)
        };

        static void MatchRainTassets(Texture2D texture, TextureImporter importer)
        {
            var regions = FrameRegions(texture, importer, out var sprites);
            RectInt Cell(string name)
            {
                int index = Array.FindIndex(sprites, sprite => sprite.name == name);
                if (index < 0) throw new InvalidOperationException("Missing SW05 drawing: " + name);
                return regions[index];
            }
            var source = Cell("SwordRain_06");
            var pixels = texture.GetPixels32();
            foreach (var pose in rainTassets)
            {
                var cell = Cell(pose.name);
                float density = cell.width / 512f;
                for (int y = 0; y < cell.height; y++)
                {
                    float leg = ((y + .5f) / density - pose.belt.y) / (pose.floor - pose.belt.y);
                    float sy = 271 + leg * (482 - 271);
                    if (sy < 357 || sy > 457) continue;
                    float centre = Mathf.LerpUnclamped(pose.belt.x, (pose.left + pose.right) * .5f, leg);
                    float referenceCentre = Mathf.LerpUnclamped(339,319,leg);
                    for (int x = 0; x < cell.width; x++)
                    {
                        float sx = referenceCentre + ((x + .5f) / density - centre) * 231 / (pose.right - pose.left);
                        if (sx < rainHem[0].x || sx > rainHem[rainHem.Length - 1].x) continue;
                        int end = 1;
                        while (rainHem[end].x < sx) end++;
                        var a = rainHem[end - 1]; var b = rainHem[end];
                        float edge = Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.x, b.x, sx));
                        if (sy >= edge) continue;
                        Color plate = texture.GetPixelBilinear((source.xMin + sx * source.width / 512) / texture.width,
                            (source.yMax - sy * source.height / 512) / texture.height);
                        plate.a *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(357, 374, sy)) * Mathf.Clamp01(edge - sy);
                        int index = (cell.yMax - 1 - y) * texture.width + cell.xMin + x;
                        pixels[index] = Over(plate, pixels[index]);
                    }
                }
            }
            texture.SetPixels32(pixels);
        }

        string SwordForm()
        {
            // The final aerial cast is stored with its Resources binding.
            if (assetPath == RainSheet) return "WaveFinal";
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

        public override uint GetVersion() => 9;

        static bool IsAttackSheet(string motion) => motion is "BasicDowncut" or "SW01Cast"
            or "CastDowncut" or "SW02Downcut" or "CastWindup" or "GroundLift" or "GroundReverse"
            or "GroundPlunge" or "ShieldRaise" or "SW05" or "RiseImitation" or "GuardImitation";

        void OnPreprocessTexture()
        {
            string form = SwordForm();
            if (form == null) return;
            string motion = Path.GetFileNameWithoutExtension(assetPath);
            if (motion == "SW01Cast" || assetPath == RainSheet || assetPath == BareCast || motion == "SW02Downcut")
                context.DependsOnSourceAsset("Assets/Runtime/SwordWave/Editor/KarmaSwordBodyPaletteImport.cs");
            string bareVolley = VolleyUnderpainting(form, motion);
            if (bareVolley != null) context.DependsOnSourceAsset(bareVolley);
            foreach (string source in KarmaSwordWeaponPaint.Sources)
                if (source != assetPath) context.DependsOnSourceAsset(source);
            string path = ReferencePath(form, motion);
            if (path != null) context.DependsOnSourceAsset(path);
            if (form == "Wave" && motion is ("GuardImitation" or "RiseImitation" or "GrowthStumble" or "GrowthFalter" or "InspectWeapon"))
                context.DependsOnSourceAsset("Assets/Runtime/SwordWave/Visuals/KarmaSwordGrowthSteel.cs");
            if (assetPath == FinalCast || assetPath == WardCast)
            {
                context.DependsOnSourceAsset(BareCast);
                context.DependsOnSourceAsset(ShieldInterior);
            }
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
            if (form == null) return;
            string bareVolley = VolleyUnderpainting(form, motion);
            if (bareVolley != null) MountVolleyShield(texture, bareVolley, form == "WaveWard");
            if (assetPath == FinalCast || assetPath == WardCast) MountCastShield(texture, assetPath == WardCast);
            var importer = (TextureImporter)assetImporter;
            if (path != null) GradeTexture(texture, importer, motion, path);
            if (form is ("Wave" or "WaveRise") && motion is ("SW01Cast" or "SW02Downcut" or "CastDowncut"))
                FitCastArmour(texture, importer, form, motion);
            if (motion == "SW01Cast") FitVolleyFaces(texture, importer, form);
            if (assetPath == RainSheet) MatchRainTassets(texture, importer);
            string sheet = assetPath == RainSheet ? "Rain/SW05" : form + "/" + motion;
            KarmaSwordWeaponPaint.Apply(texture, importer, sheet);
        }

        internal static void GradeTexture(Texture2D texture, TextureImporter importer, string motion, string referencePath)
        {
            var pixels = texture.GetPixels32();
            var target = ReferenceSwatches(referencePath);
            bool mountSteel = referencePath.EndsWith("/Wave_Idle.png", StringComparison.Ordinal)
                && motion is ("GuardImitation" or "RiseImitation" or "GrowthStumble" or "GrowthFalter" or "InspectWeapon");
            // These sheets carry a hilt only. Their steel is a separate sprite.
            bool paintedBlade = motion is not ("BasicDowncut" or "CastDowncut" or "SW02Downcut"
                or "CastWindup" or "GroundLift" or "GroundReverse" or "GroundPlunge");
            if (importer.spriteImportMode == SpriteImportMode.Single)
            {
                var rect = new RectInt(0, 0, texture.width, texture.height);
                if (mountSteel) ClearPaintedSteel(pixels, texture.width, rect, motion);
                GradeFrame(pixels, texture.width, rect, target, paintedBlade && !mountSteel);
            }
            else
            {
                var regions = FrameRegions(texture, importer, out var sprites);
                var bodyRegions = new List<RectInt>(sprites.Length);
                for (int i = 0; i < sprites.Length; i++)
                {
                    if (mountSteel) ClearPaintedSteel(pixels, texture.width, regions[i], sprites[i].name);
                    if (sprites[i].name != "BasicBlade") bodyRegions.Add(regions[i]);
                }
                // A lifted shield, an exposed boot or a raised blade changes the visible area of each
                // material. Identical paint on successive drawings must still map to identical RGB.
                bool ceremony = motion.StartsWith("Revive", StringComparison.Ordinal) || motion is "GrowthStumble" or "GrowthFalter";
                paintedBlade &= !mountSteel;
                var sheet = IsAttackSheet(motion) || ceremony ? new Swatches(pixels, texture.width, bodyRegions, paintedBlade, stabilizeGold: true) : null;
                for (int i = 0; i < sprites.Length; i++)
                {
                    bool bladeOnly = sprites[i].name == "BasicBlade";
                    if (bladeOnly && referencePath.EndsWith("/Wave_Idle.png", StringComparison.Ordinal)) continue;
                    GradeFrame(pixels, texture.width, regions[i], target, paintedBlade, bladeOnly, bladeOnly ? null : sheet);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: texture.mipmapCount > 1, makeNoLongerReadable: false);
        }

        static RectInt[] FrameRegions(Texture2D texture, TextureImporter importer, out SpriteRect[] sprites)
        {
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var data = factory.GetSpriteEditorDataProviderFromObject(importer);
            data.InitSpriteEditorDataProvider();
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            sprites = data.GetSpriteRects();
            var regions = new RectInt[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                Rect rect = sprites[i].rect;
                int left = Mathf.RoundToInt(rect.xMin * texture.width / width);
                int bottom = Mathf.RoundToInt(rect.yMin * texture.height / height);
                int right = Mathf.RoundToInt(rect.xMax * texture.width / width);
                int top = Mathf.RoundToInt(rect.yMax * texture.height / height);
                regions[i] = new RectInt(left, bottom, right - left, top - bottom);
            }
            return regions;
        }

        static void ClearPaintedSteel(Color32[] pixels, int stride, RectInt rect, string pose)
        {
            if (!KarmaSwordGrowthSteel.TryMount(pose, out var steel, out var cell)) return;
            Vector2 scale = new(rect.width / cell.x, rect.height / cell.y);
            Vector2 At(Vector2 p) => new(rect.xMin + p.x * scale.x, rect.yMax - p.y * scale.y);
            Vector2 grip = At(steel.Grip), middle = At(steel.Middle), tip = At(steel.Point);
            Vector2 axis = (tip - grip).normalized;
            Vector2 across = new(-axis.y, axis.x);
            float width = steel.HalfWidth * scale.y;
            int Sample(Vector2 p) => Mathf.Clamp(Mathf.FloorToInt(p.y), rect.yMin, rect.yMax - 1) * stride
                + Mathf.Clamp(Mathf.FloorToInt(p.x), rect.xMin, rect.xMax - 1);
            Vector2 lo = Vector2.Min(grip, Vector2.Min(middle, tip)) - Vector2.one * (width + 2);
            Vector2 hi = Vector2.Max(grip, Vector2.Max(middle, tip)) + Vector2.one * (width + 2);
            float half = Vector2.Dot(middle - grip, axis), length = Vector2.Dot(tip - grip, axis);
            for (int y = Mathf.Max(rect.yMin, Mathf.FloorToInt(lo.y)); y < Mathf.Min(rect.yMax, Mathf.CeilToInt(hi.y)); y++)
            for (int x = Mathf.Max(rect.xMin, Mathf.FloorToInt(lo.x)); x < Mathf.Min(rect.xMax, Mathf.CeilToInt(hi.x)); x++)
            {
                int index = y * stride + x;
                if (pixels[index].a == 0) continue;
                Vector2 p = new(x + 0.5f, y + 0.5f);
                float along = Vector2.Dot(p - grip, axis);
                if (along < 0 || along > length + 2) continue;
                Vector2 center = along < half ? Vector2.Lerp(grip, middle, along / half)
                    : Vector2.Lerp(middle, tip, (along - half) / (length - half));
                float side = Vector2.Dot(p - center, across);
                if (Mathf.Abs(side) > width) continue;
                // Where the steel crosses the robe, extend the adjacent paint under the new blade.
                pixels[index] = pixels[Sample(center + across * ((side < 0 ? -1 : 1) * (width + 2)))];
            }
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
