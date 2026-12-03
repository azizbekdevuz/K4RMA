using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace KarmaPrototype.EditorTools
{
    // Equip the painted hand at import time. The original pose supplies the grip,
    // perspective and occlusion. All forms sample the same steel, brass and grip wrap.
    static class KarmaSwordWeaponPaint
    {
        internal const string Sockets = "Assets/Runtime/SwordWave/Editor/KarmaSwordWeaponSockets.txt";
        internal const string BladeSheet = "Assets/Arts/SwordWave/Wave/BasicDowncut.png";
        internal const string FittingsSheet = "Assets/Arts/SwordWave/Wave/GuardImitation.png";
        const string WrapSheet = "Assets/Arts/SwordWave/Wave/GrowthStumble.png";
        internal static readonly string[] Sources = {
            Sockets, BladeSheet, FittingsSheet, WrapSheet, "Assets/Runtime/SwordWave/Editor/KarmaSwordWeaponPaint.cs"
        };
        static Dictionary<string, Dictionary<string, Drawing>> drawings;
        static DateTime socketsStamp;

        sealed class Drawing
        {
            public Vector2 cell;
            public Vector2[] path;
            public float halfWidth;
        }

        static Dictionary<string, Drawing> Sheet(string key)
        {
            var stamp = File.GetLastWriteTimeUtc(Sockets);
            if (drawings == null || stamp != socketsStamp)
            {
                var parsed = new Dictionary<string, Dictionary<string, Drawing>>(StringComparer.Ordinal);
                Dictionary<string, Drawing> sheet = null;
                foreach (var line in File.ReadLines(Sockets))
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    if (line[0] == '[')
                    {
                        sheet = new Dictionary<string, Drawing>(StringComparer.Ordinal);
                        parsed.Add(line.Substring(1, line.Length - 2), sheet);
                        continue;
                    }
                    var f = line.Split(' ');
                    float N(int i) => float.Parse(f[i], CultureInfo.InvariantCulture);
                    int count = f[3] == "P" ? 5 : 2;
                    var path = new Vector2[count];
                    for (int i = 0; i < count; i++) path[i] = new Vector2(N(4 + 2 * i), N(5 + 2 * i));
                    sheet.Add(f[0], new Drawing { cell = new(N(1), N(2)), path = path, halfWidth = count == 5 ? N(14) : 0 });
                }
                drawings = parsed; socketsStamp = stamp;
            }
            return drawings.TryGetValue(key, out var result) ? result : null;
        }

        static Color32[] steel, straightSteel, guard, terminal, wrap;
        static long brushStamp;
        const int SteelWidth = 394, SteelHeight = 20;
        internal const float SteelAspect = (float)SteelHeight / SteelWidth;
        const int GuardWidth = 29, GuardHeight = 15;
        static readonly Vector2[] guardEdge = {
            new(1,7),new(3,4),new(8,2),new(15,1),new(21,2),new(25,4),new(28,8),
            new(27,12),new(25,14),new(21,11),new(15,10),new(8,11),new(4,13),new(1,11)
        };

        internal static Texture2D Read(string path)
        {
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (ImageConversion.LoadImage(image, File.ReadAllBytes(path))) return image;
            UnityEngine.Object.DestroyImmediate(image);
            throw new InvalidDataException(path);
        }

        static void LoadBrush()
        {
            long stamp = File.GetLastWriteTimeUtc(BladeSheet).Ticks ^ File.GetLastWriteTimeUtc(FittingsSheet).Ticks ^ File.GetLastWriteTimeUtc(WrapSheet).Ticks;
            if (steel != null && stamp == brushStamp) return;
            Color32[] Crop(Texture2D image, int x, int top, int w, int h)
            {
                Color32[] output = new Color32[w * h];
                var raw = image.GetPixels(x, image.height - top - h, w, h);
                for (int y = 0; y < h; y++) for (int i = 0; i < w; i++) output[y * w + i] = raw[(h - 1 - y) * w + i];
                return output;
            }
            var source = Read(BladeSheet);
            try
            {
                steel = Crop(source, 1356, source.height - 232, SteelWidth, SteelHeight);
                straightSteel = CentreSteelPoint(steel);
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
            source = Read(FittingsSheet);
            try
            {
                guard = Crop(source, 1344 + 328, 285, GuardWidth, GuardHeight);
                for (int y = 0; y < GuardHeight; y++) for (int x = 0; x < GuardWidth; x++)
                    {
                        int covered = 0;
                        for (int sy = 0; sy < 2; sy++) for (int sx = 0; sx < 2; sx++)
                            {
                                Vector2 p = new(x + 0.25f + sx * 0.5f, y + 0.25f + sy * 0.5f);
                                bool inside = false;
                                for (int i = 0, j = guardEdge.Length - 1; i < guardEdge.Length; j = i++)
                                {
                                    var a = guardEdge[i]; var b = guardEdge[j];
                                    if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                                }
                                if (inside) covered++;
                            }
                        guard[y * GuardWidth + x].a = (byte)(255 * covered / 4);
                    }
                terminal = Crop(source, 1344 + 332, 361, 12, 12);
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
            source = Read(WrapSheet);
            try { wrap = Crop(source, 351, 390, 36, 37); }
            finally { UnityEngine.Object.DestroyImmediate(source); }
            brushStamp = stamp;
        }

        // Recenter each column of the upswept point, retaining its painted width and bevel.
        static Color32[] CentreSteelPoint(Color32[] brush)
        {
            var result = (Color32[])brush.Clone();
            for (int x = (int)(SteelWidth * .68f); x < SteelWidth; x++)
            {
                float weight = 0, moment = 0;
                for (int y = 0; y < SteelHeight; y++)
                {
                    byte alpha = brush[y * SteelWidth + x].a;
                    if (alpha < 16) continue;
                    moment += y * alpha;
                    weight += alpha;
                }
                if (weight == 0) continue;
                float offset = moment / weight - (SteelHeight - 1) * .5f;
                for (int y = 0; y < SteelHeight; y++)
                {
                    float row = y + offset;
                    var color = Sample(brush, SteelWidth, SteelHeight, (x + .5f) / SteelWidth, (row + .5f) / SteelHeight);
                    float coverage = Mathf.Clamp01(1 + Mathf.Min(row, SteelHeight - 1 - row));
                    color.a = (byte)Mathf.RoundToInt(color.a * coverage);
                    result[y * SteelWidth + x] = color;
                }
            }
            return result;
        }

        static Color32 Sample(Color32[] brush, int w, int h, float u, float v)
        {
            float x = Mathf.Clamp(u * w - 0.5f, 0, w - 1), y = Mathf.Clamp(v * h - 0.5f, 0, h - 1);
            int a = (int)x, b = (int)y, right = Math.Min(a + 1, w - 1), down = Math.Min(b + 1, h - 1);
            return Color32.Lerp(Color32.Lerp(brush[b * w + a], brush[b * w + right], x - a),
                Color32.Lerp(brush[down * w + a], brush[down * w + right], x - a), y - b);
        }

        internal static (Vector2 heel, Vector2 tip) PaintedBlade(string key, string pose)
        {
            var path = Sheet(key)[pose].path;
            return (path[0], path[path.Length - 1]);
        }

        // Use the five measured points on the bowed blade to find a nearby coat
        // or background pixel on the same side. Read the source before compositing.
        internal static Func<Vector2, Vector2?> MoveBladeMask(string key, string pose)
        {
            var drawing = Sheet(key)[pose];
            var path = drawing.path;
            var start = path[0]; var end = path[path.Length - 1];
            Vector2 axis = (end - start).normalized, cross = new(-axis.y, axis.x);
            var levels = Array.ConvertAll(path, p => Vector2.Dot(p - start, axis));
            return p =>
            {
                float along = Vector2.Dot(p - start, axis), length = levels[4];
                if (along < -1 || along > length + 7) return null;
                int segment = along < levels[1] ? 0 : along < levels[2] ? 1 : along < levels[3] ? 2 : 3;
                Vector2 center = Vector2.Lerp(path[segment], path[segment + 1],
                    Mathf.InverseLerp(levels[segment], levels[segment + 1], along));
                float side = Vector2.Dot(p - center, cross);
                float margin = Mathf.Lerp(drawing.halfWidth + 7, 7, Mathf.InverseLerp(length * .65f, length, along));
                return Mathf.Abs(side) <= margin ? center + cross * (Mathf.Sign(side) * (margin + 2)) : null;
            };
        }

        internal static Color32 SteelOver(Color32 background, float along, float across) =>
            Over(Sample(steel, SteelWidth, SteelHeight, along, across), background);

        static bool IsRainAscent(string key, string name) =>
            key == "Rain/SW05" && name is ("SwordRain_03" or "SwordRain_04");

        // The raised glove and pommel in these two drawings point below the steel.
        // Pivot the grip at the collar, easing the rotation out across the wrist.
        static void AlignRainGrip(Texture2D texture, Color32[] pixels, RectInt cell, Drawing pose, string name)
        {
            Vector2 heel = pose.path[0], tip = pose.path[pose.path.Length - 1];
            Vector2 pommel = name == "SwordRain_03" ? new(187, 150) : new(198, 139);
            Vector2 back = (heel - tip).normalized;
            float angle = Vector2.SignedAngle(back, pommel - heel) * Mathf.Deg2Rad;
            float gripLength = Vector2.Distance(pommel, heel);
            float radius = gripLength + 11;
            float density = cell.width / 512f;
            for (int y = Mathf.Max(0, Mathf.FloorToInt((heel.y - radius) * density));
                 y < Mathf.Min(cell.height, (heel.y + radius) * density); y++)
            for (int x = Mathf.Max(0, Mathf.FloorToInt((heel.x - radius) * density));
                 x < Mathf.Min(cell.width, (heel.x + radius) * density); x++)
            {
                Vector2 offset = new Vector2(x + .5f, y + .5f) / density - heel;
                float along = Vector2.Dot(offset, back);
                float side = Mathf.Abs(offset.x * back.y - offset.y * back.x);
                float weight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-2, 6, along))
                    * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(34, 13, side))
                    * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(radius, gripLength + 6, offset.magnitude));
                if (weight <= 0) continue;
                float sin = Mathf.Sin(angle * weight), cos = Mathf.Cos(angle * weight);
                Vector2 source = heel + new Vector2(cos * offset.x - sin * offset.y, sin * offset.x + cos * offset.y);
                pixels[(cell.yMax - 1 - y) * texture.width + cell.xMin + x] = texture.GetPixelBilinear(
                    (cell.xMin + source.x * density) / texture.width, (cell.yMax - source.y * density) / texture.height);
            }
        }

        internal static void Apply(Texture2D texture, TextureImporter importer, string key, bool includeSteel = true)
        {
            var sheet = Sheet(key);
            if (sheet == null) return;
            LoadBrush();
            var pixels = texture.GetPixels32();
            if (importer.spriteImportMode == SpriteImportMode.Single)
            {
                foreach (var pose in sheet) { Paint(pixels, texture.width, new(0, 0, texture.width, texture.height), key, pose.Key, pose.Value, includeSteel); break; }
            }
            else
            {
                var factory = new SpriteDataProviderFactories(); factory.Init();
                var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
                importer.GetSourceTextureWidthAndHeight(out int w, out int h);
                foreach (var sprite in provider.GetSpriteRects())
                {
                    if (!sheet.TryGetValue(sprite.name, out var pose)) continue;
                    var r = sprite.rect;
                    int x = Mathf.RoundToInt(r.xMin * texture.width / w), y = Mathf.RoundToInt(r.yMin * texture.height / h);
                    var area = new RectInt(x, y, Mathf.RoundToInt(r.xMax * texture.width / w) - x, Mathf.RoundToInt(r.yMax * texture.height / h) - y);
                    if (IsRainAscent(key, sprite.name)) AlignRainGrip(texture, pixels, area, pose, sprite.name);
                    Paint(pixels, texture.width, area, key, sprite.name, pose, includeSteel);
                }
            }
            texture.SetPixels32(pixels); texture.Apply(texture.mipmapCount > 1, false);
        }

        static bool Gold(Color32 c) => c.a > 100 && c.r - c.g > 13 && c.g - c.b > 8;
        static bool Leather(Color32 c) => c.a > 110 && c.r < 142 && c.r - c.b < 19 && c.g - c.b < 13;

        static void Paint(Color32[] pixels, int stride, RectInt area, string key, string name, Drawing pose, bool includeSteel)
        {
            Vector2 scale = new(area.width / pose.cell.x, area.height / pose.cell.y);
            var path = Array.ConvertAll(pose.path, p => Vector2.Scale(p, scale));
            Vector2 heel = path[0], tip = path[path.Length - 1];
            bool baked = pose.halfWidth > 0;
            var blade = IsRainAscent(key, name) ? straightSteel : steel;
            // The rehearsal renderer already carries a rigid blade which must follow
            // the pommel as the actor falls. Stamp its fittings on that same axis.
            string motion = key.Substring(key.IndexOf('/') + 1);
            if (key.StartsWith("Wave/", StringComparison.Ordinal) &&
                KarmaSwordGrowthSteel.TryMount(motion == "InspectWeapon" ? motion : name, out var mount, out var cell))
            {
                Vector2 ratio = new(area.width / cell.x, area.height / cell.y);
                heel = Vector2.Scale(mount.Grip, ratio);
                Vector2 axis = mount.Pommel.HasValue ? mount.Grip - mount.Pommel.Value : mount.Point - mount.Grip;
                tip = heel + Vector2.Scale(axis, ratio).normalized * Vector2.Scale(mount.Point - mount.Grip, ratio).magnitude;
                baked = false;
            }
            Vector2 axis2 = (tip - heel).normalized, across = new(-axis2.y, axis2.x);
            float length = Vector2.Distance(heel, tip);
            if (length < 5) return;
            float oldWidth = pose.halfWidth * scale.y, margin = Mathf.Max(length * .065f, oldWidth + 4);
            Vector2 low = Vector2.Min(heel - axis2 * (length * .35f), heel), high = Vector2.Max(heel - axis2 * (length * .35f), heel);
            if (baked) foreach (var p in path) { low = Vector2.Min(low, p); high = Vector2.Max(high, p); }
            int x0 = Mathf.Clamp(Mathf.FloorToInt(low.x - margin), 0, area.width), x1 = Mathf.Clamp(Mathf.CeilToInt(high.x + margin), 0, area.width);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(low.y - margin), 0, area.height), y1 = Mathf.Clamp(Mathf.CeilToInt(high.y + margin), 0, area.height);
            int w = x1 - x0, h = y1 - y0;
            if (w == 0 || h == 0) return;
            var old = new Color32[w * h];
            int Row(int y) => (area.yMax - 1 - y) * stride + area.xMin;
            for (int y = y0; y < y1; y++) Array.Copy(pixels, Row(y) + x0, old, (y - y0) * w, w);
            Color32 Original(Vector2 p) => old[Mathf.Clamp((int)p.y - y0, 0, h - 1) * w + Mathf.Clamp((int)p.x - x0, 0, w - 1)];
            // The cap is sometimes concealed by the second glove. Only replace
            // a visible brass cap with exposed wrapped leather immediately before it.
            float cap = 0;
            for (float n = length * .12f; n < length * .33f; n += Mathf.Max(1, length * .004f))
                if (Gold(Original(heel - axis2 * n)) && Leather(Original(heel - axis2 * (n - length * .025f)))) { cap = n + length * .009f; break; }
            float ringWidth = .105f * length, ringDepth = .049f * length;
            var projected = Array.ConvertAll(path, p => Vector2.Dot(p - heel, axis2));
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++)
                {
                    Vector2 p = new(x + .5f, y + .5f), d = p - heel;
                    float along = Vector2.Dot(d, axis2), side = Vector2.Dot(d, across);
                    var source = old[(y - y0) * w + x - x0]; var color = source;
                    if (baked && along >= 0 && along <= length + Mathf.Max(2, length * .025f))
                    {
                        int k = along < projected[1] ? 0 : along < projected[2] ? 1 : along < projected[3] ? 2 : 3;
                        Vector2 center = Vector2.Lerp(path[k], path[k + 1], Mathf.InverseLerp(projected[k], projected[k + 1], along));
                        float delta = Vector2.Dot(p - center, across);
                        float clear = oldWidth + Mathf.Max(2, oldWidth * .42f);
                        if (Mathf.Abs(delta) <= clear && source.a != 0)
                            color = Original(center + across * ((delta < 0 ? -1 : 1) * (clear + 1.6f)));
                        float width = length * SteelHeight / SteelWidth;
                        if (includeSteel && along < length && Mathf.Abs(side) < width * .5f)
                            color = Over(Sample(blade, SteelWidth, SteelHeight, along / length, side / width + .5f), color);
                    }
                    // A few of the painted hilts have a much larger brass disk. Restore
                    // its outer lip from the adjacent background or garment before seating
                    // the shared fitting. Keep the glove behind the back of the collar.
                    float collarEnd = along / length;
                    float collarSide = Mathf.Abs(side) / length;
                    if (source.a > 0 && collarEnd > -.055f && collarEnd < .004f &&
                        collarSide > .038f && collarSide < .086f)
                    {
                        float radius = Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((collarEnd + .024f) / .034f, 2))) * .085f;
                        if (collarSide < radius)
                        {
                            Vector2 edge = heel + axis2 * along + across * (Mathf.Sign(side) * (radius * length + 2));
                            color = Original(edge);
                        }
                    }
                    if (along < 0 && along > -length * .32f && Mathf.Abs(side) < length * .018f && Leather(source))
                    {
                        float phase = Mathf.Repeat(-along / (length * .045f), 1);
                        float u = (15 + 6 * phase + side / (length * .018f) * 3) / 36f;
                        float v = (15 - 6 * phase + side / (length * .018f) * 3) / 37f;
                        var binding = Sample(wrap, 36, 37, u, v); binding.a = source.a; color = binding;
                    }
                    if (cap > 0 && Gold(source) && Mathf.Abs(along + cap) < length * .019f && Mathf.Abs(side) < length * .019f)
                    {
                        var brass = Sample(terminal, 12, 12, side / (length * .038f) + .5f, -(along + cap) / (length * .038f) + .5f);
                        brass.a = source.a; color = brass;
                    }
                    float ru = side / ringWidth + .5f, rv = (-along + length * .006f) / ringDepth;
                    if (ru >= 0 && ru <= 1 && rv >= 0 && rv <= 1)
                        color = Over(Sample(guard, GuardWidth, GuardHeight, ru, rv), color);
                    pixels[Row(y) + x] = color;
                }
        }

        static Color32 Over(Color32 front, Color32 back)
        {
            if (front.a == 255 || back.a == 0) return front;
            if (front.a == 0) return back;
            float a = front.a / 255f, b = (1 - a) * back.a / 255f;
            Color32 mixed = Color32.Lerp(back, front, a / (a + b));
            mixed.a = (byte)Mathf.RoundToInt((a + b) * 255); return mixed;
        }
    }
}

