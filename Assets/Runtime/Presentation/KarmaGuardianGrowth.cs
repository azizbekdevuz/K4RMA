using System.Collections.Generic;
using UnityEngine;

namespace KarmaPrototype
{
    // A rehearsal of existing skills inside Transition. This component never
    // selects/executes an attack, changes progression, or creates a damage object.
    public sealed class KarmaGuardianGrowth : MonoBehaviour
    {
        public enum Motion { Sweep, Rise, Surround, Return, Slam, Dash }
        public struct Technique
        {
            public string Prepare, Release, Inspect, Copy;
            public string Realization;
            public Sprite Effect, Trail;
            public Motion Movement;
            public Vector2 Size;
            // Normalized eye position on the primary form's Idle illustration.
            public Vector2 FaceInIdle;
            public Technique(string prepare, string release, string inspect, Sprite effect, Motion movement, Vector2 size, string copy = null, string realization = null, Sprite trail = null)
            { Prepare = prepare; Release = release; Inspect = inspect; Effect = effect; Movement = movement; Size = size; Copy = copy ?? prepare; Realization = realization; Trail = trail; FaceInIdle = new Vector2(0.5f, 0.85f); }
        }
        public enum Beat { Revive, Observe, Imitate, Stagger, Falter, Inspect, Adapt, Combine, Foreshadow, Ready, Remember, Hesitate, TakeStance, Absorb }
        KarmaGame game;
        KarmaEnemy guardian;
        KarmaCharacterAnimator animator;
        Sprite inspectionPose;
        KarmaGuardianAfterimages afterimages;
        SpriteRenderer formPicture, formReveal;
        Material formMaterial, originalFormMaterial;
        SpriteRenderer inheritedHalo;
        Color haloColor;
        Technique ultimate;
        readonly SpriteRenderer[] ultimateHints = new SpriteRenderer[3];
        readonly SpriteRenderer[] demonstrations = new SpriteRenderer[3];
        readonly Technique[] techniques = new Technique[3];
        readonly Essence[] order = new Essence[3];
        readonly SpriteRenderer[] masteryMemories = new SpriteRenderer[3];
        float age, facing;
        bool recall, restored;
        public int Stage { get; private set; }
        public Beat CurrentBeat { get; private set; }
        public float Duration { get; private set; }
        public float Age => age;
        public int CurrentAttempt => 0;
        const float Revived = 1.2f;
        const float RevealStart = KarmaGuardianAfterimages.AbsorptionDuration + Revived;
        const float RevealEnd = RevealStart + 1.25f, FirstSignature = RevealEnd + 0.6f;
        const float ReflectionEnd = Revived + 1.6f, Adaptation = 1.55f;
        const float MasterStance = Revived + 0.35f, FirstStroke = MasterStance + 1.95f, StrokeLength = 1.05f;
        const float ChainEnd = FirstStroke + 3 * StrokeLength, HintStart = ChainEnd + 0.7f;
        const float HintEnd = HintStart + 2.25f, MasteryEnd = HintEnd + 1.05f;
        public string Caption => Stage == 3 ? age < FirstStroke ? "이번엔… 내가 먼저." : "이제 나만의 움직임이다…" : null;
        public float CaptionAlpha
        {
            get
            {
                if (Stage == 3)
                    return age < FirstStroke ? CaptionWindow(MasterStance + 0.1f, FirstStroke - 0.15f)
                        : CaptionWindow(HintStart + 0.7f, MasteryEnd - 0.1f);
                return 0;
            }
        }
        float CaptionWindow(float start, float end) => Smooth(start, start + 0.2f, age) * (1 - Smooth(end - 0.25f, end, age));
        public static float DurationFor(int count) => count == 1 ? FirstSignature + Adaptation + 0.55f : count == 2 ? ReflectionEnd : MasteryEnd;
        public Vector3 CameraFocus => new Vector3(guardian.Position.x + facing * 1.4f, 3.6f, -10);
        internal bool FramingAbsorption => afterimages != null && age < KarmaGuardianAfterimages.AbsorptionDuration + KarmaGuardianAfterimages.ImpactDuration;

