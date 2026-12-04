using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaCharacterAnimator
    {
        // The chase moves once per rendered frame; physics can sample that same step twice.
        internal void PresentGuardTrialStep(float deltaX)
        {
            if (deltaX == 0f && guardTrialTravel == 0f) return;
            guardTrialTravel = deltaX == 0f ? 0f : guardTrialTravel + Mathf.Abs(deltaX);
            PresentCombatBody("Approach", EnemyAttack.GD05, deltaX != 0f);
        }
        internal void BeginGuardTrialEntry()
        {
            guardTrialEntering = true;
            guardTrialWalkAt = float.PositiveInfinity;
        }
        internal void PresentGuardTrialTravel(bool moving)
        {
            if (moving) guardTrialWalkAt = Time.time;
        }
        public void SetGuardTrialShield(SpriteRenderer shield)
        {
            guardTrialReleaseAt = guardTrialEntering && shield != null ? Time.time : float.NegativeInfinity;
            guardTrialEntering = false;
            guardTrialTravel = 0f;
            guardTrialShield = shield;
            heavyStrike.ShieldAway = GuardTrialShieldAway;
            GuardianPose("Approach", EnemyAttack.GD05, false, false);
        }
        internal void GuardShieldFlightHurt()
        {
            if (guardThrownShield == null || !guardThrownShield.gameObject.activeInHierarchy) return;
            Hurt();
            GuardianPose("Attack", EnemyAttack.GD03, false, false);
        }
        public void SetGuardThrownShield(SpriteRenderer shield)
        {
            guardThrownShield = shield;
            guardThrowReaching = false;
            if (shield != null)
            {
                guardThrowSettleAt = Time.time + 2 * KarmaBootstrap.Step;
                GuardianPose("Attack", EnemyAttack.GD03, false, false);
            }
            else if (guardFlightPose != null)
            {
                picture.sprite = poses[guardFlightPose];
                CurrentPose = guardFlightPose;
                if (Time.time < catchArtUntil) PlayBody(GuardCatchDrawing(motionForm), motionForm);
                else PlayBody("Idle", motionForm);
                guardFlightPose = null;
            }
            if (shield == null) guardThrowReleaseAt = 0;
        }
    }
}
