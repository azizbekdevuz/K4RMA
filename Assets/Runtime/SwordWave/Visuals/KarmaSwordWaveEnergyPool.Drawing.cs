using UnityEngine;

namespace KarmaPrototype
{
    sealed partial class KarmaSwordWaveEnergyPool
    {
        public sealed partial class Rig
        {
            float Flicker(int line, int point)
            { return Noise(seed + (uint)(line * 199 + point * 31 + (int)(age * (heavy ? 42 : 35)) * 977)) * 2 - 1; }
            float Sample() { return Noise(++seed); }
            public void Draw(Vector3 at, float seconds, float duration, float dt)
            {
                if (!Active) return;
                if (phase == SwordEnergyPhase.Charge && Owner != null) facing = Owner.Facing;
                center = at; age = seconds; node.transform.position = center;
                stroke = 0; System.Array.Clear(colors, 0, colors.Length);
                power = heavy ? 1 : 0.72f;
                if (phase == SwordEnergyPhase.Charge) Charge(Mathf.Clamp01(age / duration));
                else if (phase == SwordEnergyPhase.ChargeRelease) ChargeRelease(Mathf.Clamp01(age / duration));
                else if (phase == SwordEnergyPhase.Flight) Flight();
                else Burst(Mathf.Clamp01(age / duration));
                DrawMotes(dt);
                if (phase == SwordEnergyPhase.Charge || phase == SwordEnergyPhase.ChargeRelease)
                    ClipChargeToArena();
                mesh.SetVertices(vertices, 0, vertices.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
                mesh.SetColors(colors);
                // Charge bounds follow its hand anchor and include outer intake
                // bolts plus the directional release. Flight bounds stay unchanged.
                var bounds = phase == SwordEnergyPhase.Charge || phase == SwordEnergyPhase.ChargeRelease
                    ? (smallCharge ? new Bounds(ChargeCenter(), Vector3.one * (ChargeRadius(1) * 6.4f))
                        : new Bounds((Vector3)((bladeHeel+bladeTip)*0.5f), Vector3.one * (Vector2.Distance(bladeHeel,bladeTip)+chargeBodyHeight*0.6f)))
                    : new Bounds(Vector3.zero, new Vector3(42, 34, 2));
                // The fixed buffers are reused; only occupied ribbons are drawn.
                mesh.SetSubMesh(0, new UnityEngine.Rendering.SubMeshDescriptor(0, stroke * (Points - 1) * (Lanes - 1) * 6)
                    { firstVertex = 0, vertexCount = vertices.Length, bounds = bounds },
                    UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices);
                // Explicit bounds avoid a scan over invisible buffer slots.
                mesh.bounds = bounds;
            }
            void ClipChargeToArena()
            {
                // Sword anchors stay attached to the pose. Trim only electricity
                // at the physical walls, including its intake and release wisps.
                float left = KarmaStage.ArenaLeft - center.x, right = KarmaStage.ArenaRight - center.x;
                for (int i = 0; i < stroke * VerticesPerStroke; i++)
                {
                    var p = vertices[i];
                    colors[i].a *= Mathf.Clamp01(Mathf.Min(p.x - left, right - p.x) / 0.18f);
                    p.x = Mathf.Clamp(p.x, left, right);
                    vertices[i] = p;
                }
            }
            void Ribbon(float width, Color color, bool angular = false, float core = 0.16f)
            {
                if (stroke >= Strokes) return;
                int start = stroke++ * VerticesPerStroke;
                for (int p = 0; p < Points; p++)
                {
                    Vector2 tangent = path[Mathf.Min(p + 1, Points - 1)] - path[Mathf.Max(0, p - 1)];
                    float t = p / (float)(Points - 1);
                    Vector2 normal = new Vector2(-tangent.y, tangent.x).normalized * width
                        * (angular ? 1 - Mathf.Abs(t * 2 - 1) : 0.18f + Mathf.Sin(t * Mathf.PI) * 0.82f);
                    float fade = Mathf.Sin(t * Mathf.PI);
                    for (int lane = 0; lane < Lanes; lane++)
                    {
                        float offset = lane == 0 ? -1 : lane == 1 ? -core : lane == 2 ? core : 1;
                        int v = start + p * Lanes + lane;
                        vertices[v] = path[p] + normal * offset;
                        colors[v] = new Color(color.r, color.g, color.b, lane == 0 || lane == 3 ? 0 : color.a * fade);
                    }
                }
            }
            void Segment(Vector2 from, Vector2 to, float width, Color color, float jitter = 0, int key = 0, bool angular = false)
            {
                Vector2 normal = new Vector2(-(to - from).y, (to - from).x).normalized;
                for (int p = 0; p < Points; p++)
                {
                    float t = p / (float)(Points - 1);
                    path[p] = Vector2.Lerp(from, to, t) + normal * (Flicker(key, p) * jitter * Mathf.Sin(t * Mathf.PI));
                }
                Ribbon(width, color, angular);
            }
            static Color Alpha(Color color, float alpha) { color.a = alpha; return color; }
            void ElectricRibbon(float width, float alpha)
            {
                // A broad azure sheath and a separate crisp white cutting core.
                // Their silhouettes taper independently instead of flattening
                // the sprite into one uniformly overexposed glow.
                Ribbon(width * 2.4f, Alpha(edgeColor, alpha * 0.48f));
                Ribbon(width * 0.62f, Alpha(coreColor, alpha));
            }
            void BladeBolt(Vector2 from, Vector2 to, float width, float alpha, float kink, int key)
            {
                Vector2 delta = to - from;
                Vector2 normal = new Vector2(-delta.y, delta.x).normalized;
                // Four straight sections produce hard electrical corners. No
                // sinusoidal spine or delayed world-space tail follows the blade.
                for (int p = 0; p < Points; p++)
                {
                    float joint = p / (float)(Points - 1) * 4;
                    int a = Mathf.Min((int)joint, 3), b = a + 1;
                    Vector2 start = from + delta * (a * 0.25f)
                        + normal * (a == 0 ? 0 : CrackleFlicker(key, a) * kink);
                    Vector2 end = from + delta * (b * 0.25f)
                        + normal * (b == 4 ? 0 : CrackleFlicker(key, b) * kink);
                    path[p] = Vector2.Lerp(start, end, joint - a);
                }
                // Crisp white current with a clearly visible blue fringe.
                Ribbon(width * 2.2f, Alpha(edgeColor, alpha * 0.55f));
                Ribbon(width, Alpha(coreColor, alpha), core: 0.45f);
            }
            void Crescent(Vector2 offset, Vector2 footprint, float width, float alpha, bool white)
            {
                for (int p = 0; p < Points; p++)
                {
                    float y = p / (float)(Points - 1) * 2 - 1;
                    path[p] = offset + new Vector2(facing * footprint.x * (0.37f - 0.54f * y * y), footprint.y * y * 0.48f);
                }
                if (white) ElectricRibbon(width, alpha);
                else Ribbon(width, Alpha(edgeColor, alpha));
            }
            void Glint(Vector2 at, float reach, float alpha)
            {
                Segment(at - Vector2.right * reach, at + Vector2.right * reach, 0.24f, Alpha(edgeColor, alpha * 0.5f));
                Segment(at - Vector2.right * reach, at + Vector2.right * reach, 0.08f, Alpha(coreColor, alpha));
                Segment(at - Vector2.up * reach * 0.7f, at + Vector2.up * reach * 0.7f, 0.16f, Alpha(edgeColor, alpha * 0.5f));
                Segment(at - Vector2.up * reach * 0.7f, at + Vector2.up * reach * 0.7f, 0.06f, Alpha(coreColor, alpha));
            }
            Vector2 Edge(float t)
            {
                if (heavy && phase == SwordEnergyPhase.Flight) return ElectricEdge(t);
                float y = t * 2 - 1;
                return new Vector2(facing * size.x * (0.37f - 0.54f * y * y), size.y * y * 0.48f);
            }
            Vector2 bladeHeel, bladeBend, bladeTip;
            float bladePixelSize, chargeBodyHeight, chargeSecondsLeft;
            bool smallCharge;
            public void ConfigureBlade(Vector2 heel, Vector2 bend, Vector2 tip, float unitsPerPixel = 0, float bodyHeight = 4, bool small = false, float secondsLeft = float.MaxValue)
            {
                smallCharge = small; chargeSecondsLeft = secondsLeft;
                chargeBodyHeight = Mathf.Max(2, bodyHeight);
                bladeHeel = heel; bladeBend = bend; bladeTip = tip;
                bladePixelSize = Mathf.Max(0, unitsPerPixel);
            }
            Vector2 OnBlade(float t)
            {
                // Quadratic control passes through the measured midpoint.
                Vector2 control = bladeBend * 2 - (bladeHeel + bladeTip) * 0.5f;
                return bladeHeel * ((1 - t) * (1 - t)) + control * (2 * t * (1 - t)) + bladeTip * (t * t);
            }
            Vector2 ChargeCenter() { return OnBlade(0.78f); }
            float ChargeIntensity => smallCharge ? 0.50f : heavy ? 1.35f : 0.90f;
            float ChargeRadius(float focus)
            { return chargeBodyHeight * (heavy ? 0.39f : 0.30f) * 0.60f * (smallCharge ? 0.375f : 1) * Mathf.Lerp(0.85f, 1.25f, focus); }

            void Flight()
            {
                // Keep the authored crescent and white cutting edge; every extra
                // bolt, chip and speed cut stays close to that silhouette.
                if (!heavy) Crescent(Vector2.zero, size, 0.11f, power * 0.95f, true);
                if (!heavy) StaggeredMantle();
                for (int p = 0; p < Points; p++) path[p] = ElectricEdge(p / (float)(Points - 1));
                Ribbon(electricWidth * (heavy ? 6.0f : 4.0f), Alpha(edgeColor, heavy ? 1.25f : 0.9f));
                Ribbon(electricWidth * 2.4f, Alpha(edgeColor, heavy ? 1.1f : 0.85f));
                Ribbon(electricWidth * 1.2f, Alpha(coreColor, heavy ? 1.25f : 0.95f));
                // Staggered short branches keep a readable continuous outline.
                int arcs = heavy ? 10 : 7;
                float ignition = 1 + Mathf.Clamp01(1 - age / 0.18f) * 0.7f;
                for (int a = 0; a < arcs; a++)
                {
                    float span = heavy ? 0.14f : 0.105f;
                    float head = 0.08f + a * (0.84f - span) / (arcs - 1);
                    float pulse = 0.70f + 0.30f * Mathf.Sin(age * (15 + a * 1.7f) + a * 2.1f + Noise(arcSeed) * 6);
                    BladeBolt(ElectricEdge(head), ElectricEdge(head + span), electricWidth,
                        Mathf.Min(1.8f, (heavy ? 1.6f : 1.3f) * pulse * ignition), electricSize.y * (heavy ? 0.034f : 0.026f), a + 1);
                }
                float launchTail = Mathf.Clamp01(1 - age / (heavy ? 0.24f : 0.16f));
                for (int a = 0; a < (heavy ? 5 : 3) && launchTail > 0; a++)
                {
                    Vector2 tail = ElectricEdge(0.18f + a * 0.15f);
                    BladeBolt(tail, tail + new Vector2(-facing * electricSize.x * (heavy ? 0.36f : 0.24f), electricSize.y * 0.025f),
                        electricWidth * 1.2f, launchTail * 1.4f, electricSize.y * 0.03f, 17 + a);
                }
                // Short horizontal blades flash in place along the moving wave.
                // They have no history buffer, curve, sag or expanding ghost arc.
                int cuts = heavy ? 8 : 5;
                uint tick = (uint)(age * 22);
                for (int a = 0; a < cuts; a++)
                {
                    uint key = seed + (uint)a * 131 + tick * 977;
                    float height = 0.08f + Noise(key) * 0.84f;
                    Vector2 tip = Edge(height) - Vector2.right * facing * size.x * 0.06f;
                    float length = heavy ? 0.7f + Noise(key + 7) * 0.6f : 0.45f + Noise(key + 7) * 0.45f;
                    for (int p = 0; p < Points; p++)
                    {
                        float t = p / (float)(Points - 1);
                        path[p] = tip - Vector2.right * facing * length * (1 - t);
                    }
                    float pulse = 0.65f + 0.35f * Mathf.Sin(Mathf.Repeat(age * 18 + a * 0.17f, 1) * Mathf.PI);
                    ElectricRibbon(heavy ? 0.16f : 0.115f, power * pulse);
                }
                if (age >= nextSpark)
                {
                    Emit(heavy ? 5 : 3, heavy ? 3.2f : 2.6f);
                    nextSpark = age + (heavy ? 0.04f : 0.055f) + Sample() * 0.015f;
                }
            }
            void StaggeredMantle()
            {
                // SW01 only: a 25% larger, broken cyan mantle adds presence.
                // The opaque sprite and white cutting spine keep their original
                // hitbox-sized footprint. No white edge claims the outer reach.
                Vector2 outer = size * new Vector2(1.2f, 1.25f);
                for (int a = 0; a < 5; a++)
                {
                    for (int p = 0; p < Points; p++)
                    {
                        float t = (a + 0.08f + p / (float)(Points - 1) * 0.76f) / 5;
                        float y = t * 2 - 1;
                        path[p] = new Vector2(facing * outer.x * (0.37f - 0.54f * y * y), outer.y * y * 0.48f);
                    }
                    Ribbon(0.22f, Alpha(edgeColor, 0.64f + 0.10f * Flicker(a + 70, 0)));
                }
            }
            void Ring(float radius, float flatten, float rotation, float alpha, float width, int pieces, bool white = false)
            {
                for (int a = 0; a < pieces; a++)
                {
                    for (int p = 0; p < Points; p++)
                    {
                        float angle = rotation + a * Mathf.PI * 2 / pieces + p / (float)(Points - 1) * (pieces == 1 ? 5.4f : 2.4f);
                        float r = radius * (1 + Flicker(a + 21, p) * 0.055f);
                        path[p] = new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r * flatten);
                    }
                    if (white) ElectricRibbon(width, alpha);
                    else Ribbon(width, Alpha(edgeColor, alpha));
                }
            }
            void Burst(float t)
            {
                bool hit = phase == SwordEnergyPhase.Impact, dissolve = phase == SwordEnergyPhase.Dissipate;
                // A two-frame white peak, then faster azure expansion and a short
                // fragment tail. Cosmetic time never feeds the attack coroutine.
                float fade = Mathf.Pow(1 - t, 1.5f);
                float flash = Mathf.Clamp01(1 - age / (heavy ? 0.065f : 0.05f));
                if (!dissolve)
                {
                    int rings = heavy ? 2 : 1;
                    for (int a = 0; a < rings; a++)
                    {
                        float u = Mathf.Clamp01((t - a * 0.14f) / (1 - a * 0.14f));
                        float radius = Mathf.Lerp(0.3f, heavy ? 4.3f : 2.8f, Mathf.Sqrt(u));
                        Ring(radius, a == 0 ? 0.66f : 0.95f, -age * 6 + a * 1.4f,
                            (1 - u) * fade * power, heavy ? 0.14f : 0.10f, 3, a == 0);
                    }
                    Glint(hit ? Vector2.zero : swordOffset, heavy ? 3.2f : 2.2f, flash * (heavy ? 2.1f : 1.85f));
                    // Staggered razor streaks fan outward at different speeds.
                    int slashes = heavy ? 5 : 3;
                    for (int a = 0; a < slashes; a++)
                    {
                        float u = Mathf.Clamp01((t - a * 0.055f) / (1 - a * 0.055f));
                        float angle = hit ? 0.92f + (a - slashes / 2) * 0.47f
                            : slashSign * (a - slashes / 2) * 0.17f;
                        Vector2 axis = new Vector2(facing * Mathf.Cos(angle), Mathf.Sin(angle));
                        Vector2 offset = new Vector2(facing * u * (heavy ? 1.5f : 0.8f), (a - slashes / 2) * (hit ? 0.16f : 0.28f));
                        float length = (heavy ? 5.5f : 4.4f) * (0.35f + Mathf.Sqrt(u) * 0.65f);
                        for (int p = 0; p < Points; p++)
                        {
                            float v = p / (float)(Points - 1);
                            path[p] = offset + axis * Mathf.Lerp(-length * 0.45f, length, v)
                                + Vector2.up * (Mathf.Sin(v * Mathf.PI) * (hit ? 0.2f : slashSign * 0.45f));
                        }
                        ElectricRibbon((heavy ? 0.27f : 0.19f) * (1 - u), fade * (1 - u * 0.5f) * 1.25f);
                    }
                    if (!hit)
                    {
                        // Broad forward crescents peel off the actual launch
                        // point; the sword flash remains anchored above the lane.
                        for (int a = 0; a < (heavy ? 2 : 1); a++)
                        {
                            float u = Mathf.Clamp01((t - a * 0.12f) / (1 - a * 0.12f));
                            Crescent(new Vector2(facing * u * (heavy ? 3.8f : 2.4f), 0),
                                new Vector2(heavy ? 3.0f : 2.1f, (heavy ? 6.8f : 4.0f) * (0.6f + u * 0.4f)),
                                heavy ? 0.23f : 0.16f, fade * (1 - u * 0.4f), true);
                        }
                        if (flash > 0)
                            BladeBolt(electricOffset, electricOffset + new Vector2(facing * electricSize.x * 0.22f, electricSize.y * 0.12f),
                                electricWidth, flash * (heavy ? 1.0f : 0.85f), electricSize.y * 0.025f, 51);
                    }
                }
                else
                {
                    Ring(Mathf.Lerp(0.45f, heavy ? 2.8f : 2.0f, Mathf.Sqrt(t)), 0.72f, age * 5,
                        fade * power, heavy ? 0.14f : 0.10f, 3);
                }
                // Expiry breaks into short electric fragments, without a hit flash.
                // Existing contact routing still owns the outcome.
                int arcs = dissolve ? (heavy ? 10 : 6) : (heavy ? 12 : 8);
                for (int a = 0; a < arcs; a++)
                {
                    float angle = a * 2.39996f + Noise(seed + (uint)a) * 0.8f;
                    Vector2 axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    float radius = Mathf.Min(electricSize.x, electricSize.y) * (0.12f + Mathf.Sqrt(t) * (heavy ? 0.25f : 0.20f))
                        * (dissolve ? 0.65f : 1);
                    BladeBolt(electricOffset + axis * radius * 0.25f, electricOffset + axis * radius,
                        electricWidth * (1 - t) * (dissolve ? 0.85f : 1.2f),
                        fade * (heavy ? 1.2f : 1.0f) * (dissolve ? 0.85f : 1), radius * 0.16f * (1 - t), a + 30);
                }
            }
            void Emit(int count, float speed)
            {
                for (int i = 0; i < count; i++)
                {
                    float angle = Sample() * Mathf.PI * 2;
                    Vector2 axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    bool flying = phase == SwordEnergyPhase.Flight;
                    // Flight chips use blade-local coordinates and a very short
                    // life, so rapid projectile travel cannot stretch them into
                    // a detached stream. Impact fragments remain in world space.
                    Vector2 at = flying ? ElectricEdge(0.08f + Sample() * 0.84f) : (Vector2)center + axis * 0.18f;
                    Vector2 velocity = flying ? new Vector2(-facing * (0.3f + Sample() * speed * 0.35f), axis.y * speed * 0.18f)
                        : axis * speed * (0.35f + Sample() * 0.65f);
                    motes[cursor] = new Mote { at = at, velocity = velocity, life = flying ? 0.11f + Sample() * 0.045f : 0.10f + Sample() * 0.06f,
                        length = size.y * (0.035f + Sample() * (heavy ? 0.035f : 0.025f)),
                        width = heavy ? 0.8f : 0.65f, spin = (Sample() - 0.5f) * 14 };
                    cursor = (cursor + 1) % MoteCount;
                }
            }
            void DrawMotes(float dt)
            {
                for (int i = 0; i < motes.Length; i++)
                {
                    ref var mote = ref motes[i];
                    if (mote.life <= 0 || mote.age >= mote.life) continue;
                    mote.age += dt; mote.at += mote.velocity * dt; mote.velocity *= Mathf.Exp(-dt * 3);
                    float fade = Mathf.Clamp01(1 - mote.age / mote.life);
                    bool flying = phase == SwordEnergyPhase.Flight;
                    Vector2 at = flying ? mote.at : mote.at - (Vector2)center;
                    Vector2 axis = mote.velocity.normalized;
                    if (i % 3 == 0)
                    {
                        float angle = mote.age * mote.spin;
                        axis = new Vector2(axis.x * Mathf.Cos(angle) - axis.y * Mathf.Sin(angle),
                            axis.x * Mathf.Sin(angle) + axis.y * Mathf.Cos(angle));
                    }
                    BladeBolt(at, at - axis * mote.length * fade, electricWidth * mote.width * fade,
                        fade * (heavy ? 0.85f : 0.70f), mote.length * 0.12f, i + 80);
                }
            }
        }
    }
}
