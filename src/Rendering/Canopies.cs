using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VFXReconfigured.Core;
namespace VFXReconfigured.Rendering
{
    // VFX Reconfigured 1.3: the Mushroom Bomb's lingering decks (Core/Canopy.cs, saved by Ksp/CanopyScenario.cs) on the
    // body the camera is at, drawn by BlastCanopy.shader into BlastClouds' command buffers (before the blast clouds):
    // first what's under them, darkened and tinted green, then the decks. Lightning flickers in them, mostly near the
    // camera, some of it striking the ground.
    internal static class Canopies
    {
        internal static Material Material;
        internal static bool Available { get { return Material!=null; } }
        internal static readonly Color Tint=new Color(0.42f,0.48f,0.4f,1f);       // its shadow (1.3.1: lighter, faintly green; 1.3.2 lighter still, with the fog)
        static readonly Color Albedo=new Color(0.25f,0.29f,0.23f,1f);             // the deck's own colour
        static readonly Color FlashColour=new Color(0.6f,1f,0.65f,1f);            // lightning lighting it from inside

        sealed class Flash { public double Lat, Lon, Alt; public float Born, Seed, Radius; }
        sealed class Live
        {
            public CanopyPlan Plan; public CelestialBody Body; public CanopyState State; public Vector3 At, Up;
            public readonly Flash[] Flashes=new Flash[4]; public float NextFlash;
        }
        static readonly Dictionary<CanopyPlan,Live> live=new Dictionary<CanopyPlan,Live>();
        static readonly List<Live> shown=new List<Live>();
        static readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        static readonly Vector4[] boltPos=new Vector4[4], boltCol=new Vector4[4];
        static readonly int FrameId=Shader.PropertyToID("_CnFrame"), ShapeId=Shader.PropertyToID("_CnShape"), LookId=Shader.PropertyToID("_CnLook"),
            BoundId=Shader.PropertyToID("_CnBound"), ClipId=Shader.PropertyToID("_CnClip"), SunId=Shader.PropertyToID("_CnSun"),
            SunColId=Shader.PropertyToID("_CnSunCol"), SkyId=Shader.PropertyToID("_CnSky"), TintId=Shader.PropertyToID("_CnTint"),
            AlbedoId=Shader.PropertyToID("_CnAlbedo"), BoltsId=Shader.PropertyToID("_CnBolts"), BoltColsId=Shader.PropertyToID("_CnBoltCols"),
            NoiseId=Shader.PropertyToID("_BcNoise"), FogId=Shader.PropertyToID("_CnFog"),
            HazeId=Shader.PropertyToID("_CnHaze"), HazeColId=Shader.PropertyToID("_CnHazeCol");
        // (under it, then the fog, then the deck: the shader's passes 0, 2, 1; from under a deck the fog is in front of it: 0, 1, 2)
        static readonly int[] Above={0,2,1}, Below={0,1,2};
        // (1.3.3) the fog from the deck down: per metre at the ground, thinning by e every 300 m up to 30% of that, on up to the deck
        const float FogHeight=300, FogDensity=0.0005f, FogAloft=0.3f;

        internal static bool Any { get { return Available&&shown.Count>0; } }

        // Every frame: the decks over the body the camera is at, now; and their lightning.
        internal static void Tick()
        {
            shown.Clear();
            CelestialBody body=FlightGlobals.currentMainBody;
            if(!Available||body==null) return;
            double ut=Planetarium.GetUniversalTime();
            if(CanopyStore.All.Count==0) { live.Clear(); return; }
            foreach(CanopyPlan p in CanopyStore.All)
            {
                if(p.Body!=body.bodyName) continue;
                Live l;
                if(!live.TryGetValue(p,out l)) { l=new Live { Plan=p }; live[p]=l; }
                l.Body=body;
                l.State=p.At(ut);
                if(!l.State.Visible) continue;
                l.At=(Vector3)body.GetWorldSurfacePosition(p.Lat,p.Lon,0);
                l.Up=(Vector3)body.GetSurfaceNVector(p.Lat,p.Lon);
                shown.Add(l);
                // (1.3.4) the Mushroom Bomb's own cloud lingering with it, brought back with the save
                if(p.Cloud!=null&&!p.CloudShown)
                {
                    p.CloudShown=true;
                    if(ut-p.StartUT<p.Cloud.Life) BlastClouds.AddAt(p.Cloud,body,p.Lat,p.Lon,p.Cloud.Altitude,p.StartUT);
                }
                Storm(l);
            }
            // (forget the ones no longer in the game)
            if(live.Count>CanopyStore.All.Count+4)
            {
                var keep=new HashSet<CanopyPlan>(CanopyStore.All);
                var drop=new List<CanopyPlan>();
                foreach(CanopyPlan k in live.Keys) if(!keep.Contains(k)) drop.Add(k);
                foreach(CanopyPlan k in drop) live.Remove(k);
            }
        }

