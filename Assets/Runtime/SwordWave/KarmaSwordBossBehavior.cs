using System.Collections.Generic;
using UnityEngine;
namespace KarmaPrototype
{
    public sealed partial class KarmaEnemy
    {
#if UNITY_EDITOR
        public bool SwordGroundPracticeActive => behavior is SwordBossBehavior sword
            && (sword.GroundPatternRunning || pendingParry || Stunned);
        public bool SwordCounterPracticeActive => behavior is SwordBossBehavior sword
            && (sword.CounterWardFormed || pendingParry || Stunned);
#endif

        // Pattern execution and pattern-local state. Shared damage and cancellation stay in the host.
        [BossKind(Essence.SwordWave)]
        [UnityEngine.Scripting.Preserve]
        sealed class SwordBossBehavior : BossBehavior
        {
            const int BaseSkillsBetweenBasics = 1;
            const float BaseBasicDamage = 0.225f, BaseVolleyDamage = 0.4f, BaseAimedDamage = 0.6f;
            const float SwordRouteHealthMultiplier = 1.7025f, GuardInheritanceHealthMultiplier = 1.7475f;

            public Vector2 WaveSize { get { return new Vector2(Mathf.Max(KarmaSpace.Units(0.2f), Settings.swordWidth), Mathf.Clamp(Settings.swordHeight, KarmaSpace.Units(0.2f), KarmaSpace.Units(0.8f))); } }
            public Vector2 SwordSize(EnemyAttack attack)
            {
                if (attack == EnemyAttack.SW02)
                {
                    // Bound the whole ordinary jump, including the player's real body.
                    // The head at its apex stays below the top of this single slash.
                    float gravity = Mathf.Max(0.01f, Mathf.Abs(Physics2D.gravity.y * owner.game.Config.gravityScale));
                    float jump = owner.game.Config.jumpSpeed * owner.game.Config.jumpSpeed / (2 * gravity);
                    float height = jump + SwordPlayerBounds.size.y + 0.6f - SW02Pattern.Floor;
                    return new Vector2(Mathf.Max(WaveSize.x * 1.35f * 1.7f, height * 0.6f), height);
                }
                if (attack == EnemyAttack.SW01) return SwordSize(EnemyAttack.SW02) * 0.425f;
                return WaveSize * (attack == EnemyAttack.SW03 ? new Vector2(1.35f, 1.30f) : Vector2.one * 1.30f);
            }
            public Bounds SwordPlayerBounds => owner.game.Player.DamageBounds;
            public float WaveLife { get { return Mathf.Clamp(Settings.swordLifetime, 0.5f, 2); } }
            public Vector2 BasicSwordSize { get { return SwordSize(EnemyAttack.SW01) * 0.90f; } }
            public float BasicSwordSpeed { get { return Mathf.Max(KarmaSpace.Scale, Settings.swordSpeed * 1.3f); } }
            // Casting cadence is independent of the faster projectile travel.
            public float BasicReleaseWait { get { return KarmaSpace.Units(5) / Mathf.Max(KarmaSpace.Units(5), Settings.swordSpeed * 0.8f); } }
            public float BasicSwordLife { get { return KarmaSpace.Units(5) / BasicSwordSpeed; } }
            public float BasicWaveRange { get { return BasicSwordSpeed * BasicSwordLife; } }
            public bool BaseForm { get; private set; }
            bool guardInheritanceOnly;
            public float BasicDamageMultiplier => BaseForm ? BaseBasicDamage : Settings.basicDamageMultiplier;
            public float AimedDamageMultiplier => BaseForm ? BaseAimedDamage : Settings.aimedDamageMultiplier;
            // Reuse the common opening ground slash's size and forward offset.
            public Vector2 BasicMeleeSize { get { return KarmaSpace.Units(new Vector2(3.3f, 1.8f)); } }
            public float BasicMeleeOffset { get { return KarmaSpace.Units(1.6f); } }
            public float BasicMeleeRange { get { return BasicMeleeOffset + BasicMeleeSize.x / 2 + SwordPlayerBounds.extents.x; } }
            public bool BasicMeleeSelected { get; private set; }
            public bool BasicMeleeCanReach(Vector2 from, Vector2 target)
            {
                var body = SwordPlayerBounds;
                Vector2 center = from + Vector2.right * (target.x < from.x ? -1 : 1) * BasicMeleeOffset;
                Vector2 point = target + (Vector2)body.center - owner.game.Player.Position;
                return KarmaBossGeometry.SweptBox(center.x, center.y, center.x, center.y, point.x, point.y,
                    BasicMeleeSize.x / 2 + body.extents.x, BasicMeleeSize.y / 2 + body.extents.y);
            }
            void SelectBasicMode()
            {
                float distance = Mathf.Abs(SwordPlayerBounds.center.x - owner.Position.x);
                BasicMeleeSelected = BasicMeleeCanReach(owner.Position, owner.game.Player.Position)
                    && (BasicMeleeSelected || distance <= BasicMeleeRange - Settings.swordMeleeHysteresis);
            }
            public KarmaBossAttack ReleaseSW01(Vector2 origin, Vector2 velocity, Vector2 size, float life, bool upper)
            {
                var visual = AttackVisual(EnemyAttack.SW01, velocity);
                var shot = KarmaBossAttack.Spawn(owner.game, owner, persistentRoot, origin, velocity, size, life,
                    owner.Damage * (BaseForm ? BaseVolleyDamage : 0.5f), visual.Color, null, 0, visual.Pose, visual.Restrained, true,
                    "SW01_CrescentWave_v4",
                    visual.Sheet, sourcePattern: EnemyAttack.SW01);
                KarmaSwordAttackPolish.Projectile(owner.game, owner, shot, velocity, size);
                return shot;
            }
            public void WaveLaunchVFX(Vector2 origin, Vector2 velocity, Vector2 size, bool aimed, bool upperHalf = false)
            {
                if (owner.selected == EnemyAttack.SWBasic || owner.selected == EnemyAttack.SW01 || owner.selected == EnemyAttack.SW02)
                {
                    KarmaSwordAttackPolish.Release(owner.game, owner, owner.art, origin, velocity, size, aimed);
                    return;
                }
                var sprite = KarmaArtwork.Sprite("GuardianVFX", aimed ? "Beam" : "Cleave");
                if (sprite == null) return;
                Vector2 axis = velocity.normalized;
                var bounds = sprite.bounds.size;
                float width = Mathf.Abs(axis.x) * bounds.x + Mathf.Abs(axis.y) * bounds.y;
                float height = Mathf.Abs(axis.y) * bounds.x + Mathf.Abs(axis.x) * bounds.y;
                float fit = Mathf.Min(size.x / width, size.y / height) * 0.7f;
                // Fit the rotated core/echo to this shot's footprint. No collider or damage;
                // ownership keeps the brief swing and existing afterimages cancellable.
                KarmaCombatVFX.Burst(owner.effectsRoot, origin, sprite, "Wave sword swing",
                new Vector2(bounds.x, bounds.y) * fit, 0.18f,
                Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg, new Color(1, 0.38f, 0.12f), owner.WaveVisuals);
            }
            public static Vector2 SwordAim(Vector2 origin, Vector2 target, float facing)
            {
                Vector2 aim = (target - origin).normalized;
                return aim.sqrMagnitude < 0.01f ? Vector2.right * facing : aim;
            }
            public bool SwordShotCanReach(Vector2 origin, Vector2 velocity, Vector2 size, float life, Vector2 target)
            {
                Vector2 end = origin + velocity * KarmaBossProjectileGeometry.SwordShotLife(origin, velocity, life);
                var axis = velocity.sqrMagnitude > 0.000001f ? velocity.normalized : Vector2.right;
                var player = SwordPlayerBounds;
                target += (Vector2)player.center - owner.game.Player.Position;
                return KarmaBossGeometry.SweptOrientedBox(origin.x, origin.y, end.x, end.y, target.x, target.y,
                axis.x, axis.y, size.x, size.y, player.extents.x, player.extents.y);
            }
            bool SwordAttackCanReachFrom(EnemyAttack candidate, Vector2 from, Vector2 target)
            { return PatternCanReach(candidate, from, target); }
            bool TrySelectSwordAttack(float distance, bool sight, bool escape, out EnemyAttack next)
            {
                next = owner.previous;
                if (ground.Running) return false;
                // SW05 is a once-per-health-gate set piece. Its two triggers
                // bypass ordinary cooldown/repeat rules after the current action.
                if (!ground.Running && owner.attacks.Contains(EnemyAttack.SW05) && ultimate.ThresholdPending && !counter.Formed)
                { next = EnemyAttack.SW05; return true; }
                // After three other skills SW03 can enter the weighted pool. After four,
                // take the first legal opening, following any pending SW05 health gate.
                if (skillsSinceGround >= 4 && owner.previous != EnemyAttack.SW03
                    && owner.attacks.Contains(EnemyAttack.SW03)
                    && SwordCandidateAvailable(EnemyAttack.SW03, owner.Position, distance, sight, escape))
                { next = EnemyAttack.SW03; return true; }
                bool basicReady = Settings.Weights.swBasicWeight > 0 && owner.FightSeconds >= nextSwordBasic && sight && SwordAttackCanReach(EnemyAttack.SWBasic, owner.game.Player.Position);
                bool basic = basicReady && (!BaseForm || swordBasicDue);
                // Due basics and retreat follow-ups remain readable guaranteed responses.
                // Other ready basics join the same weighted pool as the eligible skills.
                if (!skillAfterRetreat && basic && consecutiveBasics < 2 && (swordBasicDue || basicAfterRetreat
                    || !counter.Formed && BasicMeleeCanReach(owner.Position, owner.game.Player.Position)))
                { next = EnemyAttack.SWBasic; return true; }
                bool repeatAvailable = false;
                var repeated = owner.previous;
                float total = !skillAfterRetreat && basic && consecutiveBasics < 2
                    ? Settings.Weights.swBasicWeight * (distance < KarmaSpace.Units(2.5f) ? Settings.Weights.closeBasicMultiplier : 1) : 0;
                if (total > 0) next = EnemyAttack.SWBasic;
                foreach (var candidate in owner.attacks)
                {
                    if (!SwordCandidateAvailable(candidate, owner.Position, distance, sight, escape)) continue;
                    // Keep immediate-repeat protection; use a repeat only if no other skill is available.
                    if (candidate == owner.previous) { repeated = candidate; repeatAvailable = true; continue; }
                    float weight = candidate == EnemyAttack.SW01 ? Settings.Weights.sw01Weight
                        : candidate == EnemyAttack.SW02 ? Settings.Weights.sw02Weight
                        : candidate == EnemyAttack.SW03 ? Settings.Weights.sw03Weight : Settings.Weights.sw04Weight;
                    if (guardInheritanceOnly && candidate == EnemyAttack.SW04) weight *= 2f;
                    weight = Mathf.Max(0, weight);
                    if (weight <= 0) continue;
                    total += weight;
                    if (total <= weight || Random.value * total < weight) next = candidate;
                }
                if (total > 0) return true;
                if (basic) { next = EnemyAttack.SWBasic; return true; }
                if (repeatAvailable && Settings.Weights.allowRepeatFallback) { next = repeated; return true; }
                // A reachable basic can still answer if neither skill can be selected.
                if (basicReady) { next = EnemyAttack.SWBasic; return true; }
                return false;
            }
            bool SwordCandidateAvailable(EnemyAttack candidate, Vector2 from, float distance, bool sight, bool escape)
            {
                if (ground.Running) return false;
                if (candidate == EnemyAttack.SW05) return ultimate.ThresholdPending && !counter.Formed;
                if (candidate == EnemyAttack.SW01 && Settings.Weights.sw01Weight <= 0
                    || candidate == EnemyAttack.SW02 && Settings.Weights.sw02Weight <= 0
                    || candidate == EnemyAttack.SW03 && (skillsSinceGround < 3 || Settings.Weights.sw03Weight <= 0)
                    || candidate == EnemyAttack.SW04 && Settings.Weights.sw04Weight <= 0) return false;
                if (candidate == EnemyAttack.SW04 && (counter.Formed || owner.FightSeconds < counter.NextReadyAt)) return false;
                // A basic between casts does not reset the base guardian's SW01/SW02 alternation.
                if (BaseForm && candidate == lastBaseSkill && Settings.Weights.sw01Weight > 0 && Settings.Weights.sw02Weight > 0)
                {
                    var otherSkill = candidate == EnemyAttack.SW01 ? EnemyAttack.SW02 : EnemyAttack.SW01;
                    if (owner.attacks.Contains(otherSkill)) return false;
                }
                // Keep the defensive overlay readable: its four committed counters
                // can accompany ordinary waves, while larger set pieces wait for it.
                if (counter.Formed && candidate != EnemyAttack.SW01 && candidate != EnemyAttack.SW02) return false;
                return Eligible(candidate, distance, sight, escape)
                && SwordAttackCanReachFrom(candidate, from, owner.game.Player.Position);
            }
            public bool EvasionOnly { get { return ground.Running; } }
            public bool HasSwordCandidate(Vector2 from)
            {
                if (ground.Running) return false;
                float distance = Mathf.Abs(owner.game.Player.Position.x - from.x);
                bool escape = from.x > KarmaStage.ArenaLeft + 5 && from.x < KarmaStage.ArenaRight - 5;
                bool sight = owner.ClearShot(from, owner.game.Player.Position);
                if (owner.FightSeconds >= nextSwordBasic && sight && SwordAttackCanReachFrom(EnemyAttack.SWBasic, from, owner.game.Player.Position)) return true;
                foreach (var candidate in owner.attacks)
                if (SwordCandidateAvailable(candidate, from, distance, sight, escape)) return true;
                return false;
            }
            bool SwordAttackCanReach(EnemyAttack candidate, Vector2 target)
            { return SwordAttackCanReachFrom(candidate, owner.Position, target); }
            readonly SwordBossMovement movement;
            public void ChargeDash(float remaining) { movement.ChargeDash(remaining); }
            public void EndChargeDash() { movement.EndChargeDash(); }
            readonly SWBasicPattern basic;
            readonly SW04Pattern counter;
            readonly SW05Pattern ultimate;
            readonly SW03Pattern ground;
            EnemyAttack? lastBaseSkill;
            int swordSkillsSinceBasic;
            int skillsSinceGround;
            int consecutiveBasics;
            float nextSwordBasic;
            bool swordBasicDue = true, basicAfterRetreat, skillAfterRetreat;
            Transform persistentRoot;
            public Transform PersistentRoot { get { return persistentRoot; } }
#if UNITY_EDITOR
            public bool PracticeHold;
            public bool GroundPatternRunning => ground.Running;
            public bool CounterWardFormed => counter.Formed;
#endif
            KarmaSwordBossSettings Settings { get { return owner.Tuning.sword; } }
            public override bool PlaysOwnStunSound => stunFeedback != null && stunFeedback.Electrocuted;
            public override Sprite StunSprite { get { return PlaysOwnStunSound ? null
                : KarmaArtwork.Sprite("BossStun", "Wave") ?? base.StunSprite; } }
            public override KarmaBossBalance Balance { get { return Settings; } }
            [UnityEngine.Scripting.Preserve]
            public SwordBossBehavior(KarmaEnemy owner) : base(owner)
            {
                movement = new SwordBossMovement(owner, this);
                counter = new SW04Pattern(owner, this);
                basic = new SWBasicPattern(owner, this);
                Register(EnemyAttack.SWBasic, basic);
                Register(EnemyAttack.SW01, new SW01Pattern(owner, this));
                Register(EnemyAttack.SW02, new SW02Pattern(owner, this));
                ground = new SW03Pattern(owner, this);
                Register(EnemyAttack.SW03, ground);
                Register(EnemyAttack.SW04, counter);
                ultimate = new SW05Pattern(owner, this);
                Register(EnemyAttack.SW05, ultimate);
            }
            KarmaWaveMotion damageMotion;
            KarmaSwordStunFeedback stunFeedback;
            bool parryPendingBeforeContact;
            public override void Initialize()
            {
                var essences = owner.game.Player.Essences;
                guardInheritanceOnly = essences.Count == 2 && essences.HasRemnant(Essence.Guard);
                owner.MaxHealth = owner.Tuning.HealthFor(owner.game.StageIndex)
                    * (guardInheritanceOnly ? GuardInheritanceHealthMultiplier : SwordRouteHealthMultiplier);
                owner.Health = owner.MaxHealth;
                BaseForm = essences.Count == 1;
                swordBasicDue = !BaseForm;
                persistentRoot = new GameObject("Sword persistent attacks").transform;
                persistentRoot.SetParent(owner.effectsRoot, false);
                owner.animator.ConfigureSwordPresentation();
                damageMotion = owner.art.gameObject.AddComponent<KarmaWaveMotion>();
                stunFeedback = owner.gameObject.AddComponent<KarmaSwordStunFeedback>();
                stunFeedback.Initialize(owner, owner.game, owner.art);
                movement.Initialize();
            }
            public override float ParryStunSeconds { get { return 2; } }
            public override void OnAttackParried(bool stun)
            {
                // A reflected SW04 blade owns the delayed hit. Undo only the
                // host flag from this contact, retaining an earlier queued stun.
                owner.pendingParry = owner.game.StageIndex == 3 || owner.running && owner.selected == EnemyAttack.SW05
                    ? false : parryPendingBeforeContact;
            }
            public void OnReturnedCounterHit()
            {
                if (owner.game.StageIndex == 3 || owner.running && owner.selected == EnemyAttack.SW05) return;
                if (!owner.Active || owner.Stunned || owner.pendingParry) return;
                // Use the host's stun transition next Update. Stop emissions and
                // live contacts now, including a separately owned SW04 volley.
                owner.pendingParry = true;
                owner.animator.CancelSwordBodyPresentation();
                stunFeedback.ArmElectrocution();
                owner.StopAllCoroutines();
                foreach (Transform effect in owner.effectsRoot)
                    effect.gameObject.SetActive(false);
            }
            public override Bounds DamageBounds(SpriteRenderer renderer)
            { return damageMotion != null ? damageMotion.GetDamageBounds(renderer) : renderer.bounds; }
            KarmaAttackContact finalDetonationContact;
            float finalDetonationUntil;
            public void RegisterFinalDetonation(KarmaAttackContact contact)
            {
                finalDetonationContact = contact;
                finalDetonationUntil = Time.time + KarmaSW05RainBlade.ExplosionActiveSeconds;
            }
            void ClearFinalDetonation() { finalDetonationContact = null; finalDetonationUntil = 0; }
            bool IsFinalDetonation(KarmaAttackContact contact)
                => contact != null && ReferenceEquals(contact, finalDetonationContact) && Time.time < finalDetonationUntil;
            public override bool TryPlayerCrowdControl(EnemyAttack pattern, KarmaAttackContact contact,
                out KarmaPlayer.CrowdControlKind kind, out float seconds)
            {
                kind = KarmaPlayer.CrowdControlKind.Shock; seconds = 0.75f;
                return pattern == EnemyAttack.SW04 || pattern == EnemyAttack.SW05 && IsFinalDetonation(contact);
            }
            public override void ContactStarting(EnemyAttack pattern, KarmaAttackContact contact)
            {
                parryPendingBeforeContact = owner.pendingParry;
                if (pattern == EnemyAttack.SW04) counter.TraceStarting(contact);
            }
            public override void ContactResolved(EnemyAttack pattern, KarmaAttackContact contact, Vector2 point, bool parried, bool damaged)
            {
                if (pattern == EnemyAttack.SW04)
                {
                    counter.TraceResolved(contact);
                    if (damaged)
                    {
                        KarmaSW05Energy.WardBurst(owner.effectsRoot,owner.game,point,Vector2.up,2.5f,1);
                    }
                    if (parried) { counter.OnParried(contact); }
                }
                bool sw04Shock = false;
                if (damaged && !parried)
                {
                    if (pattern == EnemyAttack.SW04)
                        sw04Shock = KarmaSwordElectrocution.ShowPlayer(owner.game, playShockSound: true);
                    else if (pattern == EnemyAttack.SW05 && IsFinalDetonation(contact))
                        KarmaSwordElectrocution.ShowPlayer(owner.game);
                }
                if (damaged && pattern != EnemyAttack.SW05 && pattern != EnemyAttack.SW03)
                {
                    if (pattern == EnemyAttack.SW01 || pattern == EnemyAttack.SW02)
                        KarmaSwordWaveAnimation.Impact(owner.game, owner, point, pattern == EnemyAttack.SW02);
                    else if (pattern == EnemyAttack.SWBasic) KarmaSwordBasicPresentation.Impact(owner.game, owner, point);
                    else KarmaSwordHitFeedback.ShowPlayerImpact(owner.game.World, point);
                }
                if (damaged && !parried && (pattern == EnemyAttack.SW01 || pattern == EnemyAttack.SW02
                    || pattern == EnemyAttack.SW04 && !sw04Shock || pattern == EnemyAttack.SWBasic && !BasicMeleeSelected))
                    KarmaAudio.Play(KarmaSfxId.SwWaveImpact);
            }
            public override bool Armored { get { return counter.Guarding; } }
            public override bool ReduceDamage(Vector2 source) { return counter.Guarding; }
            public override void ReducedDamageFeedback(bool basicMelee)
            {
                counter.GuardImpact();
                KarmaAudio.Play(KarmaSfxId.CombatGuardBlock);
            }
            // SW05 invulnerability is gameplay-only. SW04 owns its own dome.
            public override Color ShieldColor { get { return owner.fullShield || counter.Guarding
                ? Color.clear : base.ShieldColor; } }
            public override List<EnemyAttack> BuildCycle(IReadOnlyList<Essence> inherited)
            {
                var owned = new HashSet<Essence>(inherited);
                var result = new List<EnemyAttack> { EnemyAttack.SW01, EnemyAttack.SW02 };
                if (owned.Contains(Essence.RisingSlash)) result.Add(EnemyAttack.SW03);
                if (owned.Contains(Essence.Guard)) result.Add(EnemyAttack.SW04);
                if (owned.Count == 3) result.Add(EnemyAttack.SW05);
                return result;
            }
            static readonly string[] rangedBasicLines = {
                "네 손목을 흉내 내니 내 검기도 뻗는구나.", "내 검끝이 보이느냐? 이번엔 거기다."
            };
            static readonly string[] alternatingWaveLines = {
                "이제 높이를 바꿔 가며 벨 수 있다.", "방금 건 넘었구나. 그럼 높이를 바꿔 보마."
            };
            static readonly string[] aimedWaveLines = {
                "이번 검기는 네 키보다 높이 세워 보마.", "놓기 전까지는 네가 선 쪽을 겨눌 수 있다."
            };
            static readonly string[] groundBladeLines = {
                "네 올려베기, 나는 땅속에서 시작한다.", "금이 간 자리를 봐라. 거기서 내 검이 솟는다."
            };
            static readonly string[] swordWardLines = {
                "네 방어를 검에 담았다. 쳐 보아라.", "내 주위를 도는 검은 네가 치면 깨어난다."
            };
            static readonly string[] bladeRainLines = {
                "하늘에 검을 세웠다. 떨어질 자리는 정해졌다.", "박힌 검에도 힘이 남았다. 땅을 잘 보아라."
            };
            public override string[] LearnedCastLines(EnemyAttack attack, Essence latest, bool final) => attack switch
            {
                EnemyAttack.SWBasic when latest == Essence.SwordWave && !BasicMeleeSelected => rangedBasicLines,
                EnemyAttack.SW01 when latest == Essence.SwordWave => alternatingWaveLines,
                EnemyAttack.SW02 when latest == Essence.SwordWave => aimedWaveLines,
                EnemyAttack.SW03 when latest == Essence.RisingSlash => groundBladeLines,
                EnemyAttack.SW04 when latest == Essence.Guard => swordWardLines,
                EnemyAttack.SW05 when final => bladeRainLines,
                _ => null
            };
            public override bool IsUltimate(EnemyAttack attack) { return attack == EnemyAttack.SW05; }
            public override KarmaGuardianGrowth.Technique GrowthTechnique(Essence essence)
            {
                int stage = owner.game.Player.Essences.Count;
                KarmaGuardianGrowth.Technique technique;
                if (essence == Essence.Guard)
                {
                    float windup = counter.WindupSeconds;
                    float duration = windup + counter.FormationRecoverySeconds;
                    technique = new KarmaGuardianGrowth.Technique("Guard", "Guard", "Windup",
                        KarmaArtwork.Sprite("SwordBossVFX", "SW04_OrbitingSwordGuard_Base"),
                        KarmaGuardianGrowth.Motion.Surround, new Vector2(7, 7), realization: "검으로도 막을 수 있겠군.")
                        { StyleEffect = cue => KarmaSwordWardVfx.Preview(cue, owner.game, owner),
                          MasteryCastSeconds = duration,
                          PresentCast = (cue, time, facing) => owner.animator.PresentInheritedSwordWard(cue,
                              stage == 3 ? time * duration : time, facing, windup, duration) };
                }
                else if (essence == Essence.RisingSlash)
                {
                    float windup = ground.WindupSeconds;
                    float duration = windup + SW03Pattern.PlantAndRecoverySeconds;
                    float active = ground.BladeActiveSeconds;
                    technique = new KarmaGuardianGrowth.Technique("Windup", "Rising", "Windup",
                        KarmaSwordScarRise.BladeDrawing,
                        KarmaGuardianGrowth.Motion.Rise, new Vector2(3.5f, 6), copy: "Rising", realization: "내 검을 솟구치게 한다면…")
                        { StyleEffect = KarmaSwordScarRise.StyleBladePreview,
                          MasteryCastSeconds = duration, MasteryRestSeconds = 0.5f,
                          PresentCast = (cue, time, facing) => owner.animator.PresentInheritedGroundStrike(cue,
                              stage == 3 ? time * duration : time, facing, windup, active) };
                }
                else
                {
                    bool showBasicShot = stage is 1 or 3;
                    Vector2 footprint = SwordSize(EnemyAttack.SW01); // The combat basic shares this flight size.
                    float shotSpeed = BasicSwordSpeed;
                    technique = new KarmaGuardianGrowth.Technique("Windup", "Wave", "Windup",
                    showBasicShot ? KarmaSwordWaveAnimation.BasicFlightDrawing : KarmaWaveArtwork.Sprite("SW01_CrescentWave_v4"),
                    KarmaGuardianGrowth.Motion.Sweep, new Vector2(3.5f, 4.5f), copy: "Wave")
                    {
                        FaceInIdle = new Vector2(0.623f, 0.886f),
                        ReleaseSound = KarmaSfxId.SwWaveLaunch, ReleaseProgress = 5f / 12,
                        StyleRehearsal = stage == 1 ? KarmaSwordSkillSurface.StyleFirstWaveMemory : null,
                        PresentCast = showBasicShot ? (cue, seconds, facing) => owner.animator.PresentInheritedSwordShot(
                            cue, seconds, facing, footprint, shotSpeed, SwordPlayerBounds.center) : null
                    };
                }
                if (stage == 3)
                {
                    var style = technique.StyleEffect;
                    var cast = technique.PresentCast;
                    technique.StyleEffect = cue => {
                        style?.Invoke(cue);
                        owner.animator.BindSwordMasteryCast(essence, cue, cast);
                    };
                    if (essence == Essence.SwordWave) technique.PresentBody = owner.animator.SampleSwordMastery;
                }
                return technique;
            }
            public override KarmaGuardianGrowth.Technique UltimateForeshadow => new KarmaGuardianGrowth.Technique(
                "Windup", "Guard", "Windup", KarmaSW05VFX.SwordDrawing, KarmaGuardianGrowth.Motion.Rise, new Vector2(2.8f, 6))
                { StyleEffect = owner.animator.PrepareSwordRainHints() };
            public override string VictoryPose => "Recovery";
            public override string VictoryLine(int stage) => stage == 1 ? "그 움직임… 이제는 보인다."
                : stage == 2 ? "네게 배운 힘, 내 검에 익었다." : "내 검이… 너를 넘어섰구나.";
            public override Sprite GrowthReflection => KarmaArtResource.First("SwordWave/Growth/Reflection");
            protected override bool Eligible(EnemyAttack attack, float distance, bool sight, bool escape)
            {
                if (ground.Running) return false;
                if (!base.Eligible(attack, distance, sight, escape)) return false;
                // Only travelling volleys need separation. SW03 now summons
                // ground blades across the arena and can also answer close pressure.
                if (attack == EnemyAttack.SW01) return HasWaveRoom(distance);
                return attack != EnemyAttack.SW02 || sight;
            }
            public bool HasWaveRoom(float distance) { return distance >= KarmaSpace.Units(4); }
            public override Vector2 WarningEndpoint(Vector2 from, Vector2 to)
            { return from + (to - from) * KarmaBossProjectileGeometry.SwordShotLife(from, to - from, 1); }
            public override bool CanEngage { get { return base.CanEngage || Vector2.Distance(owner.Position, owner.game.Player.Position) <= KarmaSpace.Units(7); } }
            public override KarmaBossAttack CreateAttackComponent(GameObject target)
            { return target.AddComponent<KarmaSwordBossAttack>(); }
            public override bool OrientedWarnings { get { return true; } }
            public override bool GroundWarning { get { return owner.selected == EnemyAttack.SW05; } }
            public override BossAttackVisual AttackVisual(EnemyAttack attack, Vector2 velocity)
            {
                if (attack == EnemyAttack.SWBasic && BasicMeleeSelected && velocity.sqrMagnitude < 0.01f)
                    return new BossAttackVisual { Sheet = "GuardianVFX", Pose = "Cleave", Restrained = true,
                        ExtraPose = "SWBasic_CrescentWave_v3", SeparateLaunch = true, Color = KarmaSwordAttackPolish.Blue };
                bool revised = attack == EnemyAttack.SWBasic || attack == EnemyAttack.SW01 || attack == EnemyAttack.SW03 || attack == EnemyAttack.SW04;
                return new BossAttackVisual { Sheet = "GuardianVFX", Color = KarmaSwordAttackPolish.Blue,
                    Restrained = true, SeparateLaunch = revised || attack == EnemyAttack.SWBasic || attack == EnemyAttack.SW02,
                    ExtraPose = KarmaWaveArtwork.Pose(attack, velocity.sqrMagnitude <= 0.01f) };
            }
            public void RequestBasic()
            {
                if (BaseForm && !swordBasicDue) return;
                swordBasicDue = true;
                basicAfterRetreat = true;
                nextSwordBasic = Mathf.Min(nextSwordBasic, owner.FightSeconds + 0.12f);
            }
            public void FinishRetreatSelection()
            { skillAfterRetreat = !BaseForm; basicAfterRetreat = false; }
            public override bool TrySelect(float distance, bool sight, bool escape, out EnemyAttack attack)
            { return TrySelectSwordAttack(distance, sight, escape, out attack); }
            // On the next basic turn after melee, try to make room for a wave.
            // The movement code still checks the retreat cooldown, floor and walls.
            public bool WantsBasicBackstep => BaseForm && swordBasicDue && BasicMeleeSelected && Settings.Weights.swBasicWeight > 0;
            public bool CloseBasicReady => !ground.Running && !counter.Formed && !skillAfterRetreat
                && (!BaseForm || swordBasicDue && !BasicMeleeSelected)
                && consecutiveBasics < 2 && Settings.Weights.swBasicWeight > 0
                && owner.FightSeconds >= nextSwordBasic
                && BasicMeleeCanReach(owner.Position, owner.game.Player.Position);
            public override bool TickMovement(float dt, float dx)
            {
#if UNITY_EDITOR
                if (PracticeHold) return true;
#endif
                if (!ground.Running && owner.attacks.Contains(EnemyAttack.SW05) && ultimate.ThresholdPending && !counter.Formed) return false;
                if (ground.Running)
                {
                    // Keep spacing live without handing the action slot to any
                    // attack. The next ordinary decision is due as soon as it ends.
                    movement.Tick(dt, dx); owner.timer = 0; return true;
                }
                return movement.Tick(dt, dx);
            }
            public override void OnSelected()
            {
                skillAfterRetreat = false;
                if (BaseForm && (owner.selected == EnemyAttack.SW01 || owner.selected == EnemyAttack.SW02))
                    lastBaseSkill = owner.selected;
                if (owner.selected == EnemyAttack.SW03) skillsSinceGround = 0;
                movement.OnSelected();
                if (owner.selected == EnemyAttack.SWBasic)
                {
                    SelectBasicMode();
                    float cooldown = BasicMeleeSelected ? Settings.meleeBasicCooldown : Settings.waveBasicCooldown;
                    nextSwordBasic = owner.FightSeconds + Mathf.Max(0.5f, Mathf.Min(Settings.swordBasicCooldown, cooldown));
                    swordBasicDue = false; swordSkillsSinceBasic = 0;
                    basicAfterRetreat = false;
                }
            }
            public override void OnCompleted()
            {
                ClearFinalDetonation();
                movement.OnCompleted();
                consecutiveBasics = owner.selected == EnemyAttack.SWBasic ? consecutiveBasics + 1 : 0;
                if (owner.selected != EnemyAttack.SWBasic)
                {
                    if (owner.selected != EnemyAttack.SW03) skillsSinceGround = Mathf.Min(4, skillsSinceGround + 1);
                    swordSkillsSinceBasic++;
                    int interval = BaseForm ? BaseSkillsBetweenBasics : Settings.swordSkillsBetweenBasics;
                    swordBasicDue = swordSkillsSinceBasic >= Mathf.Clamp(interval, 1, 6);
                }
            }
            public override float DecisionDelay { get { return IsUltimate(owner.selected) ? base.DecisionDelay : base.DecisionDelay * Mathf.Clamp(Settings.swordDecisionMultiplier, 0.25f, 1.5f); } }
            public override float RetryDelay { get { return Mathf.Max(0.05f, Settings.swordSelectionRetry); } }
            public override void Tick()
            {
                if (finalDetonationContact != null && Time.time >= finalDetonationUntil) ClearFinalDetonation();
                counter.Tick(); movement.ObservePressure();
            }
            public override void OnDamaged()
            {
                movement.RememberSwordPressure(); counter.OnDamaged();
            }
            public override Transform PersistentEffects { get { return persistentRoot; } }
            public override void Interrupt(bool preservePressure)
            {
                owner.animator.CancelSwordBodyPresentation();
                ClearFinalDetonation();
                base.Interrupt(preservePressure); movement.Interrupt(preservePressure);
                KarmaAudio.StopSlot("sw-bed");
                KarmaAudio.StopSlot("sw-pattern");
                KarmaAudio.StopSlot("sw-rain");
                KarmaAudio.StopSlot("sw-rain-impact");
                KarmaAudio.StopSlot("sw-summon");
                KarmaAudio.StopSlot("sw-ascension");
                KarmaAudio.StopSlot("sw-detonation");
                skillAfterRetreat = false;
                if (persistentRoot == null) return;
                foreach (Transform child in persistentRoot)
                { child.gameObject.SetActive(false); Destroy(child.gameObject); }
                persistentRoot.gameObject.SetActive(true);
            }

        }
    }
}
