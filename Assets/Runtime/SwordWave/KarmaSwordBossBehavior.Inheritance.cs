using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaEnemy
    {
        sealed partial class SwordBossBehavior
        {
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
        }
    }
}
