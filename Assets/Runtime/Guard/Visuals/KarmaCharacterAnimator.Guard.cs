using System.Collections.Generic;
using UnityEngine;
namespace KarmaPrototype
{
    public sealed partial class KarmaCharacterAnimator
    {
        KarmaHeavyStrikeMotion heavyStrike;
        Sprite guardStagger;
        Vector3 staggerScale;
        Sprite guardDamageSprite;
        Vector3 guardDamageScale;
        bool guardDamageOverride;
        SpriteRenderer guardThrownShield, guardTrialShield;
        Sprite guardTrialIdle, guardTrialMove, guardTrialStun;
        const float GuardTrialStrideLength = 3.75f * KarmaSpace.Scale;
        float guardTrialTravel;
        bool guardTrialEntering;
        float guardTrialWalkAt = float.PositiveInfinity;
        float guardTrialReleaseAt = float.NegativeInfinity;
        bool GuardTrialShieldAway { get { return guardTrialShield != null && guardTrialShield.gameObject.activeInHierarchy; } }
        Sprite guardThrownRelease, guardThrownHurt;
        string guardFlightPose;
        float guardThrowReleaseAt, guardThrowSettleAt;
        bool guardThrowReaching;
        Sprite[] groundSlam;
        int groundSlamFrame = -1;
        float groundSlamStarted;
        float autoShieldArtUntil, catchArtUntil, guardStunBegan, guardStunRiseUntil;
        double guardWalkPreStepAt = double.NegativeInfinity;
        float guardWalkStarted;
        // Contact, passing knee, and heel lowering for each foot, sampled at 12 fps.
        static readonly int[] GuardWalkDrawings = { 0, 1, 1, 2, 2, 3, 4, 4, 5, 5 };
        bool wasGuardStunned;
        bool? guardBasicRepeatSwing;
        bool guardBasicDrawingOffset;
        static readonly float[] WardBasicFloorOffsets = { 6f / 62f, 9f / 62f, -10f / 62f, -7f / 62f };
        float wardEndingPoseAt = -1f;
        Color wardEndingFallColor;
        static readonly (string motion, int frame)[] GrowthRisingFromFailure = {
            ("GrowthFalter", 2), ("RevivePush", 0), ("RevivePush", 1), ("ReviveKneel", 0),
            ("ReviveKneel", 1), ("ReviveRise", 0), ("ReviveRise", 1)
        };
        static readonly (int reach, int falter)[] WaveAttemptTicks = { (5, 7), (4, 9), (3, 10) };
        static readonly (string motion, int frame)[] GrowthRevival = {
            ("Death", 3), ("Death", 3), ("Death", 3), ("RevivePush", 0), ("RevivePush", 1),
            ("RevivePush", 1), ("ReviveKneel", 0), ("ReviveKneel", 1), ("ReviveKneel", 1),
            ("ReviveRise", 0), ("ReviveRise", 1), ("ReviveRise", 1), ("ReviveStand", 0),
            ("ReviveStand", 1), ("ReviveStand", 1)
        };
        static readonly (string motion, int frame)[] GrowthShieldBrace = {
            ("Guard", 0), ("Guard", 1), ("GD01", 0), ("GD01", 0),
            ("Guard", 2), ("Guard", 2), ("Guard", 2), ("Guard", 2),
            ("Guard", 2), ("Guard", 1), ("Guard", 0), ("Idle", 0)
        };
        static readonly (string motion, int frame)[] GrowthShieldThrow = {
            ("GD03", 0), ("GD03", 1), ("GD03", 2), ("GD03", 3),
            ("GD03", 3), ("GD03", 3), ("GD03", 3), ("GD03", 3),
            ("GD03", 2), ("GD03Catch", 1), ("GD03Catch", 2), ("Idle", 0)
        };
        static readonly (string motion, int frame)[] WardWaveInheritanceThrow = {
            ("GD03", 0), ("GD03", 1), ("GD03Catch", 0), ("GD03Catch", 0),
            ("GD03Catch", 0), ("GD03Catch", 0), ("GD03Catch", 0), ("GD03Catch", 0),
            ("GD03Catch", 0), ("GD03Catch", 1), ("GD03Catch", 2), ("Guard", 0)
        };
        static readonly (string motion, int frame)[] GrowthShieldSlam = {
            ("GD04", 0), ("GD04", 1), ("GD04", 2), ("GD04", 2),
            ("GD04", 3), ("GD04", 4), ("GD04", 4), ("GD04", 5),
            ("GD04", 5), ("Guard", 2), ("Guard", 1), ("Idle", 0)
        };
        static readonly (string motion, int frame)[] GrowthSealStance = {
            ("Guard", 0), ("Guard", 1), ("Guard", 2), ("Guard", 2),
            ("Guard", 2), ("Guard", 2), ("Guard", 1), ("Guard", 0),
            ("Idle", 0)
        };

