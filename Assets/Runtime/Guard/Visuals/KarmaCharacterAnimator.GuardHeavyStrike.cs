using System.Collections.Generic;
using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaCharacterAnimator
    {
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
        internal Bounds GuardDamageBounds(SpriteRenderer renderer)
        {
            Bounds bounds = GuardPoseDamageBounds(renderer);
            if (guardDisplayScale == 1f || !renderer.transform.IsChildOf(picture.transform)) return bounds;
            // Undo only the final form's visual enlargement about its foot pivot.
            Vector3 foot = picture.transform.parent.TransformPoint(pictureHome);
            return new Bounds(foot + (bounds.center - foot) / guardDisplayScale, bounds.size / guardDisplayScale);
        }
        Bounds GuardPoseDamageBounds(SpriteRenderer renderer)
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
