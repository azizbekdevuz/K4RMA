using UnityEngine;

namespace KarmaPrototype
{
    // Presentation and collision roof for GD05.
    public sealed partial class KarmaGuardDome : MonoBehaviour
    {
        const int ArcSegments = 256;
        Color gold = new Color(1, 0.78f, 0.43f);
        KarmaGame game;
        Sprite fillShape;
        SpriteRenderer fill;
        LineRenderer floor;
        Mesh rimShape, pressureShape;
        MeshRenderer rim, pressureFlash;
        Vector3[] rimVertices;
        Color[] rimColors;
        float rimWidth = -1;
        MaterialPropertyBlock lightProperties;
        MeshRenderer[] junctionFlares;
        SpriteRenderer[] ornaments;
        Vector3[] ornamentHomes;
        LineRenderer[] releaseMotes, releaseThreads;
        LineRenderer[] cracks, crackGlows, fragmentEdges, fragmentGlows, blastRays;
        Vector2[][] crackPaths;
        float[][] crackDistances;
        // Seconds within the existing warning; children start after their parent reaches the junction.
        readonly float[] crackStarts = { 0, 0.12f, 0.02f, 0.12f, 0.28f, 0.04f, 0.13f, 0.28f, 0.25f, 0.25f, 0.28f, 0.30f, 0.26f, 0.29f, 0.28f, 0.38f, 0.42f, 0.30f, 0.43f, 0.45f, 0.37f };
        readonly float[] crackDurations = { 0.12f, 0.12f, 0.10f, 0.12f, 0.16f, 0.09f, 0.12f, 0.17f, 0.22f, 0.23f, 0.19f, 0.17f, 0.21f, 0.20f, 0.12f, 0.11f, 0.08f, 0.12f, 0.07f, 0.05f, 0.12f };
        Vector2[][] platePaths;
        LineRenderer[] fragmentHairlines;
        Transform[] fragments;
        Vector2[] fragmentHomes;
        SpriteRenderer[] fragmentFaces;
        Sprite[] fragmentShapes;
        SpriteRenderer blast, blastGlow;
        LineRenderer shock, groundShock;
        float warningAge;
        EdgeCollider2D roof;
        float age, dissolveAge;
        bool dissolving, warning, exploding;
        public float Radius { get; private set; }

