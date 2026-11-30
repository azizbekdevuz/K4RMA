using System;
using UnityEngine;

namespace KarmaPrototype
{
    // Animates the host-owned cue; HideStunCue still owns stun/interrupt/death cleanup.
    public sealed class KarmaRisingStunStars : MonoBehaviour
    {
        const int FrameCount = 24;
        const float FramesPerSecond = KarmaBootstrap.FramesPerSecond;
        const float CanvasHeightRatio = 160f / 250f;
        const float HeadGapRatio = 0.025f;
        readonly Sprite[] frames = new Sprite[FrameCount];
        KarmaGame game;
        SpriteRenderer picture, mark;
        float crouchTop;
        Func<Transform> getCue;
        Transform cue;
        float elapsed;
        int displayedFrame = -1;

        public void Initialize(KarmaGame director, SpriteRenderer body, Func<Transform> cueSource)
        {
            game = director;
            picture = body;
            getCue = cueSource;
            // Visible top of each Stun_01 drawing, measured from the bottom of its sprite rect.
            crouchTop = KarmaArtwork.GuardianFormName(game.Player.Essences.PersonalizationOrder) switch
            {
                "RiseWave" => 0.781f,
                "RiseWard" => 0.806f,
                "RiseFinal" => 0.741f,
                _ => 0.887f
            };
            for (int i = 0; i < FrameCount; i++)
            {
                frames[i] = KarmaArtwork.Sprite("RisingStunStars", "Frame" + (2 * i).ToString("00"));
                if (frames[i] == null)
                    throw new InvalidOperationException("상승베기 기절 별 프레임 누락: " + i);
            }
        }

        void LateUpdate()
        {
            Transform current = getCue != null ? getCue() : null;
            if (current == null || picture == null)
            {
                cue = null; mark = null; elapsed = 0; displayedFrame = -1;
                return;
            }
            if (current != cue)
            {
                cue = current;
                mark = cue.GetComponent<SpriteRenderer>();
                elapsed = 0; displayedFrame = -1;
                KarmaAudio.Play(KarmaSfxId.CombatBossSpinningStars, lifetimeOwner: cue);
            }
            else if (game != null && !game.Paused)
                elapsed = (elapsed + Time.deltaTime) % (FrameCount / FramesPerSecond);
            if (mark == null || picture.sprite == null) return;

            int frame = Mathf.FloorToInt(elapsed * FramesPerSecond) % FrameCount;
            if (frame != displayedFrame)
            {
                mark.sprite = frames[frame];
                displayedFrame = frame;
            }
            Sprite body = picture.sprite;
            float top = (body.rect.height * crouchTop - body.pivot.y) / body.pixelsPerUnit;
            Vector3 aboveBody = picture.transform.TransformPoint(Vector3.up * top);
            float height = picture.bounds.size.y;
            float fit = height * CanvasHeightRatio / Mathf.Max(0.01f, frames[0].bounds.size.y);
            // Across the orbit the lowest visible star reaches 30% of the way up its canvas.
            Sprite orbit = frames[0];
            float belowPivot = (orbit.pivot.y - orbit.rect.height * 0.30f) / orbit.pixelsPerUnit * fit;
            cue.position = aboveBody + Vector3.up * (belowPivot + height * HeadGapRatio);
            cue.localRotation = Quaternion.identity;
            // The cue is a direct child of the host, not the mirrored character artwork.
            Vector3 parentScale = transform.lossyScale;
            cue.localScale = new Vector3(fit / Mathf.Max(0.01f, Mathf.Abs(parentScale.x)),
                fit / Mathf.Max(0.01f, Mathf.Abs(parentScale.y)), 1);
        }
    }
}