        // Lightning in a deck: about one flash in two seconds near the camera (in the 40 km round it), a few more across
        // the rest of it; a third of the near ones strike the ground.
        static void Storm(Live l)
        {
            float now=Time.time;
            if(!Lightning.Enabled||TimeWarp.CurrentRate>4||l.State.Opacity<0.5) return;
            if(now<l.NextFlash) return;
            l.NextFlash=now+0.3f+1.7f*Lightning.Next();
            int slot=-1;
            for(int k=0;k<4;k++) if(l.Flashes[k]==null||now-l.Flashes[k].Born>Lightning.Seconds) { slot=k; break; }
            if(slot<0) return;
            CanopyPlan p=l.Plan; CelestialBody body=l.Body;
            Camera cam=FlightCamera.fetch!=null?FlightCamera.fetch.mainCamera:null;
            double lat, lon;
            bool nearCam=false;
            double radius=l.State.Radius;
            if(cam!=null&&Lightning.Next()<0.7f)
            {
                // near the camera: within 40 km of the ground under it, if the deck is there
                Vector3d camPos=cam.transform.position;
                double clat=body.GetLatitude(camPos), clon=body.GetLongitude(camPos);
                Offset(body,clat,clon,40000*Math.Sqrt(Lightning.Next()),Lightning.Next()*2*Math.PI,out lat,out lon);
                nearCam=true;
            }
            else Offset(body,p.Lat,p.Lon,0.85*radius*Math.Sqrt(Lightning.Next()),Lightning.Next()*2*Math.PI,out lat,out lon);
            if(CanopyPlan.Cover(Along(body,p.Lat,p.Lon,lat,lon),radius)<0.5) return;
            double half=0.5*p.Thickness;
            var f=new Flash { Lat=lat, Lon=lon, Alt=p.Mid-0.6*half+1.2*half*Lightning.Next(), Born=now, Seed=Lightning.Next(), Radius=(float)Math.Max(1500,0.6*p.Thickness) };
            l.Flashes[slot]=f;
            bool strike=nearCam&&Lightning.Next()<0.35f;
            Thunder.From((Vector3)body.GetWorldSurfacePosition(lat,lon,f.Alt),body,strike?1f:0.6f);
            if(strike)
            {
                double glat, glon;
                Offset(body,lat,lon,3000*Lightning.Next(),Lightning.Next()*2*Math.PI,out glat,out glon);
                double ground=body.pqsController!=null?Math.Max(body.TerrainAltitude(glat,glon,true),0):0;
                Lightning.Strike((Vector3)body.GetWorldSurfacePosition(lat,lon,p.Mid-half),(Vector3)body.GetWorldSurfacePosition(glat,glon,ground),body,f.Seed);
            }
        }
        // A point this far (m) along the ground from (lat, lon), heading this way (radians from north).
        static void Offset(CelestialBody body,double lat,double lon,double distance,double heading,out double lat2,out double lon2)
        {
            double d=distance/body.Radius, la=lat*Math.PI/180, lo=lon*Math.PI/180;
            double la2=Math.Asin(Math.Sin(la)*Math.Cos(d)+Math.Cos(la)*Math.Sin(d)*Math.Cos(heading));
            double lo2=lo+Math.Atan2(Math.Sin(heading)*Math.Sin(d)*Math.Cos(la),Math.Cos(d)-Math.Sin(la)*Math.Sin(la2));
            lat2=la2*180/Math.PI; lon2=lo2*180/Math.PI;
        }
        static double Along(CelestialBody body,double lat1,double lon1,double lat2,double lon2)
        {
            Vector3d a=body.GetSurfaceNVector(lat1,lon1), b=body.GetSurfaceNVector(lat2,lon2);
            return Math.Acos(Math.Max(-1,Math.Min(1,Vector3d.Dot(a,b))))*body.Radius;
        }

