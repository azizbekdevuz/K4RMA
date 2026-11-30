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
        }
        internal void FinishOpening()
        {
            if (Tutorial == null || Phase != RunPhase.Tutorial) return;
            Tutorial = null; OpeningArrivalFade = 1;
            OpeningArrivalSpeech = "내 검을 보고 배운다라… 일단 부딪쳐 보면 알겠지.";
            Time.timeScale = 1; Paused = false;
            Elapsed = DamageTaken = 0;
            LoadRoom(true);
        }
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
