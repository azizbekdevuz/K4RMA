using System;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using UnityEngine;

namespace KarmaPrototype
{
    // Source volume is the bus gain only. AudioListener.volume applies master and mute.
    public static partial class KarmaAudio
    {
        const int GameplayVoices = 8;
        const float WindowPitchLimit = 1.35f;

        struct Cue
        {
            public string File;
            public float Gain, Cooldown, Tail;
            public int Priority, MaxVoices;
            public KarmaSfxBus Bus;
            public string Slot;
            public bool Loop;
        }

        sealed class Voice
        {
            public AudioSource Source;
            public Component LifetimeOwner;
            public KarmaSfxId Id;
            public KarmaSfxBus Bus;
            public string Slot;
            public float Gain, Life;
            public int Priority, StartedFrame;
            public bool Live, Held;
#if KARMA_WEB_MOTION_PACKS
            public bool Streamed;
            public bool Playing => Streamed ? KarmaWebAmbience.KarmaMusicStatus() > 0 : Source.isPlaying;
#else
            public bool Playing => Source.isPlaying;
#endif
            public float Envelope, FadeOut;
        }

        static readonly Cue[] cues = Build();
        static readonly float[] readyAt = new float[(int)KarmaSfxId.Count];
        static readonly bool[] missing = new bool[(int)KarmaSfxId.Count];
        static readonly Voice[] voices = new Voice[12];
        static KarmaSfxLibrary library;
        static KarmaAudioHost host;
#if KARMA_WEB_MOTION_PACKS
        static KarmaSfxId? failedStream;
#endif
        static KarmaGame game;
        static KarmaPlayer player;
        static RunPhase phase;
        static bool loadedLibrary, inheriting, haveLevels;
        static float nextGameSearch, effects, music;
        static float endingAmbience = 1;
        static int endingMusic = -1;
        public static void SetEndingMusic(int menuTrack) { endingMusic = menuTrack; }
        public static void SetEndingAmbience(float level) { endingAmbience = Mathf.Clamp01(level); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            if (host != null)
            {
                host.gameObject.SetActive(false);
                Object.Destroy(host.gameObject);
            }
            host = null;
            ClearHostState();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Ensure();
            SceneManager.activeSceneChanged += SceneChanged;
        }

        static void SceneChanged(Scene previous, Scene current)
        {
            StopBus(KarmaSfxBus.Ui);
            ResetRun();
            game = null;
            nextGameSearch = 0f;
            Ensure();
        }

        static void ClearHostState()
        {
#if KARMA_WEB_MOTION_PACKS
            KarmaWebAmbience.KarmaMusicStop();
            failedStream = null;
#endif
            Array.Clear(voices, 0, voices.Length);
            Array.Clear(readyAt, 0, readyAt.Length);
            Array.Clear(missing, 0, missing.Length);
            game = null;
            player = null;
            library = null;
            loadedLibrary = inheriting = haveLevels = false;
            phase = RunPhase.Title;
            endingAmbience = 1;
            endingMusic = -1;
            nextGameSearch = 0f;
            effects = KarmaPreferences.EffectsVolume;
            music = KarmaPreferences.MusicVolume;
        }

