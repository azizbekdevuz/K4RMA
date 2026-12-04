using UnityEngine;

namespace KarmaPrototype
{
    // SW01/SW02 cosmetics only. Imported Sprite subassets supply every frame;
    // attack movement, contacts and lifetime remain owned by KarmaBossAttack.
    [DefaultExecutionOrder(360)]
    public sealed partial class KarmaSwordWaveAnimation : MonoBehaviour
    {
        enum Playback { Charge, Flight, Burst, ChargeRelease }
        const int FrameCount = 5;
        static readonly int[] FlightDrawings = { 0, 3 };
        static readonly string[] Clips = { "Charge", "SW01Flight", "SW02Flight", "Impact" };
        static readonly Sprite[,] frames = new Sprite[4, FrameCount];
        static readonly System.Collections.Generic.Dictionary<KarmaEnemy, KarmaSwordWaveAnimation> charges =
            new System.Collections.Generic.Dictionary<KarmaEnemy, KarmaSwordWaveAnimation>();
        KarmaGame game;
        KarmaEnemy owner;
        SpriteRenderer picture, swordPicture;
        KarmaCharacterAnimator swordAnimator;
        Transform chargeScope;
        Playback playback;
        Vector2 size, velocity;
        float age, duration, nextEcho, chargeBodyHeight;
        int pattern, clip, first, count;
        bool heavy, aiming, terminal, basicRanged;
        KarmaSwordWaveEnergyPool energyPool;
        KarmaSwordWaveEnergyPool.Rig energy;
        KarmaSwordVfxPool echoes;

