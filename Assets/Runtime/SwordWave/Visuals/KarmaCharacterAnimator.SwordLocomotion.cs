using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaCharacterAnimator
    {
        Sprite[] swordWalkFrames;
        Sprite swordReady;
        bool swordWalkAllowed, swordWasWalking;
        float swordWalkPhase, swordWalkStopAge;
        int swordWalkFacing, swordWalkFrame;
        float swordStride;
        const float WalkSampleSeconds = KarmaBootstrap.Step;

        void ConfigureSwordLocomotion()
        {
            var poses = KarmaArtResource.Frames("SwordWave/Growth/" + motionForm + "Standing");
            var original = motionArt.Frames(motionForm, "Move");
            if (poses.Length != original.Length + 2) throw new System.InvalidOperationException("Missing walk drawings for " + motionForm);
            swordReady = poses[1];
            swordWalkFrames = new Sprite[original.Length];
            System.Array.Copy(poses, 2, swordWalkFrames, 0, original.Length);
            swordStride = original[0].rect.height / original[0].pixelsPerUnit * Mathf.Abs(pictureScale.x) * .82f;
        }

        // Pommel and steel entry on the forward-facing Idle drawing, measured from its upper left.
        public static (Vector2 pommel, Vector2 heel, Vector2 cell, float length) SwordCarry(string form) => form switch {
            "Wave" => (new(252,660), new(428,726), new(1349,1166), 1.90f),
            "WaveRise" => (new(465,648), new(637,720), new(1329,1183), 1.90f),
            "WaveWard" => (new(216,692), new(394,748), new(1254,1254), 1.65f),
            "WaveFinal" => (new(464,638), new(617,704), new(1339,1175), 1.90f),
            _ => throw new System.ArgumentOutOfRangeException(nameof(form))
        };

        static readonly Vector2[] WaveWalkHeel = { new(357.6f, 404.4f), new(352.5f, 408.9f), new(337.9f, 406.7f), new(349.3f, 408.7f), new(345.3f, 414.9f), new(331.3f, 408.3f) };
        static readonly Vector2[] WaveRiseWalkHeel = { new(390.8f, 418.7f), new(374.1f, 425.9f), new(367.0f, 423.2f), new(373.7f, 422.3f), new(384.5f, 431.8f), new(370.6f, 431.3f) };
        static readonly Vector2[] WaveWardWalkHeel = { new(357.4f, 443.0f), new(361.0f, 447.9f), new(355.5f, 436.0f), new(360.0f, 454.7f), new(358.9f, 452.7f), new(353.2f, 444.3f) };
        static readonly Vector2[] WaveFinalWalkHeel = { new(334.7f, 421.4f), new(317.7f, 419.6f), new(311.4f, 418.9f), new(323.5f, 425.6f), new(318.6f, 427.1f), new(307.9f, 429.1f) };

        // Steel entry on each original 768-pixel Move cell, in upper-left coordinates.
        public static Vector2 SwordWalkHeel(string form, int frame) => (form switch {
            "Wave" => WaveWalkHeel, "WaveRise" => WaveRiseWalkHeel, "WaveWard" => WaveWardWalkHeel,
            "WaveFinal" => WaveFinalWalkHeel, _ => throw new System.ArgumentOutOfRangeException(nameof(form))
        })[frame];

        internal bool SwordCarryPoints(SpriteRenderer body, out Vector2 heel, out Vector2 bend, out Vector2 tip)
        {
            heel = bend = tip = default;
            var sprite = body.sprite;
            if (!swordReady || !sprite) return false;
            var carry = SwordCarry(motionForm);
            Vector2 point;
            if (sprite == swordReady)
            {
                var idle = swordBasicArt.idle;
                Vector2 pixel = Vector2.Scale(carry.heel / carry.cell, idle.rect.size);
                point = (new Vector2(pixel.x, idle.rect.height - pixel.y) - idle.pivot) / idle.pixelsPerUnit;
            }
            else
            {
                int frame = System.Array.IndexOf(swordWalkFrames, sprite);
                if (frame < 0) return false;
                var pixel = SwordWalkHeel(motionForm, frame);
                point = (new Vector2(pixel.x, sprite.rect.height - pixel.y) - sprite.pivot) / sprite.pixelsPerUnit;
            }
            Vector2 axis = (carry.heel - carry.pommel).normalized;
            axis.y = -axis.y;
            Vector2 Local(Vector2 p) => new(body.flipX ? -p.x : p.x, body.flipY ? -p.y : p.y);
            heel = body.transform.TransformPoint(Local(point));
            tip = body.transform.TransformPoint(Local(point + axis * carry.length));
            bend = (heel + tip) * .5f;
            return true;
        }

        internal static float AdvanceSwordGait(float phase, float travel, float stride, int facing, bool turned)
        {
            // Mirroring exchanges the supporting legs, not a restart at frame 0.
            if (turned) phase = Mathf.Repeat(phase + 0.5f, 1);
            return Mathf.Repeat(phase + travel * facing / Mathf.Max(0.001f, stride), 1);
        }

        internal bool SampleSwordLocomotion(float travel, float dt, int facing, bool grounded)
        {
            bool allowed = swordWalkAllowed && grounded && deathAt < 0 && Time.time >= hurtUntil
                && (CurrentPose == "Idle" || CurrentPose == "Move") && swordWalkFrames != null;
            float stride = swordStride * Mathf.Abs(transform.lossyScale.x);
            // A teleport, scripted relocation or long paused frame cannot wind
            // a walking cycle many times. Attack/air/evade never call ShowPose.
            if (!allowed || dt <= 0 || Mathf.Abs(travel) > stride * 0.75f)
            {
                swordWasWalking = false; swordWalkStopAge = 0;
                swordWalkFacing = facing;
                return false;
            }
            bool moving = Mathf.Abs(travel) > 0.00001f;
            bool turned = swordWalkFacing != 0 && facing != swordWalkFacing;
            swordWalkFacing = facing;
            if (!moving && !swordWasWalking) return false;
            if (moving)
            {
                // One phase clock. Sampling distance with a second fixed clock
                // used to repeat one contact and skip the opposite passing foot.
                float maxTravel = stride * (dt + swordWalkStopAge) / (swordWalkFrames.Length * WalkSampleSeconds);
                swordWalkPhase = AdvanceSwordGait(swordWalkPhase, Mathf.Clamp(travel, -maxTravel, maxTravel), stride, facing, turned);
                swordWalkFrame = Mathf.Min(swordWalkFrames.Length - 1, (int)(swordWalkPhase * swordWalkFrames.Length));
                swordWalkStopAge = 0;
            }
            else
            {
                if (turned)
                {
                    swordWalkPhase = AdvanceSwordGait(swordWalkPhase, 0, stride, facing, true);
                    swordWalkFrame = (int)(swordWalkPhase * swordWalkFrames.Length);
                }
                swordWalkStopAge += dt;
                // Retain the actual planted foot across a missed movement tick.
                if (swordWalkStopAge >= 2 * WalkSampleSeconds)
                {
                    swordWasWalking = false;
                    if (System.Array.IndexOf(swordWalkFrames, picture.sprite) >= 0)
                        picture.sprite = displaySprite = swordReady;
                    return false;
                }
            }
            swordWasWalking = true;
            picture.sprite = displaySprite = swordWalkFrames[swordWalkFrame];
            picture.transform.localScale = pictureScale;
            // New import pivots are calibrated to each support sole. Existing
            // sheet normalization and incoming-damage registration stay intact.
            picture.transform.localPosition = pictureHome;
            return true;
        }
    }
}
