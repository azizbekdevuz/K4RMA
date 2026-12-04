using UnityEngine;

namespace KarmaPrototype
{
    sealed partial class KarmaSwordWaveEnergyPool
    {
        public sealed partial class Rig
        {
            public void BeginChargeRelease(float direction)
            { phase = SwordEnergyPhase.ChargeRelease; facing = direction < 0 ? -1 : 1; }
            void ChargeDisc(Vector2 at, Vector2 axis, float radius, float flatten, Color color, int rows)
            {
                Vector2 normal = new Vector2(-axis.y, axis.x);
                // Overlapping filled strips create a soft area, independent of
                // the sword silhouette. No sprite, allocation or new material.
                for (int row = 0; row < rows; row++)
                {
                    float y = Mathf.Lerp(-0.9f, 0.9f, row / (float)(rows - 1));
                    float span = radius * Mathf.Sqrt(1 - y * y);
                    for (int p = 0; p < Points; p++)
                        path[p] = at + axis * Mathf.Lerp(-span, span, p / (float)(Points - 1))
                            + normal * (y * radius * flatten);
                    Ribbon(radius * 1.5f / rows, color, core: 0.78f);
                }
            }
            void ChargeCore(Vector2 at, Vector2 axis, float radius, float focus, float alpha)
            {
                // Translucent aura and a smaller white center leave the sword
                // and character readable while retaining sharp intake lightning.
                ChargeDisc(at, axis, radius * 1.35f, 0.90f,
                    Alpha(new Color(0.18f, 0.35f, 0.64f), alpha * 0.22f * ChargeIntensity), 9);
                ChargeDisc(at, axis, radius, 0.88f,
                    Alpha(edgeColor, alpha * (0.32f + focus * 0.20f) * ChargeIntensity), 9);
                ChargeDisc(at, axis, radius * 0.34f, 0.90f,
                    Alpha(coreColor, alpha * (0.85f + focus * 0.40f) * ChargeIntensity), 7);
            }
            float BladeFillProgress(float t)
            { return heavy ? (aiming ? Mathf.Lerp(0.06f,0.35f,t) : Mathf.Lerp(0.35f,1,t)) : Mathf.Lerp(0.06f,1,t); }
            void BladeFill(float t, float alpha = 1)
            {
                if (Vector2.Distance(bladeHeel,bladeTip)<0.01f || alpha<=0) return;
                float front = BladeFillProgress(t);
                float width = Mathf.Max(chargeBodyHeight*(heavy?0.034f:0.025f),bladePixelSize*2);
                float brightness = (0.35f+front*0.65f)*alpha;
                if (!heavy)
                {
                    // SW01 energizes both faces from the outset; the bright pulse still travels toward the tip.
                    for (int p=0; p<Points; p++) path[p]=OnBlade(p/(float)(Points-1));
                    Ribbon(width*1.55f, Alpha(edgeColor, (0.40f+0.36f*t)*alpha), core:0.72f);
                }
                // Blue steel lights from the guard to the tip. A bounded aura
                // extends a little beyond the blade, with no free-floating core.
                for (int p=0;p<Points;p++) path[p]=OnBlade(front*p/(Points-1));
                Ribbon(width*2.3f,Alpha(new Color(0.15f,0.33f,0.67f),brightness*0.38f));
                Ribbon(width,Alpha(edgeColor,brightness*(heavy?0.75f:0.60f)),core:0.65f);
                Ribbon(width*0.27f,Alpha(coreColor,brightness*0.65f));
                int arcs = heavy?6:4;
                for (int a=0;a<arcs;a++)
                {
                    float u = front*(a+0.35f)/arcs;
                    Vector2 from=OnBlade(u),to=OnBlade(Mathf.Min(front,u+0.14f));
                    Vector2 axis=(to-from).normalized,normal=new Vector2(-axis.y,axis.x);
                    float blink=0.75f+0.25f*CrackleFlicker(a+120,0);
                    BladeBolt(from,to,width*0.22f,brightness*blink,width*0.6f,a+120);
                    // Short sparks protrude from the illuminated portion only.
                    Vector2 end=to+normal*(width*(a%2==0?2.8f:-2.8f));
                    BladeBolt(to,end,width*0.15f,brightness*blink*0.6f,width*0.4f,a+140);
                }
                BladeChargeAccents(front,width,brightness);
            }
            void BladeChargeAccents(float front, float width, float brightness)
            {
                // Two counter-winding filaments make the sheath feel alive.
                // Their reach stays within a few blade widths of the steel.
                for (int side=-1;side<=1;side+=2)
                {
                    for (int p=0;p<Points;p++)
                    {
                        float u=front*p/(Points-1);
                        Vector2 axis=(OnBlade(Mathf.Min(1,u+0.02f))-OnBlade(Mathf.Max(0,u-0.02f))).normalized;
                        Vector2 normal=new Vector2(-axis.y,axis.x);
                        float envelope=Mathf.Sin(p/(float)(Points-1)*Mathf.PI);
                        float winding=Mathf.Sin(u*16-age*(heavy?9:12)+side*1.5f);
                        path[p]=OnBlade(u)+normal*(side*width*(1.1f+winding*0.4f)*envelope);
                    }
                    Ribbon(width*0.38f,Alpha(edgeColor,brightness*0.55f));
                    Ribbon(width*0.10f,Alpha(coreColor,brightness*0.45f));
                }
                // Distinct short packets climb from the guard toward the front.
                int packets=heavy?4:2;
                for (int a=0;a<packets;a++)
                {
                    float u=Mathf.Repeat(age*(heavy?1.7f:2.2f)+a/(float)packets,1);
                    float head=front*u,tail=Mathf.Max(0,head-0.16f);
                    float pulse=Mathf.Sin(u*Mathf.PI)*brightness;
                    BladeBolt(OnBlade(tail),OnBlade(head),width*0.24f,pulse,width*0.25f,a+180);
                }
                // A small blade-aligned star gathers at the lit front just
                // before release. No floating sphere, ring or whole-body flash.
                float ready=Mathf.Clamp01((front-0.72f)/0.28f);
                Vector2 tip=OnBlade(front),direction=(bladeTip-bladeBend).normalized;
                Vector2 cross=new Vector2(-direction.y,direction.x);
                float reach=width*(heavy?3.8f:3.0f);
                Segment(tip-direction*reach,tip+direction*reach,width*0.35f,Alpha(edgeColor,brightness*ready*0.55f));
                Segment(tip-direction*reach*0.6f,tip+direction*reach*0.6f,width*0.10f,Alpha(coreColor,brightness*ready));
                Segment(tip-cross*reach*0.5f,tip+cross*reach*0.5f,width*0.12f,Alpha(edgeColor,brightness*ready*0.70f));
            }
            void BladeChargeDischarge(float t)
            {
                float fade=(1-t)*(1-t);
                if (fade<=0) return;
                Vector2 tip=OnBlade(1),forward=Vector2.right*facing;
                Vector2 normal=Vector2.up;
                float width=chargeBodyHeight*(heavy?0.034f:0.025f);
                int rays=heavy?5:3;
                for (int a=0;a<rays;a++)
                {
                    float side=a/(float)(rays-1)*2-1;
                    Vector2 end=tip+forward*width*(2+t*5)+normal*(side*width*(1+t*2));
                    BladeBolt(tip,end,width*0.25f,fade*(heavy?0.95f:0.70f),width*0.35f,a+220);
                }
            }
            void Charge(float t)
            {
                if (!smallCharge) { BladeFill(t); return; }
                if (Vector2.Distance(bladeHeel, bladeTip) < 0.01f) return;
                float focus = heavy ? (aiming ? Mathf.Lerp(0.15f, 0.4f, t) : Mathf.Lerp(0.4f, 1, t))
                    : Mathf.Lerp(0.18f, 1, t);
                Vector2 at = ChargeCenter();
                Vector2 axis = (bladeBend - bladeHeel).normalized;
                Vector2 normal = new Vector2(-axis.y, axis.x) * facing;
                // Contract during the last two authored frames of preparation.
                // Tracking SW02 remains open until its existing locked warning.
                float contraction = aiming ? 0 : Mathf.Clamp01(1 - chargeSecondsLeft / (2f / 24));
                float radius = ChargeRadius(focus) * Mathf.Lerp(1, 0.28f, contraction);
                float width = Mathf.Max(radius * (heavy ? 0.10f : 0.085f), bladePixelSize * (smallCharge ? 1.5f : 3));
                ChargeCore(at, axis, radius, focus, 0.9f + focus * 0.35f);
                int arcs = smallCharge ? 2 : heavy ? 10 : 6;
                for (int a = 0; a < arcs; a++)
                {
                    uint key = arcSeed + (uint)a * 131;
                    float angle = a * 2.39996f + Noise(key) * 0.7f;
                    Vector2 outward = axis * Mathf.Cos(angle) + normal * Mathf.Sin(angle);
                    float u = Mathf.Repeat(age * (heavy ? 2.4f : 3.0f) + Noise(key + 7), 1);
                    Vector2 target = at + outward * radius * 0.25f;
                    Vector2 from = at + outward * radius * (2.1f - u * 1.25f);
                    float blink = 0.85f + Flicker(a + 20, 0) * 0.15f;
                    BladeBolt(from, target, width, (1.1f + focus * 0.8f) * blink * ChargeIntensity,
                        radius * (0.20f + focus * 0.10f) * facing, a + 1);
                }
                int streams = smallCharge ? 1 : heavy ? 6 : 4;
                for (int a = 0; a < streams; a++)
                {
                    float angle = a * 2.39996f - age * 0.7f;
                    Vector2 outward = axis * Mathf.Cos(angle) + normal * Mathf.Sin(angle);
                    float u = Mathf.Repeat(age * (2.0f + focus) + a * 0.31f, 1);
                    Vector2 head = at + outward * radius * (2.0f * (1 - u));
                    Vector2 tail = head + outward * radius * 0.40f;
                    BladeBolt(tail, head, width * 0.7f, Mathf.Sin(u * Mathf.PI) * (1 + focus) * ChargeIntensity,
                        radius * 0.05f * facing, a + 40);
                }
                if (heavy)
                    for (int a = 0; a < 3; a++)
                    {
                        float u = Mathf.Repeat(age * 3.2f + a / 3f, 1);
                        BladeBolt(OnBlade(Mathf.Lerp(0.30f, 0.72f, u)), OnBlade(Mathf.Lerp(0.55f, 1, u)),
                            width * 0.65f, (0.5f + focus) * ChargeIntensity, radius * 0.07f, a + 80);
                    }
                int particles = smallCharge ? 3 : heavy ? 16 : 10;
                for (int a = 0; a < particles; a++)
                {
                    float u = Mathf.Repeat(age * (heavy ? 2.8f : 3.4f) + Noise(arcSeed + (uint)a * 73), 1);
                    float angle = a * 2.39996f;
                    Vector2 outward = axis * Mathf.Cos(angle) + normal * Mathf.Sin(angle);
                    Vector2 head = at + outward * radius * (2.2f * (1 - u));
                    Segment(head + outward * radius * 0.10f, head, width * 0.45f,
                        Alpha(a % 3 == 0 ? coreColor : edgeColor, Mathf.Sin(u * Mathf.PI) * 1.3f * ChargeIntensity));
                }
            }
            void ChargeRelease(float t)
            {
                if (!smallCharge) { BladeFill(1, 1-t); BladeChargeDischarge(t); return; }
                Vector2 at = ChargeCenter();
                Vector2 axis = (bladeBend - bladeHeel).normalized;
                float radius = ChargeRadius(1);
                // The core already contracted before the actual launch event.
                // Discharge begins on that event, without delaying the projectile.
                float burst = Mathf.Clamp01(t);
                ChargeCore(at, axis, radius * 0.28f * (1 - burst), 1, 1 - burst);
                Vector2 forward = Vector2.right * facing;
                Vector2 normal = Vector2.up;
                int bolts = smallCharge ? 2 : heavy ? 12 : 6;
                for (int a = 0; a < bolts; a++)
                {
                    float spread = (a / (float)(bolts - 1) - 0.5f) * radius;
                    Vector2 end = at + forward * (radius * (0.35f + burst * 2.1f))
                        + normal * (spread * burst);
                    BladeBolt(at + normal * (spread * 0.12f), end,
                        radius * 0.11f * (1 - burst), (1 - burst) * 1.6f * ChargeIntensity,
                        radius * 0.08f * facing, a + 60);
                }
            }
        }
    }
}