        public static void Play(KarmaSfxId id, float window = 0f, Component lifetimeOwner = null, float gainScale = 1f, bool playOnce = false)
        {
            if (!Application.isPlaying || id < 0 || id >= KarmaSfxId.Count) return;
            if (LifetimeEnded(lifetimeOwner)) return;
            var cue = cues[(int)id];
            if (cue.Loop)
                foreach (var current in voices)
                    if (current != null && current.Live && current.Id == id
                        && current.LifetimeOwner == lifetimeOwner && current.FadeOut <= 0) return;
            float now = cue.Bus == KarmaSfxBus.Ui ? Time.unscaledTime : Time.time;
            if (now < readyAt[(int)id]) return;
#if KARMA_WEB_MOTION_PACKS
            EnsureLibrary();
            string stream = id == KarmaSfxId.AmbArenaLoop ? "arena" :
                library != null && id == MenuCue(library.DefaultMenuTrack) ? "title" : null;
            var clip = stream == null ? Clip(id) : null;
            if (clip == null && stream == null) return;
#else
            var clip = Clip(id);
            if (clip == null) return;
#endif

            Ensure();
            var voice = Claim(id, cue);
            if (voice == null) return;
            if (cue.Bus == KarmaSfxBus.Ui) StopSlot(cue.Slot);
            if (voice.Live) Release(voice);
            float pitch = 1f;
            if (window > 0f && clip != null)
            {
                // The faded charge edit fits as a whole, even at the shortest warning.
                float audible = Mathf.Max(0.05f, clip.length - cue.Tail);
                float limit = id == KarmaSfxId.RsUp05Charge ? 3f : WindowPitchLimit;
                pitch = Mathf.Clamp(audible / window, 1f, limit);
            }

            readyAt[(int)id] = now + cue.Cooldown;
            voice.Id = id;
            voice.Bus = cue.Bus;
            voice.LifetimeOwner = lifetimeOwner;
            voice.Slot = cue.Slot;
            voice.Gain = cue.Gain * Mathf.Clamp01(gainScale);
            voice.Life = window > 0f ? window : -1f;
            voice.Priority = cue.Priority;
            voice.StartedFrame = Time.frameCount;
            voice.Live = true;
            bool loop = !playOnce && (cue.Loop || cue.Bus == KarmaSfxBus.Ambience);
            voice.Envelope = loop ? 0f : 1f;
            voice.FadeOut = 0;
            voice.Held = ShouldPause(cue.Bus);
            var source = voice.Source;
            source.clip = clip;
            source.pitch = pitch;
            source.priority = 128 - cue.Priority;
            source.loop = loop;
            source.volume = voice.Gain * BusLevel(cue.Bus) * voice.Envelope;
#if KARMA_WEB_MOTION_PACKS
            voice.Streamed = stream != null;
            if (voice.Streamed)
            {
                KarmaWebAmbience.KarmaMusicPlay(Application.streamingAssetsPath + "/music/" + stream + ".flac",
                    loop ? 1 : 0, source.volume * AudioListener.volume, voice.Held ? 1 : 0);
                return;
            }
#endif
            source.Play();
            if (voice.Held) source.Pause();
        }

        // A slot groups cues for explicit cancellation. Group members may overlap.
        public static void StopSlot(string slot, float fadeSeconds = 0f)
        {
            if (string.IsNullOrEmpty(slot)) return;
            foreach (var voice in voices)
                if (voice != null && voice.Live && voice.Slot == slot) StopVoice(voice, fadeSeconds);
        }

        static void StopVoice(Voice voice, float fadeSeconds)
        {
            if (fadeSeconds <= 0 || voice.Held) Release(voice);
            else if (voice.FadeOut <= 0) voice.FadeOut = fadeSeconds;
        }

        // Audio-only ownership; SpriteRenderers can own flight loops without a new component.
        public static void StopOwned(Component owner, float fadeSeconds = 0f)
        {
            if (ReferenceEquals(owner, null)) return;
            foreach (var voice in voices)
                if (voice != null && voice.Live && ReferenceEquals(voice.LifetimeOwner, owner))
                    StopVoice(voice, fadeSeconds);
        }


        static KarmaSfxId MenuCue(int index) => (KarmaSfxId)((int)KarmaSfxId.MenuMainTheme + Mathf.Clamp(index, 0, 3));

        public static void StopBus(KarmaSfxBus bus)
        {
            foreach (var voice in voices)
                if (voice != null && voice.Live && voice.Bus == bus) Release(voice);
        }

        internal static void Tick(KarmaAudioHost owner)
        {
            if (host != owner) return;
            FindGame();
            float nextEffects = KarmaPreferences.EffectsVolume;
            bool audition = haveLevels && game != null && game.SettingsOpen && !Mathf.Approximately(nextEffects, effects);
            effects = nextEffects;
            music = KarmaPreferences.MusicVolume;
            haveLevels = true;

            RecycleFinished();
            FollowGame();
            if (audition) Play(KarmaSfxId.UiMove);
            float ambienceDuck = HasVoice(KarmaSfxBus.Stinger) ? 0.45f : 1f;
            foreach (var voice in voices)
            {
                if (voice == null || !voice.Live || voice.Source == null) continue;
                var source = voice.Source;
                bool hold = ShouldPause(voice.Bus);
                if (!hold)
                {
                    float dt = voice.Bus == KarmaSfxBus.Ui || voice.Bus == KarmaSfxBus.Ambience
                        ? Time.unscaledDeltaTime : Time.deltaTime;
                    voice.Envelope = voice.FadeOut > 0
                        ? Mathf.Max(0, voice.Envelope - dt / voice.FadeOut)
                        : Mathf.Min(1, voice.Envelope + dt / 0.18f);
                    if (voice.FadeOut > 0 && voice.Envelope <= 0) { Release(voice); continue; }
                }
                source.volume = voice.Gain * BusLevel(voice.Bus) * voice.Envelope
                    * (voice.Bus == KarmaSfxBus.Ambience ? ambienceDuck * endingAmbience : 1f);
#if KARMA_WEB_MOTION_PACKS
                if (voice.Streamed)
                    KarmaWebAmbience.KarmaMusicMix(source.volume * AudioListener.volume, hold ? 1 : 0);
#endif
                if (hold != voice.Held)
                {
                    voice.Held = hold;
                    if (hold) source.Pause();
                    else source.UnPause();
                    continue;
                }
                if (hold || voice.StartedFrame == Time.frameCount || voice.Life < 0f) continue;
                voice.Life -= voice.Bus == KarmaSfxBus.Ui ? Time.unscaledDeltaTime : Time.deltaTime;
                if (voice.Life <= 0f) Release(voice);
            }
        }

