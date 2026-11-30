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
        static readonly string[][] secondStageObservations = {
            new[] {
                "칼끝에서 떨어져도 모양이 남는군.", "손은 멎었는데 바람은 아직 오는구나.",
                "검기를 놓을 때 어깨에서 힘을 빼는군.", "겨눈 자리와 검기가 지나는 자리가 같아.",
                "거리가 벌어져도 한 번에 닿는 까닭이 저거였군.", "손목을 따라가니 검기가 보인다.",
                "칼날 밖으로도 베기를 이을 수 있겠어."
            },
            new[] {
                "검을 들기 전에 무릎부터 굽히는군.", "발뒤꿈치가 들리자 칼끝도 따라 뜨는구나.",
                "낮게 시작해야 저 높이까지 닿는 건가.", "팔로만 올려서는 저 궤적이 안 나오겠어.",
                "몸이 뜨는 박자에 칼을 싣는구나.", "시선이 들릴 때면 이미 베기가 시작됐군.",
                "내 발에도 저 디딤이 익어 가는군."
            },
            new[] {
                "막으려 할 때는 검을 짧게 거두는군.", "팔꿈치를 당기니 몸 앞이 닫히는구나.",
                "저 빛은 오래 머물지 않는군.", "힘을 주는 건 공격이 닿을 한순간인가.",
                "한 수를 받아 낼 만큼만 펼치는구나.", "검을 쥔 손을 보니 막을 때가 읽힌다.",
                "그래, 나도 칼을 거둔 자리에서 막으면 돼."
            }
        };
        static readonly string[][] thirdStageObservations = {
            new[] {
                "검끝이 길을 그렸군. 검기는 그 뒤를 따르겠지.", "칼이 닿지 않는 거리도 네 간격이었구나.",
                "베고 남은 힘을 흩어지기 전에 보내는군.", "손을 떠난 뒤에는 곧장 가는구나.",
                "칼만 보고 있으면 두 번째 날을 놓치겠어.", "빛이 오기 전에 네 손이 먼저 말해 주는군.",
                "내 검이라면 저 너머 어디까지 닿을까."
            },
            new[] {
                "검이 낮아졌군. 다음 자리는 위겠지.", "네가 박찬 자리에서 칼길이 시작되는구나.",
                "뛰고 나서 베는 줄 알았다. 한 동작이었군.", "몸을 펴는 만큼 칼끝이 높아지는구나.",
                "위로 향한 칼길은 발밑에서부터 읽히는군.", "네 무릎을 보니 솟구칠 때를 알겠다.",
                "발이 뜨는 그 순간까지 기억해 두마."
            },
            new[] {
                "칼이 몸 쪽으로 돌아왔다. 이번엔 막겠군.", "먼저 물러서지 않아도 한 수를 흘려내는구나.",
                "검을 세운 뒤에는 더 밀어붙이지 않는군.", "그 짧은 틈에 내 일격을 받으려는 건가.",
                "막이 걷히고 나면 다시 네 칼 차례겠지.", "검과 몸 사이가 좁아질 때를 기억하마.",
                "내가 받아 낼 한 수도 그렇게 고르면 되겠군."
            }
        };
        const float ObservationDelay = 0.35f, ObservationDuration = 2.1f, ObservationFade = 0.3f;
        const int MaxCastLinesPerSkill = 2;
        const float MinObservationSpacing = 0.75f;
        readonly int[] nextObservationLine = new int[observationLines.Length];
        readonly Queue<(string line, float readyAt)> pendingObservations = new Queue<(string, float)>();
        readonly Dictionary<string[], int> spokenCastLines = new Dictionary<string[], int>();
        string currentObservation;
        float castLineUntil = float.NegativeInfinity;
        float observationShownAt = float.NegativeInfinity;

        internal void ObservePlayerSkill(Essence skill)
        {
            int index = (int)skill;
            var lines = game.StageIndex switch {
                0 => observationLines[index],
                1 => secondStageObservations[index],
                _ => thirdStageObservations[index]
            };
            int next = nextObservationLine[index];
            pendingObservations.Enqueue((lines[next], Time.time + ObservationDelay));
            // The first line is a discovery. Later casts cycle through the follow-up observations.
            nextObservationLine[index] = next + 1 == lines.Length ? 1 : next + 1;
        }

        // Cast hints belong to the windup. Player observations wait until the hint has been readable.
        void SpeakLearnedCast(EnemyAttack attack)
        {
            var inherited = game.Player.Essences.PersonalizationOrder;
            if (!Active || !game.IsCombat || inherited.Count == 0 || Time.time < castLineUntil) return;
            var lines = behavior.LearnedCastLines(attack, inherited[inherited.Count - 1], inherited.Count == 3);
            if (lines == null) return;
            spokenCastLines.TryGetValue(lines, out int spoken);
            if (spoken >= Mathf.Min(MaxCastLinesPerSkill, lines.Length)) return;
            spokenCastLines[lines] = spoken + 1;
            currentObservation = lines[spoken];
            observationShownAt = Time.time;
            castLineUntil = observationShownAt + ObservationDuration;
        }

        internal bool TryGetObservation(out string line, out float opacity)
        {
            float now = Time.time;
            float nextObservationAt = Mathf.Max(observationShownAt + MinObservationSpacing, castLineUntil);
            if (pendingObservations.Count > 0 && now >= pendingObservations.Peek().readyAt
                && now >= nextObservationAt)
            {
                currentObservation = pendingObservations.Dequeue().line;
                observationShownAt = now;
                nextObservationAt = now + MinObservationSpacing;
            }
            float end = observationShownAt + ObservationDuration;
            if (pendingObservations.Count > 0)
                end = Mathf.Min(end, Mathf.Max(nextObservationAt, pendingObservations.Peek().readyAt));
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
