using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using KarmaPrototype;
using UnityEditor;
using UnityEngine;

public static class KarmaSwordBodyFrameChecks
{
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static object Call(KarmaCharacterAnimator actor, string method, params object[] args)
        => typeof(KarmaCharacterAnimator).GetMethod(method, Instance).Invoke(actor, args);

    [MenuItem("K4RMA/검기형/스킬 갑옷 색상 검사")]
    public static void CheckArmourPalette()
        => CheckArmourPalette(new[] { "Wave", "WaveRise", "WaveWard", "WaveFinal" }, null);

    public static void CheckInheritedAttackPalette()
        => CheckArmourPalette(new[] { "WaveRise", "WaveWard", "WaveFinal" },
            new[] { "BasicDowncut", "SW01Cast", "CastDowncut" });

    static void CheckArmourPalette(string[] forms, string[] selectedMotions)
    {
        int checkedFrames = 0, maxError = 0;
        var mismatches = new List<string>();
        foreach (string form in forms)
        {
            var reference = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Arts/Reference/" + form + "_Idle.png");
            var referencePixels = ReadPixels(reference.texture);
            var target = MaterialMedian(referencePixels, reference.texture.width, reference.rect, true);
            string folder = "Assets/Arts/SwordWave/" + form + "/";
            IEnumerable<string> motions = selectedMotions ?? new[] { "Idle", "Move", "Backstep", "Guard", "Windup", "FollowThrough",
                "BasicDowncut", "CastWindup", "CastDowncut", "SW02Downcut", "SW01Cast", "GroundLift", "GroundReverse", "GroundPlunge", "ShieldRaise",
                "SWBasic", "SWBasicRanged", "SW01", "SW02", "SW03", "SW04", "SW05" };
            if (selectedMotions == null && form == "WaveRise")
            {
                motions = System.IO.Directory.GetFiles(folder, "*.png").Select(System.IO.Path.GetFileNameWithoutExtension);
                try { CheckWaveRiseEquipment(reference, referencePixels); }
                catch (InvalidOperationException e) { mismatches.Add(e.Message); }
            }
            var paths = motions.Select(motion => folder + motion + ".png");
            if (selectedMotions == null && form == "WaveFinal")
                paths = paths.Append("Assets/Arts/SwordWave/Resources/SwordWave/WaveFinal/SW05.png");
            foreach (string path in paths)
            {
                if (!System.IO.File.Exists(path) && selectedMotions == null) continue;
                var frames = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Where(s => s.name != "BasicBlade").ToArray();
                if (frames.Length == 0) throw new InvalidOperationException(path + " has no body sprites");
                var pixels = ReadPixels(frames[0].texture);
                if ((form == "WaveWard" || form == "WaveFinal") && path.EndsWith("/CastDowncut.png", StringComparison.Ordinal))
                    CheckCastShield(pixels, frames[0].texture.width, form);
                foreach (var frame in frames)
                {
                    var actual = MaterialMedian(pixels, frame.texture.width, frame.rect, true);
                    int error = Mathf.Max(Math.Abs(actual.r - target.r), Math.Abs(actual.g - target.g), Math.Abs(actual.b - target.b));
                    if (error > 15) mismatches.Add(path + "/" + frame.name + " armour " + actual + ", idle " + target);
                    maxError = Math.Max(maxError, error);
                    checkedFrames++;
                }
            }
        }
        if (mismatches.Count > 0) throw new InvalidOperationException(string.Join("\n", mismatches));
        Debug.Log($"Sword armour palette passed: {checkedFrames} imported body drawings, maximum RGB channel difference {maxError}/255.");
    }

    static void CheckCastShield(Color32[] pixels, int width, string form)
    {
        // Probe the new inner face and the vacated outer rim at each form's own atlas coordinates.
        (int, Vector2Int, Vector2Int)[] probes = form == "WaveWard" ? new (int, Vector2Int, Vector2Int)[] {
            (1, new(281,167), new(342,178)), (2, new(279,167), new(337,172)),
            (6, new(238,75), new(260,155)), (13, new(316,286), new(367,284))
        } : new (int, Vector2Int, Vector2Int)[] {
            (1, new(323,151), new(370,170)), (2, new(316,150), new(362,154)),
            (6, new(284,75), new(321,146)), (15, new(335,186), new(382,224))
        };
        foreach (var (cell, inside, outside) in probes)
        {
            int Alpha(Vector2Int point)
            {
                int x = (cell % 4 * 512 + point.x) * width / 2048;
                int y = (cell / 4 * 512 + point.y) * width / 2048;
                return pixels[(width - 1 - y) * width + x].a;
            }
            if (Alpha(inside) < 200 || Alpha(outside) > 45)
                throw new InvalidOperationException(form + " SW02 shield mount at cell " + cell);
        }
    }

    public static void CheckCastShield(Texture2D texture, string form)
        => CheckCastShield(ReadPixels(texture), texture.width, form);

