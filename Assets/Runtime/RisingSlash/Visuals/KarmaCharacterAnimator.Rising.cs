using UnityEngine;
namespace KarmaPrototype
{
    public sealed partial class KarmaCharacterAnimator
    {
        // Per-tick indices preserve the contact and settled drawings of each source strip.
        static readonly int[][] RisingDrawings = {
            null, new[] { 0 }, new[] { 1 }, new[] { 0, 2 }, null, null,
            new[] { 0, 3, 5 }, new[] { 0, 2, 4, 6 }
        };
        const int BasicStrikeFrames = 6;
        const int BaseDescentFrames = 7;
        const int LandingFrames = 2;
        Sprite[] risingBasicStrike, risingDescent, risingPursuit, risingWave, risingCrossing;
        Sprite[] risingMotion;
        Sprite[] firstLeapContact;
        double risingMotionAt;
        double risingWaveWindupAt = double.PositiveInfinity;
        double risingDescentAt = -1, risingLandingAt = -1;
        double risingStrikeAt = -1;
        int finalStrikeCel;
        bool holdingPursuitApex;
        bool UsesArmoredDescent => motionForm == "RiseWard" || motionForm == "RiseFinal";

        internal bool RisingBarrierVisible { get; set; }

        void ShowFallenRisingGrowth()
        {
            // Combat seats this pose using the revival support point. The rehearsal
            // has its own picture transform and starts with the boss already prone.
            DrawMotion(previousMotionForm, "Death", 3 * KarmaBootstrap.Step);
            var fallen = KarmaBodyPoses.Get("@RisingSlash/Revival/Rise", "Revive00");
            if (KarmaBodyPoses.TryFloor(fallen, out float contact))
                picture.transform.localPosition -= Vector3.up * (contact * pictureScale.y);
        }

        internal void ShowRisingCopyAttempt(Essence skill, float elapsed)
        {
            // The untransformed guardian can swing its own blade or brace, but cannot yet finish the cast.
            if (elapsed < 0.3f) DrawMotion(previousMotionForm, "Windup", elapsed);
            else if (elapsed < 0.83f) DrawMotion(previousMotionForm,
                skill == Essence.SwordWave ? "UPBasic" : "Landing", elapsed - 0.3f);
            else DrawMotion(previousMotionForm, "Idle", 0);
        }

        void DrawRisingCastFrame(string motion, int frame, Vector2 offset)
        {
            GrowthPose(motion, false, offset);
            DrawMotion(motionForm, motion, frame * KarmaBootstrap.Step);
        }

        internal KarmaSfxId? PresentRisingLeap(SpriteRenderer effect, float elapsed, float facing)
            => PresentRisingLeap(effect, elapsed, facing, false);

        internal KarmaSfxId? PresentRisingWardLeap(SpriteRenderer effect, float elapsed, float facing)
        {
            if (motionForm != "RiseFinal")
            {
                return PresentRisingLeap(effect, elapsed, facing, true);
            }
            // The final chain has already jumped. Brace on the ground, then counter.
            int tick = Mathf.FloorToInt(elapsed * KarmaBootstrap.FramesPerSecond + 0.0001f);
            if (tick < 3) DrawRisingCastFrame("Windup", tick, Vector2.zero);
            else if (tick < 9) DrawRisingCastFrame("UPBasic", (tick - 3) / 2, Vector2.zero);
            else DrawRisingCastFrame("Idle", 0, Vector2.zero);
            effect.sprite = KarmaRisingArt.Get("Impact");
            float flash = Mathf.InverseLerp(3, 5, tick) * (1 - Mathf.InverseLerp(5, 9, tick));
            Vector2 contact = (Vector2)picture.transform.position + new Vector2(facing * 2.8f, 2.5f);
            KarmaGuardianGrowth.Display(effect, contact, new Vector2(3.2f, 2), 0, facing, flash * 0.55f, Color.white);
            return tick >= 4 ? KarmaSfxId.RsUp04Knockback : null;
        }

