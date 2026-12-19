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
    //  - light with no density: the ionised air's halo round a young antimatter fireball; in space, the plasma shell.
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
            float4 _BcHot, _BcWarm, _BcCool, _BcAlbedo, _BcHaloCol, _BcSun, _BcSunCol, _BcSky;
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
            float Hash(float3 p)
            {
                p=frac(p*0.3183099+0.1)*17;
                return frac(p.x*p.y*p.z*(p.x+p.y+p.z));
            }
            float Noise(float3 p)
            {
                float3 i=floor(p), f=p-i;
                float3 u=f*f*(3-2*f);
                float n000=Hash(i), n100=Hash(i+float3(1,0,0)), n010=Hash(i+float3(0,1,0)), n110=Hash(i+float3(1,1,0));
                float n001=Hash(i+float3(0,0,1)), n101=Hash(i+float3(1,0,1)), n011=Hash(i+float3(0,1,1)), n111=Hash(i+float3(1,1,1));
                float a=lerp(n000,n100,u.x), b=lerp(n010,n110,u.x), c=lerp(n001,n101,u.x), d=lerp(n011,n111,u.x);
                return lerp(lerp(a,b,u.y),lerp(c,d,u.y),u.z);
            }
            float Fbm(float3 p,int octaves)
            {
                float s=0, a=0.5, n=0;
                for(int k=0;k<3;k++)
                {
                    if(k<octaves) { s+=a*Noise(p); n+=a; }
                    p=p*2.03+float3(1.7,9.2,3.1); a*=0.5;
                }
                return s/n;
            }
            // Density (0..1) at p (cloud frame, metres) and the fire's temperature there (0..1).
            float Density(float3 p,int octaves,out float heat)
            {
                heat=0;
                if(_BcShell.w>0.5) return 0;
                float R=max(_BcShape0.y,0.5), capH=_BcShape0.x, roll=_BcShape0.z, ground=_BcShape0.w;
                float3 q=p-float3(0,capH,0);
                float rxz=length(q.xz);
                float M=0.45*R*roll, m=R-M;
                float sq=1+0.2*roll;
                float dy=q.y*sq, dr=rxz-M;
                float dt=sqrt(dr*dr+dy*dy)/m;                       // 0 on the cap's core (ring), 1 at its surface
                // (the gas rolls: up the outside, in over the top, as the cap's noise drifts round its ring)
                float seed=_BcTime.y, age=_BcTime.x;
                float3 np=p*(2.4/R)+float3(seed,seed*0.37,seed*0.71)+float3(0,-0.25*age*saturate(roll+0.2)/max(1,R/200),0);
                float n=Fbm(np,octaves);
                float cap=saturate((1-dt)*2.6+(n-0.5)*(2.4+1.2*saturate(q.y/R)));   // (lumpier on top)
                float d=cap;
                heat=_BcHeat.x*(0.55+0.45*saturate(1.2-dt))*(0.8+0.4*n);      // (hot right through while young; the core keeps it longest)
                heat=max(heat,_BcHeat.x*_BcHeat.x);
                float stemR=_BcShape1.x, stemTop=_BcShape1.y, stemS=_BcShape1.z;
                if(stemS>0.001&&p.y<stemTop&&p.y>-ground)
                {
                    float above=p.y+ground;
                    float rs=stemR*(1+1.6*exp(-above/(0.35*R)));
                    float ns=Fbm(np*1.3+float3(4.1,0,2.3),octaves);
                    float stem=saturate((1-rxz/rs)*2.2+(ns-0.5)*2.2)*stemS*smoothstep(stemTop,stemTop-0.4*R,p.y);
                    d=max(d,stem*0.85);
                }
                return d*_BcShape1.w;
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
            float3 FireColour(float t)
            {
                return t>0.5?lerp(_BcWarm.rgb,_BcHot.rgb,(t-0.5)*2):lerp(_BcCool.rgb,_BcWarm.rgb,t*2);
            }
            float4 frag(v2f i):SV_Target
            {
                float3 dv=normalize(i.view);
                // (to the cloud's frame: rotations only, so distances along the ray are the same in both)
                float3 dw=mul(transpose((float3x3)UNITY_MATRIX_V),dv);
                float3 d=normalize(mul((float3x3)_BcFrame,dw));
                float3 o=mul(_BcFrame,float4(_WorldSpaceCameraPos,1)).xyz;
                float eye=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
                float scene=min(eye/max(-dv.z,1e-4),1e7);
                // The bounding sphere.
                float3 oc=o-float3(0,_BcBound.x,0);
                float b=dot(oc,d), c=dot(oc,oc)-_BcBound.y*_BcBound.y, disc=b*b-c;
                if(disc<=0) return 0;
                float sq=sqrt(disc);
                // (only the part of the ray in this camera's depth range: the far camera draws the rest, first)
                float perZ=1/max(-dv.z,1e-4);
                float s0=max(max(-b-sq,0),_BcClip.x*perZ), s1=min(min(-b+sq,scene),_BcClip.y*perZ);
                if(s1<=s0) return 0;
                const int N=48;
                float ds=(s1-s0)/N;
                float jit=frac(sin(dot(i.pos.xy,float2(12.9898,78.233)))*43758.5453);
                float R=max(_BcShape0.y,0.5), sigma=6/R, a=0.3*R;
                float3 L=_BcSun.xyz;
                float phase=0.55+0.45*dot(d,L);
                float3 col=0; float T=1;
                [loop] for(int k=0;k<N;k++)
                {
                    if(T<0.01) break;
                    float3 p=o+d*(s0+(k+jit)*ds);
                    col+=FreeLight(p)*(T*ds);
                    float heat;
                    float dens=Density(p,3,heat);
                    if(dens<=0.002) continue;
                    float ab=1-exp(-sigma*dens*ds);
                    float h1,h2;
                    float l1=Density(p+L*a,2,h1), l2=Density(p+L*(2*a),2,h2);
                    float lit=exp(-sigma*(l1+l2)*a*1.2);
                    float up=saturate(0.5+0.5*(p.y-_BcShape0.x)/R);
                    float3 scatter=_BcAlbedo.rgb*(_BcSunCol.rgb*(lit*phase*1.1*_BcSun.w)+_BcSky.rgb*(0.5+0.3*up));
                    float core=saturate(1-dens*0.2)*saturate(1.3-length(p-float3(0,_BcShape0.x,0))/R);
                    float3 fire=FireColour(heat)*(_BcHeat.y*(_BcHeat.w*core+2.8*heat*heat));
                    col+=(scatter+fire)*(T*ab);
                    T*=1-ab;
                }
                return float4(max(col,0),1-T);
            }
            ENDCG
        }
    }
    Fallback Off
}
