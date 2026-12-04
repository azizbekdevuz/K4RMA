using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace KarmaPrototype
{
    public sealed partial class KarmaEnemy
    {
        // Pattern execution and pattern-local state. Shared damage and cancellation stay in the host.
        [BossKind(Essence.RisingSlash)]
        [UnityEngine.Scripting.Preserve]
        sealed class RisingBossBehavior : BossBehavior
        {
#if UNITY_EDITOR
            public bool PracticeHold;
#endif
            KarmaRisingBossSettings Settings { get { return owner.Tuning.rising; } }
            public override Sprite StunSprite { get { return KarmaArtwork.Sprite("RisingStunStars", "Frame00"); } }
            public override KarmaBossBalance Balance { get { return Settings; } }
            float nextAirPursuit;
            KarmaRisingBarrier barrier;
            public override bool ReduceDamage(Vector2 source) => barrier != null && barrier.Formed;
            public void BeginBarrier(float seconds)
            {
                owner.animator.RisingBarrierVisible = true;
                if (barrier == null) barrier = KarmaRisingBarrier.Begin(owner, seconds);
            }
            public void ClearBarrier()
            {
                if (owner.animator != null) owner.animator.RisingBarrierVisible = false;
                if (barrier != null) barrier.End();
                barrier = null;
            }
            Transform fragmentsRoot;
            public override Transform PersistentEffects => fragmentsRoot;
            public Transform FragmentsRoot
            {
                get
                {
                    if (fragmentsRoot == null)
                    {
                        fragmentsRoot = new GameObject("Rising landing fragments").transform;
                        fragmentsRoot.SetParent(owner.effectsRoot, false);
                    }
                    return fragmentsRoot;
                }
            }
            void ClearFragments()
            {
                if (fragmentsRoot == null) return;
                foreach (Transform child in fragmentsRoot)
                { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            }
            public override void Interrupt(bool preservePressure)
            {
                base.Interrupt(preservePressure);
                owner.animator.ClearRisingAttackFrames();
                ClearBarrier();
                ClearFragments();
                motionContact = null;
                KarmaRisingAudio.StopPattern();
            }
            int consecutiveSkills;
            bool usedHalfHealthUltimate, usedQuarterHealthUltimate;
            bool UltimateDue => (!usedHalfHealthUltimate && owner.Health <= owner.MaxHealth * 0.5f)
                || (!usedQuarterHealthUltimate && owner.Health <= owner.MaxHealth * 0.25f);
            public bool GuardEmpowered { get; private set; }
            KarmaAttackContact motionContact;
            KarmaSfxId motionImpact, resolvingImpact;
            bool knockbackSoundPending;
            float knockbackLeft, knockbackDirection;
            bool basicParried;
            public void BeginBasicAttack() => basicParried = false;

            public IEnumerator MotionWithImpact(Vector2 target, float seconds, Vector2 size, Sprite trail, KarmaSfxId impact,
                bool showSweep = true, float damageMultiplier = 1f)
            {
                var contact = new KarmaAttackContact();
                motionContact = contact;
                motionImpact = impact;
                try
                {
                    var motion = owner.Motion(target, seconds, size, contact, trail, showSweep, damageMultiplier);
                    while (motion.MoveNext()) yield return motion.Current;
                }
                finally
                {
                    if (motionContact == contact) motionContact = null;
                }
            }
            [UnityEngine.Scripting.Preserve]
            public RisingBossBehavior(KarmaEnemy owner) : base(owner)
            {
                Register(EnemyAttack.GroundStrike, new UPBasicPattern(owner));
                Register(EnemyAttack.UP01, new UP01Pattern(owner));
                Register(EnemyAttack.UP02, new UP02Pattern(owner));
                Register(EnemyAttack.UP03, new UP03Pattern(owner));
                Register(EnemyAttack.UP04, new UP04Pattern(owner));
                Register(EnemyAttack.UP05, new UP05Pattern(owner));
            }
            public override void Initialize()
            {
                int stage = owner.game.StageIndex;
                owner.MaxHealth = Mathf.Max(1f, stage switch
                {
                    1 => Settings.stageTwoHealth,
                    2 => Settings.stageThreeHealth,
                    3 => Settings.finalHealth,
                    _ => owner.MaxHealth
                });
                owner.Health = owner.MaxHealth;
#if UNITY_EDITOR
                Debug.Log($"[Rising Slash] Boss {owner.game.StageIndex + 1}: {owner.MaxHealth:0} HP " +
                    $"(damage ×{Settings.damageScale:0.##}).", owner);
#endif
                owner.animator.ConfigureRisingPresentation(KarmaArtwork.GuardianFormName(owner.game.Player.Essences.PersonalizationOrder));
                // The rising boss uses its golden sphere instead of the shared white halo.
                owner.shieldHalo.gameObject.SetActive(false);
                owner.gameObject.AddComponent<KarmaRisingStunStars>().Initialize(owner.game,
                    owner.art.GetComponentInChildren<SpriteRenderer>(), () => owner.stunCue);
            }
            public override List<EnemyAttack> BuildCycle(IReadOnlyList<Essence> inherited)
            {
                var owned = new HashSet<Essence>(inherited);
                var result = new List<EnemyAttack> { EnemyAttack.GroundStrike, EnemyAttack.UP01, EnemyAttack.UP02 };
                if (owned.Contains(Essence.SwordWave)) result.Add(EnemyAttack.UP03);
                GuardEmpowered = owned.Contains(Essence.Guard);
                if (owned.Count == 3) result.Add(EnemyAttack.UP05);
                return result;
            }
            public override bool TrySelect(float distance, bool sight, bool escape, out EnemyAttack attack)
            {
                if (owner.attacks.Contains(EnemyAttack.UP05) && UltimateDue)
                { attack = EnemyAttack.UP05; return true; }
                if (owner.game.Player.Airborne && owner.FightSeconds >= nextAirPursuit
                    && owner.attacks.Contains(EnemyAttack.UP02) && owner.previous != EnemyAttack.UP02)
                { attack = EnemyAttack.UP02; return true; }
                if (consecutiveSkills >= 1 && Settings.Weights.basicWeight > 0
                    && Eligible(EnemyAttack.GroundStrike, distance, sight, escape))
                { attack = EnemyAttack.GroundStrike; return true; }
                attack = default; float total = 0;
                foreach (var candidate in owner.attacks)
                {
                    if (!Eligible(candidate, distance, sight, escape)) continue;
                    float weight = candidate == EnemyAttack.GroundStrike ? Settings.Weights.basicWeight
                        : candidate == EnemyAttack.UP01 ? Settings.Weights.up01Weight
                        : candidate == EnemyAttack.UP02 ? Settings.Weights.up02Weight * (owner.game.Player.Airborne ? Settings.Weights.airborneUp02Multiplier : 1)
                        : candidate == EnemyAttack.UP03 ? Settings.Weights.up03Weight
                        : candidate == EnemyAttack.UP04 ? Settings.Weights.up04Weight : Settings.Weights.up05Weight;
                    if (candidate == owner.previous)
                        weight *= candidate == EnemyAttack.GroundStrike ? 0.75f : Settings.Weights.repeatWeightScale;
                    weight = Mathf.Max(0, weight);
                    if (weight <= 0) continue;
                    total += weight;
                    if (total <= weight || Random.value * total < weight) attack = candidate;
                }
                return total > 0;
            }
            public override KarmaBossAttack CreateAttackComponent(GameObject target)
                => target.AddComponent<KarmaRisingFragmentAttack>();
            public void FragmentReturned(Vector2 point)
            {
                if (!owner.Active || owner.fullShield) return;
                owner.pendingParry = true;
                KarmaRisingPolish.ParryBreak(owner.effectsRoot, point);
            }
            public override void ContactStarting(EnemyAttack pattern, KarmaAttackContact contact)
            {
                // Lethal damage can cancel the pattern before ContactResolved runs.
                resolvingImpact = contact == motionContact ? motionImpact : KarmaSfxId.CombatBladeHit;
            }
            public override void ContactResolved(EnemyAttack pattern, KarmaAttackContact contact, Vector2 point, bool parried, bool damaged)
            {
                if (parried && contact.ParryWithoutRiposte && fragmentsRoot != null)
                    foreach (var shard in fragmentsRoot.GetComponentsInChildren<KarmaRisingFragmentAttack>())
                        if (shard.Matches(contact)) { shard.Reflect(); break; }
                if (GuardEmpowered && pattern == EnemyAttack.GroundStrike && parried)
                {
                    basicParried = true;
                    knockbackLeft = 0;
                    knockbackSoundPending = false;
                }
                if (GuardEmpowered && pattern == EnemyAttack.GroundStrike && damaged && !basicParried)
                {
                    knockbackDirection = owner.game.Player.Position.x < owner.Position.x ? -1 : 1;
                    knockbackLeft = 0.16f;
                    owner.game.Player.Stun(0.16f);
                    knockbackSoundPending = owner.Active;
                }
                if (parried || !damaged) return;
                KarmaAudio.Play(resolvingImpact);
            }
            public override void Tick()
            {
                if (knockbackLeft <= 0 || owner.game.Paused) return;
                float dt = Mathf.Min(Time.deltaTime, knockbackLeft);
                knockbackLeft -= dt;
                var player = owner.game.Player;
                var body = player.GetComponent<Rigidbody2D>();
                float travel = KarmaSpace.Units(12f) * dt;
                var axis = Vector2.right * knockbackDirection;
                KarmaPhysicsQueries.BoxCast(player.Position, KarmaSpace.PlayerSize, axis, travel, owner.terrainHits);
                foreach (var hit in owner.terrainHits)
                    if (!hit.collider.isTrigger && hit.collider.GetComponent<KarmaSurface>() != null && Vector2.Dot(hit.normal, axis) < -0.01f)
                        travel = Mathf.Min(travel, Mathf.Max(0, hit.distance - 0.02f));
                var target = player.Position + axis * travel;
                target.x = Mathf.Clamp(target.x, KarmaStage.ArenaLeft + KarmaSpace.PlayerHalfWidth, KarmaStage.ArenaRight - KarmaSpace.PlayerHalfWidth);
                if (knockbackSoundPending && !Mathf.Approximately(target.x, player.Position.x))
                {
                    knockbackSoundPending = false;
                    KarmaRisingAudio.Knockback();
                }
                body.position = target;
                player.transform.position = target;
            }
            public override void StopCombat()
            {
#if UNITY_EDITOR
                if (owner.game.Phase == RunPhase.PlayerFallen)
                {
                    var stage = owner.game.StageIndex;
                    var splits = System.Array.ConvertAll(owner.game.BossSplits, seconds => seconds.ToString("0.0"));
                    Debug.Log($"[Rising Slash] Defeat on boss {stage + 1}, {owner.Health:0}/{owner.MaxHealth:0} HP. " +
                        $"Combat seconds through the previous frame: {string.Join(" / ", splits)}.", owner);
                }
#endif
                knockbackLeft = 0;
                knockbackSoundPending = false;
                ClearBarrier();
                ClearFragments();
                motionContact = null;
                KarmaRisingAudio.StopPattern();
            }
            public override void OnSelected()
            {
                if (owner.selected == EnemyAttack.UP02) nextAirPursuit = owner.FightSeconds + 1.8f;
                if (owner.selected == EnemyAttack.GroundStrike) consecutiveSkills = 0;
                else consecutiveSkills++;
                if (owner.selected != EnemyAttack.UP05) return;
                // Consume one threshold per cast, including when damage crosses both at once.
                if (!usedHalfHealthUltimate) usedHalfHealthUltimate = true;
                else usedQuarterHealthUltimate = true;
            }
            static readonly string[] landingLines = {
                "솟구친 힘으로 네가 선 땅까지 벨 수 있군.", "내려설 곳은 정했다. 그 자리에 있겠느냐?"
            };
            static readonly string[] pursuitLines = {
                "이제 공중에 뜬 너까지 따라 벨 수 있다.", "길을 정했다. 이 칼길로 단숨에 오른다."
            };
            static readonly string[] risingWaveLines = {
                "내 칼 앞이라면 이제 멀리 있어도 닿는다.", "등을 돌릴 틈은 없겠군. 앞쪽에 힘을 다 싣겠다."
            };
            static readonly string[] guardEmpoweredStrikeLines = {
                "막는 힘을 칼에 실으니 한 칼로 밀어낼 수 있군.", "내가 파고드는 순간, 네 칼로 받아칠 수 있겠느냐?"
            };
            static readonly string[] barrierLines = {
                "내려찍는 힘으로 이 막을 깨뜨려 보마. 파편이 어디까지 튈까?", "내 칼을 피하고도 발밑에서 튀는 파편까지 피할 수 있겠느냐?"
            };
            static readonly string[] crossingLines = {
                "이제 허공을 디딜 때마다 새 칼길이 열린다.", "선이 멎는 순간, 나는 그 길을 가른다."
            };
            public override string[] LearnedCastLines(EnemyAttack attack, Essence latest, bool final) => attack switch
            {
                EnemyAttack.UP01 when latest == Essence.RisingSlash => landingLines,
                EnemyAttack.UP02 when latest == Essence.RisingSlash => pursuitLines,
                EnemyAttack.UP03 when latest == Essence.SwordWave => risingWaveLines,
                EnemyAttack.GroundStrike when latest == Essence.Guard => guardEmpoweredStrikeLines,
                EnemyAttack.UP01 or EnemyAttack.UP02 when latest == Essence.Guard => barrierLines,
                EnemyAttack.UP05 when final => crossingLines,
                _ => null
            };
            public override bool IsUltimate(EnemyAttack attack) { return attack == EnemyAttack.UP05; }
            public override KarmaGuardianGrowth.Technique GrowthTechnique(Essence essence)
            {
                if (essence == Essence.Guard)
                    return new KarmaGuardianGrowth.Technique("Windup", "AirSlash", "Windup",
                        KarmaRisingArt.Get("Shield"), KarmaGuardianGrowth.Motion.Surround, new Vector2(7, 7), realization: "이 방어의 힘을 두르고 뛰어든다면…")
                        { PresentCast = owner.animator.PresentRisingWardLeap };
                if (essence == Essence.SwordWave)
                    return new KarmaGuardianGrowth.Technique("Windup", "Rising", "Windup",
                        KarmaRisingArt.Get("Wave"), KarmaGuardianGrowth.Motion.Sweep, new Vector2(7, 4.5f), copy: "Slash", realization: "더 멀리까지 벨 수 있겠군.")
                        { PresentCast = owner.animator.PresentRisingWave };
                return new KarmaGuardianGrowth.Technique("Windup", "AirSlash", "Windup",
                    KarmaRisingArt.Get("Slash"), KarmaGuardianGrowth.Motion.Dash, new Vector2(4.5f, 5), copy: "Rising")
                    { FaceInIdle = new Vector2(0.713f, 0.723f), PresentCast = owner.animator.PresentRisingLeap };
            }
            public override KarmaGuardianGrowth.Technique UltimateForeshadow => new KarmaGuardianGrowth.Technique(
                "Guard", "Guard", "Guard", KarmaRisingArt.Get("Shield"),
                KarmaGuardianGrowth.Motion.Dash, new Vector2(7, 7), trail: KarmaRisingArt.Get("Slash"));
            public override string VictoryPose => "Landing";
            public override string VictoryLine(int stage) => stage == 1 ? "네 움직임을 따라잡았다…"
                : stage == 2 ? "네 다음 움직임까지… 따라잡았다." : "이번에는… 내가 먼저 닿았다.";
            public override Sprite GrowthReflection => KarmaArtResource.First("RisingSlash/Growth/Reflection");
            public override Vector2 GrowthInspectionAnchor => new Vector2(0.9f, 1.1f);
            public override void OnAttackParried(bool stun)
            {
                if (stun) KarmaRisingPolish.ParryBreak(owner.effectsRoot, owner.game.Player.Position);
            }
            public override float ParryStunSeconds { get { return Settings.fragmentParryStunSeconds; } }
            public override bool TickMovement(float dt, float dx)
            {
#if UNITY_EDITOR
                if (PracticeHold) return true;
#endif
                Face(dx);
                if (Mathf.Abs(dx) > Settings.preferredDistance)
                    owner.Move(Mathf.Sign(dx) * owner.game.Config.enemyMoveSpeed * owner.Tuning.moveMultiplier * Settings.movementScale * Settings.approachSpeedMultiplier * dt);
                return false;
            }
            protected override bool Eligible(EnemyAttack attack, float distance, bool sight, bool escape)
            {
                if (attack == EnemyAttack.UP05) return UltimateDue;
                if (!base.Eligible(attack, distance, sight, escape)) return false;
                if (attack == EnemyAttack.GroundStrike)
                    return sight && !owner.game.Player.Airborne;
                if (attack == EnemyAttack.UP01) return owner.Position.y > KarmaSpace.GuardianGroundY + KarmaSpace.Units(0.5f);
                if (attack == EnemyAttack.UP02) return owner.game.Player.Airborne && owner.previous != attack
                    && owner.FightSeconds >= nextAirPursuit;
                return attack != EnemyAttack.UP03 || escape;
            }
            public override float DecisionDelay { get { return Mathf.Max(0.26f, base.DecisionDelay * Settings.attackDecisionMultiplier); } }

        }
    }
}
