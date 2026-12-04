using System;
using System.Collections.Generic;
using UnityEngine;

namespace KarmaPrototype
{
    public static class KarmaOpeningTextures
    {
        public static IReadOnlyList<string> ResourcePaths { get; } = Array.AsReadOnly(new[] {
            "UI/K4RMAStartup", "UI/MenuBackground", "Tutorial/01_Dojo_NoMaster", "Tutorial/04_Boss_Gate"
        });

#if KARMA_WEB_MOTION_PACKS
        static readonly Dictionary<string, Texture2D> decoded = new Dictionary<string, Texture2D>();
        static string EncodedPath(string key)
        {
            foreach (string screen in ResourcePaths)
                if (screen == key) return "KarmaWebOpening/Screens/" + key.Substring(key.LastIndexOf('/') + 1);
            return null;
        }
#endif

        internal static ResourceRequest Preload(string key)
        {
#if KARMA_WEB_MOTION_PACKS
            if (EncodedPath(key) is string path) return Resources.LoadAsync<TextAsset>(path);
#endif
            return Resources.LoadAsync<Texture2D>(key);
        }

        internal static Texture2D Get(string key)
        {
#if KARMA_WEB_MOTION_PACKS
            if (EncodedPath(key) is string path)
            {
                if (decoded.TryGetValue(key, out var cached)) return cached;
                var bytes = KarmaArtResource.LoadDirect<TextAsset>(path);
                if (bytes == null) throw new InvalidOperationException("Missing opening artwork: " + key);
                var texture = new Texture2D(2, 2, TextureFormat.RGB24, false, false) {
                    name = key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
                };
                bool loaded = ImageConversion.LoadImage(texture, bytes.bytes, true);
                Resources.UnloadAsset(bytes);
                if (!loaded)
                {
                    UnityEngine.Object.Destroy(texture);
                    throw new InvalidOperationException("Invalid opening artwork: " + key);
                }
                decoded.Add(key, texture);
                return texture;
            }
#endif
            return Resources.Load<Texture2D>(key);
        }

        internal static void Release(string key, Texture2D texture)
        {
            if (texture == null) return;
#if KARMA_WEB_MOTION_PACKS
            if (decoded.Remove(key))
            {
                UnityEngine.Object.Destroy(texture);
                return;
            }
#endif
            Resources.UnloadAsset(texture);
        }
    }
}
