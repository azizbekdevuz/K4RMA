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
            new[] { "BasicDowncut", "RangedFootwork", "SW01Cast", "CastDowncut" });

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
                "BasicDowncut", "RangedFootwork", "CastWindup", "CastDowncut", "SW02Downcut", "SW01Cast", "GroundLift", "GroundReverse", "GroundPlunge", "ShieldRaise",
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
            (1, new(288,168), new(359,181)), (7, new(261,174), new(214,54)), (13, new(323,285), new(372,292))
        } : new (int, Vector2Int, Vector2Int)[] {
            (0, new(311,185), new(342,287)), (6, new(232,70), new(324,136)), (15, new(335,195), new(388,276))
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
            foreach (string sheet in new[] { "BasicDowncut", "RangedFootwork", "SW01Cast" })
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
