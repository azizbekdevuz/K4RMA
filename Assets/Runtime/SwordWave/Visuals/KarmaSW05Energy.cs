using UnityEngine;

namespace KarmaPrototype
{
    // SwordWave-only, one draw per layer. Fixed buffers and recycled meshes replace
    // hundreds of particle/line objects; motion never touches gameplay geometry.
    public sealed partial class KarmaSW05Energy : MonoBehaviour
    {
        enum Kind { Form = 1, Fall, Landing, Charge, Detonation, Eruption, Scar, ScarWarning, ScarFade, WardRelease, WardImpact, WardCollapse, Planted, FallWarning, Splinters, GroundStrike }
        sealed class Buffer
        {
            public readonly Mesh mesh;
            public readonly Vector3[] vertices;
            public readonly Color[] colors;
            public readonly int capacity;
            public Splinter[] splinters;
            public LandingSite[] landings;
            public Buffer(int segments)
            {
                capacity = segments; vertices = new Vector3[segments * 4]; colors = new Color[vertices.Length];
                var indices = new int[segments * 6];
                for (int i = 0; i < segments; i++)
                { int n = i * 6, v = i * 4; indices[n] = v; indices[n+1] = v+1; indices[n+2] = v+2; indices[n+3] = v+2; indices[n+4] = v+1; indices[n+5] = v+3; }
                mesh = new Mesh { name = "SW05 recycled energy",
                    indexFormat = segments * 4 > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.MarkDynamic();
                mesh.vertices = vertices; mesh.colors = colors; mesh.triangles = indices;
            }
        }
        static readonly System.Collections.Generic.List<Buffer> spare = new System.Collections.Generic.List<Buffer>(72);
        const int SplinterLimit = 384;
        const string SplinterName = "Sword pooled impact splinters / no damage";
        struct Splinter
        {
            public Vector2 origin, velocity;
            public float born, life, length, left, right, floor, ceiling;
        }
        int splinterCount, splinterFrame = -1;
        const string LandingName = "SW05 batched grounded landings / no damage";
        const float LandingSeconds = 0.34f;
        struct LandingSite { public Vector2 at, axis; public float width, born; public int seed; }
        int landingCount, sampledFrame = -1;
        static int nextSeed;
        static readonly Color Blue = new Color(0.28f, 0.49f, 0.80f), White = new Color(0.84f, 0.95f, 1.08f);
        KarmaGame game; Transform follow; KarmaSW05RainBlade rain;
        SpriteRenderer bladePicture;
        MeshRenderer display; MeshFilter filter; Buffer buffer;
        Kind kind; Vector2 at, size; Vector3[] sites, zones;
        struct ElectricSite
        {
            public Vector2 foot, hilt;
            public float width;
        }
        KarmaEnemy warningOwner;
        SpriteRenderer[] fallMarks;
        KarmaAerialSwordPlanner.Shot[] fallShots;
        KarmaSW05RainBlade[] fallBlades;
        float formationWarning;
        int[] fallGroup, fallUrgent;
        Vector2[] chargeFeet, chargeHilts;
        KarmaSW05RainBlade[] chargeSwords;
        const float DetonationVisualSeconds = 0.48f;
        SpriteRenderer[] plantedPictures;
        int plantedCount;
        const string PlantedName = "SW05 planted electrical lattice / no damage";
        float age, life; int count, seed, scarSiteCount;
        int detonationFrame = -1;
        float charge,scarFloor;
        public bool Detonated => kind == Kind.Detonation;
        public bool CapacityExceeded { get; private set; }
        public float Age => age;
        // Separate from sword tint, material radiance and final explosion power.
        [Range(0,2)] public float AuraIntensity = 1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        { foreach (var b in spare) if (b.mesh != null) Object.Destroy(b.mesh); spare.Clear(); nextSeed = 0; }
        static KarmaSW05Energy Create(Transform root, KarmaGame game, Kind kind, float life, int segments = 256)
        {
            var go = new GameObject("SW05 " + kind + " animated energy / no damage"); go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var fx = go.AddComponent<KarmaSW05Energy>(); fx.game = game; fx.kind = kind; fx.life = life; fx.seed = ++nextSeed;
            for (int i = spare.Count - 1; i >= 0; i--)
                if (spare[i].capacity == segments && spare[i].mesh != null)
                { fx.buffer = spare[i]; spare.RemoveAt(i); break; }
            if (fx.buffer == null) fx.buffer = new Buffer(segments);
            fx.filter = go.AddComponent<MeshFilter>(); fx.filter.sharedMesh = fx.buffer.mesh;
            fx.display = go.AddComponent<MeshRenderer>(); fx.display.sharedMaterial = KarmaArtResource.Load<Material>("SwordWave/SW05/SW05Celestial");
            var properties = new MaterialPropertyBlock(); properties.SetFloat("_Mode",6); fx.display.SetPropertyBlock(properties);
            fx.display.sortingOrder = kind == Kind.Charge ? 28 : 30;
            fx.display.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; fx.display.receiveShadows = false;
            fx.Upload(); return fx;
        }
        float Noise(int index)
        { float v = Mathf.Sin(index * 127.1f + seed * 0.013f) * 43758.5453f; return v - Mathf.Floor(v); }
        static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        void Quad(Vector2 a, Vector2 b, float width, Color tint)
        {
            if (count >= buffer.capacity) { CapacityExceeded=true;return; }
            Vector2 d = b - a, n = new Vector2(-d.y, d.x).normalized * width;
            int v = count++ * 4;
            buffer.vertices[v] = a-n; buffer.vertices[v+1] = a+n; buffer.vertices[v+2] = b-n; buffer.vertices[v+3] = b+n;
            for (int i = 0; i < 4; i++) buffer.colors[v+i] = tint;
        }
        void Line(Vector2 a, Vector2 b, float width, float alpha)
        { var c = Blue; c.a = alpha * 0.32f; Quad(a,b,width*2.4f,c); c = White; c.a = alpha; Quad(a,b,width*0.38f,c); }
        void Shard(Vector2 p, Vector2 direction, float length, float alpha)
        {
            for (int layer = 0; layer < 2; layer++)
            {
                if (count >= buffer.capacity) { CapacityExceeded=true;return; }
                float width = length * (layer == 0 ? 0.12f : 0.035f);
                Vector2 n = new Vector2(-direction.y,direction.x)*width;
                int v = count++*4;
                buffer.vertices[v] = p-n; buffer.vertices[v+1] = p+n;
                buffer.vertices[v+2] = buffer.vertices[v+3] = p+direction*length;
                Color c = layer == 0 ? Blue : White; c.a = alpha*(layer == 0 ? 0.5f : 1);
                for (int i = 0; i < 4; i++) buffer.colors[v+i] = c;
            }
        }
        void SwordShard(Vector2 p,Vector2 axis,float length,float alpha)
        {
            Shard(p,axis,length,alpha);
            var n=new Vector2(-axis.y,axis.x);
            Line(p+axis*length*0.16f-n*length*0.12f,p+axis*length*0.16f+n*length*0.12f,length*0.025f,alpha);
        }
        void Bolt(Vector2 a, Vector2 b, float width, float alpha, int id)
        {
            Vector2 n = new Vector2(-(b-a).y, (b-a).x).normalized;
            Vector2 p = a; int flicker = Mathf.FloorToInt(age * 35);
            for (int i = 1; i <= 6; i++)
            {
                Vector2 q = Vector2.Lerp(a,b,i/6f) + n * (i==6 ? 0 : (Noise(id*71+i+flicker*43)-0.5f)*0.42f);
                Line(p,q,width,alpha); p=q;
            }
        }
        void Ring(Vector2 center, Vector2 radius, float turn, float alpha, int steps = 32)
        {
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2 / steps + turn, b = (i+0.82f) * Mathf.PI * 2 / steps + turn;
                Line(center+Vector2.Scale(Direction(a),radius),center+Vector2.Scale(Direction(b),radius),0.025f,alpha);
            }
        }
        void Burst(Vector2 p, float width, float t, bool final, int id)
        {
            float fade = (1-t)*(1-t), travel = 1-Mathf.Pow(1-t,3);
            Ring(p,new Vector2(width*(0.25f+travel*0.9f),0.10f+travel*(final?0.65f:0.38f)),0,fade,final?20:24);
            // Thin horizontal ground fractures and short angular fragments.
            // The filled damage flash stays low; these separated sparks are decoration.
            for (int i = 0; i < (final?10:7); i++)
            {
                float a = (0.10f+Noise(i+id)*0.8f)*Mathf.PI;
                Vector2 direction = Direction(a), q = p+Vector2.Scale(direction,new Vector2(width,final?5:1.8f))*travel;
                if (final) Shard(q,direction,(0.9f+Noise(i+id+30)*1.1f)*fade,fade);
                else Shard(q,direction,(0.6f+Noise(i+id)*0.65f)*(1-t),fade);
            }
            if (final)
                Bolt(p,p+new Vector2((Noise(id+99)-0.5f)*width*0.7f,2.4f+Noise(id+100)*1.4f),
                    0.12f,Mathf.Exp(-t*6),id+300);
            else Bolt(p,p+new Vector2((Noise(id+9)-0.5f)*width*0.4f,2.3f),0.095f,fade,id+400);
            if (t < 0.45f)
                for (int side = -1; side <= 1; side+=2)
                {
                    // A stable branched fracture grows outwards; its brightness
                    // flickers, but the crack itself does not jump every frame.
                    Vector2 end = p+new Vector2(side*width*(0.3f+travel*0.45f),0.12f);
                    Vector2 elbow = Vector2.Lerp(p,end,0.55f)+Vector2.up*0.16f;
                    Line(p,elbow,0.055f,fade); Line(elbow,end,0.04f,fade);
                    Line(elbow,elbow+new Vector2(side*width*0.16f,-0.1f),0.025f,fade);
                }
        }
        void Upload()
        {
            // Disabling an owner returns its buffer immediately, including when
            // teardown happens inside the current update. Never upload a released mesh.
            if (buffer == null || buffer.mesh == null) return;
            buffer.mesh.SetVertices(buffer.vertices); buffer.mesh.SetColors(buffer.colors);
            var bounds = new Bounds(new Vector3(KarmaStage.ArenaCenter,12,0),new Vector3(100,60,4));
            buffer.mesh.SetSubMesh(0,new UnityEngine.Rendering.SubMeshDescriptor(0,count*6) { bounds = bounds, vertexCount = count*4 },
                UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices);
            buffer.mesh.bounds = bounds;
        }
        void LateUpdate()
        {
            if (game == null || game.Phase != RunPhase.Combat || buffer == null)
            { Destroy(gameObject); return; }
            if(kind==Kind.FallWarning&&!HasFallWarnings()){gameObject.SetActive(false);Destroy(gameObject);return;}
            if (game.Paused) return;
            if ((kind != Kind.Detonation || Time.frameCount != detonationFrame)
                && (kind != Kind.Splinters || Time.frameCount != splinterFrame)) age += Time.deltaTime;
            sampledFrame=Time.frameCount;
            if (kind == Kind.Form || kind == Kind.Fall || kind == Kind.Scar)
            {
                if (follow == null || !follow.gameObject.activeInHierarchy || rain != null && rain.Landed)
                { Destroy(gameObject); return; }
            }
            else if (age >= life && kind != Kind.Charge) { Destroy(gameObject); return; }
            count = 0;CapacityExceeded=false;
            if(kind==Kind.Splinters)
            {
                SplinterEnergy();
                if(splinterCount==0){gameObject.SetActive(false);Destroy(gameObject);return;}
                // Expiry or pattern interruption returns the mesh and fragment
                // storage together; no empty effect remains after recovery.
            }
            else if(kind==Kind.Landing)
            {
                LandingEnergy();
                if(landingCount==0){gameObject.SetActive(false);Destroy(gameObject);return;}
            }
            else if(kind==Kind.GroundStrike)GroundStrikeEnergy();
            else if(kind==Kind.FallWarning)FallingWarnings();
            else if (kind == Kind.Form || kind == Kind.Fall) BladeEnergy();
            else if (kind == Kind.Planted) PlantedEnergy();
            else if(kind==Kind.Scar||kind==Kind.ScarWarning||kind==Kind.ScarFade)ScarEnergy();
            else if(kind==Kind.WardRelease||kind==Kind.WardImpact||kind==Kind.WardCollapse)WardEnergy();
            else if(kind==Kind.Eruption && scarSiteCount>0)ScarGroundEnergy();
            else if (kind == Kind.Eruption)
            {
                float t = Mathf.Clamp01(age/life);
                Burst(at,size.x,t,false,seed);
                for (int side = -1; side <= 1; side += 2)
                    Shard(at + new Vector2(side * size.x * 0.25f, 0.1f), new Vector2(side * 0.3f, 1).normalized,
                        2.8f * (1 - t) * (1 - t), 1 - t);
            }
            else
            {
                if (kind == Kind.Charge) RefreshChargeAnchors();
                FinalEnergy();
            }
            Upload();
        }
        void OnDisable()
        {
            if (filter != null) filter.sharedMesh = null;
            if (display != null) display.enabled = false;
            if (buffer == null) return;
            if (spare.Count < 72) spare.Add(buffer); else Object.Destroy(buffer.mesh);
            buffer = null;
        }
        void OnDestroy() { OnDisable(); }
    }

}
