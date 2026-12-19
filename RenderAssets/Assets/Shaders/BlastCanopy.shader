Shader "VFXReconfigured/BlastCanopy"
{
    // VFX Reconfigured 1.3: the Mushroom Bomb's lingering cloud deck (Core/Canopy.cs; Rendering/Canopies.cs sets these
    // every frame), drawn on a quad over the whole view in the deck's own frame (_CnFrame: world to deck, its middle at
    // sea level at the origin, +Y up there; the planet's centre at (0,-radius,0), so the deck follows the planet's curve).
    //  pass 0: what's under it: the scene darkened and tinted green by the sunlight the deck stops on its way to each
    //          point, and the sky's light it stops overhead (multiplied in: Blend DstColor Zero); lightning flashes light
    //          the ground under them;
    //  pass 2: (1.3.2) a fog under it, from its underside down to the ground (1.3.3), thickest at the ground; a soft
    //          grey-green, lit by what light gets through, so it lifts the shadowed ground rather than darkening it
    //          further; drawn before the deck seen from above it, after it seen from below;
    //  pass 1: the deck: a thick, lumpy, dark layer (its underside sagging in lumps), lit from above by the sun, dark
    //          beneath, lit from inside by lightning.
    // Its noise is the blast cloud's (_BcNoise, Core/CloudNoise.cs).
    Properties
    {
        _CnShape ("Planet radius, middle altitude, half thickness, radius", Vector) = (600000,15000,2000,50000)
        _CnLook ("Opacity, optical depth, seed, age", Vector) = (1,6,0,0)
        _CnBound ("Bound centre height, radius, -, -", Vector) = (0,60000,0,0)
        _CnClip ("This camera's depth range: from, to (m)", Vector) = (0,1000000,0,0)
        _CnSun ("Sun direction (deck frame), daylight", Vector) = (0.5,0.8,0.3,1)
        _CnSunCol ("Sun colour", Color) = (1,0.96,0.9,1)
        _CnSky ("Sky light", Color) = (0.45,0.55,0.7,1)
        _CnTint ("Its shadow: what the sunlight it stops leaves", Color) = (0.42,0.48,0.4,1)
        _CnHaze ("Haze: per metre at sea level, scale height (m), -, -", Vector) = (0,8000,0,0)
        _CnHazeCol ("Haze colour", Color) = (0.6,0.68,0.8,1)
        _CnFog ("Fog: thinning height (m), density per metre at the ground, the share left up to the deck, -", Vector) = (300,0.0005,0.3,0)
        _CnAlbedo ("Its colour", Color) = (0.25,0.29,0.23,1)
        _BcNoise ("Noise volume", 3D) = "" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
    float4x4 _CnFrame;
    float4 _CnShape, _CnLook, _CnBound, _CnClip, _CnSun, _CnSunCol, _CnSky, _CnTint, _CnAlbedo, _CnFog, _CnHaze, _CnHazeCol;
    float4 _CnBolts[4], _CnBoltCols[4];   // lightning: where (deck frame), radius; colour x brightness
    sampler3D _BcNoise;
    struct v2f { float4 pos:SV_POSITION; float3 view:TEXCOORD0; float4 screen:TEXCOORD1; };
    v2f vert(float4 vertex:POSITION)
    {
        v2f o;
        float3 v=float3(vertex.x*1.5/UNITY_MATRIX_P[0][0],vertex.y*1.5/UNITY_MATRIX_P[1][1],-1);
        o.pos=mul(UNITY_MATRIX_P,float4(v,1));
        o.view=v;
        o.screen=ComputeScreenPos(o.pos);
        return o;
    }
    float3 Centre() { return float3(0,-_CnShape.x,0); }
    float Alt(float3 p) { return length(p-Centre())-_CnShape.x; }
    // Along the ground from the deck's middle (m).
    float Along(float3 p) { float3 u=normalize(p-Centre()); return acos(clamp(u.y,-1,1))*_CnShape.x; }
    float Seed() { return _CnLook.z; }
    // How far p is inside the deck's frayed edge (m, along the ground). (1.3.4: wavy, not a circle: big lobes that grow
    // with it, smaller ones on them.) Rendering/BlastCloud.shader has a copy (DeckEdge): keep the two the same.
    float Edge(float3 p)
    {
        float R=_CnShape.w;
        float big=tex3Dlod(_BcNoise,float4(p.x/(0.9*R)+Seed(),p.z/(0.9*R)+0.5*Seed(),0.21+0.1*Seed(),0)).r;
        float n=tex3Dlod(_BcNoise,float4(p.x/30000+Seed(),p.z/30000,0.37+0.1*Seed(),0)).r;
        return R-(Along(p)+(big-0.5)*0.8*R+(n-0.5)*0.3*R);
    }
    // (1.3.4) How much of the light from p reaches o through the air's haze (0..1): the air's density along the line
    // (thinning by e every scale height up), in closed form for a straight line.
    float Haze(float3 o,float3 p)
    {
        if(_CnHaze.x<=0) return 1;
        float H=_CnHaze.y, h0=max(Alt(o),0), h1=max(Alt(p),0), dh=h1-h0;
        float m=abs(dh)>1?H*(exp(-h0/H)-exp(-h1/H))/dh:exp(-h0/H);
        return exp(-_CnHaze.x*length(p-o)*m);
    }
    // How much of the deck lies over p (0..1).
    float Cover(float3 p) { return smoothstep(0,0.25*_CnShape.w,Edge(p)); }
    // Rays (camera, direction) in the deck's frame for this pixel, and the scene's distance along it.
    void Ray(v2f i,out float3 o,out float3 d,out float scene,out float eye,out float perZ)
    {
        float3 dv=normalize(i.view);
        float3 dw=mul(transpose((float3x3)UNITY_MATRIX_V),dv);
        d=normalize(mul((float3x3)_CnFrame,dw));
        o=mul(_CnFrame,float4(_WorldSpaceCameraPos,1)).xyz;
        eye=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
        perZ=1/max(-dv.z,1e-4);
        scene=eye*perZ;
    }
    float3 BoltLight(float3 p,float spread)
    {
        float3 c=0;
        for(int k=0;k<4;k++)
        {
            float3 b=p-_CnBolts[k].xyz; float r=_CnBolts[k].w*spread;
            c+=_CnBoltCols[k].rgb*exp(-dot(b,b)/(r*r));
        }
        return c;
    }
    ENDCG
    SubShader
    {
        Tags { "Queue"="Transparent+35" "RenderType"="Transparent" "IgnoreProjector"="True" }
        // 0: the scene under it, darkened and tinted.
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend DstColor Zero
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma only_renderers d3d11 glcore metal
            float4 frag(v2f i):SV_Target
            {
                float3 o,d; float scene,eye,perZ;
                Ray(i,o,d,scene,eye,perZ);
                // (the sky, and what the other camera draws: not this pass's)
                if(eye>=_ProjectionParams.z*0.995||eye<_CnClip.x||eye>=_CnClip.y*0.995) return 1;
                float3 p=o+d*scene;
                float mid=_CnShape.y, thick=_CnShape.z, opacity=_CnLook.x, depth=_CnLook.y;
                if(Alt(p)>mid+thick) return 1;
                // The sunlight: where its ray to p crosses the deck's middle.
                float3 L=_CnSun.xyz;
                float3 oc=p-Centre();
                float Rm=_CnShape.x+mid;
                float b=dot(oc,L), c=dot(oc,oc)-Rm*Rm, disc=b*b-c;
                float through=1;
                if(disc>0)
                {
                    float t=c<0?-b+sqrt(disc):0;
                    float3 q=p+L*t;
                    float up=dot(L,normalize(q-Centre()));
                    through=exp(-depth*Cover(q)*opacity*min(1/max(up,0.12),4));
                }
                // The sky's light, from overhead.
                float overhead=exp(-depth*0.5*Cover(p)*opacity);
                // (1.3.1: one shadow, not two: the sun's, a little deeper where the sky overhead is covered too; never black,
                // and only faintly green)
                float3 m=lerp(_CnTint.rgb,1,through)*lerp(lerp(1,_CnTint.rgb,0.3),1,overhead);
                m+=BoltLight(p,3)*0.6*(1-overhead);
                return float4(m,1);
            }
            ENDCG
        }
        // 2: the fog under it (1.3.3: from its underside down to the ground, thickest at the ground; ray-marched, as it
        // lies only under the deck; premultiplied, so the scene behind it is blended towards the fog's colour).
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma only_renderers d3d11 glcore metal
            float4 frag(v2f i):SV_Target
            {
                float3 o,d; float scene,eye,perZ;
                Ray(i,o,d,scene,eye,perZ);
                if(eye<_CnClip.x) return 0;
                if(eye>=_ProjectionParams.z*0.995) scene=1e8;   // (the sky: on to where the ray leaves the fog)
                float mid=_CnShape.y, thick=_CnShape.z, Rb=_CnShape.x;
                float base=max(mid-0.8*thick,200);                // (the deck's underside)
                float3 oc=o-Centre();
                float rb=Rb+base, bq=dot(oc,d), cq=dot(oc,oc)-rb*rb, disc=bq*bq-cq;
                if(disc<=0) return 0;
                float sq=sqrt(disc);
                float s0=max(max(-bq-sq,0),_CnClip.x*perZ), s1=min(min(-bq+sq,scene),min(_CnClip.y*perZ,300000));
                if(s1<=s0) return 0;
                const int N=24;
                float ds=(s1-s0)/N;
                float jit=frac(sin(dot(i.pos.xy,float2(12.9898,78.233)))*43758.5453);
                float3 L=_CnSun.xyz;
                float day=0.2+0.8*_CnSun.w;
                float3 col=0; float T=1;
                [loop] for(int k=0;k<N;k++)
                {
                    float3 p=o+d*(s0+(k+jit)*ds);
                    float cov=Cover(p)*_CnLook.x;
                    if(cov<=0.001) continue;
                    float h=max(Alt(p),0);
                    // (thick at the ground, thinning to a haze up to the deck, and fading into it)
                    float sigma=_CnFog.y*(_CnFog.z+(1-_CnFog.z)*exp(-h/_CnFog.x))*saturate((base+200-h)/500)*cov;
                    float ab=1-exp(-sigma*ds);
                    float up=dot(L,normalize(p-Centre()));
                    float through=exp(-_CnLook.y*cov*min(1/max(up,0.12),4));
                    // its light: what the deck lets through; never dark: a soft grey-green
                    float3 c=lerp(float3(0.44,0.49,0.44),float3(0.78,0.8,0.78)*_CnSunCol.rgb,through)*day+BoltLight(p,3)*0.3;
                    col+=c*(T*ab);
                    T*=1-ab;
                }
                return float4(col,1-T)*0.92;
            }
            ENDCG
        }
        // 1: the deck.
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma only_renderers d3d11 glcore metal
            // Density (0..1) at p, and the deck's top and bottom there.
            float Density(float3 p,float alt,out float top,out float bot)
            {
                float mid=_CnShape.y, thick=_CnShape.z;
                float3 np=p/7000+float3(Seed(),0.37*Seed(),0.71*Seed())+float3(_CnLook.w*0.00003,0,0);
                float4 n=tex3Dlod(_BcNoise,float4(np,0));
                // (1.3.3: its edge rounded, thinning to nothing over the last few km, with billows bulging out of it)
                float R=_CnShape.w, bw=clamp(0.25*R,1500,6000);
                float bil=tex3Dlod(_BcNoise,float4(p/2600+float3(0.53,0.29,0.11)*Seed(),0)).g;
                float shape=sqrt(saturate((Edge(p)+(bil-0.5)*0.8*bw)/bw));
                top=mid+thick*shape*(0.8+0.7*(n.r-0.5));
                bot=mid-thick*shape*(0.8+1.0*(n.g-0.5));              // (its underside sagging in lumps)
                // (1.3.4: and its top in broad swells and towers, so it isn't smooth from afar)
                float4 B=tex3Dlod(_BcNoise,float4(p.x/40000+0.3*Seed(),p.z/40000+0.7*Seed(),0.61,0));
                top+=thick*shape*((B.r-0.5)*1.2+0.7*smoothstep(0.62,0.95,B.g));
                if(shape<=0) return 0;
                float v=saturate(min(top-alt,alt-bot)/(0.3*thick*max(shape,0.3)));
                if(v<=0) return 0;
                float cov=Cover(p);
                float nb=tex3Dlod(_BcNoise,float4(np*4.3+float3(0.31,0.17,0.53),0)).b;
                return v*lerp(0.45,1,cov)*saturate(0.55+0.9*nb)*_CnLook.x;
            }
            // Where a ray from o along d meets a sphere (centre, radius): false if it doesn't.
            bool Sphere(float3 o,float3 d,float3 centre,float radius,out float t0,out float t1)
            {
                float3 oc=o-centre;
                float b=dot(oc,d), c=dot(oc,oc)-radius*radius, disc=b*b-c;
                t0=0; t1=0;
                if(disc<=0) return false;
                float sq=sqrt(disc); t0=-b-sq; t1=-b+sq;
                return true;
            }
            float4 frag(v2f i):SV_Target
            {
                float3 o,d; float scene,eye,perZ;
                Ray(i,o,d,scene,eye,perZ);
                float mid=_CnShape.y, thick=_CnShape.z, Rb=_CnShape.x;
                // The deck's span: in its bounding sphere, inside the shell it lies in (the first stretch of it).
                float b0,b1,a0,a1,i0,i1;
                if(!Sphere(o,d,float3(0,_CnBound.x,0),_CnBound.y,b0,b1)) return 0;
                if(!Sphere(o,d,Centre(),Rb+mid+2.3*thick,a0,a1)) return 0;
                float s0=max(max(b0,a0),0), s1=min(b1,a1);
                if(Sphere(o,d,Centre(),Rb+mid-1.5*thick,i0,i1))
                {
                    if(length(o-Centre())<Rb+mid-1.5*thick) s0=max(s0,i1);   // (from under it: from where the ray comes out of the inner sphere)
                    else if(i0>s0) s1=min(s1,i0);                           // (from above or in it: until the ray goes below it)
                }
                s0=max(s0,_CnClip.x*perZ); s1=min(min(s1,scene),_CnClip.y*perZ);
                if(s1<=s0) return 0;
                const int N=48;
                float ds=(s1-s0)/N;
                float jit=frac(sin(dot(i.pos.xy,float2(12.9898,78.233)))*43758.5453);
                float sigma=_CnLook.y/(2*thick);
                float3 L=_CnSun.xyz;
                float phase=0.75+0.25*dot(d,L);
                float3 col=0; float T=1, wsum=0, asum=0;
                [loop] for(int k=0;k<N;k++)
                {
                    if(T<0.01) break;
                    float s=s0+(k+jit)*ds;
                    float3 p=o+d*s;
                    float alt=Alt(p);
                    float top,bot;
                    float dens=Density(p,alt,top,bot);
                    if(dens<=0.002) continue;
                    float ab=1-exp(-sigma*dens*ds);
                    float3 up=normalize(p-Centre());
                    float lUp=dot(L,up);
                    // (the sunlight in it: through the deck above, from its top)
                    // (1.3.1: and the light scattered on through it, many times over: a soft second term)
                    float tau=_CnLook.y*_CnLook.x*saturate((top-alt)/max(top-bot,1))/max(lUp,0.15);
                    float sun=(0.6*exp(-tau)+0.4*exp(-0.1*tau))*_CnSun.w*saturate(lUp*4+0.3);
                    float amb=0.9+0.3*saturate((alt-bot)/max(top-bot,1));    // (1.3.2: a dark grey underneath, not black)
                    float3 c=_CnAlbedo.rgb*(_CnSunCol.rgb*(sun*phase*1.3)+_CnSky.rgb*(amb*0.8))+BoltLight(p,1)*3;
                    col+=c*(T*ab);
                    wsum+=T*ab*s; asum+=T*ab;
                    T*=1-ab;
                }
                // (1.3.4) fading into the air's haze with distance (at its middle depth along the ray)
                if(asum>0.001)
                {
                    float th=Haze(o,o+d*(wsum/asum));
                    col=col*th+_CnHazeCol.rgb*((1-T)*(1-th));
                }
                return float4(max(col,0),1-T);
            }
            ENDCG
        }
    }
    Fallback Off
}
