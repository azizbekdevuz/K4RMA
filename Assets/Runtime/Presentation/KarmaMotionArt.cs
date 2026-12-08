using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace KarmaPrototype
{
    // One cache per performer so leaving a room releases that form's loaded sheets.
    internal sealed class KarmaMotionArt
    {
        public const string Root = "Motions12/";
        static Dictionary<(string form, string motion), int> counts;
        readonly Dictionary<(string form, string motion), Sprite[]> loaded = new Dictionary<(string, string), Sprite[]>();
        static KarmaMotionArt commonPlayer = new KarmaMotionArt();
        static readonly string[] playerOpening = {
            "JumpStart", "Run", "Jump", "Land", "Attack", "AirHorizontal", "Fall",
            "Apex", "AirRecovery", "RunRecovery", "Recovery", "Walk", "Parry", "Guard"
        };
        static readonly string[] guardianOpening = {
            "Move", "Windup", "GroundStrike", "SWBasic", "UPBasic", "GDBasic",
            "Backstep", "FollowThrough", "Guard", "Hurt", "Stun"
        };
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            commonPlayer = new KarmaMotionArt();
            counts = null;
        }

#if KARMA_WEB_MOTION_PACKS
        internal static IEnumerator PreparePlayer(Action<float> progress = null)
        {
            var pending = new ResourceRequest[playerOpening.Length];
            for (int index = 0; index < playerOpening.Length; index++)
            {
                string key = Root + "Player/" + playerOpening[index];
                if (KarmaWebMotionPacks.ForKey(key) == null)
                    pending[index] = Resources.LoadAsync<KarmaArtResource>(key);
            }
            for (int index = 0; index < pending.Length; index++)
            {
                var request = pending[index];
                if (request != null)
                {
                    if (!request.isDone) yield return request;
                    if (request.asset != null) commonPlayer.Frames("Player", playerOpening[index]);
                }
                progress?.Invoke((index + 1f) / pending.Length);
            }
        }
#else
        internal static IEnumerator PreparePlayer(Action<float> progress = null) => commonPlayer.Prepare("Player", playerOpening, progress);
#endif
        internal static bool TryPreparedPlayer(string motion, out Sprite[] frames)
            => commonPlayer.loaded.TryGetValue(("Player", motion), out frames);

        internal IEnumerator PrepareGuardian(string form) => Prepare(form, guardianOpening);
        IEnumerator Prepare(string form, string[] motions, Action<float> progress = null)
        {
            // Integrate one texture at a time. Keep real input responsive if it arrives before preparation finishes.
            for (int i = 0; i < motions.Length; i++)
            {
                string motion = motions[i];
                if (Has(form, motion) && !loaded.ContainsKey((form, motion)))
                {
#if KARMA_WEB_MOTION_PACKS
                    var pack = KarmaWebMotionPacks.Get(form);
                    if (pack != null)
                    {
                        var bundleRequest = pack.LoadAssetAsync<KarmaArtResource>(Root + form + "/" + motion);
                        yield return bundleRequest;
                        if (bundleRequest.asset != null) Frames(form, motion);
                        yield return null;
                        continue;
                    }
#endif
                    var request = Resources.LoadAsync<KarmaArtResource>(Root + form + "/" + motion);
                    yield return request;
                    if (request.asset != null) Frames(form, motion);
                    yield return null;
                }
                progress?.Invoke((i + 1f) / motions.Length);
            }
        }
        static Dictionary<(string form, string motion), int> Counts
        {
            get
            {
                if (counts != null) return counts;
                var catalog = Resources.Load<TextAsset>(Root + "Catalog");
                var result = new Dictionary<(string, string), int>();
                foreach (string line in catalog.text.Split(new[] {'\n'}, StringSplitOptions.RemoveEmptyEntries))
                {
                    var columns = line.Split('\t');
                    result.Add((columns[0], columns[1]), int.Parse(columns[4]));
                }
                return counts = result;
            }
        }
        public static bool Has(string form, string motion) => motion == "Idle" || Counts.ContainsKey((form, motion));
        public Sprite[] Frames(string form, string motion)
        {
            var key = (form, motion);
            if (loaded.TryGetValue(key, out var sequence)) return sequence;
            sequence = motion == "Idle" ? new[] { KarmaArtwork.StageIdle(form) } : KarmaArtResource.Frames(Root + form + "/" + motion);
            if (motion != "Idle" && (!Counts.TryGetValue(key, out int expected) || sequence.Length != expected))
                throw new InvalidOperationException("Missing motion drawings: " + form + "/" + motion);
            for (int i = 0; i < sequence.Length; i++)
                if (sequence[i] == null)
                    throw new InvalidOperationException($"Missing sprite at index {i}: {Root}{form}/{motion}");
            sequence = (Sprite[])sequence.Clone();
            Array.Sort(sequence, (a,b) => string.CompareOrdinal(a.name,b.name));
            return loaded[key] = sequence;
        }
        public Sprite Sample(string form, string motion, float elapsed, bool loop = false)
        {
            var sequence = Frames(form, motion);
            int frame = Mathf.FloorToInt(Mathf.Max(0, elapsed) * KarmaBootstrap.FramesPerSecond + 0.0001f);
            return sequence[loop ? frame % sequence.Length : Mathf.Min(sequence.Length - 1, frame)];
        }
    }
}
