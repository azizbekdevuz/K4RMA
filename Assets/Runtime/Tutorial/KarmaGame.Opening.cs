using UnityEngine;
namespace KarmaPrototype
{
    public sealed partial class KarmaGame
    {
        bool openingRequested;
        public float OpeningArrivalFade { get; private set; }
        public string OpeningArrivalSpeech { get; private set; }
        int openingSpeechDismissFrame = -1;
        public void StartOpening()
        {
#if KARMA_WEB_MOTION_PACKS
            KarmaWebMotionPacks.Begin(KarmaWebMotionPacks.Arena);
#endif
            openingRequested = true;
            try { StartRun(); } finally { openingRequested = false; }
        }
        void BeginOpening()
        {
            World = new GameObject("노을 수련길").transform;
            World.SetParent(runRoot, false);
            Phase = RunPhase.Tutorial;
            ResetCinematicSkip();
            Tutorial = World.gameObject.AddComponent<KarmaTutorial>();
            Tutorial.Initialize(this);
            Player.ResetForRoom(new Vector2(-7, KarmaSpace.PlayerHalfHeight), true);
#if KARMA_WEB_MOTION_PACKS
            if (Tutorial.CanAct) Debug.Log("K4RMA: tutorial ready for input");
#endif
        }
        internal void FinishOpening()
        {
            if (Tutorial == null || Phase != RunPhase.Tutorial) return;
#if KARMA_WEB_MOTION_PACKS
            if (WaitingForArena(out _, out _)) return;
#endif
            Tutorial = null; OpeningArrivalFade = 1;
            OpeningArrivalSpeech = "내 검을 보고 배운다라… 일단 부딪쳐 보면 알겠지.";
            Time.timeScale = 1; Paused = false;
            Elapsed = DamageTaken = 0;
            LoadRoom(true);
#if KARMA_WEB_MOTION_PACKS
            Debug.Log("K4RMA: first guardian ready");
#endif
        }
#if KARMA_WEB_MOTION_PACKS
        internal bool WaitingForArena(out bool failed, out float progress)
        {
            if (!KarmaWebMotionPacks.Check(KarmaWebMotionPacks.Training, out failed, out progress)) return true;
            return !KarmaWebMotionPacks.Check(KarmaWebMotionPacks.Arena, out failed, out progress);
        }
        internal void RetryArena()
        {
            KarmaWebMotionPacks.Begin(KarmaWebMotionPacks.Training);
            KarmaWebMotionPacks.Begin(KarmaWebMotionPacks.Arena);
        }
#endif
        void UpdateOpeningArrivalSpeech()
        {
            if (OpeningArrivalSpeech == null || OpeningArrivalFade >= 0.45f || Paused || SettingsOpen
                || KarmaInput.RebindingThisFrame || !KarmaInput.Pressed(KarmaAction.DialogueConfirm)) return;
            OpeningArrivalSpeech = null;
            openingSpeechDismissFrame = Time.frameCount;
        }
        public void RestartSession()
        {
            StartOpening();
        }
    }
}
