using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaEnemy
    {
        abstract class SwordBossPattern : BossPattern
        {
            protected readonly SwordBossBehavior sword;
            protected KarmaSwordBossSettings Settings { get { return owner.Tuning.sword; } }
            protected float RecoverySeconds(float seconds) =>
                Mathf.Max(0.38f, seconds * Mathf.Clamp(owner.Tuning.recoveryMultiplier, 0.4f, 2)
                    * owner.Tempo * sword.Balance.recoveryScale);
            protected SwordBossPattern(KarmaEnemy owner, SwordBossBehavior sword) : base(owner) { this.sword = sword; }
        }
    }
}
