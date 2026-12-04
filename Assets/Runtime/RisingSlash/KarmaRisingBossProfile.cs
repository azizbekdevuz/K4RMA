using UnityEngine;
namespace KarmaPrototype
{
    [CreateAssetMenu(menuName = "K4RMA/Bosses/RisingSlash Settings")]
    public sealed class KarmaRisingBossProfile : ScriptableObject
    {
        public KarmaRisingBossSettings settings = new KarmaRisingBossSettings();
        public static KarmaRisingBossSettings LoadSettings()
        {
#if UNITY_EDITOR
            // External balance edits can still be pending when Play Mode starts.
            UnityEditor.AssetDatabase.ImportAsset("Assets/Data/Resources/KarmaRisingBossProfile.asset",
                UnityEditor.ImportAssetOptions.ForceSynchronousImport);
#endif
            var profile = Resources.Load<KarmaRisingBossProfile>("KarmaRisingBossProfile");
            // Each game config gets a private copy; play-mode tuning never edits the asset.
            return profile == null ? new KarmaRisingBossSettings()
                : JsonUtility.FromJson<KarmaRisingBossSettings>(JsonUtility.ToJson(profile.settings));
        }
    }
}