        KarmaSfxId? PresentRisingLeap(SpriteRenderer effect, float elapsed, float facing, bool ward)
        {
            int tick = Mathf.FloorToInt(elapsed * KarmaBootstrap.FramesPerSecond + 0.0001f);
            const int takeoff = 3, descent = 7;
            int contact = ward ? descent + 1 : descent + 3;
            int landing = ward ? contact + 2 : contact + 1;
            float height = tick < descent ? Mathf.InverseLerp(takeoff - 1, descent - 1, tick)
                : 1 - Mathf.InverseLerp(descent - 1, contact, tick);
            Vector2 offset = new Vector2(1.1f, 2.2f) * height;
            if (!ward && motionForm == "Rise" && tick >= contact && tick <= contact + 4)
            {
                // These three meshes keep the steel at idle length and plant the tip ahead of the boot.
                firstLeapContact ??= KarmaArtResource.Frames("RisingSlash/FirstLeapContact");
                GrowthPose(tick == contact ? "UP01" : "UP01Landing", false, offset);
                picture.sprite = displaySprite = firstLeapContact[Mathf.Min(tick - contact, 2)];
            }
            else if (tick < takeoff) DrawRisingCastFrame("Windup", tick, offset);
            else if (tick < descent) DrawRisingCastFrame("UP02", tick - takeoff, offset);
            else if (tick < landing)
                DrawRisingCastFrame(ward ? "UP04" : "UP01", tick - descent, offset);
            else if (tick <= contact + 4)
                DrawRisingCastFrame("UP01Landing", tick - landing, offset);
            else DrawRisingCastFrame("Idle", 0, Vector2.zero);

            Vector2 feet = picture.transform.position;
            if (tick < contact)
            {
                effect.sprite = KarmaRisingArt.Get(ward ? "Shield" : "Slash");
                Vector2 center = feet + new Vector2(ward ? 0 : facing * 1.9f, ward ? 3.7f : 3f);
                float opacity = ward ? 0.42f * Mathf.InverseLerp(0, takeoff, tick)
                    : tick >= takeoff ? 0.8f : 0;
                KarmaGuardianGrowth.Display(effect, center, ward ? Vector2.one * 8.5f : new Vector2(5, 4),
                    0, facing, opacity, Color.white);
            }
            else
            {
                float fade = Mathf.InverseLerp(contact, contact + 5, tick);
                effect.sprite = KarmaRisingArt.Get("Impact");
                KarmaGuardianGrowth.Display(effect, feet + Vector2.up * 0.8f, new Vector2(7, 3) * (1 + fade * 0.4f),
                    0, facing, 0.9f * (1 - fade), Color.white);
            }
            if (tick >= contact) return ward ? KarmaSfxId.RsUp04ShieldBurst : KarmaSfxId.RsUp01Landing;
            return tick >= takeoff ? KarmaSfxId.RsUp01Ascend : null;
        }

        internal KarmaSfxId? PresentRisingWave(SpriteRenderer effect, float elapsed, float facing)
        {
            int tick = Mathf.FloorToInt(elapsed * KarmaBootstrap.FramesPerSecond + 0.0001f);
            const int draw = 3, release = draw + 2;
            if (tick < draw) DrawRisingCastFrame("Windup", tick, Vector2.zero);
            else if (tick < release + 6) DrawRisingCastFrame("UP03", tick - draw, Vector2.zero);
            else DrawRisingCastFrame("Idle", 0, Vector2.zero);

            bool released = tick >= release;
            effect.sprite = KarmaRisingArt.Get(released ? "Wave" : "WaveEcho");
            Vector2 size = released ? new Vector2(7, 4.5f) : new Vector2(3, 2.5f);
            Vector2 center = (Vector2)picture.transform.position + new Vector2(facing * (1.6f + size.x * 0.5f), 2.4f);
            float opacity = released ? 0.9f * (1 - Mathf.InverseLerp(release + 2, release + 6, tick))
                : 0.4f * Mathf.InverseLerp(0, draw, tick);
            KarmaGuardianGrowth.Display(effect, center, size, 0, facing, opacity, Color.white);
            return released ? KarmaSfxId.RsUp03Wave : null;
        }

