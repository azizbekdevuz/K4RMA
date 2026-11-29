using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaCharacterAnimator
    {
        KarmaSwordBasicArt swordCastArt;
        SpriteRenderer swordCastBlade;
        KarmaSwordCastWeight swordCastWeight;
        const float WaveDowncutEnd = 6 * KarmaBootstrap.Step;
        int swordCastDrawing = -1;
        Sprite[] volleyDrawings;
        internal bool UsesVolleyBladeSockets(Sprite sprite) => sprite != null &&
            ((volleyDrawings != null && sprite.texture == volleyDrawings[0].texture) ||
             (swordBasicArt != null && sprite.texture == swordBasicArt.rangedPoses[0].texture));

        void DrawSwordVolley(string action)
        {
            const int windup = 4, followThrough = 5;
            // The next lane starts tracking immediately, and recovery can start
            // before the third drawing. Finish the released swing on its own clock.
            float releaseAge = Time.time - (action == "Telegraph" ? swordPreviousRelease : swordBodyReleasedAt);
            int frame;
            if (releaseAge < 3 * KarmaBootstrap.Step)
                frame = 1 + Mathf.FloorToInt(releaseAge * KarmaBootstrap.FramesPerSecond);
            else if (action == "Recover") frame = followThrough;
            else if (action == "Telegraph")
                frame = SwordBodyAge < SwordFrameTime(SwordBodyDuration - KarmaBootstrap.Step) ? windup : 0;
            else frame = 3;
            if (volleyDrawings == null)
            {
                volleyDrawings = KarmaArtResource.Frames("SwordWave/Volley/" + motionForm);
                if (volleyDrawings.Length != 6)
                    throw new System.InvalidOperationException("Missing SW01 cast drawings for " + motionForm);
            }
            var sprite = volleyDrawings[frame];
            displayForm = motionForm;
            displayMotion = "SW01";
            picture.sprite = displaySprite = sprite;
            RegisterSwordAppearance();
        }

        const int SwordRainChestDrawing = 13;
        const int SwordRainLiftDrawing = 14;
        Sprite[] swordRainFrames;
        void ConfigureSwordCastArt()
        {
            if (motionForm == "WaveFinal")
            {
                swordRainFrames = KarmaArtResource.Frames("SwordWave/WaveFinal/SwordRain");
                if (swordRainFrames.Length != SwordRainLiftDrawing || System.Array.Exists(swordRainFrames, sprite => sprite == null))
                    throw new System.InvalidOperationException("Missing WaveFinal SW05 drawings");
            }
            swordCastArt = Resources.Load<KarmaSwordBasicArt>("SwordWave/Cast/" + motionForm);
            const int expectedDrawings = 16;
            if (swordCastArt == null || swordCastArt.idle == null || swordCastArt.blade == null
                || swordCastArt.poses.Length != expectedDrawings || swordCastArt.sockets.Length != expectedDrawings || swordCastArt.angles.Length != expectedDrawings)
                throw new System.InvalidOperationException("Missing SwordWave cast artwork: " + motionForm);
            var node = new GameObject("Cast rigid blade");
            node.transform.SetParent(picture.transform, false);
            swordCastBlade = node.AddComponent<SpriteRenderer>();
            swordCastBlade.sprite = swordCastArt.blade;
            swordCastBlade.enabled = false;
            swordCastWeight = picture.gameObject.AddComponent<KarmaSwordCastWeight>();
            // Measured helmet-to-sole height; transparent margins and raised
            // weapons must never change the body registration.
            swordCastWeight.Configure(swordCastArt, picture, SwordStandingHeight(motionForm));
            swordCastWeight.ConfigureBasic(swordBasicArt);
        }

        // The warning can grow with distance. Spend that time on the overhead hold.
        int WaveDowncutFrame(float age)
        {
            const float step = KarmaBootstrap.Step;
            const float swingFrameSeconds = 1f / 30f;
            switch (sw02VisualPhase)
            {
                case SW02VisualPhase.Tracking:
                    return Mathf.Min(5, Mathf.FloorToInt(6 * age / sw02PhaseSeconds));
                case SW02VisualPhase.Locked:
                    float swingAge = age - (sw02PhaseSeconds - 4 * swingFrameSeconds);
                    if (swingAge < 0) return 6;
                    return 7 + Mathf.Min(3, Mathf.FloorToInt(swingAge / swingFrameSeconds));
                case SW02VisualPhase.Released:
                case SW02VisualPhase.Recovery:
                    if (age < swingFrameSeconds) return 11;  // Actual projectile event.
                    if (age < 3 * step) return 12;
                    if (age < 4 * step) return 13;
                    if (age < 5 * step) return 14;
                    if (age < WaveDowncutEnd) return 15;
                    return -1;
                default: return -1;
            }
        }

        internal void SampleWaveDownstroke()
        {
            if (SwordBodyAction != "Heavy" || !SW02UsesIntermediateFrame
                || Time.time < hurtUntil || sw02VisualPhase is not (SW02VisualPhase.Locked or SW02VisualPhase.Released)) return;
            // The projectile runs on the render clock. Sample the short cut on that same clock.
            int frame = WaveDowncutFrame(Time.time - sw02PhaseAt);
            if (frame >= 7 && frame <= 12 && frame != swordCastDrawing)
                DrawSwordCastArt(EnemyAttack.SW02);
        }

        bool DrawSwordRain(EnemyAttack attack)
        {
            if (attack != EnemyAttack.SW05 || swordRainFrames == null) return false;
            int beat = Mathf.RoundToInt(SwordBodyAge * KarmaBootstrap.FramesPerSecond);
            // Each rain release starts one cut. Its last drawing holds until the next lift or descent.
            int drawing;
            switch (SwordBodyAction)
            {
                case "UltimateStart":
                    drawing = beat switch { 0 => 12, 1 => SwordRainChestDrawing, 2 => 6, 3 => 1, _ => 2 };
                    break;
                case "UltimateAscent":  drawing = beat switch { 0 => SwordRainLiftDrawing, 1 or 2 => 3, _ => 4 }; break;
                case "UltimateHold":    drawing = 5; break;
                case "UltimateWindup":
                    // Bring the wrist up in one arc; begin the downstroke on the last warning beat.
                    int beatsLeft = Mathf.FloorToInt(SwordBodyDuration * KarmaBootstrap.FramesPerSecond) - beat;
                    drawing = beatsLeft switch {
                        > 7 => 5, > 5 => SwordRainChestDrawing, > 3 => SwordRainLiftDrawing, > 1 => 6,
                        _ => SwordRainLiftDrawing
                    };
                    break;
                case "UltimateCommand": drawing = beat switch { 0 => 7, 1 => 8, _ => 9 }; break;
                case "UltimateRecover":
                    drawing = beat switch { < 4 => 10, 4 => SwordRainChestDrawing, 5 => SwordRainLiftDrawing, 6 => 6, _ => 1 };
                    break;
                case "UltimateLand":
                    drawing = beat switch { < 2 => 11, 2 => 1, 3 => 6, 4 => SwordRainChestDrawing, 5 => 12, _ => 0 };
                    break;
                default: return false;
            }
            displayForm = motionForm; displayMotion = "SW05";
            picture.sprite = displaySprite = drawing == 0 ? swordBasicArt.idle : swordRainFrames[drawing - 1];
            RegisterSwordAppearance();
            return true;
        }

        bool DrawSwordCastArt(EnemyAttack attack)
        {
            if (swordCastArt == null || attack != EnemyAttack.SW02 || SwordBodyAction != "Heavy") return false;
            if (sw02VisualPhase == SW02VisualPhase.None) return false;
            int frame = WaveDowncutFrame(Mathf.Max(0, Time.time - sw02PhaseAt));
            displayForm = motionForm; displayMotion = attack.ToString();
            swordCastDrawing = frame;
            picture.sprite = displaySprite = frame < 0 ? swordCastArt.idle
                : swordCastArt.poses[frame];
            picture.transform.localScale = pictureScale;
            RegisterSwordAppearance();
            return true;
        }

        void RegisterSwordCastArt()
        {
            if (swordCastArt == null || picture == null || swordCastBlade == null) return;
            bool visible = swordCastDrawing >= 0 && swordCastDrawing < swordCastArt.poses.Length
                && picture.sprite == swordCastArt.poses[swordCastDrawing]
                && deathAt < 0 && Time.time >= hurtUntil && sw02Owner != null && !sw02Owner.Stunned;
            swordCastBlade.enabled = visible && picture.enabled;
            if (!visible) return;
            var sprite = picture.sprite;
            Vector2 pixel = swordCastArt.sockets[swordCastDrawing];
            Vector2 grip = (new Vector2(pixel.x, sprite.rect.height - pixel.y) - sprite.pivot) / sprite.pixelsPerUnit;
            float angle = swordCastArt.angles[swordCastDrawing];
            swordCastBlade.transform.localPosition = grip;
            swordCastBlade.transform.localRotation = Quaternion.Euler(0, 0, angle);
            swordCastBlade.transform.localScale = Vector3.one * (swordCastArt.bladeLength / swordCastArt.blade.bounds.size.x);
            swordCastBlade.sharedMaterial = picture.sharedMaterial;
            swordCastBlade.color = picture.color;
            swordCastBlade.sortingLayerID = picture.sortingLayerID;
            // The hand brings the sword in front of the buckler and trailing ribbons throughout the cut.
            swordCastBlade.sortingOrder = picture.sortingOrder + 1;
        }

        internal bool SwordCastBladePoints(out Vector2 heel, out Vector2 bend, out Vector2 tip)
        {
            heel = bend = tip = default;
            if (swordCastBlade == null || !swordCastBlade.enabled) return false;
            heel = swordCastBlade.transform.position;
            tip = swordCastBlade.transform.TransformPoint(Vector3.right * swordCastArt.blade.bounds.size.x);
            bend = Vector2.Lerp(heel, tip, 0.5f);
            return true;
        }
    }
}
