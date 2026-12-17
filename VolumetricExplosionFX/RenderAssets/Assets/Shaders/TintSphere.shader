Shader "VolumetricExplosionFX/TintSphere"
{
    // VFX Reconfigured: a sphere that tints what is inside it, for other mods (EffectsApi.TintSphere; Far Future
    // Weaponry's tachyon field). Drawn on a quad over the whole view, in view space (the eye at the origin):
    //  - pass 0 multiplies the image by the tint where the view ray runs through the sphere, by how far it runs inside
    //    (cut where the scene's depth ends it: the ground and craft inside are tinted, things beyond are not);
    //  - pass 1 adds the sphere's edge: a sharp rim where the ray grazes it, and a faint lattice on its surface, seen
    //    from outside and from inside.
    //  - pass 2 (VFX Reconfigured 0.13) recolours another mod's explosion (Volumetric Explosions draws the blast; FFW's
    //    and the antimatter looks want violet or green fire): inside a vertical capsule round the blast, warm bright pixels
    //    (fire) take a new hue at the same brightness, and grey ones (smoke) are tinted. It reads a copy of the finished
    //    image (_VefxRecolourSrc), after the image effects, where that mod's simulated smoke is drawn (LensPass).
    //  - pass 3 (VFX Reconfigured 0.15, EffectsApi 4) is a glowing volume (EffectsApi.GlowVolume; FFW's Stone Burner): a
    //    soft-edged capsule from A to B whose radius runs from A's to B's (one point: a sphere), its light added along
    //    the view ray through it (marched; past the scene's depth it dies away over a third of the radius), with a
    //    brighter core on its axis.
    Properties
    {
        _TsSphere ("Centre (world), radius (m)", Vector) = (0,0,0,100)
        _TsTint ("Tint colour, strength", Vector) = (0.6,1,0.65,1)
        _TsEdge ("Edge colour, strength", Vector) = (0.3,1,0.45,1)
        _RcA ("Recolour: capsule base (world), radius (m)", Vector) = (0,0,0,100)
        _RcB ("Recolour: capsule top (world), smoke tint strength", Vector) = (0,100,0,0)
        _RcFire ("Recolour: fire colour, strength", Vector) = (0.6,0.45,1,1)
        _RcSmoke ("Recolour: smoke colour", Vector) = (0.1,0.26,0.08,0)
        _GvA ("Volume: end A (world), radius (m)", Vector) = (0,0,0,100)
        _GvB ("Volume: end B (world), radius (m)", Vector) = (0,0,0,100)
        _GvCol ("Volume: colour, brightness", Vector) = (0.3,0.6,1,1)
        _GvCore ("Volume: core colour, core share of the radius", Vector) = (0.9,0.95,1,0.3)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+40" "RenderType"="Transparent" "IgnoreProjector"="True" }
        CGINCLUDE
        #include "UnityCG.cginc"
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float4 _TsSphere, _TsTint, _TsEdge;
        struct v2f { float4 pos:SV_POSITION; float3 view:TEXCOORD0; float4 screen:TEXCOORD1; };
        v2f vert(float4 vertex:POSITION)
        {
            v2f o;
            // A quad one metre in front of the eye, wider than the view.
            float3 v=float3(vertex.x*1.5/UNITY_MATRIX_P[0][0],vertex.y*1.5/UNITY_MATRIX_P[1][1],-1);
            o.pos=mul(UNITY_MATRIX_P,float4(v,1));
            o.view=v;
            o.screen=ComputeScreenPos(o.pos);
            return o;
        }
        // The ray from the eye through this pixel against the sphere: entry and exit distances (t0 > t1 when it misses),
        // and how far away the scene is along the ray (the sky's depth is the far plane: kept finite).
        void Ray(v2f i,out float3 d,out float3 c,out float t0,out float t1,out float scene,out float h)
        {
            d=normalize(i.view);
            c=mul(UNITY_MATRIX_V,float4(_TsSphere.xyz,1)).xyz;
            float R=max(_TsSphere.w,1e-3);
            float b=dot(c,d);
            float h2=max(dot(c,c)-b*b,0);
            h=sqrt(h2);
            float s=sqrt(max(R*R-h2,0));
            t0=h2<R*R?b-s:1;
            t1=h2<R*R?b+s:0;
            float eye=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
            scene=min(eye/max(-d.z,1e-4),1e7);
        }
        float Line(float x)
        {
            float w=max(0.04,fwidth(x)*1.5);
            float y=abs(frac(x+0.5)-0.5);
            return 1-smoothstep(0,w,y);
        }
        // The edge's light where the ray crosses the surface at distance t (if that is in front of the scene).
        float Surface(float3 d,float3 c,float t,float scene)
        {
            if(t<=0||t>=scene) return 0;
            float R=max(_TsSphere.w,1e-3);
            float3 nv=(d*t-c)/R;
            // (back to world axes, so the lattice stays put when the camera turns: the view matrix's rotation is orthonormal)
            float3 nw=mul(transpose((float3x3)UNITY_MATRIX_V),nv);
            float lat=asin(clamp(nw.y,-1,1))*(18/3.14159265), lon=atan2(nw.z,nw.x)*(18/3.14159265);
            float lines=max(Line(lat),Line(lon)*saturate(1.5-abs(nw.y)));
            float graze=1-abs(dot(nv,d));
            return 0.1+0.35*lines+0.9*pow(graze,4);
        }
        ENDCG
        Pass
        {
            // The tint: multiplies what is behind and inside.
            Cull Off ZWrite Off ZTest Always
            Blend DstColor Zero
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma only_renderers d3d11 glcore metal
            float4 frag(v2f i):SV_Target
            {
                float3 d,c; float t0,t1,scene,h;
                Ray(i,d,c,t0,t1,scene,h);
                float len=max(0,min(t1,scene)-max(t0,0));
                float a=saturate(_TsTint.w)*(1-exp(-len/(0.6*max(_TsSphere.w,1e-3))));
                return float4(lerp(float3(1,1,1),saturate(_TsTint.rgb),a),1);
            }
            ENDCG
        }
        Pass
        {
            // The edge: a sharp rim and a faint lattice, added.
            Cull Off ZWrite Off ZTest Always
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma only_renderers d3d11 glcore metal
            float4 frag(v2f i):SV_Target
            {
                float3 d,c; float t0,t1,scene,h;
                Ray(i,d,c,t0,t1,scene,h);
                if(t0>t1) return 0;
                float R=max(_TsSphere.w,1e-3);
                float e=Surface(d,c,t0,scene)+Surface(d,c,t1,scene);
                // The silhouette, where the ray grazes the sphere: a crisp bright line.
                float b=dot(c,d);
                if(b>0&&b<scene) e+=1.5*smoothstep(0.965,0.998,h/R)*(1-smoothstep(0.998,1,h/R));
                return float4(max(_TsEdge.rgb*_TsEdge.w*e,0),0);
            }
            ENDCG
        }
        Pass
        {
            // VFX Reconfigured 0.13: the recolour (see the top). Written whole: outside the capsule the copy is put back as it was.
            Cull Off ZWrite Off ZTest Always
            Blend Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma only_renderers d3d11 glcore metal
            sampler2D _VefxRecolourSrc;
            float4 _RcA, _RcB, _RcFire, _RcSmoke;
            float4 frag(v2f i):SV_Target
            {
                float2 uv=i.pos.xy/_ScreenParams.xy;
                float3 col=tex2D(_VefxRecolourSrc,clamp(uv,0.001,0.999)).rgb;
                float3 d=normalize(i.view);
                float3 a=mul(UNITY_MATRIX_V,float4(_RcA.xyz,1)).xyz, b=mul(UNITY_MATRIX_V,float4(_RcB.xyz,1)).xyz;
                float R=max(_RcA.w,1e-3);
                // The view ray's nearest approach to the capsule's axis (the eye at the origin, s along the ray).
                float3 u=b-a; float C=max(dot(u,u),1e-6);
                float t=saturate(dot(-a,u-d*dot(d,u))/max(C-dot(d,u)*dot(d,u),1e-6));
                float s=max(dot(d,a+t*u),0);
                t=saturate(dot(s*d-a,u)/C);
                s=max(dot(d,a+t*u),0);
                float gap=length(s*d-(a+t*u));
                float w=1-smoothstep(0.7*R,R,gap);
                // (not what stands in front of it: the scene nearer than the capsule's near side)
                float eye=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
                float scene=min(eye/max(-d.z,1e-4),1e7);
                w*=saturate((scene-(s-R))/(0.3*R));
                if(w<=0.001) return float4(col,1);
                const float3 L=float3(0.299,0.587,0.114);
                float mx=max(col.r,max(col.g,col.b)), mn=min(col.r,min(col.g,col.b)), m=max(mx,1e-4);
                float sat=(mx-mn)/m, lum=dot(col,L);
                // Fire: red to yellow (red the most, blue the least), and bright.
                float warm=saturate((col.r-col.b)/m*1.6)*saturate(1+(col.r-col.g)/m*6)*step(col.b,col.g+0.02*m);
                float fire=warm*smoothstep(0.12,0.45,mx);
                float3 hue=_RcFire.rgb/max(dot(_RcFire.rgb,L),1e-3);
                float3 c=lerp(col,hue*lum,saturate(fire*w*_RcFire.w));
                // Smoke: what is grey, toward the smoke's colour at the same brightness.
                float3 smoke=_RcSmoke.rgb/max(dot(_RcSmoke.rgb,L),1e-3);
                c=lerp(c,smoke*lum,saturate((1-saturate(sat*3))*w*_RcB.w));
                return float4(max(c,0),1);
            }
            ENDCG
        }
        Pass
        {
            // VFX Reconfigured 0.15: a glowing volume (see the top), added.
            Cull Off ZWrite Off ZTest Always
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma only_renderers d3d11 glcore metal
            float4 _GvA, _GvB, _GvCol, _GvCore;
            float4 frag(v2f i):SV_Target
            {
                float3 d=normalize(i.view);
                float3 a=mul(UNITY_MATRIX_V,float4(_GvA.xyz,1)).xyz, b=mul(UNITY_MATRIX_V,float4(_GvB.xyz,1)).xyz;
                float3 ab=b-a; float L=length(ab);
                float3 u=L>1e-3?ab/L:float3(0,1,0);
                float rA=max(_GvA.w,1e-3), rB=max(_GvB.w,1e-3), R=max(rA,rB)*1.6;
                // Where the ray runs within R of the axis (an infinite cylinder) and within R of the ends (a slab).
                float3 o=-a;                                   // the eye, from A
                float ou=dot(o,u), du=dot(d,u);
                float3 op=o-ou*u, dp=d-du*u;
                float qa=dot(dp,dp), qb=2*dot(op,dp), qc=dot(op,op)-R*R;
                float s0=-1e7, s1=1e7;
                if(qa<1e-8) { if(qc>0) return 0; }
                else
                {
                    float disc=qb*qb-4*qa*qc;
                    if(disc<0) return 0;
                    float sq=sqrt(disc);
                    s0=(-qb-sq)/(2*qa); s1=(-qb+sq)/(2*qa);
                }
                if(abs(du)>1e-5) { float e0=(-R-ou)/du, e1=(L+R-ou)/du; s0=max(s0,min(e0,e1)); s1=min(s1,max(e0,e1)); }
                else if(ou<-R||ou>L+R) return 0;
                float eye=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
                float scene=min(eye/max(-d.z,1e-4),1e7);
                // (0.15.1) Not cut dead at the scene's depth: past a surface (water, the ground, a craft) the light dies away
                // over a third of the radius, so a beam sinks into the sea or the ground instead of ending in a flat edge.
                s0=max(s0,0); s1=min(s1,scene+0.6*R);
                if(s1<=s0) return 0;
                // March it (jittered per pixel, so the steps don't band), adding light by density x path / radius.
                const int N=40;
                float ds=(s1-s0)/N;
                float jit=frac(sin(dot(i.pos.xy,float2(12.9898,78.233)))*43758.5453);
                float cs=max(_GvCore.w,0.02), glow=0, core=0;
                for(int k=0;k<N;k++)
                {
                    float3 p=o+(s0+(k+jit)*ds)*d;
                    float t=L>1e-3?saturate(dot(p,u)/L):0;
                    float r=lerp(rA,rB,t);
                    float q=length(p-u*(t*L))/r;
                    float hid=exp(-max(0,s0+(k+jit)*ds-scene)/(0.33*r));
                    glow+=hid*exp(-3*q*q)*ds/r;
                    core+=hid*exp(-3*q*q/(cs*cs))*ds/(r*cs);
                }
                float3 c=_GvCol.rgb*(1-exp(-0.8*glow))+_GvCore.rgb*(1-exp(-0.8*core));
                return float4(max(c*_GvCol.w,0),0);
            }
            ENDCG
        }
    }
    Fallback Off
}
