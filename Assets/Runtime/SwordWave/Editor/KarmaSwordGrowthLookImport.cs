using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace KarmaPrototype.EditorTools
{
    // The opening still belongs to the neutral guardian. Build private SwordWave
    // render sprites so the other two inheritance routes keep their own artwork.
    [ScriptedImporter(4, "swordlook")]
    sealed class KarmaSwordGrowthLookImport : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var frames = new List<Sprite>();
            foreach (string input in KarmaSwordWeaponPaint.Sources) ctx.DependsOnSourceAsset(input);
            foreach (string name in File.ReadAllLines(ctx.assetPath))
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                string path = "Assets/Arts/" + name + ".png";
                ctx.DependsOnArtifact(path);
                if (name.StartsWith("Reference/Wave", StringComparison.Ordinal))
                {
                    AddSwordCarry(ctx, name, path, frames);
                    continue;
                }
                var original = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                string key = name == "Reference/Neutral_Idle" ? "Neutral/Neutral_Idle" : name;
                var raw = KarmaSwordWeaponPaint.Read(path);
                Texture2D copy;
                try
                {
                    KarmaSwordWeaponPaint.Apply(raw, importer, key);
                    int width = original.width, height = original.height;
                    // Block compression needs complete 4x4 blocks. Padding the top and
                    // right preserves every original sprite rectangle and pivot.
                    copy = new Texture2D((width + 3) & ~3, (height + 3) & ~3, TextureFormat.RGBA32, original.mipmapCount > 1);
                    if (width == raw.width && height == raw.height)
                        copy.SetPixels32(0, 0, width, height, raw.GetPixels32());
                    else
                    {
                        var scaled = new Color32[width * height];
                        for (int y = 0; y < height; y++)
                            for (int x = 0; x < width; x++)
                                scaled[y * width + x] = raw.GetPixelBilinear((x + .5f) / width, (y + .5f) / height);
                        copy.SetPixels32(0, 0, width, height, scaled);
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(raw); }
                copy.name = original.name; copy.filterMode = original.filterMode; copy.wrapMode = original.wrapMode;
                copy.Apply(true, false);
                ctx.AddObjectToAsset(name + "/texture", copy);
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                foreach (var source in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name, StringComparer.Ordinal))
                {
                    var sprite = Sprite.Create(copy, source.rect, source.pivot / source.rect.size, source.pixelsPerUnit, 0,
                        settings.spriteMeshType, source.border);
                    sprite.name = source.name; ctx.AddObjectToAsset(name + "/" + sprite.name, sprite);
                    frames.Add(source); frames.Add(sprite);
                }
                copy.Compress(true);
                copy.Apply(false, true);
            }
            var result = ScriptableObject.CreateInstance<KarmaArtResource>();
            result.frames = frames.ToArray();
            result.name = "SwordWave opening";
            ctx.AddObjectToAsset("drawings", result); ctx.SetMainObject(result);
        }

        static Color32 Over(Color32 front, Color32 back)
        {
            if (front.a == 0) return back;
            if (front.a == 255 || back.a == 0) return front;
            float a = front.a / 255f, b = (1-a) * back.a / 255f;
            var c = Color32.Lerp(back, front, a / (a+b));
            c.a = (byte)Mathf.RoundToInt((a+b)*255);
            return c;
        }

        static void AddSwordCarry(AssetImportContext ctx, string name, string reference, List<Sprite> frames)
        {
            string form = Path.GetFileNameWithoutExtension(reference).Replace("_Idle", "");
            string path = "Assets/Arts/SwordWave/" + form + "/Idle.png";
            ctx.DependsOnArtifact(path);
            ctx.DependsOnSourceAsset("Assets/Runtime/SwordWave/Visuals/KarmaCharacterAnimator.SwordLocomotion.cs");
            ctx.DependsOnSourceAsset("Assets/Runtime/SwordWave/Editor/KarmaSwordGrowthLookImport.cs");
            var source = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var body = KarmaSwordWeaponPaint.Read(path);
            try
            {
                KarmaSwordBodyPaletteImport.GradeTexture(body, importer, "Idle", reference);
                var carry = KarmaCharacterAnimator.SwordCarry(form);
                Vector2 heel = new(carry.heel.x, body.height-carry.heel.y);
                Vector2 axis = (carry.heel-carry.pommel).normalized; axis.y = -axis.y;
                Vector2 cross = new(-axis.y,axis.x);
                var original = body.GetPixels32();
                KarmaSwordWeaponPaint.Apply(body, importer, form + "/Idle", false);
                var pixels = body.GetPixels32();
                // The Ward painting's bowed upper edge runs outside the narrow weapon
                // socket mask. Clear the entire original blade before laying down new steel.
                var old = KarmaSwordWeaponPaint.PaintedBlade(form+"/Idle", "Idle_0");
                float oldTip = old.tip.x;
                float bow = form == "WaveWard" ? 14 : 5;
                for (int x=(int)old.heel.x-8; x<Mathf.Min(body.width,oldTip+23); x++)
                {
                    float t = Mathf.InverseLerp(old.heel.x,oldTip,x);
                    float center = Mathf.Lerp(carry.heel.y,old.tip.y,t) + 4*t*(1-t)*bow;
                    float radius = Mathf.Lerp(28,11,Mathf.InverseLerp(.67f,1,t));
                    int low = body.height-1-Mathf.CeilToInt(center+radius);
                    int high = body.height-1-Mathf.FloorToInt(center-radius);
                    for (int y=low;y<=high;y++)
                    {
                        Vector2 offset = new Vector2(x+.5f,y+.5f)-heel;
                        if (Vector2.Dot(offset,axis)<0) continue;
                        if (original[y*body.width+x].a == 0) { pixels[y*body.width+x]=default; continue; }
                        // Extend the adjacent coat panel or transparent background into
                        // the cutout. Sampling outward along the panel preserves its hem.
                        int edge = y < (low+high)*.5f ? low-1 : high+1;
                        int panelX = Mathf.Clamp(x+Mathf.RoundToInt((y-edge)*.32f),0,body.width-1);
                        pixels[y*body.width+x]=original[edge*body.width+panelX];
                    }
                }
                // Keep the actual hand, wrap and brass collar. The shared brush supplies
                // only the new steel on this pose, starting at the opening in that collar.
                for (int y = Mathf.Max(0,(int)heel.y-60); y < Mathf.Min(body.height,(int)heel.y+155); y++)
                for (int x = Mathf.Max(0,(int)carry.pommel.x-60); x < Mathf.Min(body.width,(int)heel.x+60); x++)
                {
                    Vector2 offset = new Vector2(x+.5f,y+.5f)-heel;
                    if (Vector2.Dot(offset,axis) <= 0) pixels[y*body.width+x] = original[y*body.width+x];
                }
                body.SetPixels32(pixels);
                const int width = 896, height = 576, ppu = 192;
                Vector2 pivot = new(470, 8);
                float density = source.pixelsPerUnit * body.height / source.rect.height;
                Vector2 sourcePivot = source.pivot / source.rect.size * new Vector2(body.width, body.height);
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, true);
                var cell = new Color32[width * height];
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    Vector2 pt = sourcePivot + (new Vector2(x + .5f, y + .5f) - pivot) * (density / ppu);
                    Color32 color = pt.x < 0 || pt.x >= body.width || pt.y < 0 || pt.y >= body.height ? default :
                        (Color32)body.GetPixelBilinear((pt.x + .5f) / body.width, (pt.y + .5f) / body.height);
                    cell[y * width + x] = DrawSteel(color, pt - heel, axis, cross, carry.length * density);
                }
                texture.SetPixels32(cell);
                frames.Add(AssetDatabase.LoadAssetAtPath<Sprite>(reference));
                var ready = Sprite.Create(texture, new Rect(0, 0, width, height), pivot / new Vector2(width, height), ppu, 0, SpriteMeshType.FullRect);
                ready.name = form + "_Ready";
                ctx.AddObjectToAsset(name + "/" + frames[0].name, ready);
                frames.Add(ready);
                FinishTexture(ctx, name + "/texture", form + " Sword Carry", texture);
                AddOriginalWalk(ctx, form, reference, frames, body);
            }
            finally { UnityEngine.Object.DestroyImmediate(body); }
        }

        static Color32 DrawSteel(Color32 color, Vector2 offset, Vector2 axis, Vector2 cross, float length)
        {
            float along = Vector2.Dot(offset, axis), side = Vector2.Dot(offset, cross);
            float thickness = length * KarmaSwordWeaponPaint.SteelAspect;
            if (along < -1 || along > length || Mathf.Abs(side) >= thickness * .5f) return color;
            return KarmaSwordWeaponPaint.SteelOver(color, Mathf.Max(0, along / length), .5f - side / thickness);
        }

        static void FinishTexture(AssetImportContext ctx, string key, string label, Texture2D texture)
        {
            texture.name = label;
            texture.filterMode = FilterMode.Trilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.Apply(true, false);
            texture.Compress(true);
            texture.Apply(false, true);
            ctx.AddObjectToAsset(key, texture);
        }

        // Outline of the forward glove and fittings on each original Idle. Coordinates
        // are relative to the open brass collar. The base form also carries a tassel.
        static Vector2[] GripOutline(string form) => form switch {
            "Wave" => new Vector2[] {
                new(-133,-108),new(-101,-119),new(-88,-110),new(-78,-87),new(-47,-52),new(-32,-35),
                new(-22,-46),new(-7,-48),new(10,-37),new(15,-21),new(0,21),new(-10,34),new(-25,32),new(-44,23),
                new(-48,4),new(-64,10),new(-101,3),new(-117,-7),new(-168,-32),new(-176,-39),
                new(-181,-3),new(-180,1),new(-179,12),new(-183,23),new(-178,30),new(-168,56),
                new(-165,101),new(-173,111),new(-198,112),new(-208,105),new(-208,66),new(-202,39),
                new(-196,25),new(-200,14),new(-200,4),new(-195,-4),new(-197,-48),new(-196,-67),
                new(-183,-86),new(-170,-90),new(-154,-83),new(-151,-76),new(-126,-67),new(-119,-65) },
            "WaveRise" => new Vector2[] {
                new(-123,-103),new(-108,-111),new(-78,-112),new(-70,-101),new(-66,-84),new(-44,-66),new(-28,-43),
                new(-20,-47),new(-4,-46),new(10,-36),new(16,-22),new(1,23),new(-8,35),new(-29,31),
                new(-45,19),new(-46,3),new(-61,14),new(-88,9),new(-112,2),new(-122,-12),
                new(-162,-29),new(-172,-40),new(-184,-42),new(-194,-51),new(-197,-69),new(-188,-84),
                new(-171,-92),new(-156,-86),new(-148,-78),new(-124,-70) },
            "WaveFinal" => new Vector2[] {
                new(-87,-116),new(-69,-126),new(-40,-117),new(-32,-107),new(-34,-85),new(-23,-63),new(-16,-41),
                new(-6,-45),new(9,-42),new(21,-32),new(25,-20),new(8,26),new(-2,36),new(-25,32),new(-40,20),
                new(-43,5),new(-49,17),new(-77,11),new(-103,2),new(-109,-13),new(-139,-25),
                new(-153,-34),new(-162,-35),new(-171,-47),new(-171,-65),new(-162,-80),new(-148,-88),
                new(-134,-87),new(-122,-82),new(-116,-72),new(-93,-63) },
            _ => throw new InvalidDataException(form)
        };

        static bool Inside(Vector2 p, Vector2[] polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                var a = polygon[i]; var b = polygon[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)
                    inside = !inside;
            }
            return inside;
        }

        // Clear the old fist at the wrist seam and the projecting wrapped handle.
        static readonly Vector2[] trailingGrip = {
            new(-28,5),new(-15,-10),new(-6,-24),new(3,-42),new(10,-55),new(35,-45),
            new(72,-81),new(86,-84),new(97,-72),new(94,-58),new(40,-10),new(24,13),new(12,25),new(-17,19)
        };

        static void AddOriginalWalk(AssetImportContext ctx, string form, string reference, List<Sprite> frames, Texture2D idle)
        {
            string path = "Assets/Arts/SwordWave/" + form + "/Move.png";
            ctx.DependsOnArtifact(path);
            var original = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name, StringComparer.Ordinal).ToArray();
            var source = KarmaSwordWeaponPaint.Read(path);
            try
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                KarmaSwordBodyPaletteImport.GradeTexture(source, importer, "Move", reference);
                var image = source.GetPixels32();
                var carry = KarmaCharacterAnimator.SwordCarry(form);
                Vector2 axis = (carry.heel - carry.pommel).normalized;
                Vector2 cross = new(axis.y, -axis.x);
                bool ward = form == "WaveWard";
                var grip = ward ? null : GripOutline(form);
                float gripScale = form == "WaveFinal" ? .54f : .51f;
                // Keep the source cell height, pivot, PPU and body pixels. The extra
                // transparent space at the right fits the horizontal reach of the tip.
                const int cell = 768, width = 896;
                var atlas = new Texture2D(width * 3, cell * 2, TextureFormat.RGBA32, true);
                var paint = new Color32[width * cell];
                for (int i = 0; i < original.Length; i++)
                {
                    var art = original[i];
                    var old = KarmaSwordWeaponPaint.PaintedBlade(form + "/Move", art.name);
                    var oldBlade = KarmaSwordWeaponPaint.MoveBladeMask(form + "/Move", art.name);
                    Vector2 oldAxis = (old.tip - old.heel).normalized;
                    Vector2 oldCross = new(-oldAxis.y, oldAxis.x);
                    var mount = KarmaCharacterAnimator.SwordWalkHeel(form, i);
                    float ratio = cell / art.rect.height, ppu = art.pixelsPerUnit * ratio;
                    Vector2 pivot = art.pivot * ratio;
                    int left = cell * (i % 3), top = cell * (i / 3);
                    Color32 Original(int x, int y) => x < 0 || x >= cell || y < 0 || y >= cell
                        ? default : image[(source.height - 1 - top - y) * source.width + left + x];
                    float length = carry.length * ppu;
                    for (int y = 0; y < cell; y++)
                    {
                        // Only the original hanging tassel occupies a short, isolated
                        // ink run here. Stop at the wide robe if it crosses this row.
                        int tasselLeft = 1, tasselRight = 0;
                        if (form == "Wave" && y > old.heel.y + 7 && y < old.heel.y + 120)
                        {
                            int seed = Mathf.RoundToInt(old.heel.x);
                            while (seed <= old.heel.x + 19 && Original(seed, y).a < 48) seed++;
                            if (seed <= old.heel.x + 19)
                            {
                                int l = seed, r = seed;
                                while (Original(l-1, y).a > 12) l--;
                                while (Original(r+1, y).a > 12) r++;
                                if (r-l <= 38) { tasselLeft = l-1; tasselRight = r+1; }
                            }
                        }
                        for (int x = 0; x < width; x++)
                        {
                            Vector2 pt = new(x + .5f, y + .5f);
                            Vector2 d = pt - old.heel;
                            Color32 color = Original(x, y);
                            if (color.a != 0 && oldBlade(pt) is Vector2 edge)
                                color = ward ? Original(Mathf.FloorToInt(edge.x), Mathf.FloorToInt(edge.y)) : default;
                            // Several trailing swords taper past their last measured steel
                            // socket. Their ink ends in empty space below and behind the coat.
                            if (!ward && pt.x < old.tip.x + 7 && pt.y > old.tip.y - 7 &&
                                Mathf.Abs(Vector2.Dot(pt - old.tip, oldCross)) < 28)
                                color = default;
                            if (!ward && d.x >= -32 && d.x <= 98 && d.y >= -85 && d.y <= 120)
                            {
                                if (Inside(d, trailingGrip) || (d - new Vector2(0, -2)).sqrMagnitude < 25 * 25 ||
                                    x >= tasselLeft && x <= tasselRight)
                                {
                                    color = default;
                                    // The Rise grip crosses the hanging blue sash.
                                    if (form == "WaveRise" && d.x > 47)
                                    {
                                        var ribbon = Original(x - 2, y + 35);
                                        if (ribbon.b > ribbon.r && ribbon.a > 0) color = ribbon;
                                    }
                                }
                            }
                            Vector2 fromHeel = pt - mount;
                            if (!ward && fromHeel.x >= -110 && fromHeel.x <= 15 && fromHeel.y >= -70 && fromHeel.y <= 62)
                            {
                                Vector2 at = fromHeel / gripScale;
                                if (Inside(at, grip))
                                {
                                    var uv = carry.heel + at;
                                    var glove = (Color32)idle.GetPixelBilinear(uv.x / idle.width, 1 - uv.y / idle.height);
                                    color = Over(glove, color);
                                }
                            }
                            paint[(cell - 1 - y) * width + x] = DrawSteel(color, fromHeel, axis, cross, length);
                        }
                    }
                    var rect = new Rect(i % 3 * width, (1 - i / 3) * cell, width, cell);
                    atlas.SetPixels32((int)rect.x, (int)rect.y, width, cell, paint);
                    var pose = Sprite.Create(atlas, rect, pivot / rect.size, ppu, 0, SpriteMeshType.FullRect);
                    pose.name = form + "_Move_" + i.ToString("00");
                    ctx.AddObjectToAsset(pose.name, pose);
                    frames.Add(pose);
                }
                FinishTexture(ctx, form + "/walk", form + " Forward Move", atlas);
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }
    }
}
