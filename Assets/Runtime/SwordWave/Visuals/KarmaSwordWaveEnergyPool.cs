using UnityEngine;

namespace KarmaPrototype
{
    enum SwordEnergyPhase { Charge, Flight, Release, Impact, Dissipate, ChargeRelease }

    // Only SW01/SW02 rent these rigs. One additive draw per rig combines soft
    // blade-local lightning, directional cuts and a bounded spark simulation.
    // All buffers are allocated during the first charge, never during flight.
    [DefaultExecutionOrder(370)]
    sealed partial class KarmaSwordWaveEnergyPool : MonoBehaviour
    {
        const int Capacity = 8;
        readonly Rig[] rigs = new Rig[Capacity];
        KarmaGame game;
        uint serial;
        public static KarmaSwordWaveEnergyPool For(KarmaGame game)
        {
            var pool = game.World.GetComponent<KarmaSwordWaveEnergyPool>();
            if (pool != null) return pool;
            pool = game.World.gameObject.AddComponent<KarmaSwordWaveEnergyPool>();
            pool.game = game;
            for (int i = 0; i < Capacity; i++) pool.rigs[i] = new Rig(game.World, i);
            return pool;
        }
        public Rig Rent(KarmaEnemy owner, SwordEnergyPhase phase, bool heavy, bool aiming, Vector2 size,
            float facing, Vector3 at, int layer, int order)
        {
            foreach (var rig in rigs)
                if (!rig.Active)
                {
                    rig.Begin(owner, phase, heavy, aiming, size, facing, at, layer, order, ++serial);
                    return rig;
                }
            // Keep existing sprites readable if an unusually crowded frame
            // exhausts the cosmetic budget; never evict a live attack's cue.
            return null;
        }
        public void Return(Rig rig) { rig.Stop(); }
        void LateUpdate()
        {
            foreach (var rig in rigs)
                if (rig != null && rig.Active && (game == null || game.Phase != RunPhase.Combat
                    || rig.Owner == null || !rig.Owner.PresentationActive || rig.Owner.Stunned)) rig.Stop();
        }
        void OnDisable() { foreach (var rig in rigs) if (rig != null) rig.Stop(); }
        void OnDestroy() { foreach (var rig in rigs) if (rig != null) rig.Dispose(); }

        public sealed partial class Rig
        {
            const int Strokes = 96, Points = 13, Lanes = 4, MoteCount = 40;
            const int VerticesPerStroke = Points * Lanes;
            readonly Vector3[] vertices = new Vector3[Strokes * VerticesPerStroke];
            readonly Color[] colors = new Color[Strokes * VerticesPerStroke];
            readonly Vector2[] path = new Vector2[Points];
            readonly Mote[] motes = new Mote[MoteCount];
            readonly GameObject node;
            readonly Mesh mesh;
            readonly MeshRenderer renderer;
            readonly MaterialPropertyBlock chargeMaterialProperties;
            SwordEnergyPhase phase;
            Vector2 size;
            Vector2 electricSize, electricOffset;
            float electricWidth;
            uint arcSeed;
            Vector2 swordOffset;
            Vector3 center;
            float facing, age, power, nextSpark, slashSign;
            bool heavy, aiming;
            int stroke, cursor;
            uint seed;
            public bool Active { get; private set; }
            public KarmaEnemy Owner { get; private set; }
            struct Mote { public Vector2 at, velocity; public float age, life, length, width, spin; }

            Color edgeColor, coreColor;

