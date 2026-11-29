using UnityEngine;
namespace KarmaPrototype
{
    public sealed partial class KarmaHUD
    {
        void TitleScreen()
        {
            DrawHudShade(0.15f);
            float settle = 1 - HudReveal;
            titleLogo ??= new GUIStyle(title) { fontSize = 46, alignment = TextAnchor.MiddleLeft };
            Label(116, 181 + 8 * settle, 460, 88, "K4RMA", titleLogo);
            Label(121, 274, 450, 33, "네 수호자 · 세 번의 고유화", text);
            Fill(new Rect(122, 320, 326 * HudReveal, 1), HudBrass);
            if (ShortcutButton(new Rect(120, 351, 350, 52), "시작", KarmaAction.Confirm, true)) game.StartOpening();
            if (ShortcutButton(new Rect(120, 414, 350, 52), "환경설정", KarmaAction.Settings)) game.OpenSettings();
        }

        GUIStyle titleLogo;

        void GuardianFallScreen()
        {
            string line = game.GuardianFallLine;
            if (line == null) return;
            Fill(new Rect(0, 630, 1280, 90), new Color(0.008f, 0.012f, 0.018f, 0.66f));
            Label(160, 655, 960, 38, line, centered);
        }

        void DrawPauseOverlay()
        {
            DrawHudShade(0.74f);
            Panel(new Rect(420, 212, 440, 449));
            Label(280, 245, 720, 55, "일시정지", title);
            SpriteArt(new Rect(460, 315, 360, 18), KarmaArtwork.Sprite("UI", "LongRule"));
            if (ShortcutButton(new Rect(440, 350, 400, 55), "계속하기", KarmaAction.Pause, true)) game.TogglePause();
            if (ShortcutButton(new Rect(440, 425, 400, 55), "처음부터", KarmaAction.Restart)) game.RestartSession();
            if (ShortcutButton(new Rect(440, 500, 400, 55), "타이틀", KarmaAction.Title)) game.ReturnToTitle();
            if (ShortcutButton(new Rect(440, 575, 400, 55), "환경설정", KarmaAction.Settings)) game.OpenSettings();
        }
        void StageTransitionScreen()
        {
            if (!game.GuardianInheriting)
            {
                Essence essence = game.LastPersonalizedEssence;
                Panel(new Rect(870, 588, 360, 92));
                SpriteArt(new Rect(888, 608, 45, 45), KarmaArtwork.SkillIcon(essence));
                Label(950, 602, 256, 24, KarmaPatternCatalog.Name(essence) + " 자동 고유화", small);
                Label(950, 627, 256, 35, KarmaPatternCatalog.UniqueName(essence) + " 획득", text);
                return;
            }
            if (DrawBossEntrance()) return;

            string guardian = GuardianEncounterTitle(game.Player.Essences.PersonalizationOrder);
            Label(300, 594, 680, 35, guardian, centered);
            if (game.AwaitingBossNameConfirmation)
                KeyPrompt(new Rect(300, 645, 680, 30), 16, true, KarmaAction.DialogueConfirm, "  전투 시작");
        }

        void PlayerDefeatScreen()
        {
            float alpha = game.DefeatLineAlpha;
            if (alpha <= 0 || string.IsNullOrEmpty(game.DefeatLine)) return;
            Fill(new Rect(0, 622, 1280, 98), new Color(0.008f, 0.012f, 0.018f, alpha * 0.65f));
            Color previous = GUI.color;
            GUI.color = new Color(0.94f, 0.93f, 0.87f, alpha);
            GUI.Label(new Rect(160, 658, 960, 36), game.DefeatLine, centered);
            GUI.color = previous;
        }

        void EndScreen(bool victory)
        {
            DrawHudShade(0.76f);
            Panel(new Rect(250, 143, 780, 519));
            if (victory)
            {
                Label(280, 180, 720, 60, "시련의 끝", title);
                SpriteArt(new Rect(460, 255, 360, 18), KarmaArtwork.Sprite("UI", "LongRule"));
                Label(180, 295, 920, 32, "시간: " + Clock(game.Elapsed) + " · 누적 피해: " + game.DamageTaken.ToString("0"), centered);
                Label(180, 335, 920, 55, "고유화 순서: " + KarmaPatternCatalog.FusionSummary(game.Player.Essences.PersonalizationOrder), centered);
                DrawSpeakerNameplate(340, 401, "스승");
                Label(443, 401, 610, 28, "이제 그 기술들은 누구의 것이냐?", text);
                DrawSpeakerNameplate(340, 439, "제자");
                Label(443, 439, 610, 28, "배웠습니다. 하지만 이제는 제 방식으로 쓸 수 있습니다.", text);
                if (ShortcutButton(new Rect(420, 510, 440, 55), "처음부터 다시 도전", KarmaAction.Restart, true)) game.RestartSession();
                if (ShortcutButton(new Rect(420, 585, 440, 55), "타이틀", KarmaAction.Title)) game.ReturnToTitle();
                return;
            }
            Label(280, 180, 720, 60, "시련 실패", title);
            SpriteArt(new Rect(460, 255, 360, 18), KarmaArtwork.Sprite("UI", "LongRule"));
            Label(180, 295, 920, 32, "시간: " + Clock(game.Elapsed) + " · 누적 피해: " + game.DamageTaken.ToString("0"), centered);
            Label(180, 335, 920, 55, "고유화 순서: " + KarmaPatternCatalog.FusionSummary(game.Player.Essences.PersonalizationOrder), centered);
            Label(180, 405, 920, 55, "원형과 고유화 순서를 초기화하고\n첫 번째 시련부터 다시 도전합니다.", centered);
            if (ShortcutButton(new Rect(420, 510, 440, 55), "처음부터 다시 도전", KarmaAction.Restart, true)) game.RestartSession();
            if (ShortcutButton(new Rect(420, 585, 440, 55), "타이틀", KarmaAction.Title)) game.ReturnToTitle();
        }
    }
}
