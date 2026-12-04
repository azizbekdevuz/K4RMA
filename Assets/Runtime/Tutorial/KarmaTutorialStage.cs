using System.Collections.Generic;
using UnityEngine;
namespace KarmaPrototype
{
    public static class KarmaTutorialStage
    {
        internal static System.Collections.IEnumerator PreloadArtwork(System.Action<float> progress = null)
        {
#if KARMA_WEB_MOTION_PACKS
            var names = new[] { "01_Dojo_NoMaster", "Master", "TrainingDummy" };
#else
            var names = new[] { "01_Dojo_NoMaster", "04_Boss_Gate", "Master", "TrainingDummy" };
#endif
            var requests = new ResourceRequest[names.Length];
            for (int i = 0; i < names.Length; i++)
                requests[i] = names[i] == "Master" ? Resources.LoadAsync<KarmaArtResource>(PicturePath(names[i]))
                    : KarmaOpeningTextures.Preload(PicturePath(names[i]));
            for (int i = 0; i < requests.Length; i++)
            {
                yield return requests[i];
                progress?.Invoke((i + 1f) / requests.Length);
            }
        }
        static string PicturePath(string name) => name == "Master" ? KarmaArtwork.StageArt + "Master_Idle" : "Tutorial/" + name;
        internal const float MasterSoleInset = 16f / 1312f;
        internal static float MasterGroundCenter(float height) => height * (0.5f - MasterSoleInset);
        // The lower edges of the front planks meet 101 pixels above the texture's bottom edge.
        const float DummyBaseNotchInset = 101f / 1536f;
        public const float RoomWidth = 50;
        internal const float Left = -RoomWidth / 2;
        public const float Right = 75;
        public const float FinalGate = 59;
        public static void Build(KarmaTutorial tutorial, out KarmaTrainingTarget[] targets, out GameObject[] barriers)
        {
            var parent = tutorial.transform;
            Picture(parent, "01_Dojo_NoMaster", new Vector2(0, 9), new Vector2(RoomWidth, RoomWidth * 9 / 16), -30);
#if KARMA_WEB_MOTION_PACKS
            tutorial.StartCoroutine(AddGateWhenReady(parent));
#else
            AddGate(parent);
#endif
            // Place the master on the ground in front of the dojo steps.
            Picture(parent, "Master", new Vector2(-12, MasterGroundCenter(4.8f)), new Vector2(4.39f, 4.8f), 2);
            BuildGround(parent);
            Solid(parent, "수련길 시작", new Vector2(Left, 10), new Vector2(1, 30)).GetComponent<SpriteRenderer>().enabled = false;
            Solid(parent, "수련길 끝", new Vector2(Right, 10), new Vector2(1, 30)).GetComponent<SpriteRenderer>().enabled = false;
            targets = new KarmaTrainingTarget[4]; barriers = new GameObject[4];
            for (int i = 0; i < 4; i++)
            {
                float x = KarmaTutorial.Stations[i];
                float roomEnd = RoomWidth * 0.5f;
                barriers[i] = Solid(parent, "다음 수련길 · " + i, new Vector2(roomEnd - 0.3f, 8), new Vector2(0.6f, 24));
                barriers[i].GetComponent<SpriteRenderer>().enabled = false;
                barriers[i].transform.localScale = Vector3.one;
                barriers[i].GetComponent<BoxCollider2D>().size = new Vector2(0.6f, 24);
                barriers[i].AddComponent<KarmaTutorialGate>().Initialize(tutorial);
                if (i == 0)
                {
                    const float dummyHeight = 5f;
                    float centerY = dummyHeight * (0.5f - DummyBaseNotchInset);
                    var post = Picture(parent, "TrainingDummy", new Vector2(x + 5, centerY), new Vector2(10f / 3, dummyHeight), 2);
                    AddDummyShadow(post);
                    targets[i] = post.gameObject.AddComponent<KarmaTrainingTarget>();
                }
                else targets[i] = targets[0].gameObject.AddComponent<KarmaTrainingTarget>();
                targets[i].Initialize(tutorial, (KarmaTrainingAttack)i);
                targets[i].enabled = false;
            }
        }

