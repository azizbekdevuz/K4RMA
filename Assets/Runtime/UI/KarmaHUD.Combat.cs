using UnityEngine;
namespace KarmaPrototype
{
    public sealed partial class KarmaHUD
    {
        static readonly Color HudIvory = new Color(0.97f, 0.93f, 0.81f);

        float combatHudFadeAt;
        string fallenBossName;

        internal void BeginCombatHudFade(string defeatedName)
        {
            combatHudFadeAt = Time.time;
            fallenBossName = defeatedName;
        }

        internal float CombatHudOpacity
        {
            get
            {
                switch (game.Phase)
                {
                    case RunPhase.GuardianFallen:
                    case RunPhase.PlayerFallen:
                    case RunPhase.Ending: return 1 - Ease((Time.time - combatHudFadeAt) / 0.55f);
                    case RunPhase.Transition: return game.GuardianInheriting && entranceBoss != null
                        ? NameReveal(Time.time - entranceAt) : 0;
                    default: return 1;
                }
            }
        }

        void TopBar()
        {
            float opacity = CombatHudOpacity;
            if (game.Player == null || opacity <= 0) return;
            var healthDiamond = KarmaArtwork.Sprite("UI", "Health");
            var healthOutline = KarmaArtwork.Sprite("UI", "HealthOutline");
            float health = Mathf.Clamp01(game.Player.Health / Mathf.Max(1, game.Config.playerHealth)) * 5;
            for (int i = 0; i < 5; i++)
            {
                var r = new Rect(47 + i * 23, 43, 20, 20);
                SpriteArt(r, healthOutline, new Color(HudIvory.r, HudIvory.g, HudIvory.b, 0.45f * opacity));
                float fraction = Mathf.Clamp01(health - i);
                if (fraction <= 0) continue;
                // Clip the last diamond so small amounts of damage remain visible.
                GUI.BeginGroup(new Rect(r.x, r.y, r.width * fraction, r.height));
                SpriteArt(new Rect(0, 0, r.width, r.height), healthDiamond, WithOpacity(Color.white, opacity));
                GUI.EndGroup();
            }

            if (game.Phase == RunPhase.Combat) DrawMastery(opacity);

            var enemy = game.Enemies.Count > 0 ? game.Enemies[0] : null;
            string name = enemy != null && enemy.Alive ? enemy.DisplayName :
                game.Phase == RunPhase.GuardianFallen || game.Phase == RunPhase.Ending ? fallenBossName : null;
            if (name == null) return;
            if (enemy != null && game.IsCombat && enemy.TechniqueLine is string line)
            {
                Panel(new Rect(365, 84, 550, 39), opacity);
                Label(377, 84, 526, 39, line, centered);
            }
            float ratio = enemy != null ? Mathf.Clamp01(enemy.Health / Mathf.Max(1, enemy.MaxHealth)) : 0;
            // Keep the boss readable above the action, clear of the player's corner HUD.
            const float left = 330, width = 620, y = 56;
            Panel(new Rect(left - 16, 16, width + 32, 62), opacity);
            Color saved = GUI.color;
            GUI.color = WithOpacity(saved, opacity);
            Label(left, 20, width, 27, name, centered);
            GUI.color = saved;
            Color track = WithOpacity(HudRule, opacity);
            Fill(new Rect(left, y - 2, width, 0.8f), track);
            Fill(new Rect(left, y + 9.2f, width, 0.8f), track);
            Fill(new Rect(left, y, width * ratio, 8), WithOpacity(HudBrass, opacity));
            Fill(new Rect(left - 3, y - 5, 1.2f, 20), track);
            Fill(new Rect(left + width + 2, y - 5, 1.2f, 20), track);
        }

        void DrawMastery(float opacity)
        {
            var skills = game.Player.Essences;
            bool showMastery = game.StageIndex > 0;
            Essence? leading = showMastery && game.StageIndex < 3 ? skills.NextPersonalization : null;
            int highest = Mathf.Max(1, leading.HasValue ? skills.BattleUses(leading.Value) : 0);
            Color saved = GUI.color;
            GUI.color = WithOpacity(saved, opacity);
            for (int i = 0; i < 3; i++)
            {
                var skill = (Essence)i;
                float y = 81 + 34 * i;
                bool acquired = skills.HasRemnant(skill);
                bool triggered = skills.JustTriggered(skill);
                Color accent = leading == skill || triggered ? HudBrass : HudIvory;
                float iconAlpha = skills.Cooldown(skill) > 0 && !triggered ? 0.5f : 1;
                SpriteArt(new Rect(45, y, 25, 25), KarmaArtwork.SkillIcon(skill), WithOpacity(accent, iconAlpha));
                Label(79, y - 3, 80, 21, KarmaPatternCatalog.Name(skill), small);
                if (!showMastery) continue;
                int uses = skills.BattleUses(skill);
                Label(169, y - 3, 132, 21, acquired ? "고유화 완료" : uses + (leading == skill ? "  ·  고유화 예상" : ""), small);
                if (acquired) continue;
                Fill(new Rect(79, y + 18, 84, 3), HudRule);
                Fill(new Rect(79, y + 18, 84 * Mathf.Clamp01((float)uses / highest), 3), accent);
            }
            bool sharedWave = skills.HasRemnant(Essence.SwordWave) &&
                KarmaInput.SharesPrimaryBinding(KarmaAction.SwordWave, KarmaAction.Pierce);
            bool sharedGuard = skills.HasRemnant(Essence.Guard) &&
                KarmaInput.SharesPrimaryBinding(KarmaAction.Guard, KarmaAction.Counter);
            if (sharedWave || sharedGuard) Label(45, 185, 265, 23, "원형 사용  ·  Ctrl + 공유 키", small);
            GUI.color = saved;
        }
    }
}