        static Sprite Frame(int clip, int frame)
        {
            var sprite = frames[clip, frame];
            if (sprite == null) sprite = KarmaArtwork.Sprite("SwordBossVFX", "SwordEnergy_" + Clips[clip] + "_" + frame);
            if (sprite == null) throw new System.InvalidOperationException("Missing SwordEnergy frame: " + Clips[clip] + "/" + frame);
            frames[clip, frame] = sprite;
            return sprite;
        }
        internal static Sprite BasicFlightDrawing => Frame(1, FlightDrawings[0]);
        internal static Sprite VolleyFlightDrawing(int beat) => Frame(1, FlightDrawings[beat % FlightDrawings.Length]);
        void Initialize(KarmaGame director, KarmaEnemy enemy, SpriteRenderer renderer)
        {
            game = director; owner = enemy; picture = renderer; pattern = enemy.CurrentPattern;
            // Preload before release, through the existing boss sprite library.
            for (int c = 0; c < Clips.Length; c++)
                for (int f = 0; f < FrameCount; f++) Frame(c, f);
            KarmaVisuals.ApplyMaterial(picture);
            if (pattern == (int)EnemyAttack.SW01 || pattern == (int)EnemyAttack.SW02)
            {
                picture.color = Color.white;
                bool volley = pattern == (int)EnemyAttack.SW01;
                KarmaSwordSkillSurface.Apply(picture, volley ? KarmaSwordSkillSurface.LuminousSteelPalette : KarmaSwordSkillSurface.SteelPalette);
            }
            else picture.color = KarmaSwordAttackPolish.WaveTint;
        }
        public static void Charge(KarmaGame game, KarmaEnemy owner, Transform art, Transform scope, float seconds, bool heavy, bool aiming = false, bool basicRanged = false)
        {
            // Explicit ranged mode: sharing SW01 flight art never grants a charge.
            if (owner.CurrentPattern != (int)EnemyAttack.SW01 && owner.CurrentPattern != (int)EnemyAttack.SW02
                && !(owner.CurrentPattern == (int)EnemyAttack.SWBasic && basicRanged)) return;
            StopCharge(owner);
            var node = new GameObject("Sword energy charge frames / no damage");
            node.transform.SetParent(game.World, false);
            var animation = node.AddComponent<KarmaSwordWaveAnimation>();
            animation.Initialize(game, owner, node.AddComponent<SpriteRenderer>());
            animation.playback = Playback.Charge; animation.duration = Mathf.Max(0.01f, seconds);
            animation.heavy = heavy; animation.aiming = aiming;
            animation.basicRanged = owner.CurrentPattern == (int)EnemyAttack.SWBasic && basicRanged;
            animation.chargeScope = scope;
            animation.chargeBodyHeight = Mathf.Max(2, owner.DamageBounds.size.y);
            charges[owner] = animation;
            var sword = art.Find("Guardian sprite");
            animation.swordPicture = sword != null ? sword.GetComponent<SpriteRenderer>() : null;
            animation.swordAnimator = sword != null ? sword.GetComponentInParent<KarmaCharacterAnimator>() : null;
            if (animation.swordAnimator != null) animation.chargeBodyHeight = animation.swordAnimator.SwordChargeBodyHeight;
            animation.picture.sortingLayerID = animation.swordPicture != null ? animation.swordPicture.sortingLayerID : 0;
            animation.picture.sortingOrder = animation.swordPicture != null ? animation.swordPicture.sortingOrder + 1 : 27;
            animation.size = heavy ? new Vector2(2.6f, 3.5f) : new Vector2(1.7f, 2.5f);
            animation.ApplyCharge();
            animation.AttachEnergy(SwordEnergyPhase.Charge);
        }
        public static void Flight(KarmaGame game, KarmaEnemy owner, KarmaBossAttack shot, Vector2 velocity, Vector2 size)
        {
            var animation = shot.gameObject.AddComponent<KarmaSwordWaveAnimation>();
            animation.Initialize(game, owner, shot.Visual);
            animation.playback = Playback.Flight; animation.velocity = velocity; animation.size = size;
            animation.heavy = owner.CurrentPattern == (int)EnemyAttack.SW02;
            animation.clip = animation.heavy ? 2 : 1;
            animation.echoes = KarmaSwordVfxPool.For(game);
            animation.ApplyFlight();
            if (animation.pattern != (int)EnemyAttack.SWBasic) animation.AttachEnergy(SwordEnergyPhase.Flight);
        }
        static KarmaSwordWaveAnimation Burst(KarmaGame game, KarmaEnemy owner, Vector2 at, Vector2 size, int first, int count, float seconds, bool flip, float angle = 0, bool heavy = false)
        {
            var node = new GameObject("Sword energy slash fragments / no damage");
            node.transform.SetParent(game.World, false); node.transform.position = at;
            node.transform.rotation = Quaternion.Euler(0, 0, angle);
            var animation = node.AddComponent<KarmaSwordWaveAnimation>();
            animation.Initialize(game, owner, node.AddComponent<SpriteRenderer>());
            animation.playback = Playback.Burst; animation.size = size;
            animation.first = first; animation.count = count; animation.duration = seconds;
            animation.heavy = heavy;
            animation.picture.sortingOrder = 37; animation.picture.flipX = flip;
            animation.Paint(3, first, size, new Vector2(0.74f, 0.74f));
            animation.AttachEnergy(first == 2 ? SwordEnergyPhase.Dissipate : count == 5 ? SwordEnergyPhase.Impact : SwordEnergyPhase.Release);
            return animation;
        }
        public static void Release(KarmaGame game, KarmaEnemy owner, Vector2 at, Vector2 size, bool heavy, float facing)
        {
            if (owner.CurrentPattern == (int)EnemyAttack.SW01 || owner.CurrentPattern == (int)EnemyAttack.SW02
                || (owner.CurrentPattern == (int)EnemyAttack.SWBasic && charges.TryGetValue(owner, out var charge) && charge.basicRanged))
                ReleaseCharge(owner, facing);
            else StopCharge(owner);
            bool basicRelease = owner.CurrentPattern == (int)EnemyAttack.SWBasic;
            var sword = owner.transform.Find("Artwork/Guardian sprite");
            var renderer = sword != null ? sword.GetComponent<SpriteRenderer>() : null;
            Vector2 anchor = BladePoints(renderer, out _, out _, out var tip) ? tip : at;
            var burst = Burst(game, owner, anchor, new Vector2(Mathf.Min(size.x, heavy ? 4.2f : 2.8f), Mathf.Min(size.y, heavy ? 4.7f : 3.2f)),
                0, 3, heavy ? 0.23f : 0.18f, facing < 0, heavy: heavy);
            bool downcut = basicRelease || at.y >= 4 || (owner.CurrentPattern != (int)EnemyAttack.SW01
                && renderer != null && renderer.GetComponentInParent<KarmaCharacterAnimator>()?.SwordCarriesShield == true);
            // The discharge starts on the contact drawing; the projectile keeps its advertised path.
            burst.energy?.ConfigureRelease(anchor, heavy ? 0 : downcut ? -1 : 1);
            burst.DrawEnergy(0);
        }
        public static void Impact(KarmaGame game, KarmaEnemy owner, Vector2 at, bool heavy = true)
        {
            Burst(game, owner, at, heavy ? new Vector2(3.2f, 3.8f) : new Vector2(2.1f, 2.7f),
                0, 5, heavy ? 0.22f : 0.18f, owner.Facing < 0, 18, heavy);
        }
        void AttachEnergy(SwordEnergyPhase phase)
        {
            energyPool = KarmaSwordWaveEnergyPool.For(game);
            energy = energyPool.Rent(owner, phase, heavy, aiming, size, picture.flipX ? -1 : 1,
                transform.position, picture.sortingLayerID, picture.sortingOrder + 1);
            DrawEnergy(0);
        }
        void DrawEnergy(float dt)
        {
            if (energy == null) return;
            var camera = game.GameCamera;
            float unitsPerPixel = camera != null && camera.orthographic && camera.pixelHeight > 0
                ? 2 * camera.orthographicSize / camera.pixelHeight : 0;
            if (playback == Playback.Charge || playback == Playback.ChargeRelease)
            {
                if (!BladePoints(swordPicture, out var heel, out var bend, out var tip))
                {
                    heel = bend = tip = (Vector2)transform.position;
                }
                energy.ConfigureBlade(heel - (Vector2)transform.position, bend - (Vector2)transform.position,
                    tip - (Vector2)transform.position, unitsPerPixel, chargeBodyHeight, basicRanged, Mathf.Max(0, duration - age));
            }
            else energy.ConfigureVisual(picture.bounds, transform.position, unitsPerPixel);
            energy.Draw(transform.position, age, duration, dt);
        }
        void ReturnEnergy()
        {
            if (energyPool != null && energy != null) energyPool.Return(energy);
            energy = null;
        }
        void Paint(int sequence, int frame, Vector2 footprint, Vector2 coreFraction)
        {
            picture.sprite = Frame(sequence, frame);
            FitDrawing(picture, footprint, coreFraction);
        }
        static void FitDrawing(SpriteRenderer picture, Vector2 footprint, Vector2 coreFraction)
        {
            var bounds = picture.sprite.bounds.size;
            picture.transform.localScale = new Vector3(footprint.x / (bounds.x * coreFraction.x), footprint.y / (bounds.y * coreFraction.y), 1);
        }
        internal static void FitLightFlight(SpriteRenderer picture, Vector2 size)
        {
            FitDrawing(picture, new Vector2(size.x * 1.12f, size.y), new Vector2(0.65f, 0.81f));
        }
        bool basicVisualOrigin;
        Vector2 basicFlightOrigin, basicBladeOffset;
        float basicJoinDistance;
        internal static Vector2 BasicTorsoOrigin(Vector2 sole, float height, float facing)
            => sole + new Vector2(Mathf.Sign(facing) * height * 0.18f, height * 0.55f);
        internal static Vector2 BasicLaunchOrigin(KarmaEnemy owner, Vector2 from, float facing)
        {
            var art = owner.transform.Find("Artwork");
            var animator = art != null ? art.GetComponent<KarmaCharacterAnimator>() : null;
            if (animator == null) return from;
            Vector2 sole = art.TransformPoint(animator.SwordVisualHome + animator.SwordFoot);
            Vector2 origin = BasicTorsoOrigin(sole, animator.SwordChargeBodyHeight, facing) + from - owner.Position;
            origin.x = Mathf.Clamp(origin.x, KarmaStage.ArenaLeft, KarmaStage.ArenaRight);
            return origin;
        }
        internal static void AlignBasicVisual(KarmaBossAttack shot)
        {
            var animation = shot.GetComponent<KarmaSwordWaveAnimation>();
            if (animation == null || animation.pattern != (int)EnemyAttack.SWBasic || animation.basicVisualOrigin) return;
            animation.basicVisualOrigin = true;
            var sword = animation.owner.transform.Find("Artwork/Guardian sprite");
            var renderer = sword != null ? sword.GetComponent<SpriteRenderer>() : null;
            if (BladePoints(renderer, out _, out var bend, out var tip))
            {
                Vector2 blade = Vector2.Lerp(bend, tip, 0.45f);
                blade.x = Mathf.Clamp(blade.x, KarmaStage.ArenaLeft, KarmaStage.ArenaRight);
                animation.basicFlightOrigin = shot.transform.position;
                animation.basicBladeOffset = blade - animation.basicFlightOrigin;
                // The quadratic blend can remove at most twice its offset per unit progress.
                // Give the shot enough travel to keep the visible edge moving forward.
                animation.basicJoinDistance = Mathf.Max(animation.velocity.magnitude * KarmaBootstrap.Step,
                    2.1f * animation.basicBladeOffset.magnitude);
                Vector2 axis = animation.velocity.normalized;
                float wall = axis.x < 0 ? KarmaStage.ArenaLeft : KarmaStage.ArenaRight;
                if (Mathf.Abs(wall - animation.basicFlightOrigin.x) < Mathf.Abs(axis.x) * animation.basicJoinDistance
                    && axis.y * animation.basicBladeOffset.y > 0)
                {
                    // At a wall horizontal motion stops. The vertical part must still advance.
                    animation.basicJoinDistance = Mathf.Max(animation.basicJoinDistance, 2.1f * animation.basicBladeOffset.y / axis.y);
                }
            }
            animation.ApplyBasicVisualOrigin();
        }
        void ApplyBasicVisualOrigin()
        {
            if (!basicVisualOrigin || basicJoinDistance <= 0) return;
            float travel = Vector2.Distance(basicFlightOrigin, transform.position);
            float remaining = 1 - Mathf.Clamp01(travel / basicJoinDistance);
            Vector3 shown = transform.position + (Vector3)(basicBladeOffset * (remaining * remaining));
            shown.x = Mathf.Clamp(shown.x, KarmaStage.ArenaLeft, KarmaStage.ArenaRight);
            picture.transform.position = shown;
        }
        void ApplyFlight()
        {
            // A fixed footprint and pivot keep the cutting edge legible at the
            // existing fast speed; only the authored energy shapes change.
            int frame = FlightDrawings[(int)(age * KarmaBootstrap.FramesPerSecond) % FlightDrawings.Length];
            if (heavy) Paint(clip, frame, size, new Vector2(0.83f, 0.86f));
            else
            {
                picture.sprite = Frame(clip, frame);
                FitLightFlight(picture, size);
            }
            picture.flipX = velocity.x < 0; picture.flipY = false;
            if (pattern == (int)EnemyAttack.SWBasic && velocity.sqrMagnitude > 0.000001f)
                picture.transform.rotation = Quaternion.Euler(0, 0, BasicFlightAngle(velocity));
            else picture.transform.localRotation = Quaternion.identity;
            ApplyBasicVisualOrigin();
        }
        internal static float BasicFlightAngle(Vector2 direction)
            => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - (direction.x < 0 ? 180 : 0);
        void ApplyCharge()
        {
            // No floating charge sprite: only the mesh sheath on the actual blade.
            picture.enabled = false;
            if (BladePoints(swordPicture, out var heel, out _, out _)) transform.position = heel;
        }

