using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VFXReconfigured.Core;
namespace VFXReconfigured.Rendering
{
    // VFX Reconfigured 1.2: its own explosions for the "antimatter" and "mushroom" looks (Core/BlastCloud.cs, drawn by
    // BlastCloud.shader), in place of VEFX's recoloured one (AddonController takes VEFX's away for these bursts).
    //  - Each burst is kept where it went off on the body (latitude, longitude, altitude), so it stays put through the
    //    floating origin and Krakensbane.
    //  - A cloud can span both flight cameras (the near one ends a few hundred metres out): each camera draws the part of
    //    the ray in its own depth range (_BcClip), the far camera first, so the near part is composited over it.
    //  - A light follows the fireball: the flash, then the fire's glow.
    internal static class BlastClouds
    {
        sealed class Cloud
        {
            public BlastCloudPlan Plan; public CelestialBody Body; public double Lat, Lon, Alt; public float Born;
            public Light Light; public Vector3 At, Up; public BlastCloudState State;
        }
        const int MaxClouds=4;
        static readonly List<Cloud> clouds=new List<Cloud>();
        static readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        static CommandBuffer nearBuffer, farBuffer;
        static Camera nearAttached, farAttached;
        static Mesh quad;
        internal static Material Material;
        internal static bool Available { get { return Material!=null; } }
        internal static int Count { get { return clouds.Count; } }

        static readonly int FrameId=Shader.PropertyToID("_BcFrame"), Shape0Id=Shader.PropertyToID("_BcShape0"), Shape1Id=Shader.PropertyToID("_BcShape1"),
            HeatId=Shader.PropertyToID("_BcHeat"), ShellId=Shader.PropertyToID("_BcShell"), TimeId=Shader.PropertyToID("_BcTime"),
            BoundId=Shader.PropertyToID("_BcBound"), ClipId=Shader.PropertyToID("_BcClip"), HotId=Shader.PropertyToID("_BcHot"),
            WarmId=Shader.PropertyToID("_BcWarm"), CoolId=Shader.PropertyToID("_BcCool"), AlbedoId=Shader.PropertyToID("_BcAlbedo"),
            HaloColId=Shader.PropertyToID("_BcHaloCol"), SunId=Shader.PropertyToID("_BcSun"), SunColId=Shader.PropertyToID("_BcSunCol"),
            SkyId=Shader.PropertyToID("_BcSky"), ShockId=Shader.PropertyToID("_BcShock"), FlashId=Shader.PropertyToID("_BcFlash"),
            OriginId=Shader.PropertyToID("_BcOrigin"), AtmosId=Shader.PropertyToID("_BcAtmos"), NoiseId=Shader.PropertyToID("_BcNoise");
        static Texture3D noise;
        // (1.2.2) The noise volume (Core/CloudNoise.cs), made once.
        static Texture3D Noise()
        {
            if(noise!=null) return noise;
            int n=CloudNoise.Size; byte[] v=CloudNoise.Volume;
            var px=new Color32[n*n*n];
            for(int i=0;i<px.Length;i++) px[i]=new Color32(v[4*i],v[4*i+1],v[4*i+2],v[4*i+3]);
            noise=new Texture3D(n,n,n,TextureFormat.RGBA32,false) { wrapMode=TextureWrapMode.Repeat, filterMode=FilterMode.Bilinear,
                hideFlags=HideFlags.HideAndDontSave, name="VFXR blast cloud noise" };
            noise.SetPixels32(px); noise.Apply(false,true);
            return noise;
        }

        internal static void Add(BlastCloudPlan plan,Vector3 at,CelestialBody body)
        {
            if(!Available||body==null) return;
            if(clouds.Count>=MaxClouds) Remove(0);
            var c=new Cloud { Plan=plan, Body=body, Born=Time.time };
            body.GetLatLonAlt((Vector3d)at,out c.Lat,out c.Lon,out c.Alt);
            var go=new GameObject("VFXR blast light");
            c.Light=go.AddComponent<Light>();
            c.Light.type=LightType.Point; c.Light.shadows=LightShadows.None; c.Light.renderMode=LightRenderMode.ForcePixel;
            clouds.Add(c);
            Debug.Log("[VFXR] "+plan.Look+" explosion: "+plan.Kilotons.ToString("0.####")+" kt, fireball "+plan.Fireball.ToString("0")+
                " m, "+(plan.Space?"in space":"cloud to "+plan.Top.ToString("0")+" m, stem "+plan.StemShare.ToString("0.##")));
        }
        static void Remove(int i)
        {
            if(clouds[i].Light!=null) UnityEngine.Object.Destroy(clouds[i].Light.gameObject);
            clouds.RemoveAt(i);
        }
        internal static void Clear() { while(clouds.Count>0) Remove(clouds.Count-1); }

