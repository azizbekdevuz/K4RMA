#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using KarmaPrototype;
using KarmaPrototype.EditorTools;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class KarmaSwordBasicDowncutChecks
{
    static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../output/basic-tone-review"));
    const string Key = "K4RMA.BasicDowncutCheck.BodyWeight.1";
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static KarmaGame game;
    static KarmaEnemy enemy;
    static bool started, preparing;
    static int capture;
    static string runtimeError;
    static readonly List<string> results = new List<string>();

    static KarmaSwordBasicDowncutChecks() { EditorApplication.update += Pump; }
    public static void StartRangedVolley()
    {
        Directory.CreateDirectory(Output);
        SessionState.EraseString(Key);
        File.WriteAllText(Output + "/run.flag", "ranged-volley");
    }
    public static void StartBasicPractice()
    {
        Directory.CreateDirectory(Output);
        SessionState.EraseString(Key);
        File.WriteAllText(Output + "/run.flag", "basic-practice");
    }
    public static void StartAttackAppearance()
    {
        Directory.CreateDirectory(Output);
        SessionState.EraseString(Key);
        File.WriteAllText(Output + "/run.flag", "attack-appearance");
    }
    static void Pump()
    {
        if (!File.Exists(Output + "/run.flag")) return;
        string request = File.ReadAllText(Output + "/run.flag").Trim();
        if (request != "run" && request != "import" && request != "cleanup" && request != "ranged-volley" && request != "base-balance" && request != "route-pace" && request != "route-pace-ward" && request != "basic-practice" && request != "attack-appearance" && request != "unshielded-casts") return;
        Application.runInBackground = true;
        EditorApplication.QueuePlayerLoopUpdate();
        if (!EditorApplication.isPlaying)
        {
            if (preparing || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            preparing = true;
            if (UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().isDirty)
            { Finish("FAIL: Save the modified open scene before running."); return; }
            SessionState.SetString(Key, "running");
            try
            {
                // Rebuilding owned bindings is explicit; ordinary checks use the saved assets.
                if (File.ReadAllText(Output + "/run.flag").Trim() == "import") KarmaSwordBasicArtChecks.Import();
            }
            catch (Exception error) { Finish("FAIL: artwork import " + error); return; }
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/KarmaPrototype.unity");
            EditorApplication.EnterPlaymode();
            return;
        }
        if (!started && UnityEngine.Object.FindAnyObjectByType<KarmaGame>() != null) { started = true; Run(); }
    }
    static object Get(object target, string name)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
        { var field = type.GetField(name, Flags); if (field != null) return field.GetValue(target); }
        throw new MissingFieldException(name);
    }
    static void Set(object target, string name, object value)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
        { var field = type.GetField(name, Flags); if (field != null) { field.SetValue(target, value); return; } }
        throw new MissingFieldException(name);
    }
    static object Call(object target, string name, params object[] args)
        => target.GetType().GetMethod(name, Flags).Invoke(target, args);
    static void Check(bool valid, string message) { if (!valid) throw new Exception(message); }
    static Task Frame()
    {
        var complete = new TaskCompletionSource<bool>();
        game.StartCoroutine(FrameEnd(complete));
        return complete.Task;
    }
    static IEnumerator FrameEnd(TaskCompletionSource<bool> complete)
    { yield return new WaitForEndOfFrame(); complete.SetResult(true); }
    static async Task Seconds(float duration)
    { float until = Time.time + duration; while (Time.time < until) await Frame(); }
    static void Reset(int form, int side, bool melee)
    {
        game.StartRun();
        var order = new List<Essence> { Essence.SwordWave };
        if (form == 1 || form == 3) order.Add(Essence.RisingSlash);
        if (form == 2 || form == 3) order.Add(Essence.Guard);
        foreach (var kind in order) { game.Player.Essences.Preview(kind); game.Player.Essences.Confirm(out _); }
        typeof(KarmaGame).GetProperty("StageIndex").SetValue(game, order.Count);
        Call(game, "LoadRoom", true);
        enemy = game.Enemies[0];
        enemy.transform.position = new Vector3(20, KarmaSpace.GuardianGroundY, 0);
        var art = enemy.transform.Find("Artwork");
        art.localScale = new Vector3(side * Mathf.Abs(art.localScale.x), art.localScale.y, art.localScale.z);
        var playerBody = game.Player.GetComponent<Rigidbody2D>();
        playerBody.bodyType = RigidbodyType2D.Kinematic;
        playerBody.position = new Vector2(20 + side * (melee ? 3.2f : 15), KarmaSpace.PlayerHalfHeight);
        game.Player.transform.position = playerBody.position;
        Set(game.Player, "invulnerableUntil", Time.time + 100);
        Set(enemy, "engaged", true); Set(enemy, "timer", float.MaxValue); Set(enemy, "running", true);
        Physics2D.SyncTransforms();
    }
    static void Force(EnemyAttack attack = EnemyAttack.SWBasic)
    {
        Call(enemy, "InterruptPattern");
        Set(enemy, "selected", attack);
        Set(enemy, "direction", game.Player.Position.x < enemy.Position.x ? -1f : 1f);
        Call(Get(enemy, "behavior"), "OnSelected");
        Set(enemy, "running", true); Set(enemy, "patternStarted", enemy.FightSeconds);
        enemy.StartCoroutine((IEnumerator)Call(enemy, "RunPattern"));
    }
    static void Capture(string folder = null)
    {
        var camera = game.GameCamera;
        var rt = RenderTexture.GetTemporary(1280, 720, 24);
        var previous = camera.targetTexture; var active = RenderTexture.active;
        var rect = camera.rect; var aspect = camera.aspect;
        var cameraPosition = camera.transform.position; float cameraSize = camera.orthographicSize;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt; camera.rect = new Rect(0, 0, 1, 1); camera.aspect = 1280f / 720;
            camera.orthographicSize = 8;
            camera.transform.position = folder == null ? new Vector3(enemy.Position.x + 4, 7, cameraPosition.z)
                : new Vector3(enemy.Position.x, enemy.Position.y + 4, cameraPosition.z);
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,
                new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt });
            RenderTexture.active = rt; image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
            File.WriteAllBytes((folder ?? Output) + "/frame-" + (capture++).ToString("D5") + ".jpg", image.EncodeToJPG(90));
        }
        finally
        { camera.targetTexture = previous; camera.rect = rect; camera.aspect = aspect; RenderTexture.active = active;
            camera.transform.position = cameraPosition; camera.orthographicSize = cameraSize;
            UnityEngine.Object.Destroy(image); RenderTexture.ReleaseTemporary(rt); }
    }
    static async void Run()
    {
        try
        {
            Application.runInBackground = true;
            Time.captureDeltaTime = 1f / 60;
            Application.logMessageReceived += Error;
            game = UnityEngine.Object.FindAnyObjectByType<KarmaGame>();
            Check(game != null, "Missing game");
            string request = File.ReadAllText(Output + "/run.flag").Trim();
            if (request is "route-pace" or "route-pace-ward")
            {
                await MeasureRoutePace(request == "route-pace-ward");
                Check(runtimeError == null, runtimeError);
                Finish("PASS: measured " + request);
                return;
            }
            if (File.ReadAllText(Output + "/run.flag").Trim() == "base-balance")
            {
                await CheckBaseBalance();
                Check(runtimeError == null, runtimeError);
                Finish("PASS: base SwordWave attack mix, melee, retreat shot and damage per hit.");
                return;
            }
            if (File.ReadAllText(Output + "/run.flag").Trim() == "unshielded-casts")
            {
                KarmaSwordBodyFrameChecks.CheckUnshieldedCastArmour();
                await CheckAttackAppearance(new[] { 0, 1 }, true, false, rangedOnly: true);
                Check(runtimeError == null, runtimeError);
                Finish("PASS: Wave and WaveRise ranged basic, SW01 and SW02 in both rage states.");
                return;
            }
            if (File.ReadAllText(Output + "/run.flag").Trim() == "attack-appearance")
            {
                var args = Environment.GetCommandLineArgs();
                bool baseOnly = Array.IndexOf(args, "-baseWaveOnly") >= 0;
                bool inheritedOnly = Array.IndexOf(args, "-inheritedWaveOnly") >= 0;
                int[] forms = baseOnly ? new[] { 0 } : inheritedOnly ? new[] { 1, 2, 3 } : new[] { 0, 1, 2, 3 };
                bool coreAttacksOnly = baseOnly || inheritedOnly;
                if (inheritedOnly) KarmaSwordBodyFrameChecks.CheckInheritedAttackPalette();
                bool volleyOnly = Array.IndexOf(args, "-volleyProportionsOnly") >= 0;
                await CheckAttackAppearance(forms, coreAttacksOnly, volleyOnly);
                if (volleyOnly)
                {
                    Check(runtimeError == null, runtimeError);
                    Finish("PASS: SW01 proportions, steel and recovery in all four forms and both rage states.");
                    return;
                }
                if (coreAttacksOnly)
                {
                    foreach (int form in forms)
                    {
                        await CheckCastCancellation(form, EnemyAttack.SWBasic, true);
                        await CheckCastCancellation(form, EnemyAttack.SWBasic, false);
                        await CheckCastCancellation(form, EnemyAttack.SW01, false);
                        await CheckCastCancellation(form, EnemyAttack.SW02, false);
                    }
                }
                Check(runtimeError == null, runtimeError);
                Finish(baseOnly ? "PASS: base Wave melee, ranged, SW01 and SW02 in both rage states."
                    : inheritedOnly ? "PASS: inherited Wave melee, ranged, SW01 and SW02 in both rage states."
                    : "PASS: all 21 playable form/attack combinations and their recovery.");
                return;
            }
            if (File.ReadAllText(Output + "/run.flag").Trim() == "basic-practice")
            {
                await CheckBasicPractice();
                Check(runtimeError == null, runtimeError);
                Finish("PASS: basic practice used the expected melee art and one contact in all four SwordWave forms.");
                return;
            }
            if (File.ReadAllText(Output + "/run.flag").Trim() == "ranged-volley")
            {
                for (int form = 0; form < 4; form++)
                foreach (int side in new[] { 1, -1 })
                foreach (bool enraged in new[] { false, true })
                    await CheckRangedVolley(form, side, enraged);
                await CheckCastCancellation(3, EnemyAttack.SWBasic, false);
                Check(runtimeError == null, runtimeError);
                Finish("PASS: ranged footwork in four forms, both facings and both rage states. Six drawings, one release, blade sockets, idle recovery and interrupt/stun/death cleanup.");
                return;
            }
            bool cleanupOnly = File.ReadAllText(Output + "/run.flag").Trim() == "cleanup";
            for (int variant = 0; variant < (cleanupOnly ? 0 : 5); variant++)
            foreach (int side in variant == 4 ? new[] { 1 } : new[] { 1, -1 })
            foreach (bool melee in new[] { true, false })
            {
                Time.captureDeltaTime = variant == 4 ? 1f / 30 : 1f / 60;
                int form = Mathf.Min(variant, 3);
                if (!melee)
                {
                    await CheckRangedVolley(form, side, variant == 4);
                    continue;
                }
                Reset(form, side, melee);
                if (variant == 4)
                {
                    typeof(KarmaEnemy).GetProperty("Health").SetValue(enemy, enemy.MaxHealth * 0.1f);
                    Check(enemy.Enraged, "Missing enraged basic variant");
                }
                await Seconds(0.15f);
                var idlePicture = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
                Check(AssetDatabase.GetAssetPath(idlePicture.sprite) == KarmaSwordBasicArtChecks.CombatIdlePath(form), "Wrong form idle");
                var idleSprite = idlePicture.sprite;
                var idleScale = idlePicture.transform.localScale;
                var idleBlade = idlePicture.transform.Find("Basic rigid blade").GetComponent<SpriteRenderer>();
                Check(!idleBlade.enabled, "Idle unexpectedly uses the attack blade");
                KarmaSwordBasicArtChecks.IdleBladePoints(form, idlePicture, out var idleHeel, out var idleTip);
                float idleLength = Vector3.Distance(idleHeel, idleTip);
                Check((idleTip.x - idleHeel.x) * side * (form == 1 ? -1 : 1) > 0 && idleTip.y < idleHeel.y, "Incorrect idle blade direction");
                if (side == 1) { Capture(); Capture(); Capture(); }
                Force();
                var seen = new HashSet<KarmaBossAttack>(); var drawings = new List<string>();
                var picture = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
                var rigidBlade = picture.transform.Find("Basic rigid blade").GetComponent<SpriteRenderer>();
                var animator = Get(enemy, "animator");
                var binding = Resources.Load<KarmaSwordBasicArt>("SwordWave/Basic/" + new[] {"Wave","WaveRise","WaveWard","WaveFinal"}[form]);
                var meshes = new Dictionary<int, Sprite>();
                float bladeLength = -1;
                float start = Time.time, nextCapture = start, firstRelease = -1, firstRecoveryAge = -1;
                while ((bool)Get(enemy, "running"))
                {
                    await Frame();
                    Check(Time.time - start < 6, "Basic attack did not finish");
                    foreach (var shot in game.World.GetComponentsInChildren<KarmaBossAttack>())
                    {
                        if (Get(shot, "owner") != (object)enemy) continue;
                        if (firstRelease < 0) firstRelease = Time.time - start;
                        seen.Add(shot);
                        Check(((Vector2)Get(shot, "velocity")).sqrMagnitude < 0.01f == melee, "Wrong basic mode");
                    }
                    var name = picture.sprite.name;
                    if (name == "BasicDowncut_05" && seen.Count > 0 && firstRecoveryAge < 0)
                        firstRecoveryAge = Time.time - (float)Get(Get(enemy, "animator"), "basicReleasedAt");
                    Check(Vector3.Distance(picture.transform.localScale, idleScale) < 0.001f,
                        "Idle and basic attack changed body scale");
                    if (rigidBlade.enabled)
                    {
                        int drawing = (int)Get(animator, "swordBasicDrawing");
                        int phase = (int)Get(animator, "swordBasicWeightPhase");
                        Sprite source = binding.poses[drawing];
                        Vector2 pixel = binding.sockets[drawing];
                        Vector2 grip = (new Vector2(pixel.x, source.rect.height - pixel.y) - source.pivot) / source.pixelsPerUnit;
                        if (!meshes.TryGetValue(phase, out var cached))
                        { KarmaSwordCastRecoveryChecks.CheckWeight(picture.sprite, source, rigidBlade, phase, form, grip); meshes.Add(phase, picture.sprite); }
                        else Check(cached == picture.sprite, "Basic body mesh was reallocated during the hold");
                        object[] points = { picture, null, null, null };
                        var animation = typeof(KarmaEnemy).Assembly.GetType("KarmaPrototype.KarmaSwordWaveAnimation");
                        Check((bool)animation.GetMethod("BladePoints", BindingFlags.Static | Flags).Invoke(null, points), "Missing basic blade VFX socket");
                        Check(Vector2.Distance((Vector2)points[1], rigidBlade.transform.position) < 0.001f,
                            "Basic charge detached from the posed hand");
                        float length = rigidBlade.transform.TransformVector(Vector3.right * rigidBlade.sprite.bounds.size.x).magnitude;
                        if (bladeLength < 0) bladeLength = length;
                        Check(Mathf.Abs(length - bladeLength) < 0.001f, "Rigid blade changed length during downcut");
                        Check(Mathf.Abs(length - idleLength) < 0.01f, "Blade length changed between idle and attack");
                        Check(!rigidBlade.flipX && !rigidBlade.flipY, "Blade edge flipped during downcut");
                        var tip = rigidBlade.transform.TransformPoint(Vector3.right * rigidBlade.sprite.bounds.size.x);
                        Check(tip.y >= picture.transform.position.y - 0.03f, "Basic blade tip passed below the planted feet: " + name);
                        if (name == "BasicDowncut_05")
                            Check((tip.x - rigidBlade.transform.position.x) * side > 0, "Recovery blade turned behind boss");
                        Check(Vector2.Distance(picture.bounds.center, rigidBlade.transform.position) < picture.bounds.size.magnitude,
                            "Blade detached from body");
                    }
                    if (drawings.Count == 0 || drawings[drawings.Count - 1] != name) drawings.Add(name);
                    if (side == 1 && Time.time >= nextCapture) { Capture(); nextCapture += 1f / 24; }
                }
                Set(enemy, "running", true);
                Check(seen.Count == 1, "Expected one basic contact/projectile, got " + seen.Count);
                float expectedWarning = (float)Call(enemy, "Warning", 0.4f);
                Check(Mathf.Abs(firstRelease - expectedWarning) < 0.06f, "Basic warning changed");
                Check(Mathf.Abs(firstRecoveryAge - 2f / 12 / 2f) < 0.025f && firstRecoveryAge < 2f / 12 - 0.003f,
                    "Downstroke was not faster: recovery at " + firstRecoveryAge);
                Check(bladeLength > 0, "Rigid basic blade was never displayed");
                Check(drawings.Contains("BasicDowncut_01") && drawings.Contains("BasicDowncut_03") && drawings.Contains("BasicDowncut_04") && drawings.Contains("BasicDowncut_05"),
                    "Missing two-handed downcut drawing " + string.Join(",", drawings));
                Check(picture.sprite == idleSprite && !rigidBlade.enabled, "Basic did not return to the approved idle");
                foreach (int phase in new[] {1,2,3,4,5,6,7})
                    Check(meshes.ContainsKey(phase), "Missing basic body weight/settle phase " + phase);
                results.Add("PASS form=" + form + " facing=" + side + " melee=" + melee + " stroke=" + firstRecoveryAge
                    + " one release; " + string.Join(" > ", drawings));
            }
            Time.captureDeltaTime = 1f / 60;
            foreach (bool melee in new[] { true, false })
            {
                Reset(3, 1, melee); await Seconds(0.1f); Force(); await Seconds(0.1f);
                Call(enemy, "InterruptPattern"); Set(enemy, "running", true); await Seconds(0.3f);
                Check(((Transform)Get(enemy, "effectsRoot")).GetComponentsInChildren<KarmaBossAttack>().Length == 0,
                    "Interrupted windup left a basic attack");
                results.Add("PASS windup interruption melee=" + melee);
            }
            foreach (string ending in new[] { "interrupt", "stun", "death" })
            foreach (bool melee in new[] { true, false })
            {
                Reset(0, 1, melee); await Seconds(0.1f); Force();
                float deadline = Time.time + 2;
                while (Get(enemy, "state").ToString() != "Attack")
                { Check(Time.time < deadline, "No basic release before cleanup check"); await Frame(); }
                var effects = (Transform)Get(enemy, "effectsRoot");
                var animator = Get(enemy, "animator");
                if (ending == "death") enemy.TakeDamage(enemy.MaxHealth * 10);
                else if (ending == "stun") Set(enemy, "pendingParry", true);
                else { Call(enemy, "InterruptPattern"); Set(enemy, "running", true); }
                await Seconds(0.2f);
                Check(effects == null || effects.GetComponentsInChildren<KarmaBossAttack>().Length == 0,
                    ending + " left a live basic contact/projectile");
                Check(!(bool)Get(animator, "basicPresentationActive"), ending + " kept the basic pose active");
                var blade = enemy != null ? enemy.transform.Find("Artwork/Guardian sprite/Basic rigid blade") : null;
                Check(blade == null || !blade.GetComponent<SpriteRenderer>().enabled, ending + " left the cancelled strike blade visible");
                if (ending == "interrupt")
                {
                    // InterruptPattern clears the cast; its caller owns the next state.
                    Set(enemy, "state", Enum.Parse(Get(enemy, "state").GetType(), "Approach"));
                    await Seconds(0.15f);
                    Check(blade != null && !blade.GetComponent<SpriteRenderer>().enabled
                        && AssetDatabase.GetAssetPath(blade.parent.GetComponent<SpriteRenderer>().sprite).EndsWith("/Idle.png"),
                        "Interruption did not restore the approved idle");
                }
                if (ending == "stun") Check(enemy.Stunned, "Basic did not yield to stun");
                if (ending == "death") Check(enemy == null || !enemy.Alive, "Basic prevented death");
                results.Add("PASS released " + ending + " melee=" + melee);
            }
            if (!cleanupOnly)
            {
                // Verify the first skills after the weighted basic still use each form's registered art.
                Reset(3, 1, false); await Seconds(0.15f);
                foreach (var attack in new[] {EnemyAttack.SW01, EnemyAttack.SW02})
                {
                    var picture = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
                    var blade = picture.transform.Find("Cast rigid blade").GetComponent<SpriteRenderer>();
                    var binding = Resources.Load<KarmaSwordBasicArt>("SwordWave/Cast/WaveFinal");
                    var expected = attack == EnemyAttack.SW01 ? KarmaArtResource.Frames("SwordWave/Volley/WaveFinal") : binding.poses;
                    var seenFrames = new HashSet<Sprite>();
                    Force(attack); float deadline = Time.time + 7;
                    while ((bool)Get(enemy, "running"))
                    {
                        await Frame(); Check(Time.time < deadline, "Skill did not finish after basic mesh setup");
                        if (picture.sprite == binding.idle) continue;
                        int frame = Array.IndexOf(expected, picture.sprite);
                        Check(frame >= 0 && blade.enabled == (attack == EnemyAttack.SW02), "Wrong skill drawing or steel");
                        if (!seenFrames.Add(picture.sprite) || !blade.enabled) continue;
                        var source = expected[frame]; Vector2 pixel = binding.sockets[frame];
                        Vector2 grip = (new Vector2(pixel.x, source.rect.height - pixel.y) - source.pivot) / source.pixelsPerUnit;
                        Check(Vector2.Distance(blade.transform.localPosition, grip) < .001f, "Steel left the hilt");
                    }
                    Check(seenFrames.Count >= 6 && picture.sprite == binding.idle && !blade.enabled, "Skill/Idle regression");
                    Set(enemy, "running", true);
                    results.Add("PASS existing " + attack + " drawings, attachments and recovery");
                }
            }
            Check(runtimeError == null, runtimeError);
            Finish(cleanupOnly ? "PASS: 6 released interrupt/stun/death checks, including return to approved idle."
                : "PASS: 16 basic casts, both facings and four forms; 2 enraged final casts at 30 fps; weighted melee downcuts and single SW01 ranged swings with blade/VFX alignment; 2 windup interruptions; 6 released interrupt/stun/death checks; 2 existing SW01/SW02 attachment checks. Captured frames=" + capture);
        }
        catch (Exception error) { Finish("FAIL: " + error); Debug.LogException(error); }
        finally { Time.captureDeltaTime = 0; Application.logMessageReceived -= Error; EditorApplication.ExitPlaymode(); }
    }
    static void Error(string message, string stack, LogType type)
    { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) runtimeError = message + "\n" + stack; }
    static void Finish(string message)
    {
        SessionState.SetString(Key, "done");
        results.Insert(0, message);
        File.WriteAllLines(Output + "/result.txt", results);
        File.WriteAllText(Output + "/run.flag", "done");
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-runBasicVolleyReview") >= 0)
            EditorApplication.delayCall += () => EditorApplication.Exit(message.StartsWith("PASS") ? 0 : 1);
    }

    static async Task CheckAttackAppearance(int[] selectedForms, bool coreAttacksOnly, bool volleyOnly, bool rangedOnly = false)
    {
        Time.captureDeltaTime = 1f / 30;
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../output/attack-appearance"));
        Directory.CreateDirectory(folder);
        var geometry = typeof(KarmaEnemy).Assembly.GetType("KarmaPrototype.KarmaSwordWaveAnimation");
        var bladePoints = geometry.GetMethod("BladePoints", BindingFlags.Static | Flags);
        string[] forms = { "Wave", "WaveRise", "WaveWard", "WaveFinal" };
        using var samples = File.CreateText(folder + "/drawings.tsv");
        samples.WriteLine("form\tattack\tframe\tasset\tsprite\tscale\tsteelRatio\tenraged");
        foreach (bool enraged in new[] { false, true })
        foreach (int i in selectedForms)
        {
            var attacks = new List<EnemyAttack> { EnemyAttack.SWBasic, EnemyAttack.SWBasic, EnemyAttack.SW01, EnemyAttack.SW02 };
            if (!coreAttacksOnly)
            {
                if (i == 1 || i == 3) attacks.Add(EnemyAttack.SW03);
                if (i == 2 || i == 3) attacks.Add(EnemyAttack.SW04);
                if (i == 3) attacks.Add(EnemyAttack.SW05);
            }
            for (int j = 0; j < attacks.Count; j++)
            {
                if (rangedOnly && j == 0) continue;
                var attack = attacks[j];
                if (volleyOnly && attack != EnemyAttack.SW01) continue;
                string label = j == 0 ? "BasicMelee" : j == 1 ? "BasicRanged" : attack.ToString();
                int side = i % 2 == 0 ? -1 : 1;
                Reset(i, enraged ? -side : side, j == 0);
                if (enraged) typeof(KarmaEnemy).GetProperty("Health").SetValue(enemy, enemy.MaxHealth * .1f);
                var behavior = Get(enemy, "behavior");
                Set(behavior, "PracticeHold", true);
                await Seconds(.15f);
                var picture = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
                var art = Resources.Load<KarmaSwordBasicArt>("SwordWave/Basic/" + forms[i]);
                var ready = KarmaArtResource.Frames("SwordWave/Growth/" + forms[i] + "Standing")[1];
                Check(picture.sprite == ready, "Wrong combat idle for " + forms[i]);
                float idleScale = Mathf.Abs(picture.transform.lossyScale.x);
                var drawings = new HashSet<Sprite>();
                int first = capture;
                if (!enraged) Capture(folder);
                Force(attack);
                object counter = attack == EnemyAttack.SW04 ? Get(behavior, "counter") : null;
                bool requestedCounter = false, sawRaisedCounter = false;
                var actor = Get(enemy, "animator");
                float start = Time.time, nextCapture = start;
                do
                {
                    await Frame();
                    Check(Time.time - start < 40 && enemy.Alive, forms[i] + " " + label + " failed to finish");
                    var sprite = picture.sprite;
                    Check(sprite != null && picture.enabled, forms[i] + " " + label + " lost the body");
                    if (counter != null && !(bool)Get(enemy, "running") && !requestedCounter)
                    {
                        requestedCounter = true;
                        Call(behavior, "OnDamaged");
                    }
                    if (requestedCounter && (string)actor.GetType().GetProperty("SwordBodyAction", Flags).GetValue(actor) == "Counter")
                        sawRaisedCounter |= sprite.texture.name == "ShieldRaise";
                    if (drawings.Add(sprite))
                    {
                        if (volleyOnly && sprite.texture.name == "SW01Cast" && sprite.name.StartsWith("SW01_"))
                        {
                            Check(Array.IndexOf(KarmaArtResource.Frames("SwordWave/Volley/" + forms[i]),
                                sprite) >= 0,
                                "SW01 lost its authored wide stance in " + forms[i] + "/" + sprite.name);
                        }
                        object[] points = { picture, null, null, null };
                        float ratio = (bool)bladePoints.Invoke(null, points)
                            ? Vector2.Distance((Vector2)points[1], (Vector2)points[3]) / (art.bladeLength * idleScale) : -1;
                        samples.WriteLine(FormattableString.Invariant($"{forms[i]}\t{label}\t{capture}\t{AssetDatabase.GetAssetPath(sprite.texture)}\t{sprite.name}\t{Mathf.Abs(picture.transform.lossyScale.x) / idleScale:F4}\t{ratio:F4}\t{enraged}"));
                        if (ratio >= 0 && sprite != ready)
                            Check(Mathf.Abs(ratio - 1) < .035f, forms[i] + " " + label + " changed sword length on " + sprite.name + ": " + ratio);
                    }
                    if (!enraged && Time.time >= nextCapture) { Capture(folder); nextCapture += KarmaBootstrap.Step; }
                } while ((bool)Get(enemy, "running") || requestedCounter &&
                    ((bool)Get(counter, "guardResponsePending") || (bool)Get(counter, "guardResponseRunning")));
                if (requestedCounter) Check(sawRaisedCounter, forms[i] + " did not display the equipped counter");
                Set(enemy, "timer", float.MaxValue);
                Check(drawings.Count >= 3, forms[i] + " " + label + " only drew " + drawings.Count + " poses");
                float settleBy = Time.time + 1.5f;
                while (picture.sprite != ready && Time.time < settleBy) await Frame();
                Check(picture.sprite == ready, forms[i] + " " + label + " ended on " + picture.sprite.name);
                if (!enraged) Capture(folder);
                results.Add("PASS " + forms[i] + " " + label + " enraged=" + enraged + " poses=" + drawings.Count + " captures=" + first + ".." + capture);
                samples.Flush();
            }
        }
    }

    static async Task CheckBasicPractice()
    {
        var definition = System.Linq.Enumerable.First(KarmaBossPractice.Definitions, d => d.Kind == Essence.SwordWave);
        var inherited = new[] { Array.Empty<Essence>(), new[] { Essence.RisingSlash }, new[] { Essence.Guard },
            new[] { Essence.RisingSlash, Essence.Guard } };
        var forms = new[] { "Wave", "WaveRise", "WaveWard", "WaveFinal" };
        try
        {
            for (int i = 0; i < forms.Length; i++)
            {
                // Use the menu's real room, distance, selection and player-loop coroutine.
                // Only the test's inheritance list differs from the base practice menu.
                if (i > 0)
                    KarmaBossPractice.Register(new KarmaBossPractice.Definition(definition.Kind, definition.Name,
                        new[] { new KarmaBossPractice.Pattern(EnemyAttack.SWBasic, "기본 공격", inherited[i]) }));
                KarmaSwordPracticeMenu.Pattern0();
                float deadline = Time.time + 8;
                var order = new List<string>();
                var shots = new HashSet<KarmaBossAttack>();
                var binding = Resources.Load<KarmaSwordBasicArt>("SwordWave/Basic/" + forms[i]);
                Check(AssetDatabase.GetAssetPath(binding.poses[0]) == "Assets/Arts/SwordWave/" + forms[i] + "/BasicDowncut.png",
                    "Practice points to another form's melee drawings");
                int firstCapture = capture;
                float nextCapture = Time.time;
                do
                {
                    await Frame();
                    Check(Time.time < deadline, "Practice timed out for " + forms[i] + ": " + string.Join(",", order));
                    if (game.Enemies.Count == 0 || game.Enemies[0] == null) continue;
                    enemy = game.Enemies[0];
                    var animator = Get(enemy, "animator");
                    if (Get(animator, "motionForm") as string != forms[i]) continue;
                    var picture = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
                    var sprite = picture.sprite;
                    if (sprite != null && sprite.texture == binding.poses[0].texture)
                    {
                        if (order.Count == 0 || order[order.Count - 1] != sprite.name) order.Add(sprite.name);
                        Check(picture.transform.Find("Basic rigid blade").GetComponent<SpriteRenderer>().enabled,
                            "Practice downcut lost its sword");
                    }
                    foreach (var shot in game.World.GetComponentsInChildren<KarmaBossAttack>())
                        if (Get(shot, "owner") == (object)enemy)
                        {
                            Check(((Vector2)Get(shot, "velocity")).sqrMagnitude < .01f, "Practice selected a projectile");
                            shots.Add(shot);
                        }
                    if (order.Count == 0) continue;
                    if (Time.time >= nextCapture) { Capture(); nextCapture = Time.time + 1f / 30f - .001f; }
                    if (sprite == binding.idle && shots.Count > 0) break;
                } while (true);
                Check(string.Join(",", order) == "BasicDowncut_00,BasicDowncut_01,BasicDowncut_02,BasicDowncut_03,BasicDowncut_04,BasicDowncut_05"
                    && shots.Count == 1, "Practice drawings/contact: " + string.Join(",", order));
                results.Add("PASS practice " + forms[i] + " one contact; " + string.Join(">", order)
                    + "; captures=" + firstCapture + ".." + capture);
                KarmaBossPractice.Stop();
            }
        }
        finally { KarmaBossPractice.Stop(); KarmaBossPractice.Register(definition); }
    }

    // A repeatable first-pass pace reference: approach on foot, two basic swings
    // per opening, then back off. Ignore player deaths; keep boss AI and hit tests live.
    static async Task MeasureRoutePace(bool wardFirst)
    {
        var order = wardFirst ? new[] { Essence.SwordWave, Essence.Guard, Essence.RisingSlash }
            : new[] { Essence.SwordWave, Essence.RisingSlash, Essence.Guard };
        var swing = typeof(KarmaPlayer).GetMethod("Attack", Flags);
        Time.captureDeltaTime = 1f / 12;
        float total = 0;
        // The alternate route has exactly the same first two rooms.
        for (int stage = wardFirst ? 2 : 0; stage <= order.Length; stage++)
        {
            UnityEngine.Random.InitState(714 + stage);
            game.StartRun();
            for (int i = 0; i < stage; i++)
            { game.Player.Essences.Preview(order[i]); game.Player.Essences.Confirm(out _); }
            typeof(KarmaGame).GetProperty("StageIndex").SetValue(game, stage);
            Call(game, "LoadRoom", true);
            enemy = game.Enemies[0];
            var player = game.Player;
            var body = player.GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            Set(player, "invulnerableUntil", float.MaxValue);
            float hp = enemy.MaxHealth, start = Time.time, nextSwing = start;
            int swings = 0, launches = 0, wards = 0, otherSkills = 0;
            float lastStart = -1;
            while (game.IsCombat && enemy && enemy.Alive)
            {
                Check(Time.time - start < 550, "No clear within the reference window at stage " + stage);
                if (stage >= 2 && (bool)Get(enemy, "running"))
                {
                    float castAt = (float)Get(enemy, "patternStarted");
                    if (castAt != lastStart)
                    {
                        lastStart = castAt;
                        var pattern = (EnemyAttack)Get(enemy, "selected");
                        if (pattern == EnemyAttack.SW04) wards++;
                        if (pattern == EnemyAttack.SW03)
                        {
                            Check(otherSkills >= 3, "Early SW03 after " + otherSkills + " other skills");
                            launches++; otherSkills = 0;
                        }
                        else if (pattern != EnemyAttack.SWBasic) otherSkills++;
                    }
                }
                float dx = enemy.Position.x - player.Position.x;
                float gap = nextSwing - Time.time > 1.4f ? 12 : 3.5f;
                float step = Mathf.Clamp(Mathf.Abs(dx) - gap, -game.Config.moveSpeed * Time.deltaTime, game.Config.moveSpeed * Time.deltaTime);
                body.position = new Vector2(Mathf.Clamp(player.Position.x + Mathf.Sign(dx) * step,
                    KarmaStage.ArenaLeft + 1, KarmaStage.ArenaRight - 1), KarmaSpace.PlayerHalfHeight);
                player.transform.position = body.position;
                player.FaceGuardian(enemy.Position.x);
                if (Time.time >= nextSwing && Mathf.Abs(dx) <= game.Config.Techniques.longSlashReach)
                {
                    swing.Invoke(player, null);
                    nextSwing = Time.time + (++swings % 2 == 1 ? .45f : 2.4f);
                }
                await Awaitable.NextFrameAsync();
            }
            Check(game.Phase == RunPhase.GuardianFallen || stage == 3 && game.Phase == RunPhase.Ending,
                "Unexpected combat exit at stage " + stage);
            float elapsed = Time.time - start;
            total += elapsed;
            string split = $"Stage {stage + 1}: {hp:F0} HP, {elapsed:F1}s, {swings} swings, {launches} SW03 casts, {wards} SW04 casts";
            results.Add(split);
            Debug.Log(split);
        }
        results.Add($"Active combat and approach: {total:F1}s");
    }

    static async Task CheckBaseBalance()
    {
        Reset(0, 1, false);
        var behavior = Get(enemy, "behavior");
        var settings = game.Config.BossTuning.sword;
        float damage = game.Config.enemyDamage * game.Config.BossTuning.damageMultiplier * settings.damageScale;
        var seen = new HashSet<KarmaBossAttack>();
        var counts = new Dictionary<EnemyAttack, int>();
        var playerBody = game.Player.GetComponent<Rigidbody2D>();
        for (int turn = 1; turn <= 8; turn++)
        {
            bool basicTurn = turn % 2 == 0;
            bool close = turn == 2 || turn == 4;
            enemy.transform.position = new Vector2(20, KarmaSpace.GuardianGroundY);
            playerBody.position = new Vector2(close ? 23.2f : 38, KarmaSpace.PlayerHalfHeight);
            game.Player.transform.position = playerBody.position;
            Physics2D.SyncTransforms();
            // Offer an unobstructed, cooled-down backstep when the player closes again.
            if (turn == 4) Set(Get(behavior, "movement"), "nextSwordRetreat", 0f);
            Set(enemy, "running", false);
            Set(enemy, "timer", 0f);
            float deadline = Time.time + 8;
            while (!(bool)Get(enemy, "running")) { Check(Time.time < deadline, "AI did not choose an attack"); await Frame(); }
            var attack = (EnemyAttack)Get(enemy, "selected");
            counts.TryGetValue(attack, out int count);
            counts[attack] = count + 1;
            Check((attack == EnemyAttack.SWBasic) == basicTurn, "Unexpected attack on turn " + turn + ": " + attack);
            bool melee = (bool)behavior.GetType().GetProperty("BasicMeleeSelected").GetValue(behavior);
            if (turn == 2) Check(melee, "Expected close melee on the first basic");
            if (turn == 4) Check(!melee && enemy.Position.x < 16, "Expected a backstep followed by a ranged basic");
            float multiplier = attack == EnemyAttack.SW01 ? .4f : attack == EnemyAttack.SW02 ? .6f : .225f;
            int releases = 0;
            while ((bool)Get(enemy, "running"))
            {
                Check(Time.time < deadline + 8, "Cast did not finish");
                foreach (var shot in game.World.GetComponentsInChildren<KarmaBossAttack>())
                {
                    if (Get(shot, "owner") != (object)enemy || !seen.Add(shot)) continue;
                    Check((EnemyAttack)Get(shot, "sourcePattern") == attack && Mathf.Approximately((float)Get(shot, "damage"), damage * multiplier), "Incorrect contact damage for " + attack);
                    if (basicTurn) Check((((Vector2)Get(shot, "velocity")).sqrMagnitude < .01f) == melee, "Incorrect basic contact");
                    releases++;
                }
                await Frame();
            }
            Check(releases == (attack == EnemyAttack.SW01 ? 2 : 1), "Missing release for " + attack);
            results.Add($"Turn {turn}: {attack}, {releases} release(s), damage {damage * multiplier:F2}");
        }
        Check(counts[EnemyAttack.SWBasic] == 4 && counts[EnemyAttack.SW01] == 2 && counts[EnemyAttack.SW02] == 2, "Base attack mix");
    }

    static async Task CheckRangedVolley(int form, int side, bool enraged)
    {
        Reset(form, side, false);
        if (enraged) typeof(KarmaEnemy).GetProperty("Health").SetValue(enemy, enemy.MaxHealth * .1f);
        Check(enemy.Enraged == enraged, "Wrong basic enhancement state");
        await Seconds(.15f);
        string formName = new[] { "Wave", "WaveRise", "WaveWard", "WaveFinal" }[form];
        var frames = KarmaArtResource.Frames("SwordWave/Volley/" + formName);
        string sheet = "Assets/Arts/SwordWave/" + formName + "/SW01Cast.png";
        Check(frames.Length == 6 && Array.TrueForAll(frames, sprite => sprite != null && AssetDatabase.GetAssetPath(sprite) == sheet),
            "Missing ranged basic footwork for " + formName);
        var picture = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
        var idle = picture.sprite; var scale = picture.transform.localScale;
        var basicBlade = picture.transform.Find("Basic rigid blade").GetComponent<SpriteRenderer>();
        var castBlade = picture.transform.Find("Cast rigid blade").GetComponent<SpriteRenderer>();
        var animator = Get(enemy, "animator");
        var seen = new HashSet<KarmaBossAttack>(); var order = new List<int>();
        var geometry = typeof(KarmaEnemy).Assembly.GetType("KarmaPrototype.KarmaSwordWaveAnimation");
        int captureStart = capture;
        float start = Time.time, nextCapture = start, firstRelease = -1;
        Force();
        while ((bool)Get(enemy, "running"))
        {
            await Frame();
            Check(Time.time - start < 6, "Single ranged basic did not finish");
            foreach (var shot in game.World.GetComponentsInChildren<KarmaBossAttack>())
            {
                if (Get(shot, "owner") != (object)enemy) continue;
                if (firstRelease < 0) firstRelease = Time.time - start;
                seen.Add(shot);
                Check(((Vector2)Get(shot, "velocity")).sqrMagnitude > .01f, "Expected a ranged basic");
            }
            var source = picture.sprite;
            float fitted = (float)Call(animator, "VolleyBodyScale", source);
            Check(Mathf.Abs(picture.transform.localScale.y / scale.y - fitted) < .001f, "Basic and SW01 scale disagree");
            Check(!basicBlade.enabled && !castBlade.enabled, "Separate steel overlaps the painted SW01 sword");
            int drawing = Array.IndexOf(frames, source);
            if (drawing >= 0)
            {
                if (order.Count == 0 || order[order.Count - 1] != drawing) order.Add(drawing);
                object[] points = { picture, null, null, null };
                Check((bool)geometry.GetMethod("BladePoints", BindingFlags.Static | Flags).Invoke(null, points), "Missing ranged basic painted sword sockets");
                if (drawing == 1) Check(seen.Count == 1, "Front-foot contact must coincide with the basic projectile");
                if (seen.Count > 0) Check(drawing != 4 && drawing != 0, "Ranged basic restarted the second SW01 swing");
            }
            else Check(picture.sprite == idle, "Ranged basic fell back to an unrelated drawing");
            if (side == 1 && !enraged && Time.time >= nextCapture)
            { Capture(); nextCapture += KarmaBootstrap.Step; }
        }
        Set(enemy, "running", true);
        Check(seen.Count == 1, "Ranged basic emitted " + seen.Count + " projectiles");
        Check(Mathf.Abs(firstRelease - (float)Call(enemy, "Warning", .4f)) < .06f, "Ranged basic warning timing changed");
        Check(string.Join(",", order) == "4,0,1,2,3,5", "Single swing sequence: " + string.Join(",", order));
        Check(picture.sprite == idle && !basicBlade.enabled && !castBlade.enabled, "Single swing did not return to Idle");
        results.Add("PASS " + formName + " side=" + side + " enraged=" + enraged + " one projectile; 4>0>1>2>3>5>Idle; release=" + firstRelease + "; captures=" + captureStart + ".." + capture);
    }

    static async Task CheckCastCancellation(int form, EnemyAttack attack, bool melee)
    {
        foreach (string ending in new[] { "interrupt", "stun", "death" })
        {
            Reset(form, 1, melee); await Seconds(.1f); Force(attack);
            float deadline = Time.time + 5;
            while (!Array.Exists(game.World.GetComponentsInChildren<KarmaBossAttack>(), hit => Get(hit, "owner") == (object)enemy))
            { Check(Time.time < deadline, "Missing " + attack + " release"); await Frame(); }
            var animator = Get(enemy, "animator");
            if (ending == "death") enemy.TakeDamage(enemy.MaxHealth * 10);
            else if (ending == "stun") Set(enemy, "pendingParry", true);
            else
            {
                Call(enemy, "InterruptPattern"); Set(enemy, "running", true);
                Set(enemy, "state", Enum.Parse(Get(enemy, "state").GetType(), "Approach"));
            }
            await Seconds(.25f);
            Check(!(bool)Get(animator, "basicPresentationActive"), ending + " retained the basic attack pose");
            if (enemy != null)
            {
                var picture = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
                Check(!picture.transform.Find("Basic rigid blade").GetComponent<SpriteRenderer>().enabled, ending + " left a blade overlay");
                Check(!picture.transform.Find("Cast rigid blade").GetComponent<SpriteRenderer>().enabled, ending + " left the cast blade visible");
                if (ending == "interrupt")
                    Check(picture.sprite == (Sprite)Get(animator, "swordReady"),
                        "Interrupted cast did not restore the ready pose: " + picture.sprite.name);
            }
            results.Add("PASS form=" + form + " " + attack + " melee=" + melee + " " + ending);
        }
    }
}
#endif
