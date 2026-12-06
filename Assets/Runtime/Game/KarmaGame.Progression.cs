using System.Collections.Generic;
using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaGame
    {
        const float GuardianFallDuration = 1.8f, PersonalizationDuration = KarmaPersonalizationVFX.PlayerDuration;
        const float PlayerFallDuration = 4.6f;
        const float GrowthReturnDuration = 1.2f;
        int timedBossIndex = -1;

        void RecordCombatFrame()
        {
            // The interval ending this frame belongs to the state after the previous frame.
            // FightSeconds stays on simulation time for attack deadlines and stun recovery.
            if (timedBossIndex >= 0)
                BossSplits[timedBossIndex] += Time.unscaledDeltaTime;
            timedBossIndex = IsCombat && Tutorial == null && !DialogueLocksPlayerInput && AllowsPlayerActions
                ? StageIndex : -1;
        }

        internal float GrowthReturnProgress => GuardianInheriting
            ? Mathf.InverseLerp(GrowthReturnDuration, 0, transitionLeft) : 0;
        float playerFallAge, playerFallSettledAt;
        internal string DefeatLine => Enemies.Count > 0 && Enemies[0] != null ? Enemies[0].VictoryLine : null;
        internal float DefeatLineAlpha => !playerFallSettled ? 0
            : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.5f, 0.85f, playerFallAge - playerFallSettledAt))
                * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, 0.3f, 0.3f - transitionLeft)));
        bool playerFallSettled;
        bool guardianInheriting;
        KarmaGuardianGrowth guardianGrowth;
        internal KarmaGuardianGrowth GuardianGrowth => GuardianInheriting ? guardianGrowth : null;
        internal enum EncounterPrompt { None, BossName, WaitForRelease }
        internal EncounterPrompt CurrentEncounterPrompt { get; private set; }
        Transform fallenGuardian;
        readonly Sprite[] defeatedGuardianSprites = new Sprite[3];
        Vector3 fallenGuardianPosition;
        Vector3 fallenGuardianScale;
        bool ceremonySpacingStarted, ceremonySpacingFinished;
        public bool GuardianInheriting => Phase == RunPhase.Transition && guardianInheriting;
        public void StartRun()
        {
            CancelEnding();
            Tutorial = null; OpeningArrivalFade = 0; OpeningArrivalSpeech = null;
            KarmaAudio.Play(KarmaSfxId.UiConfirm);
            guardianInheriting = false;
            fallenGuardian = null;
            System.Array.Clear(defeatedGuardianSprites, 0, defeatedGuardianSprites.Length);
            ResetHitFeedback();
            Paused = false; Time.timeScale = 1;
            if (runRoot != null) { runRoot.gameObject.SetActive(false); Destroy(runRoot.gameObject); }
            Enemies.Clear(); Projectiles.Clear();
            runRoot = new GameObject("Generated K4RMA Run").transform;
            runRoot.SetParent(transform, false);
            var p = new GameObject("Player"); p.transform.SetParent(runRoot, false);
            Player = p.AddComponent<KarmaPlayer>(); Player.Initialize(this);
            Player.Essences.Cancel(); LastPersonalizedEssence = Essence.SwordWave; StageIndex = 0; Elapsed = 0; DamageTaken = 0; Retries = 0;
            timedBossIndex = -1;
            for (int i = 0; i < BossSplits.Length; i++) BossSplits[i] = 0;
            if (openingRequested) BeginOpening(); else LoadRoom(true);
        }
        void LoadRoom(bool fullHealth)
        {
            ResetHitFeedback();
            CurrentEncounterPrompt = EncounterPrompt.None;
            if (World != null) { World.gameObject.SetActive(false); Destroy(World.gameObject); }
            Enemies.Clear(); Projectiles.Clear();
            World = new GameObject("Stage " + (StageIndex + 1)).transform;
            World.SetParent(runRoot, false);
            KarmaStage.Build(this, World, StageIndex);
            var spawn = KarmaStage.Spawn;
            if (OpeningArrivalSpeech != null) spawn.y = KarmaSpace.PlayerHalfHeight;
            Player.ResetForRoom(spawn, fullHealth);
            // Make the new floor available to the initial grounding query.
            if (OpeningArrivalSpeech != null) Physics2D.SyncTransforms();
            var enemyObject = new GameObject(StageIndex == 3 ? "마지막 수호자" : "수호자");
            enemyObject.transform.SetParent(World, false);
            enemyObject.transform.position = new Vector3(27, KarmaSpace.GuardianGroundY, 0);
            var enemy = enemyObject.AddComponent<KarmaEnemy>(); enemy.Initialize(this, StageIndex);
            Enemies.Add(enemy);
            Phase = RunPhase.Combat;
        }
        public void EnemyDefeated(KarmaEnemy enemy, Transform fallenArt = null)
        {
            if (Phase != RunPhase.Combat || !Enemies.Contains(enemy)) return;
            Enemies.Remove(enemy);
            if (Enemies.Count != 0) return;
            OpeningArrivalSpeech = null;
            GetComponent<KarmaHUD>().BeginCombatHudFade(enemy.DisplayName);
            fallenGuardian = fallenArt;
            fallenGuardianPosition = enemy.transform.position;
            fallenGuardianScale = fallenArt != null ? fallenArt.localScale : Vector3.one * KarmaSpace.GuardianArtScale;
            guardianInheriting = false;
            if (StageIndex == 3)
            {
                if (!Player.NeedsCeremonySpacing(FallenGuardianBounds(), fallenGuardianPosition.x, out _, out _))
                { BeginEnding(); return; }
            }
            else
            {
                var picture = fallenArt != null ? fallenArt.GetComponentInChildren<SpriteRenderer>() : null;
                defeatedGuardianSprites[StageIndex] = picture != null ? picture.sprite : null;
            }
            Phase = RunPhase.GuardianFallen;
            ceremonySpacingStarted = ceremonySpacingFinished = false;
            transitionLeft = GuardianFallDuration;
            Player.Essences.Cancel();
            Player.ClearStatus();
            ClearProjectiles();
        }
        Bounds FallenGuardianBounds()
        {
            var picture = fallenGuardian != null ? fallenGuardian.GetComponentInChildren<SpriteRenderer>() : null;
            return picture != null ? picture.bounds : new Bounds(fallenGuardianPosition, Vector3.one * 4);
        }

        void UpdateGuardianFall()
        {
            transitionLeft -= Time.deltaTime;
            if (!Player.ReadyForPersonalization) return;
            if (!ceremonySpacingStarted)
            {
                ceremonySpacingStarted = true;
                Player.BeginCeremonySpacing(FallenGuardianBounds(), fallenGuardianPosition.x);
            }
            if (Player.SeparatingForCeremony) return;
            if (StageIndex == 3) { BeginEnding(); return; }
            if (!ceremonySpacingFinished)
            {
                ceremonySpacingFinished = true;
                transitionLeft = Mathf.Max(transitionLeft, 0.3f);
            }
            if (transitionLeft <= 0)
                Phase = RunPhase.Choosing;
        }
        public void Choose(Essence essence)
        {
            if (Phase != RunPhase.Choosing || Paused || !Player.Essences.HasActive(essence)) return;
            var previous = PendingChoice;
            Player.Essences.Preview(essence);
            if (PendingChoice != previous) KarmaAudio.Play(KarmaSfxId.UiMove);
        }
        public void CancelChoice()
        {
            if (Phase != RunPhase.Choosing) return;
            if (PendingChoice.HasValue) KarmaAudio.Play(KarmaSfxId.UiCancel);
            Player.Essences.Cancel();
        }
        public void ConfirmChoice()
        {
            if (Phase != RunPhase.Choosing || Paused || !PendingChoice.HasValue) return;
            Essence essence;
            if (!Player.Essences.Confirm(out essence)) return;
            KarmaAudio.Play(KarmaSfxId.UiConfirm);
            Player.Essences.Cancel();
            LastPersonalizedEssence = essence;
            Player.Heal(config.healAfterPersonalization);
            guardianInheriting = false;
            CurrentEncounterPrompt = EncounterPrompt.None;
            Phase = RunPhase.Transition; transitionLeft = PersonalizationDuration;
            KarmaGrowthFocus.Begin(this, fallenGuardian);
            KarmaPersonalizationVFX.Play(this, Player.transform, essence, PersonalizationDuration, false);
            KarmaArtwork.PrepareLibrary(KarmaPatternCatalog.Primary(Player.Essences.PersonalizationOrder));
#if KARMA_WEB_MOTION_PACKS
            StageSkipQueued = false;
            KarmaWebMotionPacks.Begin(Player.Essences.PersonalizationOrder[0]);
#endif
        }
        void UpdatePersonalization()
        {
            if (EncounterPromptReady)
            {
                // Update already counted this frame as transition time.
                Elapsed -= Time.deltaTime;
                AdvanceEncounterPrompt();
                return;
            }
            transitionLeft = Mathf.Max(0, transitionLeft - Time.deltaTime);
            if (transitionLeft > 0) return;
            if (guardianInheriting) return;
#if KARMA_WEB_MOTION_PACKS
            if (!NextGuardianArtReady)
            {
                Elapsed -= Time.deltaTime;
                return;
            }
            if (StageSkipQueued)
            {
                StageSkipQueued = false;
                SkipStageTransition();
                return;
            }
#endif
            var fallenAppearance = LoadNextGuardian();
            CurrentEncounterPrompt = EncounterPrompt.BossName;
            var previous = new List<Essence>(Player.Essences.PersonalizationOrder);
            previous.RemoveAt(previous.Count - 1);
            guardianGrowth = Enemies[0].BeginGrowth(
                fallenAppearance != null ? fallenAppearance : KarmaArtwork.GuardianPreview(previous),
                KarmaArtwork.GuardianFormName(previous));
            // The reveal follows the action; a fresh Space press/release still
            // starts combat, so a held Jump cannot escape the transition.
            transitionLeft = guardianGrowth.Duration + GrowthReturnDuration;
        }

        Sprite LoadNextGuardian()
        {
            Vector2 playerPosition = Player.Position;
            Vector3 cameraPosition = GameCamera.transform.position;
            float cameraSize = GameCamera.orthographicSize;
            var fallenPicture = fallenGuardian != null ? fallenGuardian.GetComponentInChildren<SpriteRenderer>() : null;
            Sprite fallenAppearance = fallenPicture != null ? fallenPicture.sprite : null;
            StageIndex++;
            LoadRoom(false);
            // Preserve the defeated guardian's place so inheritance reads as a revival.
            Player.ResetForRoom(playerPosition, false);
            Player.FaceGuardian(fallenGuardianPosition.x);
            Enemies[0].PrepareRevival(fallenGuardianPosition, fallenGuardianScale);
            fallenGuardian = null;
            GameCamera.transform.position = cameraPosition;
            GameCamera.orthographicSize = cameraSize;
            Phase = RunPhase.Transition;
            guardianInheriting = true;
            GetComponent<KarmaHUD>().BeginBossEntrance(Enemies[0]);
            return fallenAppearance;
        }

        void SkipStageTransition()
        {
#if KARMA_WEB_MOTION_PACKS
            if (!guardianInheriting && !NextGuardianArtReady)
            {
                StageSkipQueued = true;
                transitionLeft = 0;
                return;
            }
#endif
            if (!guardianInheriting) LoadNextGuardian();
            if (guardianGrowth != null) guardianGrowth.Finish();
            guardianGrowth = null;
            // Play the same camera return and title reveal as a completed inheritance.
            transitionLeft = GrowthReturnDuration;
            CurrentEncounterPrompt = EncounterPrompt.BossName;
        }