        // Every frame (Update): ages the clouds, places them and their lights.
        internal static void Tick()
        {
            float now=Time.time;
            for(int i=clouds.Count-1;i>=0;i--)
            {
                Cloud c=clouds[i];
                c.State=c.Plan.At(now-c.Born);
                if(!c.State.Visible||c.Body==null) { Remove(i); continue; }
                c.At=(Vector3)c.Body.GetWorldSurfacePosition(c.Lat,c.Lon,c.Alt);
                c.Up=(Vector3)c.Body.GetSurfaceNVector(c.Lat,c.Lon);
                if(c.Light!=null)
                {
                    BlastCloudState s=c.State;
                    Vec3 hot,warm,cool,smoke,halo; c.Plan.Colours(out hot,out warm,out cool,out smoke,out halo);
                    float fire=(float)(s.Heat*s.Glow);
                    c.Light.transform.position=c.At+c.Up*(float)s.CapHeight;
                    c.Light.color=Color.Lerp(C(warm),C(hot),(float)s.Heat);
                    c.Light.intensity=(float)(8*s.Wash+2.5*fire+(c.Plan.Space?3*s.ShellGlow:0));
                    c.Light.range=(float)Math.Min(8*c.Plan.Fireball*(0.5+s.Wash),20000);
                    c.Light.enabled=c.Light.intensity>0.02f;
                }
            }
        }
        static Color C(Vec3 v) { return new Color((float)v.X,(float)v.Y,(float)v.Z,1); }
        static Vector4 V(Vec3 v) { return new Vector4((float)v.X,(float)v.Y,(float)v.Z,1); }

