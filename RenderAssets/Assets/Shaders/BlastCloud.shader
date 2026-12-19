Shader "VFXReconfigured/BlastCloud"
{
    // VFX Reconfigured 1.2: its own explosion for the "antimatter" and "mushroom" looks (Core/BlastCloud.cs gives its
    // shape over time; Rendering/BlastClouds.cs sets these values every frame). Drawn on a quad over the whole view (as
    // TintSphere), in the cloud's own frame (_BcFrame: world to cloud, the burst point at the origin, +Y the local
    // vertical): the view ray is marched through a sphere round the cloud, front to back, up to the scene's depth.
    //  - the fireball/cap: a sphere that rolls into a torus (_BcShape0.z) as it rises, its edge broken by noise; its fire
    //    glows from white-hot to the look's cool colour as it cools; its smoke is lit by the sun (two samples towards it
    //    for its shadow) and the sky;
    //  - the stem: drawn up from the ground under a burst near it;
    //  - light with no density: the ionised air's halo round a young antimatter fireball; in space, the plasma shell;
    //  - (1.2.2) the shock: a thin condensation dome racing out, and the dust it throws up rolling out along the ground;
    //  - (1.2.2) the flash, on the near camera only: the screen washed white and a glare round the burst, less of both
    //    where the scene hides the burst;
    //  - (1.2.2) its noise from a tileable 3D volume (_BcNoise, Core/CloudNoise.cs): large lumps and billows, then fine
    //    billows eating into the edges.
    //  - (1.3.4) seen through the air's haze (fading with distance), and through the Mushroom Bomb's lingering deck and
    //    the fog under it where they lie between it and the eye (each sample dimmed by what's in front of it: the deck
    //    as a slab of its mean density, the fog as one of its mean; the deck itself is drawn before this, behind).
    // tools/CloudPreview/CloudField.cs is a C# copy of this field (for tuning on the CPU): keep the two the same.
    Properties
    {
        _BcShape0 ("Cap height, cap radius, roll, ground depth", Vector) = (0,100,0,1000000)
        _BcShape1 ("Stem radius, stem top, stem strength, smoke", Vector) = (0,0,0,1)
        _BcHeat ("Heat, glow, halo, glow floor", Vector) = (1,1,0,0.1)
        _BcShell ("Shell radius, thickness, glow, space", Vector) = (0,1,0,0)
        _BcTime ("Age, seed, halo radius, -", Vector) = (0,0,100,0)
        _BcBound ("Bound centre height, radius, -, -", Vector) = (0,200,0,0)
        _BcClip ("This camera's depth range: from, to (m)", Vector) = (0,1000000,0,0)
        _BcHot ("Hot fire", Color) = (1,0.96,1,1)
        _BcWarm ("Warm fire", Color) = (0.8,0.6,1,1)
        _BcCool ("Cool fire", Color) = (0.45,0.25,0.8,1)
        _BcAlbedo ("Smoke colour", Color) = (0.86,0.85,0.9,1)
        _BcHaloCol ("Halo colour", Color) = (0.55,0.5,1,1)
        _BcSun ("Sun direction (cloud frame), -", Vector) = (0.5,0.8,0.3,1)
        _BcSunCol ("Sun colour", Color) = (1,0.96,0.9,1)
        _BcSky ("Sky light", Color) = (0.45,0.55,0.7,1)
        _BcShock ("Shock radius, strength, surge radius, surge height", Vector) = (0,0,0,1)
        _BcFlash ("Wash, glare, surge strength, lingering fire", Vector) = (0,0,0,0)
        _BcBolt ("Lightning in it: where (cloud frame), radius", Vector) = (0,0,0,1)
        _BcBoltCol ("Lightning's colour x brightness", Color) = (0,0,0,0)
        _BcOrigin ("The burst (world), near camera", Vector) = (0,0,0,0)
        _BcAtmos ("Cap squash, shock stretch, burst altitude, scale height", Vector) = (1,0,0,1000000)
        _BcHaze ("Haze: per metre at sea level, scale height (m), -, -", Vector) = (0,8000,0,0)
        _BcHazeCol ("Haze colour", Color) = (0.6,0.68,0.8,1)
        _BcDeck0 ("Deck in front: body radius, middle, half thickness, radius", Vector) = (600000,0,1,0)
        _BcDeck1 ("Deck in front: opacity, depth, seed, fog per metre at the ground", Vector) = (0,6,0,0)
        _BcDeck2 ("Deck's fog: thinning height (m), share left aloft, -, -", Vector) = (300,0.3,0,0)
        _BcNoise ("Noise volume", 3D) = "" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+40" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma only_renderers d3d11 glcore metal
            #include "UnityCG.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4x4 _BcFrame;
            float4 _BcShape0, _BcShape1, _BcHeat, _BcShell, _BcTime, _BcBound, _BcClip;
            float4 _BcHot, _BcWarm, _BcCool, _BcAlbedo, _BcHaloCol, _BcSun, _BcSunCol, _BcSky, _BcShock, _BcFlash, _BcOrigin, _BcAtmos, _BcBolt, _BcBoltCol, _BcHaze, _BcHazeCol, _BcDeck0, _BcDeck1, _BcDeck2;
            float4x4 _BcDeckFrame;   // (1.3.4) this cloud's frame to the deck's
            sampler3D _BcNoise;
            static const float3 DustCol=float3(0.26,0.23,0.2);   // (1.3.4: dark, was 0.62,0.56,0.48)
            struct v2f { float4 pos:SV_POSITION; float3 view:TEXCOORD0; float4 screen:TEXCOORD1; };
            v2f vert(float4 vertex:POSITION)
            {
                v2f o;
                // A quad one metre in front of the eye, wider than the view (as TintSphere's).
                float3 v=float3(vertex.x*1.5/UNITY_MATRIX_P[0][0],vertex.y*1.5/UNITY_MATRIX_P[1][1],-1);
                o.pos=mul(UNITY_MATRIX_P,float4(v,1));
                o.view=v;
                o.screen=ComputeScreenPos(o.pos);
                return o;
            }
            // Density (0..1) at p (cloud frame, metres), the fire's temperature there (0..1) and how much of it is dust (0..1).
            float Density(float3 p,bool detail,out float heat,out float dust,out float flame)
            {
                heat=0; dust=0; flame=0;
                if(_BcShell.w>0.5) return 0;
                float R=max(_BcShape0.y,0.5), capH=_BcShape0.x, roll=_BcShape0.z, ground=_BcShape0.w;
                float3 q=p-float3(0,capH,0);
                float rxz=length(q.xz);
                // The cap: a ball that flattens and rolls into a thick ring (its gas up the outside, in over the top).
                float M=0.42*R*roll, m=R-M;
                float dy=q.y*_BcAtmos.x*(q.y<0?1+0.35*roll:1), dr=rxz-M;
                float dt=sqrt(dr*dr+dy*dy)/m;                       // 0 on the cap's core (ring), 1 at its surface
                float seed=_BcTime.y, age=_BcTime.x;
                float3 np=p*(1/(1.6*R))+float3(seed,seed*0.37,seed*0.71)+float3(0,-0.04*age*saturate(roll+0.2)/max(1,R/300),0);
                float4 n0=tex3Dlod(_BcNoise,float4(np,0));
                float pw=0.55*n0.r+0.45*n0.g;                       // (large lumps and billows)
                float d=saturate((1-dt)*2.4+(pw-0.5)*(2.4+1.4*saturate(q.y/R)));   // (lumpier on top)
                heat=_BcHeat.x*(0.55+0.45*saturate(1.2-dt))*(0.8+0.4*pw);       // (hot right through while young; the core keeps it longest)
                heat=max(heat,_BcHeat.x*_BcHeat.x)*(d>0?1:0);
                float above=p.y+ground;
                float stemR=_BcShape1.x, stemTop=_BcShape1.y, stemS=_BcShape1.z;
                if(stemS>0.001&&p.y<stemTop&&above>0)
                {
                    float rs=stemR*(1+1.4*exp(-above/(0.3*R)));
                    float stem=saturate((1-rxz/rs)*2.2+(pw-0.5)*2.4)*stemS*smoothstep(stemTop,stemTop-0.5*R,p.y);
                    d=max(d,stem*0.9);
                }
                // (1.3) The Mushroom Bomb's lingering fire: in the stem's core and the cap's, in billowing tongues, pulsing in
                // waves that run up the stem.
                float linger=_BcFlash.w;
                if(linger>0.001)
                {
                    float pulse=0.65+0.35*sin(age*2.2-p.y/R*4+seed*3);
                    float capF=saturate((0.65-dt)*2.2+(pw-0.5)*3);
                    float stemF=0;
                    if(stemS>0.001&&p.y<stemTop&&above>0)
                    {
                        float rs=stemR*(1+1.4*exp(-above/(0.3*R)));
                        stemF=saturate((1-rxz/(0.7*rs))*1.8+(n0.g-0.5)*2.5)*stemS;
                    }
                    flame=linger*pulse*max(capF,stemF);
                }
                d*=_BcShape1.w;
                // The dust thrown up and rolling out along the ground.
                float surgeR=_BcShock.z, surgeH=max(_BcShock.w,0.1), surgeS=_BcFlash.z;
                if(surgeS>0.001&&above>-1&&above<1.8*surgeH)
                {
                    float rp=length(p.xz);
                    float a=(rp-0.6*surgeR)/(0.45*surgeR), b=above/surgeH;
                    float surge=saturate((1-(a*a+b*b))*1.6+(pw-0.5)*3)*surgeS*0.55;
                    if(surge>d) { dust=1; d=surge; flame=0; }
                }
                if(detail&&d>0.001&&d<1)
                {
                    // (fine billows eat into the edges: cauliflower)
                    float nb=tex3Dlod(_BcNoise,float4(np*3.1+float3(0.31,0.17,0.53),0)).b;
                    float na=tex3Dlod(_BcNoise,float4(np*7.3+float3(0.71,0.43,0.29),0)).a;
                    float det=0.65*nb+0.35*na;
                    d=saturate(d*(1.35-0.9*(1-det))-0.12*(1-det));
                }
                // The condensation dome: a thin, frayed white shell racing out, reaching farther up into the thinner air, and
                // only where there's moisture to condense (thinning out with height).
                float shockR=_BcShock.x, shockS=_BcShock.y;
                if(shockS>0.001&&above>0)
                {
                    float r=length(p), up=p.y/max(r,1e-3), stretch=_BcAtmos.y;
                    float rs=max(shockR*(1+stretch*max(up,0)-0.15*stretch*max(-up,0)),1);
                    float x=(r-rs)/(0.06*rs);
                    float wet=exp(-max(_BcAtmos.z+p.y,0)/(2*_BcAtmos.w));
                    float dome=saturate((1-x*x)*1.2+(pw-0.5)*2.5)*shockS*0.45*wet;
                    if(dome>d) { dust=0; heat=0; flame=0; d=dome; }
                }
                return d;
            }
            // Light added along the ray without density (the ionised air's halo; in space the plasma shell and its core).
            float3 FreeLight(float3 p)
            {
                float r=length(p);
                float R=max(_BcShape0.y,1);
                if(_BcShell.w>0.5)
                {
                    float x=(r-_BcShell.x)/max(_BcShell.y,0.5);
                    float shell=_BcShell.z*exp(-x*x);
                    float core=_BcHeat.x*exp(-r*r/(R*R));
                    return (lerp(_BcWarm.rgb,_BcHot.rgb,_BcShell.z)*shell+_BcHot.rgb*core*2)/R;
                }
                if(_BcHeat.z<=0.001) return 0;
                float hr=max(_BcTime.z,1), h=r/hr;
                return _BcHaloCol.rgb*(_BcHeat.z*0.6*exp(-h*h*2.5)/hr);
            }
            // (1.3.4) The deck's edge and cover at q (deck frame): BlastCanopy.shader's Edge and Cover.
            float DeckCover(float3 q)
            {
                float Rb=_BcDeck0.x, R=max(_BcDeck0.w,1), seed=_BcDeck1.z;
                float3 u=normalize(q+float3(0,Rb,0));
                float along=acos(clamp(u.y,-1,1))*Rb;
                float big=tex3Dlod(_BcNoise,float4(q.x/(0.9*R)+seed,q.z/(0.9*R)+0.5*seed,0.21+0.1*seed,0)).r;
                float n=tex3Dlod(_BcNoise,float4(q.x/30000+seed,q.z/30000,0.37+0.1*seed,0)).r;
                return smoothstep(0,0.25*R,R-(along+(big-0.5)*0.8*R+(n-0.5)*0.3*R));
            }
            // (1.3.4.1) How thick the deck and its fog are at q (deck frame), per metre: the deck a slab of its mean density
            // between its underside and top, the fog under it as BlastCanopy's (thick at the ground, a haze aloft), both
            // only where the deck lies overhead.
            float DeckSigma(float3 q,float deckSigma,float base,float top)
            {
                float alt=length(q+float3(0,_BcDeck0.x,0))-_BcDeck0.x;
                if(alt>top) return 0;
                float cov=DeckCover(q)*_BcDeck1.x;
                if(cov<=0.001) return 0;
                if(alt>base) return deckSigma*cov;
                float h=max(alt,0);
                return _BcDeck1.w*(_BcDeck2.y+(1-_BcDeck2.y)*exp(-h/_BcDeck2.x))*cov;
            }
            float3 FireColour(float t)
            {
                return t>0.5?lerp(_BcWarm.rgb,_BcHot.rgb,(t-0.5)*2):lerp(_BcCool.rgb,_BcWarm.rgb,t*2);
            }
            // The flash: the screen washed white, a glare round the burst (less of both where the scene hides it).
            float3 Flash(float3 dw)
            {
                if(_BcOrigin.w<0.5||(_BcFlash.x<0.002&&_BcFlash.y<0.002)) return 0;
                float3 to=_BcOrigin.xyz-_WorldSpaceCameraPos;
                float dist=max(length(to),1);
                float ang=acos(clamp(dot(dw,to/dist),-1,1));
                float vis=1;
                float4 oc=mul(UNITY_MATRIX_VP,float4(_BcOrigin.xyz,1));
                if(oc.w>0)
                {
                    float4 sp=ComputeScreenPos(oc);
                    float2 uv=sp.xy/sp.w;
                    if(uv.x>0&&uv.x<1&&uv.y>0&&uv.y<1)
                    {
                        float z=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture,float4(uv,0,0)));
                        // (beyond this camera's range: hidden only by something nearer than its far end)
                        bool beyond=oc.w>_BcClip.y*0.98;
                        vis=beyond?(z<_BcClip.y*0.97?0.15:1):(z<oc.w*0.97?0.15:1);
                    }
                }
                float w=max(atan(_BcTime.z/2.2/dist),0.004);      // (the fireball's angular radius)
                float glare=_BcFlash.y*vis*(3*exp(-ang*ang/(w*w))+0.35/(1+ang*ang/(0.012+4*w*w)));
                float wash=_BcFlash.x*(0.3+0.7*vis)*1.3;
                return _BcHot.rgb*(glare+wash);
            }
            float4 frag(v2f i):SV_Target
            {
                float3 dv=normalize(i.view);
                // (to the cloud's frame: rotations only, so distances along the ray are the same in both)
                float3 dw=mul(transpose((float3x3)UNITY_MATRIX_V),dv);
                float3 flash=Flash(normalize(dw));
                float3 d=normalize(mul((float3x3)_BcFrame,dw));
                float3 o=mul(_BcFrame,float4(_WorldSpaceCameraPos,1)).xyz;
                float eye=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
                float scene=min(eye/max(-dv.z,1e-4),1e7);
                // The bounding sphere.
                float3 oc=o-float3(0,_BcBound.x,0);
                float b=dot(oc,d), c=dot(oc,oc)-_BcBound.y*_BcBound.y, disc=b*b-c;
                if(disc<=0) return float4(flash,0);
                float sq=sqrt(disc);
                // (only the part of the ray in this camera's depth range: the far camera draws the rest, first)
                float perZ=1/max(-dv.z,1e-4);
                float s0=max(max(-b-sq,0),_BcClip.x*perZ), s1=min(min(-b+sq,scene),_BcClip.y*perZ);
                if(s1<=s0) return float4(flash,0);
                const int N=64;
                float ds=(s1-s0)/N;
                // (1.3.4) the deck and its fog: where the ray is in each (deck frame)
                bool deck=_BcDeck1.x>0.001;
                float3 od=mul(_BcDeckFrame,float4(o,1)).xyz, dd=normalize(mul((float3x3)_BcDeckFrame,d));
                float dHalf=_BcDeck0.z, base=max(_BcDeck0.y-0.8*dHalf,200);
                float deckTop=_BcDeck0.y+0.8*dHalf, deckSigma=0.25*_BcDeck1.y/(1.6*dHalf);   // (1.3.5: half 1.3.4's, so its cap shows dimly in the deck round it)
                // (what's in front of the cloud: marched from the eye to where the cloud's bound begins, along the way)
                float tau=0;
                if(deck)
                {
                    float pre=s0/12;
                    [loop] for(int j=0;j<12;j++) tau+=DeckSigma(od+dd*((j+0.5)*pre),deckSigma,base,deckTop)*pre;
                }
                float wsum=0, asum=0;
                float jit=frac(sin(dot(i.pos.xy,float2(12.9898,78.233)))*43758.5453);
                float R=max(_BcShape0.y,0.5), sigma=7/R, a=0.25*R;
                float3 L=_BcSun.xyz;
                float phase=0.55+0.45*dot(d,L);
                float3 col=0; float T=1;
                [loop] for(int k=0;k<N;k++)
                {
                    if(T<0.01) break;
                    float s=s0+(k+jit)*ds;
                    float3 p=o+d*s;
                    // (what of it gets through the deck and fog in front)
                    float seen=1;
                    if(deck) { tau+=DeckSigma(od+dd*s,deckSigma,base,deckTop)*ds; seen=exp(-tau); }
                    col+=FreeLight(p)*(T*ds*seen);
                    float heat, dust, flame;
                    float dens=Density(p,true,heat,dust,flame);
                    if(dens<=0.002) continue;
                    float ab=1-exp(-sigma*dens*ds);
                    float h1,h2,u1,u2,f1,f2;
                    float l1=Density(p+L*a,false,h1,u1,f1), l2=Density(p+L*(2.5*a),false,h2,u2,f2);
                    float lit=exp(-sigma*(l1*a+l2*1.5*a)*1.1);
                    float up=saturate(0.5+0.5*(p.y-_BcShape0.x)/R);
                    float3 alb=lerp(_BcAlbedo.rgb,DustCol,dust);
                    float3 scatter=alb*(_BcSunCol.rgb*(lit*phase*1.15*_BcSun.w)+_BcSky.rgb*(0.45+0.35*up));
                    float core=saturate(1-dens*0.2)*saturate(1.3-length(p-float3(0,_BcShape0.x,0))/R);
                    float3 fire=FireColour(heat)*(_BcHeat.y*(_BcHeat.w*core+3.5*heat*heat));
                    float3 lick=FireColour(0.4+0.5*flame)*(2.4*flame*flame+0.3*flame);
                    float3 tb=p-_BcBolt.xyz;
                    float3 bolt=_BcBoltCol.rgb*(4*exp(-dot(tb,tb)/(_BcBolt.w*_BcBolt.w)));   // (lightning lighting it from inside)
                    col+=(scatter+fire+lick+bolt)*(T*ab*seen);
                    wsum+=T*ab*seen*s; asum+=T*ab*seen;
                    T*=1-ab;
                }
                // (1.3.4) through the air's haze, at its middle depth along the ray
                if(asum>0.001&&_BcHaze.x>0)
                {
                    float H=_BcHaze.y, h0=max(_BcAtmos.z+o.y,0), h1=max(_BcAtmos.z+o.y+d.y*(wsum/asum),0), dh=h1-h0;
                    float m=abs(dh)>1?H*(exp(-h0/H)-exp(-h1/H))/dh:exp(-h0/H);
                    float th=exp(-_BcHaze.x*(wsum/asum)*m);
                    col=col*th+_BcHazeCol.rgb*(asum*(1-th));
                }
                return float4(max(col,0)+flash,asum);
            }
            ENDCG
        }
    }
    Fallback Off
}