        // The light a deck lets through to a point (world): the sun's (0..1) and the sky's overhead (0..1).
        internal static void Through(Vector3 world,Vector3 sunDir,out float sun,out float sky)
        {
            sun=1; sky=1;
            foreach(Live l in shown)
            {
                CanopyPlan p=l.Plan; CelestialBody body=l.Body;
                double lat=body.GetLatitude(world), lon=body.GetLongitude(world), alt=body.GetAltitude(world);
                if(alt>p.Mid) continue;
                double cover=CanopyPlan.Cover(Along(body,p.Lat,p.Lon,lat,lon),l.State.Radius);
                double up=Vector3d.Dot(sunDir,body.GetSurfaceNVector(lat,lon));
                sun*=(float)CanopyPlan.Through(cover,l.State.Opacity,up);
                sky*=(float)Math.Exp(-CanopyPlan.Depth*0.5*cover*l.State.Opacity);
            }
        }
        // A colour as the light under the decks leaves it.
        internal static Color Under(Color c,float through,float overheadSky,bool sky)
        {
            Color dim=sky?Color.Lerp(Color.white,Tint,0.3f):Tint;
            Color m=Color.Lerp(dim,Color.white,sky?overheadSky:through);
            return new Color(c.r*m.r,c.g*m.g,c.b*m.b,c.a);
        }

        // Records the decks into this camera's buffer: under them first, then the decks themselves.
        internal static void Draw(CommandBuffer buffer,Camera cam,bool near,Vector4 clip,Mesh quad,Texture noise)
        {
            if(!Any) return;
            Vector3 eye=cam.transform.position;
            bool below=false;
            foreach(Live l in shown) if(l.Body.GetAltitude(eye)<l.Plan.Mid) { below=true; break; }
            foreach(int pass in below?Below:Above)
                foreach(Live l in shown)
                {
                    CanopyPlan p=l.Plan; CanopyState s=l.State; CelestialBody body=l.Body;
                    double Rb=body.Radius, R=s.Radius, half=0.5*p.Thickness;
                    double sag=R*R/(2*Rb);
                    float boundY=(float)(p.Mid-0.5*sag), boundR=(float)(Math.Sqrt(R*R+Math.Pow(0.5*sag+2.3*half,2))*1.25+4000);   // (and its billows, lobes and towers)
                    float dist=Vector3.Distance(eye,l.At+l.Up*boundY);
                    // (from far off, only the deck: the darkening under it is the near view's)
                    if(dist-boundR>clip.y||dist+boundR<clip.x) continue;
                    if(pass!=1&&dist-boundR>200000) continue;
                    Matrix4x4 frame=BlastClouds.Frame(l.At,l.Up);
                    Vector3 sunWorld; float day; Color sunCol, sky;
                    BlastClouds.SunAndSky(body,l.At+l.Up*(float)(p.Mid+half),l.Up,true,out sunWorld,out day,out sunCol,out sky);
                    Vector3 sunLocal=frame.MultiplyVector(sunWorld).normalized;
                    float now=Time.time;
                    for(int k=0;k<4;k++)
                    {
                        Flash f=l.Flashes[k];
                        float bright=f!=null?Lightning.Strokes(now-f.Born,f.Seed):0;
                        if(bright>0.001f)
                        {
                            Vector3 w=(Vector3)body.GetWorldSurfacePosition(f.Lat,f.Lon,f.Alt);
                            Vector3 local=frame.MultiplyPoint3x4(w);
                            boltPos[k]=new Vector4(local.x,local.y,local.z,f.Radius);
                            boltCol[k]=(Vector4)(FlashColour*(2.2f*bright));
                            if(pass==0&&near) Lightning.Glow(w-l.Up*(float)half,6*bright,(float)(4*f.Radius),FlashColour);
                        }
                        else { boltPos[k]=new Vector4(0,-1e7f,0,1); boltCol[k]=Vector4.zero; }
                    }
                    block.Clear();
                    block.SetMatrix(FrameId,frame);
                    block.SetVector(ShapeId,new Vector4((float)Rb,(float)p.Mid,(float)half,(float)R));
                    block.SetVector(LookId,new Vector4((float)s.Opacity,(float)CanopyPlan.Depth,p.Seed,(float)(s.Age%100000)));
                    block.SetVector(BoundId,new Vector4(boundY,boundR,0,0));
                    block.SetVector(ClipId,clip);
                    block.SetVector(SunId,new Vector4(sunLocal.x,sunLocal.y,sunLocal.z,day));
                    block.SetColor(SunColId,sunCol); block.SetColor(SkyId,sky);
                    block.SetColor(TintId,Tint); block.SetColor(AlbedoId,Albedo);
                    block.SetVectorArray(BoltsId,boltPos); block.SetVectorArray(BoltColsId,boltCol);
                    block.SetTexture(NoiseId,noise);
                    block.SetVector(FogId,new Vector4(FogHeight,FogDensity,FogAloft,0));
                    block.SetVector(HazeId,Haze(body)); block.SetColor(HazeColId,HazeColour(sky,sunCol,day));
                    buffer.DrawMesh(quad,Matrix4x4.identity,Material,0,pass,block);
                }
        }

