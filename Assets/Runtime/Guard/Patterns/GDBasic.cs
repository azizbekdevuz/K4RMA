using System.Collections;
using UnityEngine;
namespace KarmaPrototype
{
    public sealed partial class KarmaEnemy
    {
        // Pattern execution and pattern-local state. Shared damage and cancellation stay in the host.
        sealed class GDBasicPattern : GuardBossPattern
        {
            public GDBasicPattern(KarmaEnemy owner) : base(owner) { }
            public override void Interrupt() => owner.animator.EndGuardBasicSwing();
            static (Vector2 target, Vector2 center, Vector2 size) PlanSwing(Vector2 from, float dx, bool finish)
            {
                float facing = dx < 0 ? -1 : 1;
                float step = Mathf.Clamp(Mathf.Abs(dx) - KarmaSpace.Units(1.8f), 0, KarmaSpace.Units(finish ? 3 : 2));
                var target = new Vector2(Mathf.Clamp(from.x + facing * step, KarmaStage.BossLeftWall, KarmaStage.BossRightWall), from.y);
                Vector2 size = KarmaSpace.Units(finish ? new Vector2(4.2f, 2.1f) : new Vector2(3.3f, 1.8f));
                Vector2 center = target + Vector2.right * facing * KarmaSpace.Units(1.6f);
                return (target, center, size);
            }
            public static bool FirstSwingInHorizontalRange(KarmaEnemy owner)
            {
                var player = owner.game.Player;
                var swing = PlanSwing(owner.Position, player.Position.x - owner.Position.x, false);
                var body = player.DamageBounds;
                return Mathf.Abs(body.center.x - swing.center.x) <= body.extents.x + swing.size.x * 0.5f;
            }
            public override IEnumerator Execute()
            {
                int count = owner.Enraged ? 3 : 2;
                for (int i = 0; i < count && owner.Active; i++)
                {
                    float warning = owner.Warning(i == 0 ? owner.game.Config.enemyTelegraphTime : 0.55f);
                    owner.animator.PrepareGuardBasicSwing(i > 0);
                    owner.state = ActionState.Telegraph;
                    if (i > 0)
                    {
                        // Spend the opening of this windup unlocked, then commit to the marked area.
                        yield return owner.Wait(BasicFollowupLockDelay);
                        if (!owner.Active) yield break;
                        warning -= BasicFollowupLockDelay;
                    }
                    float dx = owner.game.Player.Position.x - owner.Position.x;
                    owner.direction = dx < 0 ? -1 : 1;
                    owner.art.localScale = new Vector3(owner.direction * KarmaSpace.GuardianArtScale, KarmaSpace.GuardianArtScale, 1);
                    bool finish = i == count - 1;
                    var (target, center, size) = PlanSwing(owner.Position, dx, finish);
                    var mark = owner.Mark(finish ? "연속 베기 · 마무리" : "연속 베기 · 첫 타", center, size);

                    yield return owner.Wait(warning);
                    yield return owner.Motion(target, 0.16f, Vector2.zero);
                    Destroy(mark.gameObject); owner.animator.Attack(); owner.state = ActionState.Attack;
                    if (owner.Active) KarmaAudio.Play(KarmaSfxId.GdBasicSwing);
                    owner.Attack(center, Vector2.zero, size, 0.18f, finish ? 1.25f : 0.85f,
                        new KarmaAttackContact(healOnParry: false));
                    yield return owner.Wait(0.2f);
                }
                owner.animator.EndGuardBasicSwing();
                yield return owner.Recovery(0.85f);
            }
        }
    }
}