        internal void PresentRisingMasteryHint(SpriteRenderer glow, float elapsed)
        {
            int tick = Mathf.FloorToInt(elapsed * KarmaBootstrap.FramesPerSecond + 0.0001f);
            if (tick < 3)
            {
                DrawRisingCastFrame("Windup", tick, Vector2.zero);
                return;
            }
            if (tick >= 12)
            {
                DrawRisingCastFrame("Idle", 0, Vector2.zero);
                return;
            }
            // Keep the body opaque and reveal only a trace of the combat crossing's white light.
            int frame = (tick - 3) % 3;
            DrawRisingCastFrame("UP05_NoFX", frame, Vector2.zero);
            glow.transform.SetPositionAndRotation(picture.transform.position, picture.transform.rotation);
            Vector3 local = picture.transform.lossyScale;
            Vector3 parent = glow.transform.parent.lossyScale;
            glow.transform.localScale = new Vector3(local.x / parent.x, local.y / parent.y, 1);
            glow.sortingOrder = picture.sortingOrder + 1;
            glow.sharedMaterial = picture.sharedMaterial;
            glow.sprite = motionArt.Frames(motionForm, "UP05")[frame];
            glow.flipX = picture.flipX;
            var tint = picture.color;
            tint.a *= 0.28f * Mathf.Sin((tick - 2) * Mathf.PI / 10);
            glow.color = tint;
            glow.enabled = true;
        }

        string RisingBodyMotion(string action, EnemyAttack attack, bool moved)
        {
            if (risingLandingAt >= 0)
                return attack == EnemyAttack.UP01 || (attack == EnemyAttack.UP02 && motionForm == "RiseWave")
                    ? "UP01Landing" : "Landing";
            // UP02 hands off directly to UP01. Keep the last pursuit cel through
            // the lock-on, then play the existing descent from its own first cel.
            if (attack == EnemyAttack.UP02 && risingDescentAt >= 0 && action == "Attack")
                return "UP01";
            if (attack == EnemyAttack.GroundStrike && risingStrikeAt >= 0) return "UPBasic";
            if (action == "Attack" && attack == EnemyAttack.GroundStrike && CurrentPose == "Dash") return "Dash";
            if (attack == EnemyAttack.UP03 && action == "Attack" && risingMotion == null)
                return moved ? "Dash" : "Idle";
            if (risingMotion != null || action == "Attack") return attack == EnemyAttack.GroundStrike ? "UPBasic"
                : attack == EnemyAttack.UP05 && RisingBarrierVisible ? "UP05_NoFX" : attack.ToString();
            // UP03 releases its wave with both feet planted.
            if (action == "Recover") return attack == EnemyAttack.UP03 ||
                (attack == EnemyAttack.GroundStrike && motionForm == "RiseWave") ? "Idle" : "Landing";
            if (action == "Telegraph" && attack == EnemyAttack.UP03 && Time.timeAsDouble >= risingWaveWindupAt)
                return "UP03";
            if (action == "Telegraph") return attack == EnemyAttack.UP05 ? "UP05" : "Windup";
            return moved || CurrentPose == "Dash" ? "Dash" : "Idle";
        }
        internal void ConfigureRisingPresentation(string form)
        {
            // Base poses live in this boss's library; inherited bodies already supplied
            // their own poses and must keep those images.
            foreach (var sprite in KarmaArtwork.Sprites("Rise"))
                if (sprite != null && !poses.ContainsKey(sprite.name)) poses[sprite.name] = sprite;
            risingBasicStrike = form == "Rise"
                ? LoadRisingFrames("RiseBasicStrike", BasicStrikeFrames)
                : LoadRisingFrames(form + "Strike", form == "RiseWave" ? BasicStrikeFrames : 3);
            int dropFrames = form == "Rise" || form == "RiseWave" ? BaseDescentFrames : 3;
            risingDescent = LoadRisingFrames(form + "Descent", dropFrames + LandingFrames);
            if (form == "RiseFinal")
            {
                risingCrossing = LoadRisingFrames("RiseFinalCrossing", 3);
                risingPursuit = risingCrossing;
            }
            else risingPursuit = LoadRisingFrames(form + "Pursuit", 3);
            if (form == "RiseWave") risingWave = LoadRisingFrames("RiseWaveRelease", 3);
            else if (form == "RiseFinal") risingWave = LoadRisingFrames("RiseFinalWaveRelease", 3);
            guardianPose = RisingGuardianPose;
        }

