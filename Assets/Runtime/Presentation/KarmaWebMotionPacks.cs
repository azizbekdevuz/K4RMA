using System;

namespace KarmaPrototype
{
    public static class KarmaWebMotionPacks
    {
        internal const string Arena = "arena";
        public const string Training = "training";
        public const string GateScreen = "KarmaWebOpening/Screens/04_Boss_Gate";

        public static string ForForm(string form)
        {
            if (form.StartsWith("Wave", StringComparison.Ordinal)) return "wave";
            if (form.StartsWith("Rise", StringComparison.Ordinal)) return "rise";
            if (form.StartsWith("Ward", StringComparison.Ordinal)) return "ward";
            if (form == "Neutral" || form == "Master") return Arena;
            return null;
        }

        public static string ForKey(string key)
        {
            if (key is GateScreen or "Shared/Effects/ParrySuccess") return Training;
            if (key is "UI/KarmaHangul" or "UI/Components" or "Shared/Effects/Hit"
                or "KarmaArtworkSettings" or "KarmaSpriteLibrary" or "KarmaSfxLibrary"
                || key is "Shared/Props" or "Shared/ReferencePoses" or "Shared/Effects/Personalization" or "Shared/Effects/Guardian" or "Shared/Effects/StunStars" or "Shared/Effects/Parry"
                || key.StartsWith("Guard/", StringComparison.Ordinal)
                || key.StartsWith("RisingSlash/", StringComparison.Ordinal)
                || key.StartsWith("Backgrounds/", StringComparison.Ordinal)
                || key.StartsWith("SwordWave/Growth/", StringComparison.Ordinal)
                || key.StartsWith("SwordWave/Shared/", StringComparison.Ordinal)
                || key.StartsWith("SwordWave/SW03/", StringComparison.Ordinal)
                || key.StartsWith("SwordWave/SW05/", StringComparison.Ordinal)) return Arena;
            const string motions = KarmaMotionArt.Root;
            if (key.StartsWith(motions, StringComparison.Ordinal))
            {
                int end = key.IndexOf('/', motions.Length);
                if (end < 0) return null;
                string form = key.Substring(motions.Length, end - motions.Length);
                if (form != "Player") return ForForm(form);
                return key.Substring(end + 1) switch
                {
                    "SwordWave" or "Rising" or "Riposte" or "Parry" or "Guard" or "ParrySuccess" => Training,
                    "AirHorizontal" or "AirDiagonal" or "AirDown" or "AirUp" or "Draw" or "Sheathe" or "GD04AirborneHit" or "Death" or "PersonalizeWave" or "PersonalizeRising" or "PersonalizeGuard" or "Pierce" or
                    "PierceUp" or "PierceDiagonal" or "PierceDown" or "AirHover" or "Kneel" or
                    "StandFromKneel" or "Salute" or "Hurt" or "StunStart" or "StunLoop" or "StunRecovery" or
                    "ShockStart" or "ShockLoop" or "ShockRecovery" or "Knockback" or "AirKnockback" or
                    "AirborneRise" or "AirborneApex" or "AirborneFall" or "Knockdown" or "DownLoop" or "GetUp" => Arena,
                    _ => null
                };
            }
            if (key.StartsWith(KarmaArtwork.StageArt, StringComparison.Ordinal))
                return key == KarmaArtwork.StageArt + "Master_Idle" || key == KarmaArtwork.StageArt + "Player_Idle" ? null : Arena;
            if (key.StartsWith("BossArtwork/", StringComparison.Ordinal)) return Arena;
            if (key.StartsWith("SwordWave/", StringComparison.Ordinal)) return "wave";
            return null;
        }

#if KARMA_WEB_MOTION_PACKS
        static readonly System.Collections.Generic.Dictionary<string, Download> packs = new();

        sealed class Download
        {
            internal UnityEngine.Networking.UnityWebRequest Request;
            internal UnityEngine.AssetBundle Bundle;
            internal bool Failed;
        }

        static string ForEssence(Essence essence) => essence switch
        {
            Essence.SwordWave => "wave",
            Essence.RisingSlash => "rise",
            Essence.Guard => "ward",
            _ => throw new ArgumentOutOfRangeException(nameof(essence))
        };

        internal static void Begin(Essence essence) => Begin(ForEssence(essence));

        internal static void Begin(string name)
        {
            if (packs.TryGetValue(name, out var existing) && !existing.Failed) return;
            string url = UnityEngine.Application.streamingAssetsPath + "/encounters/" + name + ".bundle";
            var request = UnityEngine.Networking.UnityWebRequestAssetBundle.GetAssetBundle(url);
            request.timeout = name == Arena ? 300 : 180;
            packs[name] = new Download { Request = request };
            request.SendWebRequest();
        }

        internal static bool Check(Essence essence, out bool failed, out float progress)
            => Check(ForEssence(essence), out failed, out progress);

        internal static bool Check(string name, out bool failed, out float progress)
        {
            var item = packs[name];
            if (item.Request != null && item.Request.isDone)
            {
                if (item.Request.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                    item.Bundle = UnityEngine.Networking.DownloadHandlerAssetBundle.GetContent(item.Request);
                item.Failed = item.Bundle == null;
                if (item.Failed)
                    UnityEngine.Debug.LogWarning("K4RMA encounter download: " + item.Request.error);
                item.Request.Dispose();
                item.Request = null;
            }
            failed = item.Failed;
            progress = item.Bundle != null ? 1f : UnityEngine.Mathf.Max(0f, item.Request?.downloadProgress ?? 0f);
            return item.Bundle != null;
        }

        internal static UnityEngine.AssetBundle Get(string form) => Loaded(ForForm(form));

        internal static UnityEngine.AssetBundle ForResource(string key) => Loaded(ForKey(key));
        static UnityEngine.AssetBundle Loaded(string name)
            => name != null && packs.TryGetValue(name, out var pack) ? pack.Bundle : null;
#endif
    }
}
