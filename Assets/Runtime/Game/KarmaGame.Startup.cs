using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace KarmaPrototype
{
    public sealed partial class KarmaGame
    {
        internal Texture2D StartupArt { get; private set; }
        internal bool ShowingStartup => StartupArt != null;
        internal float StartupOpacity { get; private set; }
        internal float StartupAge => Time.unscaledTime - startupAt;
        internal float PromptAge => readyAt < 0 ? -1 : Time.unscaledTime - readyAt;
        float startupAt, readyAt = -1;
        System.IDisposable startupPress;
        bool continued;

#if UNITY_EDITOR
        // ProjectSettings are local to each checkout. Apply the branded player setting on import.
        [UnityEditor.InitializeOnLoadMethod]
        static void ConfigurePlayerSplash()
        {
            if (UnityEditor.PlayerSettings.SplashScreen.show)
                UnityEditor.PlayerSettings.SplashScreen.show = false;
        }
#endif

        IEnumerator PrepareTitle()
        {
            if (!Application.isEditor && !Application.isBatchMode)
            {
                StartupArt = Resources.Load<Texture2D>("UI/K4RMAStartup");
                StartupOpacity = 1;
                startupAt = Time.unscaledTime;
                yield return null;
            }
            var player = StartCoroutine(KarmaMotionArt.PreparePlayer());
            var opening = StartCoroutine(KarmaTutorialStage.PreloadArtwork());
            yield return player;
            yield return opening;
            if (!ShowingStartup) yield break;
            while (StartupAge < 1.1f) yield return null;
            readyAt = Time.unscaledTime;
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
            ReleaseStartup();
        }

        void ReleaseStartup()
        {
            startupPress?.Dispose();
            startupPress = null;
            if (StartupArt != null) Resources.UnloadAsset(StartupArt);
            StartupArt = null;
        }
    }
}
