#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using KarmaPrototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[InitializeOnLoad]
public static class KarmaMasteryChecks
{
    const string Session = "K4RMA.MasteryChecks";
    const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic;
    static bool started;
    static int assertions;

    static KarmaMasteryChecks()
    {
        EditorApplication.update += Tick;
    }

    public static void RunBatch()
    {
        SessionState.SetBool(Session, true);
        var gameView = EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView"));
        gameView.Show();
        EditorSceneManager.OpenScene("Assets/Scenes/KarmaPrototype.unity");
        EditorApplication.EnterPlaymode();
    }

    public static void RunAfterimagesBatch()
    {
        SessionState.SetBool(Session + ".AfterimagesOnly", true);
        RunBatch();
    }

    static void Tick()
    {
        if (!SessionState.GetBool(Session, false)) return;
        if (EditorApplication.isPlaying)
        {
            Application.runInBackground = true;
            EditorApplication.isPaused = false;
        }
        EditorApplication.QueuePlayerLoopUpdate();
        if (started || !EditorApplication.isPlaying || Time.frameCount < 4) return;
        started = true;
        Run();
    }

    static void Check(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new InvalidOperationException(message);
    }

    static async Task Until(Func<bool> done, string message)
    {
        double deadline = EditorApplication.timeSinceStartup + 30;
        while (!done())
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException(message);
            await Task.Delay(10);
        }
    }

    static int Uses(KarmaGame game, Essence skill) =>
        (int)typeof(KarmaEssences).GetMethod("BattleUses", Members)
            .Invoke(game.Player.Essences, new object[] { skill });

    static SpriteRenderer[] Layers(KarmaGuardianAfterimages afterimages, string field) =>
        (SpriteRenderer[])typeof(KarmaGuardianAfterimages).GetField(field, Members).GetValue(afterimages);

    static void RiseAt(KarmaGame game, KarmaEnemy boss)
    {
        game.Player.ResetForRoom(boss.Position + Vector2.left, false);
        game.Player.BeginRisingSlash();
    }

    static void BlockAt(KarmaGame game, KarmaEnemy boss)
    {
        game.Player.ResetForRoom(boss.Position + Vector2.left, false);
        game.Player.Essences.TryUse(Essence.Guard);
        game.Player.TakeDamage(1);
    }

    static async Task CheckAfterimages(KarmaGame game, Keyboard keyboard, Essence? expected)
    {
        game.StartRun();
        var boss = game.Enemies[0];
        var afterimages = boss.GetComponentInChildren<KarmaGuardianAfterimages>();
        Check(afterimages != null, "The neutral guardian owns the three display-only slots");
        var poses = Layers(afterimages, "poses");
        var glows = Layers(afterimages, "glows");
        float playerScale = Mathf.Abs(game.Player.GetComponentInChildren<SpriteRenderer>().transform.lossyScale.y);
        Check(poses.Length == 3 && poses.All(p => !p.enabled && p.sprite != null)
            && poses.Select(p => p.sprite).Distinct().Count() == 3 && glows.All(p => !p.enabled),
            "All three original technique poses start hidden");
        Check(poses[0].sharedMaterial.shader.name == "K4RMA/GuardianAfterimage"
            && poses[0].sharedMaterial.shader.isSupported && !ShaderUtil.ShaderHasError(poses[0].sharedMaterial.shader),
            "The afterimage tint shader is compiled and supported");
        var winner = expected ?? Essence.SwordWave;
        if (expected.HasValue)
        {
            game.Player.Essences.TryUse(Essence.RisingSlash);
            int nextFrame = Time.frameCount + 2;
            await Until(() => Time.frameCount >= nextFrame, "Whiff did not complete");
            Check(Uses(game, Essence.RisingSlash) == 0 && poses.All(p => !p.enabled),
                "A cast without a hit does not show the afterimage");
            if (expected == Essence.Guard) BlockAt(game, boss);
            RiseAt(game, boss);
            int rising = (int)Essence.RisingSlash, guard = (int)Essence.Guard;
            await Until(() => poses[rising].enabled && glows[rising].enabled,
                "A rising hit did not create its afterimage and flash");
            float opacity = poses[rising].color.a;
            float xOffset = poses[rising].bounds.center.x - boss.Position.x;
            Vector3 moved = boss.transform.position + Vector3.right * 2;
            boss.transform.position = moved;
            Check(Mathf.Abs(poses[rising].bounds.center.x - moved.x - xOffset) < 0.001f,
                "The slot offset remains fixed when the guardian moves");
            await Until(() => !glows[rising].enabled, "A rising hit's flash did not end");
            Check(poses[rising].color.a == opacity, "The pose remains at its learned opacity after its flash");
            if (expected != Essence.Guard)
            {
                BlockAt(game, boss);
                await Until(() => poses[guard].enabled && glows[guard].enabled,
                    "A successful guard did not create its afterimage and flash");
            }
            if (expected == Essence.RisingSlash)
            {
                RiseAt(game, boss);
                await Until(() => poses[rising].color.a > opacity, "A second rising hit did not increase opacity");
                Check(poses[rising].color.a > poses[guard].color.a, "More successful uses make a denser afterimage");
            }
            Check(poses.Where(p => p.enabled).All(p => (p.transform.position.x - boss.Position.x) * boss.Facing < 0
                && Mathf.Sign(p.transform.lossyScale.x) == boss.Facing
                && Mathf.Abs(p.transform.lossyScale.y - playerScale) < 0.001f),
                "Combat afterimages have the player's scale and trail the guardian in its facing");
        }
        Check(typeof(KarmaEnemy).GetProperty("TechniqueLine", Members).GetValue(boss) == null,
            "The neutral guardian no longer performs an imitation cue");
        if (expected == Essence.SwordWave)
        {
            game.Player.ResetForRoom(new Vector2(boss.Position.x - 2.2f, KarmaSpace.PlayerHalfHeight), false);
            boss.TakeDamage(boss.Health - game.Config.swordWaveDamage * 1.5f);
            game.Player.Essences.TryUse(Essence.SwordWave);
            await Until(() => poses[0].enabled && glows[0].enabled, "Sword wave did not flash on impact");
            Check(Uses(game, Essence.SwordWave) == 1, "The first sword wave was registered");
            Check(Mathf.Abs(poses[0].transform.localPosition.x) < Mathf.Abs(poses[1].transform.localPosition.x),
                "Sword wave occupies the nearest rear slot");
            game.Player.ResetForRoom(new Vector2(boss.Position.x - 2.2f, KarmaSpace.PlayerHalfHeight), false);
            game.Player.Essences.TryUse(Essence.SwordWave);
            await Until(() => !game.IsCombat, "The second sword wave did not kill");
            Check(Uses(game, Essence.SwordWave) == 2, "The lethal hit is included in the winning mastery");
        }
        else boss.TakeDamage(100000);

        var selected = poses[(int)winner];
        await Until(() => game.Phase == RunPhase.GuardianFallen && poses[1].transform.localPosition.y > 0
            && poses.All(p => p.enabled && p.color.a > 0.15f),
            "The defeated guardian did not present all three afterimages");
        Vector3 playerPosition = game.Player.transform.position;
        Vector3 showcaseOrigin = afterimages.transform.position;
        Check(poses.All(p => p.transform.position.y > playerPosition.y
                && Mathf.Abs(p.transform.lossyScale.y - playerScale) < 0.001f)
            && Mathf.Abs(poses[1].transform.position.x - showcaseOrigin.x) < 0.001f
            && Vector3.Distance(showcaseOrigin, playerPosition) < 0.5f,
            $"The defeat showcase presents three player-sized poses above the player "
                + $"(player {playerPosition}, anchor {showcaseOrigin}, pose {poses[1].transform.position}, scale {poses[1].transform.lossyScale.y}/{playerScale})");
        await Until(() => selected.enabled && poses.Where(p => p != selected).All(p => !p.enabled),
            "The losing afterimages did not fade out");
        await Until(() => game.GuardianInheriting && selected.enabled, "The selected afterimage did not carry into revival");
        var growth = afterimages.GetComponentInParent<KarmaGuardianGrowth>();
        Check(growth != null && growth.CurrentBeat == KarmaGuardianGrowth.Beat.Absorb
            && poses.Where(p => p != selected).All(p => !p.enabled),
            "Only the selection from automatic mastery enters the absorption");
        float startHeight = selected.bounds.center.y;
        await Until(() => selected.enabled && selected.bounds.center.y < startHeight - 0.3f,
            "The selected afterimage did not move towards the guardian");
        var impact = (SpriteRenderer)typeof(KarmaGuardianAfterimages).GetField("impact", Members).GetValue(afterimages);
        await Until(() => impact.enabled, "The absorption impact was not rendered");
        Check(!selected.enabled, "The selection disappears into the guardian before the form reveal");
        Check(game.Enemies[0].PrimaryType == winner && game.Player.Essences.PersonalizationOrder[0] == winner,
            "The absorbed technique, boss type and automatic personalization agree");
        var hud = game.GetComponent<KarmaHUD>();
        Check((string)typeof(KarmaHUD).GetField("entranceName", Members).GetValue(hud)
            == KarmaPatternCatalog.TypeName(game.Player.Essences.PersonalizationOrder), "The HUD uses the canonical type name");
        await BeginNextEncounter(game, keyboard, winner);
        Check(afterimages == null && game.World.GetComponentInChildren<KarmaGuardianAfterimages>() == null,
            "The display is cleaned up before Stage 2 combat");
    }

    static async Task BeginNextEncounter(KarmaGame game, Keyboard keyboard, Essence expected)
    {
        await Until(() => game.GuardianInheriting, "Automatic inheritance did not begin");
        Check(game.LastPersonalizedEssence == expected, "Unexpected automatic personalization");
        await Until(() => (bool)typeof(KarmaGame).GetProperty("EncounterPromptReady", Members).GetValue(game),
            "Boss entrance prompt did not appear");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
        await Until(() => !(bool)typeof(KarmaGame).GetProperty("AwaitingBossNameConfirmation", Members).GetValue(game),
            "Boss entrance did not receive Space");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        await Until(() => game.IsCombat, "Next encounter did not start");
        foreach (Essence skill in Enum.GetValues(typeof(Essence)))
            Check(Uses(game, skill) == 0, "New encounter starts with empty battle mastery");
    }

    static bool HasPattern(KarmaEnemy boss, EnemyAttack attack) =>
        ((List<EnemyAttack>)typeof(KarmaEnemy).GetField("attacks", Members).GetValue(boss)).Contains(attack);

    static void CheckRules()
    {
        var skills = (Essence[])Enum.GetValues(typeof(Essence));
        foreach (Essence first in skills)
        foreach (Essence second in skills)
        {
            if (first == second) continue;
            var state = new KarmaProgressionState();
            state.RecordSuccessfulUse(second);
            state.RecordSuccessfulUse(first);
            Check(state.NextPersonalization == second, "First successful use breaks a nonzero tie");
            state.RecordSuccessfulUse(first);
            Check(state.NextPersonalization == first && state.TryInternalize(first), "Higher mastery wins");
            state.BeginBattle();
            Check(state.NextPersonalization == second, "Previous mastery breaks a battle with no uses");
            state.RecordSuccessfulUse(first);
            state.RecordSuccessfulUse(first);
            state.RecordSuccessfulUse(second);
            Check(state.NextPersonalization == second && state.TryInternalize(second), "Already personalized skills are excluded");
            state.BeginBattle();
            Essence last = (Essence)(3 - (int)first - (int)second);
            Check(state.NextPersonalization == last && state.TryInternalize(last)
                && state.NextPersonalization == null && KarmaPatternCatalog.Primary(state.Order) == first,
                "Each ordering retains its primary and completes exactly once");
        }
        Check(new KarmaProgressionState().NextPersonalization == Essence.SwordWave, "No-use fallback follows tutorial order");
    }

    static void CheckBossMappings(KarmaGame game)
    {
        var skills = (Essence[])Enum.GetValues(typeof(Essence));
        var loadRoom = typeof(KarmaGame).GetMethod("LoadRoom", Members);
        var stageIndex = typeof(KarmaGame).GetProperty("StageIndex");
        foreach (Essence primary in skills)
        foreach (Essence secondary in skills)
        {
            if (primary == secondary) continue;
            game.StartRun();
            game.Player.Essences.Personalize(primary);
            game.Player.Essences.Personalize(secondary);
            stageIndex.SetValue(game, 2);
            loadRoom.Invoke(game, new object[] { true });
            var boss = game.Enemies[0];
            Check(boss.PrimaryType == primary, "Second skill preserves the first skill's boss type");
            var behavior = typeof(KarmaEnemy).GetField("behavior", Members).GetValue(boss);
            bool matchingPattern = primary switch
            {
                Essence.SwordWave => HasPattern(boss, secondary == Essence.Guard ? EnemyAttack.SW04 : EnemyAttack.SW03),
                Essence.Guard => HasPattern(boss, secondary == Essence.SwordWave ? EnemyAttack.GD03 : EnemyAttack.GD04),
                _ => secondary == Essence.SwordWave ? HasPattern(boss, EnemyAttack.UP03)
                    : (bool)behavior.GetType().GetProperty("GuardEmpowered").GetValue(behavior)
            };
            Check(matchingPattern, "Stage 3 uses the existing pattern for the inherited technique");
            game.Player.Essences.Personalize((Essence)(3 - (int)primary - (int)secondary));
            stageIndex.SetValue(game, 3);
            loadRoom.Invoke(game, new object[] { true });
            EnemyAttack ultimate = primary == Essence.SwordWave ? EnemyAttack.SW05
                : primary == Essence.RisingSlash ? EnemyAttack.UP05 : EnemyAttack.GD05;
            Check(game.Enemies[0].PrimaryType == primary && HasPattern(game.Enemies[0], ultimate),
                "Stage 4 keeps the primary and unlocks its ultimate");
        }
        game.ReturnToTitle();
    }

    static async void Run()
    {
        Keyboard keyboard = null;
        int exitCode = 0;
        var background = InputSystem.settings.backgroundBehavior;
        var routing = InputSystem.settings.editorInputBehaviorInPlayMode;
        try
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            CheckRules();
            Debug.Log("K4RMA mastery Play Mode checks started.");
            Time.captureDeltaTime = 1f / 24;
            keyboard = InputSystem.AddDevice<Keyboard>();
            var game = UnityEngine.Object.FindAnyObjectByType<KarmaGame>();
            if (SessionState.GetBool(Session + ".AfterimagesOnly", false))
            {
                foreach (Essence? winner in new Essence?[] { Essence.SwordWave, Essence.RisingSlash, Essence.Guard, null })
                    await CheckAfterimages(game, keyboard, winner);
                Debug.Log("K4RMA AFTERIMAGES PASS: " + assertions + " checks");
                return;
            }
            game.StartRun();

            var neutral = game.Enemies[0];
            game.Player.Essences.TryUse(Essence.RisingSlash);
            Check(Uses(game, Essence.RisingSlash) == 0, "A whiff does not count");
            game.Player.ResetForRoom(neutral.Position + Vector2.left, false);
            game.Player.BeginRisingSlash();
            Check(Uses(game, Essence.RisingSlash) == 1, "A rising slash hit counts");
            game.StartRun();
            neutral = game.Enemies[0];
            game.Player.ResetForRoom(new Vector2(neutral.Position.x - 2.2f, KarmaSpace.PlayerHalfHeight), false);
            neutral.TakeDamage(neutral.Health - 1);
            game.Player.Essences.TryUse(Essence.SwordWave);
            await Until(() => !game.IsCombat, "A lethal sword wave did not hit");
            Check(Uses(game, Essence.SwordWave) == 1 && Uses(game, Essence.RisingSlash) == 0,
                "Lethal hit is recorded before progression and restart clears previous mastery");
            await BeginNextEncounter(game, keyboard, Essence.SwordWave);
            Check(game.Enemies[0].PrimaryType == Essence.SwordWave, "First mastery sets the boss concept");

            game.Player.Essences.TryUse(Essence.Guard);
            game.Player.TakeDamage(1);
            game.Player.TakeDamage(1);
            Check(Uses(game, Essence.Guard) == 1, "One guard cast counts once across multiple blocks");
            game.Enemies[0].TakeDamage(100000);
            await BeginNextEncounter(game, keyboard, Essence.Guard);
            var learned = game.Enemies[0];
            Check(learned.PrimaryType == Essence.SwordWave && HasPattern(learned, EnemyAttack.SW04)
                && !HasPattern(learned, EnemyAttack.SW03), "Stage 3 adds the inherited pattern within its primary concept");
            game.Player.ToggleTestInvincibility();
            learned.TakeDamage(learned.Health * 0.5f);
            await Until(() => (bool)typeof(KarmaEnemy).GetField("revealedFinalTechnique", Members).GetValue(learned),
                "Stage 3 did not demonstrate the last technique");
            learned.TakeDamage(100000);
            await BeginNextEncounter(game, keyboard, Essence.RisingSlash);
            Check(game.Enemies[0].PrimaryType == Essence.SwordWave && HasPattern(game.Enemies[0], EnemyAttack.SW05),
                "Stage 4 unlocks the primary ultimate");
            game.Enemies[0].TakeDamage(100000);
            await Until(() => game.Phase == RunPhase.Ending, "Final defeat did not start the ending");

            CheckBossMappings(game);
            Debug.Log("K4RMA MASTERY PASS: " + assertions + " checks");
        }
        catch (Exception error)
        {
            exitCode = 1;
            Debug.LogException(error);
        }
        finally
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = routing;
            Time.captureDeltaTime = 0;
            SessionState.SetBool(Session, false);
            SessionState.SetBool(Session + ".AfterimagesOnly", false);
            EditorApplication.Exit(exitCode);
        }
    }
}
#endif
