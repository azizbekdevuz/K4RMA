using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace KarmaPrototype.EditorTools
{
    sealed partial class KarmaSwordBodyPaletteImport
    {
        // Final SW02 cell coordinates, measured from the upper left. The oval locates
        // the baked shield. Elbow and wrist locate the strap on the far forearm.
        // BareOffset registers the matching shieldless drawing using the two foot pivots.
        static readonly (Vector3 oval, Vector2 elbow, Vector2 wrist, Vector2 bareOffset)[] castMounts = {
            (new(342,248,80), new(314,209), new(343,242), new(17.55f,7.27f)),
            (new(368,209,75), new(335,195), new(364,194), new(17.34f,9.99f)),
            (new(362,192,63), new(345,200), new(371,191), new(17.42f,11.62f)),
            (new(346,169,55), new(330,209), new(345,164), new(18.54f,7.85f)),
            (new(301,139,43), new(276,166), new(297,125), new(18.98f,7.60f)),
            (new(297,119,24), new(305,135), new(280,92), new(19.03f,6.70f)),
            (new(286,134,18), new(285,136), new(254,99), new(19.69f,7.21f)),
            (new(300,134,30), new(310,145), new(282,96), new(18.35f,6.76f)),
            (new(316,148,46), new(286,174), new(315,137), new(17.99f,14.68f)),
            (new(348,189,61), new(328,213), new(345,169), new(16.61f,13.94f)),
            (new(339,247,78), new(323,232), new(347,251), new(14.25f,15.74f)),
            (new(344,262,85), new(327,240), new(349,262), new(13.82f,15.77f)),
            (new(337,269,89), new(331,256), new(348,277), new(11.37f,10.85f)),
            (new(338,252,85), new(328,244), new(349,265), new(13.02f,15.77f)),
            (new(324,302,76), new(325,269), new(344,294), new(15.90f,6.59f)),
            (new(371,235,78), new(327,215), new(356,226), new(17.08f,15.05f))
        };

        // Foreground elbow to fist. Where the two arms cross, the sword arm
        // passes in front of the strap on the shield arm.
        static readonly Vector4[] castSwordArms = {
            new(271,215,333,256), new(291,206,361,204), new(296,208,364,213), new(292,212,332,158),
            new(253,149,287,100), new(250,118,244,68), new(211,139,223,100), new(264,121,255,68),
            new(268,156,309,109), new(281,216,338,172), new(290,223,353,261), new(291,228,348,262),
            new(283,246,342,284), new(290,234,348,266), new(272,265,327,307), new(279,215,305,268)
        };

        // Long axis of the buckler as seen from the side, from lift through recovery.
        // Its face rolls outward on the arm while the hands turn the sword overhead.
        static readonly float[] castShieldAngles = { 68, 62, 58, 65, 74, 84, 93, 87, 77, 71, 65, 62, 61, 62, 65, 68 };

        // The Ward drawings use the same joints at the same pixel scale. Register
        // their cell origins and their separately painted shield rims to the Final rig.
        static readonly (Vector2 cellOffset, Vector3 oval)[] wardCastMounts = {
            (new(56,0), new(336,226,44)), (new(59,0), new(352,195,168)),
            (new(64,0), new(353,195,156)), (new(64,0), new(344,183,104)),
            (new(54,0), new(293,148,116)), (new(57,0), new(292,111,59)),
            (new(46,0), new(275,118,55)), (new(58,0), new(302,110,61)),
            (new(35,1), new(306,155,122)), (new(54,2), new(343,195,116)),
            (new(30,7), new(355,243,32)), (new(19,0), new(354,253,46)),
            (new(11,0), new(347,274,50)), (new(24,1), new(352,253,44)),
            (new(51,0), new(341,279,63)), (new(71,1), new(353,215,47))
        };

        static Texture2D ReadDrawing(string path)
        {
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (ImageConversion.LoadImage(image, File.ReadAllBytes(path))) return image;
            UnityEngine.Object.DestroyImmediate(image);
            throw new InvalidDataException(path);
        }

        static Color Over(Color front, Color back)
        {
            float behind = (1 - front.a) * back.a;
            float alpha = front.a + behind;
            if (alpha < 0.0001f) return Color.clear;
            Color result = (front * front.a + back * behind) / alpha;
            result.a = alpha;
            return result;
        }

        static Color SampleDrawing(Texture2D image, Vector2 pixel)
            => image.GetPixelBilinear(pixel.x / image.width, 1f - pixel.y / image.height);

        // Outline of the trailing shield arm on SW01_02, in its own cell.
        // The adjacent release drawings carry the same arm behind the chest.
        static readonly Vector2[] wardVolleyArm = {
            new(194,161),new(212,170),new(207,194),new(189,221),new(187,249),new(184,257),
            new(156,282),new(159,294),new(145,303),new(135,301),new(129,292),new(126,278),
            new(135,261),new(139,238),new(141,211),new(150,198),new(161,192),new(168,198),new(176,195)
        };
        static readonly Vector2[] finalVolleyArm = {
            new(207,170),new(232,176),new(227,200),new(214,222),new(214,250),new(217,263),
            new(196,270),new(178,287),new(179,298),new(166,309),new(166,316),new(154,316),
            new(150,307),new(151,293),new(148,281),new(151,248),new(154,228),new(161,213),
            new(174,205),new(183,205),new(191,202)
        };

        // Cheek-plate centres in the source cells. Both forms use the same pose names
        // but the shoulder feathers put their helmets at different positions.
        static readonly Dictionary<string, (Vector2 wave, Vector2 rise)> castHelmets = new()
        {
            ["SW01_00"] = (new(417,125), new(433,131)), ["SW01_01"] = (new(194,112), new(287,139)),
            ["SW01_02"] = (new(185,114), new(259,139)), ["SW01_03"] = (new(211,115), new(282,137)),
            ["SW02Downcut_01"] = (new(123,139), new(274,124)), ["SW02Downcut_01b"] = (new(117,145), new(295,123)),
            ["SW02Downcut_02"] = (new(109,165), new(293,130)), ["SW02Downcut_03"] = (new(110,156), new(300,128)),
            ["SW02Downcut_03b"] = (new(107,154), new(239,117)), ["SW02Downcut_03c"] = (new(85,160), new(284,156)),
            ["SW02Downcut_04"] = (new(123,154), new(282,170)), ["SW02Downcut_04b"] = (new(112,155), new(285,157)),
            ["SW02Downcut_05"] = (new(162,153), new(258,125)), ["SW02Downcut_05b"] = (new(189,155), new(305,138)),
            ["SW02Downcut_05c"] = (new(208,177), new(307,152)), ["SW02Downcut_06"] = (new(238,177), new(318,154)),
            ["SW02Downcut_07"] = (new(267,192), new(327,167)), ["SW02Downcut_07b"] = (new(229,178), new(316,155)),
            ["SW02Downcut_08"] = (new(157,174), new(284,167)), ["SW02Downcut_09"] = (new(137,139), new(308,126))
        };

        static void FitCastArmour(Texture2D texture, TextureImporter importer, string form, string motion)
        {
            var regions = FrameRegions(texture, importer, out var sprites);
            var pixels = texture.GetPixels32();
            bool volley = motion == "SW01Cast";
            // Match the cheek plate and breastplate to Ready at the registered standing height.
            // The base downcut has a particularly broad faceplate. Keep the vertical crouch.
            Vector2 fit = volley ? new(.90f, .92f) : form == "Wave" ? new(.84f, .95f) : new(.89f, .94f);
            for (int i = 0; i < sprites.Length; i++)
            {
                string pose = sprites[i].name;
                if (!castHelmets.TryGetValue(pose, out var helmets)) continue;
                var cell = regions[i];
                Vector2 centre = (form == "Wave" ? helmets.wave : helmets.rise) + new Vector2(0, 12);
                Vector2 density = new(cell.width / sprites[i].rect.width, cell.height / sprites[i].rect.height);
                var (heel, tip) = KarmaSwordWeaponPaint.PaintedBlade(form + "/" + motion, pose);
                Vector2 axis = (tip - heel).normalized;
                // Hold the glove, collar and painted steel fixed to their combat sockets.
                Vector2 pommel = heel - 54 * axis;
                float weaponLength = 54 + (volley ? Vector2.Distance(heel, tip) : 4);
                for (int y = Mathf.Max(0, Mathf.FloorToInt((centre.y - 104) * density.y));
                     y < Mathf.Min(cell.height, (centre.y + 164) * density.y); y++)
                for (int x = Mathf.Max(0, Mathf.FloorToInt((centre.x - 154) * density.x));
                     x < Mathf.Min(cell.width, (centre.x + 154) * density.x); x++)
                {
                    Vector2 p = new((x + .5f) / density.x, (y + .5f) / density.y);
                    Vector2 d = p - centre;
                    float weight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(154, 66, Mathf.Abs(d.x)))
                        * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(104, 55, -d.y))
                        * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(164, 78, d.y));
                    Vector2 onWeapon = pommel + axis * Mathf.Clamp(Vector2.Dot(p - pommel, axis), 0, weaponLength);
                    weight *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(14, 36, Vector2.Distance(p, onWeapon)));
                    if (weight <= 0) continue;
                    Vector2 source = Vector2.Scale(p + weight * new Vector2(d.x * (1 / fit.x - 1), d.y * (1 / fit.y - 1)), density);
                    pixels[(cell.yMax - 1 - y) * texture.width + cell.xMin + x] =
                        source.x < .5f || source.x > cell.width - .5f || source.y < .5f || source.y > cell.height - .5f
                        ? default : texture.GetPixelBilinear((cell.xMin + source.x) / texture.width, (cell.yMax - source.y) / texture.height);
                }
            }
            texture.SetPixels32(pixels);
        }

        // Faceplate centre and rim-to-chin height in the four firing drawings, in
        // source-cell pixels after the armour fit. The upright poses already match Ready.
        static readonly Dictionary<string, (float readyHeight, (Vector2 centre, float height)[] cast)> volleyFaces = new()
        {
            ["Wave"] = (42, new (Vector2, float)[] { (new(423,126),44), (new(199,113),43), (new(189,114),45), (new(217,116),48) }),
            ["WaveRise"] = (43, new (Vector2, float)[] { (new(431,130),43), (new(284,137),41), (new(256,137),44), (new(280,135),46) }),
            ["WaveWard"] = (49, new (Vector2, float)[] { (new(428,128),46), (new(238,117),44), (new(228,119),47), (new(257,120),50) }),
            ["WaveFinal"] = (48, new (Vector2, float)[] { (new(431,128),46), (new(276,127),45), (new(249,127),47), (new(274,125),50) })
        };

        static void FitVolleyFaces(Texture2D texture, TextureImporter importer, string form)
        {
            var (readyHeight, cast) = volleyFaces[form];
            var regions = FrameRegions(texture, importer, out var sprites);
            var pixels = texture.GetPixels32();
            for (int i = 0; i < sprites.Length; i++)
            {
                int frame = sprites[i].name switch { "SW01_00" => 0, "SW01_01" => 1, "SW01_02" => 2, "SW01_03" => 3, _ => -1 };
                if (frame < 0) continue;
                var (centre, height) = cast[frame];
                if (height == readyHeight) continue;
                var cell = regions[i];
                Vector2 density = cell.size / sprites[i].rect.size;
                Vector2 radius = new(34, Mathf.Max(height, readyHeight) * .5f + 9);
                Vector2 from = (centre - radius) * density, to = (centre + radius) * density;
                for (int y = Mathf.Max(0, Mathf.FloorToInt(from.y)); y < Mathf.Min(cell.height, to.y); y++)
                for (int x = Mathf.Max(0, Mathf.FloorToInt(from.x)); x < Mathf.Min(cell.width, to.x); x++)
                {
                    Vector2 point = new Vector2(x + .5f, y + .5f) / density;
                    Vector2 d = point - centre;
                    // Feather the edge where the plate meets the plume and gorget.
                    float edge = Mathf.Min(radius.x - Mathf.Abs(d.x), radius.y - Mathf.Abs(d.y));
                    if (edge <= 0) continue;
                    float weight = Mathf.SmoothStep(0, 1, Mathf.Clamp01(edge / 9));
                    Vector2 source = (point + d * (weight * (height / readyHeight - 1))) * density;
                    pixels[(cell.yMax - 1 - y) * texture.width + cell.xMin + x] =
                        texture.GetPixelBilinear((cell.xMin + source.x) / texture.width, (cell.yMax - source.y) / texture.height);
                }
            }
            texture.SetPixels32(pixels);
        }

        static string VolleyUnderpainting(string form, string motion) =>
            motion == "SW01Cast" && form is ("WaveWard" or "WaveFinal")
                ? Root + (form == "WaveWard" ? "Wave" : "WaveRise") + "/SW01Cast.png" : null;

        static void MountVolleyShield(Texture2D target, string barePath, bool ward)
        {
            var bare = ReadDrawing(barePath);
            try
            {
                var pixels = target.GetPixels32();
                float density = target.width / 2048f;
                var outline = ward ? wardVolleyArm : finalVolleyArm;
                for (int frame = 1; frame <= 3; frame += 2)
                {
                    // Register the matching unshielded sword arm by its shoulder and hilt.
                    bool first = frame == 1;
                    Vector2 offset = ward ? (first ? new(44.12f,10.12f) : new(45.48f,9.48f))
                        : (first ? new(-8.36f,-8.2f) : new(-7.36f,-8.28f));
                    float scale = ward ? (first ? .962f : .960f) : 1.002f;
                    Vector2 shift = ward ? (first ? new(-2,-7) : new(8,7)) : (first ? new(10,-8) : new(4,4));
                    Vector2 origin = first ? new(680,0) : new(0,512);
                    Vector2 bareOrigin = first ? new(ward ? 640 : 680,0) : new(0,512);
                    Rect oldShield = ward ? (first ? new(290,108,70,147) : new(301,147,67,133))
                        : (first ? new(323,117,78,150) : new(314,151,78,138));
                    for (int y = Mathf.FloorToInt((origin.y + 106) * density); y < (origin.y + 325) * density; y++)
                    for (int x = Mathf.FloorToInt((origin.x + 118) * density); x < (origin.x + 405) * density; x++)
                    {
                        Vector2 cell = new Vector2(x + .5f, y + .5f) / density - origin;
                        int index = (target.height - 1 - y) * target.width + x;
                        if (oldShield.Contains(cell))
                        {
                            float edge = Mathf.Min(Mathf.Min(cell.x - oldShield.xMin, oldShield.xMax - cell.x),
                                Mathf.Min(cell.y - oldShield.yMin, oldShield.yMax - cell.y));
                            Color clean = SampleDrawing(bare, bareOrigin + (cell - offset) / scale);
                            pixels[index] = Color.Lerp(pixels[index], clean, Mathf.Clamp01(edge / 3));
                        }
                        Vector2 arm = cell - shift;
                        if (arm.x < 125 || arm.x > 233 || arm.y < 160 || arm.y > 317) continue;
                        bool inside = false;
                        for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
                        {
                            var a = outline[i]; var b = outline[j];
                            if ((a.y > arm.y) != (b.y > arm.y) && arm.x < (b.x-a.x)*(arm.y-a.y)/(b.y-a.y)+a.x)
                                inside = !inside;
                        }
                        if (inside) pixels[index] = Over(pixels[index], SampleDrawing(target, (new Vector2(1360,0) + arm) * density));
                    }
                }
                target.SetPixels32(pixels);
            }
            finally { UnityEngine.Object.DestroyImmediate(bare); }
        }

        // Bake the equipment layers at import so the body, its mirrored copy and
        // any afterimage all sample the same mounted shield without a runtime rig.
        static void MountCastShield(Texture2D target, bool ward)
        {
            var bare = ReadDrawing(BareCast);
            Texture2D shield = null;
            try
            {
                shield = ReadDrawing(ShieldInterior);
                var pixels = target.GetPixels32();
                float texels = target.width / 2048f;
                for (int i = 0; i < castMounts.Length; i++)
                {
                    var (oval, elbow, wrist, offset) = castMounts[i];
                    Vector2 cellOffset = Vector2.zero;
                    if (ward) (cellOffset, oval) = wardCastMounts[i];
                    float oldLength = !ward && i == 7 ? 81 : 75;
                    float oldWidth = ward ? 28 : 34;
                    float angle = oval.z * Mathf.Deg2Rad;
                    var oldAxis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var oldCross = new Vector2(-oldAxis.y, oldAxis.x);
                    float roll = castShieldAngles[i] * Mathf.Deg2Rad;
                    var axis = new Vector2(Mathf.Cos(roll), Mathf.Sin(roll));
                    var cross = new Vector2(-axis.y, axis.x);
                    var center = Vector2.Lerp(elbow, wrist, .28f);
                    var forearm = (wrist - elbow).normalized;
                    var acrossArm = new Vector2(-forearm.y, forearm.x);
                    var swordArm = castSwordArms[i];
                    var nearElbow = new Vector2(swordArm.x, swordArm.y);
                    var nearArm = new Vector2(swordArm.z, swordArm.w) - nearElbow;
                    var origin = new Vector2(i % 4 * 512, i / 4 * 512);
                    var canvasOrigin = origin - cellOffset;
                    var lo = (Vector2.Min(oval, center) + canvasOrigin - Vector2.one * 85) * texels;
                    var hi = (Vector2.Max(oval, center) + canvasOrigin + Vector2.one * 85) * texels;
                    for (int y = Mathf.FloorToInt(lo.y); y < Mathf.CeilToInt(hi.y); y++)
                    for (int x = Mathf.FloorToInt(lo.x); x < Mathf.CeilToInt(hi.x); x++)
                    {
                        Vector2 point = new Vector2(x + .5f, y + .5f) / texels - canvasOrigin;
                        Vector2 fromOld = point - (Vector2)oval;
                        float major = Vector2.Dot(fromOld, oldAxis) / oldLength;
                        float minor = Vector2.Dot(fromOld, oldCross) / oldWidth;
                        Vector2 arm = point - center;
                        const float shieldScale = 139.3213f / 333.6f;
                        float u = 70 + Vector2.Dot(arm, cross) / shieldScale;
                        float v = 171 + Vector2.Dot(arm, axis) / shieldScale;
                        bool onShield = u >= 0 && u < 136 && v >= 0 && v < 340;
                        if (!onShield && major * major + minor * minor >= 1) continue;
                        int index = (target.height - 1 - y) * target.width + x;
                        Color body = pixels[index];
                        if (major * major + minor * minor < 1)
                            body = SampleDrawing(bare, origin + point / 1.02912f + offset);
                        if (onShield)
                        {
                            float bodyAlpha = body.a;
                            body = Over(body, SampleDrawing(shield, new Vector2(u, v)));
                            float strapY = 23 + Vector2.Dot(arm, forearm) / shieldScale;
                            float strapX = 70 + Vector2.Dot(arm, acrossArm) / shieldScale;
                            if (strapY >= 0 && strapY < 44 && strapX >= 0 && strapX < 136)
                            {
                                var along = Mathf.Clamp01(Vector2.Dot(point - nearElbow, nearArm) / nearArm.sqrMagnitude);
                                float distance = Vector2.Distance(point, nearElbow + along * nearArm);
                                var strap = SampleDrawing(shield, new Vector2(strapX, 340 + strapY));
                                strap.a *= Mathf.Lerp(1, Mathf.InverseLerp(8, 10, distance), bodyAlpha);
                                body = Over(strap, body);
                            }
                        }
                        pixels[index] = body;
                    }
                }
                target.SetPixels32(pixels);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bare);
                if (shield != null) UnityEngine.Object.DestroyImmediate(shield);
            }
        }
    }
}
