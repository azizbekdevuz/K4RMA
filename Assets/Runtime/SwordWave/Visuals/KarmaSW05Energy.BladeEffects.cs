using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaSW05Energy
    {
        public static void Blade(Transform root, KarmaGame game, Transform blade, Vector2 size, bool falling)
        {
            var fx = Create(root, game, falling ? Kind.Fall : Kind.Form, float.PositiveInfinity);
            fx.follow = blade; fx.size = size; fx.rain = blade.GetComponentInParent<KarmaSW05RainBlade>();
            fx.bladePicture = blade.GetComponent<SpriteRenderer>();
        }
        // Measured from the approved 512 x 1024 heavy sword: opaque core
        // (57,25)..(453,993), pivot (255,509), crossguard centre (255,739).
        // Transform the actual renderer so formation scale and the short
        // planting settle cannot leave electricity suspended beside the blade.
        static Vector2 SwordPixel(SpriteRenderer sword, Vector2 pixel)
            => sword.transform.TransformPoint((pixel - sword.sprite.pivot) / sword.sprite.pixelsPerUnit);
        public static Vector2 GuardAnchor(SpriteRenderer sword) => SwordPixel(sword, new Vector2(255,739));
        public static Vector2 GroundAnchor(SpriteRenderer sword)
        {
            Vector2 center = sword.transform.position, axis = sword.transform.up;
            return Mathf.Abs(axis.y) > 0.001f ? center + axis * ((0.12f-center.y)/axis.y)
                : new Vector2(center.x,0.12f);
        }
        static ElectricSite PlantedSite(SpriteRenderer sword)
        {
            return new ElectricSite { foot = GroundAnchor(sword), hilt = GuardAnchor(sword),
                width = Mathf.Abs(sword.transform.lossyScale.x) * 3.96f };
        }
        static Transform FindEnergy(Transform root,string name)
        {
            // Effect labels contain '/', which Transform.Find treats as a
            // hierarchy separator. Compare direct children to reuse the batch.
            for(int i=0;i<root.childCount;i++)
            {var child=root.GetChild(i);if(child.gameObject.activeSelf&&child.name==name)return child;}
            return null;
        }
        public static void Planted(Transform root, KarmaGame game, SpriteRenderer sword, Vector2 size)
        {
            var node = FindEnergy(root,PlantedName);
            var fx = node == null ? null : node.GetComponent<KarmaSW05Energy>();
            if (fx == null)
            {
                // This extra SW05 layer must not advance SW04's noise sequence.
                int savedSeed = nextSeed;
                fx = Create(root,game,Kind.Planted,float.PositiveInfinity,4096);
                nextSeed = savedSeed;
                fx.name = PlantedName; fx.plantedPictures = new SpriteRenderer[54];
                fx.display.sortingOrder = 26;
            }
            if (fx.plantedCount >= fx.plantedPictures.Length)
                throw new System.InvalidOperationException("SW05 planted energy exceeds the 54-sword plan.");
            fx.plantedPictures[fx.plantedCount++] = sword;
        }

        public static void WardBurst(Transform root,KarmaGame game,Vector2 at,Vector2 axis,float radius,int style)
        {
            var fx=Create(root,game,style==2?Kind.WardCollapse:style==1?Kind.WardImpact:Kind.WardRelease,0.30f,512);
            fx.at=at;fx.size=axis.normalized*radius;fx.display.sortingOrder=37;
            fx.name="SW04 "+(style==2?"barrier disruption":style==1?"defensive contact shock":"directional counter release")+" / no damage";
        }

        void WardEnergy()
        {
            float t=Mathf.Clamp01(age/life),fade=(1-t)*(1-t),radius=size.magnitude;
            Vector2 axis=size.normalized,n=new Vector2(-axis.y,axis.x);
            if(kind==Kind.WardRelease)
            {
                for(int i=0;i<3;i++)
                {
                    float a=Mathf.Lerp(-0.65f,0.65f,i/2f);
                    Vector2 ray=axis*Mathf.Cos(a)+n*Mathf.Sin(a);
                    SwordShard(at,ray,radius*(0.4f+t)*fade,fade);
                }
                Bolt(at-axis*0.3f,at+axis*radius*0.8f,0.14f,fade,7);
                return;
            }
            Ring(at,Vector2.one*radius*(0.55f+t*0.65f),age*2,fade,48);
            Ring(at,Vector2.one*radius*(0.35f+t*0.75f),-age*3,fade*0.65f,32);
            for(int i=0;i<12;i++)
            {
                Vector2 ray=Direction(i*Mathf.PI/6+0.2f);
                Vector2 p=at+ray*radius*(kind==Kind.WardCollapse?0.6f+t*0.5f:0.2f);
                SwordShard(p,ray,(kind==Kind.WardCollapse?1.1f:0.65f)*fade,fade);
                if(i%3==0)Bolt(at+ray*radius*0.4f,p,0.07f,fade,i+100);
            }
        }

        void BladeEnergy()
        {
            if (bladePicture == null) return;
            Vector2 tip = SwordPixel(bladePicture,new Vector2(255,25));
            Vector2 guard = GuardAnchor(bladePicture), axis = (guard-tip).normalized;
            Vector2 normal = new Vector2(-axis.y,axis.x);
            float width = Mathf.Abs(follow.lossyScale.x)*3.96f;
            float power = bladePicture.color.a*(kind == Kind.Fall ? 0.70f : 0.40f)*Mathf.Max(0,AuraIntensity);
            int frame = Mathf.FloorToInt(age*24);
            // Geometry and opacity come from the current renderer, including
            // the 22% formation scale. No full-sized aura before the blade exists.
            BladeSheath(bladePicture,power*0.55f);
            for (int side = -1; side <= 1; side+=2)
            {
                float u = Mathf.Repeat(age*1.9f+Noise(side+9),1);
                Vector2 point = Vector2.Lerp(tip,guard,0.12f+u*0.68f)
                    + normal*side*width*Mathf.Lerp(0.06f,0.23f,u);
                float envelope = Mathf.Sin(u*Mathf.PI);
                Line(point,point+axis*Vector2.Distance(tip,guard)*0.12f,width*0.022f,power*envelope);
                if (Noise(frame*47+side+17) < 0.42f)
                    CurrentArc(point,point+axis*Mathf.Min(0.85f,Vector2.Distance(tip,guard)*0.18f),
                        width*0.028f,power*envelope,frame*47+side+27);
                if (kind == Kind.Fall)
                {
                    Vector2 start = Vector2.Lerp(tip,guard,0.44f)+normal*width*0.27f*side;
                    Line(start,start+axis*Mathf.Min(1.8f,size.x*0.22f),width*0.018f,power*0.50f);
                }
            }
        }
        void BladeSheath(SpriteRenderer sword, float power)
        {
            if (power <= 0.001f) return;
            float width = Mathf.Abs(sword.transform.lossyScale.x)*3.96f;
            int first = count*4;
            // Two short contour segments per edge replace the baked ribbon.
            // Follow the same source-pixel profile and blade-only widening as
            // SW05BladeUV, including the current formation/plant renderer fit.
            for (int side = -1; side <= 1; side+=2)
            {
                Vector2 previous = Vector2.zero;
                for (int point = 0; point < 3; point++)
                {
                    float y = point == 0 ? 90 : point == 1 ? 420 : 650;
                    float half = point == 0 ? 14 : point == 1 ? 38 : 59;
                    float v = y/1024;
                    float mask = Mathf.SmoothStep(0,1,Mathf.InverseLerp(0.015f,0.12f,v))
                        *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(0.62f,0.70f,v)));
                    // The existing shader widens around UV x=.5 (pixel 256).
                    float x = 256+(255+side*(half+2)-256)*(1+1.20f*mask);
                    Vector2 next = SwordPixel(sword,new Vector2(x,y));
                    if (point > 0) Line(previous,next,width*0.012f,power);
                    previous = next;
                }
            }
            if (kind == Kind.Planted || kind == Kind.Charge)
                for (int v = first; v < count*4; v++)
                    buffer.vertices[v].y = Mathf.Max(0.035f,buffer.vertices[v].y);
        }
        // SW05-local bounded arc. Keep the shared SW03/SW04 line routines and
        // their noise clocks untouched. Jitter scales with these shorter arcs.
        void CurrentArc(Vector2 a, Vector2 b, float width, float alpha, int id)
        {
            Vector2 axis = (b-a).normalized, normal = new Vector2(-axis.y,axis.x), previous = a;
            float jitter = Mathf.Min(0.12f,Vector2.Distance(a,b)*0.13f);
            for (int step = 1; step <= 5; step++)
            {
                Vector2 next = Vector2.Lerp(a,b,step/5f)
                    + normal*(step == 5 ? 0 : (Noise(id*31+step)-0.5f)*jitter*2);
                Line(previous,next,width,alpha);
                if (step == 3)
                {
                    Vector2 fork = next+normal*(Noise(id+19)>0.5f?jitter:-jitter)+axis*jitter;
                    Line(next,fork,width*0.55f,alpha*0.55f);
                    Line(fork,fork+axis*jitter,width*0.30f,alpha*0.25f);
                }
                previous = next;
            }
        }
        void PlantedEnergy()
        {
            bool alive = false;
            for (int i = 0; i < plantedCount; i++)
            {
                var picture = plantedPictures[i];
                if (picture == null || !picture.gameObject.activeInHierarchy) continue;
                alive = true;
                SwordCurrent(PlantedSite(picture),i,0,picture.color.a*0.58f*Mathf.Max(0,AuraIntensity),picture);
            }
            if (!alive) Destroy(gameObject);
        }
        void SwordCurrent(ElectricSite site, int index, float buildup, float power, SpriteRenderer sword)
        {
            Vector2 axis = (site.hilt-site.foot).normalized, normal = new Vector2(-axis.y,axis.x);
            float width = site.width, span = Vector2.Distance(site.hilt,site.foot);
            int frame = Mathf.FloorToInt(age*24), id = index*997;
            float gain = power*(0.75f+0.25f*Mathf.Sin(age*3.4f+Noise(id)*6.28f));
            // Eight sheath quads replace the two-quad fuller. At 54 swords the
            // idle maximum is 3780/4096 and charge is 5616/8192, without a new layer.
            if (sword != null) BladeSheath(sword,gain*(0.35f+buildup*0.30f));
            Line(site.foot-Vector2.right*width*0.13f,site.foot+Vector2.right*width*0.13f,
                width*0.035f,gain*(0.45f+buildup*0.25f));
            for (int side = -1; side <= 1; side+=2)
            {
                float u = Mathf.Repeat(age*(0.9f+buildup*1.5f)+Noise(id+side+4),1);
                Vector2 p = Vector2.Lerp(site.foot,site.hilt,0.08f+u*0.78f)
                    +normal*(side*width*Mathf.Lerp(0.10f,0.23f,u));
                float envelope = Mathf.Sin(u*Mathf.PI);
                Line(p,p+axis*span*0.10f,width*0.019f,gain*envelope);
                int flicker = id+frame*71+side*43;
                if (Noise(flicker) < 0.16f+buildup*0.58f)
                    CurrentArc(p,p+axis*Mathf.Min(span*0.16f,0.9f),width*0.025f,
                        gain*(0.65f+buildup*0.35f),flicker);
                if (Noise(flicker+11) < 0.10f+buildup*0.48f)
                    CurrentArc(site.foot,site.foot+new Vector2(side*width*(0.24f+Noise(id+8)*0.20f),0.05f),
                        width*0.020f,gain*0.75f,flicker+11);
            }
            if (buildup > 0.35f && Noise(id+frame*37) < buildup*0.55f)
                CurrentArc(site.hilt-normal*width*0.34f,site.hilt+normal*width*0.34f,
                    width*0.023f,gain*0.7f,id+frame*37);
        }
    }
}
