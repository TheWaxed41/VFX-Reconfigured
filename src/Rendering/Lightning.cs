using System;
using System.Collections.Generic;
using UnityEngine;
namespace VFXReconfigured.Rendering
{
    // VFX Reconfigured 1.3: lightning in the Mushroom Bomb's cloud and its lingering deck. A flash lights the cloud from
    // inside (the shaders' _BcBolt / _CnBolts: BlastClouds and Canopies choose them), sometimes with a bolt to the ground
    // or across the cloud: a jagged, branching line (LineRenderer) that flickers through two to four return strokes. One
    // light follows the brightest flash near the camera.
    internal static class Lightning
    {
        internal static Material Material;      // additive, a soft line across (AddonAssets.Bolt)
        internal static bool Enabled=true;      // (the setting, set every frame by AddonController)
        internal const float Seconds=0.5f;
        internal static readonly Color BoltColour=new Color(0.82f,0.9f,1f,1f);

        sealed class Bolt
        {
            public LineRenderer Main, Branch; public CelestialBody Body;
            public Vector3d[] MainPts, BranchPts;   // from the body's centre (world axes)
            public float Born, Seed;
        }
        const int MaxBolts=8;
        static readonly List<Bolt> bolts=new List<Bolt>();
        static readonly System.Random rng=new System.Random();
        static Light light;
        static Vector3 glowAt; static float glowBright, glowRange; static Color glowCol;

        internal static float Next() { lock(rng) return (float)rng.NextDouble(); }

        // A flash's brightness, age seconds in (0 after Seconds): two to four return strokes, each a sharp peak.
        internal static float Strokes(float age,float seed)
        {
            if(age<0||age>Seconds) return 0;
            int n=2+(int)(Frac(seed*7.13f)*3);
            float s=0, t0=0;
            for(int i=0;i<n;i++)
            {
                if(i>0) t0+=0.05f+0.08f*Frac(seed*(3.1f+i*1.7f));
                if(age>=t0) s=Mathf.Max(s,Mathf.Exp(-(age-t0)/0.035f)*(i==0?1:0.75f));
            }
            return s;
        }
        static float Frac(float x) { return x-Mathf.Floor(x); }

        // Asks for the light this frame (the brightest asked for wins).
        internal static void Glow(Vector3 at,float brightness,float range,Color colour)
        {
            if(brightness<=glowBright) return;
            glowAt=at; glowBright=brightness; glowRange=range; glowCol=colour;
        }

        // A bolt from top to bottom (world positions now), with a branch off it.
        internal static void Strike(Vector3 top,Vector3 bottom,CelestialBody body,float seed)
        {
            if(!Enabled||Material==null||body==null) return;
            Bolt b;
            if(bolts.Count>=MaxBolts) { b=bolts[0]; bolts.RemoveAt(0); }
            else b=new Bolt { Main=Line("VFXR lightning"), Branch=Line("VFXR lightning branch") };
            var r=new System.Random((int)(seed*1e6f));
            Vector3d origin=body.position;
            var main=Jagged((Vector3d)top-origin,(Vector3d)bottom-origin,5,0.12,r);
            int at=main.Count/3+r.Next(Math.Max(1,main.Count/3));
            Vector3d from=main[at], dir=(main[main.Count-1]-main[0]);
            Vector3d side=Vector3d.Cross(dir,Perp(dir,r)).normalized*dir.magnitude*(0.15+0.15*r.NextDouble());
            var branch=Jagged(from,from+dir*(0.25+0.15*r.NextDouble())+side,4,0.14,r);
            b.MainPts=main.ToArray(); b.BranchPts=branch.ToArray(); b.Body=body; b.Born=Time.time; b.Seed=seed;
            b.Main.positionCount=b.MainPts.Length; b.Branch.positionCount=b.BranchPts.Length;
            bolts.Add(b);
        }
        static Vector3d Perp(Vector3d d,System.Random r)
        {
            var v=new Vector3d(r.NextDouble()-0.5,r.NextDouble()-0.5,r.NextDouble()-0.5);
            return Vector3d.Cross(d,v).normalized;
        }
        // Midpoint displacement: each level halves the segments and pushes their middles out sideways.
        static List<Vector3d> Jagged(Vector3d a,Vector3d b,int levels,double rough,System.Random r)
        {
            var pts=new List<Vector3d>{a,b};
            double len=(b-a).magnitude;
            for(int l=0;l<levels;l++)
            {
                var next=new List<Vector3d>(pts.Count*2);
                double push=rough*len/Math.Pow(1.8,l);
                for(int i=0;i<pts.Count-1;i++)
                {
                    next.Add(pts[i]);
                    Vector3d seg=pts[i+1]-pts[i];
                    next.Add((pts[i]+pts[i+1])*0.5+Perp(seg,r)*(push*(r.NextDouble()*2-1)));
                }
                next.Add(pts[pts.Count-1]);
                pts=next;
            }
            return pts;
        }
        static LineRenderer Line(string name)
        {
            var go=new GameObject(name);
            var l=go.AddComponent<LineRenderer>();
            l.useWorldSpace=true; l.sharedMaterial=Material; l.textureMode=LineTextureMode.Stretch;
            l.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; l.receiveShadows=false;
            l.numCapVertices=0; l.numCornerVertices=0;
            return l;
        }

