using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using KarmaPrototype;
using KarmaPrototype.EditorTools;

[InitializeOnLoad]
static class SwordGuardGrowthReview
{
    const string RiseFolder = "Temp/sword-rise-inheritance-review";
    const string GuardFolder = "Temp/sword-guard-inheritance-review";
    static string Folder => File.Exists(RiseFolder + "/state") ? RiseFolder :
        File.Exists(GuardFolder + "/state") ? GuardFolder : "output/sword-guard-inheritance-review";
    static string State => Folder + "/state";
    static bool running;
    static SwordGuardGrowthReview() { EditorApplication.update += Pump; }
    static void Pump()
    {
        if (File.Exists(State) && File.ReadAllText(State).Trim() == "restart") { if (EditorApplication.isPlaying) { File.WriteAllText(State,"start"); EditorApplication.ExitPlaymode(); return; } if (!EditorApplication.isPlayingOrWillChangePlaymode) File.WriteAllText(State,"start"); }
        if (EditorApplication.isPlaying) EditorApplication.QueuePlayerLoopUpdate();
        if (running || !File.Exists(State) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        string request = File.ReadAllText(State).Trim();
        if (request == "refresh-wave" && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            File.WriteAllText(State,"start");
            foreach (string file in Directory.GetFiles("Assets/Arts/SwordWave/Wave", "*.png"))
                AssetDatabase.ImportAsset(file.Replace('\\','/'), ImportAssetOptions.ForceUpdate);
            return;
        }
        if (request == "start")
        {
            running = true;
            if (EditorApplication.isPlayingOrWillChangePlaymode) { running=false; return; }
            if (SceneManager.GetActiveScene().isDirty ||
                SceneManager.GetActiveScene().path != "Assets/Scenes/KarmaPrototype.unity")
            { File.WriteAllText(State,"FAIL Editor in use"); return; }
            File.WriteAllText(State,"play"); EditorApplication.EnterPlaymode();
        }
        if (request == "play" && EditorApplication.isPlaying && UnityEngine.Object.FindAnyObjectByType<KarmaGame>() != null)
        { running = true; Play(); }
    }
    static KarmaGame director;
    static Task Frame() { var done=new TaskCompletionSource<bool>(); director.StartCoroutine(AtEnd(done)); return done.Task; }
    static IEnumerator AtEnd(TaskCompletionSource<bool> done) { yield return new WaitForEndOfFrame(); done.SetResult(true); }
    static async Task Until(Func<bool> condition)
    { for (int i=0; !condition(); i++) { if (i>1800) throw new Exception("Timed out in game transition"); await Frame(); } }
    static string N(float a) => a.ToString("F5",CultureInfo.InvariantCulture);
    static async Task<(float windup, float duration)> MeasureCombatCast(KarmaGame game, EnemyAttack attack)
    {
        KarmaBossPractice.Invoke(game, "LoadRoom", true);
        var enemy = game.Enemies[0];
        var actor = enemy.GetComponentInChildren<KarmaCharacterAnimator>();
        var body = enemy.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
        const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var behavior = KarmaBossPractice.Get(enemy, "behavior");
        typeof(KarmaEnemy).GetField("engaged", fields).SetValue(enemy, true);
        typeof(KarmaEnemy).GetField("selected", fields).SetValue(enemy, attack);
        typeof(KarmaEnemy).GetField("running", fields).SetValue(enemy, true);
        typeof(KarmaEnemy).GetField("patternStarted", fields).SetValue(enemy, enemy.FightSeconds);
        KarmaBossPractice.Invoke(behavior, "OnSelected");
        enemy.StartCoroutine((IEnumerator)KarmaBossPractice.Invoke(enemy, "RunPattern"));
        string drawing = attack == EnemyAttack.SW03 ? "GroundPlunge" : "ShieldRaise";
        await Until(() => body.sprite != null && body.sprite.texture.name == drawing &&
            float.IsNegativeInfinity((float)KarmaBossPractice.Get(actor, "swordBodyReleasedAt")));
        float start = (float)KarmaBossPractice.Get(actor, "swordBodyAt");
        await Until(() => (float)KarmaBossPractice.Get(actor, "swordBodyReleasedAt") >= start);
        float released = (float)KarmaBossPractice.Get(actor, "swordBodyReleasedAt");
        await Until(() => !(bool)KarmaBossPractice.Get(enemy, "running"));
        return (released - start, Time.time - start);
    }
    static void CheckSwordGrip(KarmaCharacterAnimator actor, SpriteRenderer body)
    {
        var sprite = body.sprite;
        if (!KarmaSwordGrowthSteel.TryMount(sprite.name, out var mount, out var cell) || !mount.Pommel.HasValue) return;
        Vector2 World(Vector2 pixel)
        {
            Vector2 p = Vector2.Scale(sprite.rect.size / cell, pixel);
            p.y = sprite.rect.height - p.y;
            return body.transform.TransformPoint((p - sprite.pivot) / sprite.pixelsPerUnit);
        }
        var blade = (SpriteRenderer)KarmaPrototype.EditorTools.KarmaBossPractice.Get(actor, "rehearsalBlade");
        Vector2 socket = World(mount.Grip);
        if (!blade || !blade.enabled || Vector2.Distance(blade.transform.position, socket) > 0.001f ||
            Vector2.Angle(socket - World(mount.Pommel.Value), blade.transform.TransformVector(Vector3.right)) > 0.1f)
            throw new Exception("Sword handle and blade do not meet on the same axis in " + sprite.name);
    }

    static string Geometry(SpriteRenderer body)
    {
        var sprite = body.sprite;
        var v = sprite.vertices; var u = sprite.uv;
        // Record the actual affine mapping from top-left source pixels to world height.
        var triangles = sprite.triangles;
        float largestArea = 0;
        int triangle = -1;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector2 a = u[triangles[i+1]] - u[triangles[i]], b = u[triangles[i+2]] - u[triangles[i]];
            float area = Mathf.Abs(a.x*b.y-a.y*b.x);
            if (area > largestArea) { largestArea = area; triangle = i; }
        }
        if (triangle < 0) throw new InvalidDataException("Empty sprite mesh for " + sprite.name);
        int width = sprite.texture.width, height = sprite.texture.height;
        if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sprite.texture)) is TextureImporter info)
            info.GetSourceTextureWidthAndHeight(out width, out height);
        var all=new List<string>();
        for (int i = triangle; i < triangle + 3; i++)
        { int n=triangles[i]; all.Add(N(u[n].x*width)); all.Add(N((1-u[n].y)*height)); all.Add(N(body.transform.TransformPoint(v[n]).y)); }
        return string.Join(",",all);
    }
    static async void Play()
    {
        var game=director=UnityEngine.Object.FindAnyObjectByType<KarmaGame>();
        var stamp=File.ReadAllText(Folder+"/run").Trim();
        int firstVariant = stamp switch { "after" => 1, "mastery" => 3, "mirror" => 4, "contact" => 5, _ => 2 };
        int lastVariant = stamp switch { "mastery" => 4, "after" or "contact" or "mirror" => 5, _ => 3 };
        if (stamp is "contact" or "mirror" or "mastery") stamp = "after";

        float delta=Time.captureDeltaTime; bool bg=Application.runInBackground;
        string error=null;
        void OnLog(string msg,string trace,LogType type) { if (type == LogType.Error || type == LogType.Exception) error??=msg; }
        try
        {
            Application.logMessageReceived+=OnLog;
            Application.runInBackground=true; Time.captureDeltaTime=1f/36;
            // Include each distinct ready pose and both possible final skill orders.
            for (int variant = firstVariant; variant <= lastVariant; variant++)
            {
            int route = variant == 5 ? 2 : Math.Min(variant, 3);
            bool inheritRise = stamp == "rise" || variant >= 4;
            var dir=Folder+"/"+stamp+variant; Directory.CreateDirectory(dir);
            File.WriteAllText(Folder+"/progress",stamp+" route "+route+" setup");
            game.StartRun();
            foreach (var kind in route == 1 ? Array.Empty<Essence>() : route==2 ? new[]{Essence.SwordWave} : new[]{Essence.SwordWave,inheritRise?Essence.Guard:Essence.RisingSlash})
            {game.Player.Essences.Preview(kind); game.Player.Essences.Confirm(out _);}
            typeof(KarmaGame).GetProperty("StageIndex").SetValue(game,route-1);
            KarmaPrototype.EditorTools.KarmaBossPractice.Invoke(game,"LoadRoom",true);
            await Until(()=>game.IsCombat && game.Enemies.Count>0);
            File.WriteAllText(Folder+"/progress",stamp+" route "+route+" combat");
            var old=game.Enemies[0];
            int facing = (route == 2 ? -1 : 1) * (variant >= 4 ? -1 : 1);
            var art=old.transform.Find("Artwork"); var sc=art.localScale; sc.x=facing*Mathf.Abs(sc.x);art.localScale=sc;
            old.TakeDamage(10000000); await Until(()=>game.Phase==RunPhase.Choosing);
            File.WriteAllText(Folder+"/progress",stamp+" route "+route+" choosing"); var previous=((Transform)KarmaPrototype.EditorTools.KarmaBossPractice.Get(game,"fallenGuardian")).GetComponentInChildren<SpriteRenderer>();
            File.AppendAllText(dir+"/poses.tsv",string.Join("\t",N(Time.time),"Fallen","Death",AssetDatabase.GetAssetPath(previous.sprite.texture),previous.sprite.name,Geometry(previous))+"\n");
            game.Choose(route == 1 ? Essence.SwordWave : inheritRise ? Essence.RisingSlash : Essence.Guard); game.ConfirmChoice(); await Until(()=>game.GuardianInheriting);
            var growth=UnityEngine.Object.FindAnyObjectByType<KarmaGuardianGrowth>(); var boss=game.Enemies[0];
            var actor=boss.GetComponentInChildren<KarmaCharacterAnimator>();
            var body=boss.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
            if (growth.Stage!=route || boss.PrimaryType!=Essence.SwordWave) throw new Exception("Wrong inheritance route");
            if (Mathf.Sign(body.transform.lossyScale.x) != facing) throw new Exception("Incorrect inheritance facing");
            File.WriteAllText(Folder+"/progress",stamp+" route "+route+" growth");
            var fixedPos=boss.Position;
            var seen=new HashSet<string>();
            var swordAttempts = new List<string>();
            var focus = (SpriteRenderer)KarmaPrototype.EditorTools.KarmaBossPractice.Get(growth, "focus");
            var hints = (SpriteRenderer[])KarmaPrototype.EditorTools.KarmaBossPractice.Get(growth, "ultimateHints");
            var hintTimes = new List<float>();
            float firstMark = -1, lastMark = -1;
            float planted = -1, waveStart = -1;
            float groundStart = -1, groundEnd = -1, wardStart = -1, wardEnd = -1, wardSnap = -1;
            var releases = new List<Essence>();
            var order = game.Player.Essences.PersonalizationOrder;
            var demos = (SpriteRenderer[])KarmaPrototype.EditorTools.KarmaBossPractice.Get(growth, "demonstrations");
            string form = route == 1 ? "Wave" : route == 3 ? "WaveFinal" : inheritRise ? "WaveRise" : "WaveWard";
            var ready = KarmaArtResource.Frames("SwordWave/Growth/" + form + "Standing")[1];
            var volley = KarmaArtResource.Frames("SwordWave/Volley/" + form);
            var volleySequence = new List<int>();
            int basicReleases = 0;
            bool basicVisible = false;
            int tick=0,frames=0;
            float previousStandingHeight=0f;
            float PaintedHeight(float fraction) => body.transform.TransformVector(Vector3.up *
                (body.sprite.rect.height * fraction / body.sprite.pixelsPerUnit)).magnitude;
            void Sample(string beat) {
                string key=beat+" "+body.sprite.name+" "+body.transform.lossyScale.ToString("F3")+" "+body.transform.position.y.ToString("F3")+" "+body.transform.localEulerAngles.z.ToString("F2");
                if(!seen.Add(key)) return;
                File.AppendAllText(dir+"/poses.tsv",string.Join("\t",N(Time.time),beat,actor.CurrentPose,AssetDatabase.GetAssetPath(body.sprite.texture),body.sprite.name,Geometry(body))+"\n");
            }
            while (game.GuardianInheriting && growth!=null)
            {
                if (tick++>1600 || error!=null || (boss.Position-fixedPos).sqrMagnitude>0.0001f) throw new Exception(error??"Boss origin moved or growth stalled");
                var beat=growth.CurrentBeat;
                Sample(beat.ToString());
                if (stamp == "after" && route == 2 && !inheritRise) CheckSwordGrip(actor, body);
                if (stamp != "before" && route == 3 && beat == KarmaGuardianGrowth.Beat.Foreshadow && body.sprite.name != "SwordRain_01")
                    throw new Exception("Final sword command lost its planted stance");
                if (stamp == "after") {
                    if(beat==KarmaGuardianGrowth.Beat.Ready && body.sprite!=ready) throw new Exception("Missing combat idle "+body.sprite.name);
                    if (route == 2 && beat == KarmaGuardianGrowth.Beat.Imitate) {
                        var key = growth.CurrentAttempt + "/" + body.sprite.name;
                        if (swordAttempts.Count == 0 || swordAttempts[swordAttempts.Count - 1] != key) swordAttempts.Add(key);
                    }
                    if (route == 2 && beat == KarmaGuardianGrowth.Beat.Inspect && focus.enabled)
                    {
                        var blade = (SpriteRenderer)KarmaPrototype.EditorTools.KarmaBossPractice.Get(actor, "rehearsalBlade");
                        if (body.sprite != KarmaArtResource.First("SwordWave/Growth/Reflection") || !blade || !blade.enabled)
                            throw new Exception("Missing weapon inspection or mounted steel");
                        var sprite = focus.sprite;
                        Vector2 core = (Vector2.Scale(sprite.rect.size, new Vector2(99f / 188, 109f / 253)) - sprite.pivot) / sprite.pixelsPerUnit;
                        Vector2 p = blade.transform.InverseTransformPoint(focus.transform.TransformPoint(core));
                        float along = p.x / blade.sprite.bounds.size.x;
                        if (along <= 0 || along >= 1 || Mathf.Abs(p.y) > .01f)
                            throw new Exception($"Inheritance mark is off the steel at {p}, fraction {along}");
                        if (firstMark < 0) firstMark = along;
                        lastMark = along;
                    }
                    if (route == 3 && beat == KarmaGuardianGrowth.Beat.Foreshadow && hintTimes.Count < hints.Length &&
                        hints[hintTimes.Count].enabled && hints[hintTimes.Count].color.a > .2f)
                        hintTimes.Add(growth.Age);
                    if (beat == (route == 3 ? KarmaGuardianGrowth.Beat.Combine : KarmaGuardianGrowth.Beat.Adapt)) {
                        if (route == 3)
                        {
                            bool ground = body.sprite.texture.name == "GroundPlunge";
                            bool ward = body.sprite.texture.name == "ShieldRaise";
                            if (ground && groundStart < 0) groundStart = growth.Age;
                            if (!ground && groundStart >= 0 && groundEnd < 0) groundEnd = growth.Age;
                            if (ward && wardStart < 0) wardStart = growth.Age;
                            if (!ward && wardStart >= 0 && wardEnd < 0) wardEnd = growth.Age;
                        }
                        if (planted < 0 && body.sprite.texture.name == "GroundPlunge"
                            && (int)KarmaPrototype.EditorTools.KarmaBossPractice.Get(actor, "swordGroundDrawing") == 4)
                            planted = growth.Age;
                        int drawing = Array.IndexOf(volley, body.sprite);
                        if (drawing >= 0 && (volleySequence.Count == 0 || volleySequence[volleySequence.Count - 1] != drawing))
                            volleySequence.Add(drawing);
                        bool visibleNow = demos[0].enabled && demos[0].color.a > 0.2f && order[0] == Essence.SwordWave;
                        if (visibleNow && !basicVisible) {
                            if (body.sprite != volley[1]) throw new Exception("Inherited wave launched outside its SW01 release drawing");
                            basicReleases++;
                        }
                        basicVisible = visibleNow;
                        for (int i = 0; i < route; i++) {
                            var skill = order[i];
                            if (skill == Essence.Guard && demos[i].enabled && wardSnap < 0) wardSnap = growth.Age;
                            if (skill == Essence.RisingSlash && demos[i].enabled && waveStart < 0) waveStart = growth.Age;
                            if (!demos[i].enabled || demos[i].color.a < 0.2f) continue;
                            if (skill == Essence.SwordWave && (body.sprite != ready && !volley.Contains(body.sprite)
                                || demos[i].color != KarmaSwordAttackPolish.WaveTint || demos[i].GetComponent<KarmaSwordSkillSurface>() != null))
                                throw new Exception("Incorrect ranged release " + body.sprite.name);
                            if (skill == Essence.RisingSlash && body.sprite.texture.name != "GroundPlunge")
                                throw new Exception("Missing planted strike " + body.sprite.name);
                            if (route == 3 && skill == Essence.RisingSlash)
                            {
                                var cue = demos[i];
                                float floorX = cue.transform.TransformPoint((KarmaSwordScarRise.FloorPixel - cue.sprite.pivot) / cue.sprite.pixelsPerUnit).x;
                                var held = (SpriteRenderer)KarmaPrototype.EditorTools.KarmaBossPractice.Get(actor, "swordGroundBlade");
                                float tipX = held.transform.TransformPoint(Vector3.right * held.sprite.bounds.size.x).x;
                                if ((floorX - tipX) * Mathf.Sign(body.transform.lossyScale.x) < 1)
                                    throw new Exception($"Rising blade at {floorX:F2} overlaps the held tip at {tipX:F2} on {body.sprite.name}");
                            }
                            if (skill == Essence.Guard && (!demos[i].forceRenderingOff || body.sprite.texture.name != "ShieldRaise"))
                                throw new Exception("Missing SW04 shield raise or dome " + body.sprite.name);
                            if (!releases.Contains(skill)) releases.Add(skill);
                        }
                    }
                }
                if (stamp == "rise") {
                    if (route==2 && beat==KarmaGuardianGrowth.Beat.Observe) previousStandingHeight=PaintedHeight(1137f / 426.6152f / 3);
                    if (beat==KarmaGuardianGrowth.Beat.Ready && body.sprite != ready)
                        throw new Exception("Missing inherited combat idle");
                    if (route==2 && beat==KarmaGuardianGrowth.Beat.Adapt && body.sprite.texture.name!="GroundPlunge")
                        throw new Exception("Wrong rise demonstration "+body.sprite.name);
                    if (route==2 && beat==KarmaGuardianGrowth.Beat.Inspect && actor.CurrentPose=="Growth/InspectWeapon" &&
                        (body.sprite != KarmaArtResource.First("SwordWave/Growth/Reflection")
                        || Mathf.Abs(PaintedHeight(1230f / 1333)-previousStandingHeight)>0.03f*previousStandingHeight))
                        throw new Exception("Incorrect inspection artwork or scale");
                }
                if (tick%3==0 && (stamp=="after" || stamp=="rise" && route==2)) {
                    var shot=ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(dir+"/"+(frames++).ToString("D4")+".jpg",shot.EncodeToJPG(88)); }
                    finally { UnityEngine.Object.Destroy(shot); }
                }
                await Frame();
            }
            Sample("After");
            if (stamp == "after") {
                if (route == 3)
                {
                    const float tolerance = KarmaBootstrap.Step + .002f;
                    bool riseFirst = order[1] == Essence.RisingSlash;
                    float gap = riseFirst ? wardStart - groundEnd : groundStart - wardEnd;
                    var groundCast = await MeasureCombatCast(game, EnemyAttack.SW03);
                    var wardCast = await MeasureCombatCast(game, EnemyAttack.SW04);
                    Debug.Log($"Sword inheritance vs combat (windup/total): SW03 {planted-groundStart:F3}/{groundEnd-groundStart:F3} vs {groundCast.windup:F3}/{groundCast.duration:F3}, SW04 {wardSnap-wardStart:F3}/{wardEnd-wardStart:F3} vs {wardCast.windup:F3}/{wardCast.duration:F3}");
                    if (Mathf.Abs(groundEnd - groundStart - groundCast.duration) > tolerance ||
                        Mathf.Abs(wardEnd - wardStart - wardCast.duration) > tolerance ||
                        Mathf.Abs(gap - (riseFirst ? .5f : 0)) > tolerance ||
                        Mathf.Abs(planted - groundStart - groundCast.windup) > tolerance ||
                        Mathf.Abs(wardSnap - wardStart - wardCast.windup) > tolerance)
                        throw new Exception($"Mastery timing: ground {groundStart:F2}/{planted:F2}/{groundEnd:F2}, ward {wardStart:F2}/{wardSnap:F2}/{wardEnd:F2}, gap {gap:F2}");
                }
                if ((route == 3 || route == 2 && inheritRise) && (planted < 0 || Mathf.Abs(waveStart - planted) > .04f))
                    throw new Exception($"SW03 contact at {planted:F2}s, first energy at {waveStart:F2}s");
                if (route == 2 && firstMark - lastMark < .2f)
                    throw new Exception("Inheritance mark did not travel down the sword");
                if (route == 3 && (hintTimes.Count != 3 || hintTimes[1] - hintTimes[0] < .32f || hintTimes[2] - hintTimes[1] < .32f))
                    throw new Exception("SW05 preview swords appeared too close together");
                var expectedSkills = route == 3 ? order.ToArray() : new[] { order[route - 1] };
                if (expectedSkills.Contains(Essence.SwordWave) && !volleySequence.SequenceEqual(new[] { 4, 0, 1, 2, 3, 5 }))
                    throw new Exception("Incomplete inherited SW01 swing: " + string.Join(", ", volleySequence));
                if (!releases.SequenceEqual(expectedSkills)) throw new Exception("Missing or out-of-order release " + string.Join(", ", releases));
                if (route != 2 && basicReleases != 1 ||
                    expectedSkills.Contains(Essence.Guard) && !seen.Any(x => x.Contains(" ShieldRaise_07 ")))
                    throw new Exception("Missing ranged swing or SW04 shield snap");
            }
            if (stamp == "after" && route == 2 && !inheritRise) {
                var expected = Enumerable.Range(1, 3).SelectMany(n => new[] { "Raise", "Upright" }.Select(p => n + "/GuardImitation_" + p));
                if (!swordAttempts.SequenceEqual(expected) ||
                    !seen.Any(x => x.StartsWith("Stagger GrowthStumble_01 ")) || !seen.Any(x => x.StartsWith("Falter GrowthFalter_02 ")))
                    throw new Exception("Incorrect sword rehearsal: " + string.Join(", ", swordAttempts));
            }
            if (!seen.Any(x=>x.StartsWith("Ready")) || !seen.Any(x=>x.StartsWith(route==3 ? "Combine" : "Adapt"))) throw new Exception("Missing inheritance demonstration");
            }
            File.WriteAllText(State,"PASS "+stamp+" inheritance routes");
        }
        catch (Exception ex) { File.WriteAllText(State,"FAIL "+ex); }
        finally { Application.logMessageReceived-=OnLog; Application.runInBackground=bg; Time.captureDeltaTime=delta; EditorApplication.ExitPlaymode(); }
    }
}