        void LateUpdate()
        {
            if (game == null || owner == null || !owner.PresentationActive || owner.Stunned || game.Phase != RunPhase.Combat)
            { terminal = true; ReturnEnergy(); if (playback == Playback.Flight) enabled = false; else Destroy(gameObject); return; }
            if (game.Paused) return;
            age += Time.deltaTime;
            if (playback == Playback.Charge)
            {
                if (owner.CurrentPattern != pattern || chargeScope == null || !chargeScope.gameObject.activeInHierarchy)
                { ReturnEnergy(); gameObject.SetActive(false); Destroy(gameObject); return; }
                ApplyCharge();
            }
            else if (playback == Playback.ChargeRelease)
            {
                if (owner.CurrentPattern != pattern || age >= duration
                    || !basicRanged && swordAnimator != null && swordAnimator.SwordBodyAction == null)
                { ReturnEnergy(); gameObject.SetActive(false); Destroy(gameObject); return; }
                ApplyCharge();
            }
            else if (playback == Playback.Flight)
            {
                ApplyFlight();
                if (age >= nextEcho)
                {
                    echoes.Echo(owner, picture, pattern == (int)EnemyAttack.SWBasic ? 0.22f : heavy ? 0.38f : 0.28f, heavy ? 0.11f : 0.075f, transform);
                    // Softer echoes leave the leading blade dominant.
                    nextEcho = age + 1f / 24;
                }
            }
            else
            {
                if (age >= duration) { Destroy(gameObject); return; }
                Paint(3, first + Mathf.Min(count - 1, (int)(age / duration * count)), size, new Vector2(0.74f, 0.74f));
            }
            DrawEnergy(Time.deltaTime);
        }
        void OnDisable()
        {
            ReturnEnergy();
            if (echoes != null) echoes.Cancel(transform);
            if (playback != Playback.Flight || terminal || game == null || owner == null || !owner.PresentationActive
                || owner.Stunned || game.Phase != RunPhase.Combat || !game.World.gameObject.activeInHierarchy) return;
            // Only an actual arena-boundary completion breaks into fragments.
            // Interrupting a projectile must not synthesize a hit or release.
            float edge = velocity.x > 0 ? KarmaStage.ArenaRight : KarmaStage.ArenaLeft;
            float endpoint = edge - (heavy ? Mathf.Sign(velocity.x) * size.x / 2 : 0);
            if (Mathf.Abs(transform.position.x - endpoint) > 0.05f) return;
            terminal = true;
            Vector2 at = transform.position;
            at.x = Mathf.Clamp(at.x, KarmaStage.ArenaLeft + size.x * 0.35f, KarmaStage.ArenaRight - size.x * 0.35f);
            Burst(game, owner, at, size * 0.7f, 2, 3, heavy ? 0.23f : 0.20f, velocity.x < 0, heavy: heavy);
        }
        static void ReleaseCharge(KarmaEnemy owner, float facing)
        {
            if (!charges.TryGetValue(owner, out var charge)) return;
            charges.Remove(owner);
            if (charge == null) return;
            // Reuse this charge's rig and buffers. Only cosmetic time continues;
            // the projectile is already released on the unchanged attack event.
            charge.playback = Playback.ChargeRelease;
            charge.age = 0; charge.duration = charge.heavy ? 0.20f : 0.16f;
            charge.chargeScope = null;
            charge.energy?.BeginChargeRelease(facing);
            charge.ApplyCharge(); charge.DrawEnergy(0);
        }
        static void StopCharge(KarmaEnemy owner)
        {
            if (!charges.TryGetValue(owner, out var charge)) return;
            charges.Remove(owner);
            if (charge == null) return;
            charge.gameObject.SetActive(false);
            Destroy(charge.gameObject);
        }
        void OnDestroy()
        {
            ReturnEnergy();
            if (owner != null && charges.TryGetValue(owner, out var charge) && charge == this) charges.Remove(owner);
        }
    }

}
