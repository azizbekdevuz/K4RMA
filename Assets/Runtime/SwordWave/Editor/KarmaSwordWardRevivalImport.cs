using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace KarmaPrototype.EditorTools
{
    // Equip the defeated Wave guardian for the opening of the guard lesson.
    // Only the nine visible cels are packed. Their generated pivots sit on the stage.
    [ScriptedImporter(4, "swordrevival")]
    sealed class KarmaSwordWardRevivalImport : ScriptedImporter
    {
        const string Wave = "Assets/Arts/SwordWave/Wave/";
        const string Palette = "Assets/Arts/Reference/Wave_Idle.png";
        // Wave.asset is staged outside Resources when building encounter bundles.
        const string RigGuid = "d71906cbcec51c14b8c0bd49cadf0105";

        sealed class Cel
        {
            public Sprite source;
            public RectInt ink;
            public Color32[] pixels;
            public Vector2 pivot;
            public float ppu;
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            foreach (string input in KarmaSwordWeaponPaint.Sources) ctx.DependsOnSourceAsset(input);
            ctx.DependsOnSourceAsset(Palette);
            ctx.DependsOnSourceAsset("Assets/Runtime/SwordWave/Editor/KarmaSwordBodyPaletteImport.cs");
            string rigPath = AssetDatabase.GUIDToAssetPath(RigGuid);
            ctx.DependsOnArtifact(rigPath);
            ctx.DependsOnArtifact(Wave + "GuardImitation.png");
            var rig = AssetDatabase.LoadAssetAtPath<KarmaSwordBasicArt>(rigPath);
            if (rig == null) throw new InvalidDataException("Could not load the Sword Wave blade rig at " + rigPath);
            var standing = AssetDatabase.LoadAllAssetsAtPath(Wave + "GuardImitation.png").OfType<Sprite>()
                .Single(s => s.name == "GuardImitation_Observe");
            // The standing learner measures 431 / 672 of its cell from crest to sole.
            // The upright revival cel measures 672 pixels with a 51-pixel shoulder joint.
            float standingHeight = standing.rect.height * (431f / 672) / standing.pixelsPerUnit;
            float pixelsPerJoint = 672 / (standingHeight * 51);
            var cels = new List<Cel>();
            var poses = File.ReadLines(ctx.assetPath).Where(line => line.Length > 0 && line[0] != '#')
                .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            foreach (var sheet in poses.GroupBy(row => row[0].Substring(0, row[0].LastIndexOf('_'))))
            {
                string path = Wave + sheet.Key + ".png";
                ctx.DependsOnArtifact(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var sources = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
                var texture = KarmaSwordWeaponPaint.Read(path);
                try
                {
                    string key = "Wave/" + sheet.Key;
                    KarmaSwordBodyPaletteImport.GradeTexture(texture, importer, sheet.Key, Palette);
                    KarmaSwordWeaponPaint.Apply(texture, importer, key, includeSteel: false);
                    foreach (var row in sheet)
                    {
                        var source = sources[row[0]];
                        int Value(int i) => int.Parse(row[i], CultureInfo.InvariantCulture);
                        var blade = KarmaSwordWeaponPaint.PaintedBlade(key, source.name);
                        Vector4 fold = row.Length == 7 ? new Vector4(Value(3), Value(4), Value(5), Value(6)) : default;
                        cels.Add(Draw(source, texture, blade.heel, blade.tip, Value(1) * pixelsPerJoint,
                            rig.bladeLength, Value(2), fold));
                    }
                }
                finally { DestroyImmediate(texture); }
            }
            Pack(ctx, cels);
        }

        static void FoldTassel(Color[] body, RectInt rect, Vector4 fold)
        {
            // Below the bead the loose tassel turns onto the boards. Move just
            // the cord and its fringe, leaving the supporting arm and coat in place.
            int cx = (int)fold.x, cy = (int)fold.y, height = (int)fold.z - cy + 1;
            const int half = 20, width = 2 * half + 1;
            int Index(int x, int y) => (rect.height - 1 - y) * rect.width + x;
            var cloth = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float t = (float)y / (height - 1);
                int low = Mathf.FloorToInt(-6 - 13 * t), high = Mathf.CeilToInt(7 + 3 * t);
                for (int x = low; x <= high; x++)
                {
                    int index = Index(cx + x, cy + y);
                    cloth[y * width + x + half] = body[index];
                    body[index] = Color.Lerp(body[Index(cx + low - 1, cy + y)], body[Index(cx + high + 1, cy + y)],
                        Mathf.InverseLerp(low, high, x));
                }
            }
            float a = fold.w * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            Color Get(int x, int y) => x < -half || x > half || y < 0 || y >= height ? Color.clear : cloth[y * width + x + half];
            for (int y = -half; y <= height; y++)
            for (int x = -height - half; x <= half; x++)
            {
                float u = x * cos + y * sin, v = -x * sin + y * cos;
                int ix = Mathf.FloorToInt(u), iy = Mathf.FloorToInt(v);
                var ink = Color.Lerp(Color.Lerp(Get(ix, iy), Get(ix + 1, iy), u - ix),
                    Color.Lerp(Get(ix, iy + 1), Get(ix + 1, iy + 1), u - ix), v - iy);
                if (ink.a <= 0) continue;
                int index = Index(cx + x, cy + y);
                var background = body[index];
                float alpha = ink.a + background.a * (1 - ink.a);
                body[index] = Color.Lerp(background, ink, ink.a / alpha);
                body[index].a = alpha;
            }
        }

        static Cel Draw(Sprite source, Texture2D texture, Vector2 heel, Vector2 tip, float ppu,
            float bladeLength, int floor, Vector4 fold)
        {
            var rawScale = new Vector2((float)texture.width / source.texture.width, (float)texture.height / source.texture.height);
            var rect = new RectInt(Vector2Int.RoundToInt(source.rect.position * rawScale), Vector2Int.RoundToInt(source.rect.size * rawScale));
            var body = texture.GetPixels(rect.x, rect.y, rect.width, rect.height);
            if (fold.w > 0) FoldTassel(body, rect, fold);
            Vector2 axis = (tip - heel).normalized;
            Vector2 hand = heel - axis * 32;
            float length = bladeLength * ppu, width = length * KarmaSwordWeaponPaint.SteelAspect;
            // The painted point ends on the cutting edge of the blade rectangle.
            Vector2 edge = new(-axis.y, axis.x);
            Vector2 reach = heel - hand + axis * length - edge * (width * .5f);
            float available = floor - 1 - hand.y;
            // Rotate the glove, guard and blade together about the grasp. The tip
            // can rest on the boards while the opposite palm still bears the weight.
            float angle = reach.y > available
                ? Vector2.SignedAngle(reach, new Vector2(-Mathf.Sqrt(Mathf.Max(0, reach.sqrMagnitude - available * available)), available))
                : 0;
            float radians = angle * Mathf.Deg2Rad;
            Vector2 Rotate(Vector2 v, float c, float s) => new(c * v.x - s * v.y, s * v.x + c * v.y);
            float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
            heel = hand + Rotate(heel - hand, cos, sin);
            axis = Rotate(axis, cos, sin);
            Vector2 normal = new(-axis.y, axis.x);
            tip = heel + axis * length;

            Color Sample(int x, int y) => x < 0 || x >= rect.width || y < 0 || y >= rect.height
                ? Color.clear : body[(rect.height - 1 - y) * rect.width + x];
            Color32 BodyPixel(int x, int y, Vector2 relative)
            {
                float blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(128, 62, relative.magnitude));
                if (blend <= 0 || angle == 0) return Sample(x, y);
                Vector2 pixel = Vector2.Lerp(new Vector2(x, y), hand + Rotate(relative, cos, -sin) - Vector2.one * .5f, blend);
                int sx = Mathf.FloorToInt(pixel.x), sy = Mathf.FloorToInt(pixel.y);
                return Color.Lerp(Color.Lerp(Sample(sx, sy), Sample(sx + 1, sy), pixel.x - sx),
                    Color.Lerp(Sample(sx, sy + 1), Sample(sx + 1, sy + 1), pixel.x - sx), pixel.y - sy);
            }

            int left = Mathf.Min(0, Mathf.FloorToInt(tip.x - width)), stride = rect.width - left;
            var composed = new Color32[stride * (floor + 2)];
            int xmin = rect.width, xmax = left, ymin = floor, ymax = 0;
            for (int y = 0; y <= floor + 1; y++)
            for (int x = left; x < rect.width; x++)
            {
                Vector2 center = new(x + .5f, y + .5f);
                Color32 color = BodyPixel(x, y, center - hand);
                Vector2 d = center - heel;
                float u = Vector2.Dot(d, axis) / length, v = Vector2.Dot(d, normal) / width + .5f;
                if (u >= 0 && u < 1 && v >= 0 && v < 1) color = KarmaSwordWeaponPaint.SteelOver(color, u, v);
                if (color.a < 5) continue;
                composed[y * stride + x - left] = color;
                xmin = Mathf.Min(xmin, x); xmax = Mathf.Max(xmax, x);
                ymin = Mathf.Min(ymin, y); ymax = Mathf.Max(ymax, y);
            }
            var ink = new RectInt(xmin, ymin, xmax - xmin + 1, ymax - ymin + 1);
            var pixels = new Color32[ink.width * ink.height];
            for (int y = 0; y < ink.height; y++)
                Array.Copy(composed, (ymax - y) * stride + xmin - left, pixels, y * ink.width, ink.width);
            return new Cel { source = source, ink = ink, pixels = pixels, ppu = ppu,
                pivot = new Vector2((source.pivot.x * rawScale.x - xmin) / ink.width, (ymax + 1f - floor) / ink.height) };
        }

        static void Pack(AssetImportContext ctx, List<Cel> cels)
        {
            const int columns = 3, margin = 4;
            var slots = new Rect[cels.Count];
            int width = 0, top = 0;
            for (int first = 0; first < cels.Count; first += columns)
            {
                int x = margin, height = 0;
                for (int i = first; i < Mathf.Min(first + columns, cels.Count); i++)
                {
                    var size = cels[i].ink.size;
                    slots[i] = new Rect(x, top + margin, size.x, size.y);
                    x += size.x + 2 * margin;
                    height = Mathf.Max(height, size.y);
                }
                width = Mathf.Max(width, x);
                top += height + 2 * margin;
            }
            // DXT blocks are 4x4. The clear margins keep adjacent poses out of bilinear samples.
            var atlas = new Texture2D((width + 3) & ~3, (top + 3) & ~3, TextureFormat.RGBA32, false);
            atlas.name = "Ward revival"; atlas.wrapMode = TextureWrapMode.Clamp; atlas.filterMode = FilterMode.Bilinear;
            atlas.SetPixels32(new Color32[atlas.width * atlas.height]);
            for (int i = 0; i < cels.Count; i++)
                atlas.SetPixels32((int)slots[i].x, (int)slots[i].y, cels[i].ink.width, cels[i].ink.height, cels[i].pixels);
            atlas.Apply(false); ctx.AddObjectToAsset("atlas", atlas);
            var result = ScriptableObject.CreateInstance<KarmaArtResource>();
            result.frames = new Sprite[2 * cels.Count];
            for (int i = 0; i < cels.Count; i++)
            {
                var cel = cels[i];
                var sprite = Sprite.Create(atlas, slots[i], cel.pivot, cel.ppu, 0, SpriteMeshType.FullRect);
                sprite.name = cel.source.name; ctx.AddObjectToAsset(sprite.name, sprite);
                result.frames[2 * i] = cel.source; result.frames[2 * i + 1] = sprite;
            }
            atlas.Compress(true); atlas.Apply(false, true);
            result.name = "Ward revival"; ctx.AddObjectToAsset("poses", result); ctx.SetMainObject(result);
        }
    }
}
