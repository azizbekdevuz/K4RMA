using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaPlayer
    {
        bool hasGroundedForLanding, airborneSinceGrounded;

        void FixedUpdate()
        {
            if (game == null || game.Paused) return;
            if (game.Phase == RunPhase.Ending) { TickEndingMovement(); return; }
            if (!game.CanMove)
            {
                ResetLandingAudio();
                CancelAirSlash();
                if ((game.Phase == RunPhase.GuardianFallen && !ReadyForPersonalization)
                    || (game.Phase == RunPhase.PlayerFallen && !ReadyForDefeat))
                {
                    // Stop attacks and horizontal travel, but let an airborne finisher land.
                    body.gravityScale = game.Config.gravityScale;
                    body.linearVelocity = new Vector2(0, Mathf.Min(0, body.linearVelocity.y));
                    return;
                }
                if (game.Phase == RunPhase.GuardianFallen && separatingForCeremony)
                { UpdateCeremonySpacing(); return; }
                body.linearVelocity = Vector2.zero;
                body.gravityScale = 0;
                return;
            }
            bool grounded = Grounded();
            if (grounded && body.linearVelocity.y <= 0.1f)
            {
                if (!airSlashRunning)
                {
                    lastGrounded = Time.time;
                    techniques.Land();
                }
                if (airborneSinceGrounded) KarmaAudio.Play(KarmaSfxId.PlLand);
                hasGroundedForLanding = true;
                airborneSinceGrounded = false;
            }
            else if (!grounded && hasGroundedForLanding) airborneSinceGrounded = true;
            UpdateCrowdControl(grounded);
            if (ControlLocked)
            {
                body.gravityScale = game.Config.gravityScale;
                if (!KnockedAirborne && !KnockedBack) body.linearVelocity = new Vector2(0, body.linearVelocity.y);
                if (Position.y < KarmaSpace.Units(-8)) game.PlayerDied();
                return;
            }
            if (airSlashRunning)
            {
                DamageAirSlash();
                if (!game.IsCombat) { CancelAirSlash(); return; }
                AdvanceAirSlash();
            }
            else
            {
                if (airSlashHoverLeft > 0)
                {
                    airSlashHoverLeft = Mathf.Max(0, airSlashHoverLeft - Time.fixedDeltaTime);
                    body.gravityScale = airSlashHoverLeft > 0 ? 0 : game.Config.gravityScale;
                }
                else body.gravityScale = game.Config.gravityScale;
                bool jumpQueued = jumpBufferedUntil > Time.time && Time.time - lastGrounded < 0.1f;
                // Keep the last movement direction through takeoff and landing.
                if (game.DialogueLocksPlayerInput && grounded && body.linearVelocity.y <= 0.1f && !jumpQueued)
                    move = 0;
                float horizontal = move * game.Config.moveSpeed;
                if (airRecoveryLeft > 0)
                {
                    float weight = Mathf.Clamp01(airRecoveryLeft / Mathf.Max(0.02f, game.Config.Techniques.airSlashRecovery));
                    horizontal = Mathf.Lerp(horizontal, airSlashExitX, weight * weight
                        * game.Config.Techniques.airSlashMomentumReturn);
                    airRecoveryLeft = Mathf.Max(0, airRecoveryLeft - Time.fixedDeltaTime);
                }
                body.linearVelocity = new Vector2(horizontal, body.linearVelocity.y);
                if (jumpQueued)
                {
                    animator.BeginJumpVisual();
                    body.linearVelocity = new Vector2(body.linearVelocity.x, game.Config.jumpSpeed);
                    jumpBufferedUntil = 0;
                    lastGrounded = -10;
                }
            }
            Vector2 step = body.linearVelocity * Time.fixedDeltaTime;
            Vector2 allowed = LimitPlayerTravel(body.position, step);
            if (allowed != step) body.linearVelocity = allowed / Time.fixedDeltaTime;
            if (Position.y < KarmaSpace.Units(-8)) game.PlayerDied();
        }
        Vector2 LimitPlayerTravel(Vector2 from, Vector2 delta)
        {
            var camera = game.GameCamera;
            float halfHeight = camera.orthographicSize;
            Vector3 center = camera.transform.position;
            // The tutorial camera switches rooms after the player walks across the viewport edge.
            if (game.Tutorial?.Step != KarmaTutorialStep.Gate)
            {
                float halfWidth = halfHeight * camera.aspect;
                float left = Mathf.Max(KarmaStage.ArenaLeft, center.x - halfWidth) + KarmaSpace.PlayerHalfWidth;
                float right = Mathf.Min(KarmaStage.ArenaRight, center.x + halfWidth) - KarmaSpace.PlayerHalfWidth;
                // A moving camera may already have passed the player. Allow travel back into view.
                delta.x = Mathf.Clamp(delta.x, Mathf.Min(0, left - from.x), Mathf.Max(0, right - from.x));
            }
            float top = center.y + halfHeight - KarmaSpace.PlayerHalfHeight;
            delta.y = Mathf.Min(delta.y, Mathf.Max(0, top - from.y));
            return delta;
        }
        public bool ReadyForPersonalization => Grounded() && Mathf.Abs(body.linearVelocity.y) < 0.1f;
        internal bool ReadyToAdvanceTrainingDialogue => ReadyForPersonalization && !airSlashRunning
            && jumpBufferedUntil <= Time.time && !animator.PlayerActionPlaying;
        public bool ReadyForDefeat => ReadyForPersonalization || Position.y < KarmaSpace.Units(-8);
        public void BeginDefeat()
        {
            ClearStatus();
            move = 0; jumpBufferedUntil = 0; airSlashBufferedUntil = 0;
            guardUntil = invulnerableUntil = 0;
            body.linearVelocity = new Vector2(0, Mathf.Min(0, body.linearVelocity.y));
            art.gameObject.SetActive(true);
            animator.Die();
        }
        bool Grounded()
        {
            int count = Physics2D.OverlapBox(Position + Vector2.down * KarmaSpace.Units(0.81f),
                KarmaSpace.Units(new Vector2(0.58f, 0.12f)), 0, new ContactFilter2D { useTriggers = false }, groundHits);
            for (int i = 0; i < count; i++)
                if (groundHits[i].GetComponent<KarmaSurface>() != null) return true;
            return false;
        }
        void SuppressLandingAudioIfGrounded()
        {
            if (airborneSinceGrounded && Grounded()) ResetLandingAudio();
        }

        void ResetLandingAudio()
        {
            hasGroundedForLanding = false;
            airborneSinceGrounded = false;
        }

        public void ResetForRoom(Vector2 position, bool restoreHealth)
        {
            transform.position = position;
            body.position = position;
            body.linearVelocity = Vector2.zero;
            ResetLandingAudio();
            move = 0; jumpBufferedUntil = 0; lastGrounded = -10; nextSword = 0;
            separatingForCeremony = false; ceremonyMove = 0;
            invulnerableUntil = guardUntil = 0;
            CancelAirSlash();
            techniques.Reset();
            ClearStatus();
            Facing = 1; ParryCount = 0;
            Essences.ResetTemporaryState();
            animator.ResetNativePlayerForRoom();
            art.localScale = new Vector3(Facing, 1, 1);
            if (restoreHealth) Health = game.Config.playerHealth;
        }
    }
}
