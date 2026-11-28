Shader "VolumetricExplosionFX/Composite"
{
    // Lays the reduced-resolution volume image (premultiplied colour, alpha) over the scene.
    Properties { _MainTex ("Reduced-resolution volumes", 2D) = "black" {} }
    SubShader
    {
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #pragma only_renderers d3d11 glcore metal
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _VefxCompositeSpread;   // tap offset in texels (0.6 reduced resolution, wider at full resolution)
            sampler2D _VefxOverlay, _VefxOverlayZ; float _VefxOverlayOn;   // 1.1: engine flames in front of the clouds, drawn again over them
            // 1.1: hidden behind another mod's clouds (LowResVolumes).
            // VFX Reconfigured 0.11.2: by EVE's own cloud image and cloud distance (CloudHide.cginc).
            sampler2D _VefxLowResFront; float4 _VefxLowResFront_TexelSize;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4x4 _VefxFrustum; float _VefxFrontFallback;
            #include "CloudHide.cginc"
            // How much of the volume still shows through EVE's clouds in front of it (1: none in front).
            float CloudThrough(float2 uv)
            {
                // The thin fringe has no front of its own: the nearest of its neighbours' is taken (two rings, 2 and 6
                // texels out), else the nearest volume's distance. (Taken as nothing in front, the glowing fringe of a
                // cloud behind EVE's showed through them as an outline.)
                float4 f=tex2D(_VefxLowResFront,uv);
                [unroll] for(int r=1;r<=2;r++)
                {
                    float2 o=_VefxLowResFront_TexelSize.xy*(r==1?2:6);
                    float4 g=tex2D(_VefxLowResFront,uv+o); if(g.a>f.a) f=g;
                    g=tex2D(_VefxLowResFront,uv-o); if(g.a>f.a) f=g;
                    g=tex2D(_VefxLowResFront,uv+float2(o.x,-o.y)); if(g.a>f.a) f=g;
                    g=tex2D(_VefxLowResFront,uv+float2(-o.x,o.y)); if(g.a>f.a) f=g;
                    g=tex2D(_VefxLowResFront,uv+float2(o.x,0)); if(g.a>f.a) f=g;
                    g=tex2D(_VefxLowResFront,uv-float2(o.x,0)); if(g.a>f.a) f=g;
                    g=tex2D(_VefxLowResFront,uv+float2(0,o.y)); if(g.a>f.a) f=g;
                    g=tex2D(_VefxLowResFront,uv-float2(0,o.y)); if(g.a>f.a) f=g;
                }
                float3 ray=lerp(lerp(_VefxFrustum[0].xyz,_VefxFrustum[3].xyz,uv.x),lerp(_VefxFrustum[1].xyz,_VefxFrustum[2].xyz,uv.x),uv.y);
                float k=max(length(ray),1e-4);
                float front=f.a>=0.05?clamp(f.r/f.a,0,2e6)*k:_VefxFrontFallback;
                return VefxCloudSeen(uv,ray/k,k,front);
            }
            float4 Volumes(v2f_img i);
            float4 frag(v2f_img i):SV_Target
            {
                float4 c=Volumes(i);
                // (VFX Reconfigured 0.11.3: the colour dimmed in the clouds' light, not on the screen: VefxCloudDim)
                if(_VefxCloudOcc>0.5) { float v=CloudThrough(i.uv); c.rgb=VefxCloudDim(c.rgb,v); c.a*=v; }
                // What the cloud hid of a flame in front of it comes back (the flame was drawn into the image before), where
                // the flame is nearer than the cloud's front.
                if(_VefxOverlayOn>0.5)
                {
                    float oz=tex2D(_VefxOverlayZ,i.uv).r;
                    float4 f=tex2D(_VefxLowResFront,i.uv);
                    float front=f.a>0.05?f.r/f.a:1e7;
                    c.rgb+=tex2D(_VefxOverlay,i.uv).rgb*c.a*saturate((front-oz)/(0.03*front+2)+0.5);
                }
                return c;
            }
            // Centre plus four diagonal bilinear taps: hides the coarser ray-march dither at reduced resolution.
            float4 Volumes(v2f_img i)
            {
                // Full resolution (1.1): a small Gaussian over 3x3 bilinear taps (about 5x5 pixels). Four diagonal taps
                // alone left a regular cross-hatch, like a halftone screen, over the blue-noise dither.
                if(_VefxCompositeSpread>1)
                {
                    float2 g=_MainTex_TexelSize.xy*_VefxCompositeSpread;
                    float4 c=tex2D(_MainTex,i.uv)*0.25;
                    c+=(tex2D(_MainTex,i.uv+float2(g.x,0))+tex2D(_MainTex,i.uv-float2(g.x,0))+
                        tex2D(_MainTex,i.uv+float2(0,g.y))+tex2D(_MainTex,i.uv-float2(0,g.y)))*0.125;
                    c+=(tex2D(_MainTex,i.uv+g)+tex2D(_MainTex,i.uv-g)+
                        tex2D(_MainTex,i.uv+float2(g.x,-g.y))+tex2D(_MainTex,i.uv+float2(-g.x,g.y)))*0.0625;
                    return c;
                }
                float2 o=_MainTex_TexelSize.xy*(_VefxCompositeSpread>0?_VefxCompositeSpread:0.6);
                float4 c=tex2D(_MainTex,i.uv)*0.4;
                c+=(tex2D(_MainTex,i.uv+float2(o.x,o.y))+tex2D(_MainTex,i.uv+float2(-o.x,o.y))+
                    tex2D(_MainTex,i.uv+float2(o.x,-o.y))+tex2D(_MainTex,i.uv+float2(-o.x,-o.y)))*0.15;
                return c;
            }
            ENDCG
        }
        Pass
        {
            // 1.1: the cloud's front into the depth buffer, where it is nearly opaque (drawn before the transparent pass).
            // VFX Reconfigured 0.11.1: only with a shader bundle that has no FrontDepth shader (FrontDepth.shader does it
            // at queue 2999 now).
            ZTest LEqual ZWrite On Cull Off ColorMask 0
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #pragma only_renderers d3d11 glcore metal
            #include "UnityCG.cginc"
            sampler2D _VefxLowResFront;
            float4 frag(v2f_img i,out float depth:SV_Depth):SV_Target
            {
                float4 f=tex2D(_VefxLowResFront,i.uv);
                clip(f.a-0.6);
                float eye=max(f.r/max(f.a,1e-4),0.05);
                depth=(1/eye-_ZBufferParams.w)/_ZBufferParams.z;   // linear eye depth back to the depth buffer's value
                return 0;
            }
            ENDCG
        }
        Pass
        {
            // 1.1: the eye depth of the flames and trails drawn again over the clouds, nearest kept (drawn with
            // each overlay's own mesh). Pass 0 shows an overlay only where it is nearer than the cloud's front. (Their own
            // depth test did not hold: the flames and contrails behind a nuclear cloud showed through it, in the game and at
            // the bench.)
            ZTest Always ZWrite Off Cull Off
            BlendOp Min
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma only_renderers d3d11 glcore metal
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; float eye:TEXCOORD0; };
            v2f vert(float4 vertex:POSITION)
            {
                v2f o; o.pos=UnityObjectToClipPos(vertex); o.eye=-UnityObjectToViewPos(vertex.xyz).z; return o;
            }
            float4 frag(v2f i):SV_Target { return float4(i.eye,0,0,0); }
            ENDCG
        }
        Pass
        {
            // The same, over each flame's bounding box at the depth of its centre: a flame whose shader moves its
            // vertices (PlumeDynamics bends Waterfall's flames on the GPU, from a mesh laid out for it) is not where its mesh
            // is, and its pixels stayed "behind" every cloud. Nearest kept with pass 2.
            ZTest Always ZWrite Off Cull Off
            BlendOp Min
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma only_renderers d3d11 glcore metal
            #include "UnityCG.cginc"
            float _VefxOverlayCentre;   // eye depth of the flame's centre
            float4 vert(float4 vertex:POSITION):SV_POSITION { return UnityObjectToClipPos(vertex); }
            float4 frag():SV_Target { return float4(_VefxOverlayCentre,0,0,0); }
            ENDCG
        }
    }
    Fallback Off
}
