using UnityEngine;

namespace KarmaPrototype
{
    // Stage 1 uses the same mastery counts and choice as automatic personalization.
    public sealed class KarmaGuardianAfterimages : MonoBehaviour
    {
        const float RearSpacing = 2.65f, ShowcaseSpacing = 3.65f, FlashDuration = 0.32f;
        const float ShowcaseHeight = KarmaSpace.PlayerHalfHeight + 0.55f;
        const float MinOpacity = 0.15f, MaxOpacity = 0.76f;
        internal const float AbsorptionDuration = 0.92f, ImpactDuration = 0.32f;
        static readonly Color Tint = new Color(0.65f, 0.85f, 1);

        readonly SpriteRenderer[] poses = new SpriteRenderer[3];
        readonly SpriteRenderer[] glows = new SpriteRenderer[3];
        readonly float[] flashedAt = { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };
        KarmaGame game;
        KarmaEnemy guardian;
        KarmaEssences mastery;
        SpriteRenderer impact;
        Material poseMaterial;
        Vector3 playerScale;
        float showcaseAt;
        int facing;
        Essence? selected;
        bool absorbing;

        internal static KarmaGuardianAfterimages Attach(KarmaGame game, KarmaEnemy guardian)
        {
            var root = new GameObject("Guardian learning afterimages");
            root.transform.SetParent(guardian.transform, false);
            var effect = root.AddComponent<KarmaGuardianAfterimages>();
            effect.game = game;
            effect.guardian = guardian;
            effect.mastery = game.Player.Essences;
            var playerArt = game.Player.GetComponentInChildren<KarmaCharacterAnimator>();
            var scale = playerArt.GetComponentInChildren<SpriteRenderer>().transform.lossyScale;
            effect.playerScale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), 1);
            var shader = Resources.Load<Shader>("Shared/Rendering/KarmaGuardianAfterimage");
            if (shader != null) effect.poseMaterial = new Material(shader);
            for (int i = 0; i < effect.poses.Length; i++)
            {
                var skill = (Essence)i;
                // Use the sword wave's horizontal release and the final rising and guard poses.
                Sprite sprite = playerArt.GrowthSourceFrame(skill, skill == Essence.SwordWave ? 0.10f : 0.18f);
                effect.poses[i] = effect.Layer(skill.ToString(), sprite, 3);
                if (effect.poseMaterial != null) effect.poses[i].sharedMaterial = effect.poseMaterial;
                effect.glows[i] = effect.Layer(skill + " flash", sprite, 4, additive: true);
            }
            effect.impact = effect.Layer("Absorption flash", KarmaArtwork.Sprite("PersonalizationVFX", "Core"), 16, additive: true);
            return effect;
        }

        internal void Flash(Essence skill) => flashedAt[(int)skill] = Time.time;

        internal void Reveal(Essence winner)
        {
            selected = winner;
            facing = guardian.Facing;
            showcaseAt = Time.time;
            transform.SetParent(game.World, false);
            transform.position = game.Player.transform.position;
        }

        internal void BeginAbsorption(Transform parent)
        {
            absorbing = true;
            transform.SetParent(parent, false);
            transform.position = game.Player.transform.position;
            foreach (var pose in poses) pose.sortingOrder = 14;
            foreach (var glow in glows) glow.sortingOrder = 15;
            Hide();
        }

        void LateUpdate()
        {
            if (absorbing) return;
            if (game.Phase == RunPhase.Combat)
            {
                facing = guardian.Facing;
                for (int i = 0; i < poses.Length; i++)
                {
                    float opacity = Opacity(mastery.BattleUses((Essence)i));
                    var rear = new Vector3(-facing * (i + 1) * RearSpacing, -KarmaSpace.GuardianGroundY, 0);
                    DrawPose(i, rear, 1, opacity, FlashOpacity(i));
                }
            }
            else if (game.Phase == RunPhase.GuardianFallen && selected.HasValue)
            {
                transform.position = game.Player.transform.position;
                float t = Time.time - showcaseAt;
                float reveal = Smooth(0, 0.28f, t);
                float emphasis = Smooth(0.36f, 0.66f, t);
                float fade = 1 - Smooth(0.76f, 1.55f, t);
                for (int i = 0; i < poses.Length; i++)
                {
                    bool winner = i == (int)selected.Value;
                    float combatOpacity = Opacity(mastery.BattleUses((Essence)i));
                    float opacity = Mathf.Lerp(0.38f, 0.78f, combatOpacity / MaxOpacity);
                    float strength = winner ? Mathf.Lerp(opacity, 0.96f, emphasis) : opacity * fade;
                    DrawPose(i, ShowcaseSlot(i), 1, strength * reveal,
                        Mathf.Max(FlashOpacity(i), winner ? 0.34f * emphasis : 0));
                }
            }
            else Hide();
        }

        internal void DrawAbsorption(float age, Vector3 guardianPosition)
        {
            if (!selected.HasValue) return;
            int index = (int)selected.Value;
            float travel = Smooth(0.12f, AbsorptionDuration, age);
            Vector3 target = transform.InverseTransformPoint(guardianPosition) + Vector3.down * 0.75f;
            Vector3 p = Vector3.Lerp(ShowcaseSlot(index), target, travel);
            p.y += Mathf.Sin(travel * Mathf.PI) * 0.85f;
            float remaining = 1 - Smooth(0.72f, 1, travel);
            DrawPose(index, p, Mathf.Lerp(1, 0.12f, 1 - remaining), 0.96f * remaining,
                Mathf.Lerp(0.34f, 0.85f, travel) * remaining);
            if (impact.sprite == null) return;
            float impactAge = (age - AbsorptionDuration) / ImpactDuration;
            float size = Mathf.Lerp(0.65f, 2.2f, Mathf.Clamp01(impactAge));
            var impactBounds = impact.sprite.bounds.size;
            float fit = size / Mathf.Max(impactBounds.x, impactBounds.y);
            Draw(impact, target, new Vector3(fit, fit, 1),
                Color.Lerp(Tint, Color.white, 0.7f), Mathf.Sin(Mathf.Clamp01(impactAge) * Mathf.PI) * 0.9f);
        }

        static Vector3 ShowcaseSlot(int index) => new Vector3((index - 1) * ShowcaseSpacing, ShowcaseHeight, 0);
        float FlashOpacity(int index) => 0.65f * (1 - Mathf.Clamp01((Time.time - flashedAt[index]) / FlashDuration));
        static float Opacity(int uses) => uses == 0 ? 0 :
            Mathf.Lerp(MinOpacity, MaxOpacity, uses / (uses + 4f));
        static float Smooth(float from, float to, float time) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, time));

        void DrawPose(int index, Vector3 position, float scale, float opacity, float glow)
        {
            Vector3 fit = new Vector3(playerScale.x * facing * scale, playerScale.y * scale, 1);
            Draw(poses[index], position, fit, Tint, opacity);
            Draw(glows[index], position, fit, Tint, glow);
        }

        SpriteRenderer Layer(string name, Sprite sprite, int order, bool additive = false)
        {
            var layer = new GameObject(name).AddComponent<SpriteRenderer>();
            layer.transform.SetParent(transform, false);
            layer.sprite = sprite;
            layer.sortingOrder = order;
            KarmaVisuals.ApplyMaterial(layer);
            if (additive && KarmaCombatVFX.GlowMaterial != null) layer.sharedMaterial = KarmaCombatVFX.GlowMaterial;
            layer.enabled = false;
            return layer;
        }

        static void Draw(SpriteRenderer layer, Vector3 position, Vector3 scale, Color color, float opacity)
        {
            layer.enabled = layer.sprite != null && opacity > 0.001f;
            if (!layer.enabled) return;
            layer.transform.localScale = scale;
            layer.transform.localPosition = position;
            color.a = opacity;
            layer.color = color;
        }

        void OnDestroy()
        {
            if (poseMaterial != null) Destroy(poseMaterial);
        }

        void Hide()
        {
            foreach (var pose in poses) pose.enabled = false;
            foreach (var glow in glows) glow.enabled = false;
            impact.enabled = false;
        }
    }
}
