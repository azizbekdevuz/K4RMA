using System;
using UnityEngine;

namespace KarmaPrototype
{
    // One resource per logical key keeps motion preloads independent of the physical art folders.
    public sealed class KarmaArtResource : ScriptableObject
    {
        public UnityEngine.Object asset;
        public Sprite[] frames;

        public static Sprite[] Frames(string key) => Resolve(key)?.frames ?? Array.Empty<Sprite>();
        public static Sprite First(string key)
        {
            var sprites = Frames(key);
            return sprites.Length > 0 ? sprites[0] : null;
        }
        public static T Load<T>(string key) where T : UnityEngine.Object => Resolve(key)?.asset as T;

        static KarmaArtResource Resolve(string key) => LoadDirect<KarmaArtResource>(key);

        public static T LoadDirect<T>(string key) where T : UnityEngine.Object
        {
#if KARMA_WEB_MOTION_PACKS
            if (KarmaWebMotionPacks.ForResource(key) is AssetBundle pack && pack.Contains(key))
                return pack.LoadAsset<T>(key);
#endif
            return Resources.Load<T>(key);
        }
    }
}
