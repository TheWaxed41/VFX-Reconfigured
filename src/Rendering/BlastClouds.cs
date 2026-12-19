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
            public BlastCloudPlan Plan; public CelestialBody Body; public double Lat, Lon, Alt, Born;   // (1.3.4: born at this game time: a cloud lingering a day ages through time warp)
            public Light Light; public Vector3 At, Up; public BlastCloudState State;
            // (1.3) lightning in the Mushroom Bomb's cloud: where (cloud frame), how wide, when
            public Vector3 BoltAt; public float BoltR=1, BoltBorn=-9, BoltSeed, NextBolt;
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
            SkyId=Shader.PropertyToID("_BcSky"), BoltId=Shader.PropertyToID("_BcBolt"), BoltColId=Shader.PropertyToID("_BcBoltCol"), ShockId=Shader.PropertyToID("_BcShock"), FlashId=Shader.PropertyToID("_BcFlash"),
            OriginId=Shader.PropertyToID("_BcOrigin"), AtmosId=Shader.PropertyToID("_BcAtmos"), NoiseId=Shader.PropertyToID("_BcNoise"),
            HazeId=Shader.PropertyToID("_BcHaze"), HazeColId=Shader.PropertyToID("_BcHazeCol"), DeckFrameId=Shader.PropertyToID("_BcDeckFrame"),
            Deck0Id=Shader.PropertyToID("_BcDeck0"), Deck1Id=Shader.PropertyToID("_BcDeck1"), Deck2Id=Shader.PropertyToID("_BcDeck2");
        static Texture3D noise;
        // (1.2.2) The noise volume (Core/CloudNoise.cs), made once.
        internal static Texture3D Noise()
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
            double lat,lon,alt;
            body.GetLatLonAlt((Vector3d)at,out lat,out lon,out alt);
            AddAt(plan,body,lat,lon,alt,Planetarium.GetUniversalTime());
        }
        // (1.3.4) a cloud born at this game time (one lingering with its deck, brought back with the save)
        internal static void AddAt(BlastCloudPlan plan,CelestialBody body,double lat,double lon,double alt,double born)
        {
            if(!Available||body==null) return;
            if(clouds.Count>=MaxClouds) Remove(0);
            var c=new Cloud { Plan=plan, Body=body, Born=born, Lat=lat, Lon=lon, Alt=alt };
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
            double now=Planetarium.GetUniversalTime();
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
                Storm(c);
            }
        }
        // (1.3) Lightning in the Mushroom Bomb's cloud once it has risen: a flash every one to three seconds in the cap
        // or the stem, a third of them striking the ground by the stem, some arcing across the cap.
        static void Storm(Cloud c)
        {
            BlastCloudState s=c.State;
            if(c.Plan.Look!=CloudLook.Mushroom||c.Plan.Space||!Lightning.Enabled||TimeWarp.CurrentRate>4) return;
            float now=Time.time;
            if(s.Age<1.2*c.Plan.RiseSeconds||s.Smoke<0.4*c.Plan.Thickness||now<c.NextBolt) return;
            // (1.3.4: less often once its fire is out and it just hangs there)
            c.NextBolt=now+(0.8f+2.2f*Lightning.Next())*(s.Age>c.Plan.ActiveLife?4:1);
            float R=(float)s.CapRadius, a=Lightning.Next()*2*Mathf.PI;
            bool cap=Lightning.Next()<0.7f||s.StemStrength<0.3;
            if(cap)
            {
                float r=0.6f*R*Mathf.Sqrt(Lightning.Next());
                c.BoltAt=new Vector3(r*Mathf.Cos(a),(float)s.CapHeight+(Lightning.Next()-0.6f)*0.4f*R/(float)s.Squash,r*Mathf.Sin(a));
                c.BoltR=0.35f*R;
            }
            else
            {
                float y=(float)(-Math.Min(s.Ground,s.CapHeight)+(0.25+0.6*Lightning.Next())*(s.CapHeight+Math.Min(s.Ground,s.CapHeight)));
                c.BoltAt=new Vector3(0,y,0); c.BoltR=2.5f*(float)s.StemRadius;
            }
            c.BoltBorn=now; c.BoltSeed=Lightning.Next();
            Matrix4x4 toWorld=Frame(c.At,c.Up).inverse;
            Vector3 from=toWorld.MultiplyPoint3x4(c.BoltAt);
            float roll=Lightning.Next();
            Thunder.From(from,c.Body,roll<0.33f&&s.Ground<1e6?1f:0.6f);
            if(roll<0.33f&&s.Ground<1e6)
            {
                // to the ground near the stem's foot
                float g=(float)Math.Min(s.Ground,s.CapHeight+R), b=Lightning.Next()*2*Mathf.PI, gr=(0.3f+0.5f*Lightning.Next())*R;
                Vector3 to=toWorld.MultiplyPoint3x4(new Vector3(gr*Mathf.Cos(b),-g,gr*Mathf.Sin(b)));
                Lightning.Strike(from,to,c.Body,c.BoltSeed);
            }
            else if(roll<0.55f&&cap)
            {
                // across the cap
                float b=a+Mathf.PI*(0.5f+Lightning.Next());
                Vector3 to=toWorld.MultiplyPoint3x4(new Vector3(0.8f*R*Mathf.Cos(b),(float)s.CapHeight-0.2f*R,0.8f*R*Mathf.Sin(b)));
                Lightning.Strike(from,to,c.Body,c.BoltSeed);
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
            bool anyCloud=clouds.Count>0&&Available;
            if(!anyCloud&&!Canopies.Any) { if(buffer!=null) buffer.Clear(); return; }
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
            // (1.3) The lingering decks first: under them, then them.
            Canopies.Draw(buffer,cam,near,clip,quad,Noise());
            if(!anyCloud) return;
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
                block.SetVector(FlashId,new Vector4((float)s.Wash,(float)s.Glare,(float)s.SurgeStrength,(float)s.Linger));
                // (the flash's point: the fireball's middle, a little up off the ground so the ground doesn't hide it)
                Vector3 origin=c.At+c.Up*(float)Math.Max(s.CapHeight,0.5*c.Plan.Fireball*Math.Min(1,c.Plan.StemShare+0.2));
                block.SetVector(OriginId,new Vector4(origin.x,origin.y,origin.z,near?1:0));
                block.SetTexture(NoiseId,Noise());
                {
                    float bright=Lightning.Strokes(Time.time-c.BoltBorn,c.BoltSeed);
                    block.SetVector(BoltId,new Vector4(c.BoltAt.x,c.BoltAt.y,c.BoltAt.z,Mathf.Max(c.BoltR,1)));
                    block.SetColor(BoltColId,new Color(0.7f,1f,0.75f,1f)*(2.5f*bright));
                    if(bright>0.01f&&near) Lightning.Glow(Frame(c.At,c.Up).inverse.MultiplyPoint3x4(c.BoltAt),5*bright,3*c.BoltR,new Color(0.7f,1f,0.75f));
                }
                block.SetVector(AtmosId,new Vector4((float)s.Squash,(float)s.ShockStretch,(float)c.Plan.Altitude,(float)Math.Min(c.Plan.ScaleHeight,1e7)));
                // (1.3.4) the air's haze, and the lingering deck it may be seen through
                if(!c.Plan.Space)
                {
                    Color clearSky; Vector3 sd; float dd; Color sc;
                    SunAndSky(c.Body,c.At+c.Up*(float)s.CapHeight,c.Up,true,out sd,out dd,out sc,out clearSky);
                    block.SetVector(HazeId,Canopies.Haze(c.Body)); block.SetColor(HazeColId,Canopies.HazeColour(clearSky,sc,dd));
                }
                else block.SetVector(HazeId,Vector4.zero);
                Matrix4x4 deckFrame; Vector4 deck0, deck1;
                if(Canopies.Nearest(c.Body,c.At,out deckFrame,out deck0,out deck1))
                {
                    block.SetMatrix(DeckFrameId,deckFrame*frame.inverse);
                    block.SetVector(Deck0Id,deck0); block.SetVector(Deck1Id,deck1); block.SetVector(Deck2Id,Canopies.FogShape);
                }
                else block.SetVector(Deck1Id,Vector4.zero);
                buffer.DrawMesh(quad,Matrix4x4.identity,Material,0,0,block);
            }
        }
        // World to the cloud's frame: the burst at the origin, +Y up.
        internal static Matrix4x4 Frame(Vector3 at,Vector3 up)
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
            Vector3 top=c.At+c.Up*(float)c.State.CapHeight;
            SunAndSky(c.Body,top,c.Up,!c.Plan.Space,out sun,out day,out sunCol,out sky);
            // (1.3: under a lingering deck, the light it lets through)
            float through, overhead;
            Canopies.Through(top,sun,out through,out overhead);
            if(through<0.999f||overhead<0.999f) { sunCol=Canopies.Under(sunCol,through,overhead,false); sky=Canopies.Under(sky,through,overhead,true); }
        }
        // The sun's direction from a point, how much daylight reaches it, the sun's colour (redder low in the sky) and the sky's.
        internal static void SunAndSky(CelestialBody body,Vector3 top,Vector3 up,bool inAir,out Vector3 sun,out float day,out Color sunCol,out Color sky)
        {
            CelestialBody star=Planetarium.fetch!=null?Planetarium.fetch.Sun:null;
            sun=star!=null?((Vector3)(star.position-(Vector3d)top)).normalized:up;
            float h=Vector3.Dot(sun,up);
            bool air=body!=null&&body.atmosphere&&inAir;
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