        internal static void Detach(KarmaAudioHost owner)
        {
            if (host != owner) return;
            host = null;
            ClearHostState();
        }

        static void FindGame()
        {
            if (game != null && game.isActiveAndEnabled) return;
            if (!ReferenceEquals(game, null))
            {
                ResetRun();
                game = null;
                nextGameSearch = 0f;
            }
            if (Time.unscaledTime < nextGameSearch) return;
            nextGameSearch = Time.unscaledTime + 1f;
            var found = Object.FindAnyObjectByType<KarmaGame>();
            if (found == null || !found.isActiveAndEnabled) return;
            game = found;

            // The empty-scene bootstrap creates a camera without a listener.
            if (game.GameCamera != null && Object.FindAnyObjectByType<AudioListener>() == null)
                game.GameCamera.gameObject.AddComponent<AudioListener>();
        }

        static void ResetRun()
        {
            StopBus(KarmaSfxBus.Gameplay);
            StopBus(KarmaSfxBus.Stinger);
            StopBus(KarmaSfxBus.Ambience);
            Array.Clear(readyAt, 0, readyAt.Length);
            player = null;
            phase = RunPhase.Title;
            inheriting = false;
        }

        static void FollowGame()
        {
            if (game == null) return;
            if (!ReferenceEquals(player, game.Player))
            {
                ResetRun();
                player = game.Player;
            }
            var nextPhase = game.Phase;
            bool nextInheriting = game.GuardianInheriting;
            if (nextPhase == RunPhase.GuardianFallen && phase != RunPhase.GuardianFallen && game.StageIndex < 3)
                Play(KarmaSfxId.CombatBossDefeat);
            if (nextInheriting && !inheriting)
            {
                StopBus(KarmaSfxBus.Gameplay);
                Play(KarmaSfxId.GameAbilityInherit);
            }
            if (nextPhase == RunPhase.Combat && phase != RunPhase.Combat && !inheriting)
                Play(KarmaSfxId.GameBossIntro);
            phase = nextPhase;
            inheriting = nextInheriting;

            // The same ambience voice serves title music and the existing combat bed.
            // Fade out before replacing it; never run two candidate tracks together.
            EnsureLibrary();
            var desired = phase == RunPhase.Title
                ? MenuCue(library != null ? library.DefaultMenuTrack : 1)
                : phase == RunPhase.Ending && endingMusic >= 0 ? MenuCue(endingMusic) : KarmaSfxId.AmbArenaLoop;
#if KARMA_WEB_MOTION_PACKS
            if (failedStream == desired) return;
            failedStream = null;
#endif
            bool bedLive = false;
            foreach (var voice in voices)
                if (voice != null && voice.Live && voice.Bus == KarmaSfxBus.Ambience)
                {
                    bedLive = true;
                    if (voice.Id != desired) StopVoice(voice, 0.25f);
                }
            if (!bedLive) Play(desired);
        }

        static bool ShouldPause(KarmaSfxBus bus)
        {
            return game != null && game.Paused && bus != KarmaSfxBus.Ui
                && (bus != KarmaSfxBus.Ambience || !game.SettingsOpen || game.Phase == RunPhase.Ending);
        }

        static float BusLevel(KarmaSfxBus bus) { return bus == KarmaSfxBus.Ambience ? music : effects; }

        static bool HasVoice(KarmaSfxBus bus)
        {
            foreach (var voice in voices)
                if (voice != null && voice.Live && voice.Bus == bus) return true;
            return false;
        }