        // (1.3.4) The air's haze, as the shaders take it: per metre at sea level, scale height. About e^-1 over 60 km of
        // Kerbin's sea-level air, scaled with the body's air density.
        internal static Vector4 Haze(CelestialBody body)
        {
            if(body==null||!body.atmosphere) return Vector4.zero;
            double rho=1.225;
            try { if(body.atmDensityASL>0) rho=body.atmDensityASL; } catch(Exception) { }
            double H=Ksp.AirProfile.ScaleHeight(body,0);
            return new Vector4((float)(rho/1.225/60000),(float)Math.Min(Math.Max(H,500),1e6),0,0);
        }
        internal static Color HazeColour(Color sky,Color sunCol,float day)
        {
            Color c=sky*1.25f+sunCol*(0.12f*day);
            c.a=1; return c;
        }
        // (1.3.4) The deck nearest a point (world) on this body, for the Mushroom Bomb's cloud to be seen through: its frame,
        // shape (body radius, middle, half thickness, radius), look (opacity, depth, seed, -) and the fog's mean density per
        // metre under it. False if none.
        internal static bool Nearest(CelestialBody body,Vector3 world,out Matrix4x4 frame,out Vector4 shape,out Vector4 look)
        {
            frame=Matrix4x4.identity; shape=Vector4.zero; look=Vector4.zero;
            Live best=null; float bestD=float.MaxValue;
            foreach(Live l in shown)
            {
                if(l.Body!=body) continue;
                float dd=(l.At-world).sqrMagnitude;
                if(dd<bestD) { bestD=dd; best=l; }
            }
            if(best==null) return false;
            CanopyPlan p=best.Plan;
            double half=0.5*p.Thickness, bse=Math.Max(p.Mid-0.8*half,200);
            double meanFog=FogDensity*(FogAloft+(1-FogAloft)*FogHeight/bse*(1-Math.Exp(-bse/FogHeight)));
            frame=BlastClouds.Frame(best.At,best.Up);
            shape=new Vector4((float)best.Body.Radius,(float)p.Mid,(float)half,(float)best.State.Radius);
            look=new Vector4((float)best.State.Opacity,(float)CanopyPlan.Depth,p.Seed,(float)meanFog);
            return true;
        }
        internal static void Add(CanopyPlan p)
        {
            CanopyStore.Add(p);
            Debug.Log("[VFXR] Lingering cloud over "+p.Body+" at "+p.Lat.ToString("0.00")+", "+p.Lon.ToString("0.00")+": "+
                (p.Mid/1000).ToString("0.0")+" km up, "+(p.Thickness/1000).ToString("0.0")+" km thick, spreading to "+(p.MaxRadius/1000).ToString("0")+
                " km, for "+(p.Life/3600).ToString("0")+" h");
        }
        internal static void Dispose() { live.Clear(); shown.Clear(); Material=null; }
    }
}
