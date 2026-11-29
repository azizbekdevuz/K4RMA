using System.Collections;
using UnityEngine;
namespace KarmaPrototype
{
    public sealed partial class KarmaEnemy
    {
        void FixedUpdate()
        {
            if (game == null || stopped) return;
            if (game.Paused) return;
            if (game.Phase == RunPhase.Transition)
            {
                animator.GuardianPose("Idle", selected, false, false);
                return;
            }
            if (!Active) { CancelCombat(); return; }
            if (!engaged)
            {
                if (!behavior.CanEngage) { return; }
                engaged = true;
            }
            float dt = Time.fixedDeltaTime; FightSeconds += dt;
            if (Enraged && !announcedEnrage)
            {
                announcedEnrage = true;
                KarmaCombatVFX.SpawnSprite(effectsRoot, Position, "PersonalizationVFX", "Fusion",
                    KarmaSpace.Units(new Vector2(4, 4)), 0.7f, emitSparks: PrimaryType.HasValue);
            }
            if (pendingParry)
            {
                pendingParry = false; InterruptPatternCore(true);
                behavior.OnParried();

                state = ActionState.Stunned; stunnedUntil = FightSeconds + Mathf.Max(0.1f, behavior.ParryStunSeconds);
                ShowStunCue();
            }
            behavior.Tick();
            shieldHalo.enabled = Armored || behavior.BlocksSelection;
            shieldHalo.color = behavior.ShieldColor;
            if (learningTechnique is Essence learning)
                animator.PresentCombatTechnique(behavior.GrowthTechnique(learning).Release);
            else if (queuedImitation is Essence imitation)
                animator.PresentCombatImitation(imitation, PrimaryType.HasValue);
            else
                animator.GuardianPose(ActionStateNames[(int)state], selected, Position.y > KarmaSpace.Units(1.5f), Armored);
            if (Stunned)
            {
                if (FightSeconds < stunnedUntil) return;
                HideStunCue(); state = ActionState.Approach; timer = 0.8f;
            }
            if (running)
            {
                if (FightSeconds - patternStarted > Mathf.Max(behavior.PatternTimeout, Tuning.patternTimeout) || Position.y < KarmaSpace.Units(-2) || Position.y > KarmaSpace.Units(12))
                { InterruptPatternCore(true); state = ActionState.Approach; timer = 1.2f; }
                return;
            }
            float dx = game.Player.Position.x - Position.x;
            if (behavior.TickMovement(dt, dx)) return;
            timer -= dt;
            if (timer <= 0 && !behavior.BlocksSelection) BeginAttack();
        }
        void BeginAttack()
        {
            if (TryPresentTechnique()) return;
            float distance = Mathf.Abs(game.Player.Position.x - Position.x);
            bool escape = Position.x > KarmaStage.ArenaLeft + 5 && Position.x < KarmaStage.ArenaRight - 5;
            bool sight = ClearShot(Position, game.Player.Position);
            if (!behavior.TrySelect(distance, sight, escape, out selected))
            { timer = behavior.RetryDelay; return; }
            behavior.OnSelected();
            previous = selected;
            if (behavior.IsUltimate(selected)) nextUltimate = FightSeconds + Mathf.Max(10, Tuning.ultimateCooldown);
            direction = game.Player.Position.x < Position.x ? -1 : 1;
            art.localScale = new Vector3(direction * KarmaSpace.GuardianArtScale, KarmaSpace.GuardianArtScale, 1);
            running = true; patternStarted = FightSeconds;

            StartCoroutine(RunPattern());
        }
        bool TryPresentTechnique()
        {
            if (game.StageIndex == 2 && !revealedFinalTechnique && Health <= MaxHealth * 0.6f
                && game.Player.Essences.NextPersonalization is Essence last)
            {
                learningTechnique = last;
                ShowFinalTechniqueCue(last);
                ShowTechniqueLine("…이 동작도 내 검술에 넣을 수 있겠군.");
            }
            else
            {
                int pending = observedSkills & ~imitatedSkills;
                if (pending == 0) return false;
                int index = 0;
                while ((pending & (1 << index)) == 0) index++;
                imitatedSkills |= 1 << index;
                queuedImitation = (Essence)index;
                ShowTechniqueLine(KarmaPatternCatalog.Name(queuedImitation.Value) + "… 이런 자세였지.");
                if (game.StageIndex == 0)
                {
                    string pose = index == 0 ? "Wave" : index == 1 ? "Rising" : "Barrier";
                    KarmaCombatVFX.SpawnSprite(effectsRoot, Position + new Vector2(Facing * 0.8f, 0.7f),
                        "PlayerVFX", pose, Vector2.one * 1.8f, 0.35f, emitSparks: false);
                }
            }

            running = true;
            patternStarted = FightSeconds;
            StartCoroutine(PresentTechnique());
            return true;
        }

        IEnumerator PresentTechnique()
        {
            yield return Wait(0.38f);
            if (learningTechnique.HasValue && Active)
            {
                revealedFinalTechnique = true;
                ShowFusionSpark();
                yield return Wait(0.27f);
            }
            queuedImitation = learningTechnique = null;
            running = false;
            timer = 0.2f;
        }