        public static KarmaGuardianGrowth Play(KarmaGame game, KarmaEnemy guardian,
            KarmaCharacterAnimator animator, IReadOnlyList<Essence> inherited, Sprite fallen, string previousForm,
            SpriteRenderer shieldHalo = null, KarmaGuardianAfterimages afterimages = null)
        {
            var go = new GameObject("Guardian growth rehearsal"); go.transform.SetParent(game.World, false);
            var growth = go.AddComponent<KarmaGuardianGrowth>();
            growth.game = game; growth.guardian = guardian; growth.animator = animator;
            growth.Stage = inherited.Count; growth.Duration = DurationFor(inherited.Count);
            if (inherited.Count == 1)
            {
                growth.afterimages = afterimages;
                if (afterimages != null) afterimages.BeginAbsorption(go.transform);
                if (shieldHalo != null && shieldHalo.enabled && shieldHalo.gameObject.activeInHierarchy)
                {
                    growth.inheritedHalo = shieldHalo;
                    growth.haloColor = shieldHalo.color;
                }
            }
            if (growth.Stage == 2) growth.inspectionPose = guardian.GrowthReflection;
            growth.facing = guardian.GetComponentInChildren<SpriteRenderer>().transform.lossyScale.x < 0 ? -1 : 1;
            for (int i = 0; i < inherited.Count; i++)
            {
                growth.order[i] = inherited[i];
                growth.techniques[i] = guardian.GrowthTechnique(inherited[i]);
                growth.demonstrations[i] = growth.Layer("Reinterpreted technique " + inherited[i], growth.techniques[i].Effect, 12);
            }
            if (inherited.Count == 3)
            {
                growth.ultimate = guardian.UltimateForeshadow;
                for (int i = 0; i < growth.ultimateHints.Length; i++)
                    growth.ultimateHints[i] = growth.Layer("Unreleased ultimate preparation " + i,
                        i > 0 && growth.ultimate.Trail != null ? growth.ultimate.Trail : growth.ultimate.Effect, 8);
            }
            animator.BeginGrowth(fallen, previousForm);
            growth.Draw();
            return growth;
        }

        // A brief recall of the three learned stances at the REAL ultimate's
        // existing windup. It adds neither a fourth attack nor extra windup time.
        internal static void RecallMastery(KarmaGame game, KarmaEnemy guardian, KarmaCharacterAnimator animator)
        {
            if (game.Player.Essences.Count != 3) return;
            var go = new GameObject("Mastery stance recall"); go.transform.SetParent(guardian.transform, false);
            var growth = go.AddComponent<KarmaGuardianGrowth>();
            growth.game = game; growth.guardian = guardian; growth.animator = animator;
            growth.recall = true; growth.Duration = 0.5f;
            var inherited = game.Player.Essences.PersonalizationOrder;
            for (int i = 0; i < 3; i++)
            {
                growth.order[i] = inherited[i];
                var technique = guardian.GrowthTechnique(inherited[i]);
                growth.masteryMemories[i] = growth.Layer("Learned stance " + inherited[i], animator.GrowthSprite(technique.Release), 4);
            }
            growth.DrawRecall();
        }

