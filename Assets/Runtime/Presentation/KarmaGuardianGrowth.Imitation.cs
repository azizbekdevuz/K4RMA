using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaGuardianGrowth
    {
        void DrawFirstForm(float progress)
        {
            if (formReveal == null)
            {
                animator.GrowthPose("Recovery", true, Vector2.zero);
                formPicture = animator.GetComponentInChildren<SpriteRenderer>();
                var next = animator.GrowthSprite("Idle");
                Bounds area = formPicture.sprite.bounds;
                float height = area.size.y;
                area.Encapsulate(next.bounds);
                Vector2 grip = PoseAnchor(formPicture.sprite, new Vector2(0.59f, 0.50f));
                Vector2 oldFace = PoseAnchor(formPicture.sprite, new Vector2(0.393f, 0.878f));
                Vector2 newFace = PoseAnchor(next, techniques[0].FaceInIdle);
                Vector2 farthest = Vector2.Max(grip - (Vector2)area.min, (Vector2)area.max - grip);
                formMaterial = new Material(Resources.Load<Shader>("Shared/Rendering/KarmaInheritanceReveal"));
                formMaterial.SetVector("_Grip", new Vector4(grip.x, grip.y, height, farthest.magnitude));
                formMaterial.SetVector("_Faces", new Vector4(oldFace.x, oldFace.y, newFace.x, newFace.y));
                originalFormMaterial = formPicture.sharedMaterial;
                formPicture.sharedMaterial = formMaterial;

                formReveal = new GameObject("First inherited form").AddComponent<SpriteRenderer>();
                formReveal.transform.SetParent(formPicture.transform, false);
                formReveal.sprite = next;
                formReveal.color = formPicture.color;
                formReveal.flipX = formPicture.flipX; formReveal.flipY = formPicture.flipY;
                formReveal.sortingLayerID = formPicture.sortingLayerID;
                formReveal.sortingOrder = formPicture.sortingOrder + 1;
                formReveal.sharedMaterial = formMaterial;
                var layer = new MaterialPropertyBlock();
                layer.SetFloat("_Incoming", 1);
                formReveal.SetPropertyBlock(layer);
            }
            formMaterial.SetFloat("_FormAmount", progress);
        }

        void EndFirstForm()
        {
            if (formMaterial == null) return;
            if (formPicture != null) formPicture.sharedMaterial = originalFormMaterial;
            if (formReveal != null) { formReveal.enabled = false; Destroy(formReveal.gameObject); }
            Destroy(formMaterial);
            formMaterial = null; formReveal = null;
        }

        void DrawAttempt(float t)
        {
            int index = Mathf.Min(2, Mathf.FloorToInt((t - Observed) / AttemptSpan));
            CurrentAttempt = index + 1;
            float local = t - Observed - index * AttemptSpan;
            if (index == 0) ShowSource(1, 0.6f, 1 - Smooth(0.15f, 0.65f, local));
            if (local < AttemptReleaseEnd)
            {
                CurrentBeat = Beat.Imitate;
                animator.GrowthPose(techniques[1].Copy, true, Vector2.zero);
                if (order[0] == Essence.RisingSlash)
                    animator.ShowRisingCopyAttempt(order[1], local);
                else PresentStageBody(1, local / AttemptReleaseEnd);
                float action = Mathf.InverseLerp(0.3f, AttemptReleaseEnd, local);
                if (local >= 0.3f && CurrentAttempt != lastSoundedAttempt)
                {
                    lastSoundedAttempt = CurrentAttempt;
                    var cue = order[1] switch {
                        Essence.SwordWave => KarmaSfxId.SwWaveLaunch,
                        Essence.RisingSlash => KarmaSfxId.PlRisingSlash,
                        _ => KarmaSfxId.GdShieldActivate
                    };
                    KarmaAudio.Play(cue, lifetimeOwner: this, gainScale: 0.45f, playOnce: true);
                }
                DrawOriginal(guardian.Position, order[1], action * (0.32f + index * 0.16f),
                    Smooth(0.27f, 0.4f, local) * (1 - Smooth(0.8f, AttemptReleaseEnd, local)) * 0.8f);
                if (index == 2 && local > 0.8f) DrawFailedPieces(local - 0.8f);
            }
            else
            {
                CurrentBeat = Beat.Stagger;
                animator.GrowthStumble(techniques[1].Prepare, CurrentAttempt, local - AttemptReleaseEnd);
            }
        }

        void CreateFailedPieces()
        {
            var source = original.sprite;
            if (source == null) return;
            Rect rect = source.rect;
            for (int i = 0; i < 3; i++)
            {
                var part = new Rect(rect.x + rect.width * i / 3, rect.y, rect.width / 3, rect.height);
                pieceSprites[i] = Sprite.Create(source.texture, part, Vector2.one * 0.5f, source.pixelsPerUnit);
                pieceSprites[i].name = "Broken copy fragment " + i;
                failedPieces[i] = Layer(pieceSprites[i].name, pieceSprites[i], 11);
            }
        }
        void DrawFailedPieces(float elapsed)
        {
            float fall = Mathf.Clamp01(elapsed / 0.85f);
            for (int i = 0; i < 3; i++)
            {
                float side = i - 1;
                Vector2 point = guardian.Position + new Vector2(facing * (1.8f + side * (0.5f + fall)),
                    0.9f - fall * fall * 2.4f + Mathf.Sin(fall * Mathf.PI) * 0.3f);
                Display(failedPieces[i], point, new Vector2(1.4f, 3.3f) * (1 - fall * 0.4f),
                    side * fall * 60, facing, (1 - fall) * 0.85f, new Color(0.7f, 0.75f, 0.85f));
            }
        }
    }
}
