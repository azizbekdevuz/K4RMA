using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaGuardianGrowth
    {
        void DrawRisingMastery(float t)
        {
            // Use the return beat for the last landing so all three skill clips
            // can play their native 12 FPS frames before the ultimate hint.
            const float castDuration = 15 * KarmaBootstrap.Step;
            if (t < FirstStroke)
            {
                CurrentBeat = Beat.TakeStance;
                animator.GrowthPose("Idle", false, Vector2.zero);
                return;
            }
            if (t < FirstStroke + 3 * castDuration)
            {
                CurrentBeat = Beat.Combine;
                float elapsed = t - FirstStroke;
                int index = Mathf.FloorToInt(elapsed / castDuration);
                PlayCastSound(index, techniques[index].PresentCast(demonstrations[index], elapsed - index * castDuration, facing));
                return;
            }
            if (t >= HintStart && t < HintEnd)
            {
                CurrentBeat = Beat.Foreshadow;
                animator.PresentRisingMasteryHint(ultimateHints[0], t - HintStart);
                return;
            }
            CurrentBeat = t < HintStart ? Beat.Combine : Beat.Ready;
            animator.GrowthPose("Idle", false, Vector2.zero);
        }

        void DrawMastery(float t)
        {
            CurrentBeat = Beat.Combine;
            if (t < FirstStroke)
            {
                CurrentBeat = Beat.TakeStance;
                animator.GrowthPose(t < MasterStance ? "Idle" : techniques[0].Copy, false, Vector2.zero);
                PresentStageBody(0, (t - MasterStance) / (FirstStroke - MasterStance));
                return;
            }
            if (t < ChainEnd)
            {
                int i = t < strokeStarts[1] ? 0 : t < strokeStarts[2] ? 1 : 2;
                float progress = (t - strokeStarts[i]) / techniques[i].StrokeSeconds;
                if (progress < 1) Adapt(i, progress, i == 0 ? techniques[0].Copy : techniques[i - 1].Release);
                else HoldReady(i);
                return;
            }
            if (t < HintStart)
            {
                animator.GrowthPose(techniques[2].Release, false, Vector2.zero);
                PresentStageBody(2, 1f);
                return;
            }
            if (t < HintEnd)
            {
                CurrentBeat = Beat.Foreshadow;
                float hint = Mathf.InverseLerp(HintStart, HintEnd, t);
                DrawUltimateHint(hint);
                PresentStageBody(2, hint);
                return;
            }
            CurrentBeat = Beat.Ready;
            animator.GrowthPose(ultimate.Release, false, Vector2.zero);
            PresentStageBody(2, 1f);
        }

        void DrawUltimateHint(float progress)
        {
            animator.GrowthPose(progress < 0.4f ? ultimate.Prepare : ultimate.Release, false, Vector2.zero);
            float fade = 1 - Smooth(0.8f, 1, progress);
            Vector2 center = guardian.Position + Vector2.up * 1.1f;
            if (ultimate.Movement == Motion.Rise)
            {
                for (int i = 0; i < ultimateHints.Length; i++)
                {
                    float form = Smooth(i * 0.12f, i * 0.12f + 0.25f, progress);
                    Vector2 point = center + new Vector2(facing * (i - 1) * 3, 3.5f + form);
                    Display(ultimateHints[i], point, ultimate.Size, 0, facing, form * fade * 0.8f, Color.white);
                }
                return;
            }
            float open = Smooth(0, 0.35f, progress);
            if (ultimate.Movement == Motion.Dash)
            {
                Display(ultimateHints[0], center, ultimate.Size, 0, facing, open * fade * 0.6f, Color.white);
                // Show the shield and two crossing paths, as in the actual dash windup.
                for (int i = 1; i <= 2; i++)
                {
                    float trace = Mathf.InverseLerp(i * 0.17f, i * 0.17f + 0.38f, progress);
                    float slope = i == 1 ? 1 : -1;
                    Vector2 path = center + new Vector2(facing * (1 + 4 * trace), slope * (trace - 0.5f) * 2.5f);
                    Display(ultimateHints[i], path, new Vector2(5, 3), facing * slope * 25, facing,
                        Mathf.Sin(trace * Mathf.PI) * fade * 0.72f, Color.white);
                }
                return;
            }
            center.y = 0.25f;
            Display(ultimateHints[0], center, ultimate.Size * Mathf.Lerp(0.3f, 1, open), 0, facing,
                open * fade * 0.8f, Color.white);
        }
    }
}