        static void RecycleFinished()
        {
            for (int i = 0; i < voices.Length; i++)
            {
                var voice = voices[i];
                if (voice == null) continue;
                if (voice.Source == null) voices[i] = null;
                else if (voice.Live && ((voice.FadeOut <= 0 && LifetimeEnded(voice.LifetimeOwner)) ||
                    (!voice.Held && voice.StartedFrame != Time.frameCount && !voice.Playing)))
                    Release(voice);
            }
        }

        static bool LifetimeEnded(Component owner)
        { return !ReferenceEquals(owner, null) && (owner == null || !owner.gameObject.activeInHierarchy
            || owner is Behaviour behaviour && !behaviour.enabled); }

        static Voice Claim(KarmaSfxId id, Cue cue)
        {
            RecycleFinished();
            int cap = cue.Bus == KarmaSfxBus.Gameplay ? GameplayVoices : cue.Bus == KarmaSfxBus.Ui ? 2 : 1;
            int live = 0, matching = 0;
            Voice free = null, victim = null, sameCueVictim = null;
            foreach (var voice in voices)
            {
                if (voice == null) continue;
                if (!voice.Live)
                {
                    free ??= voice;
                    continue;
                }
                if (voice.Bus != cue.Bus) continue;
                if (cue.Bus == KarmaSfxBus.Ui && voice.Slot == cue.Slot) return voice;
                live++;
                if (cue.MaxVoices > 0 && voice.Id == id)
                {
                    matching++;
                    if (sameCueVictim == null || Remaining(voice) < Remaining(sameCueVictim))
                        sameCueVictim = voice;
                }
                // A channel loop must not disappear midway through its owning effect.
                if (!voice.Source.loop && (victim == null || voice.Priority < victim.Priority ||
                    (voice.Priority == victim.Priority && Remaining(voice) < Remaining(victim))))
                    victim = voice;
            }
            if (cue.MaxVoices > 0 && matching >= cue.MaxVoices) return sameCueVictim;
            if (live < cap) return free ?? Create();
            if (victim == null || victim.Priority > cue.Priority) return null;
            return victim;
        }

        static float Remaining(Voice voice)
        {
            var source = voice.Source;
            if (source.loop || source.clip == null) return float.PositiveInfinity;
            var clip = source.clip;
            float seconds = (clip.samples - source.timeSamples) / (clip.frequency * source.pitch);
            return voice.Life < 0f ? seconds : Mathf.Min(seconds, voice.Life);
        }

        static Voice Create()
        {
            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i] != null) continue;
                var source = host.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                voices[i] = new Voice { Source = source };
                return voices[i];
            }
            return null;
        }

        static void Release(Voice voice)
        {
#if KARMA_WEB_MOTION_PACKS
            if (voice.Streamed)
            {
                if (KarmaWebAmbience.KarmaMusicStatus() < 0) failedStream = voice.Id;
                KarmaWebAmbience.KarmaMusicStop();
            }
            voice.Streamed = false;
#endif
            voice.Live = voice.Held = false;
            voice.LifetimeOwner = null;
            voice.Slot = null;
            if (voice.Source == null) return;
            voice.Source.Stop();
            voice.Source.clip = null;
            voice.Source.loop = false;
        }

        static void Ensure()
        {
            if (host != null) return;
            var go = new GameObject("K4RMA Audio");
            Object.DontDestroyOnLoad(go);
            host = go.AddComponent<KarmaAudioHost>();
        }

        static void EnsureLibrary()
        {
            if (!loadedLibrary)
            {
#if KARMA_WEB_MOTION_PACKS
                if (KarmaWebMotionPacks.ForResource("KarmaSfxLibrary") is AssetBundle arena)
                {
                    library = arena.LoadAsset<KarmaSfxLibrary>("KarmaSfxLibrary");
                    loadedLibrary = library != null;
                }
                else if (library == null) library = Resources.Load<KarmaSfxLibrary>("KarmaWebOpening/Audio");
#else
                library = Resources.Load<KarmaSfxLibrary>("KarmaSfxLibrary");
                loadedLibrary = true;
#endif
            }
        }

        static AudioClip Clip(KarmaSfxId id)
        {
            EnsureLibrary();
            int index = (int)id;
            var clips = library != null ? library.Clips : null;
            var clip = clips != null && index < clips.Length ? clips[index] : null;
            if (clip == null && !missing[index])
            {
                missing[index] = true;
                Debug.LogWarning("K4RMA audio clip is missing: " + cues[index].File);
            }
            return clip;
        }

    }
}
