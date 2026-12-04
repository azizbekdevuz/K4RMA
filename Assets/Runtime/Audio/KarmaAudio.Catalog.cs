using UnityEngine;

namespace KarmaPrototype
{
    public enum KarmaSfxId
    {
        RsDashStart,
        RsDashImpact,
        RsSlash01,
        RsSlash02,
        RsTelegraph,
        RsUp01Ascend,
        RsUp01Descent,
        RsUp01Landing,
        RsUp02Pursuit,
        RsUp03Wave,
        RsShardsRelease,
        RsUp04ShieldBurst,
        RsUp04Knockback,
        RsUp05Charge,
        RsUp05Crossing,
        RsUp05Final,
        SwEnergyCharge,
        SwWaveLaunch,
        SwWaveTravel,
        SwWaveImpact,
        SwCrossingBlades,
        SwScarRise,
        SwUltimateRain,
        GdShieldActivate,
        GdShieldHit,
        GdShieldBreak,
        GdHeavySlam,
        GdCounter,
        GdProtectionPulse,
        GdUltimate,
        PlSwordSwing,
        PlRisingSlash,
        PlDash,
        PlLand,
        PlDamage,
        CombatBladeHit,
        CombatPerfectParry,
        CombatGuardBlock,
        CombatBossStagger,
        CombatBossDefeat,
        UiMove,
        UiConfirm,
        UiCancel,
        GameBossIntro,
        GameAbilityInherit,
        AmbArenaLoop,
        SwPerSwordThunder,
        GdBasicSwing,
        GdBasicHit,
        GdHeavySwing,
        GdHeavyHit,
        SwElectricDischarge,
        SwAscensionIgnition,
        SwSummoningEnergy,
        SwFinalExplosion,
        GdShieldLaunch,
        GdShieldFlight,
        GdGroundRise,
        GdDomeSuccess,
        GdDomeFailure,
        MenuMainTheme,
        MenuFourGuardiansA,
        MenuGuardians,
        MenuFourGuardiansB,
        CombatBossSpinningStars,
        Sw04PlayerShock,
        Sw04BossShock,
        WaveCopy, RiseCopy, GuardCopy,
        WaveFalter, RiseFalter, GuardFalter,
        WaveOmen, RiseOmen, GuardOmen,
        Count
    }

    public enum KarmaSfxBus { Gameplay, Ui, Ambience, Stinger }