        static Sprite[] LoadRisingFrames(string name, int count)
        {
            var frames = KarmaBodyPoses.All("@RisingSlash/Forms/" + name);
            if (frames.Length != count) return null;
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            return frames;
        }

        internal void StartRisingDescent(float duration)
        {
            if (risingDescent == null) return;
            holdingPursuitApex = false;
            risingLandingAt = -1;
            // Hold the first pose on long drops, then play the cut at its authored rate.
            float cutDuration = RisingDropFrameCount * KarmaBootstrap.Step * (UsesArmoredDescent ? 1f : 0.5f);
            risingDescentAt = Time.timeAsDouble + Mathf.Max(0, duration - cutDuration);
        }

        int RisingDropFrameCount => risingDescent.Length - LandingFrames;

        internal void LandRisingDescent()
        {
            if (risingDescentAt < 0) return;
            risingDescentAt = -1;
            risingLandingAt = Time.timeAsDouble;
            if (UsesArmoredDescent) DrawMotion(motionForm, "UP01Landing", 0);
        }

        internal void ClearRisingAttackFrames()
        {
            risingStrikeAt = risingDescentAt = risingLandingAt = -1;
            EndRisingMotion();
            holdingPursuitApex = false;
        }

        internal void StartRisingPursuit() => StartRisingMotion(risingPursuit);
        internal void PrepareRisingWave(float warning)
        {
            int leadFrames = motionForm == "RiseWave" || motionForm == "RiseFinal" ? 2 : 1;
            risingWaveWindupAt = Time.timeAsDouble + Mathf.Max(0, warning - leadFrames * KarmaBootstrap.Step);
        }
        internal void StartRisingWave()
        {
            StartRisingMotion(risingWave);
            // The pattern coroutine can release after the regular pose update.
            if (motionForm == "RiseFinal" && risingWave != null)
                DrawMotion(motionForm, "UP03", 2 * KarmaBootstrap.Step);
        }
        internal void StartRisingCrossing() => StartRisingMotion(risingCrossing);
        internal void EndRisingMotion()
        {
            holdingPursuitApex = risingMotion != null && risingMotion == risingPursuit;
            risingMotion = null;
            risingWaveWindupAt = double.PositiveInfinity;
        }

