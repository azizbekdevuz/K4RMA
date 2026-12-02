#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using KarmaPrototype;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class KarmaSwordCastRecoveryChecks
{
    static string Output => Path.Combine(Path.GetTempPath(),"KarmaSW05Display_a_6aa6c2","after");
    const string Key = "KarmaSW05Display_a_6aa6c2.after";
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static KarmaGame game;
    static KarmaEnemy enemy;
    static string UltimateOutput => Output;
    static bool started, preparing, ultimateCheck, volleyCheck, carryCheck, highChargeCheck;
    static string CaptureFolder => highChargeCheck ? "Temp/sw02-wave-smooth-cast" : volleyCheck ? "Temp/sw01-cast-review" : ultimateCheck ? UltimateOutput : Output;
    static int capture;
    static string runtimeError;
    static readonly List<string> results = new List<string>();

    static KarmaSwordCastRecoveryChecks() { EditorApplication.update += Pump; }
    static void Pump()
    {
        if (started && (ultimateCheck || volleyCheck)) { EditorApplication.QueuePlayerLoopUpdate(); return; }
        if (!File.Exists(Output + "/run.flag")) return;
        string request = File.ReadAllText(Output + "/run.flag").Trim();
        ultimateCheck = request == "sw05-downcut";
        carryCheck = request == "carry";
        volleyCheck = carryCheck || request == "volley";
        highChargeCheck = request == "import-wave-downcut" || request == "wave-downcut" || request == "wave-aimed-slash" || request == "wave-high-charge";
        if (!highChargeCheck && !ultimateCheck && !volleyCheck && request != "run" && request != "import" && request != "cleanup" && request != "counter" && request != "counter-sw02"
            && !request.StartsWith("resume ", StringComparison.Ordinal)) return;
        Application.runInBackground = true;
        EditorApplication.QueuePlayerLoopUpdate();
        if (!highChargeCheck && !ultimateCheck && !volleyCheck && SessionState.GetString(Key, "") == "done") return;
        if (!EditorApplication.isPlaying)
        {
            if (preparing || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            preparing = true; ShaderUtil.allowAsyncCompilation = false; AssetDatabase.ImportAsset("Assets/Arts/SwordWave/Resources/SwordWave/WaveFinal/SW05.png", ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            if (UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().isDirty)
            { Finish("FAIL: Save the modified open scene before running."); return; }
            SessionState.SetString(Key, "running");
            if (highChargeCheck || ultimateCheck || volleyCheck) Directory.CreateDirectory(CaptureFolder);
            try
            {
                // Rebuilding owned bindings is explicit; ordinary checks use the saved assets.
                if (request == "import") KarmaSwordBasicArtChecks.ImportCastWindups();
                if (request == "import-wave-downcut") KarmaSwordBasicArtChecks.ImportWaveDowncut();
            }
            catch (Exception error) { Finish("FAIL: artwork import " + error); return; }
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/KarmaPrototype.unity");
            EditorApplication.EnterPlaymode();
            return;
        }
        if (!started && (!(highChargeCheck || ultimateCheck || volleyCheck) || SessionState.GetString(Key, "") == "running")
            && UnityEngine.Object.FindAnyObjectByType<KarmaGame>() != null) { started = true; Run(); }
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
    static Vector2 MeshPoint(Sprite drawing, Vector2 original)
    {
        Vector2 pixel = original * drawing.pixelsPerUnit + drawing.pivot;
        float x = Mathf.Clamp(pixel.x / drawing.rect.width * 16, 0, 15.999f);
        float y = Mathf.Clamp(pixel.y / drawing.rect.height * 28, 0, 27.999f);
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), a = iy * 17 + ix;
        var vertices = drawing.vertices;
        return Vector2.Lerp(Vector2.Lerp(vertices[a], vertices[a + 1], x - ix),
            Vector2.Lerp(vertices[a + 17], vertices[a + 18], x - ix), y - iy);
    }
    public static void CheckWeight(Sprite drawing, Sprite source, SpriteRenderer blade, int frame, int form, Vector2 grip)
    {
        if (frame == 7) { Check(drawing == source, "Final settle changed original drawing"); return; }
        Check(drawing != source && drawing.texture == source.texture, "Weight pose repainted the approved art");
        var vertices = drawing.vertices; var uv = drawing.uv;
        Check(vertices.Length == 17 * 29, "Missing articulated cast mesh");
        float height = form == 2 ? 2.79f : form == 3 ? 2.77f : 2.68f;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector2 pixel = new Vector2(i % 17 * source.rect.width / 16, i / 17 * source.rect.height / 28);
            Vector2 expectedUv = new Vector2((source.rect.x + pixel.x) / source.texture.width,
                (source.rect.y + pixel.y) / source.texture.height);
            Check(Vector2.Distance(uv[i], expectedUv) < 0.00001f, "Weight mesh changed the original UVs");
            Vector2 original = (pixel - source.pivot) / source.pixelsPerUnit;
            if (original.y <= height * 0.11f)
                Check(Vector2.Distance(vertices[i], original) < 0.0001f, "Sole or ankle slid during the cast");
        }
        var triangles = drawing.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector2 a = vertices[triangles[i + 1]] - vertices[triangles[i]];
            Vector2 b = vertices[triangles[i + 2]] - vertices[triangles[i]];
            Check(a.x * b.y - a.y * b.x > 0, "Body mesh folded over itself");
        }
        Vector2 chest = new Vector2(0, height * 0.8f), shoulder = new Vector2(-height * 0.1f, height * 0.7f);
        Check(Mathf.Abs(Vector2.Distance(MeshPoint(drawing, chest), MeshPoint(drawing, shoulder))
            - Vector2.Distance(chest, shoulder)) < 0.0002f, "Upper body/arm proportions stretched");
        Vector2 socket = MeshPoint(drawing, grip);
        Check(Vector2.Distance(socket, blade.transform.localPosition) < 0.001f, "Steel detached from the posed hand");
        if (frame == 2 || frame == 4)
        {
            Vector2 hips = MeshPoint(drawing, new Vector2(0, height * 0.54f));
            Check(frame == 2 ? hips.x < -0.04f : hips.x > 0.08f, "Missing rear-to-front weight transfer");
            Check(hips.y < height * 0.54f - 0.04f, "Knees did not absorb the stance");
            Vector2 knee = new Vector2(height * 0.12f, height * 0.22f);
            Check(Vector2.Distance(MeshPoint(drawing, knee), knee) > 0.01f, "Lower body stayed static");
        }
    }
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
    static void Force(EnemyAttack attack)
    {
        Call(enemy, "InterruptPattern");
        Set(enemy, "selected", attack);
        Set(enemy, "direction", game.Player.Position.x < enemy.Position.x ? -1f : 1f);
        Call(Get(enemy, "behavior"), "OnSelected");
        Set(enemy, "running", true); Set(enemy, "patternStarted", enemy.FightSeconds);
        enemy.StartCoroutine((IEnumerator)Call(enemy, "RunPattern"));
    }
    static void Capture(Transform follow = null, string still = null)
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
            if (!ultimateCheck)
            {
                camera.orthographicSize = 8;
                camera.transform.position = new Vector3(enemy.Position.x + 4, 7, cameraPosition.z);
            }
            if (follow != null)
            {
                float bodyScale = Mathf.Abs(follow.lossyScale.y);
                // Keep the SW05 detail shot on one mark throughout takeoff, the three cuts and landing.
                Vector3 centre = ultimateCheck
                    ? new Vector3(KarmaStage.ArenaCenter, KarmaSpace.Units(4.5f), 0)
                    : follow.TransformPoint(Vector3.up * (highChargeCheck ? 2.1f : 1.5f));
                camera.orthographicSize = (highChargeCheck ? 2.85f : 2.35f) * bodyScale;
                camera.transform.position = new Vector3(centre.x, centre.y, cameraPosition.z);
            }
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,
                new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt });
            RenderTexture.active = rt; image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
            bool detail = ultimateCheck && follow != null;
            string prefix = detail ? "/detail-" : "/frame-";
            if (still != null) { File.WriteAllBytes(CaptureFolder + "/" + still + ".jpg", image.EncodeToJPG(90)); return; }
            File.WriteAllBytes(CaptureFolder + prefix + capture.ToString("D5") + ".jpg", image.EncodeToJPG(90));
            if (!detail) capture++;
        }
        finally
        { camera.targetTexture = previous; camera.rect = rect; camera.aspect = aspect; RenderTexture.active = active;
            camera.transform.position = cameraPosition; camera.orthographicSize = cameraSize;
            UnityEngine.Object.Destroy(image); RenderTexture.ReleaseTemporary(rt); }
    }
    static async Task CheckUltimate(int side, bool enraged)
    {
        Time.captureDeltaTime = 1f / (enraged ? 30 : 60);
        Reset(3, side, false);
        typeof(KarmaEnemy).GetProperty("Health").SetValue(enemy, enemy.MaxHealth * (enraged ? 0.1f : 0.5f));
        // Reset places the player across the room. Let the ordinary follow camera reach its mark before filming.
        await Seconds(1.5f);
        var picture = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
        var frames = KarmaArtResource.Frames("SwordWave/WaveFinal/SwordRain");
        var basic = Resources.Load<KarmaSwordBasicArt>("SwordWave/Basic/WaveFinal");
        var idle = KarmaArtResource.Frames("SwordWave/Growth/WaveFinalStanding")[1];
        var weapons = picture.GetComponentsInChildren<SpriteRenderer>().Where(r => r != picture).ToArray();
        Check(frames.Length == 13 && frames.Distinct().Count() == 13 && frames.All(f => f.name != "SwordRain_17"), "SW05 sheet or bindings incomplete");
        var seen = new List<int>();
        int commands = 0;
        float shortestBlade = float.MaxValue, longestBlade = 0;
        bool detonated = false;
        float idleCameraSize = game.GameCamera.orthographicSize;
        float largestCameraSize = idleCameraSize;
        var cameraFocus = typeof(KarmaEnemy).GetProperty("CameraFocus", Flags);
        Vector2 UnshakenCamera() => game.GameCamera.transform.position - (Vector3)Get(game, "lastShake");
        Vector2 combatCameraPosition;
        float settleStart = Time.unscaledTime;
        do
        {
            combatCameraPosition = UnshakenCamera();
            await Seconds(.25f);
            Check(Time.unscaledTime - settleStart < 8f, "Combat camera did not settle after the player was placed");
        } while (Vector2.Distance(UnshakenCamera(), combatCameraPosition) > .001f);
        combatCameraPosition = UnshakenCamera();
        float maximumStationaryPan = 0;
        float idleBodyScale = Mathf.Abs(picture.transform.lossyScale.y);
        var behavior = Get(enemy, "behavior");
        float start = Time.time, nextCapture = start;
        var actor = (KarmaCharacterAnimator)Get(enemy,"animator");
        using var trace = File.CreateText(Output + "/trace-" + side + "-" + enraged + ".txt");
        Force(EnemyAttack.SW05);
        while ((bool)Get(enemy, "running"))
        {
            await Frame();
            Check(Time.time - start < 30, "SW05 did not finish");
            int drawing = Array.IndexOf(frames, picture.sprite) + 1;
            Vector3 screen = game.GameCamera.WorldToViewportPoint(picture.bounds.center);
            trace.WriteLine(FormattableString.Invariant($"{Time.frameCount} {Time.time-start:F4} {capture} {drawing} {actor.GetType().GetProperty("SwordBodyAction", Flags).GetValue(actor)} {picture.sprite.name} {picture.enabled} {picture.color.r:F4} {picture.color.g:F4} {picture.color.b:F4} {picture.color.a:F4} {picture.transform.localPosition.x:F4} {picture.transform.localPosition.y:F4} {picture.transform.localScale.x:F3} {picture.transform.localScale.y:F3} {screen.x:F4} {screen.y:F4} {picture.sortingOrder} {enemy.Position.x:F3} {enemy.Position.y:F3}"));
            trace.Flush();
            Check(!weapons.Any(r => r.enabled), "Additional weapon rendered over SW05: " + picture.sprite.name);
            Check(cameraFocus.GetValue(enemy) == null, "SW05 took over the combat camera at drawing " + drawing);
            var unshakenCamera = UnshakenCamera();
            Check(Mathf.Abs(unshakenCamera.y - combatCameraPosition.y) < .02f, "SW05 camera followed the boss vertically");
            if (side == 1)
            {
                maximumStationaryPan = Mathf.Max(maximumStationaryPan, Vector2.Distance(unshakenCamera, combatCameraPosition));
                Check(maximumStationaryPan < .04f, "SW05 panned away from the stationary player");
            }
            largestCameraSize = Mathf.Max(largestCameraSize, game.GameCamera.orthographicSize);
            Check(largestCameraSize <= idleCameraSize * 1.01f, "SW05 zoomed out with both actors in view");
            if (drawing > 0)
                Check(Mathf.Abs(Mathf.Abs(picture.transform.lossyScale.y) / idleBodyScale - 1) < .01f,
                    "SW05 changed the displayed body scale at drawing " + drawing);
            if (Get(behavior, "finalDetonationContact") != null)
            {
                Check(commands == 3 && drawing == 9, "Explosion restarted the swing");
                detonated = true;
            }
            if (drawing > 0 && seen.LastOrDefault() != drawing)
            {
                seen.Add(drawing);
                Check(Mathf.Sign(picture.transform.lossyScale.x) == side, "Wrong SW05 facing");
                var geometry = typeof(KarmaEnemy).Assembly.GetType("KarmaPrototype.KarmaSwordWaveAnimation");
                object[] points = { picture, null, null, null };
                Check((bool)geometry.GetMethod("BladePoints", BindingFlags.Static | Flags).Invoke(null, points),
                    "Missing painted blade sockets " + drawing);
                Vector2 heel = picture.transform.InverseTransformPoint((Vector2)points[1]);
                Vector2 tip = picture.transform.InverseTransformPoint((Vector2)points[3]);
                float bladeLength = Vector2.Distance(heel, tip);
                Check(Mathf.Abs(bladeLength - basic.bladeLength) < .005f, "SW05 blade length " + bladeLength + " at drawing " + drawing);
                if (drawing == 6)
                    Check(heel.y > 2.85f && tip.x < heel.x && Mathf.Abs(heel.y - tip.y) < bladeLength * .07f,
                        "SW05 windup must lift the wrist above the crest with the sword almost level behind the hand");
                if (drawing == 7)
                    Check(tip.x > heel.x && Mathf.Abs(tip.y - heel.y) < .1f, "SW05 command must extend the blade level in front");
                if (drawing == 8 || drawing == 9)
                    Check(tip.x > heel.x && tip.y < heel.y && heel.y < 1.7f, "SW05 downcut must lower the blade forward");
                shortestBlade = Mathf.Min(shortestBlade, bladeLength);
                longestBlade = Mathf.Max(longestBlade, bladeLength);
                if (drawing == 7)
                {
                    var blade = game.World.GetComponentsInChildren<KarmaSW05RainBlade>().FirstOrDefault(b => !b.Landed);
                    Check(blade != null, "Command missed the release of the falling swords");
                    commands++;
                    if (side == -1 && !enraged && commands == 1)
                    {
                        int parries = game.Player.ParryCount;
                        float health = game.Player.Health;
                        Set(game.Player, "invulnerableUntil", 0f);
                        if (game.Player.TestInvincible) game.Player.ToggleTestInvincibility();
                        game.Player.BeginCounter();
                        Vector2 point = game.Player.DamageBounds.center;
                        enemy.TryAttackHit(point, point, Vector2.one, 1, (KarmaAttackContact)Get(blade, "contact"), 0,
                            sourcePattern: EnemyAttack.SW05);
                        Check(game.Player.ParryCount == parries + 1 && game.Player.Health == health && !enemy.Stunned,
                            "Parrying the rain did not preserve the cast");
                        Set(game.Player, "invulnerableUntil", Time.time + 100);
                    }
                }
                if (drawing == 9 && commands == 3 && side == -1 && !enraged)
                {
                    game.TogglePause();
                    try { await Task.Delay(180); Check(picture.sprite == frames[8], "Paused follow-through advanced"); }
                    finally { if (game.Paused) game.TogglePause(); }
                }
                if (drawing == 11 || drawing == 12)
                    Check(Mathf.Abs(enemy.Position.y - KarmaSpace.GuardianGroundY) < .025f, "Landing pose before ground contact");
            }
            else if (drawing == 0 && seen.Count > 0 && (bool)Get(enemy, "running"))
                Check(seen.Last() == 12 && picture.sprite == idle, "Unexpected SW05 drawing: " + picture.sprite.name);
            if (!enraged && side == 1 && Time.time >= nextCapture)
            {
                Capture(picture.transform);
                Capture();
                nextCapture += 1f / 24;
            }
        }
        var expected = new[] { 12,13,6,1,2,3,4,
            5,13,6,13,7,8,9, 5,13,6,13,7,8,9, 5,13,6,13,7,8,9,
            10,13,6,1,11,1,6,13,12 };
        Check(seen.SequenceEqual(expected), "SW05 sequence: " + string.Join(",", seen));
        Check(detonated, "Final detonation never became active");
        Check(picture.sprite == idle, "SW05 recovery did not return to Idle");
        results.Add("PASS WaveFinal side=" + side + " enraged=" + enraged + " seconds=" + (Time.time-start).ToString("F2")
            + " idleCamera=" + idleCameraSize.ToString("F3") + " largestCamera=" + largestCameraSize.ToString("F3")
            + (side == 1 ? " stationaryPan=" + maximumStationaryPan.ToString("F3") : "")
            + " bladeLength=" + shortestBlade.ToString("F4") + ".." + longestBlade.ToString("F4")
            + " textureBytes=" + UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(frames[0].texture)
            + " poses=" + string.Join(",", seen));
    }
    static async Task CheckUltimateInterruption(int drawing, bool death = false)
    {
        Reset(3, 1, false);
        await Seconds(.12f);
        var picture = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
        var frames = KarmaArtResource.Frames("SwordWave/WaveFinal/SwordRain");
        Force(EnemyAttack.SW05);
        float deadline = Time.time + 20;
        while (picture.sprite != frames[drawing - 1])
        { Check(Time.time < deadline, "SW05 did not reach " + drawing); await Frame(); }
        if (death) enemy.TakeDamage(enemy.MaxHealth * 10);
        else Call(enemy, "InterruptPattern");
        Check(!frames.Contains(picture.sprite) && !picture.GetComponentsInChildren<SpriteRenderer>().Any(r => r != picture && r.enabled),
            "SW05 artwork survived " + (death ? "death" : "interrupt"));
        results.Add("PASS WaveFinal " + (death ? "death" : "interrupt") + " at SW05 drawing " + drawing);
    }
    static void CheckCarry(string form, int side)
    {
        var actor = (KarmaCharacterAnimator)Get(enemy, "animator");
        var body = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
        var motion = actor.GetComponent<KarmaWaveMotion>();
        var poses = KarmaArtResource.Frames("SwordWave/Growth/" + form + "Standing");
        if (side>0) KarmaSwordBodyFrameChecks.CheckOriginalWalk(form,poses);
        var origin = enemy.transform.position;
        float stride = (float)Get(actor,"swordStride") * Mathf.Abs(actor.transform.lossyScale.x);
        Set(actor,"swordWasWalking",false); Set(actor,"swordWalkPhase",.001f); Set(actor,"swordWalkFacing",side);
        actor.GuardianPose("Idle",EnemyAttack.SWBasic,false,false);
        Call(actor,"RegisterSwordAppearance");
        Check(body.sprite==poses[1],form+" ready drawing");
        if(side>0) Capture(body.transform,form+"-ready");
        Call(motion,"ResetMotionState");
        var drawn = new HashSet<Sprite>();
        int count = KarmaArtResource.Frames("Motions12/" + form + "/Move").Length;
        Check(count == 6 && poses.Length == count + 2, form + " original walk count");
        for(int i=0;i<count;i++)
        {
            enemy.transform.position += Vector3.right * (side * stride/count);
            actor.GuardianPose("Approach",EnemyAttack.SWBasic,false,false);
            Call(motion,"AdvanceMotion",KarmaBootstrap.Step);
            Check(poses.Skip(2).Contains(body.sprite),form+" walk used "+body.sprite.name);
            drawn.Add(body.sprite);
            object[] points={body,null,null,null};
            Check((bool)typeof(KarmaEnemy).Assembly.GetType("KarmaPrototype.KarmaSwordWaveAnimation")
                .GetMethod("BladePoints",Flags|BindingFlags.Static).Invoke(null,points),"Missing walking sword");
            Vector2 delta=body.transform.InverseTransformPoint((Vector2)points[3])-body.transform.InverseTransformPoint((Vector2)points[1]);
            Check(delta.x>0 && delta.y<0 && Mathf.Abs(delta.magnitude-(form=="WaveWard"?1.65f:1.90f))<.003f,
                form+" walking blade "+delta);
            if(side>0) Capture(body.transform,form+"-walk-"+i);
        }
        Check(drawn.Count==count,form+" walking skipped a contact");
        for (int i=0; i<3; i++)
        {
            actor.GuardianPose("Idle",EnemyAttack.SWBasic,false,false);
            Call(motion,"AdvanceMotion",KarmaBootstrap.Step);
        }
        Check(body.sprite==poses[1],form+" stopping did not settle to the forward carry");
        enemy.transform.position=origin;
        results.Add("PASS "+form+" forward carry, six original walking drawings, side="+side);
    }

    static async Task CheckVolley(string formName, int side)
    {
        var body = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
        var blade = body.transform.Find("Cast rigid blade").GetComponent<SpriteRenderer>();
        var frames = KarmaArtResource.Frames("SwordWave/Volley/" + formName);
        Check(frames.Length == 6, "Missing original volley for " + formName);
        var basic = Resources.Load<KarmaSwordBasicArt>("SwordWave/Basic/" + formName);
        var normalScale = (Vector3)Get(Get(enemy, "animator"), "pictureScale");
        var geometry = typeof(KarmaEnemy).Assembly.GetType("KarmaPrototype.KarmaSwordWaveAnimation");
        var seen = new HashSet<KarmaBossAttack>();
        var drawings = new List<string>();
        var ready = KarmaArtResource.Frames("SwordWave/Growth/" + formName + "Standing")[1];
        (float idleX, float windupX) = formName switch {
            "WaveRise" => (.53f, .62f), "WaveWard" => (.52f, .583f),
            "WaveFinal" => (.52f, .616f), _ => (.47f, .60f)
        };
        float heightRatio = KarmaSwordBodyFrameChecks.HelmetToSole(frames[4], windupX)
            / KarmaSwordBodyFrameChecks.HelmetToSole(ready, idleX);
        float clipScale = -1;
        float start = Time.time, nextCapture = start, firstRelease = -1;
        int contacts = 0;
        float backswingAt = -1;
        Force(EnemyAttack.SW01);
        while ((bool)Get(enemy, "running"))
        {
            await Frame();
            Check(Time.time - start < 7, "SW01 did not finish");
            foreach (var shot in game.World.GetComponentsInChildren<KarmaBossAttack>())
            {
                if (Get(shot, "owner") != (object)enemy || !seen.Add(shot)) continue;
                if (firstRelease < 0) firstRelease = Time.time - start;
                Check(((Vector2)Get(shot, "velocity")).x * side > 0, "SW01 fired backwards");
            }
            Check(!blade.enabled, "SW01 drew a second sword");
            if ((bool)Get(enemy, "running") && !(drawings.Count == 0 && body.sprite == (Sprite)Get(Get(enemy,"animator"),"swordReady")))
            {
                Check(frames.Contains(body.sprite), "Unexpected SW01 drawing: " + body.sprite.name);
                string name = body.sprite.name;
                if (drawings.LastOrDefault() != name)
                {
                    drawings.Add(name);
                    if (name == "SW01_00" && backswingAt < 0) backswingAt = Time.time - start;
                    float scaleY = body.transform.localScale.y / normalScale.y;
                    if (clipScale < 0) clipScale = scaleY;
                    Check(Mathf.Abs(clipScale * heightRatio - 1) < .012f, formName + " SW01 opening helmet-to-sole / Ready = " + clipScale * heightRatio);
                    Check(Mathf.Abs(scaleY - clipScale) < .001f && Mathf.Abs(body.transform.localScale.x / normalScale.x - clipScale) < .001f,
                        formName + " changed the authored proportions during " + name);
                    object[] points = { body, null, null, null };
                    Check((bool)geometry.GetMethod("BladePoints", BindingFlags.Static | Flags).Invoke(null, points), "Missing SW01 blade " + name);
                    Vector2 heel = body.transform.InverseTransformPoint((Vector2)points[1]);
                    Vector2 tip = body.transform.InverseTransformPoint((Vector2)points[3]);
                    Check(Mathf.Abs(Vector2.Distance(heel, tip) - basic.bladeLength) < .002f, "Wrong SW01 blade length at " + name);
                    if (name == "SW01_01") contacts++;
                }
            }
            if (side > 0 && Time.time >= nextCapture)
            { Capture(body.transform); nextCapture += 1f / 24; }
        }
        Check(seen.Count == 2 && contacts == 2 && drawings.Contains("Windup_00")
            && drawings.Contains("SW01_00") && drawings.Contains("FollowThrough_00"), "SW01 sequence: " + string.Join(", ", drawings));
        Check(drawings.Count(n => n == "SW01_02") == 2 && drawings.Count(n => n == "SW01_03") == 2,
            "A subsequent warning or recovery cut the swing short: " + string.Join(", ", drawings));
        Check(Mathf.Abs(firstRelease - (float)Call(enemy, "Warning", 0.65f)) < 0.07f, "SW01 warning changed");
        Check(backswingAt >= 0 && firstRelease - backswingAt >= 2 * KarmaBootstrap.Step,
            "SW01 should visibly hold the wide backswing before release");
        if (side > 0) KarmaSwordBodyFrameChecks.CheckVolleyArmour(formName, (KarmaCharacterAnimator)Get(enemy, "animator"));
        results.Add("PASS " + formName + " SW01 side=" + side + ", two releases: " + string.Join(" > ", drawings));
    }
    static async void Run()
    {
        try
        {
            Application.runInBackground = true;
            Application.logMessageReceived += Error;
            game = UnityEngine.Object.FindAnyObjectByType<KarmaGame>();
            Check(game != null, "Missing game");
            string mode = File.ReadAllText(Output + "/run.flag").Trim();
            if (volleyCheck)
            {
                Time.captureDeltaTime = 1f / 60;
                string[] volleyForms = { "Wave", "WaveRise", "WaveWard", "WaveFinal" };
                for (int form = 0; form < volleyForms.Length; form++)
                foreach (int side in new[] { 1, -1 })
                {
                    Reset(form, side, false);
                    await Seconds(0.15f);
                    if (carryCheck) { CheckCarry(volleyForms[form], side); Reset(form, side, false); await Seconds(.15f); }
                    await CheckVolley(volleyForms[form], side);
                }
                Check(runtimeError == null, runtimeError);
                Finish("PASS: SW01 across four forms and both facings.");
                return;
            }
            if (ultimateCheck)
            {
                foreach (bool enraged in new[] {false, true})
                foreach (int side in new[] {1, -1}) await CheckUltimate(side, enraged);
                await CheckUltimateInterruption(2);
                await CheckUltimateInterruption(7);
                await CheckUltimateInterruption(11, death: true);
                Check(runtimeError == null, runtimeError);
                Finish("PASS: Three downcuts, held explosion, combat zoom, landing and cancellation. Captured frames=" + capture);
                return;
            }
            if (mode.StartsWith("counter", StringComparison.Ordinal))
            {
                Time.captureDeltaTime = 1f / 60;
                var attacks = mode == "counter-sw02" ? new[] { EnemyAttack.SW02 } : new[] { EnemyAttack.SW01, EnemyAttack.SW02 };
                foreach (var previousAttack in attacks)
                {
                    Reset(3, 1, false); await Seconds(0.1f);
                    Call(enemy, "InterruptPattern"); Set(enemy, "running", true);
                    Set(enemy, "selected", previousAttack);
                    Set(enemy, "state", Enum.Parse(Get(enemy, "state").GetType(), "Approach"));
                    var actor = (KarmaCharacterAnimator)Get(enemy, "animator");
                    Call(actor, "PrepareSwordBody", "Counter", 0.5f, 0);
                    actor.GuardianPose("Approach", previousAttack, false, false);
                    Call(actor, "ReleaseSwordBody", "Counter", 0);
                    await Frame();
                    var picture = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
                    Check(picture.sprite.texture.name == "SW04", "Previous " + previousAttack + " replaced the independent counter gesture");
                    Check(!picture.transform.Find("Cast rigid blade").GetComponent<SpriteRenderer>().enabled,
                        "Counter inherited a stale cast blade");
                    results.Add("PASS independent SW04 after " + previousAttack);
                }
                Check(runtimeError == null, runtimeError);
                Finish("PASS: " + attacks.Length + " independent counter presentation checks.");
                return;
            }
            bool cleanupOnly = File.ReadAllText(Output + "/run.flag").Trim() == "cleanup";
            int firstVariant = 0;
            if (mode.StartsWith("resume ", StringComparison.Ordinal))
            {
                var resume = mode.Split(' ');
                firstVariant = int.Parse(resume[1]); capture = int.Parse(resume[2]);
                Check(firstVariant > 0 && firstVariant <= 4 && capture > 0, "Invalid resume point");
                results.AddRange(File.ReadAllLines(Output + "/result.txt").Where(line => line.StartsWith("PASS ")));
                Check(results.Count == firstVariant * 4, "Resume is missing completed form checks");
                Check(File.Exists(Output + "/frame-" + (capture - 1).ToString("D5") + ".jpg"), "Resume is missing earlier captures");
            }
            string[] forms = { "Wave", "WaveRise", "WaveWard", "WaveFinal" };
            var uprightToReady = new float[forms.Length];
            var attacksToCheck = highChargeCheck ? new[] { EnemyAttack.SW02 } : new[] { EnemyAttack.SW01, EnemyAttack.SW02 };
            for (int variant = firstVariant; variant < (cleanupOnly ? 0 : highChargeCheck ? 1 : 5); variant++)
            foreach (int side in variant == 4 ? new[] { 1 } : new[] { 1, -1 })
            foreach (var attack in attacksToCheck)
            {
                int fps = variant == 4 || highChargeCheck && side < 0 ? 30 : 60;
                Time.captureDeltaTime = 1f / fps;
                int form = Mathf.Min(variant, 3);
                Reset(form, side, false);
                if (variant == 4)
                {
                    typeof(KarmaEnemy).GetProperty("Health").SetValue(enemy, enemy.MaxHealth * 0.1f);
                    Check(enemy.Enraged, "Missing enraged final");
                }
                await Seconds(0.15f);
                if (attack == EnemyAttack.SW01)
                {
                    await CheckVolley(forms[form], side);
                    continue;
                }
                var actor = (KarmaCharacterAnimator)Get(enemy, "animator");
                var picture = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
                var blade = picture.transform.Find("Cast rigid blade").GetComponent<SpriteRenderer>();
                var idle = picture.sprite; var scale = picture.transform.localScale;
                var standing = KarmaArtResource.Frames("SwordWave/Growth/" + forms[form] + "Standing")[1];
                var binding = Resources.Load<KarmaSwordBasicArt>("SwordWave/Cast/" + forms[form]);
                Check(idle == standing && binding.poses.Length == 16, "Incorrect ready pose or cast binding");
                if (side == 1 && variant is 2 or 3)
                    KarmaSwordBodyFrameChecks.CheckCastShield(binding.poses[0].texture, forms[form]);
                float idleLength = binding.bladeLength * Mathf.Abs(picture.transform.lossyScale.x);
                if (uprightToReady[form] == 0)
                {
                    float ready = KarmaSwordBodyFrameChecks.HelmetToSole(idle, new[] { .47f, .53f, .52f, .52f }[form]);
                    float opening = KarmaSwordBodyFrameChecks.HelmetToSole(binding.poses[0], new[] { .255f, .50f, .37f, .48f }[form]);
                    uprightToReady[form] = opening / ready;
                }
                float castScale = 0;
                if (highChargeCheck) Capture(picture.transform);
                else if (side == 1) { Capture(); Capture(); Capture(); }
                var seen = new HashSet<KarmaBossAttack>(); var drawings = new List<string>();
                float start = Time.time, nextCapture = start, firstRelease = -1, chargeAt = -1, swingAt = -1, lowAt = -1;
                int contacts = 0;
                string lastCapturePose = null;
                var basic = Resources.Load<KarmaSwordBasicArt>("SwordWave/Basic/" + forms[form]);
                var reference = Resources.Load<KarmaSwordBasicArt>("SwordWave/Cast/Wave");
                Check(binding.poses.Select(p => p.name).SequenceEqual(reference.poses.Select(p => p.name))
                    && binding.angles.SequenceEqual(reference.angles), "Different SW02 motion for " + forms[form]);
                Check(binding.blade == basic.blade && binding.bladeLength == basic.bladeLength, "Wrong form steel");
                if (form > 0) Check(binding.poses.All(p => p.texture != reference.poses[0].texture), "Missing inherited armour");
                for (int i = 1; i < binding.angles.Length; i++)
                    Check(Mathf.Abs(Mathf.DeltaAngle(binding.angles[i - 1], binding.angles[i])) <= 56f,
                        "Abrupt SW02 blade reversal at " + binding.poses[i].name);
                Force(attack);
                while ((bool)Get(enemy, "running"))
                {
                    await Frame();
                    Check(Time.time - start < 7, "Cast did not finish");
                    foreach (var shot in game.World.GetComponentsInChildren<KarmaBossAttack>())
                    {
                        if (Get(shot, "owner") != (object)enemy || !seen.Add(shot)) continue;
                        if (firstRelease < 0) firstRelease = Time.time - start;
                        var velocity = (Vector2)Get(shot, "velocity");
                        Check(velocity.x * side > 0 && Mathf.Abs(velocity.y) < 0.001f, "Projectile direction changed");
                        Check(picture.sprite == binding.poses[11], "Shot missed the contact drawing");
                    }
                    string name = picture.sprite.name;
                    if ((drawings.Count > 0 || picture.sprite != idle) && drawings.LastOrDefault() != name)
                    { drawings.Add(name); if (name == "SW02Downcut_06") contacts++; }
                    if (picture.sprite != idle)
                        Check(binding.poses.Contains(picture.sprite) && blade.enabled, "Missing authored body or steel: " + name);
                    float currentScale = picture.transform.localScale.y / scale.y;
                    if (picture.sprite != idle && castScale == 0)
                    {
                        castScale = currentScale;
                        float visibleHeight = uprightToReady[form] * castScale;
                        Check(visibleHeight >= .988f && visibleHeight <= 1.012f,
                            forms[form] + " SW02 opening helmet-to-sole / Ready = " + visibleHeight);
                    }
                    Check(Mathf.Abs(currentScale - (picture.sprite == idle ? 1 : castScale)) < .001f &&
                        Mathf.Abs(picture.transform.localScale.x / scale.x - currentScale) < .001f,
                        forms[form] + " changed body proportions during " + name);
                    if (blade.enabled)
                    {
                        Check(blade.sortingOrder > picture.sortingOrder, "SW02 steel hidden by the shield or mantle: " + name);
                        int drawing = (int)Get(actor, "swordCastDrawing");
                        if (drawing == 12 && lowAt < 0) lowAt = Time.time - start;
                        if (firstRelease < 0)
                        {
                            bool charging = game.World.GetComponentsInChildren<KarmaSwordWaveAnimation>()
                                .Any(fx => Get(fx, "owner") == (object)enemy && Get(fx, "playback").ToString() == "Charge");
                            Check(charging == (drawing >= 6), "Charge and overhead drawing disagree at " + name);
                            if (drawing == 7 && swingAt < 0) swingAt = Time.time - start;
                        }
                        if (name == "SW02Downcut_04")
                        {
                            Check(firstRelease < 0 && drawing == 6, "High charge outside SW02 windup");
                            Check(blade.transform.localPosition.y > 2.48f && blade.sprite == binding.blade,
                                "Basic blade not held above the helmet");
                            if (chargeAt < 0) chargeAt = Time.time - start;
                        }
                        var source = binding.poses[drawing];
                        Vector2 pixel = binding.sockets[drawing];
                        Vector2 grip = (new Vector2(pixel.x, source.rect.height - pixel.y) - source.pivot) / source.pixelsPerUnit;
                        Check(picture.sprite == source && Vector2.Distance(blade.transform.localPosition, grip) < .001f,
                            "Authored joints or two-handed grip changed: " + name);
                        var original = reference.poses[drawing];
                        Vector2 originalGrip = (new Vector2(reference.sockets[drawing].x,
                            original.rect.height - reference.sockets[drawing].y) - original.pivot) / original.pixelsPerUnit;
                        float heightRatio = form == 2 ? 2.79f / 2.68f : form == 3 ? 2.77f / 2.68f : 1;
                        Check(Vector2.Distance(grip, originalGrip * heightRatio) < .002f, "Grip changed relative to feet");
                        if (drawing == 11) Check(firstRelease >= 0, "Downcut before shot");
                        float length = blade.transform.TransformVector(Vector3.right * blade.sprite.bounds.size.x).magnitude;
                        Check(Mathf.Abs(length - idleLength) < 0.01f, "Blade length changed from Idle");
                        Check(!blade.flipX && !blade.flipY, "Blade edge flipped");
                        var tip = blade.transform.TransformPoint(Vector3.right * blade.sprite.bounds.size.x);
                        Check(tip.y >= picture.transform.position.y - 0.03f, "Blade crossed below feet: " + name);
                        if (drawing == 6)
                            Check((tip.x - blade.transform.position.x) * side < -length * 0.5f && tip.y < blade.transform.position.y,
                                "Sword did not load down behind the boss");
                        if (drawing == 11 || drawing == 12)
                            Check((tip.x - blade.transform.position.x) * side > 0, "Release points backwards");
                        object[] points = { picture, null, null, null };
                        var animation = typeof(KarmaEnemy).Assembly.GetType("KarmaPrototype.KarmaSwordWaveAnimation");
                        Check((bool)animation.GetMethod("BladePoints", BindingFlags.Static | Flags).Invoke(null, points), "Missing charge socket");
                        Check(Vector2.Distance((Vector2)points[1], blade.transform.position) < 0.001f
                            && Vector2.Distance((Vector2)points[3], tip) < 0.001f, "Charge does not follow actual steel");
                    }
                    if ((side == 1 || highChargeCheck) && Time.time >= nextCapture)
                    {
                        if (highChargeCheck && side == 1 && name != lastCapturePose)
                        {
                            results.Add("FRAME " + capture + " " + name);
                            lastCapturePose = name;
                        }
                        Capture(highChargeCheck ? picture.transform : null);
                        nextCapture += 1f / 24;
                    }
                }
                Set(enemy, "running", true);
                Check(drawings.SequenceEqual(binding.poses.Select(p => p.name).Concat(new[] { idle.name })),
                    "Incorrect SW02 sequence: " + string.Join(" > ", drawings));
                float tracking = 0.34f * (float)enemy.GetType().GetProperty("Tempo", Flags).GetValue(enemy);
                Check(Mathf.Abs(chargeAt - tracking) <= 2f / fps, "Slow lift to the seventh drawing: " + chargeAt);
                Check(swingAt > chargeAt && Mathf.Abs(firstRelease - swingAt - 4f / 30) <= 1f / fps + .001f,
                    "Incorrect downstroke to release: " + (firstRelease - swingAt));
                Check(lowAt > firstRelease && Mathf.Abs(lowAt - firstRelease - 1f / 30) <= 1f / fps + .001f,
                    "Incorrect contact to low pose: " + (lowAt - firstRelease));
                Check(seen.Count == 1 && contacts == 1, "Release count changed: " + seen.Count + "/" + contacts);
                Check(firstRelease >= 0.34f * (float)enemy.GetType().GetProperty("Tempo", Flags).GetValue(enemy) + 0.8f - 0.05f, "SW02 fired before warning");
                Check(picture.sprite == idle && !blade.enabled, "Did not return to unchanged Idle");
                results.Add("PASS " + forms[form] + " " + attack + " side=" + side + " fps=" + fps
                    + " shots=" + seen.Count + " first=" + firstRelease.ToString("F3")
                    + " charge=" + chargeAt.ToString("F3") + " swing=" + swingAt.ToString("F3")
                    + " " + string.Join(" > ", drawings));
            }
            Time.captureDeltaTime = 1f / 60;
            foreach (var attack in attacksToCheck)
            foreach (string ending in highChargeCheck ? new[] { "interrupt", "stun", "death" } : new[] { "windup", "interrupt", "stun", "death" })
            {
                Reset(highChargeCheck ? 0 : 3, 1, false); await Seconds(0.1f); Force(attack);
                if (highChargeCheck)
                {
                    var body = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
                    float deadline = Time.time + 4;
                    while (body.sprite.name != "SW02Downcut_04")
                    { Check(Time.time < deadline, "High charge not reached before " + ending); await Frame(); }
                }
                else if (ending == "windup") await Seconds(0.12f);
                else
                {
                    float deadline = Time.time + 3;
                    while (!game.World.GetComponentsInChildren<KarmaBossAttack>().Any(s => Get(s, "owner") == (object)enemy))
                    { Check(Time.time < deadline, "No release before cleanup"); await Frame(); }
                }
                var actor = (KarmaCharacterAnimator)Get(enemy, "animator");
                var blade = enemy.transform.Find("Artwork/Guardian sprite/Cast rigid blade").GetComponent<SpriteRenderer>();
                if (ending == "death") enemy.TakeDamage(enemy.MaxHealth * 10);
                else if (ending == "stun") Set(enemy, "pendingParry", true);
                else
                {
                    Call(enemy, "InterruptPattern"); Set(enemy, "running", true);
                    Set(enemy, "state", Enum.Parse(Get(enemy, "state").GetType(), "Approach"));
                }
                await Seconds(0.2f);
                Check(blade == null || !blade.enabled, ending + " left cast steel visible");
                if (ending == "stun") Check(enemy.Stunned, "Stun did not interrupt");
                if (ending == "death") Check(enemy == null || !enemy.Alive, "Death did not interrupt");
                if (highChargeCheck || ending == "windup")
                    Check(!game.World.GetComponentsInChildren<KarmaBossAttack>().Any(s => Get(s, "owner") == (object)enemy),
                        "Cancelled warning still fired");
                results.Add("PASS " + attack + " " + ending);
            }
            Check(runtimeError == null, runtimeError);
            if (highChargeCheck)
            {
                Finish("PASS: Wave-only SW02 two-handed downcut, sixteen poses, Idle scale and blade length, both facings, release and cancellation. Captured frames=" + capture);
                return;
            }
            Finish("PASS: 16 casts across four forms and both facings, 2 enraged final casts at 30 fps; shared SW02 timeline, sole registration, own-form steel and hand/blade/VFX attachment; 8 windup/interruption/stun/death checks. Basic and Idle assets unchanged. Captured frames=" + capture);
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
        File.WriteAllLines(CaptureFolder + "/result.txt", results);
        File.WriteAllText(Output + "/run.flag", "done");
    }
}
#endif