    public static void CheckRainAppearance(Sprite[] frames)
    {
        var pixels = ReadPixels(frames[0].texture);
        CheckRainArmourPaint(frames, pixels);
        foreach (string name in new[] { "SwordRain_03", "SwordRain_04" })
        {
            var sprite = frames.Single(f => f.name == name);
            var (heel, tip) = KarmaPrototype.EditorTools.KarmaSwordWeaponPaint.PaintedBlade("Rain/SW05", name);
            Rect cell = sprite.rect;
            float scale = cell.width / 512f;
            // The exposed pommel, blade root and point share the same centre line.
            foreach (float fraction in new[] { -.23f, .08f, .2f, .8f, .87f, .94f })
            {
                int x = Mathf.FloorToInt(Mathf.LerpUnclamped(heel.x, tip.x, fraction) * scale);
                float u = ((x + .5f) / scale - heel.x) / (tip.x - heel.x);
                float centre = Mathf.LerpUnclamped(heel.y, tip.y, u) * scale;
                int top = int.MaxValue, bottom = -1;
                for (int y = Mathf.Max(0, Mathf.FloorToInt(centre - 9 * scale));
                     y < Mathf.Min(cell.height, centre + 9 * scale); y++)
                {
                    int row = ((int)cell.yMax - 1 - y) * sprite.texture.width + (int)cell.xMin;
                    if (pixels[row + x].a < 128) continue;
                    top = Mathf.Min(top, y);
                    bottom = y;
                }
                if (bottom < 0 || Mathf.Abs((top + bottom + 1) * .5f - centre) > 1.25f)
                    throw new InvalidOperationException($"{sprite.name} at {fraction:P0}: edges {top}..{bottom}, expected centre {centre:F1}");
            }
        }
        // Measure the exposed dark hem between the boots, relative to the
        // belt and floor of each pose. A short coat changes this by ~0.12.
        float Hem(Sprite sprite, int centre, int belt)
        {
            var cell = sprite.rect;
            float density = cell.height / 512;
            int start = (int)cell.xMin, bottom = (int)cell.yMin, floor = -1, hem = -1;
            for (int y = 0; y < (int)cell.height && hem < 0; y++)
            {
                int row = (bottom + y) * sprite.texture.width + start;
                for (int x = 0; x < (int)cell.width; x++)
                {
                    if (pixels[row + x].a < 128) continue;
                    if (floor < 0) floor = y;
                    if (Mathf.Abs((x + .5f) / density - centre) <= 2.5f) { hem = y; break; }
                }
            }
            if (floor < 0 || hem < 0) throw new InvalidOperationException("Missing armour on " + sprite.name);
            float beltHeight = (512 - belt) * density;
            return (beltHeight - hem) / (beltHeight - floor);
        }
        float raised = Hem(frames[5], 323, 271);
        foreach (var (frame, centre, belt) in new[] { (4,288,200), (6,233,204), (7,245,202),
                     (8,249,205), (12,264,205), (9,309,205) })
        {
            float ratio = Hem(frames[frame], centre, belt);
            if (Mathf.Abs(ratio - raised) > .035f)
                throw new InvalidOperationException($"{frames[frame].name} coat covers {ratio:P1} of the leg; raised pose {raised:P1}");
        }
    }

    // Compare the painted shield and ankle joint at equivalent points on the
    // overhead drawing. A palette median alone cannot detect a swapped armour plate.
    static void CheckRainArmourPaint(Sprite[] frames, Color32[] pixels)
    {
        Sprite raised = frames.Single(f => f.name == "SwordRain_06");
        Color32 Sample(Sprite frame, Vector2 point)
        {
            var rect = frame.rect;
            int x = (int)rect.xMin + Mathf.FloorToInt(point.x * rect.width / 512);
            int y = (int)rect.yMax - 1 - Mathf.FloorToInt(point.y * rect.height / 512);
            return pixels[y * frame.texture.width + x];
        }
        int Difference(Color32 a, Color32 b) =>
            Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b);