        internal void PresentGuardInheritance(KarmaGuardianGrowth.Beat beat, Essence skill, float progress, int attempt, Sprite fallen)
        {
            string form = motionForm;
            (string motion, int frame)[] sequence = null;
            switch (beat)
            {
                case KarmaGuardianGrowth.Beat.Revive:
                    form = previousMotionForm;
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

        internal void ShowAutoShield(float seconds) { autoShieldArtUntil = Time.time + seconds; }
        internal void PrepareGuardThrow(float warning)
        {
            guardThrowReleaseAt = Time.time + warning;
            catchArtUntil = 0;
        }
        internal void ReachForGuardShield() { guardThrowReaching = true; }
        internal void CatchGuardShield() { catchArtUntil = Time.time + 3 * KarmaBootstrap.Step; }
        internal float GuardShieldDiameter => motionForm == "WardWave" ? 4.4f : 5f;

        internal void PlaceGrowthShield(SpriteRenderer effect, float launch, float facing)
        {
            var pose = picture.sprite;
            if (pose != GrowthFrame("GD03Catch", 0))
            {
                effect.enabled = false;
                return;
            }
            // Left palm on WardWave GD03Catch_00, normalized from the bottom of its sprite rect.
            Vector2 palm = (Vector2.Scale(pose.rect.size, new Vector2(0.83f, 0.60f)) - pose.pivot) / pose.pixelsPerUnit;
            Vector2 hand = picture.transform.TransformPoint(palm);
            effect.sortingOrder = picture.sortingOrder + 1;
            effect.transform.position = hand + Vector2.right * (facing * Mathf.Sin(launch * Mathf.PI) * 4.5f);
        }

        internal Vector2 GuardThrowHand
        {
            get
            {
                // Centre of the open palm on GD03_03, measured from the top left of its 768 px cell.
                var palm = motionForm == "WardWave" ? new Vector2(644, 274) : new Vector2(685, 255);
                var release = motionArt.Frames(motionForm, "GD03")[3];
                var pixel = Vector2.Scale(new Vector2(palm.x, 768 - palm.y) / 768, release.rect.size);
                return picture.transform.TransformPoint((pixel - release.pivot) / release.pixelsPerUnit);
            }
        }
        string GuardBodyMotion(string action, EnemyAttack attack, bool moved, ref string form)
        {
            bool away = GuardTrialShieldAway || guardThrownShield != null && guardThrownShield.gameObject.activeInHierarchy;
            if (away && form == "WardFinal") form = "WardFinal_NoShield";
            bool bare = form == "WardFinal_NoShield";
            if (action == "Stunned")
            {
                if (!wasGuardStunned) guardStunBegan = Time.time;
                wasGuardStunned = true;
                bool entering = Time.time - guardStunBegan < KarmaBootstrap.Step;
                // Drawing 01 has the lowered head and bent knees. Hold it until combat releases the stun.
                return GuardBodyDrawing(form, bare || entering ? "Stagger" : "Stun", entering ? 0 : 1);
            }
            if (wasGuardStunned)
            {
                wasGuardStunned = false;
                guardStunRiseUntil = Time.time + KarmaBootstrap.Step;
            }
            if (Time.time < guardStunRiseUntil)
            {
                if ((action == "Approach" || action == "Recover") && Time.time >= hurtUntil)
                    return GuardBodyDrawing(form, bare ? "Stagger" : "Stun", 2);
                guardStunRiseUntil = 0;
            }
            // A late hit still flashes and uses its damage silhouette while the hand receives the shield.
            if (Time.time < hurtUntil && !guardThrowReaching && Time.time >= catchArtUntil)
                return away && form == "WardWave" ? "GD03ShieldAwayHurt" : "Hurt";
            if (guardTrialEntering && attack == EnemyAttack.GD05 && form == "WardFinal")
            {
                if (action == "Attack" && Time.time >= guardTrialWalkAt)
                {
                    int tick = Mathf.FloorToInt((Time.time - guardTrialWalkAt) * KarmaBootstrap.FramesPerSecond + 0.0001f);
                    return GuardBodyDrawing(form, "Move", GuardWalkDrawings[tick % GuardWalkDrawings.Length]);
                }
                return GuardBodyDrawing(form, "GD05", 0);
            }
            if (attack == EnemyAttack.GD03 && guardThrownShield != null && guardThrownShield.gameObject.activeInHierarchy)
            {
                if (bare && !guardThrowReaching && Time.time >= guardThrowSettleAt)
                    return GuardBodyDrawing(form, "GD03Release", 0);
                form = motionForm;
                return GuardBodyDrawing(form, "GD03", 3);
            }
            if (bare)
            {
                if (attack == EnemyAttack.GD05 && heavyStrike.Active)
                {
                    PlayBody("GD05Heavy", form);
                    ApplyHeavyDrawing(false);
                    return null;
                }
                if (attack == EnemyAttack.GD03) return "GD03Release";
                if (action != "Approach" || attack != EnemyAttack.GD05) return moved ? "Move" : "Idle";
                float releaseTime = Time.time - guardTrialReleaseAt;
                if (releaseTime < 3 * KarmaBootstrap.Step)
                {
                    form = motionForm;
                    int tick = Mathf.Min(2, Mathf.FloorToInt(releaseTime * KarmaBootstrap.FramesPerSecond + 0.0001f));
                    return GuardBodyDrawing(form, "GD05", 1 + tick);
                }
                if (guardTrialTravel <= 0f) return "Idle";

                // Six drawings cover one stride at the trial's normal speed (12 fps).
                int count = motionArt.Frames(form, "Move").Length;
                int frame = Mathf.FloorToInt(guardTrialTravel * count / GuardTrialStrideLength) % count;
                return GuardBodyDrawing(form, "Move", frame);
            }
            if (Time.time < catchArtUntil) return GuardCatchDrawing(form);
            if (attack == EnemyAttack.GD03 && action == "Telegraph" && guardThrowReleaseAt > 0)
            {
                float untilRelease = guardThrowReleaseAt - Time.time;
                int frame = untilRelease > 2 * KarmaBootstrap.Step ? 0 : untilRelease > KarmaBootstrap.Step ? 1 : 2;
                return GuardBodyDrawing(form, "GD03", frame);
            }
            if (Time.time < autoShieldArtUntil && action == "Approach") return "GD01";
            if (attack == EnemyAttack.GD02 && !away && heavyStrike != null && heavyStrike.Active)
            {
                if (form == "Ward")
                    motionStarted = Time.time - (heavyStrike.BodyFrame + 0.5f) * KarmaBootstrap.Step;
                PlayBody("GD02", form);
                ApplyHeavyDrawing(false);
                // This phase has already supplied the final, ground-aligned body drawing.
                return null;
            }
            if (attack == EnemyAttack.GD04 && groundSlamFrame >= 0) return GroundSlamBodyDrawing();
            if (attack == EnemyAttack.GroundStrike && guardBasicRepeatSwing is bool repeat && PresentGuardBasicDrawing(form, action, repeat))
                return null;
            if (action == "Attack" || attack == EnemyAttack.GD02 && CurrentPose != null && CurrentPose.StartsWith("GD02/"))
                return attack == EnemyAttack.GroundStrike ? "GDBasic" : attack.ToString();
            if (action == "Telegraph") return attack == EnemyAttack.GD05 ? "GD05" : "Windup";
            if (action == "Recover") return "Recover";
            bool walking = moved || CurrentPose == "Move";
            if (action == "Approach" && !away && Time.inFixedTimeStep)
            {
                // The host samples idle before Guard moves in the same physics step.
                // Only a real stop, or a change of action or form, starts a new stride.
                if (!walking && displayForm == form && displayMotion == "Move")
                    guardWalkPreStepAt = Time.fixedTimeAsDouble;
                if (walking)
                {
                    if (displayForm != form || (displayMotion != "Move" && guardWalkPreStepAt != Time.fixedTimeAsDouble))
                        guardWalkStarted = Time.fixedTime;
                    int tick = Mathf.FloorToInt((Time.fixedTime - guardWalkStarted) * KarmaBootstrap.FramesPerSecond + 0.0001f);
                    int frame = GuardWalkDrawings[tick % GuardWalkDrawings.Length];
                    displayForm = form;
                    displayMotion = "Move";
                    motionStarted = Time.time - (frame + 0.5f) * KarmaBootstrap.Step;
                }
            }
            if (walking) return "Move";
            if (CurrentPose != "Guard") return "Idle";

            // Settle into the block once and hold its final drawing while standing guard.
            if (KarmaMotionArt.Has(form, "Guard"))
                PlayBody("Guard", form);
            return null;
        }
        internal void PrepareGuardBasicSwing(bool repeat) => guardBasicRepeatSwing = repeat;
        internal void EndGuardBasicSwing() => guardBasicRepeatSwing = null;

        bool PresentGuardBasicDrawing(string form, string action, bool repeat)
        {
            if (action == "Telegraph" && (form == "Ward" || form == "WardWave"))
            {
                PlayBody("Windup", form);
                var windup = motionArt.Frames(form, "Windup");
                bool ward = form == "Ward";
                if (displaySprite == windup[0] && !repeat)
                    picture.sprite = displaySprite = motionArt.Frames(form, "Idle")[0];
                else if (displaySprite == windup[2])
                    SetGuardBasicDrawing(motionArt.Frames(form, "GD01")[ward ? 0 : 1], ward ? -0.0049f : 0f);
                else
                {
                    // The first swing matches Idle's planted foot. In a combo, keep the previous follow-through.
                    float floorOffset = ward ? (repeat ? WardBasicFloorOffsets[3] : -0.1094f) : (repeat ? 0f : -0.196f);
                    SetGuardBasicDrawing(motionArt.Frames(form, "GDBasic")[3], floorOffset);
                }
                return true;
            }
            if (action != "Attack") return false;

            PlayBody("GDBasic", form);
            var drawings = motionArt.Frames(form, "GDBasic");
            // Show 00, 02, 03, 03 on the original four ticks of each swing.
            int frame = System.Array.IndexOf(drawings, displaySprite);
            if (frame == 1 || frame == 2) frame++;
            var drawing = drawings[frame];
            if (frame == 0 && form == "WardWave") drawing = motionArt.Frames(form, "GD01")[1];
            if (frame == 0 && form == "WardFinal") drawing = motionArt.Frames(form, "Windup")[2];
            SetGuardBasicDrawing(drawing, form == "Ward" ? WardBasicFloorOffsets[frame] : 0f);
            return true;
        }

        void SetGuardBasicDrawing(Sprite sprite, float floorOffset)
        {
            picture.sprite = displaySprite = sprite;
            if (floorOffset == 0f) return;
            guardBasicDrawingOffset = true;
            picture.transform.localPosition = pictureHome + Vector3.up * (floorOffset * pictureScale.y);
        }

        string GuardCatchDrawing(string form)
        {
            int frame = Mathf.Clamp(3 - Mathf.CeilToInt((catchArtUntil - Time.time) / KarmaBootstrap.Step), 0, 2);
            if (frame == 0) return GuardBodyDrawing(form, "GD03", 2);
            return GuardBodyDrawing(form, frame == 1 && form == "WardWave" ? "GD03" : "GD03Catch", frame);
        }
        string GuardBodyDrawing(string form, string motion, int frame)
        {
            displayForm = form;
            displayMotion = motion;
            motionStarted = Time.time - (frame + 0.5f) * KarmaBootstrap.Step;
            return motion;
        }
        public void ConfigureHeavyStrike(IReadOnlyList<Essence> order)
        {
            // Boss-local libraries also provide the base Ward poses after asset separation.
            // Preserve any inherited poses already selected for this body.
            foreach (var sprite in KarmaArtwork.Sprites("Ward"))
                if (sprite != null && !poses.ContainsKey(sprite.name)) poses[sprite.name] = sprite;
            guardianPose = GuardGuardianPose;
            onActionEnded = EndHeavyStrike;
            heavyStrike = new KarmaHeavyStrikeMotion(picture, pictureHome, pictureScale, poses["Idle"], order);
            if (heavyStrike.FormKey == "Ward" || heavyStrike.FormKey == "WardWave")
                motionArt.Frames(heavyStrike.FormKey, "GD01");
            presentGuardianEndingDefeat = heavyStrike.FormKey == "WardFinal" ? PresentWardFinalEndingDefeat : null;
            string shieldlessSheet = "GuardShieldless" + heavyStrike.FormKey;
            guardThrownRelease = KarmaArtwork.Sprite(shieldlessSheet, "ShieldBash");
            guardThrownHurt = KarmaArtwork.Sprite(shieldlessSheet, "Hurt");
            if (heavyStrike.FormKey == "WardFinal")
            {
                guardTrialIdle = KarmaArtwork.Sprite(shieldlessSheet, "Idle");
                guardTrialMove = KarmaArtwork.Sprite(shieldlessSheet, "Move");
                guardTrialStun = KarmaArtwork.Sprite(shieldlessSheet, "Crouch");
            }
            Sprite reference = null;
            foreach (var sprite in KarmaArtwork.Sprites("GuardStagger" + heavyStrike.FormKey))
            {
                if (sprite.name == "Stagger") guardStagger = sprite;
                else if (sprite.name == "Reference") reference = sprite;
            }
            // Calibrate with a standing figure drawn at the same anatomical scale.
            // Using crouched height here would inflate the boss during every parry.
            if (guardStagger == null || reference == null)
                throw new System.InvalidOperationException("경직 스프라이트가 없습니다: " + heavyStrike.FormKey);
            staggerScale = pictureScale * (DisplayDamageLocalBounds(picture).size.y / KarmaBodyPoses.HitBounds(reference).size.y);
            string slamSheet = "GuardSlam" + heavyStrike.FormKey;
            groundSlam = new[] { KarmaArtwork.Sprite(slamSheet, "Windup"), KarmaArtwork.Sprite(slamSheet, "Descent"),
                KarmaArtwork.Sprite(slamSheet, "Contact"), KarmaArtwork.Sprite(slamSheet, "Rebound") };
        }
        void GuardGuardianPose(string action, EnemyAttack attack, bool airborne, bool armored)
        {
            guardDamageOverride = false;
            guardBasicDrawingOffset = false;
            picture.color = Time.time < hurtUntil ? new Color(1, 0.45f, 0.45f) : pictureColor;
            transform.localRotation = Quaternion.identity;
            if (action == "Stunned" && guardStagger != null)
            {
                picture.sprite = guardStagger;
                picture.transform.localPosition = pictureHome;
                picture.transform.localScale = staggerScale;
                picture.transform.localRotation = Quaternion.identity;
                picture.color = new Color(pictureColor.r * 0.82f, pictureColor.g * 0.82f, pictureColor.b * 0.82f, pictureColor.a);
                if (GuardTrialShieldAway)
                {
                    guardDamageSprite = guardStagger; guardDamageScale = staggerScale; guardDamageOverride = true;
                    picture.sprite = guardTrialStun;
                    picture.transform.localScale = pictureScale;
                }
                CurrentPose = (GuardTrialShieldAway ? "GD05/ShieldAway/Stagger/" : "Stagger/") + heavyStrike.FormKey;
                guardianPreviousPosition = transform.position;
                return;
            }
            if (heavyStrike != null)
            {
                heavyStrike.ShieldAway = GuardTrialShieldAway;
                if (heavyStrike.Show(attack))
                {
                    guardDamageSprite = heavyStrike.DamageSprite;
                    guardDamageScale = heavyStrike.DamageScale; guardDamageOverride = true;
                    CurrentPose = (GuardTrialShieldAway ? "GD05/ShieldAway/" : "") + heavyStrike.CurrentPose;
                    return;
                }
            }
            if (attack == EnemyAttack.GD04 && ShowGroundSlam()) return;
            string pose = Time.time < hurtUntil ? "Hurt"
                : action == "Stunned" ? "Crouch"
                : action == "Recover" ? "Recover"
                : action == "Attack" ? attack == EnemyAttack.GD02 ? "ShieldBash" : (attack == EnemyAttack.GroundStrike || attack == EnemyAttack.GD03) ? "Thrust" : "Windup"
                : DefaultGuardianPose(action, airborne, armored);
            if (action == "Recover" && Time.time >= hurtUntil)
            {
                // Attack recovery is not a hit reaction. Keep the original recovery damage silhouette.
                guardDamageSprite = poses["Recover"];
                guardDamageScale = pictureScale;
                guardDamageOverride = true;
                pose = armored ? "Guard" : "Idle";
            }
            if (action == "Approach" && Time.time >= hurtUntil
                && (transform.position - guardianPreviousPosition).sqrMagnitude > 0f
                && poses.ContainsKey("Move"))
            {
                guardDamageSprite = guardianAppearance != null && pose == "Guard" ? guardianAppearance : poses[pose];
                guardDamageScale = pictureScale * (guardDamageSprite == guardianAppearance ? appearanceScale : 1);
                guardDamageOverride = true;
                pose = "Move";
            }
            ApplyGuardianPose(pose);
            if (GuardTrialShieldAway)
            {
                if (!guardDamageOverride)
                {
                    guardDamageSprite = picture.sprite;
                    guardDamageScale = picture.transform.localScale;
                    guardDamageOverride = true;
                }
                picture.sprite = pose == "Hurt" ? guardThrownHurt : pose == "Move" ? guardTrialMove : guardTrialIdle;
                picture.transform.localScale = pictureScale;
                CurrentPose = "GD05/ShieldAway/" + pose;
                if (picture.sprite == guardTrialIdle) ShowStandingArt(true);
            }
            if (attack == EnemyAttack.GD03 && guardThrownShield != null && guardThrownShield.gameObject.activeInHierarchy)
            {
                var replacement = pose == "Hurt" ? guardThrownHurt : guardThrownRelease;
                if (replacement == null)
                    throw new System.InvalidOperationException("GD03 빈손 자세가 없습니다: " + heavyStrike.FormKey + "/" + pose);
                // Only the shield arm extends. Keep the old Thrust/Hurt damage silhouette independently.
                guardDamageSprite = poses[pose];
                guardDamageScale = pictureScale;
                guardDamageOverride = true;
                guardFlightPose = pose == "Hurt" ? "Hurt" : "ShieldBash";
                picture.sprite = replacement;
                CurrentPose = "GD03/ShieldAway/" + heavyStrike.FormKey + "/" + guardFlightPose;
            }
        }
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
        public void PrepareHeavyStrike(float chargeSeconds = 0.6f) { heavyStrike.Prepare(chargeSeconds); HeavyBody(0); }
        public void HeatHeavyStrike() { heavyStrike.Heat(); HeavyBody(0); }
        public void SwingHeavyStrike() { heavyStrike.Swing(); HeavyBody(2); }
        void HeavyBody(int frame)
        {
            bool away = GuardTrialShieldAway;
            string form = away ? "WardFinal_NoShield" : motionForm;
            string motion = away ? "GD05Heavy" : "GD02";
            if (form == "Ward") frame = heavyStrike.BodyFrame;
            PlayBody(motion, form);
            motionStarted = Time.time - frame * KarmaBootstrap.Step;
            DrawMotion(form, motion, frame * KarmaBootstrap.Step);
            ApplyHeavyDrawing(true);
        }
        void ApplyHeavyDrawing(bool phaseChanged)
        {
            // DamageBounds includes the blade overlay. Retain the native playback drawing
            // for those bounds while displaying the drawing selected by the combat phase.
            var boundsDrawing = picture.sprite;
            int frame = heavyStrike.BodyFrame;
            var drawings = motionArt.Frames(displayForm, displayMotion);
            picture.sprite = displaySprite = drawings[frame];
            heavyStrike.AlignBody(frame, drawings, boundsDrawing, phaseChanged);
        }
        public void EndHeavyStrike() { if (heavyStrike != null) heavyStrike.Stop(); }
        void PresentWardFinalEndingDefeat(float elapsed)
        {
            var fall = motionArt.Frames(motionForm, "Death");
            if (deathAt >= 0f)
            {
                // The ending can start immediately or after ceremony spacing. Finish the
                // existing fall using its original clock and floor alignment in both cases.
                Pose(0f, false);
                if (Time.time - deathAt < fall.Length * KarmaBootstrap.Step) return;
                wardEndingPoseAt = elapsed;
                wardEndingFallColor = picture.color;
            }

            float poseElapsed = wardEndingPoseAt < 0f ? elapsed : elapsed - wardEndingPoseAt;
            PresentEndingDefeatDrawing(elapsed, poseElapsed);
            var grounded = fall[fall.Length - 1];
            var drawing = picture.sprite;
            // The ending artwork is laid out in Death_03 pixel space. Match its world scale
            // and pivot without changing the original FinalDefeat slices or import settings.
            picture.transform.localScale = pictureScale * (drawing.pixelsPerUnit / grounded.pixelsPerUnit);
            var pivotOffset = (drawing.pivot - grounded.pivot) / grounded.pixelsPerUnit;
            picture.transform.localPosition = pictureHome + Vector3.Scale(pivotOffset, pictureScale);
            if (wardEndingPoseAt >= 0f)
                picture.color = Color.Lerp(wardEndingFallColor, picture.color,
                    KarmaGame.EndingEase(0f, 0.3f, poseElapsed));
        }
        internal Bounds GuardDamageBounds(SpriteRenderer renderer)
        {
            var overlayDrawing = heavyStrike?.OverlayBoundsDrawing(renderer);
            if (overlayDrawing != null) return GuardHomeBounds(overlayDrawing.bounds, pictureScale);
            if (renderer == picture && !guardDamageOverride && heavyStrike != null &&
                renderer.sprite == heavyStrike.RegisteredBody && renderer.sprite == displaySprite)
                return GuardHomeBounds(displayDamage, pictureScale);
            if (renderer != picture || sheet != "Ward" || !guardDamageOverride || guardDamageSprite == null)
            {
                var bounds = DisplayDamageBounds(renderer);
                // Foot placement for the replacement drawing must not move the damage silhouette.
                if (renderer == picture && guardBasicDrawingOffset && renderer.sprite == displaySprite)
                    bounds.center -= renderer.transform.parent.TransformVector(renderer.transform.localPosition - pictureHome);
                return bounds;
            }
            // Both movement and attack recovery preserve the original unrotated damage silhouette.
            return GuardHomeBounds(KarmaBodyPoses.HitBounds(guardDamageSprite), guardDamageScale);
        }
        Bounds GuardHomeBounds(Bounds local, Vector3 localScale)
        {
            var root = picture.transform.parent;
            var scale = Vector3.Scale(root.lossyScale, localScale);
            var center = root.TransformPoint(pictureHome + Vector3.Scale(local.center, localScale));
            return new Bounds(center, Vector3.Scale(local.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))));
        }
        public void SetGroundSlamFrame(int frame)
        {
            if (frame == 0) groundSlamStarted = Time.time;
            groundSlamFrame = frame;
            if (frame >= 0 && ShowGroundSlam())
            {
                slamContact = picture.transform.TransformPoint(new Vector3(KarmaBodyPoses.HitBounds(picture.sprite).max.x * 0.96f, 0, 0));
                PlayBody(GroundSlamBodyDrawing(), motionForm);
            }
        }
        string GroundSlamBodyDrawing()
        {
            // Raise through 00–02, hold 03 for descent, and show 04 on the first eruption.
            // Combat releases the grounded follow-through (05) when the sequence ends.
            int drawing = groundSlamFrame == 0
                ? Mathf.Clamp(Mathf.FloorToInt((Time.time - groundSlamStarted) * KarmaBootstrap.FramesPerSecond), 0, 2)
                : groundSlamFrame + 2;
            return GuardBodyDrawing(motionForm, "GD04", drawing);
        }
        Vector2 slamContact;
        public Vector2 GroundSlamContact => slamContact;
        bool ShowGroundSlam()
        {
            if (groundSlam == null || groundSlamFrame < 0 || groundSlam[groundSlamFrame] == null) return false;
            picture.sprite = groundSlam[groundSlamFrame];
            picture.transform.localPosition = pictureHome;
            picture.transform.localScale = pictureScale;
            picture.transform.localRotation = Quaternion.identity;
            CurrentPose = "GD04/" + picture.sprite.name;
            return true;
        }
    }
}