        // From the flight cameras' pre-cull (ExtrasPool): records this camera's buffer.
        internal static void PreCull(Camera cam)
        {
            bool near=cam==CameraRig.Near, far=cam==CameraRig.Far;
            if(!near&&!far) return;
            CommandBuffer buffer=near?nearBuffer:farBuffer;
            if(clouds.Count==0||!Available) { if(buffer!=null) buffer.Clear(); return; }
            CameraRig.RequestDepth(true,CameraRig.Far!=null);
            if(buffer==null)
            {
                buffer=new CommandBuffer { name="VFXR blast cloud ("+(near?"near":"far")+")" };
                if(near) nearBuffer=buffer; else farBuffer=buffer;
            }
            Camera attached=near?nearAttached:farAttached;
            if(attached!=cam)
            {
                if(attached!=null) attached.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,buffer);
                cam.AddCommandBuffer(CameraEvent.AfterForwardAlpha,buffer);
                if(near) nearAttached=cam; else farAttached=cam;
            }
            // The depth range this camera draws (the near camera up to where the far one starts).
            float split=CameraRig.Far!=null&&CameraRig.Near!=null?Mathf.Min(CameraRig.Near.farClipPlane,CameraRig.Far.nearClipPlane):1e9f;
            Vector4 clip=near?new Vector4(0,CameraRig.Far!=null?split:1e9f,0,0):new Vector4(split,1e9f,0,0);
            if(quad==null) quad=Quad();
            buffer.Clear();
            buffer.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            buffer.SetViewProjectionMatrices(cam.worldToCameraMatrix,cam.projectionMatrix);
            // Farthest first.
            Vector3 eye=cam.transform.position;
            clouds.Sort((a,b)=>(b.At-eye).sqrMagnitude.CompareTo((a.At-eye).sqrMagnitude));
            foreach(Cloud c in clouds)
            {
                BlastCloudState s=c.State;
                if(!s.Visible) continue;
                Matrix4x4 frame=Frame(c.At,c.Up);
                // Cull a cloud wholly outside this camera's range.
                float dist=Vector3.Distance(eye,c.At+c.Up*(float)s.BoundCentre), r=(float)s.BoundRadius;
                if((dist+r<clip.x||dist-r>clip.y)&&!(near&&s.Wash+s.Glare>0.002)) continue;   // (the flash: the near camera's, wherever the cloud is)
                Vec3 hot,warm,cool,smoke,halo; c.Plan.Colours(out hot,out warm,out cool,out smoke,out halo);
                Vector3 sunWorld; float day; Color sunCol, sky;
                Light(c,out sunWorld,out day,out sunCol,out sky);
                Vector3 sunLocal=frame.MultiplyVector(sunWorld).normalized;
                block.Clear();
                block.SetMatrix(FrameId,frame);
                block.SetVector(Shape0Id,new Vector4((float)s.CapHeight,(float)s.CapRadius,(float)s.Roll,(float)Math.Min(s.Ground,1e7)));
                block.SetVector(Shape1Id,new Vector4((float)s.StemRadius,(float)s.StemTop,(float)s.StemStrength,(float)s.Smoke));
                block.SetVector(HeatId,new Vector4((float)s.Heat,(float)s.Glow,(float)s.Halo,(float)c.Plan.GlowFloor));
                block.SetVector(ShellId,new Vector4((float)s.ShellRadius,(float)s.ShellThickness,(float)s.ShellGlow,c.Plan.Space?1:0));
                block.SetVector(TimeId,new Vector4((float)s.Age,c.Plan.Seed,(float)(2.2*c.Plan.Fireball),0));
                block.SetVector(BoundId,new Vector4((float)s.BoundCentre,(float)s.BoundRadius,0,0));
                block.SetVector(ClipId,clip);
                block.SetVector(HotId,V(hot)); block.SetVector(WarmId,V(warm)); block.SetVector(CoolId,V(cool));
                block.SetVector(AlbedoId,V(smoke)); block.SetVector(HaloColId,V(halo));
                block.SetVector(SunId,new Vector4(sunLocal.x,sunLocal.y,sunLocal.z,day));
                block.SetColor(SunColId,sunCol); block.SetColor(SkyId,sky);
                block.SetVector(ShockId,new Vector4((float)s.ShockRadius,(float)s.ShockStrength,(float)s.SurgeRadius,(float)s.SurgeHeight));
                block.SetVector(FlashId,new Vector4((float)s.Wash,(float)s.Glare,(float)s.SurgeStrength,0));
                // (the flash's point: the fireball's middle, a little up off the ground so the ground doesn't hide it)
                Vector3 origin=c.At+c.Up*(float)Math.Max(s.CapHeight,0.5*c.Plan.Fireball*Math.Min(1,c.Plan.StemShare+0.2));
                block.SetVector(OriginId,new Vector4(origin.x,origin.y,origin.z,near?1:0));
                block.SetTexture(NoiseId,Noise());
                block.SetVector(AtmosId,new Vector4((float)s.Squash,(float)s.ShockStretch,(float)c.Plan.Altitude,(float)Math.Min(c.Plan.ScaleHeight,1e7)));
                buffer.DrawMesh(quad,Matrix4x4.identity,Material,0,0,block);
            }
        }
        // World to the cloud's frame: the burst at the origin, +Y up.
        static Matrix4x4 Frame(Vector3 at,Vector3 up)
        {
            Vector3 y=up.normalized, x=Vector3.Cross(y,Mathf.Abs(y.z)<0.9f?Vector3.forward:Vector3.right).normalized, z=Vector3.Cross(x,y);
            var m=Matrix4x4.identity;
            m.SetRow(0,new Vector4(x.x,x.y,x.z,-Vector3.Dot(x,at)));
            m.SetRow(1,new Vector4(y.x,y.y,y.z,-Vector3.Dot(y,at)));
            m.SetRow(2,new Vector4(z.x,z.y,z.z,-Vector3.Dot(z,at)));
            m.SetRow(3,new Vector4(0,0,0,1));
            return m;
        }
        // The sun's direction, how much daylight reaches the cloud, the sun's colour (redder low in the sky) and the sky's.
        static void Light(Cloud c,out Vector3 sun,out float day,out Color sunCol,out Color sky)
        {
            CelestialBody star=Planetarium.fetch!=null?Planetarium.fetch.Sun:null;
            Vector3 top=c.At+c.Up*(float)c.State.CapHeight;
            sun=star!=null?((Vector3)(star.position-(Vector3d)top)).normalized:c.Up;
            float h=Vector3.Dot(sun,c.Up);
            bool air=c.Body!=null&&c.Body.atmosphere&&!c.Plan.Space;
            day=air?Mathf.SmoothStep(0,1,(h+0.12f)/0.22f):1;
            sunCol=Color.Lerp(new Color(1,0.55f,0.32f),new Color(1,0.96f,0.9f),Mathf.Clamp01(h/0.3f));
            sky=air?Color.Lerp(new Color(0.03f,0.04f,0.07f),new Color(0.45f,0.55f,0.7f),day):new Color(0.04f,0.04f,0.05f);
        }
        static Mesh Quad()
        {
            var m=new Mesh();
            m.vertices=new[]{new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
            m.triangles=new[]{0,1,2,0,2,3};
            m.bounds=new Bounds(Vector3.zero,Vector3.one*1e7f);
            return m;
        }
        internal static void Dispose()
        {
            Clear();
            if(nearAttached!=null&&nearBuffer!=null) nearAttached.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,nearBuffer);
            if(farAttached!=null&&farBuffer!=null) farAttached.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,farBuffer);
            nearAttached=null; farAttached=null;
            if(nearBuffer!=null) { nearBuffer.Release(); nearBuffer=null; }
            if(farBuffer!=null) { farBuffer.Release(); farBuffer=null; }
            if(quad!=null) { UnityEngine.Object.Destroy(quad); quad=null; }
            if(noise!=null) { UnityEngine.Object.Destroy(noise); noise=null; }
            Material=null;
        }
    }
}
