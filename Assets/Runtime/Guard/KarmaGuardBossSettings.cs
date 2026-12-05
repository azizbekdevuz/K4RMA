using System;
using UnityEngine;
namespace KarmaPrototype
{
    // Independent tuning for this boss. Shared combat rules read the balance scales through BossBehavior.
    [Serializable]
    public sealed class KarmaGuardBossSettings : KarmaBossBalance
    {
        [NonSerialized] KarmaGuardPatternWeights.GuardPatternWeightValues patternWeights;
        public KarmaGuardPatternWeights.GuardPatternWeightValues Weights => patternWeights ?? (patternWeights = KarmaGuardPatternWeights.LoadCopy());
        [Header("방어형 · 스테이지 체력")]
        [Min(1)] public float stageTwoHealth = 3300, stageThreeHealth = 4300, finalHealth = 5600;
        [Header("방어형 · 이동 및 사거리")]
        [Min(0.1f)] public float preferredDistance = 3 * KarmaSpace.Scale;
        [Min(0.1f)] public float heavyStrikeReach = 4 * KarmaSpace.Scale;
        [Header("방어형 · 미정 항목의 조정 가능한 초기값")]
        [Range(0, 1)] public float heavyStrikeMaxHealthFraction = 0.12f, shieldThrowMaxHealthFraction = 0.05f;
        [Min(2)] public float autoShieldPeriod = 5;
        [Min(0.3f)] public float autoShieldWarning = 0.8f;
        [Min(0.1f)] public float parryStunSeconds = 1.5f;
        [Min(0.1f)] public float heavyParryCueSeconds = 0.3f, heavyHitStunSeconds = 1;
        [Min(1)] public float shieldThrowSpeed = 15 * KarmaSpace.Scale;
        [Header("GD04 전방 지면강타")]
        [Min(0.1f)] public float rearCounterParryStunSeconds = 2;
        [Min(0.1f)] public float slamRange = 12 * KarmaSpace.Scale, slamHeight = 1.44f * KarmaSpace.Scale;
        [Min(0.1f)] public float slamFinalHeight = 4.32f * KarmaSpace.Scale;
        [Range(0, 1)] public float slamMaxHealthFraction = 0.1f;
        [Min(0.1f)] public float slamKnockUpSpeed = 12 * KarmaSpace.Scale;
        [Min(0.1f)] public float slamStunSeconds = 0.8f;
        [Header("GD05 결계")]
        [Range(2, 25)] public float trialDuration = 9;
        [Min(1)] public float trialShieldSpeed = 10, trialChaseSpeed = 7.5f;
        [Range(0, 1)] public float trialHeavyStrikeMaxHealthFraction = 0.08f, trialShieldMaxHealthFraction = 0.02f;
        [Min(0.1f)] public float trialParryStunSeconds = 1.1f;
        [Min(1)] public int trialFailureHits = 3;
        [Range(0, 1)] public float trialExplosionMaxHealthFraction = 0.2f;
        [Min(0.1f)] public float trialSuccessStunSeconds = 4;
    }
}