        var poses = new (string name, Vector2 shield, Vector2 across, Vector2 along, Rect shin)[] {
            ("SwordRain_05", new(359,218), new(-27,12), new(-26,-64), default),
            ("SwordRain_07", new(290,192), new(-27,10), new(-22,-64), new(119,365,26,24)),
            ("SwordRain_08", new(312,199), new(-28,15), new(-28,-62), new(144,363,23,24)),
            ("SwordRain_09", new(312,201), new(-27,14), new(-32,-63), new(145,364,23,23)),
            ("SwordRain_10", new(330,208), new(-29,12), new(-22,-58), new(154,364,25,23)),
            ("SwordRain_14", new(369,204), new(-25,11), new(-28,-64), new(198,359,25,23))
        };
        var gold = MaterialMedian(pixels, raised.texture.width, raised.rect, true);
        foreach (var pose in poses)
        {
            Sprite frame = frames.Single(f => f.name == pose.name);
            float shield = 0, shin = 0;
            for (int y = 0; y < 12; y++)
            for (int x = 0; x < 12; x++)
            {
                Vector2 t = new((x + .5f) / 12, (y + .5f) / 12);
                float u = Mathf.Lerp(-.6f, .6f, t.x), v = Mathf.Lerp(-.7f, -.05f, t.y);
                shield += Difference(Sample(raised, new Vector2(403,283) + u * new Vector2(-30,12) + v * new Vector2(-28,-70)),
                    Sample(frame, pose.shield + u * pose.across + v * pose.along));
                if (pose.shin.width > 0)
                    shin += Difference(Sample(raised, Rect.NormalizedToPoint(new Rect(211,428,25,23), t)),
                        Sample(frame, Rect.NormalizedToPoint(pose.shin, t)));
            }
            var colour = MaterialMedian(pixels, frame.texture.width, frame.rect, true);
            if (shield / 432 > 11 || shin / 432 > 20 || Difference(colour, gold) > 12)
                throw new InvalidOperationException($"{frame.name} armour mismatch. Shield {shield/432:F1}, greave {shin/432:F1}, brass {colour} vs {gold}");
        }
    }

    // Measure the imported silhouette in two separate bands. A helmet-only fix can
    // otherwise pass while the breastplate still expands on the same drawing.
    [MenuItem("K4RMA/검기형/검사/기본형·상승 계승형 발사 상체")]
    public static void CheckUnshieldedCastArmour()
    {
        foreach (string form in new[] { "Wave", "WaveRise" })
        {
            bool rise = form == "WaveRise";
            var volley = KarmaArtResource.Frames("SwordWave/Volley/" + form).Single(s => s.name == "SW01_00");
            var cast = Resources.Load<KarmaSwordBasicArt>("SwordWave/Cast/" + form).poses
                .Single(s => s.name == (rise ? "SW02Downcut_05" : "SW02Downcut_01"));
            Check(volley, rise ? new(433,131) : new(417,125), rise ? 680 : 640,
                rise ? 2703 : 2748, rise ? 6277 : 5610);
            Check(cast, rise ? new(258,125) : new(123,139), rise ? 512 : 440,
                rise ? 2333 : 2649, rise ? 7106 : 5451);
        }
        Debug.Log("PASS: Wave and WaveRise imported helmet and breastplate silhouettes");

        static void Check(Sprite sprite, Vector2 centre, int sourceWidth, int helmet, int chest)
        {
            var rect = sprite.rect;
            float density = rect.width / sourceWidth;
            var pixels = ReadPixels(sprite.texture);
            void Band(int radius, int top, int bottom, int expected)
            {
                int count = 0;
                for (int y = Mathf.RoundToInt((centre.y + top) * density); y < Mathf.RoundToInt((centre.y + bottom) * density); y++)
                for (int x = Mathf.RoundToInt((centre.x - radius) * density); x < Mathf.RoundToInt((centre.x + radius) * density); x++)
                    if (pixels[((int)rect.yMax - 1 - y) * sprite.texture.width + (int)rect.x + x].a >= 128) count++;
                float coverage = count / (density * density);
                if (Mathf.Abs(coverage / expected - 1) > .03f)
                    throw new InvalidOperationException($"{sprite.name}: armour band {top}..{bottom} covers {coverage:F0} pixels, expected {expected}");
            }
            Band(40, -55, 14, helmet);
            Band(95, 34, 92, chest);
        }
    }

    public static float HelmetToSole(Sprite sprite, float helmetX)
    {
        var area = sprite.rect;
        var rect = new RectInt((int)area.x, (int)area.y, (int)area.width, (int)area.height);
        var texture = sprite.texture;
        int stride = texture.width;
        var pixels = ReadPixels(texture);
        int left = Mathf.RoundToInt((helmetX - .035f) * rect.width);
        int right = Mathf.RoundToInt((helmetX + .035f) * rect.width);
        int sole = rect.height, crest = -1;
        for (int y = 0; y < rect.height; y++)
        for (int x = 0; x < rect.width; x++)
        {
            if (pixels[(rect.y + y) * stride + rect.x + x].a < 96) continue;
            sole = Mathf.Min(sole, y);
            if (x >= left && x <= right) crest = Mathf.Max(crest, y);
        }
        if (crest <= sole) throw new InvalidOperationException("Missing helmet or sole on " + sprite.name);
        return (crest - sole + 1) / sprite.pixelsPerUnit;
    }

    static Color32[] ReadPixels(Texture2D texture)
    {
        var target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        var image = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
        bool writeSRGB = GL.sRGBWrite;
        try
        {
            GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Graphics.Blit(texture, target);
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
            return image.GetPixels32();
        }
        finally
        {
            GL.sRGBWrite = writeSRGB;
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
            RenderTexture.ReleaseTemporary(target);
        }
    }

    public static void CheckOriginalWalk(string form, Sprite[] poses)
    {
        var originals = KarmaArtResource.Frames("Motions12/" + form + "/Move");
        var carry = KarmaCharacterAnimator.SwordCarry(form);
        var idle = Resources.Load<KarmaSwordBasicArt>("SwordWave/Basic/"+form).idle;
        var ready = poses[1];
        var readyPixels = ReadPixels(ready.texture);
        Vector2 Local(Vector2 point)
        {
            var pixel = Vector2.Scale(point / carry.cell, idle.rect.size);
            return (new Vector2(pixel.x,idle.rect.height-pixel.y)-idle.pivot)/idle.pixelsPerUnit;
        }
        Color32 ReadyPixel(Vector2 local)
        {
            var pixel = ready.rect.min + ready.pivot + local * ready.pixelsPerUnit;
            return readyPixels[Mathf.FloorToInt(pixel.y)*ready.texture.width+Mathf.FloorToInt(pixel.x)];
        }
        Vector2 direction = (carry.heel-carry.pommel).normalized;
        var tip = ReadyPixel(Local(carry.heel)+new Vector2(direction.x,-direction.y)*carry.length*.92f);
        if (tip.a<160 || Mathf.Max(tip.r,tip.g,tip.b)<70 ||
            form=="WaveWard" && ReadyPixel(Local(new Vector2(1018,902))).a>32)
            throw new InvalidOperationException(form+" standing blade painting changed");
        var atlas = poses[2].texture;
        var pixels = ReadPixels(atlas);
        var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            string path = AssetDatabase.GetAssetPath(originals[0].texture);
            if (!ImageConversion.LoadImage(source, System.IO.File.ReadAllBytes(path))) throw new InvalidOperationException(path);
            var raw = source.GetPixels32();
            for (int i = 0; i < originals.Length; i++)
            {
                var pose = poses[i + 2];
                var reference = originals[i];
                if ((pose.pivot / pose.pixelsPerUnit - reference.pivot / reference.pixelsPerUnit).magnitude > .001f ||
                    Mathf.Abs(pose.rect.height / pose.pixelsPerUnit - reference.rect.height / reference.pixelsPerUnit) > .001f)
                    throw new InvalidOperationException(pose.name + " changed the walking drawing scale or pivot");
                int left = (int)pose.rect.x, top = (int)pose.rect.yMax - 1;
                Color32 Pixel(int x, int y) => pixels[(top-y)*atlas.width+left+x];
                int count = 0, errors = 0;
                // Trace the original upper silhouette and both boots on every frame.
                for (int y=20; y<760; y+=2)
                {
                    if (y>=290 && y<654) continue;
                    for (int x=0; x<768; x+=2)
                    {
                        if (y >= 654 && x < 128) continue; // The original Rise blade also trails into this corner.
                        byte before = raw[(source.height-1-(i/3*768+y))*source.width+i%3*768+x].a;
                        byte after = Pixel(x,y).a;
                        if (before>128 || after>128) count++;
                        if (Mathf.Abs(before-after)>90) errors++;
                    }
                }
                if (count < 900 || errors > count*.006f) throw new InvalidOperationException(pose.name+" original silhouette changed: "+errors+"/"+count);
                // The backward-pointing part of the old blade was isolated from the
                // character here. A forward tip alone would not catch a second blade.
                if (form != "WaveWard")
                {
                    int remaining = 0;
                    for (int y=560; y<=644; y++)
                    for (int x=10; x<=115; x++)
                        if (Pixel(x,y).a >= 128) remaining++;
                    if (remaining > 5) throw new InvalidOperationException(pose.name+" retained backwards steel: "+remaining);
                }
                var target = KarmaCharacterAnimator.SwordWalkHeel(form,i) + (carry.heel-carry.pommel).normalized * (carry.length*pose.pixelsPerUnit*.92f);
                var steel = Pixel(Mathf.FloorToInt(target.x),Mathf.FloorToInt(target.y));
                if (steel.a<160 || Mathf.Max(steel.r,steel.g,steel.b)<70)
                    throw new InvalidOperationException(pose.name+" missing forward blade");
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(source); }
    }

    // Measure across both toes just above the ground, at the same height in every pose.
    static (float stance, float frontBoot) VolleyFeet(Sprite sprite, Color32[] pixels, float scale)
    {
        var rect = sprite.rect;
        int stride = sprite.texture.width;
        float units = scale / sprite.pixelsPerUnit;
        for (int y = (int)rect.yMin; y < rect.center.y; y++)
        {
            int first = (int)rect.xMax, last = -1;
            for (int x = (int)rect.xMin; x < rect.xMax; x++)
                if (pixels[y * stride + x].a > 96) { first = x; break; }
            if (first == (int)rect.xMax) continue;
            int sample = (y + Mathf.RoundToInt(.065f / units)) * stride;
            first = (int)rect.xMax;
            for (int x = (int)rect.xMin; x < rect.xMax; x++)
                if (pixels[sample + x].a > 96) { first = Math.Min(x, first); last = x; }
            int toe = (first + last) / 2;
            while (toe <= last && pixels[sample + toe].a <= 96) toe++;
            if (toe >= last) break;
            return ((last - first + 1) * units, (last - toe + 1) * units);
        }
        throw new InvalidOperationException("Missing planted boots on " + sprite.name);
    }

    public static void CheckVolleyArmour(string form, KarmaCharacterAnimator actor)
    {
        CheckArmourPalette(new[] { form }, new[] { "SW01Cast" });
        var frames = KarmaArtResource.Frames("SwordWave/Volley/" + form);
        var texture = frames[0].texture;
        var imported = ReadPixels(texture);
        var ready = KarmaArtResource.Frames("SwordWave/Growth/" + form + "Standing")[1];
        var standing = VolleyFeet(ready, ReadPixels(ready.texture), 1);
        var raw = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!ImageConversion.LoadImage(raw, System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(texture))))
                throw new InvalidOperationException("Missing source SW01 sheet for " + form);
            var source = raw.GetPixels32();
            foreach (var sprite in frames.Take(4))
            {
                float scale = (float)Call(actor, "VolleyBodyScale", sprite);
                var feet = VolleyFeet(sprite, imported, scale);
                float extraReach = feet.stance - standing.stance;
                float bootRatio = feet.frontBoot / standing.frontBoot;
                // Stance width follows the source lunge. The source-alpha check
                // below also covers the gap between the boots and the hem.
                if (extraReach < .12f || bootRatio < .70f || bootRatio > 1.18f)
                    throw new InvalidOperationException($"{form}/{sprite.name}: stance {feet.stance:F2} vs Ready {standing.stance:F2}, boot ratio {bootRatio:F2}");
                Debug.Log($"{form}/{sprite.name} stance {feet.stance:F2} vs Ready {standing.stance:F2}, boot ratio {bootRatio:F2}");
                var rect = sprite.rect;
                int changed = 0, painted = 0;
                for (int y = (int)rect.yMin; y < rect.yMin + rect.height / 3; y++)
                for (int x = (int)rect.xMin; x < rect.xMax; x++)
                {
                    int sx = (int)((x + .5f) * raw.width / texture.width);
                    int sy = (int)((y + .5f) * raw.height / texture.height);
                    byte before = source[sy * raw.width + sx].a;
                    byte after = imported[y * texture.width + x].a;
                    if (before >= 128) painted++;
                    if (Math.Abs(before - after) > 96) changed++;
                }
                if (painted == 0 || changed > painted * .01f)
                    throw new InvalidOperationException($"{form}/{sprite.name}: lower armour differs from source at {changed} pixels");
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(raw); }
    }

    static void CheckWaveRiseEquipment(Sprite reference, Color32[] referencePixels)
    {
        var basic = Resources.Load<KarmaSwordBasicArt>("SwordWave/Basic/WaveRise");
        float bladeLength = Vector2.Distance(new Vector2(1264, 1650), new Vector2(36, 2562)) / reference.pixelsPerUnit;
        foreach (string action in new[] { "Basic", "Cast", "Ground" })
        {
            var art = Resources.Load<KarmaSwordBasicArt>("SwordWave/" + action + "/WaveRise");
            var idle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Arts/SwordWave/WaveRise/Idle.png");
            if (art.idle != idle || art.blade != basic.blade || Mathf.Abs(art.bladeLength - bladeLength) > 0.001f)
                throw new InvalidOperationException("Incorrect WaveRise standing art or sword scale in " + action);
        }
        var tex = reference.texture;
        var sample = new Rect(tex.width * 0.09f, tex.height * 0.11f, tex.width * 0.18f, tex.height * 0.17f);
        var expected = MaterialMedian(referencePixels, tex.width, sample, false);
        var blade = basic.blade;
        var actual = MaterialMedian(ReadPixels(blade.texture), blade.texture.width, blade.rect, false);
        if (Mathf.Max(Math.Abs(actual.r - expected.r), Math.Abs(actual.g - expected.g), Math.Abs(actual.b - expected.b)) > 15)
            throw new InvalidOperationException("WaveRise blade " + actual + ", reference steel " + expected);
    }

    [MenuItem("K4RMA/검기형/공격 프레임 색상 연속성 검사")]
    public static void CheckAttackPaint()
    {
        int count = 0, largestDifference = 0;
        foreach (string form in new[] { "Wave", "WaveRise", "WaveWard", "WaveFinal" })
        {
            foreach (string sheet in new[] { "BasicDowncut", "SW01Cast" })
            {
                string path = $"Assets/Arts/SwordWave/{form}/{sheet}.png";
                var raw = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!ImageConversion.LoadImage(raw, System.IO.File.ReadAllBytes(path)))
                        throw new InvalidOperationException("Cannot read " + path);
                    var original = raw.GetPixels32();
                    // BC7 quantizes each block independently. Compare the production grading step before
                    // platform compression. CheckArmourPalette also samples the final GPU texture.
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    KarmaPrototype.EditorTools.KarmaSwordBodyPaletteImport.GradeTexture(raw, importer, sheet,
                        $"Assets/Arts/Reference/{form}_Idle.png");
                    var imported = raw.GetPixels32();
                    var previous = new Dictionary<int, (Color32 paint, Sprite frame)>();
                    int matches = 0;
                    foreach (var sprite in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())
                    {
                        if (sprite.name == "BasicBlade") continue;
                        Rect rect = sprite.rect;
                        float sx = (float)raw.width / sprite.texture.width;
                        float sy = (float)raw.height / sprite.texture.height;
                        rect = Rect.MinMaxRect(rect.xMin * sx, rect.yMin * sy, rect.xMax * sx, rect.yMax * sy);
                        for (int y = (int)rect.yMin; y < rect.yMax; y += 3)
                        for (int x = (int)rect.xMin; x < rect.xMax; x += 3)
                        {
                            int index = y * raw.width + x;
                            var color = original[index];
                            if (color.a < 224 || imported[index].a < 224) continue;
                            int rgb = (color.r << 16) | (color.g << 8) | color.b;
                            if (previous.TryGetValue(rgb, out var prior))
                            {
                                if (prior.frame == sprite) continue;
                                var actual = imported[index];
                                int difference = Mathf.Max(Math.Abs(actual.r - prior.paint.r), Math.Abs(actual.g - prior.paint.g),
                                    Math.Abs(actual.b - prior.paint.b));
                                largestDifference = Math.Max(largestDifference, difference);
                                matches++;
                            }
                            else previous.Add(rgb, (imported[index], sprite));
                        }
                    }
                    if (matches < 100) throw new InvalidOperationException($"Only {matches} matching paint samples in {path}");
                    count += matches;
                }
                finally { UnityEngine.Object.DestroyImmediate(raw); }
            }
        }
        Debug.Log($"Sword attack paint: {count} repeated source colours, maximum graded channel drift {largestDifference}/255");
        if (largestDifference > 3) throw new InvalidOperationException("Attack paint flickered between frames");
    }

    static Color32 MaterialMedian(Color32[] pixels, int width, Rect rect, bool armour)
    {
        int[,] bins = new int[3, 256];
        int count = 0;
        int step = armour ? 3 : 1;
        for (int y = (int)rect.yMin; y < (int)rect.yMax; y += step)
        for (int x = (int)rect.xMin; x < (int)rect.xMax; x += step)
        {
            var p = pixels[y * width + x];
            if (p.a < 224 || (armour && (p.r - p.g < 12 || p.g - p.b < 12))) continue;
            bins[0, p.r]++; bins[1, p.g]++; bins[2, p.b]++;
            count++;
        }
        if (count < 32) throw new InvalidOperationException("Missing material sample in " + rect);
        byte Median(int channel)
        {
            int sum = 0;
            for (int i = 0; i < 256; i++)
            {
                sum += bins[channel, i];
                if (2 * sum >= count) return (byte)i;
            }
            return 255;
        }
        return new Color32(Median(0), Median(1), Median(2), 255);
    }

    [MenuItem("K4RMA/검기형/실제 부활 연결 검사")]
    public static void CheckLiveRevival()
    {
        var game = UnityEngine.Object.FindAnyObjectByType<KarmaGame>();
        if (!EditorApplication.isPlaying || game == null || !game.IsCombat || game.Enemies.Count != 1)
            throw new InvalidOperationException("Start a SwordWave practice encounter before checking revival.");
        var enemy = game.Enemies[0];
        var form = enemy.GetComponentInChildren<KarmaCharacterAnimator>();
        string previous = (string)typeof(KarmaCharacterAnimator).GetField("motionForm", Instance).GetValue(form);
        if (previous != "Wave" && previous != "WaveWard" && previous != "WaveRise")
            throw new InvalidOperationException("Revival requires a non-final SwordWave guardian.");
        game.StartCoroutine(ObserveRevival(game, enemy, previous));
    }

    static System.Collections.IEnumerator ObserveRevival(KarmaGame game, KarmaEnemy enemy, string previous)
    {
        float deadline = Time.realtimeSinceStartup + 75;
        enemy.TakeDamage(enemy.MaxHealth * 100);
        bool chose = false, rested = false, pushed = false, stood = false;
        var rendered = new WaitForEndOfFrame();
        while (!stood && Time.realtimeSinceStartup < deadline)
        {
            yield return rendered;
            if (!chose && game.Phase == RunPhase.Choosing)
            {
                game.Choose(previous == "WaveWard" ? Essence.RisingSlash : Essence.Guard);
                game.ConfirmChoice();
                chose = true;
            }
            if (!game.GuardianInheriting || game.Enemies.Count == 0) continue;
            var actor = game.Enemies[0].GetComponentInChildren<KarmaCharacterAnimator>();
            var sprite = actor.GetComponentInChildren<SpriteRenderer>().sprite;
            if (actor.CurrentPose == "Growth/Revive/0")
            {
                if (sprite != KarmaArtResource.Frames("Motions12/" + previous + "/Death").Last())
                    throw new InvalidOperationException(previous + " stood up before the first push-up");
                rested = true;
            }
            if (actor.CurrentPose == "Growth/Revive/1") pushed |= sprite.name.StartsWith("RevivePush_");
            if (actor.CurrentPose == "Growth/Revive/4") stood = sprite.name.StartsWith("ReviveStand_");
        }
        if (!rested || !pushed || !stood) throw new InvalidOperationException("Incomplete live revival: " + previous);
        Debug.Log("Sword live revival passed: " + previous + " collapse, push-up and standing poses.");
    }

    [MenuItem("K4RMA/검기형/몸 동작 프레임 검사")]
    public static void Run()
    {
        var stage = new GameObject("Sword body frame checks");
        stage.transform.position = Vector3.up * 300;
        int total = 0;
        try
        {
            var rows = Resources.Load<TextAsset>("Motions12/Catalog").text.Split('\n')
                .Where(line => line.StartsWith("Wave", StringComparison.Ordinal)).Select(line => line.Split('\t'));
            foreach (var form in rows.GroupBy(row => row[0]))
            {
                var order = new System.Collections.Generic.List<Essence> { Essence.SwordWave };
                if (form.Key == "WaveRise" || form.Key == "WaveFinal") order.Add(Essence.RisingSlash);
                if (form.Key == "WaveWard" || form.Key == "WaveFinal") order.Add(Essence.Guard);
                var art = KarmaArtwork.Guardian(stage.transform, order, order.Count == 3);
                var actor = art.GetComponent<KarmaCharacterAnimator>();
                var picture = art.GetComponentInChildren<SpriteRenderer>();
                Call(actor, "ConfigureSwordPresentation");
                void Expect(string motion, int frame)
                {
                    var sprite = picture.sprite;
                    string path = motion == "Idle" ? "Assets/Arts/Reference/" + form.Key + "_Idle.png"
                        : "Assets/Arts/SwordWave/" + form.Key + "/" + motion + ".png";
                    if (sprite == null || AssetDatabase.GetAssetPath(sprite.texture) != path ||
                        motion != "Idle" && sprite.name != motion + "_" + frame.ToString("00"))
                        throw new InvalidOperationException(form.Key + "/" + motion + " frame " + frame + ", got " + sprite);
                }
                foreach (var row in form)
                {
                    string motion = row[1];
                    for (int i = 0; i < int.Parse(row[4]); i++)
                    {
                        Call(actor, "DrawMotion", form.Key, motion, (i + 0.5f) / 12, false);
                        Expect(motion, i);
                        total++;
                    }
                }
                Call(actor, "DrawMotion", form.Key, "Move", (6 + 0.5f) / 12, true);
                Expect("Move", 0);
                actor.GuardianPose("Approach", EnemyAttack.SWBasic, false, false);
                art.position += Vector3.right;
                actor.GuardianPose("Approach", EnemyAttack.SWBasic, false, false);
                Expect("Move", 0);
                float stride = (float)typeof(KarmaCharacterAnimator).GetField("swordStride", Instance).GetValue(actor)
                    * Mathf.Abs(art.lossyScale.x);
                for (int i = 1; i <= 6; i++)
                {
                    Call(actor, "SampleSwordLocomotion", stride / 6, KarmaBootstrap.Step, 1, true);
                    var planted = picture.sprite;
                    Call(actor, "SampleSwordLocomotion", 0f, 1f / 144, 1, true);
                    if (picture.sprite != planted)
                        throw new InvalidOperationException(form.Key + " changed support foot between physics ticks");
                }
                Call(actor, "ShowSwordRetreat");
                Expect("Backstep", 0);
                Call(actor, "BeginSW02Presentation", 1f);
                Call(actor, "LockSW02Presentation", 0.5f);
                Call(actor, "ReleaseSW02Presentation");
                if (picture.sprite != Resources.Load<KarmaSwordBasicArt>("SwordWave/Cast/" + form.Key).poses[11])
                    throw new InvalidOperationException(form.Key + " SW02 missed its contact drawing");
                Call(actor, "CancelSwordBodyPresentation");
                if (order.Contains(Essence.Guard))
                {
                    foreach (var cast in new[] { EnemyAttack.SW01, EnemyAttack.SW02 })
                    {
                        actor.GuardianPose("Attack", cast, false, false);
                        Expect("Guard", 0);
                    }
                    Call(actor, "PrepareSwordShieldRaise", 0.7f);
                    actor.GuardianPose("Telegraph", EnemyAttack.SW04, false, false);
                    void ExpectShieldRaise(int index)
                    {
                        var drawings = KarmaArtResource.Frames(form.Key == "WaveFinal"
                            ? "SwordWave/WaveFinal/ShieldRaise" : "SwordWave/WaveWardShieldRaise");
                        if (picture.sprite != drawings[index])
                            throw new InvalidOperationException(form.Key + " missed shield raise frame " + index);
                        var plate = picture.transform.Find("Shield mantle plate");
                        if ((plate != null && plate.GetComponent<SpriteRenderer>().enabled) != (form.Key == "WaveFinal"))
                            throw new InvalidOperationException(form.Key + " has the wrong shield raise equipment");
                    }
                    ExpectShieldRaise(0);
                    Call(actor, "ActivateSwordShieldRaise");
                    ExpectShieldRaise(7);
                    actor.GuardianPose("Recover", EnemyAttack.SW04, false, true);
                    ExpectShieldRaise(7);
                    Call(actor, "PrepareSwordCounter", 1f, 0);
                    actor.GuardianPose("Telegraph", EnemyAttack.SW04, false, true);
                    ExpectShieldRaise(7);
                    Call(actor, "ReleaseSwordBody", "Counter", 0);
                    actor.GuardianPose("Approach", EnemyAttack.SW04, false, true);
                    ExpectShieldRaise(7);
                }
                if (order.Contains(Essence.RisingSlash))
                {
                    Call(actor, "BeginSwordGroundStrike", 1f);
                    Call(actor, "SampleSwordGroundStrike", 0.95f);
                    actor.GuardianPose("Telegraph", EnemyAttack.SW03, false, false);
                    var plunge = Resources.Load<KarmaSwordBasicArt>("SwordWave/Ground/" + form.Key);
                    if (picture.sprite != plunge.poses[3])
                        throw new InvalidOperationException(form.Key + " missed the SW03 descent");
                    Call(actor, "ReleaseSwordGroundStrike");
                    actor.GuardianPose("Attack", EnemyAttack.SW03, false, false);
                    if (picture.sprite != plunge.poses[4])
                        throw new InvalidOperationException(form.Key + " missed the SW03 plant");
                }
                if (order.Count == 3)
                {
                    var rain = KarmaArtResource.Frames("SwordWave/WaveFinal/SwordRain");
                    void ExpectRain(int drawing)
                    {
                        if (picture.sprite != rain[drawing - 1])
                            throw new InvalidOperationException("SW05 expected drawing " + drawing + ", got " + picture.sprite);
                    }
                    Call(actor, "PrepareSwordBody", "UltimateHold", 1f, 0);
                    actor.GuardianPose("Attack", EnemyAttack.SW05, true, true);
                    ExpectRain(5);
                    for (int group = 0; group < 3; group++)
                    {
                        Call(actor, "PrepareSwordBody", "UltimateWindup", 1f, group);
                        actor.GuardianPose("Attack", EnemyAttack.SW05, true, true);
                        ExpectRain(5);
                        typeof(KarmaCharacterAnimator).GetField("swordBodyAt", Instance).SetValue(actor, Time.time - .51f);
                        actor.GuardianPose("Attack", EnemyAttack.SW05, true, true);
                        ExpectRain(13);
                        typeof(KarmaCharacterAnimator).GetField("swordBodyAt", Instance).SetValue(actor, Time.time - .69f);
                        actor.GuardianPose("Attack", EnemyAttack.SW05, true, true);
                        ExpectRain(6);
                        typeof(KarmaCharacterAnimator).GetField("swordBodyAt", Instance).SetValue(actor, Time.time - .85f);
                        actor.GuardianPose("Attack", EnemyAttack.SW05, true, true);
                        ExpectRain(6);
                        typeof(KarmaCharacterAnimator).GetField("swordBodyAt", Instance).SetValue(actor, Time.time - .96f);
                        actor.GuardianPose("Attack", EnemyAttack.SW05, true, true);
                        ExpectRain(13);
                        Call(actor, "ReleaseSwordBody", "UltimateCommand", group);
                        actor.GuardianPose("Attack", EnemyAttack.SW05, true, true);
                        ExpectRain(7);
                    }
                    typeof(KarmaCharacterAnimator).GetField("swordBodyAt", Instance).SetValue(actor, Time.time - .8f);
                    actor.GuardianPose("Attack", EnemyAttack.SW05, true, true);
                    ExpectRain(9);
                    Call(actor, "PrepareSwordBody", "UltimateRecover", .7f, 0);
                    actor.GuardianPose("Attack", EnemyAttack.SW05, true, false);
                    ExpectRain(10);
                    Call(actor, "PrepareSwordBody", "UltimateLand", 4f / 12, 0);
                    actor.GuardianPose("Recover", EnemyAttack.SW05, false, false);
                    ExpectRain(11);
                }
                Call(actor, "PresentVictory", "Recovery", 0.25f);
                Expect("Victory", 2);
                actor.GuardianPose("Stunned", EnemyAttack.SWBasic, false, false);
                Expect("Stun", 0);
                actor.Hurt();
                actor.GuardianPose("Approach", EnemyAttack.SWBasic, false, false);
                Expect("Hurt", 0);
                actor.Die();
                Expect("Death", 0);
                if (order.Count < 3)
                {
                    Call(actor, "BeginGrowth", picture.sprite, form.Key);
                    string[] revive = { "Death", "RevivePush", "ReviveKneel", "ReviveRise", "ReviveStand", "Idle" };
                    for (int i = 0; i < revive.Length; i++)
                    {
                        Call(actor, "GrowthRevive", i / 5f);
                        Call(actor, "PresentSwordCeremony");
                        Expect(revive[i], i == 0 ? 3 : 0);
                    }
                    Call(actor, "EndGrowth");
                    actor.Empower(Essence.SwordWave, 1f, previousForm: form.Key);
                    Call(actor, "PresentSwordCeremony");
                    Expect("Death", 3);
                }
                else
                {
                    Call(actor, "PresentEndingDefeat", 1f);
                    Expect("FinalDefeat", 3);
                }
                UnityEngine.Object.DestroyImmediate(art.gameObject);
            }
            Debug.Log("Sword body frame checks passed: " + total + " drawings, four forms and combat transitions.");
        }
        finally { UnityEngine.Object.DestroyImmediate(stage); }
    }
}
