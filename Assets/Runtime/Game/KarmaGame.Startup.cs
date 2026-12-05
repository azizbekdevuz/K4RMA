using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace KarmaPrototype
{
    public sealed partial class KarmaGame
    {
        internal Texture2D StartupArt { get; private set; }
        internal bool ShowingStartup { get; private set; }
        internal float StartupProgress { get; private set; }
        internal float StartupOpacity { get; private set; }
        internal float StartupAge => Time.unscaledTime - startupAt;
        internal float PromptAge => readyAt < 0 ? -1 : Time.unscaledTime - readyAt;
        float startupAt, readyAt = -1;
        float playerLoadProgress, openingLoadProgress;
        System.IDisposable startupPress;
        bool continued;


        IEnumerator PrepareTitle()
        {
#if KARMA_WEB_MOTION_PACKS
            KarmaWebMotionPacks.Begin(KarmaWebMotionPacks.Training);
#endif
            if (!Application.isBatchMode)
            {
                StartupArt = KarmaOpeningTextures.Get("UI/K4RMAStartup");
                ShowingStartup = !Application.isEditor && StartupArt != null;
                StartupOpacity = 1;
                startupAt = Time.unscaledTime;
                if (ShowingStartup) yield return null;
            }
            var player = StartCoroutine(KarmaMotionArt.PreparePlayer(value => playerLoadProgress = value));
            var opening = StartCoroutine(KarmaTutorialStage.PreloadArtwork(value => openingLoadProgress = value));
            yield return player;
            yield return opening;
            if (!ShowingStartup) yield break;
            playerLoadProgress = openingLoadProgress = 1;
            while (StartupAge < 1.1f || StartupProgress < 1) yield return null;
            readyAt = Time.unscaledTime;
#if KARMA_WEB_MOTION_PACKS
            Debug.Log("K4RMA: startup ready for input");
#endif
            // Only subscribe after loading. Held inputs and pointer movement cannot confirm.
            startupPress = InputSystem.onAnyButtonPress.Call(_ => {
                if (isActiveAndEnabled && Application.isFocused) continued = true;
            });
            while (!continued)
            {
                yield return null;
                // Touchscreen's touch events may be processed outside the button-event stream.
                if (isActiveAndEnabled && Application.isFocused && Touchscreen.current != null &&
                    Touchscreen.current.primaryTouch.press.wasPressedThisFrame) continued = true;
            }
            startupPress.Dispose();
            startupPress = null;
            float fadeAt = Time.unscaledTime;
            while (StartupOpacity > 0)
            {
                StartupOpacity = 1 - Mathf.SmoothStep(0, 1, (Time.unscaledTime - fadeAt) / 0.45f);
                yield return null;
            }
            ShowingStartup = false;
        }

        void ReleaseStartup()
        {
            startupPress?.Dispose();
            startupPress = null;
            KarmaOpeningTextures.Release("UI/K4RMAStartup", StartupArt);
            StartupArt = null;
        }
    }
}
