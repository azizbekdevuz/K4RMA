using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaCharacterAnimator
    {
        internal const string ShieldRaiseAction = "ShieldRaise";
        const int ShieldSnapFrame = 7;
        Sprite[] shieldRaiseFrames;
        Sprite[] guardImitation;
        int guardDrawing, guardAttempt;
        float guardAttemptStarted, guardLastFalter;
        LineRenderer shieldRim;
        SpriteRenderer shieldMantlePlate, shieldMantleCloth;
        int shieldRaiseFrame, shieldCounterStart, rimDrawing = -1;

        // Sword-side shoulder in each shared drawing (top-left pixels), and its rotation in degrees.
        static readonly Vector3[] ShieldShoulder = {
            new(210,151,0), new(222,177,-4), new(240,214,-9),
            new(223,192,-6), new(222,175,-3), new(209,159,2),
            new(207,150,3), new(203,149,0), new(199,144,0)
        };

        // Leading edge of the buckler, in top-left cell pixels, from the lift to the snap.
        static readonly Vector2[,] ShieldRimPixels = {
            { new(323,205), new(331,218), new(333,235), new(327,255), new(310,273) },
            { new(323,138), new(344,150), new(364,170), new(378,190), new(389,216) },
            { new(342,83),  new(367,97),  new(385,115), new(397,135), new(401,155) },
            { new(341,91),  new(364,103), new(388,125), new(400,145), new(407,170) },
            { new(372,105), new(384,120), new(395,145), new(401,175), new(398,208) }
        };

        // Crossguard, middle of the steel and tip on the two forms' shared sword silhouette.
        static readonly (Vector2 heel, Vector2 bend, Vector2 tip)[] ShieldBladePixels = {
            (new(195,287), new(298,315), new(403,336)),
            (new(193,300), new(296,332), new(399,358.5f)),
            (new(181,320), new(282,356), new(382,393)),
            (new(177.5f,302.5f), new(278,337), new(380,374.5f)),
            (new(179,293), new(283,326), new(385,354)),
            (new(178,283.5f), new(282,312.5f), new(386,335)),
            (new(180,280), new(285,307), new(389,327.5f)),
            (new(173,280), new(278,306.5f), new(382,327.5f)),
            (new(175,278), new(281,302), new(384,326))
        };

        internal bool SwordShieldBladePoints(SpriteRenderer renderer, out Vector2 heel, out Vector2 bend, out Vector2 tip)
        {
            heel = bend = tip = default;
            if (renderer != picture) return false;
            (Vector2 heel, Vector2 bend, Vector2 tip) steel;
            if (rehearsalBlade != null && rehearsalBlade.enabled && renderer.sprite == mountedPose)
            {
                heel = rehearsalBlade.transform.position;
                tip = rehearsalBlade.transform.TransformPoint(Vector3.right * rehearsalBlade.sprite.bounds.size.x);
                bend = (heel + tip) * 0.5f;
                return true;
            }
            if (shieldRaiseFrames != null && renderer.sprite == shieldRaiseFrames[shieldRaiseFrame])
                steel = ShieldBladePixels[shieldRaiseFrame];
            else return false;
            heel = renderer.transform.TransformPoint(ShieldLocalPoint(renderer.sprite, steel.heel));
            tip = renderer.transform.TransformPoint(ShieldLocalPoint(renderer.sprite, steel.tip));
            bend = Vector2.Lerp(heel, tip, 0.5f);
            return true;
        }

        void ConfigureSwordShieldRaise()
        {
            if (!SwordCarriesShield) return;
            shieldRaiseFrames = KarmaArtResource.Frames(motionForm == "WaveFinal"
                ? "SwordWave/WaveFinal/ShieldRaise" : "SwordWave/WaveWardShieldRaise");
            if (shieldRaiseFrames.Length != 9)
                throw new System.InvalidOperationException("Missing shield raise drawings for " + motionForm);
            if (motionForm == "WaveFinal")
            {
                var mantle = KarmaArtResource.Frames("SwordWave/WaveFinalShieldMantle");
                if (mantle.Length != 2)
                    throw new System.InvalidOperationException("Missing WaveFinal shield raise mantle");
                shieldMantlePlate = CreateShieldMantlePart(mantle[0], picture.transform);
                shieldMantleCloth = CreateShieldMantlePart(mantle[1], shieldMantlePlate.transform);
            }
            var rim = new GameObject("Shield raise rim");
            rim.transform.SetParent(picture.transform, false);
            shieldRim = rim.AddComponent<LineRenderer>();
            shieldRim.enabled = false;
            shieldRim.useWorldSpace = false;
            shieldRim.sharedMaterial = KarmaCombatVFX.GlowMaterial ?? KarmaVisuals.DefaultMaterial;
            shieldRim.positionCount = ShieldRimPixels.GetLength(1);
            shieldRim.numCornerVertices = 3;
            shieldRim.startWidth = 0.018f;
            shieldRim.endWidth = 0.004f;
            shieldRim.startColor = new Color(0.68f, 0.94f, 1f, 0.95f);
            shieldRim.endColor = new Color(0.12f, 0.65f, 1f, 0.25f);
        }

        internal void PrepareSwordShieldRaise(float warning)
        {
            PrepareSwordBody(shieldRaiseFrames != null ? ShieldRaiseAction : "Counter", warning);
        }

        internal void PrepareSwordCounter(float warning, int strike)
        {
            shieldCounterStart = shieldRaiseFrames != null && picture.sprite == shieldRaiseFrames[shieldRaiseFrame]
                ? shieldRaiseFrame : 0;
            PrepareSwordBody("Counter", warning, strike);
        }

        internal Vector2? ActivateSwordShieldRaise()
        {
            if (SwordBodyAction != ShieldRaiseAction) return null;
            ReleaseSwordBody(ShieldRaiseAction);
            if (picture.sprite != shieldRaiseFrames[ShieldSnapFrame]) return null;
            return picture.transform.TransformPoint(ShieldLocalPoint(picture.sprite, ShieldRimPixels[4, 2]));
        }

        void DrawSwordShieldRaise()
        {
            if (SwordBodyAction == "Counter")
            {
                if (SwordBodyReleased)
                {
                    // Snap on the actual launch, then lower the arm before the orbit gives the body back.
                    int beat = Mathf.RoundToInt(SwordReleaseAge * KarmaBootstrap.FramesPerSecond);
                    shieldRaiseFrame = beat == 0 ? ShieldSnapFrame : beat == 1 ? 4 : 0;
                }
                else
                {
                    int beat = Mathf.RoundToInt(SwordBodyAge * KarmaBootstrap.FramesPerSecond);
                    shieldRaiseFrame = (int)Mathf.MoveTowards(shieldCounterStart, ShieldSnapFrame - 1, beat);
                }
            }
            else if (SwordBodyReleased)
            {
                // Settle the standing brace during the existing recovery.
                int beat = Mathf.RoundToInt(SwordReleaseAge * KarmaBootstrap.FramesPerSecond);
                shieldRaiseFrame = ShieldRecoveryFrame(beat);
            }
            else
            {
                // Sample the lift at 12 FPS within the actual warning. The last two
                // poses belong to shield activation and recovery, even at a faster tempo.
                int lastBeat = Mathf.Max(1, Mathf.CeilToInt(SwordBodyDuration * KarmaBootstrap.FramesPerSecond) - 1);
                // A short warning can end between render frames. Sample its nearest
                // 12 FPS pose so the raised shield is visible before the actual snap.
                float sampleTime = lastBeat < ShieldSnapFrame ? Time.time - swordBodyAt : SwordBodyAge;
                int beat = Mathf.RoundToInt(sampleTime * KarmaBootstrap.FramesPerSecond);
                shieldRaiseFrame = Mathf.RoundToInt((ShieldSnapFrame - 1) * Mathf.Clamp01((float)beat / lastBeat));
            }
            ShowSwordShieldFrame(shieldRaiseFrame);
        }

        static int ShieldRecoveryFrame(int beat) => beat switch { 0 => ShieldSnapFrame, 1 => 8, 2 => 4, 3 => 3, 4 => 1, _ => 0 };

        void ShowSwordShieldFrame(int frame)
        {
            shieldRaiseFrame = frame;
            displayForm = motionForm;
            displayMotion = "SW04";
            picture.sprite = displaySprite = shieldRaiseFrames[shieldRaiseFrame];
            RegisterSwordAppearance();
        }

        // Contact points on the two boots (boot and knee on the collapsed drawing),
        // in top-left cell pixels. Either side can carry the weight during the lean.
        static readonly Vector4[] StumbleContacts = {
            new(360, 708, 650, 703), new(220, 708, 530, 688), new(310, 708, 656, 704)
        };
        static readonly Vector4[] FalterContacts = {
            new(325, 710, 620, 711), new(281, 709, 590, 708), new(265, 707, 405, 710)
        };

        Sprite[] GuardImitation => guardImitation ??= KarmaArtResource.Frames("SwordWave/WaveGuardImitation");
        static readonly Vector2[] FalterBladePixels = { new(186, 563), new(156, 572), new(164, 648) };
        int GuardRecoveryFrame(KarmaGuardianGrowth growth)
        {
            int tick = Mathf.FloorToInt((growth.Age - guardLastFalter) * KarmaBootstrap.FramesPerSecond);
            return tick < 8 ? 2 : tick < 15 ? 1 : -1;
        }

        internal Vector2 SwordGuardRecoveryAnchor(KarmaGuardianGrowth growth)
        {
            int frame = GuardRecoveryFrame(growth);
            if (frame < 0)
            {
                var standing = GuardImitation[0];
                KarmaSwordGrowthSteel.TryMount(standing.name, out var steel, out var cell);
                var grip = ShieldLocalPoint(standing, Vector2.Scale(steel.Grip, standing.rect.size / cell));
                return ((Vector2)pictureHome + Vector2.Scale(grip, pictureScale)) * KarmaSpace.GuardianArtScale;
            }
            var sprite = motionArt.Frames(previousMotionForm, "GrowthFalter")[frame];
            var contacts = FalterContacts[frame];
            Vector2 blade = ShieldLocalPoint(sprite, FalterBladePixels[frame]);
            blade.y = (Mathf.Max(contacts.y, contacts.w) - FalterBladePixels[frame].y) / sprite.pixelsPerUnit;
            return ((Vector2)pictureHome + Vector2.Scale(blade, pictureScale)) * KarmaSpace.GuardianArtScale;
        }

        internal void PresentSwordGuardInheritance(KarmaGuardianGrowth growth)
        {
            if (!growthActive || !SwordCarriesShield) return;
            var beat = growth.CurrentBeat;
            if (beat == KarmaGuardianGrowth.Beat.Ready)
            {
                ShowSwordBasicDrawing(-1, 0);
                picture.transform.localPosition = pictureHome;
                return;
            }
            if (growth.Stage != 2) return;
            switch (beat)
            {
                case KarmaGuardianGrowth.Beat.Observe:
                    guardAttempt = 0;
                    guardDrawing = 0;
                    break;
                case KarmaGuardianGrowth.Beat.Imitate:
                    if (guardAttempt != growth.CurrentAttempt)
                    {
                        guardAttempt = growth.CurrentAttempt;
                        guardAttemptStarted = growth.Age;
                    }
                    guardDrawing = growth.Age - guardAttemptStarted < 3 * KarmaBootstrap.Step ? 1 : 2;
                    break;
                case KarmaGuardianGrowth.Beat.Stagger:
                case KarmaGuardianGrowth.Beat.Falter:
                    guardLastFalter = growth.Age;
                    RegisterSwordGrowthFall(beat);
                    return;
                case KarmaGuardianGrowth.Beat.Inspect:
                    // Rise from the same collapsed drawing as the failed rising-slash rehearsal.
                    int recovery = GuardRecoveryFrame(growth);
                    GrowthPose("Idle", true, Vector2.zero);
                    if (recovery >= 0)
                    {
                        ShowGrowthMotion("GrowthFalter", true, recovery * KarmaBootstrap.Step);
                        RegisterSwordGrowthFall(KarmaGuardianGrowth.Beat.Falter);
                        return;
                    }
                    // The learner has stood back up. Both boots share this pose's
                    // ground pivot, with the lowered sword clear of the floor.
                    guardDrawing = 0;
                    break;
                default:
                    return;
            }
            picture.sprite = displaySprite = GuardImitation[guardDrawing];
            RegisterSwordAppearance();
            picture.transform.localPosition = pictureHome;
            picture.transform.localRotation = Quaternion.identity;
            picture.color = pictureColor;
        }

        static Vector2 ShieldLocalPoint(Sprite sprite, Vector2 pixel)
            => (new Vector2(pixel.x, sprite.rect.height - pixel.y) - sprite.pivot) / sprite.pixelsPerUnit;

        void RegisterSwordGrowthFall(KarmaGuardianGrowth.Beat beat)
        {
            bool stumble = beat == KarmaGuardianGrowth.Beat.Stagger;
            var frames = motionArt.Frames(previousMotionForm, stumble ? "GrowthStumble" : "GrowthFalter");
            int frame = System.Array.IndexOf(frames, picture.sprite);
            if (frame < 0) return;
            Vector4 contacts = (stumble ? StumbleContacts : FalterContacts)[frame];
            var drawing = picture.transform;
            float left = drawing.TransformPoint(ShieldLocalPoint(picture.sprite, new Vector2(contacts.x, contacts.y))).y;
            float right = drawing.TransformPoint(ShieldLocalPoint(picture.sprite, new Vector2(contacts.z, contacts.w))).y;
            float floor = drawing.parent.TransformPoint(pictureHome).y;
            drawing.position += Vector3.up * (floor - Mathf.Min(left, right));
        }

        SpriteRenderer CreateShieldMantlePart(Sprite sprite, Transform parent)
        {
            var part = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
            part.transform.SetParent(parent, false);
            part.sprite = sprite;
            part.sharedMaterial = picture.sharedMaterial;
            part.enabled = false;
            return part;
        }

        void HideSwordShieldRaise()
        {
            if (shieldRim != null) shieldRim.enabled = false;
            if (shieldMantlePlate == null) return;
            shieldMantlePlate.enabled = shieldMantleCloth.enabled = false;
        }

        void RegisterSwordShieldRaise()
        {
            if (shieldRim == null) return;
            bool visible = (growthActive || SwordBodyAction == ShieldRaiseAction || SwordBodyAction == "Counter") && picture.enabled && deathAt < 0
                && Time.time >= hurtUntil && picture.sprite == shieldRaiseFrames[shieldRaiseFrame];
            if (shieldMantlePlate != null)
            {
                shieldMantlePlate.enabled = shieldMantleCloth.enabled = visible;
                if (visible)
                {
                    var shoulder = ShieldShoulder[shieldRaiseFrame];
                    shieldMantlePlate.transform.localPosition = ShieldLocalPoint(picture.sprite, shoulder);
                    shieldMantlePlate.transform.localRotation = Quaternion.Euler(0, 0, shoulder.z);
                    shieldMantlePlate.color = shieldMantleCloth.color = picture.color;
                    shieldMantlePlate.sortingLayerID = shieldMantleCloth.sortingLayerID = picture.sortingLayerID;
                    shieldMantlePlate.sortingOrder = picture.sortingOrder + 1;
                    shieldMantleCloth.sortingOrder = picture.sortingOrder - 1;
                }
            }
            shieldRim.enabled = visible && (growthActive || SwordBodyAction == ShieldRaiseAction) && shieldRaiseFrame >= 3
                && shieldRaiseFrame <= ShieldSnapFrame && (!SwordBodyReleased || shieldRaiseFrame == ShieldSnapFrame);
            if (!shieldRim.enabled || rimDrawing == shieldRaiseFrame) return;
            rimDrawing = shieldRaiseFrame;
            shieldRim.sortingLayerID = picture.sortingLayerID;
            shieldRim.sortingOrder = picture.sortingOrder + 1;
            for (int i = 0; i < shieldRim.positionCount; i++)
                shieldRim.SetPosition(i, ShieldLocalPoint(picture.sprite, ShieldRimPixels[rimDrawing - 3, i]));
        }
    }
}