        public static KarmaGuardDome Create(KarmaGame game, Transform parent, Vector2 center, float radius)
        {
            var root = new GameObject("GD05 금빛 봉인진");
            root.transform.SetParent(parent, false); root.transform.localPosition = center;
            var dome = root.AddComponent<KarmaGuardDome>();
            dome.game = game; dome.Radius = radius; dome.Build();
            return dome;
        }
        Vector2 Arc(float angle, float radius) { return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius; }
        LineRenderer Line(string name, Transform parent, Vector2[] points, float width, int order)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false; line.positionCount = points.Length;
            line.widthMultiplier = width; line.numCornerVertices = 2; line.numCapVertices = 2;
            line.sharedMaterial = KarmaCombatVFX.GlowMaterial != null ? KarmaCombatVFX.GlowMaterial : KarmaVisuals.DefaultMaterial;
            line.sortingOrder = order;
            for (int i = 0; i < points.Length; i++) line.SetPosition(i, points[i]);
            Tint(line, 0.8f); return line;
        }
        void Tint(LineRenderer line, float alpha)
        { line.startColor = line.endColor = new Color(gold.r, gold.g, gold.b, alpha); }
        Vector2[] ArcPoints(float radius, float first, float last, int samples)
        {
            var points = new Vector2[samples];
            for (int i = 0; i < samples; i++) points[i] = Arc(Mathf.Lerp(first, last, i / (float)(samples - 1)), radius);
            return points;
        }
        void Build()
        {
            lightProperties = new MaterialPropertyBlock();
            fill = KarmaVisuals.Box(transform, "보호막 반투명 내부", Vector2.up * Radius / 2,
                new Vector2(Radius * 2, Radius), Color.white, 1);
            fillShape = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * 0.5f, 1);
            fillShape.name = "GD05 semicircle fill";
            var vertices = new Vector2[ArcSegments + 2]; var triangles = new ushort[ArcSegments * 3];
            vertices[0] = new Vector2(0.5f, 0);
            for (int i = 0; i <= ArcSegments; i++)
            {
                float a = Mathf.PI * i / ArcSegments;
                vertices[i + 1] = new Vector2(Mathf.Clamp01(0.5f + Mathf.Cos(a) * 0.5f), Mathf.Clamp01(Mathf.Sin(a)));
                if (i < ArcSegments) { triangles[i * 3] = 0; triangles[i * 3 + 1] = (ushort)(i + 1); triangles[i * 3 + 2] = (ushort)(i + 2); }
            }
            fillShape.OverrideGeometry(vertices, triangles); fill.sprite = fillShape;
            var fillProperties = new MaterialPropertyBlock(); fillProperties.SetTexture("_MainTex", Texture2D.whiteTexture); fill.SetPropertyBlock(fillProperties);
            BuildRim();
            var roofPoints = ArcPoints(Radius, 0, Mathf.PI, 65);
            roof = gameObject.AddComponent<EdgeCollider2D>(); roof.points = roofPoints;
            gameObject.AddComponent<KarmaSurface>();
            floor = Line("결계 바닥선", transform, new[] { Vector2.left * Radius, Vector2.right * Radius }, KarmaSpace.Units(0.04f), 4);
            BuildOrnaments();
            Paint();
        }

        MeshRenderer MeshLayer(string name, Mesh shape, int order)
        {
            var node = new GameObject(name); node.transform.SetParent(transform, false);
            node.AddComponent<MeshFilter>().sharedMesh = shape;
            var renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = KarmaCombatVFX.GlowMaterial; renderer.sortingOrder = order;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false;
            lightProperties.Clear(); lightProperties.SetTexture("_MainTex", Texture2D.whiteTexture);
            lightProperties.SetColor("unity_SpriteColor", Color.white); lightProperties.SetVector("unity_SpriteProps", new Vector4(1, 1, 0, 0));
            lightProperties.SetColor("_Color", Color.white); renderer.SetPropertyBlock(lightProperties);
            return renderer;
        }
        void BuildRim()
        {
            // Three continuous ribbons: outer halo, outer core and inner core. Transparent edge rows
            // soften subpixel coverage without changing camera AA or the 65-point collision roof.
            int count = (ArcSegments + 1) * 4 * 3;
            rimVertices = new Vector3[count]; rimColors = new Color[count];
            var uv = new Vector2[count]; var triangles = new int[ArcSegments * 3 * 3 * 6];
            for (int i = 0; i < count; i++) uv[i] = Vector2.one * 0.5f;
            int triangle = 0;
            for (int band = 0; band < 3; band++) for (int i = 0; i < ArcSegments; i++) for (int row = 0; row < 3; row++)
            {
                int a = band * (ArcSegments + 1) * 4 + i * 4 + row, b = a + 4;
                triangles[triangle++] = a; triangles[triangle++] = b; triangles[triangle++] = a + 1;
                triangles[triangle++] = a + 1; triangles[triangle++] = b; triangles[triangle++] = b + 1;
            }
            rimShape = new Mesh { name = "GD05 continuous feathered semicircle" }; rimShape.MarkDynamic();
            rimShape.vertices = rimVertices; rimShape.uv = uv; rimShape.triangles = triangles;
            rim = MeshLayer("Continuous golden semicircle", rimShape, 12);
        }
        void PaintRim(float fade, float pulse, bool release)
        {
            float t = Mathf.Clamp01(dissolveAge / 0.4f);
            float flash = release ? Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI) : 0;
            float width = 1 + flash * 1.1f; bool resize = !Mathf.Approximately(width, rimWidth);
            for (int band = 0; band < 3; band++) for (int i = 0; i <= ArcSegments; i++)
            {
                float angle = Mathf.PI * i / ArcSegments;
                float radius = Radius * (band == 2 ? 0.985f : 1);
                float half = band == 0 ? Radius * 0.003f : KarmaSpace.Units(band == 1 ? 0.0175f : 0.0125f) * width;
                float feather = Radius * (band == 0 ? 0.007f : 0.0015f);
                var color = release ? new Color(1, 0.92f, 0.68f) : gold;
                float alpha = release ? (band == 2 ? (0.4f + flash * 0.45f) * (1 - Mathf.Clamp01(t / 0.65f)) : 1 - ReleaseAt(angle, t))
                    : (band == 2 ? 0.4f : 0.75f + pulse * 0.2f) * fade;
                if (band == 0) { color = new Color(1, 0.44f, 0.08f); alpha *= 0.18f; }
                for (int row = 0; row < 4; row++)
                {
                    int index = band * (ArcSegments + 1) * 4 + i * 4 + row;
                    if (resize)
                    {
                        float offset = row == 0 ? -half - feather : row == 1 ? -half : row == 2 ? half : half + feather;
                        rimVertices[index] = Arc(angle, radius + offset);
                    }
                    color.a = row == 0 || row == 3 || exploding ? 0 : alpha;
                    rimColors[index] = color;
                }
            }
            if (resize) { rimShape.vertices = rimVertices; rimShape.RecalculateBounds(); rimWidth = width; }
            rimShape.colors = rimColors;
        }

        void BuildOrnaments()
        {
            var seal = KarmaArtResource.First("Guard/Effects/GD05_GoldenSeal");
            var foot = KarmaArtResource.First("Guard/Effects/GD05_GoldenFoot");
            if (seal == null || foot == null) throw new System.InvalidOperationException("GD05 golden seal artwork missing");
            ornaments = new SpriteRenderer[10]; ornamentHomes = new Vector3[10];
            for (int i = 0; i < 7; i++)
            {
                float angle = Mathf.PI * (i + 1) / 8;
                AddOrnament(i, seal, Arc(angle, Radius), Radius * (i == 3 ? 0.19f : 0.12f), angle * Mathf.Rad2Deg - 90);
            }
            AddOrnament(7, seal, Vector2.zero, Radius * 0.23f, 0);
            AddOrnament(8, foot, Vector2.left * Radius, Radius * 0.19f, 0);
            AddOrnament(9, foot, Vector2.right * Radius, Radius * 0.19f, 0);
            ornaments[9].flipX = true;
        }
        void AddOrnament(int index, Sprite sprite, Vector2 at, float width, float angle)
        {
            var node = new GameObject("Golden seal ornament " + index); node.transform.SetParent(transform, false);
            node.transform.localPosition = at; node.transform.localRotation = Quaternion.Euler(0, 0, angle);
            node.transform.localScale = Vector3.one * (width / sprite.bounds.size.x);
            var renderer = node.AddComponent<SpriteRenderer>(); renderer.sprite = sprite;
            renderer.sortingOrder = 13; KarmaVisuals.ApplyMaterial(renderer);
            var properties = new MaterialPropertyBlock(); renderer.GetPropertyBlock(properties);
            properties.SetTexture("_MainTex", sprite.texture); renderer.SetPropertyBlock(properties);
            ornaments[index] = renderer; ornamentHomes[index] = at;
        }
        public void WarnFailure()
        {
            warning = true; warningAge = 0; gold = new Color(1, 0.42f, 0.08f);
            if (cracks == null) BuildFailure();
            Paint();
        }
        public void Explode()
        {
            if (cracks == null) BuildFailure();
            exploding = true; Dissolve();
        }
        void Update()
        {
            if (game == null || game.Paused) return;
            age += Time.deltaTime;
            if (warning && !exploding) warningAge += Time.deltaTime;
            if (dissolving) dissolveAge += Time.deltaTime;
            Paint();
        }
        void Paint()
        {
            float fade = 1 - Mathf.Clamp01(dissolveAge / 0.4f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(age * (warning ? 18 : 3));
            float opacity = exploding ? 0.45f : warning ? 0.09f + pulse * 0.08f : 0.035f + pulse * 0.015f;
            fill.color = new Color(gold.r, gold.g, gold.b, opacity * fade);
            bool releasing = dissolving && !exploding && !warning && releaseMotes != null;
            if (!releasing) PaintRim(fade, pulse, false);
            Tint(floor, 0.5f * fade);
            if (ornaments != null) for (int i = 0; i < ornaments.Length; i++)
            {
                var color = warning ? new Color(1, 0.28f, 0.08f) : Color.white;
                color.a = (0.82f + pulse * 0.12f) * fade;
                ornaments[i].color = color;
                ornaments[i].transform.localPosition = ornamentHomes[i] * (exploding ? 1 + dissolveAge * 1.5f : 1);
            }
            if (releasing) PaintRelease();
            if ((warning || exploding) && cracks != null) PaintFailure();
        }
        void OnDestroy()
        {
            if (fillShape != null) { if (Application.isPlaying) Destroy(fillShape); else DestroyImmediate(fillShape); }
            if (rimShape != null) { if (Application.isPlaying) Destroy(rimShape); else DestroyImmediate(rimShape); }
            if (pressureShape != null) { if (Application.isPlaying) Destroy(pressureShape); else DestroyImmediate(pressureShape); }
            if (fragmentShapes != null) foreach (var shape in fragmentShapes)
                if (shape != null) { if (Application.isPlaying) Destroy(shape); else DestroyImmediate(shape); }
        }
    }
}