        SpriteRenderer Layer(string name, Sprite sprite, int sorting)
        {
            var child = new GameObject(name); child.transform.SetParent(transform, false);
            var picture = child.AddComponent<SpriteRenderer>(); picture.sprite = sprite;
            picture.sortingOrder = sorting; KarmaVisuals.ApplyMaterial(picture); picture.enabled = false;
            return picture;
        }
        static float Smooth(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        static void Display(SpriteRenderer picture, Vector2 position, Vector2 size, float angle, float flip, float opacity, Color tint)
        {
            if (picture == null || picture.sprite == null) return;
            picture.enabled = opacity > 0.001f;
            picture.transform.position = position;
            picture.transform.rotation = Quaternion.Euler(0, 0, angle);
            float fit = Mathf.Min(size.x / picture.sprite.bounds.size.x, size.y / picture.sprite.bounds.size.y);
            picture.transform.localScale = new Vector3(fit * flip, fit, 1);
            tint.a = opacity; picture.color = tint;
        }
        void LateUpdate()
        {
            if (game == null || guardian == null || !guardian.Alive
                || (recall ? !guardian.PresentationActive || guardian.Stunned : !game.GuardianInheriting))
            { Finish(); return; }
            if (game.Paused || game.GameplayFrozen) return;
            age = Mathf.Min(Duration, age + Time.deltaTime);
            if (age >= Duration) { Finish(); return; }
            if (recall) DrawRecall(); else Draw();
        }
        void DrawRecall()
        {
            float t = age / Duration;
            for (int i = 0; i < 3; i++)
            {
                float side = i - 1;
                Vector2 point = guardian.Position + new Vector2(side * 2.6f * (1 - t), 1.7f + (i == 1 ? 1.8f : 0) * (1 - t));
                Display(masteryMemories[i], point, new Vector2(5, 6), 0, guardian.Facing,
                    Mathf.Sin(t * Mathf.PI) * 0.22f, KarmaPersonalizationVFX.TechniqueColor(game, order[i]));
            }
        }
        void Draw()
        {
            float t = Mathf.Floor(age * KarmaBootstrap.FramesPerSecond) * KarmaBootstrap.Step;
            foreach (var picture in demonstrations) if (picture != null) picture.enabled = false;
            foreach (var hint in ultimateHints) if (hint != null) hint.enabled = false;
            if (Stage == 1)
            {
                DrawFirstInheritance(t);
                return;
            }
            if (t < Revived)
            {
                CurrentBeat = Beat.Revive; animator.GrowthRevive(t / Revived); return;
            }
            if (Stage == 3)
            {
                DrawMastery(t);
                animator.ShowGrowthMotion("GrowthMastery", false, t - Revived);
                return;
            }
            CurrentBeat = Beat.Inspect;
            animator.GrowthPose("Idle", true, Vector2.zero);
            if (inspectionPose != null) animator.GrowthKeyPose(inspectionPose, "Growth/InspectWeapon", 0.95f);
            else animator.ShowGrowthMotion("GrowthInspect", true, t - Revived);
        }

        void DrawFirstInheritance(float t)
        {
            if (inheritedHalo != null)
            {
                var tint = haloColor;
                tint.a *= Smooth(RevealEnd, RevealEnd + 0.55f, t);
                inheritedHalo.color = tint;
            }
            if (afterimages != null) afterimages.DrawAbsorption(age, guardian.transform.position);
            if (t < KarmaGuardianAfterimages.AbsorptionDuration)
            {
                CurrentBeat = Beat.Absorb;
                animator.GrowthRevive(0);
            }
            else if (t < RevealStart)
            {
                CurrentBeat = Beat.Revive;
                animator.GrowthRevive(Mathf.InverseLerp(KarmaGuardianAfterimages.AbsorptionDuration, RevealStart, t));
            }
            else if (t < RevealEnd)
            {
                CurrentBeat = Beat.Remember;
                DrawFirstForm(Mathf.InverseLerp(RevealStart, RevealEnd, t));
            }
            else
            {
                EndFirstForm();
                float progress = (t - FirstSignature) / Adaptation;
                CurrentBeat = progress < 0 ? Beat.Remember : progress < 1 ? Beat.Adapt : Beat.Ready;
                if (progress < 0) animator.GrowthPose("Idle", false, Vector2.zero);
                else if (progress < 1) Adapt(0, progress);
                else animator.GrowthPose(techniques[0].Prepare, false, Vector2.zero);
            }
        }
        // Both original sprite meshes share the foot pivot. Keeping their mesh
        // outlines excludes neighbouring drawings that overlap the atlas slice rectangles.
        static Vector2 PoseAnchor(Sprite pose, Vector2 normalized) =>
            (Vector2.Scale(normalized, pose.rect.size) - pose.pivot) / pose.pixelsPerUnit;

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

        void Adapt(int index, float progress, string leadPose = null)
        {
            var technique = techniques[index];
            float launch = Smooth(0.18f, 0.75f, progress);
            float opacity = Smooth(0, 0.22f, progress) * (1 - Smooth(0.75f, 1, progress));
            Vector2 offset = Vector2.zero;
            Vector2 point = guardian.Position + new Vector2(facing * 2.2f, 1.1f);
            float angle = 0;
            switch (technique.Movement)
            {
                case Motion.Sweep: point.x += facing * launch * 3.6f; break;
                case Motion.Rise: point += new Vector2(facing * 2.5f, launch * 2 - 2.6f); break;
                case Motion.Surround: point = guardian.Position + Vector2.up * 1.3f; break;
                case Motion.Return: point.x += facing * Mathf.Sin(launch * Mathf.PI) * 4.5f; angle = -facing * launch * 360; break;
                case Motion.Slam: point += new Vector2(facing * launch * 3, -1.8f); break;
                case Motion.Dash:
                    offset = new Vector2(Mathf.Sin(launch * Mathf.PI) * 1.3f, Mathf.Sin(launch * Mathf.PI) * 1.1f);
                    point += new Vector2(facing * offset.x, offset.y); break;
            }
            animator.GrowthPose(progress < 0.25f ? leadPose ?? technique.Prepare : technique.Release, false, offset);
            if (Stage < 3) animator.ShowGrowthMotion("GrowthTechnique", false, progress * Adaptation);
            Display(demonstrations[index], point, technique.Size, angle, facing, opacity * 0.85f, Color.white);

        }
        void DrawMastery(float t)
        {
            CurrentBeat = Beat.Combine;
            if (t < FirstStroke)
            {
                CurrentBeat = Beat.TakeStance;
                animator.GrowthPose(t < MasterStance ? "Idle" : techniques[0].Copy, false, Vector2.zero);
                return;
            }
            if (t < ChainEnd)
            {
                float stroke = (t - FirstStroke) / StrokeLength;
                int i = Mathf.Min(2, Mathf.FloorToInt(stroke));
                // Each release becomes the windup of the next inherited skill.
                Adapt(i, stroke - i, i == 0 ? techniques[0].Copy : techniques[i - 1].Release);
                return;
            }
            if (t < HintStart)
            {
                animator.GrowthPose(techniques[2].Release, false, Vector2.zero);
                return;
            }
            if (t < HintEnd)
            {
                CurrentBeat = Beat.Foreshadow;
                DrawUltimateHint(Mathf.InverseLerp(HintStart, HintEnd, t));
                return;
            }
            CurrentBeat = Beat.Ready;
            animator.GrowthPose(ultimate.Release, false, Vector2.zero);
        }

        void DrawUltimateHint(float progress)
        {
            animator.GrowthPose(progress < 0.4f ? ultimate.Prepare : ultimate.Release, false, Vector2.zero);
            float fade = 1 - Smooth(0.8f, 1, progress);
            Vector2 center = guardian.Position + Vector2.up * 1.1f;
            if (ultimate.Movement == Motion.Rise)
            {
                for (int i = 0; i < ultimateHints.Length; i++)
                {
                    float form = Smooth(i * 0.12f, i * 0.12f + 0.25f, progress);
                    Vector2 point = center + new Vector2(facing * (i - 1) * 3, 3.5f + form);
                    Display(ultimateHints[i], point, ultimate.Size, 0, facing, form * fade * 0.8f, Color.white);
                }
                return;
            }
            float open = Smooth(0, 0.35f, progress);
            if (ultimate.Movement == Motion.Dash)
            {
                Display(ultimateHints[0], center, ultimate.Size, 0, facing, open * fade * 0.6f, Color.white);
                // Show the shield and two crossing paths, as in the actual dash windup.
                for (int i = 1; i <= 2; i++)
                {
                    float trace = Mathf.InverseLerp(i * 0.17f, i * 0.17f + 0.38f, progress);
                    float slope = i == 1 ? 1 : -1;
                    Vector2 path = center + new Vector2(facing * (1 + 4 * trace), slope * (trace - 0.5f) * 2.5f);
                    Display(ultimateHints[i], path, new Vector2(5, 3), facing * slope * 25, facing,
                        Mathf.Sin(trace * Mathf.PI) * fade * 0.72f, Color.white);
                }
                return;
            }
            center.y = 0.25f;
            Display(ultimateHints[0], center, ultimate.Size * Mathf.Lerp(0.3f, 1, open), 0, facing,
                open * fade * 0.8f, Color.white);
        }
        void Finish()
        {
            if (!restored && !recall && animator != null) animator.EndGrowth();
            restored = true; gameObject.SetActive(false); Destroy(gameObject);
        }
        void OnDisable()
        {
            if (inheritedHalo != null) inheritedHalo.color = haloColor;
            EndFirstForm();
            if (!restored && !recall && animator != null) animator.EndGrowth();
            restored = true;
        }
    }
}
