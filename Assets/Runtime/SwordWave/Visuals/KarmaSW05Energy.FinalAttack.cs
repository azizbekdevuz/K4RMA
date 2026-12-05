using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaSW05Energy
    {
        public static KarmaSW05Energy Prepare(Transform root, KarmaGame game,
            System.Collections.Generic.List<KarmaSW05RainBlade> swords, float seconds)
        {
            // Build the approved sigil / helix / blade-fan composition from the
            // actual planted renderers. Presentation never changes damage bounds.
            var idle = FindEnergy(root,PlantedName);
            if (idle != null) { idle.gameObject.SetActive(false); Destroy(idle.gameObject); }
            // The detailed fan/sigil mesh needs 11,772 quads for 54 isolated sites.
            // Reserve once and reuse; never truncate later swords or change their shape.
            var fx = Create(root, game, Kind.Charge, seconds, 16384);
            var sorted = swords.ToArray();
            System.Array.Sort(sorted, (a, b) => a.ExplosionCenter.x.CompareTo(b.ExplosionCenter.x));
            fx.chargeSwords = sorted;
            fx.sites = new Vector3[sorted.Length];
            fx.chargeFeet = new Vector2[sorted.Length]; fx.chargeHilts = new Vector2[sorted.Length];
            for (int i = 0; i < sorted.Length; i++)
            {
                var blade = sorted[i]; var p = blade.ExplosionCenter;
                fx.sites[i] = new Vector3(blade.ElectricFoot.x, p.y, blade.PlantedBlastSize.x);
                fx.chargeFeet[i] = blade.ElectricFoot; fx.chargeHilts[i] = blade.ElectricHilt;
            }
            // Consume the committed gameplay bounds; cosmetic anchors never
            // determine damage. The normal final volley merges into one zone.
            var intervals = new Vector3[sorted.Length];
            for (int i = 0; i < sorted.Length; i++)
            {
                var blade = sorted[i]; var p = blade.ExplosionCenter; var extent = blade.ExplosionSize;
                intervals[i] = new Vector3(p.x - extent.x / 2, p.x + extent.x / 2, extent.y);
            }
            System.Array.Sort(intervals, (a, b) => a.x.CompareTo(b.x));
            var merged = new System.Collections.Generic.List<Vector3>();
            foreach (var interval in intervals)
            {
                if (merged.Count > 0 && interval.x <= merged[merged.Count - 1].y)
                {
                    var zone = merged[merged.Count - 1]; zone.y = Mathf.Max(zone.y, interval.y);
                    merged[merged.Count - 1] = zone;
                }
                else merged.Add(interval);
            }
            fx.zones = merged.ToArray();
            fx.FinalEnergy(); fx.Upload();
            return fx;
        }
        void RefreshChargeAnchors()
        {
            // The last swords still finish their brief planting settle during
            // charge. Follow those renderers without moving any damage bounds.
            if(chargeSwords==null)return;
            for(int i=0;i<chargeSwords.Length;i++)if(chargeSwords[i]!=null)
            {chargeFeet[i]=chargeSwords[i].ElectricFoot;chargeHilts[i]=chargeSwords[i].ElectricHilt;}
        }
        public void Ignite()
        {
            if (kind != Kind.Charge) return;
            kind = Kind.Detonation; age = 0; life = DetonationVisualSeconds; display.sortingOrder = 4; // Below character bodies (order 5).
            display.enabled = true;
            detonationFrame = Time.frameCount;
            // Replace the charge draw immediately on the real shared release.
            // The first render must see the peak, even on a long release frame.
            count = 0; CapacityExceeded = false;
            FinalEnergy(); Upload();
            foreach(var zone in zones)
            {
                int clusters=Mathf.Clamp(Mathf.CeilToInt((zone.y-zone.x)/1.4f),1,48);
                for(int cluster=0;cluster<clusters;cluster++)
                {
                    float x=Mathf.Lerp(zone.x,zone.y,(cluster+0.3f+Noise(cluster+500)*0.4f)/clusters);
                    EmitSplinters(transform.parent,game,new Vector2(x,0.16f),
                        zone.x,zone.y,zone.z,7,seed+cluster);
                }
            }
            // Historical fade belongs to the encounter, not a 120ms damage
            // owner. There is no delayed residual-electricity phase.
        }

        // Final presentation recovered from 036c22b, formerly in
        // KarmaSW05VFX.cs. No magnetic/residual pass.
        void HazardVolumes(float t, bool detonation)
        {
            foreach (var zone in zones)
            {
                int first = count*4;
                float left = zone.x, right = zone.y, height = zone.z;
                float pulse = detonation ? Mathf.Exp(-t*7) : 0.5f+t*0.5f;
                var tint = Blue; tint.a = detonation ? pulse*0.16f : 0.025f+t*0.035f;
                Quad(new Vector2(left,height/2),new Vector2(right,height/2),height/2,tint);
                // Exact ceiling and sides; the player sees where feet must go.
                Line(new Vector2(left,height),new Vector2(right,height),0.035f,pulse*0.75f);
                Line(new Vector2(left,0),new Vector2(left,height),0.035f,pulse);
                Line(new Vector2(right,0),new Vector2(right,height),0.035f,pulse);
                for (float x = left+0.6f; x < right; x += 2.4f)
                {
                    float y = detonation ? height*(0.1f+0.85f*(1-Mathf.Pow(1-t,3))) : height*Mathf.Repeat(t*1.5f,1);
                    Line(new Vector2(x,y),new Vector2(x,y+Mathf.Min(0.35f,height-y)),0.035f,pulse*0.55f);
                }
                ClipFinalRegion(first,zone);
            }
        }
        // A tapered strip with a transparent edge. Unlike a widened line this
        // keeps the open ends of the approved ribbons thin and pointed.
        void RibbonSegment(Vector2 a, Vector2 b, float wa, float wb, float alpha)
        {
            Vector2 d = (b-a).normalized, n = new Vector2(-d.y,d.x);
            for (int layer=0;layer<2;layer++)
            {
                if (count >= buffer.capacity) { CapacityExceeded=true; return; }
                float scale=layer==0?2.6f:1;
                int v=count++*4;
                buffer.vertices[v]=a-n*wa*scale; buffer.vertices[v+1]=a+n*wa*scale;
                buffer.vertices[v+2]=b-n*wb*scale; buffer.vertices[v+3]=b+n*wb*scale;
                Color c=layer==0?Blue:White; c.a=alpha*(layer==0?0.18f:1);
                for(int k=0;k<4;k++)buffer.colors[v+k]=c;
            }
        }
        void Facet(Vector2 a,Vector2 b,Vector2 c,Color tint,float rootAlpha,float tipAlpha)
        {
            if(count>=buffer.capacity){CapacityExceeded=true;return;}
            int v=count++*4;
            buffer.vertices[v]=a;buffer.vertices[v+1]=b;
            buffer.vertices[v+2]=buffer.vertices[v+3]=c;
            tint.a=rootAlpha;buffer.colors[v]=buffer.colors[v+1]=tint;
            tint.a=tipAlpha;buffer.colors[v+2]=buffer.colors[v+3]=tint;
        }
        // Angular, asymmetric sword-energy planes: blue outer glass, cyan bevel,
        // white split core and a hooked shoulder. No identical triangular rays.
        void JudgementBlade(Vector2 root,Vector2 tip,float breadth,float power,int id)
        {
            Vector2 d=tip-root,n=new Vector2(-d.y,d.x).normalized;
            Vector2 shoulder=root+d*(0.42f+Noise(id)*0.13f);
            Vector2 left=shoulder-n*breadth,right=shoulder+n*breadth*0.58f;
            Vector2 notch=root+d*0.67f-n*breadth*0.13f;
            Facet(root,left,tip,Blue,power*0.13f,power*0.06f);
            Facet(root,right,tip,Blue,power*0.27f,power*0.08f);
            Facet(root,left,notch,new Color(0.38f,0.65f,0.94f),power*0.40f,power*0.24f);
            Facet(root,shoulder+n*breadth*0.16f,tip,White,power*0.83f,power*0.18f);
            Facet(root,shoulder-n*breadth*0.12f,notch,White,power*0.95f,power*0.75f);
            Vector2 hook=left+d*0.15f-n*breadth*0.23f;
            Facet(left,notch,hook,White,power*0.65f,power*0.12f);
            RibbonSegment(left,notch,breadth*0.032f,0,power*0.8f);
            RibbonSegment(right,tip,breadth*0.02f,0,power*0.7f);
        }
        int FinalSite(Vector3 zone,int cluster,int clusters)
        {
            float target=zone.x+(zone.y-zone.x)*(cluster+0.5f)/clusters;
            int nearest=-1;float distance=float.PositiveInfinity;
            for(int i=0;i<sites.Length;i++)
            {
                if(sites[i].x<zone.x || sites[i].x>zone.y)continue;
                float d=Mathf.Abs(sites[i].x-target);
                if(d<distance){distance=d;nearest=i;}
            }
            return nearest;
        }
        void GroundSigil(Vector2 foot,float radius,float power,float contraction,int steps)
        {
            for(int ring=0;ring<2;ring++)
            {
                float r=radius*(ring==0?1:0.66f)*(1-contraction*0.28f);
                for(int j=0;j<steps;j++)
                {
                    if((j+ring*2)%7==0)continue;
                    float a=j*Mathf.PI*2/steps,b=(j+0.88f)*Mathf.PI*2/steps;
                    Vector2 p=foot+new Vector2(Mathf.Cos(a)*r,Mathf.Sin(a)*r*0.16f);
                    Vector2 q=foot+new Vector2(Mathf.Cos(b)*r,Mathf.Sin(b)*r*0.16f);
                    Line(p,q,0.014f,power*(ring==0?0.55f:0.8f));
                }
            }
            for(int i=0;i<4;i++)
            {
                float a=i*Mathf.PI*0.5f;
                Vector2 p=foot+new Vector2(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius*0.16f);
                Vector2 h=new Vector2(radius*0.07f,0),v=new Vector2(0,0.065f);
                Line(p-h,p+v,0.012f,power);Line(p+v,p+h,0.012f,power);
                Line(p+h,p-v,0.012f,power);Line(p-v,p-h,0.012f,power);
            }
        }
        void FinalEnergy()
        {
            if (kind == Kind.Detonation && age >= life) return;
            float t=Mathf.Clamp01(age/life);
            if(kind==Kind.Detonation){FinalEruption(t);return;}
            float compression=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0.65f,1,t));
            // Ground countdown and the existing winding aura only. Eruption
            // geometry starts exclusively on the shared damage/release frame.
            float winding=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0.12f,0.48f,t));
            foreach(var zone in zones)
            {
                int first=count*4,clusters=Mathf.Clamp(Mathf.CeilToInt((zone.y-zone.x)/3.8f),1,18);
                WarningGround(zone.x,zone.y,t,0.68f+0.32f*t);
                // Light boundary strokes announce the actual jump-clearance ceiling.
                for (int k = 0; k < clusters * 4; k++)
                {
                    float x0 = Mathf.Lerp(zone.x, zone.y, k / (float)(clusters * 4));
                    float x1 = Mathf.Lerp(zone.x, zone.y, (k + 1f) / (clusters * 4));
                    Line(new Vector2(x0, zone.z - 0.025f), new Vector2(x1, zone.z - 0.025f), 0.014f,
                        (0.25f + 0.18f * t) * (0.7f + 0.3f * Mathf.Sin(age * 8 + k)));
                }
                for (int side = 0; side < 2; side++)
                {
                    float x = side == 0 ? zone.x : zone.y;
                    Line(new Vector2(x, 0.04f), new Vector2(x, zone.z - 0.025f), 0.014f, 0.28f + 0.2f * t);
                }
                int previous=-1,steps=zones.Length>20?10:24;
                for(int cluster=0;cluster<clusters;cluster++)
                {
                    int i=FinalSite(zone,cluster,clusters);if(i<0||i==previous)continue;previous=i;
                    Vector2 foot=chargeFeet[i],hilt=chargeHilts[i];
                    float span=Mathf.Min(Vector2.Distance(foot,hilt),zone.z*0.6f);
                    Vector2 axis=(hilt-foot).normalized,n=new Vector2(-axis.y,axis.x);
                    float width=Mathf.Min(sites[i].z*0.46f,(zone.y-zone.x)/clusters*0.46f);
                    float power=0.4f+t*0.6f;
                    GroundSigil(foot,width,power*(1-compression*0.8f),compression,steps);
                    // Two counter-wound open coils follow the planted sword, then
                    // collapse into its fuller rather than expanding before impact.
                    for(int coil=0;coil<2;coil++)
                        for(int k=0;k<steps;k++)
                        {
                            float u=k/(float)steps,v=(k+1f)/steps;
                            float a=u*7.8f-age*5+coil*Mathf.PI,b=v*7.8f-age*5+coil*Mathf.PI;
                            float r=width*0.34f*(1-compression*0.94f);
                            Vector2 p=foot+axis*(u*span)+n*(Mathf.Sin(a)*r*(0.5f+u*0.5f));
                            Vector2 q=foot+axis*(v*span)+n*(Mathf.Sin(b)*r*(0.5f+v*0.5f));
                            float alpha=power*winding*(1-compression*0.78f)*Mathf.Sin(u*Mathf.PI)*(0.3f+0.7f*(Mathf.Cos(a)*0.5f+0.5f));
                            RibbonSegment(p,q,0.019f*Mathf.Sin(u*Mathf.PI),0.019f*Mathf.Sin(v*Mathf.PI),alpha);
                        }
                    Line(foot,foot+axis*span,0.018f,power*(0.25f+compression*0.5f));
                    for(int side=-1;side<=1;side+=2)
                    {
                        Vector2 elbow=foot+new Vector2(side*width*0.5f,0.16f);
                        Line(foot,elbow,0.022f,power*(1-compression));
                        Line(elbow,foot+new Vector2(side*width,0),0.012f,power*(1-compression));
                        RibbonSegment(foot,foot+axis*span*0.75f+n*side*width*0.42f,
                            0.03f,0,compression*0.3f);
                    }
                }
                ClipFinalRegion(first,zone);
            }
        }
        void FinalEruption(float t)
        {
            float travel=1-Mathf.Pow(1-t,3),tail=(1-t)*(1-t);
            float peak=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(0.18f,0.72f,t));
            float opening=1-Mathf.Pow(1-Mathf.Clamp01(t/0.23f),3);
            float flash=1-Mathf.SmoothStep(0,1,t/0.24f);
            foreach(var zone in zones)
            {
                int first=count*4;
                float width=zone.y-zone.x,height=zone.z;
                int cells=Mathf.Clamp(Mathf.CeilToInt(width/1.1f),2,72);
                float step=width/cells;
                // Restore the broad, simultaneous burst and its original tail.
                // All ridges share one ceiling; overlapping roots fill the zone.
                for(int cell=0;cell<cells;cell++)
                {
                    int key=cell*31+Mathf.FloorToInt(zone.x*13)+1700;
                    float x=zone.x+(cell+0.5f)*step;
                    float h=height-0.04f;
                    float lean=(Noise(key+1)-0.5f)*step*0.65f;
                    Vector2 left=new Vector2(x-step*0.61f,0.04f);
                    Vector2 right=new Vector2(x+step*0.61f,0.04f);
                    Vector2 crest=new Vector2(x+lean,h);
                    if(peak>0.001f)
                    {
                        EruptionPlume(new Vector2(x,0.04f),step*0.85f,h,travel,peak,key);
                        if(cell%2==1)
                        {
                            // Slightly firmer electrical cores preserve the old
                            // silhouette without raising the broad plume glow.
                            Bolt(new Vector2(x,0.22f),crest,0.062f,peak,key+3);
                            Vector2 fork=Vector2.Lerp(new Vector2(x,0.22f),crest,0.55f);
                            Bolt(fork,fork+new Vector2(step*0.55f,height*0.17f),0.032f,peak*0.75f,key+4);
                        }
                        if(flash>0.001f)
                            EruptionPlume(new Vector2(x,0.04f),step*1.12f,h*0.48f,travel,flash,key+37);
                        Vector2 front=new Vector2(x+lean*0.4f,h*(0.10f+opening*0.44f));
                        RibbonSegment(front-Vector2.right*step*0.42f,front+Vector2.right*step*0.42f,
                            0.035f,0.012f,flash*0.8f);
                    }
                    Line(left,right,0.14f+opening*0.10f,flash*0.9f);
                    for(int j=0;j<5;j++)
                    {
                        float u=Noise(key+j+9);
                        Vector2 p=new Vector2(x+(u-0.5f)*step,
                            height*(0.08f+u*0.65f)*(0.55f+travel*0.45f));
                        Vector2 axis=new Vector2((Noise(key+j+15)-0.5f)*1.2f,1).normalized;
                        RibbonSegment(p-axis*(0.10f+travel*0.38f),p,
                            0.022f*(1-t),0,tail*0.8f);
                        Shard(p,axis,(0.16f+u*0.18f)*(1-t),tail*0.9f);
                    }
                }
                ClipFinalRegion(first,zone);
            }
        }
        void EruptionPlume(Vector2 origin,float breadth,float height,float travel,float power,int key)
        {
            // Vertex-alpha feathering gives a continuous area burst without
            // new textures, particles, materials or a rectangular light panel.
            // Four transverse lanes soften the sides; eight bands bend upward.
            const int bands=8,lanes=4;
            for(int band=0;band<bands;band++)for(int lane=0;lane<lanes;lane++)
            {
                if(count>=buffer.capacity){CapacityExceeded=true;return;}
                int v=count++*4;
                for(int corner=0;corner<4;corner++)
                {
                    float u=(band+corner/2)/(float)bands;
                    float side=(lane+corner%2)/(float)lanes*2-1;
                    float bend=Mathf.Sin(u*5+Noise(key+5)*6+travel*1.2f)*breadth*u*0.34f;
                    float spread=breadth*(1-u*0.66f)*(0.9f+Mathf.Sin(u*8+key)*0.1f);
                    buffer.vertices[v+corner]=origin+new Vector2(bend+side*spread,u*height);
                    float feather=1-side*side;
                    float fade=Mathf.Pow(1-u,0.48f);
                    float crestBlend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0.65f,0.90f,u));
                    float ripple=0.84f+0.16f*Mathf.Lerp(Mathf.Sin(u*13-travel*4+key),
                        Mathf.Sin(u*13-travel*4),crestBlend);
                    float white=Mathf.Clamp01(1.02f-u*0.64f-travel*0.28f);
                    buffer.colors[v+corner]=new Color(
                        Mathf.Lerp(Blue.r,White.r,white),Mathf.Lerp(Blue.g,White.g,white),
                        Mathf.Lerp(Blue.b,White.b,white),power*feather*fade*ripple*0.92f);
                }
            }
        }
        void ClipFinalRegion(int first, Vector3 zone)
        {
            for (int v = first; v < count*4; v++)
            {
                buffer.vertices[v].x = Mathf.Clamp(buffer.vertices[v].x,zone.x,zone.y);
                buffer.vertices[v].y = Mathf.Clamp(buffer.vertices[v].y,0,zone.z);
            }
        }
    }
}