        bool PresentRisingAttackFrame(string action, EnemyAttack attack)
        {
            if (UsesArmoredDescent && risingDescentAt >= 0 && action == "Attack")
            {
                float elapsed = (float)(Time.timeAsDouble - risingDescentAt);
                if (motionForm == "RiseFinal" && elapsed < 0)
                    DrawMotion(motionForm, "UP02", 2 * KarmaBootstrap.Step); // Raised sword at the apex.
                else DrawMotion(motionForm, "UP01", elapsed);
                return true;
            }
            if (UsesArmoredDescent && risingLandingAt >= 0)
            {
                DrawMotion(motionForm, "UP01Landing", (float)(Time.timeAsDouble - risingLandingAt));
                return true;
            }
            if (motionForm == "RiseFinal" && attack == EnemyAttack.GroundStrike && risingStrikeAt >= 0)
            {
                int cel = action == "Recover" && Time.timeAsDouble - risingStrikeAt >= 2 * KarmaBootstrap.Step
                    ? 0 : finalStrikeCel;
                DrawMotion(motionForm, "UPBasic", cel * KarmaBootstrap.Step);
                return true;
            }
            if (attack == EnemyAttack.UP02 && holdingPursuitApex && action == "Telegraph")
            {
                DrawMotion(motionForm, "UP02", 2 * KarmaBootstrap.Step);
                return true;
            }
            if (attack == EnemyAttack.UP03 && motionForm == "RiseFinal")
            {
                double now = Time.timeAsDouble;
                if (risingMotion != null && risingMotion == risingWave)
                {
                    DrawMotion(motionForm, "UP03", 2 * KarmaBootstrap.Step + (float)(now - risingMotionAt));
                    return true;
                }
                if (action == "Telegraph" && now >= risingWaveWindupAt)
                {
                    // The live wave owns frame 02, even if the warning ends between ticks.
                    DrawMotion(motionForm, "UP03", Mathf.Min((float)(now - risingWaveWindupAt), KarmaBootstrap.Step));
                    return true;
                }
            }
            if (attack != EnemyAttack.UP05 || risingMotion == null || risingMotion != risingCrossing ||
                (action != "Telegraph" && action != "Attack"))
                return false;
            DrawMotion(motionForm, "UP05", (float)(Time.timeAsDouble - risingMotionAt), true);
            return true;
        }

        void StartRisingMotion(Sprite[] frames)
        {
            risingMotion = frames;
            risingMotionAt = Time.timeAsDouble;
        }

        static int RisingFrame(double start, int count)
        {
            int tick = (int)(System.Math.Max(0, Time.timeAsDouble - start) * KarmaBootstrap.FramesPerSecond);
            var drawings = RisingDrawings[count];
            return drawings[Mathf.Min(tick, drawings.Length - 1)];
        }

        internal void StartRisingBasicStrike()
        {
            if (risingBasicStrike == null) return;
            finalStrikeCel = risingStrikeAt < 0 ? 1 : 2;
            risingStrikeAt = Time.timeAsDouble;
            if (motionForm == "RiseFinal")
                DrawMotion(motionForm, "UPBasic", finalStrikeCel * KarmaBootstrap.Step);
        }

        internal void ClearRisingBasicStrike() => risingStrikeAt = -1;

        void RisingGuardianPose(string action, EnemyAttack attack, bool airborne, bool armored)
        {
            string pose = Time.time < hurtUntil ? "Hurt"
                : action == "Stunned" ? "Hurt"
                : action == "Recover" ? "Landing"
                : action == "Attack" ? airborne ? "AirSlash" : attack == EnemyAttack.UP01 || attack == EnemyAttack.UP03 ? "Rising" : "Slash"
                : DefaultGuardianPose(action, airborne, armored);
            if (pose == "Move") pose = "Dash";
            bool basic = attack == EnemyAttack.GroundStrike && !airborne;
            if (!basic || (pose != "Slash" && pose != "Landing")) ClearRisingBasicStrike();
            if (basic && risingBasicStrike != null && risingStrikeAt < 0 && pose == "Slash") pose = "Dash";

            if (pose == "Hurt")
            {
                ClearRisingAttackFrames();
            }
            else if (action != "Attack" && action != "Recover")
            {
                risingDescentAt = risingLandingAt = -1;
            }
            ApplyGuardianPose(pose);
            if (risingStrikeAt >= 0)
                picture.sprite = risingBasicStrike[RisingFrame(risingStrikeAt, risingBasicStrike.Length)];
            else if (risingDescentAt >= 0 && action == "Attack")
                picture.sprite = risingDescent[RisingFrame(risingDescentAt, RisingDropFrameCount)];
            else if (risingLandingAt >= 0)
                picture.sprite = risingDescent[RisingDropFrameCount + RisingFrame(risingLandingAt, LandingFrames)];
            else if (risingMotion != null)
                picture.sprite = risingMotion[RisingFrame(risingMotionAt, risingMotion.Length)];
        }
    }
}
