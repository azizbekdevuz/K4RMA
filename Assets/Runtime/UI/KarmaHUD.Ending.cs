using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaHUD
    {
        [System.NonSerialized] GUIStyle endingSpeakerLabel;

        void EndingScreen()
        {
            float bars = game.EndingCompleted ? 1 : Mathf.SmoothStep(0, 1, game.EndingTime / 1.5f);
            float captionAlpha = game.EndingLineAlpha;
            float bottomBar = 46 * bars + 52 * captionAlpha;
            Fill(new Rect(0, 0, 1280, 46 * bars), Color.black);
            Fill(new Rect(0, 720 - bottomBar, 1280, bottomBar), new Color(0, 0, 0, DialoguePanelOpacity));
            if (game.EndingMemoryDim > 0) FillScreen(new Color(0.025f, 0.035f, 0.07f, game.EndingMemoryDim));
            if (captionAlpha > 0)
            {
                Color old = GUI.color;
                string speaker = game.EndingSpeaker;
                Color captionHeadingColor = WithOpacity(HudBrass, captionAlpha);
                Fill(new Rect(300, 628, 680, 1), WithOpacity(HudRule, captionAlpha));
                if (speaker == "스승" || speaker == "제자")
                {
                    if (endingSpeakerLabel == null)
                        endingSpeakerLabel = new GUIStyle(centered) { fontSize = 15, fontStyle = FontStyle.Bold };

                    GUI.color = captionHeadingColor;
                    Label(new Rect(160, 638, 960, 23), speaker, endingSpeakerLabel);
                    GUI.color = new Color(1, 1, 1, captionAlpha);
                    Label(new Rect(160, 658, 960, 36), game.EndingLine, centered);
                }
                else
                {
                    GUI.color = captionHeadingColor;
                    Label(new Rect(200, 632, 880, 24), speaker, centered);
                    GUI.color = new Color(1, 1, 1, captionAlpha);
                    Label(new Rect(160, 656, 960, 46), game.EndingLine, centered);
                }
                GUI.color = old;
            }
            if (game.EndingFade > 0) FillScreen(new Color(0, 0, 0, game.EndingFade));
            if (game.EndingCompleted)
            {
                DrawHudShade(0.23f);
                Panel(new Rect(288, 142, 704, 436));
                Label(310, 163, 660, 62, "시련 완료", title);
                SpriteArt(new Rect(460, 230, 360, 18), KarmaArtwork.Sprite("UI", "LongRule"));
                DrawRunSummary(261);
                if (ShortcutButton(new Rect(410, 378, 460, 46), "다시 수련하기", KarmaAction.Restart, true)) game.RestartSession();
                if (ShortcutButton(new Rect(410, 436, 460, 46), "타이틀", KarmaAction.Title)) game.ReturnToTitle();
                if (ShortcutButton(new Rect(410, 494, 460, 46), "게임 종료", KarmaAction.Quit)) game.QuitGame();
            }
            else if (game.Paused) DrawPauseOverlay();
        }
    }
}