        // Every frame, after BlastClouds and Canopies have asked for their flashes: places the bolts (the floating
        // origin moves under them), flickers them, and sets the light.
        internal static void Tick()
        {
            Camera cam=FlightCamera.fetch!=null?FlightCamera.fetch.mainCamera:Camera.main;
            float now=Time.time;
            for(int i=bolts.Count-1;i>=0;i--)
            {
                Bolt b=bolts[i];
                float age=now-b.Born, s=Strokes(age,b.Seed);
                bool gone=age>Seconds||b.Body==null;
                if(gone) { Destroy(b); bolts.RemoveAt(i); continue; }
                Place(b.Main,b.MainPts,b.Body,cam,s,1);
                Place(b.Branch,b.BranchPts,b.Body,cam,s,0.6f);
            }
            if(glowBright>0.01f&&Enabled)
            {
                if(light==null)
                {
                    var go=new GameObject("VFXR lightning light");
                    light=go.AddComponent<Light>();
                    light.type=LightType.Point; light.shadows=LightShadows.None; light.renderMode=LightRenderMode.ForcePixel;
                }
                light.enabled=true;
                light.transform.position=glowAt; light.intensity=glowBright; light.range=glowRange; light.color=glowCol;
            }
            else if(light!=null) light.enabled=false;
            glowBright=0;
            Thunder.Tick();
        }
        static void Place(LineRenderer l,Vector3d[] pts,CelestialBody body,Camera cam,float bright,float scale)
        {
            Vector3d origin=body.position;
            float dist=1000;
            for(int k=0;k<pts.Length;k++)
            {
                Vector3 w=(Vector3)(origin+pts[k]);
                l.SetPosition(k,w);
                if(k==pts.Length/2&&cam!=null) dist=Vector3.Distance(cam.transform.position,w);
            }
            // (a couple of pixels wide wherever it is, wider at its brightest)
            float width=Mathf.Max(2f,dist*0.0016f)*scale*(0.6f+0.8f*bright);
            l.startWidth=width; l.endWidth=width*0.6f;
            Color c=BoltColour; c.a=Mathf.Clamp01(bright*1.4f);
            l.startColor=c; l.endColor=c;
            l.enabled=bright>0.02f;
        }
        static void Destroy(Bolt b)
        {
            if(b.Main!=null) UnityEngine.Object.Destroy(b.Main.gameObject);
            if(b.Branch!=null) UnityEngine.Object.Destroy(b.Branch.gameObject);
        }
        internal static void Dispose()
        {
            foreach(Bolt b in bolts) Destroy(b);
            bolts.Clear();
            if(light!=null) { UnityEngine.Object.Destroy(light.gameObject); light=null; }
            Material=null; glowBright=0;
            Thunder.Dispose();
        }
    }
}
