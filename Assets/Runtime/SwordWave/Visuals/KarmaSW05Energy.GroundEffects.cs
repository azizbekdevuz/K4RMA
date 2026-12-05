using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaSW05Energy
    {
        public static void GroundStrike(Transform root, KarmaGame game, Vector2 ground, float bodyHeight)
        {
            var fx = Create(root, game, Kind.GroundStrike, 0.38f);
            fx.name = "SW03 first ground strike / no damage";
            fx.at = ground; fx.size = new Vector2(bodyHeight * 0.60f, bodyHeight * 0.12f);
            fx.count = 0; fx.GroundStrikeEnergy(); fx.Upload();
        }
        void GroundStrikeEnergy()
        {
            float t = Mathf.Clamp01(age / life);
            float reveal = Mathf.SmoothStep(0, 1, age / 0.045f);
            float fade = 1 - Mathf.SmoothStep(0, 1, (t - 0.15f) / 0.85f);
            // Fixed world-space cracks, shallow enough to read as a floor hit.
            // No random walk, expanding hazard or new collision geometry.
            for (int ray = 0; ray < 7; ray++)
            {
                float a = ray * Mathf.PI * 2 / 7;
                Vector2 previous = at;
                for (int j = 1; j <= 5; j++)
                {
                    float u = j / 5f;
                    Vector2 next = at + new Vector2(Mathf.Cos(a) * size.x * u,
                        Mathf.Sin(a) * size.y * u + Mathf.Sin(ray * 7 + j * 4) * size.y * 0.18f);
                    next.x = Mathf.Clamp(next.x, KarmaStage.ArenaLeft + 0.02f, KarmaStage.ArenaRight - 0.02f);
                    next.y = Mathf.Max(0.025f, next.y);
                    Vector2 tip = Vector2.Lerp(previous, next, Mathf.Clamp01(reveal * 5 - j + 1));
                    Line(previous, tip, 0.028f * (1 - u * 0.65f), fade * (1 - u * 0.55f));
                    if (j == 3) Line(tip, tip + new Vector2(Mathf.Cos(a + 0.65f) * size.x * 0.13f, 0.045f), 0.012f, fade * 0.45f);
                    previous = next;
                }
            }
            float flash = 1 - Mathf.SmoothStep(0, 1, age / 0.14f);
            Line(at - Vector2.right * size.x * 0.12f, at + Vector2.right * size.x * 0.12f, 0.075f, flash);
            for (int i = 0; i < 6; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                Vector2 p = at + new Vector2(side * size.x * (0.05f + t * (0.18f + i * 0.025f)),
                    Mathf.Max(0, size.y * (t * 4 - t * t * 5)));
                Shard(p, new Vector2(side * 0.7f, 1).normalized, size.y * 0.30f * (1 - t), fade * 0.45f);
            }
        }

        public static void Landing(Transform root, KarmaGame game, Vector2 at, float width, Vector2 axis)
        {
            var node=FindEnergy(root,LandingName);
            var fx=node==null?null:node.GetComponent<KarmaSW05Energy>();
            if(fx==null)
            {
                int savedSeed=nextSeed;
                fx=Create(root,game,Kind.Landing,float.PositiveInfinity,4096);nextSeed=savedSeed;
                fx.name=LandingName;fx.display.sortingOrder=32;
                if(fx.buffer.landings==null)fx.buffer.landings=new LandingSite[54];
            }
            if(fx.landingCount>=fx.buffer.landings.Length)
                throw new System.InvalidOperationException("SW05 landing batch exceeds the 54-sword plan.");
            // Predict this frame's sampling time for new sites only. Existing
            // impacts keep advancing when another sword lands in the same batch.
            float born=fx.age+(fx.sampledFrame==Time.frameCount?0:Time.deltaTime);
            fx.buffer.landings[fx.landingCount++]=new LandingSite {
                at=at,axis=axis,width=width,born=born,seed=KarmaSwordScarRise.EnergySeed(at.x) };
        }
        void LandingEnergy()
        {
            for(int i=0;i<landingCount;)
            {
                var site=buffer.landings[i];float elapsed=Mathf.Max(0,age-site.born);
                if(elapsed>=LandingSeconds)
                {buffer.landings[i]=buffer.landings[--landingCount];continue;}
                float t=elapsed/LandingSeconds,fade=(1-t)*(1-t),spread=1-(1-t)*(1-t)*(1-t);
                float lo=Mathf.Max(KarmaStage.ArenaLeft,site.at.x-site.width*0.5f);
                float hi=Mathf.Min(KarmaStage.ArenaRight,site.at.x+site.width*0.5f);
                if(hi<=lo){i++;continue;}
                int first=count*4;seed=site.seed;
                Vector2 socket=new Vector2(site.at.x,0.08f);
                // One brief ignition and a shallow pressure ripple, with no
                // tall spokes or duplicate sprite bursts obscuring the sword.
                float flash=1-Mathf.SmoothStep(0,1,elapsed/0.09f);
                ScarLine(socket-Vector2.right*site.width*0.12f,socket+Vector2.right*site.width*0.12f,
                    0.07f*flash,flash*0.9f);
                for(int segment=0;segment<12;segment++)
                {
                    float a=segment*Mathf.PI*2/12,b=(segment+0.82f)*Mathf.PI*2/12;
                    Vector2 radius=new Vector2(site.width*(0.10f+spread*0.37f),0.035f+spread*0.055f);
                    Vector2 center=socket+Vector2.up*0.04f;
                    ScarLine(center+Vector2.Scale(Direction(a),radius),center+Vector2.Scale(Direction(b),radius),
                        0.024f*(1-t),fade*0.7f);
                }
                // Small, fast chips retain momentum and fall back to the floor.
                // The launch leans with the incoming blade; all vertices stay
                // inside the committed landing footprint, including at walls.
                for(int chip=0;chip<6;chip++)
                {
                    float side=chip%2==0?-1:1,n=ScarNoise(chip+811);
                    Vector2 velocity=new Vector2((side*(0.65f+n*1.1f)+site.axis.x*0.35f)*site.width,1.25f+n*1.45f);
                    Vector2 point=socket+velocity*elapsed+Vector2.down*(11*elapsed*elapsed);
                    if(point.y<0.025f || point.x<lo || point.x>hi)continue;
                    float settle=Mathf.SmoothStep(0,1,(point.y-0.025f)/0.055f);
                    Vector2 tangent=(velocity+Vector2.down*(22*elapsed)).normalized;
                    Shard(point,tangent,(0.055f+n*0.075f)*(1-t*0.65f),fade*settle*0.74f);
                }
                for(int v=first;v<count*4;v++)
                {buffer.vertices[v].x=Mathf.Clamp(buffer.vertices[v].x,lo,hi);buffer.vertices[v].y=Mathf.Max(0.015f,buffer.vertices[v].y);}
                i++;
            }
        }
        public static KarmaSW05Energy Scar(Transform root,KarmaGame game,Transform attack,Vector2 ground,Vector2 size,float life)
        {
            var fx=Create(root,game,Kind.Scar,life,512);fx.follow=attack;fx.at=ground;fx.size=size;
            fx.seed=KarmaSwordScarRise.EnergySeed(ground.x);
            ScarGroundImpact(root,game,ground,size.x);
            fx.name="SW03 travelling blade lightning / no damage";fx.display.sortingOrder=32;return fx;
        }
        public void SetScarBounds(Vector2 ground,Vector2 visualSize,float visibleHeight)
        {
            scarFloor=ground.y;
            // Follow the translated sprite profile, while ground sparks and
            // the electrical clipping plane remain on the actual surface.
            at=ground-Vector2.up*(visualSize.y-visibleHeight+KarmaSwordScarRise.VisualEmbedDepth(visualSize.y));
            size=visualSize;
        }
        public void SetCharge(float progress){charge=Mathf.Clamp01(progress);}
        public static KarmaSW05Energy ScarWarning(Transform root,KarmaGame game,Vector2 ground,float width,float life)
        {
            var fx=Create(root,game,Kind.ScarWarning,float.PositiveInfinity);fx.at=ground;fx.size=new Vector2(width,1);
            fx.seed=KarmaSwordScarRise.EnergySeed(ground.x);
            fx.name="SW03 electrically carved warning / no damage";fx.display.sortingOrder=11;return fx;
        }
        public static void ScarDissolve(Transform root,KarmaGame game,Vector2 ground,Vector2 size)
        {var fx=Create(root,game,Kind.ScarFade,KarmaSwordScarRise.AuraFadeSeconds);fx.SetScarBounds(ground,size,size.y);fx.seed=KarmaSwordScarRise.EnergySeed(ground.x);fx.display.sortingOrder=33;}

        float ScarNoise(int index)
        {
            unchecked
            {
                uint value=(uint)seed^((uint)index*0x9e3779b9u);
                value=(value^(value>>16))*0x7feb352du;
                value=(value^(value>>15))*0x846ca68bu;
                return ((value^(value>>16))>>8)*(1f/16777216);
            }
        }
        static void ScarGroundImpact(Transform root,KarmaGame game,Vector2 ground,float width)
        {
            const string name="SW03 grouped ground discharge / no damage";
            var node=FindEnergy(root,name);
            KarmaSW05Energy fx;
            if(node==null)
            {
                // One pooled mesh/draw for all 26 simultaneous floor impacts.
                // Do not advance the visual sequence of any other skill.
                int savedSeed=nextSeed;
                fx=Create(root,game,Kind.Eruption,0.17f,4096);nextSeed=savedSeed;
                fx.name=name;fx.sites=new Vector3[32];fx.display.sortingOrder=31;
            }
            else fx=node.GetComponent<KarmaSW05Energy>();
            if(fx.scarSiteCount<fx.sites.Length)
                fx.sites[fx.scarSiteCount++]=new Vector3(ground.x,ground.y,width);
            EmitSplinters(root,game,ground+Vector2.up*0.12f,
                ground.x-width*0.46f,ground.x+width*0.46f,2.4f,7,KarmaSwordScarRise.EnergySeed(ground.x));
        }
        // Reuse the existing two-facet shard mesh, material and mesh pool.
        // One draw and at most 384 live fragments per pattern, no physics or
        // per-fragment GameObjects. Full batches drop excess decoration only.
        static void EmitSplinters(Transform root,KarmaGame game,Vector2 at,
            float left,float right,float height,int amount,int seed)
        {
            var node=FindEnergy(root,SplinterName);
            var fx=node==null?null:node.GetComponent<KarmaSW05Energy>();
            if(fx==null)
            {
                int savedSeed=nextSeed;
                fx=Create(root,game,Kind.Splinters,float.PositiveInfinity,SplinterLimit*2);
                nextSeed=savedSeed;fx.name=SplinterName;fx.display.sortingOrder=4;
                if(fx.buffer.splinters==null)fx.buffer.splinters=new Splinter[SplinterLimit];
            }
            fx.splinterFrame=Time.frameCount;fx.display.enabled=true;
            float margin=Mathf.Min(0.12f,(right-left)*0.2f);
            at.x=Mathf.Clamp(at.x,left+margin,right-margin);
            for(int i=0;i<amount&&fx.splinterCount<SplinterLimit;i++)
            {
                float n=Mathf.Repeat(Mathf.Sin((seed%4096+i*31)*12.9898f)*43758.5453f,1);
                float duration=0.24f+n*0.24f;
                float vx=(i%2==0?-1:1)*(2+n*7);
                vx=Mathf.Clamp(vx,(left+margin-at.x)/duration,(right-margin-at.x)/duration);
                fx.buffer.splinters[fx.splinterCount++]=new Splinter {
                    origin=at,velocity=new Vector2(vx,Mathf.Min(height*0.82f/duration,3+n*10)),
                    born=fx.age,life=duration,length=0.12f+n*0.28f,
                    left=left,right=right,floor=at.y-0.12f,ceiling=at.y+height };
            }
            // LateUpdate builds and uploads once after all sites have emitted.
        }
        void SplinterEnergy()
        {
            for(int i=0;i<splinterCount;)
            {
                var s=buffer.splinters[i];float elapsed=age-s.born;
                if(elapsed>=s.life)
                {buffer.splinters[i]=buffer.splinters[--splinterCount];continue;}
                float t=Mathf.Clamp01(elapsed/s.life),fade=(1-t)*(1-t);
                Vector2 p=s.origin+s.velocity*elapsed+Vector2.down*(3*elapsed*elapsed);
                Vector2 axis=(s.velocity+Vector2.down*(6*elapsed)).normalized;
                int first=count*4;
                Shard(p,axis,s.length*(1-t*0.65f),fade*0.9f);
                // Clip the entire facet, including its bright tip, at safe gaps.
                for(int v=first;v<count*4;v++)
                {
                    buffer.vertices[v].x=Mathf.Clamp(buffer.vertices[v].x,s.left,s.right);
                    buffer.vertices[v].y=Mathf.Clamp(buffer.vertices[v].y,s.floor,s.ceiling);
                }
                i++;
            }
        }
        void ScarGroundEnergy()
        {
            float t=Mathf.Clamp01(age/life),fade=(1-t)*(1-t);
            for(int site=0;site<scarSiteCount;site++)
            {
                var origin=sites[site];seed=KarmaSwordScarRise.EnergySeed(origin.x);
                Vector2 ground=new Vector2(origin.x,origin.y+0.055f);
                float w=origin.z,gain=0.62f+ScarNoise(601)*0.14f;
                float radius=w*(0.13f+0.32f*(1-(1-t)*(1-t)));
                // The selected PNG already has a luminous base. Use two
                // outward ground impulses instead of painting a second circle.
                for(int side=-1;side<=1;side+=2)
                {
                    Vector2 p=ground+Vector2.right*side*radius;
                    ScarLine(p-Vector2.right*side*w*0.12f+Vector2.up*0.035f,p,0.030f,fade*gain);
                }
                ScarLine(ground-Vector2.right*w*0.12f,ground+Vector2.right*w*0.12f,0.085f,fade*gain);
                // A shallow, expanding pressure front stays inside this sword's
                // footprint; all 32 sites share the bounded 4096-quad mesh.
                float spread=1-(1-t)*(1-t)*(1-t);
                for(int step=0;step<10;step++)
                {
                    float a=step*Mathf.PI*2/10,b=(step+0.72f)*Mathf.PI*2/10;
                    var radius2=new Vector2(w*(0.12f+spread*0.32f),0.04f+spread*0.09f);
                    Vector2 center=ground+Vector2.up*0.09f;
                    ScarLine(center+Vector2.Scale(Direction(a),radius2),center+Vector2.Scale(Direction(b),radius2),
                        0.018f*(1-t),fade*gain*0.65f);
                }
                // A short grounded jet gives the eruption a distinct attack
                // frame. It vanishes before the quieter sustained electricity.
                float punch=1-Mathf.SmoothStep(0,1,t/0.55f);
                // Three asymmetric glass-like splinters open from the socket,
                // then burn away before the steel blade's sustained electricity.
                for(int blade=-1;blade<=1;blade++)
                {
                    float reach=w*(blade==0?1.05f:0.65f)*(0.45f+spread*0.55f);
                    Vector2 tip=ground+new Vector2(blade*w*0.32f,reach);
                    JudgementBlade(ground,tip,w*0.075f,punch*gain,site*11+blade+20);
                }
                ScarLine(ground-Vector2.right*w*0.15f,ground+Vector2.right*w*0.15f,
                    0.14f*punch,punch);
                for(int i=0;i<4;i++)
                {
                    float side=i%2==0?-1:1,launch=0.65f+ScarNoise(i+621)*0.60f;
                    float x=side*w*(0.08f+0.24f*t);
                    Vector2 p=ground+new Vector2(x,launch*t-0.45f*t*t);
                    Vector2 velocity=new Vector2(side*w*0.24f,launch-0.90f*t).normalized;
                    Shard(p,velocity,(0.18f+ScarNoise(i+631)*0.26f)*(1-t),fade*gain);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    Vector2 p=ground+Vector2.right*side*w*0.16f;
                    ScarArc(p,p+new Vector2(side*w*0.06f,0.45f+ScarNoise(side+651)*0.30f),0.055f,fade*gain,side+661);
                }
            }
        }

        void ScarEnergy()
        {
            float w=size.x,h=size.y;
            if(kind==Kind.ScarWarning)
            {
                float buildup=charge*charge*(3-2*charge);
                float imminent=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0.78f,1,charge));
                float pulse=0.32f+buildup*0.38f+imminent*0.30f;
                // A fixed, low fissure shows the committed footprint throughout
                // the countdown. Its luminous center fills as the cast charges.
                Vector2 previous=at+new Vector2(-w*0.43f,0.075f);
                for(int segment=1;segment<=8;segment++)
                {
                    float u=segment/8f;
                    Vector2 next=at+new Vector2(Mathf.Lerp(-w*0.43f,w*0.43f,u),
                        0.075f+(segment==8?0:(ScarNoise(segment+71)-0.5f)*0.075f));
                    float fill=Mathf.SmoothStep(0,1,(buildup-Mathf.Abs(u-0.5f)*1.5f)*4);
                    ScarLine(previous,next,0.018f+fill*0.015f,0.25f+fill*0.50f);
                    previous=next;
                }
                for(int side=-1;side<=1;side+=2)
                {
                    float x=at.x+side*w*0.46f;
                    Line(new Vector2(x,0.05f),new Vector2(x,0.20f+buildup*0.20f),0.035f,pulse);
                    float u=Mathf.Repeat(age*1.6f+ScarNoise(side+22),1);
                    float envelope=Mathf.Sin(u*Mathf.PI);
                    Shard(at+new Vector2(side*w*(0.42f-u*0.24f),0.08f+u*u*0.38f),
                        Vector2.up,0.12f+buildup*0.24f,pulse*envelope*0.65f);
                }
                // Stable floor ellipse communicates the locked area. A second,
                // contracting ripple communicates time without rotating the footprint.
                Ring(at+Vector2.up*0.08f,new Vector2(w*0.44f,0.18f),0,pulse*0.65f,20);
                float convergence=1-buildup;
                Ring(at+Vector2.up*0.09f,new Vector2(w*(0.16f+convergence*0.25f),0.06f+convergence*0.10f),
                    0,pulse*0.45f,16);
                // The same four-point star as the judgement blade, kept low
                // inside the committed floor mark rather than a false hit column.
                Vector2 seal=at+Vector2.up*(0.10f+buildup*0.12f);
                float sealWidth=w*(0.05f+buildup*0.06f),sealHeight=0.12f+buildup*0.24f;
                for(int side=-1;side<=1;side+=2)
                {
                    ScarLine(seal+Vector2.up*sealHeight,seal+Vector2.right*side*sealWidth,
                        0.012f,pulse*0.55f);
                    ScarLine(seal+Vector2.right*side*sealWidth,seal-Vector2.up*0.08f,
                        0.012f,pulse*0.45f);
                }
                if(charge>0.75f)
                {
                    // One closing cue, driven by the real charge progress;
                    // no strobing or extra hazard outside the marked cell.
                    float ready=Mathf.SmoothStep(0,1,(charge-0.75f)/0.25f);
                    ScarLine(at+new Vector2(-w*0.10f,0.10f),at+new Vector2(w*0.10f,0.10f),
                        0.035f,ready);
                    ScarLine(at+Vector2.up*0.08f,at+Vector2.up*(0.12f+ready*0.42f),0.022f,ready*0.65f);
                }
                return;
            }
            if(kind==Kind.ScarFade)
            {
                float t=Mathf.Clamp01(age/life),fade=(1-t)*(1-t);
                Vector2 retreat=-Vector2.up*KarmaSwordScarRise.RetractionDistance(age,size.y);
                int first=count*4;
                for(int i=0;i<4;i++)
                {
                    float y=0.12f+ScarNoise(i+31)*0.74f;
                    float side=i%2==0?-1:1;
                    Vector2 p=ScarEdge(y,side)+retreat+new Vector2(side*t*0.12f,0);
                    if(p.y<=scarFloor+0.04f)continue;
                    Shard(p,new Vector2(side*0.25f,1).normalized,(0.09f+ScarNoise(i+61)*0.14f)*fade,fade*0.5f);
                }
                if(t<0.38f && ScarNoise(81)>0.45f)
                    ScarArc(ScarEdge(0.35f,1)+retreat,ScarEdge(0.41f,1)+retreat,0.014f,fade*0.35f,81);
                for(int v=first;v<count*4;v++)buffer.vertices[v].y=Mathf.Max(scarFloor,buffer.vertices[v].y);
                return;
            }
            float energyAge=age-KarmaSwordScarRise.AuraDelay;
            if(energyAge<=0)return;
            float ignition=Mathf.Clamp01(energyAge/0.035f);
            bool emerging=energyAge<0.16f;
            // Two brief streams race up the corrected blade profile, then hand
            // over to intermittent arcs. Reuse the existing mesh and local clock.
            float surge=Mathf.Clamp01(energyAge/0.16f);
            // Small white-cyan star glints connect this rising blade to SW05's
            // fuller ornaments. One travelling crest, then quiet staggered sparks.
            for(int star=0;star<3;star++)
            {
                float y=0.32f+star*0.22f;
                Vector2 center=ScarEdge(y,0);
                if(center.y<=scarFloor+0.04f)continue;
                float crest=1-Mathf.Clamp01(Mathf.Abs(surge-y)*5);
                float gain=ignition*(0.10f+crest*0.65f)*(0.8f+ScarNoise(star+701)*0.2f);
                float span=Mathf.Min(size.x*0.065f,0.10f)*(0.65f+crest*0.35f);
                ScarLine(center-Vector2.up*span*2.8f,center+Vector2.up*span*2.8f,
                    0.018f,gain);
                ScarLine(center-Vector2.right*span,center+Vector2.right*span,
                    0.012f,gain*0.75f);
            }
            if(surge<1)
            {
                float crest=Mathf.Sin(surge*Mathf.PI)*0.75f;
                for(int side=-1;side<=1;side+=2)
                {
                    float head=Mathf.Lerp(0.16f,0.94f,surge);
                    // The crest traces the actual bevel instead of cutting a
                    // straight chord across the sword's changing silhouette.
                    float tail=Mathf.Max(0.08f,head-0.28f);
                    Vector2 previous=ScarEdge(tail,side);
                    for(int segment=1;segment<=6;segment++)
                    {
                        float u=segment/6f;
                        Vector2 next=ScarEdge(Mathf.Lerp(tail,head,u),side);
                        ScarLine(previous,next,Mathf.Lerp(0.014f,0.047f,u),crest*u*ignition);
                        previous=next;
                    }
                    // A single small spark leaves the moving front; the body
                    // of the blade remains opaque and adjacent gaps stay clear.
                    Shard(previous,new Vector2(side*0.22f,1).normalized,
                        0.16f+crest*0.12f,crest*ignition*0.8f);
                }
            }
            // The ascending crest releases one restrained tip flash. Its short
            // diagonal rays follow the sword's narrow silhouette, then disappear.
            float tipAge=energyAge-0.14f;
            if(tipAge>=0 && tipAge<0.10f)
            {
                float tipT=tipAge/0.10f,gain=Mathf.Sin(tipT*Mathf.PI)*(1-tipT);
                Vector2 tip=ScarEdge(0.98f,0);
                float ray=0.10f+gain*0.13f;
                ScarLine(tip-Vector2.up*ray,tip+Vector2.up*ray,0.022f,gain*0.8f);
                for(int side=-1;side<=1;side+=2)
                    ScarLine(tip-new Vector2(side*ray*0.45f,ray*0.22f),
                        tip+new Vector2(side*ray*0.45f,ray*0.22f),0.012f,gain*0.65f);
            }
            // Two event slots share the existing mesh. Each short discharge has
            // a stable jagged shape, a dark interval and a per-sword schedule.
            // No random-state changes, extra objects or per-frame allocations.
            for(int slot=0;slot<2;slot++)
            {
                float clock=energyAge*8.5f+ScarNoise(slot+301)*7;
                int pulse=Mathf.FloorToInt(clock),id=slot*997+pulse*23+401;
                float phase=clock-pulse;
                if(ScarNoise(id)>(emerging?0.82f:0.40f))continue;
                float duration=(emerging?0.40f:0.28f)+ScarNoise(id+1)*0.28f;
                if(phase>=duration)continue;
                float side=ScarNoise(id+2)>0.5f?1:-1;
                float y=0.13f+ScarNoise(id+3)*0.67f;
                float reach=0.08f+ScarNoise(id+4)*0.065f;
                Vector2 from=ScarEdge(y,side),to=ScarEdge(y+reach,side);
                float flash=ignition*Mathf.Sqrt(1-phase/duration)*(emerging?0.95f:0.78f);
                float extension=Mathf.SmoothStep(0,1,phase/(duration*0.28f));
                ScarArc(from,to,0.044f+ScarNoise(id+5)*0.016f,flash,id,extension);
                if(ScarNoise(id+6)>0.63f)
                    Shard(to,new Vector2(side*0.4f,1).normalized,0.15f+ScarNoise(id+7)*0.18f,flash*0.65f);
            }
            // Seat the electrical accent after the visible rise completes; only
            // its secondary sparks receive a tiny per-site delay.
            float burstAge=age-KarmaSwordScarRise.RiseSeconds-ScarNoise(501)*0.018f;
            if(burstAge>=0 && burstAge<0.13f)
            {
                float t=burstAge/0.13f,fade=(1-t)*(1-t);
                for(int i=0;i<2;i++)
                {
                    float side=i==0?-1:1,y=0.27f+ScarNoise(i+511)*0.38f;
                    ScarArc(ScarEdge(y,side),ScarEdge(y+0.15f,side),0.075f,fade,521+i);
                    Vector2 p=ScarEdge(0.75f+ScarNoise(i+531)*0.12f,side);
                    Shard(p+new Vector2(side*t*0.22f,t*0.55f),new Vector2(side*0.3f,1).normalized,
                        (0.32f+ScarNoise(i+541)*0.25f)*fade,fade*0.9f);
                }
            }
        }

        // Follow the selected wide blade, independently of contact width.
        // The clipping plane stays at the real floor during emergence.
        Vector2 ScarEdge(float y,float side)
        {
            float half=KarmaSwordScarRise.BladeHalfWidth(y);
            float x=Mathf.Min(size.x*0.49f,size.x*half+0.08f);
            var point=at+new Vector2(side*x,size.y*y);
            point.y=Mathf.Max(scarFloor+0.035f,point.y);
            return point;
        }
        void ScarArc(Vector2 a,Vector2 b,float width,float alpha,int id,float progress=1)
        {
            Vector2 axis=(b-a).normalized,n=new Vector2(-axis.y,axis.x),p=a;
            float jitter=Mathf.Min(0.20f,Vector2.Distance(a,b)*0.22f);
            for(int i=1;i<=5;i++)
            {
                Vector2 q=Vector2.Lerp(a,b,i/5f)+n*(i==5?0:(ScarNoise(id*17+i)-0.5f)*jitter*2);
                float extension=Mathf.Clamp01(progress*5-(i-1));
                if(extension<=0)break;
                ScarLine(p,Vector2.Lerp(p,q,extension),width,alpha);
                if(i==3 && extension>=1)
                {
                    Vector2 elbow=q+n*(ScarNoise(id+19)>0.5f?jitter:-jitter)+axis*0.05f;
                    Vector2 tip=elbow+(elbow-q)*0.45f+axis*0.10f;
                    ScarLine(q,elbow,width*0.65f,alpha*0.65f);
                    ScarLine(elbow,tip,width*0.4f,alpha*0.40f);
                }
                p=q;
            }
        }

        void ScarLine(Vector2 a,Vector2 b,float width,float alpha)
        {
            Quad(a,b,width*1.65f,new Color(0.21f,0.42f,0.72f,alpha*0.26f));
            Quad(a,b,width*0.55f,new Color(0.78f,0.89f,1.04f,alpha));
        }

    }
}
