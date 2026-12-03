using System;
using UnityEngine;
namespace KarmaPrototype
{
    [Serializable]
    public sealed class KarmaTechniqueTuning
    {
        [Header("검 타격 연출")]
        [Min(0.5f)] public float longSlashReach = 3.4f * KarmaSpace.Scale;
        [Min(0.5f)] public float longSlashHeight = 2.6f * KarmaSpace.Scale;
        [Min(0.01f)] public float slashLife = 0.18f;
        [Min(0)] public float hitStopSeconds = 0.035f;
        [Min(0)] public float hitShakeSeconds = 0.09f;
        [Min(0)] public float hitShakeStrength = 0.075f * KarmaSpace.Scale;
        [Header("고유화 기술")]
        [Min(0)] [InspectorName("관통 피해 배율 (기본 공격 기준)")] public float pierceDamageMultiplier = 0.5f;
        [Min(0.1f)] public float pierceDistance = 4 * KarmaSpace.Scale;
        [Min(1)] [InspectorName("공중 베기 피해")] public float airSlashDamage = 90;
        [Min(0.1f)] public float airSlashDistance = 1.2f * KarmaSpace.Scale;
        [Min(0.02f)] public float airSlashDuration = 0.12f;
        [Min(0.02f)] public float airSlashRecovery = 0.16f;
        [Min(0.02f)] public float airSlashInputBuffer = 0.16f;
        [Min(0.05f)] public float airSlashUpDistance = 1.55f * KarmaSpace.Scale;
        [Min(0.05f)] public float airSlashDiagonalDistance = 2f * KarmaSpace.Scale;
        [Min(0.05f)] public float airSlashHorizontalDistance = 2.15f * KarmaSpace.Scale;
        [Min(0.05f)] public float airSlashHorizontalRise = 0.35f * KarmaSpace.Scale;
        [Range(0.06f, 0.08f)] public float airSlashDownHover = 0.07f;
        [Min(0)] public float airSlashDownRebound = 6 * KarmaSpace.Scale;
        [Range(0, 1)] public float airSlashMomentumReturn = 0.35f;
        [Min(0.05f)] public float counterWindow = 0.18f;
        [Min(0.2f)] public float counterCooldown = 1.1f;
        [Min(1)] public float counterDamage = 170;
        [Min(0)] [InspectorName("기본 상승베기 피해 배율 (기본 공격 기준)")] public float risingDamageMultiplier = 1.25f;
        [Min(1)] public float risingSpeed = 15 * KarmaSpace.Scale;
    }
}
