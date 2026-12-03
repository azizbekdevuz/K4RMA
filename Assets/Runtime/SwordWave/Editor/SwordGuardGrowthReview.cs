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

        float delta=Time.captureDeltaTime; bool bg=Application.runInBackground;
        string error=null;
        void OnLog(string msg,string trace,LogType type) { if (type == LogType.Error || type == LogType.Exception) error??=msg; }
        try
        {
            Application.logMessageReceived+=OnLog;
            Application.runInBackground=true; Time.captureDeltaTime=1f/36;
            // Include each distinct ready pose and both possible final skill orders.
            for (int variant = stamp == "after" ? 1 : 2; variant <= (stamp == "after" ? 5 : 3); variant++)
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
            var art=old.transform.Find("Artwork"); var sc=art.localScale; sc.x=(route==2?-1:1)*Mathf.Abs(sc.x);art.localScale=sc;
            old.TakeDamage(10000000); await Until(()=>game.Phase==RunPhase.Choosing);
            File.WriteAllText(Folder+"/progress",stamp+" route "+route+" choosing"); var previous=((Transform)KarmaPrototype.EditorTools.KarmaBossPractice.Get(game,"fallenGuardian")).GetComponentInChildren<SpriteRenderer>();
            File.AppendAllText(dir+"/poses.tsv",string.Join("\t",N(Time.time),"Fallen","Death",AssetDatabase.GetAssetPath(previous.sprite.texture),previous.sprite.name,Geometry(previous))+"\n");
            game.Choose(route == 1 ? Essence.SwordWave : inheritRise ? Essence.RisingSlash : Essence.Guard); game.ConfirmChoice(); await Until(()=>game.GuardianInheriting);
            var growth=UnityEngine.Object.FindAnyObjectByType<KarmaGuardianGrowth>(); var boss=game.Enemies[0];
            var actor=boss.GetComponentInChildren<KarmaCharacterAnimator>();
            var body=boss.transform.Find("Artwork/Guardian sprite").GetComponent<SpriteRenderer>();
            if (growth.Stage!=route || boss.PrimaryType!=Essence.SwordWave) throw new Exception("Wrong inheritance route");
            File.WriteAllText(Folder+"/progress",stamp+" route "+route+" growth");
            var fixedPos=boss.Position;
            var seen=new HashSet<string>();
            var swordAttempts = new List<string>();
            var guardRecovery = new List<string>();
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
                    if (route == 2 && beat == KarmaGuardianGrowth.Beat.Inspect &&
                        (guardRecovery.Count == 0 || guardRecovery.Last() != body.sprite.name))
                        guardRecovery.Add(body.sprite.name);
                    if (beat == (route == 3 ? KarmaGuardianGrowth.Beat.Combine : KarmaGuardianGrowth.Beat.Adapt)) {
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
                            if (!demos[i].enabled || demos[i].color.a < 0.2f) continue;
                            if (skill == Essence.SwordWave && (body.sprite != ready && !volley.Contains(body.sprite)
                                || demos[i].color != KarmaSwordAttackPolish.WaveTint || demos[i].GetComponent<KarmaSwordSkillSurface>() != null))
                                throw new Exception("Incorrect ranged release " + body.sprite.name);
                            if (skill == Essence.RisingSlash && body.sprite.texture.name != "GroundPlunge")
                                throw new Exception("Missing planted strike " + body.sprite.name);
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
                    !seen.Any(x => x.StartsWith("Stagger GrowthStumble_01 ")) || !seen.Any(x => x.StartsWith("Falter GrowthFalter_02 ")) ||
                    !guardRecovery.SequenceEqual(new[] { "GrowthFalter_02", "GrowthFalter_01", "GuardImitation_Observe" }))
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