    public static partial class KarmaAudio
    {
        static Cue[] Build()
        {
            var table = new Cue[(int)KarmaSfxId.Count];
            void Add(KarmaSfxId id, string file, float gain, float cooldown, float tail, int priority, KarmaSfxBus bus, string slot = null)
            { table[(int)id] = new Cue { File = file, Gain = gain, Cooldown = cooldown, Tail = tail, Priority = priority, Bus = bus, Slot = slot }; }
            // Keep primary warnings about 1 dB above the general boss reduction.
            void AddBoss(KarmaSfxId id, string file, float gain, float cooldown, float tail, int priority,
                string slot = null, bool warning = false)
                => Add(id, file, gain * (warning ? 0.71f : 0.63f), cooldown, tail, priority, KarmaSfxBus.Gameplay, slot);

            AddBoss(KarmaSfxId.RsDashStart, "RisingSlash/DashStart.wav", 0.72f, 0.08f, 0.49f, 40, "rs-action");
            AddBoss(KarmaSfxId.RsDashImpact, "RisingSlash/DashHit.wav", 0.58f, 0f, 0.41f, 84);
            AddBoss(KarmaSfxId.RsSlash01, "RisingSlash/FirstSlash.wav", 0.6f, 0.05f, 0.35f, 62, "rs-action");
            AddBoss(KarmaSfxId.RsSlash02, "RisingSlash/SecondSlash.wav", 0.58f, 0.05f, 0.19f, 64, "rs-action");
            AddBoss(KarmaSfxId.RsTelegraph, "RisingSlash/AttackWarning.wav", 0.48f, 0.05f, 0.57f, 36, "rs-warn", warning: true);
            AddBoss(KarmaSfxId.RsUp01Ascend, "RisingSlash/Ascent.wav", 0.58f, 0.05f, 0.9f, 44, "rs-motion");
            AddBoss(KarmaSfxId.RsUp01Descent, "RisingSlash/Dive.wav", 0.46f, 0.05f, 0.25f, 70, "rs-motion");
            AddBoss(KarmaSfxId.RsUp01Landing, "RisingSlash/DiveLanding.wav", 0.56f, 0.08f, 0.72f, 86);
            AddBoss(KarmaSfxId.RsUp02Pursuit, "RisingSlash/PursuitDash.wav", 0.6f, 0.05f, 0.59f, 48, "rs-action");
            AddBoss(KarmaSfxId.RsUp03Wave, "RisingSlash/RisingWave.wav", 0.58f, 0.08f, 0.52f, 72, "rs-action");
            AddBoss(KarmaSfxId.RsShardsRelease, "RisingSlash/BarrierShardRelease.wav", 0.34f, 0.08f, 0.37f, 60);
            AddBoss(KarmaSfxId.RsUp04ShieldBurst, "RisingSlash/BarrierBurst.wav", 0.46f, 0.08f, 0.52f, 82);
            AddBoss(KarmaSfxId.RsUp04Knockback, "RisingSlash/BarrierKnockback.wav", 0.42f, 0f, 0.29f, 66);
            AddBoss(KarmaSfxId.RsUp05Charge, "RisingSlash/CrossSlashCharge.wav", 0.5f, 0.05f, 0f, 52, "rs-warn", warning: true);
            AddBoss(KarmaSfxId.RsUp05Crossing, "RisingSlash/CrossSlashDash.wav", 0.4f, 0.03f, 0.21f, 68, "rs-action");
            AddBoss(KarmaSfxId.RsUp05Final, "RisingSlash/FinalCrossSlashHit.wav", 0.6f, 0f, 0.62f, 88);
            AddBoss(KarmaSfxId.SwEnergyCharge, "SwordWave/EnergyCharge.wav", 0.55f, 0.08f, 0.18f, 50, "sw-bed", warning: true);
            AddBoss(KarmaSfxId.SwWaveLaunch, "SwordWave/SwordWaveLaunch.wav", 0.5f, 0.06f, 0.49f, 64, "sw-wave");
            AddBoss(KarmaSfxId.SwWaveTravel, "SwordWave/AimedWaveFlight.wav", 0.42f, 0.08f, 0.6f, 46, "sw-wave");
            AddBoss(KarmaSfxId.SwWaveImpact, "SwordWave/SwordWaveHit.wav", 0.52f, 0.08f, 0.54f, 80);
            AddBoss(KarmaSfxId.SwCrossingBlades, "SwordWave/SwordGuardFormation.wav", 0.48f, 0.06f, 0.23f, 70, "sw-pattern");
            AddBoss(KarmaSfxId.SwScarRise, "SwordWave/GroundBladeRise.wav", 0.55f, 0.1f, 0.44f, 74, "sw-pattern");
            AddBoss(KarmaSfxId.SwUltimateRain, "SwordWave/SwordRainVolley.wav", 0.42f, 0.2f, 1.08f, 86, "sw-rain", warning: true);
            AddBoss(KarmaSfxId.GdShieldActivate, "Guard/ShieldActivate.wav", 0.4f, 0.1f, 0.32f, 58);
            Add(KarmaSfxId.GdShieldHit, "Guard/ShieldHit.wav", 0.42f, 0.08f, 0.49f, 64, KarmaSfxBus.Gameplay);
            Add(KarmaSfxId.GdShieldBreak, "Guard/ShieldBreak.wav", 0.5f, 0.12f, 0.28f, 84, KarmaSfxBus.Gameplay);
            AddBoss(KarmaSfxId.GdHeavySlam, "Guard/GroundSlam.wav", 0.5f, 0.1f, 0.6f, 78, "gd-pattern");
            AddBoss(KarmaSfxId.GdCounter, "Guard/RearCounterSwing.wav", 0.48f, 0.1f, 0.29f, 80, "gd-pattern");
            AddBoss(KarmaSfxId.GdProtectionPulse, "Guard/ShieldRechargeWarning.wav", 0.34f, 0.2f, 0.22f, 76, "gd-pattern", warning: true);
            AddBoss(KarmaSfxId.GdUltimate, "Guard/DomeTrialStart.wav", 0.36f, 0.25f, 0.38f, 90, "gd-pattern", warning: true);
            Add(KarmaSfxId.PlSwordSwing, "Player/SwordSwing.wav", 0.43f, 0.06f, 0.53f, 58, KarmaSfxBus.Gameplay, "pl-swing");
            Add(KarmaSfxId.PlRisingSlash, "Player/RisingSlash.wav", 0.52f, 0.08f, 0.53f, 66, KarmaSfxBus.Gameplay, "pl-swing");
            Add(KarmaSfxId.PlDash, "Player/Dash.wav", 0.4f, 0.08f, 0.45f, 60, KarmaSfxBus.Gameplay);
            Add(KarmaSfxId.PlLand, "Player/Landing.wav", 0.55f, 0.08f, 0f, 40, KarmaSfxBus.Gameplay);
            Add(KarmaSfxId.PlDamage, "Player/TakeDamage.wav", 0.32f, 0f, 0.27f, 74, KarmaSfxBus.Gameplay);
            Add(KarmaSfxId.CombatBladeHit, "Combat/BladeHit.wav", 0.48f, 0f, 0.39f, 78, KarmaSfxBus.Gameplay);
            Add(KarmaSfxId.CombatPerfectParry, "Combat/PerfectParry.wav", 0.5f, 0f, 0.84f, 92, KarmaSfxBus.Gameplay);
            Add(KarmaSfxId.CombatGuardBlock, "Combat/GuardBlock.wav", 0.5f, 0.08f, 0.49f, 70, KarmaSfxBus.Gameplay);
            Add(KarmaSfxId.CombatBossStagger, "Combat/BossStun.wav", 0.4f, 0f, 0f, 86, KarmaSfxBus.Gameplay);
            Add(KarmaSfxId.CombatBossDefeat, "Combat/BossDefeat.wav", 0.66f, 0.4f, 1.12f, 96, KarmaSfxBus.Stinger);
            Add(KarmaSfxId.UiMove, "UI/SelectionChange.wav", 0.7f, 0.05f, 0.33f, 20, KarmaSfxBus.Ui, "ui-input");
            Add(KarmaSfxId.UiConfirm, "UI/Confirm.wav", 0.42f, 0.05f, 0.25f, 24, KarmaSfxBus.Ui, "ui-input");
            Add(KarmaSfxId.UiCancel, "UI/Cancel.wav", 0.42f, 0.05f, 0.53f, 24, KarmaSfxBus.Ui, "ui-input");
            Add(KarmaSfxId.GameBossIntro, "Progression/CombatStart.wav", 0.72f, 0.4f, 2.16f, 30, KarmaSfxBus.Stinger);
            Add(KarmaSfxId.GameAbilityInherit, "Progression/AbilityInheritance.wav", 0.58f, 0.4f, 1.46f, 34, KarmaSfxBus.Stinger);
            Add(KarmaSfxId.AmbArenaLoop, "Ambience/ArenaAmbienceLoop.wav", 0.28f, 0.2f, 0f, 1, KarmaSfxBus.Ambience);
            AddBoss(KarmaSfxId.SwPerSwordThunder, "SwordWave/FallingSwordImpact.wav", 0.18f, 0f, 0f, 48, "sw-rain-impact");
            table[(int)KarmaSfxId.SwPerSwordThunder].MaxVoices = 3;
            AddBoss(KarmaSfxId.GdBasicSwing, "Guard/BasicSlashSwing.wav", 0.42f, 0f, 0f, 60, "gd-pattern");
            AddBoss(KarmaSfxId.GdBasicHit, "Guard/BasicSlashHit.wav", 0.44f, 0f, 0f, 80);
            AddBoss(KarmaSfxId.GdHeavySwing, "Guard/HeavyStrikeSwing.wav", 0.69f, 0f, 0f, 68, "gd-pattern");
            AddBoss(KarmaSfxId.GdHeavyHit, "Guard/HeavyStrikeHit.wav", 0.66f, 0f, 0f, 84);
            AddBoss(KarmaSfxId.SwElectricDischarge, "SwordWave/ElectricDischarge.wav", 0.42f, 0f, 0f, 64, "sw-wave");
            AddBoss(KarmaSfxId.SwAscensionIgnition, "SwordWave/SwordRainAscent.wav", 0.5f, 0f, 0f, 76, "sw-ascension");
            AddBoss(KarmaSfxId.SwSummoningEnergy, "SwordWave/SwordSummonLoop.wav", 0.10f, 0f, 0f, 50, "sw-summon");
            AddBoss(KarmaSfxId.SwFinalExplosion, "SwordWave/SwordRainExplosion.wav", 0.88f, 0f, 0f, 94, "sw-detonation");
            AddBoss(KarmaSfxId.GdShieldLaunch, "Guard/ShieldThrow.wav", 0.42f, 0f, 0f, 66, "gd-pattern");
            AddBoss(KarmaSfxId.GdShieldFlight, "Guard/ShieldFlightLoop.wav", 0.24f, 0f, 0f, 62, "gd-flight");
            AddBoss(KarmaSfxId.GdGroundRise, "Guard/GroundEruption.wav", 0.44f, 0f, 0f, 70, "gd-pattern");
            AddBoss(KarmaSfxId.GdDomeSuccess, "Guard/DomeTrialSuccess.wav", 0.5f, 0f, 0f, 88, "gd-pattern");
            AddBoss(KarmaSfxId.GdDomeFailure, "Guard/DomeFailureExplosion.wav", 0.55f, 0f, 0f, 94, "gd-pattern");
            foreach (var id in new[] { KarmaSfxId.SwSummoningEnergy, KarmaSfxId.GdShieldFlight })
            { table[(int)id].Loop = true; table[(int)id].MaxVoices = 1; }
            table[(int)KarmaSfxId.GdGroundRise].MaxVoices = 3;
            Add(KarmaSfxId.MenuMainTheme, "Music/K4RMAMainThemeLoop.wav", 0.22f, 0f, 0f, 1, KarmaSfxBus.Ambience);
            Add(KarmaSfxId.MenuFourGuardiansA, "Music/TitleFourGuardiansALoop.wav", 0.22f, 0f, 0f, 1, KarmaSfxBus.Ambience);
            Add(KarmaSfxId.MenuGuardians, "Music/TitleGuardiansOfK4RMALoop.wav", 0.22f, 0f, 0f, 1, KarmaSfxBus.Ambience);
            Add(KarmaSfxId.MenuFourGuardiansB, "Music/TitleFourGuardiansBLoop.wav", 0.22f, 0f, 0f, 1, KarmaSfxBus.Ambience);
            Add(KarmaSfxId.CombatBossSpinningStars, "Combat/BossStunStars.wav", 0.29f, 0f, 0f, 77, KarmaSfxBus.Gameplay);
            table[(int)KarmaSfxId.CombatBossSpinningStars].Loop = true;
            table[(int)KarmaSfxId.CombatBossSpinningStars].MaxVoices = 1;
            AddBoss(KarmaSfxId.Sw04PlayerShock, "SwordWave/CounterShockToPlayer.wav", 0.48f, 0f, 0f, 84);
            AddBoss(KarmaSfxId.Sw04BossShock, "SwordWave/ParriedShockToBoss.wav", 0.50f, 0f, 0f, 86);
            Add(KarmaSfxId.WaveCopy, "Progression/Wave_Copy.wav", 0.70f, 0f, 0f, 40, KarmaSfxBus.Stinger);
            Add(KarmaSfxId.RiseCopy, "Progression/Rise_Copy.wav", 0.70f, 0f, 0f, 40, KarmaSfxBus.Stinger);
            Add(KarmaSfxId.GuardCopy, "Progression/Guard_Copy.wav", 0.70f, 0f, 0f, 40, KarmaSfxBus.Stinger);
            Add(KarmaSfxId.WaveFalter, "Progression/Wave_Falter.wav", 0.64f, 0f, 0f, 40, KarmaSfxBus.Stinger);
            Add(KarmaSfxId.RiseFalter, "Progression/Rise_Falter.wav", 0.64f, 0f, 0f, 40, KarmaSfxBus.Stinger);
            Add(KarmaSfxId.GuardFalter, "Progression/Guard_Falter.wav", 0.64f, 0f, 0f, 40, KarmaSfxBus.Stinger);
            Add(KarmaSfxId.WaveOmen, "Progression/Wave_Omen.wav", 0.74f, 0f, 0f, 40, KarmaSfxBus.Stinger);
            Add(KarmaSfxId.RiseOmen, "Progression/Rise_Omen.wav", 0.74f, 0f, 0f, 40, KarmaSfxBus.Stinger);
            Add(KarmaSfxId.GuardOmen, "Progression/Guard_Omen.wav", 0.74f, 0f, 0f, 40, KarmaSfxBus.Stinger);
            return table;
        }
    }
}
