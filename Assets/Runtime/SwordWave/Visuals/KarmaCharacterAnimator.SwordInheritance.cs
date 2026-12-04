using System;
using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaCharacterAnimator
    {
        Action<float, float>[] swordMasteryCasts;
        Essence masterySkill;
        float masteryProgress;
        Vector2? basicPreviewOrigin;
        float? plantedPreviewX;
        Vector2 basicPreviewDirection, basicPreviewBladeOffset;
        SpriteRenderer rehearsalBlade;
        SpriteRenderer[] swordRainHints;
        SpriteRenderer inspectionMark;
        KarmaGuardianGrowth inspectionGrowth;
        float inspectionStarted;
        Sprite mountedPose, revivalPose;
        KarmaSwordBasicArt learnerArt;
        KarmaSwordGrowthSteel.Mount mount;
        Vector2 mountCell;
        bool hasMount;
        float revivalSole;
        System.Collections.Generic.Dictionary<Sprite, Sprite> openingSwords, wardRevival;
        SpriteRenderer openingReveal;
        Sprite lastStandingSource, lastStandingResult;

        // Lowest boot/knee contact in the two 768-pixel cells of each revival motion.
        static readonly int[,] RevivalSoles = {
            {666,666,674,680,686,686,718,715}, {649,649,647,642,670,672,703,705},
            {634,638,693,696,700,697,707,709}, {629,626,645,643,657,657,702,702}
        };

        internal void RegisterSwordInheritanceArt(KarmaGuardianGrowth growth)
        {
            if (growth.Stage == 1) EquipOpeningSword(growth.CurrentBeat);
            EquipSwordStandingFrame();
            if (growth.CurrentBeat == KarmaGuardianGrowth.Beat.Revive)
            {
                if (growth.Stage == 2 && motionForm == "WaveWard")
                {
                    wardRevival ??= SwordGrowthDrawings("SwordWave/Growth/WardRevival");
                    if (wardRevival.TryGetValue(picture.sprite, out var learner))
                    {
                        picture.sprite = displaySprite = learner;
                        picture.transform.localScale = pictureScale;
                        picture.transform.localPosition = pictureHome;
                        picture.color = pictureColor;
                        if (rehearsalBlade != null) rehearsalBlade.enabled = false;
                        return;
                    }
                }
                if (revivalPose != picture.sprite)
                {
                    revivalPose = picture.sprite;
                    string pose = revivalPose.name;
                    int col = pose switch {
                        "RevivePush_00" => 0, "RevivePush_01" => 1, "ReviveKneel_00" => 2, "ReviveKneel_01" => 3,
                        "ReviveRise_00" => 4, "ReviveRise_01" => 5, "ReviveStand_00" => 6, "ReviveStand_01" => 7, _ => -1
                    };
                    int row = previousMotionForm switch { "Neutral" => 0, "Wave" => 1, "WaveWard" => 2, "WaveRise" => 3, _ => -1 };
                    revivalSole = row < 0 || col < 0 ? -1 : RevivalSoles[row, col] / 768f;
                }
                if (revivalSole >= 0) PlantSwordGrowthSole(revivalSole);
            }

            if (growth.Stage != 2) return;
            if (growth.CurrentBeat == KarmaGuardianGrowth.Beat.Inspect && CurrentPose == "Growth/InspectWeapon")
            {
                displaySprite = picture.sprite;
                RegisterSwordAppearance();
                float height = displaySprite.rect.height * (1230f / 1333) / displaySprite.pixelsPerUnit;
                picture.transform.localScale = pictureScale * (SwordStandingHeight(previousMotionForm) / height);
                PlantSwordGrowthSole(1287f / 1333);
            }
            if (mountedPose != picture.sprite)
            {
                mountedPose = picture.sprite;
                hasMount = KarmaSwordGrowthSteel.TryMount(mountedPose.name, out mount, out mountCell);
            }
            if (rehearsalBlade != null) rehearsalBlade.enabled = hasMount && picture.enabled;
            if (!hasMount) return;
            if (rehearsalBlade == null)
            {
                learnerArt = KarmaArtResource.LoadDirect<KarmaSwordBasicArt>("SwordWave/Basic/Wave");
                rehearsalBlade = CreateShieldMantlePart(learnerArt.blade, picture.transform);
                rehearsalBlade.enabled = picture.enabled;
            }
            Vector2 ratio = mountedPose.rect.size / mountCell;
            Vector2 grip = ShieldLocalPoint(mountedPose, Vector2.Scale(mount.Grip, ratio));
            // The painted tip can bow away from the grip. Aim the replacement along
            // the handle through the centre of the guard, even when it meets the floor.
            Vector2 axis = mount.Pommel.HasValue ? mount.Grip - mount.Pommel.Value : mount.Point - mount.Grip;
            axis.y = -axis.y;
            var holder = picture.transform;
            Vector2 hilt = holder.TransformPoint(grip);
            Vector2 direction = ((Vector2)holder.TransformVector(axis)).normalized;
            float length = learnerArt.bladeLength * Mathf.Abs(pictureScale.x * transform.lossyScale.x);
            // The last fall drawings carry the sword close to the ground. Its reach stays
            // constant as the tip comes to rest beside the boot.
            float minY = Mathf.Clamp((holder.parent.TransformPoint(pictureHome).y - hilt.y) / length, -1, 0);
            if (!mount.Pommel.HasValue && direction.y < minY)
                direction = new Vector2(Mathf.Sign(direction.x) * Mathf.Sqrt(1 - minY * minY), minY);
            Vector2 local = holder.InverseTransformVector(direction);
            var blade = rehearsalBlade.transform;
            blade.localPosition = grip;
            blade.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg);
            blade.localScale = Vector3.one * (length * local.magnitude / learnerArt.blade.bounds.size.x);
            if (mount.Pommel.HasValue && direction.y < minY &&
                growth.CurrentBeat is KarmaGuardianGrowth.Beat.Stagger or KarmaGuardianGrowth.Beat.Falter or KarmaGuardianGrowth.Beat.Inspect)
                SettleSwordGrowthFall(growth.CurrentBeat == KarmaGuardianGrowth.Beat.Stagger, hilt + direction * length);
            rehearsalBlade.sortingLayerID = picture.sortingLayerID;
            rehearsalBlade.sortingOrder = picture.sortingOrder + 1;
            rehearsalBlade.sharedMaterial = picture.sharedMaterial;
            rehearsalBlade.color = picture.color;
            if (growth.CurrentBeat == KarmaGuardianGrowth.Beat.Inspect && CurrentPose == "Growth/InspectWeapon")
                PlaceSwordInspectionMark(growth);
        }

        static System.Collections.Generic.Dictionary<Sprite, Sprite> SwordGrowthDrawings(string key)
        {
            var pairs = KarmaArtResource.Frames(key);
            var drawings = new System.Collections.Generic.Dictionary<Sprite, Sprite>(pairs.Length / 2);
            for (int i = 0; i < pairs.Length; i += 2) drawings.Add(pairs[i], pairs[i + 1]);
            return drawings;
        }

        void EquipOpeningSword(KarmaGuardianGrowth.Beat beat)
        {
            openingSwords ??= SwordGrowthDrawings("SwordWave/Growth/Opening");
            if (picture.sprite != null && openingSwords.TryGetValue(picture.sprite, out var equipped))
                picture.sprite = displaySprite = equipped;
            if (beat != KarmaGuardianGrowth.Beat.Remember) return;
            if (openingReveal == null)
            {
                var incoming = picture.transform.Find("First inherited form");
                if (incoming != null) openingReveal = incoming.GetComponent<SpriteRenderer>();
            }
            if (openingReveal != null && openingReveal.sprite == stageIdle)
                openingReveal.sprite = MatchingSwordStanding(stageIdle);
        }

        internal void EquipSwordStandingFrame()
        {
            var drawn = picture.sprite;
            var equipped = MatchingSwordStanding(drawn);
            if (drawn != equipped) picture.sprite = displaySprite = equipped;
        }

        Sprite MatchingSwordStanding(Sprite sprite)
        {
            if (sprite == null) return null;
            if (sprite == lastStandingSource || sprite == lastStandingResult) return lastStandingResult;
            lastStandingSource = lastStandingResult = sprite;
            string form = sprite.name switch {
                "Wave_Idle" => "Wave", "WaveRise_Idle" => "WaveRise", "WaveWard_Idle" => "WaveWard",
                "WaveFinal_Idle" => "WaveFinal", _ => null
            };
            if (form != null)
            {
                var pair = KarmaArtResource.Frames("SwordWave/Growth/" + form + "Standing");
                if (pair.Length >= 2 && sprite == pair[0]) lastStandingResult = pair[1];
            }
            return lastStandingResult;
        }

        void SettleSwordGrowthFall(bool stumble, Vector2 tip)
        {
            var frames = motionArt.Frames(previousMotionForm, stumble ? "GrowthStumble" : "GrowthFalter");
            int frame = Array.IndexOf(frames, mountedPose);
            if (frame < 0) return;
            var feet = (stumble ? StumbleContacts : FalterContacts)[frame];
            var drawing = picture.transform;
            Vector2 a = ShieldLocalPoint(mountedPose, new Vector2(feet.x, feet.y));
            Vector2 b = ShieldLocalPoint(mountedPose, new Vector2(feet.z, feet.w));
            Vector2 worldA = drawing.TransformPoint(a), worldB = drawing.TransformPoint(b);
            bool useA = Mathf.Abs(worldA.x - tip.x) > Mathf.Abs(worldB.x - tip.x);
            Vector2 support = useA ? worldA : worldB;
            // Keep the grip and steel rigid. Let the falling pose settle about its
            // supporting foot until the tip also touches the stage.
            Vector2 span = tip - support;
            float angle = Vector2.SignedAngle(span, Vector2.right * Mathf.Sign(span.x));
            float handedness = Mathf.Sign(drawing.parent.lossyScale.x * drawing.parent.lossyScale.y);
            drawing.localRotation *= Quaternion.Euler(0, 0, angle * handedness);
            Vector2 rotatedSupport = drawing.TransformPoint(useA ? a : b);
            float floor = drawing.parent.TransformPoint(pictureHome).y;
            drawing.position += new Vector3(support.x - rotatedSupport.x,
                floor - Mathf.Min(drawing.TransformPoint(a).y, drawing.TransformPoint(b).y), 0);
        }

        void PlaceSwordInspectionMark(KarmaGuardianGrowth growth)
        {
            if (inspectionGrowth != growth)
            {
                inspectionGrowth = growth;
                inspectionStarted = growth.Age;
                inspectionMark = growth.transform.Find("Power gathered into own weapon").GetComponent<SpriteRenderer>();
            }
            if (!inspectionMark.enabled) return;
            float gather = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.3f, 1.8f, growth.Age - inspectionStarted));
            float along = Mathf.Lerp(.72f, .28f, gather) * rehearsalBlade.sprite.bounds.size.x;
            Vector3 point = rehearsalBlade.transform.TransformPoint(Vector3.right * along);
            // Centre the bright nucleus of Core, including its transparent padding and asymmetric swirl.
            var mark = inspectionMark.sprite;
            Vector2 nucleus = ShieldLocalPoint(mark, Vector2.Scale(mark.rect.size, new Vector2(99f / 188, 144f / 253)));
            inspectionMark.transform.position = point - inspectionMark.transform.TransformVector(nucleus);
        }

        void PlantSwordGrowthSole(float fromTop)
        {
            var sprite = picture.sprite;
            float sole = (sprite.rect.height * (1 - fromTop) - sprite.pivot.y) / sprite.pixelsPerUnit;
            picture.transform.localPosition = pictureHome - Vector3.up * (sole * picture.transform.localScale.y);
        }

        internal void BindSwordMasteryCast(Essence skill, SpriteRenderer cue, Func<SpriteRenderer, float, float, KarmaSfxId?> cast)
        {
            swordMasteryCasts ??= new Action<float, float>[3];
            swordMasteryCasts[(int)skill] = (seconds, facing) => cast(cue, seconds, facing);
        }

        internal void SampleSwordMastery(KarmaGuardianGrowth.Beat beat, Essence skill, float progress, int attempt, Sprite fallen)
        {
            masterySkill = skill;
            masteryProgress = progress;
        }

        internal Action<SpriteRenderer> PrepareSwordRainHints()
        {
            var hints = new SpriteRenderer[3];
            int next = 0;
            return cue =>
            {
                KarmaSW05VFX.ApplySwordArtwork(cue);
                hints[next++] = cue;
                swordRainHints = hints;
            };
        }

        internal void HoldSwordGrowthIdle()
        {
            ShowSwordBasicDrawing(-1, 0);
            picture.transform.localPosition = pictureHome;
        }

        // Supporting soles in the final form's combat rig order, measured from
        // the top of the source cell. The lead foot can lift during the swing.
        static readonly int[] MasteryShotSoles = { 453, 451, 449, 446, 449, 446 };
        static readonly int[] MasteryGroundSoles = { 361, 361, 360, 357, 358, 358, 361, 360, 360 };

        void FitSwordMasteryStance(Sprite standing, float standingFraction, float soleFromTop, float? footCenterX = null)
        {
            var idle = swordBasicArt.idle;
            var drawing = picture.transform;
            // Compare the helmet crest to the planted boot on each clip's most
            // extended stance. Keep this uniform scale even when the knees bend.
            float idleHeight = idle.rect.height * (1145f / 1175) / idle.pixelsPerUnit;
            float clipHeight = standing.rect.height * standingFraction / standing.pixelsPerUnit;
            float scale = idleHeight / clipHeight;
            drawing.localScale = new Vector3(pictureScale.x * scale, pictureScale.y * scale, pictureScale.z);
            AlignSwordMasterySole(soleFromTop, footCenterX);
        }

        void AlignSwordMasterySole(float soleFromTop, float? footCenterX = null)
        {
            var idle = swordBasicArt.idle;
            var sprite = picture.sprite;
            var drawing = picture.transform;
            Vector2 rest = ShieldLocalPoint(idle, Vector2.Scale(idle.rect.size, new Vector2(884f / 1339, 1158f / 1175)));
            Vector2 sole = ShieldLocalPoint(sprite, Vector2.Scale(sprite.rect.size, new Vector2(footCenterX ?? 0, soleFromTop)));
            Vector2 offset = Vector2.Scale(rest, pictureScale) - Vector2.Scale(sole, drawing.localScale);
            // Footwork sprites already encode their horizontal step in the pivot.
            drawing.localPosition = pictureHome + new Vector3(footCenterX.HasValue ? offset.x : 0, offset.y, 0);
        }

        // The growth director supplies the learned order and normalized stroke.
        internal void DrawSwordMastery(KarmaGuardianGrowth.Beat beat)
        {
            if (!growthActive || beat == KarmaGuardianGrowth.Beat.Revive) return;
            if (beat == KarmaGuardianGrowth.Beat.Combine && masteryProgress < 1)
            {
                swordMasteryCasts[(int)masterySkill](masteryProgress, Mathf.Sign(transform.lossyScale.x));
                return;
            }
            if (beat == KarmaGuardianGrowth.Beat.Foreshadow)
            {
                // The low sword command has the final idle's belt and planted legs. Register
                // the midpoint between the boots in each drawing before the swords appear.
                var command = swordRainFrames[0];
                picture.sprite = displaySprite = command;
                RegisterSwordAppearance();
                FitSwordMasteryStance(command, 369f / 512, 440f / 512, 327f / 512);
                float fade = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.84f, 1, masteryProgress));
                for (int i = 0; i < swordRainHints.Length; i++)
                {
                    var cue = swordRainHints[i];
                    float start = .18f * i;
                    float formed = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, start + .40f, masteryProgress));
                    Vector3 position = cue.transform.position;
                    position.y = transform.position.y + 4.6f + formed;
                    cue.transform.position = position;
                    cue.color = new Color(1, 1, 1, .8f * formed * fade);
                    cue.enabled = cue.color.a > .001f;
                }
                return;
            }
            HoldSwordGrowthIdle();
        }

        void ShowInheritanceShotFrame(int frame)
        {
            if (frame < 0) { HoldSwordGrowthIdle(); return; }
            ShowSwordVolleyFrame(frame);
            if (motionForm == "WaveFinal") AlignSwordMasterySole(MasteryShotSoles[frame] / 512f);
            else picture.transform.localPosition = pictureHome;
        }

        internal KarmaSfxId? PresentInheritedSwordShot(SpriteRenderer cue, float seconds, float facing,
            Vector2 footprint, float speed, Vector2 target)
        {
            GrowthPose("Windup", false, Vector2.zero);
            int tick = Mathf.FloorToInt(seconds * KarmaBootstrap.FramesPerSecond + 0.001f);
            const int releaseTick = 5;
            int flightTick = tick - releaseTick;
            if (flightTick < 0)
            {
                basicPreviewOrigin = null;
                ShowInheritanceShotFrame(VolleyPreparationFrame(tick * KarmaBootstrap.Step));
                cue.enabled = false;
                return null;
            }
            if (!basicPreviewOrigin.HasValue)
            {
                ShowInheritanceShotFrame(1);
                var origin = KarmaSwordWaveAnimation.BasicLaunchOrigin(sw02Owner, sw02Owner.Position, facing);
                basicPreviewOrigin = origin;
                basicPreviewBladeOffset = KarmaSwordWaveAnimation.BladePoints(picture, out _, out var bend, out var tip)
                    ? Vector2.Lerp(bend, tip, 0.45f) - origin : Vector2.zero;
                // The hidden player's side can differ from the side the guardian faced when it fell.
                var aim = target - origin;
                aim.x = facing * Mathf.Max(footprint.x, Mathf.Abs(aim.x));
                basicPreviewDirection = aim.normalized;
            }
            ShowInheritanceShotFrame(VolleyReleaseFrame(flightTick));
            float travel = speed * Mathf.Max(0, seconds - releaseTick * KarmaBootstrap.Step);
            float joinDistance = Mathf.Max(speed * KarmaBootstrap.Step, 2.1f * basicPreviewBladeOffset.magnitude);
            float remaining = 1 - Mathf.Clamp01(travel / joinDistance);
            Vector2 position = basicPreviewOrigin.Value + basicPreviewDirection * travel + basicPreviewBladeOffset * (remaining * remaining);
            cue.transform.position = position;
            cue.transform.rotation = Quaternion.Euler(0, 0, KarmaSwordWaveAnimation.BasicFlightAngle(basicPreviewDirection));
            cue.sprite = KarmaSwordWaveAnimation.VolleyFlightDrawing(flightTick);
            cue.flipX = facing < 0;
            cue.color = KarmaSwordAttackPolish.WaveTint;
            KarmaSwordWaveAnimation.FitLightFlight(cue, footprint);
            cue.enabled = position.x >= KarmaStage.ArenaLeft && position.x <= KarmaStage.ArenaRight;
            return KarmaSfxId.SwWaveLaunch;
        }

        internal KarmaSfxId? PresentInheritedGroundStrike(SpriteRenderer cue, float seconds, float facing, float windup, float active)
        {
            bool final = motionForm == "WaveFinal";
            int tick = Mathf.FloorToInt(seconds * KarmaBootstrap.FramesPerSecond + 0.001f);
            float releaseAge = seconds - windup;
            int frame;
            if (final)
                frame = releaseAge < 0 ? GroundWindupDrawing(seconds, windup) : GroundRecoveryDrawing(SwordFrameTime(releaseAge));
            else
            {
                GrowthPose("Idle", false, Vector2.zero);
                frame = tick < 2 ? tick : tick < 5 ? tick + 4 : tick < 8 ? 2 : tick == 8 ? 3 : tick < 15 ? 4 : 5;
            }
            ShowSwordGroundDrawing(frame);
            if (final) FitSwordMasteryStance(swordGroundArt.poses[0], 313f / 391, MasteryGroundSoles[frame] / 391f);
            // The first visible energy belongs to the planted drawing, in either inheritance.
            cue.enabled = final ? releaseAge >= 0 && releaseAge < active + KarmaSwordScarRise.BladeFadeSeconds : tick >= 9;
            if (!cue.enabled) { plantedPreviewX = null; return null; }
            // Give the rising blade its own footprint in front of the planted steel.
            const float height = 6;
            float visible = final ? KarmaSwordScarRise.VisualRiseHeight(releaseAge, height)
                - KarmaSwordScarRise.RetractionDistance(Mathf.Max(0, releaseAge - active), height)
                : height * Mathf.Clamp01((seconds - 8 * KarmaBootstrap.Step) / (4 * KarmaBootstrap.Step));
            var sprite = cue.sprite;
            var size = KarmaSwordScarRise.VisualSize(new Vector2(0, height));
            Vector2 scale = new Vector2(size.x / KarmaSwordScarRise.BladePixels.width, height / KarmaSwordScarRise.BladePixels.height);
            Vector2 floorOffset = Vector2.Scale(KarmaSwordScarRise.FloorPixel - sprite.pivot, scale);
            cue.transform.localScale = (Vector3)(scale * sprite.pixelsPerUnit) + Vector3.forward;
            cue.transform.rotation = Quaternion.identity;
            plantedPreviewX ??= SwordGroundTipX + facing * (size.x + .65f);
            cue.transform.position = new Vector2(plantedPreviewX.Value, visible - height) - floorOffset;
            cue.color = final ? Color.white : new Color(1, 1, 1, Mathf.Clamp01((1.55f - seconds) / KarmaBootstrap.Step));
            return KarmaSfxId.SwScarRise;
        }

        internal KarmaSfxId? PresentInheritedSwordWard(SpriteRenderer cue, float seconds, float facing, float windup, float duration)
        {
            GrowthPose("Guard", false, Vector2.zero);
            int tick = Mathf.FloorToInt(seconds * KarmaBootstrap.FramesPerSecond + 0.001f);
            bool final = motionForm == "WaveFinal";
            int released = final ? Mathf.FloorToInt((seconds - windup) * KarmaBootstrap.FramesPerSecond) : tick - ShieldSnapFrame;
            int frame = released >= 0 ? ShieldRecoveryFrame(released) : final ? ShieldWindupFrame(seconds, windup) : tick;
            ShowSwordShieldFrame(frame);
            if (final)
                FitSwordMasteryStance(shieldRaiseFrames[8], 365f / 448, 414f / 448);
            cue.enabled = released >= 0;
            if (!cue.enabled) return null;
            // The dome samples its formation origin on the snap, exactly as in SW04.
            var snap = shieldRaiseFrames[ShieldSnapFrame];
            cue.transform.position = picture.transform.TransformPoint(ShieldLocalPoint(snap, ShieldRimPixels[4, 2]));
            float end = final ? duration : 1.55f;
            cue.color = new Color(1, 1, 1, Mathf.Clamp01((end - seconds) / (2 * KarmaBootstrap.Step)));
            return KarmaSfxId.SwCrossingBlades;
        }
    }
}