#if KARMA_WEB_MOTION_PACKS
        internal bool StageSkipQueued { get; private set; }
        bool NextGuardianArtReady => KarmaWebMotionPacks.Check(Player.Essences.PersonalizationOrder[0], out _, out _);
        internal bool WaitingForGuardianArt(out bool failed, out float progress)
        {
            failed = false;
            progress = 0f;
            return Phase == RunPhase.Transition && !guardianInheriting && transitionLeft <= 0
                && !KarmaWebMotionPacks.Check(Player.Essences.PersonalizationOrder[0], out failed, out progress);
        }
        internal void RetryGuardianArt() => KarmaWebMotionPacks.Begin(Player.Essences.PersonalizationOrder[0]);
#endif

        internal bool EncounterPromptReady => GuardianInheriting && transitionLeft <= 0;
        internal bool AwaitingBossNameConfirmation => EncounterPromptReady && CurrentEncounterPrompt == EncounterPrompt.BossName;

        void AdvanceEncounterPrompt()
        {
            // DialogueConfirm shares Space with Jump. Keep combat idle through key release.
            if (CurrentEncounterPrompt == EncounterPrompt.WaitForRelease)
            {
                if (KarmaInput.Held(KarmaAction.DialogueConfirm)) return;
                CurrentEncounterPrompt = EncounterPrompt.None;
                guardianInheriting = false;
                Phase = RunPhase.Combat;
                return;
            }
            if (!KarmaInput.Pressed(KarmaAction.DialogueConfirm)) return;
            KarmaAudio.Play(KarmaSfxId.UiConfirm);
            CurrentEncounterPrompt = EncounterPrompt.WaitForRelease;
        }

        public void PlayerDied()
        {
            if (Player == null || Phase == RunPhase.PlayerFallen || Phase == RunPhase.Defeat || Phase == RunPhase.Victory || Phase == RunPhase.Ending) return;
            ResetHitFeedback();
            GetComponent<KarmaHUD>().BeginCombatHudFade(null);
            Phase = RunPhase.PlayerFallen;
            transitionLeft = PlayerFallDuration;
            playerFallSettled = false; playerFallAge = playerFallSettledAt = 0;
            Player.Essences.Cancel();
            using var snapshot = GetEnemySnapshot(out var targets);
            foreach (var enemy in targets)
            {
                if (enemy == null) continue;
                enemy.CancelCombat();
                enemy.BeginVictoryPresentation();
            }
            ClearProjectiles();
            Player.BeginDefeat();
        }
        void UpdatePlayerFall()
        {
            transitionLeft -= Time.deltaTime;
            playerFallAge += Time.deltaTime;
            foreach (var enemy in Enemies) if (enemy != null) enemy.PresentVictory(playerFallAge);
            if (!Player.ReadyForDefeat) return;
            if (!playerFallSettled)
            {
                playerFallSettled = true;
                // An airborne death must remain visible after landing, too.
                playerFallSettledAt = playerFallAge;
                transitionLeft = Mathf.Max(transitionLeft, 3.4f);
            }
            if (transitionLeft <= 0) Phase = RunPhase.Defeat;
        }
        void ClearProjectiles()
        {
            foreach (var p in Projectiles.ToArray()) if (p != null) Destroy(p.gameObject);
            Projectiles.Clear();
        }
        public void RetryRoom()
        {
            if (Phase != RunPhase.Defeat) return;
            StartRun();
        }
        public void ReturnToTitle()
        {
            CancelEnding();
            if (Phase != RunPhase.Title) KarmaAudio.Play(KarmaSfxId.UiCancel);
            Tutorial = null; OpeningArrivalFade = 0; OpeningArrivalSpeech = null;
            ResetHitFeedback();
            Paused = false; Time.timeScale = 1; ClearProjectiles();
            if (runRoot != null) { runRoot.gameObject.SetActive(false); Destroy(runRoot.gameObject); }
            runRoot = null; World = null; Player = null; Enemies.Clear();
            guardianInheriting = false; fallenGuardian = null;
            CurrentEncounterPrompt = EncounterPrompt.None;
            Phase = RunPhase.Title;
        }
        public void TogglePause()
        {
            if (Phase != RunPhase.Combat && Phase != RunPhase.Gate && Phase != RunPhase.Choosing
                && Phase != RunPhase.Transition && Phase != RunPhase.Tutorial && Phase != RunPhase.Ending) return;
            Paused = !Paused; Time.timeScale = GameplayFrozen ? 0 : 1;
        }
    }
}
