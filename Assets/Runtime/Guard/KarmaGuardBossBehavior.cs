using System.Collections.Generic;
using UnityEngine;
namespace KarmaPrototype
{
    public sealed partial class KarmaEnemy
    {
        // Pattern execution and pattern-local state. Shared damage and cancellation stay in the host.
        [BossKind(Essence.Guard)]
        [UnityEngine.Scripting.Preserve]
        sealed class GuardBossBehavior : BossBehavior
        {
#if UNITY_EDITOR
            public bool PracticeHold;
#endif
            KarmaGuardBossSettings Settings { get { return owner.Tuning.guard; } }
            public override Sprite StunSprite { get { return KarmaArtwork.Sprite("GuardStunStars", "Frame00"); } }
            public override KarmaBossBalance Balance { get { return Settings; } }
            readonly GD01Pattern shield;
            public readonly GD02Pattern Heavy;
            public readonly GD05Pattern Dome;
            Sprite gd01Shield, invulnerableShield;
            Vector2 shieldVisualSize;
            MaterialPropertyBlock shieldProperties;
            KarmaGuardBarrierBreak barrierBreak;
            int domeUses;
            bool resolvingContact;
            int parriesBeforeContact;
            [UnityEngine.Scripting.Preserve]
            public GuardBossBehavior(KarmaEnemy owner) : base(owner)
            {
                Register(EnemyAttack.GroundStrike, new GDBasicPattern(owner));
                shield = new GD01Pattern(owner);
                Heavy = new GD02Pattern(owner);
                Register(EnemyAttack.GD02, Heavy);
                Register(EnemyAttack.GD03, new GD03Pattern(owner));
                Register(EnemyAttack.GD04, new GD04Pattern(owner, Heavy));
                Dome = new GD05Pattern(owner, Heavy);
                Register(EnemyAttack.GD05, Dome);
            }
            public override void Initialize()
            {
                int stage = owner.game.StageIndex;
                if (stage >= 1 && stage <= 3)
                {
                    float baseHealth = stage switch
                    {
                        1 => Settings.stageTwoHealth,
                        2 => Settings.stageThreeHealth,
                        _ => Settings.finalHealth
                    };
                    owner.MaxHealth = Mathf.Max(1, baseHealth * Mathf.Max(0.05f, owner.Tuning.healthMultiplier));
                    owner.Health = owner.MaxHealth;
                }
                owner.nextShield = Settings.autoShieldPeriod;
                if (!KarmaCombatVFX.ApplySprite(owner.shieldHalo, "GuardBossVFX", "Shield",
                    KarmaSpace.Units(new Vector2(4.4f, 3.8f)) * KarmaSpace.GuardianSizeBoost))
                    throw new System.InvalidOperationException("GD01 이전 방어막 이미지가 없습니다.");
                owner.shieldHalo.transform.localPosition = Vector2.up * KarmaSpace.Units(1.2f);
                gd01Shield = owner.shieldHalo.sprite;
                barrierBreak = owner.gameObject.AddComponent<KarmaGuardBarrierBreak>();
                barrierBreak.Initialize(owner.game, owner, owner.shieldHalo, gd01Shield);
                invulnerableShield = KarmaArtResource.First("Guard/Effects/Guard_InvulnerableBarrier");
                if (invulnerableShield == null)
                    throw new System.InvalidOperationException("방어형 상태별 방어막 이미지가 없습니다.");
                shieldVisualSize = KarmaSpace.Units(new Vector2(4.4f, 3.8f)) * KarmaSpace.GuardianSizeBoost;
                shieldProperties = new MaterialPropertyBlock();
                shield.RefreshAutoShield(); owner.shieldHalo.enabled = true;
                owner.animator.ConfigureHeavyStrike(owner.game.Player.Essences.PersonalizationOrder);
                owner.gameObject.AddComponent<KarmaGuardStunStars>().Initialize(owner.game,
                    owner.art.GetComponentInChildren<SpriteRenderer>(), () => owner.stunCue,
                    () => owner.running && owner.selected == EnemyAttack.GD05);
            }
            public override List<EnemyAttack> BuildCycle(IReadOnlyList<Essence> inherited)
            {
                var owned = new HashSet<Essence>(inherited);
                // GD01 runs independently of the attack cycle.
                var result = new List<EnemyAttack> { EnemyAttack.GroundStrike, EnemyAttack.GD02 };
                if (owned.Contains(Essence.SwordWave)) result.Add(EnemyAttack.GD03);
                if (owned.Contains(Essence.RisingSlash)) result.Add(EnemyAttack.GD04);
                if (owned.Count == 3) result.Add(EnemyAttack.GD05);
                return result;
            }
            static readonly string[] shieldLines = {
                "나도 막을 세웠다. 가벼운 칼로는 못 깬다.", "다시 둘렀다. 내 강타를 받아칠 수 있겠느냐?"
            };
            static readonly string[] heavyStrikeLines = {
                "방패의 힘으로도 공격할 수 있군. 한껏 당겼다 놓는다.", "힘을 다 싣는 순간만큼은 나도 멈출 수 없다."
            };
            static readonly string[] thrownShieldLines = {
                "방패도 날릴 수 있군. 돌아오는 길까지 내 공격이다.", "되받아칠 테냐? 내 방패가 나를 겨누겠군."
            };
            static readonly string[] groundRuptureLines = {
                "방패를 내리찍으니 앞쪽 땅이 솟는구나.", "내 발치부터 갈라진다. 먼 곳이 가장 높이 솟지."
            };
            static readonly string[] domeLines = {
                "이젠 너까지 가둘 수 있다. 그 안에서 버텨 보아라.", "내 방패를 피하며 버티면 이 결계도 끝이 난다."
            };
            public override string[] LearnedCastLines(EnemyAttack attack, Essence latest, bool final) => attack switch
            {
                EnemyAttack.GD01 when latest == Essence.Guard => shieldLines,
                EnemyAttack.GD02 when latest == Essence.Guard => heavyStrikeLines,
                EnemyAttack.GD03 when latest == Essence.SwordWave => thrownShieldLines,
                EnemyAttack.GD04 when latest == Essence.RisingSlash => groundRuptureLines,
                EnemyAttack.GD05 when final => domeLines,
                _ => null
            };
            public override bool IsUltimate(EnemyAttack attack) { return attack == EnemyAttack.GD05; }
            public override KarmaGuardianGrowth.Technique GrowthTechnique(Essence essence)
            {
                if (essence == Essence.SwordWave)
                    return new KarmaGuardianGrowth.Technique("Guard", "Thrust", "Guard",
                        KarmaArtwork.Sprite("GuardBossVFX", "WholeHot"),
                        KarmaGuardianGrowth.Motion.Return, Vector2.one * (owner.animator.MotionForm == "WardWave" ? owner.animator.GuardShieldDiameter : 3.6f),
                        copy: "Thrust", realization: "방패를 날리면…")
                        { RecallPose = ("GD03", 3), PresentThrownEffect = owner.animator.PlaceGrowthShield,
                            ReleaseSound = KarmaSfxId.GdShieldLaunch, ReleaseProgress = (owner.animator.MotionForm == "WardWave" ? 2f : 3f) / 12 };
                if (essence == Essence.RisingSlash)
                    return new KarmaGuardianGrowth.Technique("Windup", "ShieldBash", "Guard",
                        KarmaArtwork.Sprite("GuardSlamFan", "Impact"),
                        KarmaGuardianGrowth.Motion.Slam, new Vector2(7, 4), realization: "이 힘을 지면으로 전하면…")
                        { RecallPose = ("GD04", 4), ReleaseSound = KarmaSfxId.GdHeavySlam, ReleaseProgress = 5f / 12 };
                return new KarmaGuardianGrowth.Technique("Guard", "ShieldBash", "Guard",
                    owner.game.Player.Essences.Count == 3 ? gd01Shield : null,
                    KarmaGuardianGrowth.Motion.Surround, shieldVisualSize * 0.4f)
                    { FaceInIdle = new Vector2(0.504f, 0.852f), RecallPose = ("GD01", 1), PresentBody = owner.animator.PresentGuardInheritance,
                        ReleaseSound = KarmaSfxId.GdShieldActivate, ReleaseProgress = 2f / 12 };
            }
            public override KarmaGuardianGrowth.Technique UltimateForeshadow => new KarmaGuardianGrowth.Technique(
                "Guard", "Guard", "Guard", KarmaArtwork.Sprite("GuardBossVFX", "Seal"),
                KarmaGuardianGrowth.Motion.Surround, new Vector2(11, 3));
            public override string VictoryPose => "Guard";
            public override string VictoryLine(int stage) => stage == 1 ? "그 힘만으로는… 뚫을 수 없다."
                : stage == 2 ? "막는 것만 배운 줄 알았나…" : "끝내 무너지지 않은 건… 나였구나.";
            public override Sprite GrowthReflection => KarmaArtResource.First("Guard/Growth/Reflection");
            public override Vector2 GrowthInspectionAnchor => new Vector2(1.25f, 1.8f);
            protected override bool Eligible(EnemyAttack attack, float distance, bool sight, bool escape)
            {
                if (attack == EnemyAttack.GD05 || !base.Eligible(attack, distance, sight, escape)) return false;
                if (attack == EnemyAttack.GroundStrike && owner.game.StageIndex == 1)
                    return GDBasicPattern.FirstSwingInHorizontalRange(owner);
                if (attack == EnemyAttack.GD02) return owner.FightSeconds < owner.shieldUntil && distance <= Settings.heavyStrikeReach;
                return attack != EnemyAttack.GD04 || escape;
            }
            public override bool TickMovement(float dt, float dx)
            {
#if UNITY_EDITOR
                if (PracticeHold) return true;
#endif
                Face(dx);
                if (Mathf.Abs(dx) > Settings.preferredDistance)
                {
                    owner.Move(Mathf.Sign(dx) * owner.game.Config.enemyMoveSpeed * owner.Tuning.moveMultiplier * Settings.movementScale * dt);
                    // The host updates poses before movement. Refresh once after the actual step.
                    owner.animator.GuardianPose("Approach", owner.selected, false, Armored);
                }
                return false;
            }
            public override bool Armored { get { return owner.frontalGuard || AutoShieldActive; } }
            public override bool AutoShieldActive { get { return owner.FightSeconds < owner.shieldUntil; } }
            public override bool BlocksSelection { get { return owner.shieldWarningUntil > 0; } }
            public override bool ReduceDamage(Vector2 source)
            { return owner.frontalGuard && (source.x - owner.Position.x) * owner.direction >= 0 || AutoShieldActive; }
            public override void ReducedDamageFeedback(bool basicMelee)
            {
                // The player's immediate riposte lands before OnParried removes GD01.
                // Suppress only its redundant block pulse; keep damage reduction and sound.
                if (!resolvingContact || owner.game.Player.ParryCount == parriesBeforeContact)
                    KarmaRemnantVFX.Impact(owner.game, owner.Position, Essence.Guard);
                if (AutoShieldActive)
                    KarmaAudio.Play(KarmaSfxId.GdShieldHit, gainScale: basicMelee ? 0.58f : 1f);
                else
                    KarmaAudio.Play(KarmaSfxId.CombatGuardBlock);
            }
            public override Color ShieldColor { get { return BlocksSelection && !owner.Invulnerable && !AutoShieldActive
                ? new Color(1, 1, 1, 0.4f + 0.4f * Mathf.Abs(Mathf.Sin(owner.FightSeconds * 8))) : Color.white; } }
            public override void OnDamaged()
            {
                if (owner.selected == EnemyAttack.GD03 && owner.running)
                    owner.animator.GuardShieldFlightHurt();
            }
            public override void EndAction(bool keepAutoShield) { owner.frontalGuard = false; }
            public override void StopCombat() { owner.shieldUntil = owner.shieldWarningUntil = 0; }
            public override bool TryQueueParry(float pressedAt) { return Heavy.TryQueueParry(pressedAt); }
            public override Vector3? CameraFocus { get { return (owner.Invulnerable || Dome.Active) && owner.selected == EnemyAttack.GD05
                ? new Vector3(TrialCenter, TrialRadius * 0.625f, -10) : (Vector3?)null; } }
            public override float CameraSize(float aspect)
            { return Mathf.Max(TrialRadius * 0.8f, (TrialRadius + KarmaSpace.Units(1)) / Mathf.Max(aspect, 0.01f)); }
            public override float ParryStunSeconds => Heavy.LastStrikeWasRearCounter
                ? Settings.rearCounterParryStunSeconds : Settings.parryStunSeconds;
            public override float PatternTimeout { get { return owner.selected == EnemyAttack.GD05 ? 40 : owner.selected == EnemyAttack.GD03 ? 12 : 5; } }
            public override bool ConsumeQueuedParry() { return Heavy.ConsumeQueuedParry(); }
            public override void OnInterrupted()
            {
                KarmaAudio.StopSlot("gd-pattern");
                owner.frontalGuard = false; owner.shieldWarningUntil = 0;
                if (owner.game.Player != null) owner.game.Player.ReleaseArena();
            }
            public override void OnParried()
            {
                if (AutoShieldActive)
                {
                    KarmaAudio.Play(KarmaSfxId.GdShieldBreak);
                    if (!owner.Invulnerable && owner.shieldHalo.sprite == gd01Shield) barrierBreak.Play();
                }
                owner.shieldUntil = 0;
                owner.nextShield = owner.FightSeconds + Mathf.Max(2, Settings.autoShieldPeriod);
            }
            public override void Tick() { shield.Tick(); PaintShield(); }
            void PaintShield()
            {
                // GD04 keeps frontal damage reduction without an additional barrier image.
                var sprite = owner.Invulnerable ? invulnerableShield : AutoShieldActive || BlocksSelection ? gd01Shield : null;
                var halo = owner.shieldHalo;
                if (halo.sprite == sprite) return;
                halo.sprite = sprite;
                if (sprite == null) return;
                // Match the invulnerability ring to GD01 despite its transparent canvas padding.
                float framing = sprite == invulnerableShield ? 1.15f : 1;
                halo.transform.localScale = new Vector3(shieldVisualSize.x * framing / sprite.bounds.size.x,
                    shieldVisualSize.y * framing / sprite.bounds.size.y, 1);
                halo.GetPropertyBlock(shieldProperties);
                shieldProperties.SetTexture("_MainTex", sprite.texture); halo.SetPropertyBlock(shieldProperties);
            }
            public override bool TrySelect(float distance, bool sight, bool escape, out EnemyAttack attack)
            {
                if (domeUses < 2 && owner.attacks.Contains(EnemyAttack.GD05)
                    && owner.Health <= owner.MaxHealth * (domeUses == 0 ? 0.5f : 0.25f))
                {
                    attack = EnemyAttack.GD05;
                    return true;
                }
                attack = default; float total = 0;
                foreach (var candidate in owner.attacks)
                {
                    if (!Eligible(candidate, distance, sight, escape)) continue;
                    float weight = candidate == EnemyAttack.GroundStrike ? Settings.Weights.basicWeight
                        : candidate == EnemyAttack.GD02 ? Settings.Weights.gd02Weight
                        : candidate == EnemyAttack.GD03 ? Settings.Weights.gd03Weight : Settings.Weights.gd04Weight;
                    if (candidate == owner.previous) weight *= Settings.Weights.repeatWeightScale;
                    weight = Mathf.Max(0, weight);
                    if (weight <= 0) continue;
                    total += weight;
                    if (total <= weight || Random.value * total < weight) attack = candidate;
                }
                return total > 0;
            }
            public override void OnSelected() { if (owner.selected == EnemyAttack.GD05) domeUses++; }
            public override void OnCompleted() { Heavy.Interrupt(); }
            public override float DecisionDelay { get { return owner.selected == EnemyAttack.GD03 || owner.selected == EnemyAttack.GD04
                ? 0.22f : base.DecisionDelay; } }
            public override Bounds DamageBounds(SpriteRenderer renderer) { return owner.animator.GuardDamageBounds(renderer); }
            public override void ContactStarting(EnemyAttack pattern, KarmaAttackContact contact)
            {
                resolvingContact = true;
                parriesBeforeContact = owner.game.Player.ParryCount;
            }
            public override void ContactResolved(EnemyAttack pattern, KarmaAttackContact contact, Vector2 point, bool parried, bool damaged)
            {
                resolvingContact = false;
                if (damaged && !parried)
                {
                    if (pattern == EnemyAttack.GroundStrike) KarmaAudio.Play(KarmaSfxId.GdBasicHit);
                    else if (pattern == EnemyAttack.GD02) KarmaAudio.Play(KarmaSfxId.GdHeavyHit);
                }
                if (damaged && Dome.Active) Dome.RecordHit();
                if (parried && contact.ParryWithoutRiposte && Dome.Active) Dome.StunFromParry();
            }
            public override BossAttackVisual AttackVisual(EnemyAttack attack, Vector2 velocity)
            {
                string pose = attack == EnemyAttack.GD03 ? "Shard" : attack == EnemyAttack.GD04 ? "Pillar"
                    : velocity.sqrMagnitude > 0.01f ? "Wave" : attack == EnemyAttack.GD02 ? "Bash" : null;
                return new BossAttackVisual { Color = new Color(1, 0.7f, 0.12f),
                    Pose = pose, Sheet = pose != null ? "GuardBossVFX" : "GuardianVFX" };
            }
        }
    }
}