            public Rig(Transform root, int index)
            {
                node = new GameObject("SW01 SW02 pooled electricity " + index);
                node.transform.SetParent(root, false);
                mesh = new Mesh { name = "Sword energy ribbon buffer" }; mesh.MarkDynamic();
                mesh.vertices = vertices; mesh.colors = colors;
                var indices = new int[Strokes * (Points - 1) * (Lanes - 1) * 6];
                int n = 0;
                for (int s = 0; s < Strokes; s++)
                    for (int p = 0; p < Points - 1; p++)
                        for (int lane = 0; lane < Lanes - 1; lane++)
                        {
                            int v = s * VerticesPerStroke + p * Lanes + lane;
                            indices[n++] = v; indices[n++] = v + Lanes; indices[n++] = v + 1;
                            indices[n++] = v + 1; indices[n++] = v + Lanes; indices[n++] = v + Lanes + 1;
                        }
                mesh.triangles = indices;
                mesh.bounds = new Bounds(Vector3.zero, new Vector3(42, 34, 2));
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                renderer = node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = KarmaCombatVFX.GlowMaterial ?? KarmaVisuals.DefaultMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                // The charge points are already mirrored in world space by the live sprite transform.
                // This mesh shares a sprite shader, so make its own shader flip neutral.
                chargeMaterialProperties = new MaterialPropertyBlock();
                chargeMaterialProperties.SetVector("unity_SpriteProps", new Vector4(1, 1, 0, 0));
                chargeMaterialProperties.SetColor("unity_SpriteColor", Color.white);
                node.SetActive(false);
            }
            public void Begin(KarmaEnemy owner, SwordEnergyPhase mode, bool strong, bool tracking, Vector2 footprint,
                float direction, Vector3 at, int layer, int order, uint serial)
            {
                Owner = owner; phase = mode; heavy = strong; aiming = tracking; size = footprint; facing = direction;
                bool steel = owner.CurrentPattern == (int)EnemyAttack.SW01 || owner.CurrentPattern == (int)EnemyAttack.SW02;
                edgeColor = steel ? new Color(0.129f, 0.331f, 0.662f) : new Color(0.34f, 0.65f, 0.96f);
                coreColor = steel ? new Color(0.745f, 0.837f, 0.92f) : new Color(0.92f, 1.02f, 1.14f);
                seed = serial * 747796405u; arcSeed = seed; age = nextSpark = 0; cursor = 0; center = at;
                electricSize = size; electricOffset = Vector2.zero; electricWidth = size.y * 0.02f;
                swordOffset = Vector2.zero; slashSign = 1;
                System.Array.Clear(motes, 0, motes.Length);
                renderer.sortingLayerID = layer; renderer.sortingOrder = order;
                renderer.SetPropertyBlock(phase == SwordEnergyPhase.Charge ? chargeMaterialProperties : null);
                node.transform.position = at; node.SetActive(true); Active = true;
                if (phase == SwordEnergyPhase.Release || phase == SwordEnergyPhase.Impact || phase == SwordEnergyPhase.Dissipate)
                    Emit(phase == SwordEnergyPhase.Dissipate ? (heavy ? 16 : 9) : (heavy ? 18 : 11),
                        phase == SwordEnergyPhase.Dissipate ? 2.8f : heavy ? 4.2f : 3.2f);
            }
            public void ConfigureVisual(Bounds bounds, Vector3 origin, float unitsPerPixel)
            {
                // Measure the unchanged SpriteRenderer, including its parent scale.
                // Match Paint's authored core fractions; transparent margins are not blade width.
                if (phase == SwordEnergyPhase.Charge || phase == SwordEnergyPhase.ChargeRelease) return;
                Vector2 fraction = phase == SwordEnergyPhase.Flight
                    ? (heavy ? new Vector2(0.83f, 0.86f) : new Vector2(0.65f, 0.81f)) : new Vector2(0.74f, 0.74f);
                electricSize = Vector2.Scale((Vector2)bounds.size, fraction);
                electricOffset = (Vector2)(bounds.center - origin);
                // Screen-readable electrical edges, bounded by the existing blade.
                electricWidth = Mathf.Min(electricSize.y * 0.05f,
                    Mathf.Max(electricSize.y * (heavy ? 0.030f : 0.024f), unitsPerPixel * (heavy ? 3.5f : 2.8f)));
            }
            float CrackleFlicker(int line, int point)
            {
                uint tick = (uint)(age * 24 + line * 0.37f);
                return Noise(arcSeed + (uint)(line * 199 + point * 31) + tick * 977) * 2 - 1;
            }
            Vector2 ElectricEdge(float t)
            {
                float y = t * 2 - 1;
                if (heavy && phase == SwordEnergyPhase.Flight)
                    return electricOffset + new Vector2(facing * electricSize.x * (0.38f - 0.74f * y * y), electricSize.y * y * 0.42f);
                return electricOffset + new Vector2(facing * electricSize.x * (0.395f - 0.54f * y * y),
                    electricSize.y * y * 0.48f);
            }
            public void ConfigureRelease(Vector2 sword, float sweep)
            { swordOffset = sword - (Vector2)center; slashSign = sweep; }
            // A local hash supplies flicker and varied particles without consuming
            // UnityEngine.Random (which owns the independent SW01 attack order).
            static float Noise(uint value)
            {
                unchecked { value ^= value >> 16; value *= 0x7feb352du; value ^= value >> 15; value *= 0x846ca68bu; value ^= value >> 16; }
                return (value & 0xffff) / 65535f;
            }

            public void Stop() { Active = false; Owner = null; if (node != null) node.SetActive(false); }
            public void Dispose() { if (mesh != null) Object.Destroy(mesh); if (node != null) Object.Destroy(node); }
        }
    }
}
