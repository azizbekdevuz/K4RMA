#if UNITY_EDITOR
using System;
using System.Collections.Generic;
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
        try
        {
            CheckRules();
            Debug.Log("K4RMA mastery Play Mode checks started.");
            Time.captureDeltaTime = 1f / 24;
            keyboard = InputSystem.AddDevice<Keyboard>();
            var game = UnityEngine.Object.FindAnyObjectByType<KarmaGame>();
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
            Time.captureDeltaTime = 0;
            SessionState.SetBool(Session, false);
            EditorApplication.Exit(exitCode);
        }
    }
}
#endif