        static void AddDummyShadow(SpriteRenderer post)
        {
            const int width = 128, height = 32;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { name = "Training dummy ground shadow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width * 2 - 1;
                    float v = (y + 0.5f) / height * 2 - 1;
                    // The darkest part sits beneath the crossed feet. A softer shadow extends across the dirt.
                    float contact = Mathf.Clamp01(1 - 3.8f * (u + 0.15f) * (u + 0.15f) - 4 * v * v);
                    float diffuse = Mathf.Clamp01(1 - u * u - v * v);
                    float alpha = 0.56f * contact * contact + 0.32f * diffuse * diffuse;
                    pixels[y * width + x] = new Color32(40, 26, 23, (byte)Mathf.RoundToInt(255 * alpha));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.425f, 0.5f), width, 0, SpriteMeshType.FullRect);
            var body = post.sprite.bounds;
            var foot = new Vector2(body.center.x, body.min.y + body.size.y * DummyBaseNotchInset);
            var size = new Vector2(body.size.x * 1.35f, body.size.y * 0.18f / sprite.bounds.size.y);
            var shadow = KarmaVisuals.Box(post.transform, "Ground shadow", foot, size, Color.white, post.sortingOrder - 1);
            shadow.sprite = sprite;
            shadow.gameObject.AddComponent<KarmaTutorialResources>().Own(sprite, texture);
        }

        static void AddGate(Transform parent)
            => Picture(parent, "04_Boss_Gate", new Vector2(RoomWidth, 9), new Vector2(RoomWidth, RoomWidth * 9 / 16), -30);

#if KARMA_WEB_MOTION_PACKS
        static System.Collections.IEnumerator AddGateWhenReady(Transform parent)
        {
            while (!KarmaWebMotionPacks.Check(KarmaWebMotionPacks.Training, out _, out _)) yield return null;
            AddGate(parent);
        }
#endif
        static void BuildGround(Transform parent)
        {
            float left = -26;
            for (int i = 0; i < 2; i++)
            {
                float right = i == 1 ? Right : (i + 0.5f) * RoomWidth;
                float width = right - left + 0.2f;
                Solid(parent, "Ground · " + i, new Vector2((left + right) / 2, -0.7f), new Vector2(width, 1.4f))
                    .GetComponent<SpriteRenderer>().enabled = false;
                left = right;
            }
        }
        static GameObject Solid(Transform parent, string name, Vector2 at, Vector2 size)
        {
            var sr = KarmaVisuals.Box(parent, name, at, size, new Color(0.2f, 0.23f, 0.28f), 0);
            sr.gameObject.AddComponent<KarmaSurface>(); sr.gameObject.AddComponent<BoxCollider2D>(); return sr.gameObject;
        }
        internal static SpriteRenderer Picture(Transform parent, string name, Vector2 at, Vector2 size, int order)
        {
            if (name == "Master")
            {
                var idle = KarmaArtwork.StageIdle("Master");
                var renderer = KarmaVisuals.Box(parent, name, at - Vector2.up * MasterGroundCenter(size.y), Vector2.one, Color.white, order);
                renderer.sprite = idle;
                renderer.transform.localScale = Vector3.one * (size.y / (idle.rect.height / idle.pixelsPerUnit));
                return renderer;
            }
            var texture = KarmaOpeningTextures.Get(PicturePath(name));
            if (texture == null) throw new System.InvalidOperationException("Missing tutorial artwork: " + name);
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect);
            var sr = KarmaVisuals.Box(parent, name, at, Vector2.one, Color.white, order);
            sr.sprite = sprite; sr.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1);
            parent.gameObject.AddComponent<KarmaTutorialResources>().Own(sprite);
            return sr;
        }
    }
    public sealed class KarmaTutorialResources : MonoBehaviour
    {
        readonly List<Object> owned = new List<Object>();
        public void Own(params Object[] objects) { owned.AddRange(objects); }
        void OnDestroy() { foreach (var item in owned) if (item != null) Destroy(item); }
    }
}
