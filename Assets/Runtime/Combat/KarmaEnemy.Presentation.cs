using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace KarmaPrototype
{
    public sealed partial class KarmaEnemy
    {
        static readonly string[][] observationLines = {
            new[] { "검끝에 힘을 모으는 건가.", "검이 멎은 뒤에도 검기는 나아가는군.", "저 손목이 향한 곳으로 뻗는구나.", "그래, 검끝에 모았다가 한 번에 놓는 거다." },
            new[] { "딛는 발부터 봐야겠군.", "발을 딛고 나서야 검이 따라오는군.", "낮게 든 검이 몸과 함께 솟는구나.", "그래, 발로 땅을 밀며 올려 베는 거다." },
            new[] { "검을 세우는 순간이 중요하군.", "막을 때는 검을 몸 가까이 두는구나.", "저 자세로 힘을 받아 내는군.", "그래, 맞닿기 전에 자세를 잡는 거다." }
        };
        const float ObservationDelay = 0.35f, ObservationDuration = 2.1f, ObservationFade = 0.3f;
        const float MinObservationSpacing = 0.75f;
        readonly int[] nextObservationLine = new int[observationLines.Length];
        readonly Queue<(string line, float readyAt)> pendingObservations = new Queue<(string, float)>();
        string currentObservation;
        float observationShownAt = float.NegativeInfinity;

        internal void ObservePlayerSkill(Essence skill)
        {
            int index = (int)skill;
            var lines = observationLines[index];
            int next = nextObservationLine[index];
            pendingObservations.Enqueue((lines[next], Time.time + ObservationDelay));
            // The first line is a discovery. Later casts cycle through the follow-up observations.
            nextObservationLine[index] = next + 1 == lines.Length ? 1 : next + 1;
        }

        internal bool TryGetObservation(out string line, out float opacity)
        {
            float now = Time.time;
            if (pendingObservations.Count > 0 && now >= pendingObservations.Peek().readyAt
                && now >= observationShownAt + MinObservationSpacing)
            {
                currentObservation = pendingObservations.Dequeue().line;
                observationShownAt = now;
            }
            float end = observationShownAt + ObservationDuration;
            if (pendingObservations.Count > 0)
                end = Mathf.Min(end, Mathf.Max(observationShownAt + MinObservationSpacing, pendingObservations.Peek().readyAt));
            opacity = Mathf.Clamp01((end - now) / ObservationFade);
            line = currentObservation;
            return opacity > 0;
        }

        bool WaveVisuals { get { return behavior.OrientedWarnings; } }
        SpriteRenderer Mark(string name, Vector2 center, Vector2 size, bool locked = true)
        {
            var color = locked ? new Color(1, 0.55f, 0.2f, 0.3f) : new Color(0.3f, 0.85f, 1, 0.22f);
            var marker = KarmaVisuals.Box(effectsRoot, name, center, size, color, 8);
            marker.gameObject.AddComponent<KarmaAttackWarning>().SetPath(marker, center, center, size, WaveVisuals);
            return marker;
        }
        SpriteRenderer PathMark(Vector2 from, Vector2 to, Vector2 size, bool locked = true)
        {
            to = behavior.WarningEndpoint(from, to);
            var marker = Mark(locked ? "고정 공격 경로" : "추적 중인 경로", Vector2.zero, Vector2.one, locked);
            marker.GetComponent<KarmaAttackWarning>().SetPath(marker, from, to, size, false, WaveVisuals,
                behavior.GroundWarning);
            return marker;
        }
        void ClearPatternObjects()
        {
            if (effectsRoot == null) return;
            foreach (Transform child in effectsRoot)
            {
                if (child == behavior.PersistentEffects) continue;
                child.gameObject.SetActive(false); Destroy(child.gameObject);
            }
        }
        internal KarmaBossAttack CreateAttackComponent(GameObject target)
        { return behavior.CreateAttackComponent(target); }
        KarmaBossAttack Attack(Vector2 at, Vector2 velocity, Vector2 size, float life,
            float multiplier = 1, KarmaAttackContact contact = null, float stun = 0,
            EnemyAttack? pattern = null, Transform parent = null, string visualPose = null, bool parryStun = false)
        {
            var attack = pattern ?? selected;
            var visual = behavior.AttackVisual(attack, velocity);
            return KarmaBossAttack.Spawn(game, this, parent != null ? parent : effectsRoot, at, velocity, size, life,
                Damage * multiplier, visual.Color, contact, stun, visualPose ?? visual.Pose,
                visual.Restrained, visual.SeparateLaunch, visual.ExtraPose, visual.Sheet, parryStun, sourcePattern: attack);
        }
        IEnumerator Motion(Vector2 target, float duration, Vector2 hitSize, KarmaAttackContact contact = null,
            Sprite sweepSprite = null, bool showSweep = true)
        {
            Vector2 from = Position; float elapsed = 0;
            var ledger = contact ?? new KarmaAttackContact();
            Vector2 heading = target - from;
            if (Mathf.Abs(heading.x) > 0.01f) { direction = Mathf.Sign(heading.x); art.localScale = new Vector3(Facing * Mathf.Abs(art.localScale.x), art.localScale.y, art.localScale.z); }
            state = ActionState.Attack; animator.Attack(heading.normalized);
            SpriteRenderer sweep = null;
            if (hitSize != Vector2.zero && showSweep)
            {
                sweep = KarmaCombatVFX.Burst(effectsRoot, from, (sweepSprite != null ? sweepSprite : KarmaArtwork.Sprite("GuardianVFX", "AirSlash")),
                    "Guardian motion slash", hitSize * (WaveVisuals ? 0.9f : 1.4f), duration, 0, new Color(1, 0.45f, 0.15f), WaveVisuals);
                // AirSlash is authored upright: mirror horizontally without turning rising art upside down.
                sweep.transform.parent.localScale = new Vector3(Facing, 1, 1);
            }
            while (elapsed < duration && Active)
            {
                if (game.Paused) { yield return null; continue; }
                elapsed += Time.deltaTime;
                Vector2 before = Position;
                Vector2 to = Vector2.Lerp(from, target, Mathf.Clamp01(elapsed / duration));
                transform.position = to;
                if (sweep != null) sweep.transform.parent.position = to;
                if (hitSize != Vector2.zero) TryAttackHit(before, to, hitSize, Damage, ledger, 0);
                yield return null;
            }
            if (sweep != null)
                Destroy(sweep.transform.parent.gameObject);
            if (hitSize != Vector2.zero && heading.y < -0.1f && target.y <= KarmaSpace.GuardianGroundY + 0.1f)
                KarmaCombatVFX.Burst(effectsRoot, target, KarmaArtwork.Sprite("GuardianVFX", "Landing"),
                    "Guardian landing impact", hitSize * new Vector2(2.4f, 1.2f), 0.35f, 0, new Color(1, 0.55f, 0.1f), WaveVisuals);
        }
        public void TryAttackHit(Vector2 from, Vector2 to, Vector2 size, float amount, KarmaAttackContact contact, float stun, Vector2? attackAxis = null, bool parryStun = false, bool shieldBreak = false, EnemyAttack? sourcePattern = null, float? segmentStart = null, float segmentSeconds = 0)
        {
            if (!Active || game.Paused || contact.Consumed) return;
            var player = game.Player; var p = player.Position;
            var body = player.DamageBounds;
            p = body.center;
            float first;
            bool hit = attackAxis.HasValue
                ? KarmaBossGeometry.SweptOrientedBox(from.x, from.y, to.x, to.y, p.x, p.y, attackAxis.Value.x, attackAxis.Value.y,
                    size.x, size.y, body.extents.x, body.extents.y, out first)
                : KarmaBossGeometry.SweptBox(from.x, from.y, to.x, to.y, p.x, p.y, size.x / 2 + body.extents.x, size.y / 2 + body.extents.y, out first);
            if (hit) ResolveAttackHit(body.center, amount, contact, stun, parryStun, shieldBreak, sourcePattern,
                segmentStart.HasValue ? segmentStart.Value + first * segmentSeconds : Time.time);
        }
        // Geometry belongs to the attack owner; damage and contact lifecycle stay in the host.
        void ResolveAttackHit(Vector2 point, float amount, KarmaAttackContact contact, float stun,
            bool parryStun = false, bool shieldBreak = false, EnemyAttack? sourcePattern = null, float? hitAt = null)
        {
            if (!Active || game.Paused || !contact.TryConsume()) return;
            var player = game.Player;
            if ((contact.BreaksShieldOnParry || contact.ParryWithoutRiposte) && state == ActionState.Attack && behavior.ConsumeQueuedParry())
                player.BeginCounterAt(hitAt ?? Time.time);
            int parries = player.ParryCount;
            float before = player.Health;
            var hitPattern = sourcePattern ?? selected;
            behavior.ContactStarting(hitPattern, contact);
            if (behavior.TryPlayerCrowdControl(hitPattern, contact, out var crowdControl, out var seconds))
                player.TakeCrowdControlHit(amount, crowdControl, seconds, Vector2.zero,
                    !contact.ParryWithoutRiposte, hitAt);
            else
                player.TakeDamageAt(amount, !contact.ParryWithoutRiposte, hitAt ?? Time.time);
            behavior.ContactResolved(hitPattern, contact, point, player.ParryCount != parries, player.Health < before);
            if (player.ParryCount != parries)
            {
                // Projectile parries remain local; GD02 is the shield-breaking parry.
                if (!contact.ParryWithoutRiposte && (contact.BreaksShieldOnParry || shieldBreak || parryStun)) pendingParry = true;
                behavior.OnAttackParried(parryStun);
                return;
            }
            if (player.Health < before)
            {
                if (!PrimaryType.HasValue) KarmaAudio.Play(KarmaSfxId.CombatBladeHit);
                contact.RecordDamage(); behavior.OnPlayerDamaged();
                if (stun > 0 && Active) player.Stun(stun);
            }
        }
    }
}