        void ShowFinalTechniqueCue(Essence skill)
        {
            var technique = behavior.GrowthTechnique(skill);
            if (technique.Effect != null)
                KarmaCombatVFX.Burst(game.World, Position + new Vector2(Facing * 0.9f, 1.1f), technique.Effect,
                    "수호자 융합 전조", technique.Size, 0.55f, 0,
                    KarmaPersonalizationVFX.TechniqueColor(game, skill), restrained: true, emitSparks: false);
        }

        void ShowFusionSpark()
        {
            KarmaCombatVFX.SpawnSprite(game.World, Position + new Vector2(Facing * 0.9f, 1.1f),
                "PersonalizationVFX", "Fusion", Vector2.one * 2.4f, 0.45f, emitSparks: false);
        }

        internal bool CompleteUnseenLearning()
        {
            if (game.StageIndex != 2 || revealedFinalTechnique ||
                !(game.Player.Essences.NextPersonalization is Essence last)) return false;
            revealedFinalTechnique = true;
            ShowFinalTechniqueCue(last);
            ShowFusionSpark();
            return true;
        }

        IEnumerator RunPattern()
        {
            var inherited = game.Player.Essences.PersonalizationOrder;
            if (inherited.Count == 3 && behavior.IsUltimate(selected))
            {
                ShowFinalTechniqueCue(inherited[2]);
                ShowFusionSpark();
                KarmaGuardianGrowth.RecallMastery(game, this, animator);
            }
            yield return behavior.Execute(selected);
            if (!Active) yield break;
            ClearPatternObjects();
            fullShield = false;
            behavior.EndAction(false);
            behavior.OnCompleted();
            state = ActionState.Approach; running = false;
            timer = Mathf.Max(0.22f, behavior.DecisionDelay);
        }
        IEnumerator Wait(float seconds)
        {
            float elapsed = 0;
            while (elapsed < seconds && Active)
            { yield return null; if (!game.Paused) elapsed += Time.deltaTime; }
        }
        IEnumerator Recovery(float seconds, bool keepAutoShield = false, bool scaleDuration = true)
        {
            ClearPatternObjects(); fullShield = false;
            behavior.EndAction(keepAutoShield);
            animator.EndGuardianAction();
            state = ActionState.Recover;

            yield return Wait(scaleDuration ? Mathf.Max(0.38f, seconds * Mathf.Clamp(Tuning.recoveryMultiplier, 0.4f, 2) * Tempo * behavior.Balance.recoveryScale) : seconds);
        }
        void Move(float distance)
        { transform.position = new Vector3(Mathf.Clamp(Position.x + distance, KarmaStage.BossLeftWall, KarmaStage.BossRightWall), Position.y, 0); }
        bool ClearShot(Vector2 from, Vector2 to)
        {
            Physics2D.Linecast(from, to, TerrainFilter, terrainHits);
            foreach (var hit in terrainHits)
                if (hit.collider.GetComponent<KarmaSurface>() != null && hit.collider.GetComponent<PlatformEffector2D>() == null) return false;
            return true;
        }
        Transform stunCue;
        bool stunCueSoundStarted;
        void ShowStunCue()
        {
            // Short stuns can remove their stars before the one-shot finishes.
            if (!stunCueSoundStarted && !behavior.PlaysOwnStunSound)
                KarmaAudio.Play(KarmaSfxId.CombatBossStagger, lifetimeOwner: this);
            ShowStunVisual();
        }
        void ShowStunVisual()
        {
            stunCueSoundStarted = true;
            if (stunCue != null) return;
            var sprite = behavior.StunSprite;
            if (sprite == null) return;
            var go = new GameObject("기절 표시");
            stunCue = go.transform;
            stunCue.SetParent(transform, false);
            stunCue.localPosition = Vector3.up * KarmaSpace.Units(2.8f);
            var mark = go.AddComponent<SpriteRenderer>();
            mark.sprite = sprite;
            mark.sortingOrder = 40;
            KarmaVisuals.ApplyMaterial(mark);
            float fit = KarmaSpace.Units(2.1f) / Mathf.Max(0.01f, sprite.bounds.size.y);
            stunCue.localScale = Vector3.one * fit;
        }
        void HideStunCue()
        {
            stunCueSoundStarted = false;
            if (stunCue == null) return;
            KarmaAudio.StopOwned(stunCue, 0.045f);
            Destroy(stunCue.gameObject);
            stunCue = null;
        }
        void InterruptPattern() { InterruptPatternCore(false); }
        void InterruptPatternCore(bool preservePressure)
        {
            StopAllCoroutines(); behavior?.Interrupt(preservePressure); ClearPatternObjects(); HideStunCue();
            behavior?.OnInterrupted();
            queuedImitation = learningTechnique = null;
            fullShield = running = pendingParry = false;
            transform.position = new Vector3(Mathf.Clamp(Position.x, KarmaStage.BossLeftWall, KarmaStage.BossRightWall), KarmaSpace.GuardianGroundY, 0);
        }
        public void CancelCombat()
        {
            if (stopped) return;
            stopped = true; InterruptPattern(); behavior.StopCombat();
            if (shieldHalo != null) shieldHalo.enabled = false;
        }
        void OnDisable() { if (game != null) CancelCombat(); }
        void OnDestroy() { if (effectsRoot != null) Destroy(effectsRoot.gameObject); }
    }
}
