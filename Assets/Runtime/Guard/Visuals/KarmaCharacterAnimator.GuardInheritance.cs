using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaCharacterAnimator
    {
        internal void PresentGuardInheritance(KarmaGuardianGrowth.Beat beat, Essence skill, float progress, int attempt, Sprite fallen)
        {
            string form = motionForm;
            (string motion, int frame)[] sequence = null;
            switch (beat)
            {
                case KarmaGuardianGrowth.Beat.Revive:
                    form = previousMotionForm;
                    // The final body first appears after the previous form stands up.
                    if (guardDisplayScale != 1f) picture.transform.localScale = pictureScale / guardDisplayScale;
                    int tick = Mathf.Min(Mathf.FloorToInt(progress * KarmaGuardianGrowth.Revived * KarmaBootstrap.FramesPerSecond + 0.0001f), GrowthRevival.Length - 1);
                    var revive = GrowthRevival[tick];
                    picture.sprite = displaySprite = tick < 3 && fallen != null
                        ? fallen : motionArt.Frames(form, revive.motion)[revive.frame];
                    return;
                case KarmaGuardianGrowth.Beat.Inspect:
                    form = previousMotionForm;
                    sequence = GrowthRisingFromFailure;
                    break;
                case KarmaGuardianGrowth.Beat.Imitate:
                    // The rising technique already uses the original windup.
                    if (skill != Essence.SwordWave) return;
                    int attemptTick = Mathf.FloorToInt(progress * KarmaGuardianGrowth.AttemptReleaseEnd * KarmaBootstrap.FramesPerSecond + 0.0001f);
                    if (attemptTick == 0) picture.sprite = displaySprite = motionArt.Frames(previousMotionForm, "Windup")[0];
                    else
                    {
                        var (reachTick, falterTick) = WaveAttemptTicks[attempt - 1];
                        int frameIndex = attemptTick < reachTick ? 0 : attemptTick < falterTick ? 1 : 2;
                        picture.sprite = displaySprite = motionArt.Frames(previousMotionForm, "GrowthWaveAttempt")[frameIndex];
                    }
                    return;
                case KarmaGuardianGrowth.Beat.TakeStance:
                case KarmaGuardianGrowth.Beat.Foreshadow:
                    if (progress >= 0f) sequence = GrowthSealStance;
                    break;
                case KarmaGuardianGrowth.Beat.Adapt:
                case KarmaGuardianGrowth.Beat.Combine:
                    sequence = skill == Essence.Guard ? GrowthShieldBrace
                        : skill == Essence.SwordWave ? GrowthShieldThrow : GrowthShieldSlam;
                    break;
            }
            if (beat == KarmaGuardianGrowth.Beat.Adapt && form == "WardWave" && skill == Essence.SwordWave)
                sequence = WardWaveInheritanceThrow;
            // Hold the outgoing drawing on an exact cue boundary at 12 fps.
            var (motion, frame) = sequence == null ? ("Idle", 0)
                : sequence[Mathf.Clamp(Mathf.FloorToInt(progress * sequence.Length - 0.0001f), 0, sequence.Length - 1)];
            // The first demonstration starts on the official standing drawing.
            if (beat == KarmaGuardianGrowth.Beat.Adapt && form == "Ward" && progress < 1f / GrowthShieldBrace.Length)
                motion = "Idle";
            picture.sprite = displaySprite = motionArt.Frames(form, motion)[frame];
        }

    }
}
