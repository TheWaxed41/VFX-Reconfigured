using System;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using VFXReconfigured.Core;
// Renders the antimatter and mushroom explosions over time (a sheet of frames per case) to PNGs.
static class Program
{
    static void Main(string[] args)
    {
        string dir=args.Length>0?args[0]:"cloud-preview";
        Directory.CreateDirectory(dir);
        if(Environment.GetEnvironmentVariable("CANOPY")=="1") { Canopy(dir); return; }
        var cases=new (string name,CloudLook look,double kt,double air,double height,double alt)[]
        {
            // (Kerbin-like air: scale height 5.6 km, tropopause 12 km, top 70 km; alt = the burst's altitude)
            ("kerbin-500Mt-ground",CloudLook.Antimatter,500000,1,5,0),
            ("kerbin-mushroombomb-2Mt",CloudLook.Mushroom,2000,1,5,0),
            ("kerbin-5Mt-ground",CloudLook.Antimatter,5000,1,5,0),
            ("kerbin-50kt-at-18km",CloudLook.Antimatter,50,0.08,18000,18000),
            ("kerbin-5kt-ground",CloudLook.Antimatter,5,1,5,0),
            ("antimatter-500Mt-ground",CloudLook.Antimatter,500000,1,5,-1),
            ("antimatter-5kt-ground",CloudLook.Antimatter,5,1,5,-1),
            ("antimatter-0.5kt-air",CloudLook.Antimatter,0.5,0.8,600,-1),
            ("mushroom-1kt-ground",CloudLook.Mushroom,1,1,5,-1),
            ("antimatter-5kt-space",CloudLook.Antimatter,5,0,1e9,-1),
            ("antimatter-rod-0.002kt",CloudLook.Antimatter,0.002,1,2,-1),
        };
        double[] times={0.3,2,6,12,20,35,60};
        if(args.Length>1) times=Array.ConvertAll(args[1].Split(','),double.Parse);
        foreach(var c in cases)
        {
            var plan=new BlastCloudPlan{Look=c.look,Kilotons=c.kt,Air=c.air,Height=c.height,Seed=3.7f};
            if(c.alt>=0) { plan.Altitude=c.alt; plan.ScaleHeight=5600; plan.Tropopause=12000; plan.AirTop=70000; if(c.look==CloudLook.Mushroom) plan.Ceiling=5200; }
            string only=Environment.GetEnvironmentVariable("ONLY"); if(only!=null&&!c.name.Contains(only)) continue;
            var last=plan.At(Math.Min(times[times.Length-1],plan.Life*0.9));
            double frameR=plan.Space?4.6*plan.Fireball:Math.Max(last.BoundRadius,plan.Fireball*2.5);
            double frameY=plan.Space?0:last.BoundCentre;
            int W=int.Parse(Environment.GetEnvironmentVariable("SIZE")??"260"),H=W;
            var sheet=new byte[times.Length*W*H*3];
            for(int f=0;f<times.Length;f++)
            {
                var s=plan.At(times[f]);
                var field=CloudField.From(plan,s);
                if(Environment.GetEnvironmentVariable("BOLT")=="1"&&f==times.Length-1)
                { field.BoltAt=new F3((float)(0.3*s.CapRadius),(float)(s.CapHeight-0.2*s.CapRadius),0); field.BoltR=(float)(0.35*s.CapRadius); field.BoltCol=new F3(0.75f,0.85f,1f)*2.5f; }
                bool each=Environment.GetEnvironmentVariable("FRAME_EACH")=="1";
                Render(field,s,W,H,each?Math.Max(Math.Max(s.CapHeight,s.CapRadius)*0.75,plan.Fireball*1.2):frameR,each?(plan.Space?0:0.5*(s.CapHeight-Math.Min(s.Ground,s.CapHeight))):frameY,(x,y,r,g,b)=>{int i=((y*times.Length*W)+f*W+x)*3;sheet[i]=r;sheet[i+1]=g;sheet[i+2]=b;});
            }
            Png(Path.Combine(dir,c.name+".png"),times.Length*W,H,sheet);
            Console.WriteLine($"{c.name}: fireball {plan.Fireball:0} m, top {plan.Top:0} m (free {plan.FreeTop:0}), pancake {plan.Pancake:0.##}, rise {plan.RiseSeconds:0.#} s, life {plan.Life:0} s, shock {plan.ShockSeconds:0.##} s");
        }
    }
    static void Render(CloudField field,BlastCloudState s,int W,int H,double frameR,double frameY,Action<int,int,byte,byte,byte> put)
    {
        // A camera level with the frame's centre, far enough back to see the whole frame (40 degrees).
        float dist=(float)(frameR*1.25/Math.Tan(20*Math.PI/180));
        var eye=new F3(0,(float)frameY,-dist);
        float tan=MathF.Tan(20*MathF.PI/180);
        Parallel.For(0,H,y=>
        {
            for(int x=0;x<W;x++)
            {
                var d=new F3((x+0.5f-W/2f)/(W/2f)*tan,-(y+0.5f-H/2f)/(H/2f)*tan,1).Norm;
                // background: sky, and the ground (if any) where the ray meets it
                F3 bg=F3.Lerp(new F3(0.62f,0.72f,0.85f),new F3(0.25f,0.42f,0.7f),Math.Clamp(d.y*3,0,1));
                float sceneT=1e9f;
                if(field.Space) bg=new F3(0.01f,0.01f,0.02f);
                else if(s.Ground<1e8&&d.y<0){float t=(float)((-s.Ground-eye.y)/d.y);if(t>0){sceneT=t;bg=new F3(0.28f,0.33f,0.22f);}}
                // the bounding sphere
                var c=new F3(0,(float)s.BoundCentre,0);
                F3 oc=eye-c; float b=F3.Dot(oc,d), q=F3.Dot(oc,oc)-(float)(s.BoundRadius*s.BoundRadius), disc=b*b-q;
                F3 col=bg;
                if(s.Visible&&disc>0)
                {
                    float sq=MathF.Sqrt(disc), t0=MathF.Max(-b-sq,0), t1=MathF.Min(-b+sq,sceneT);
                    if(t1>t0)
                    {
                        float jit=Frac(MathF.Sin(x*12.9898f+y*78.233f)*43758.5453f);
                        field.March(eye,d,t0,t1,72,jit,out F3 cc,out float a);
                        col=bg*(1-a)+cc;
                    }
                }
                put(x,y,B(col.x),B(col.y),B(col.z));
            }
        });
    }
    // The Mushroom Bomb's deck on Kerbin (radius 85 km here, 15 km up, 4 km thick): from the ground under it, from 2 km up
    // 120 km off its edge, and from 150 km above.
    static void Canopy(string dir)
    {
        var f=new CanopyField{Mid=5200,Half=3500,R=85000,BoltAt=new F3(8000,4500,3000),BoltR=2400,BoltCol=new F3(0.6f,1,0.65f)*2.2f};
        var views=new (string name,F3 eye,F3 look,float fov)[]
        {
            ("below",new F3(20000,2,0),new F3(-0.2f,0.35f,0.1f),45),
            ("edge",new F3(205000,2000,0),new F3(-1,0.06f,0),35),
            ("above",new F3(0,150000,-150000),new F3(0,-0.75f,1),40),
            ("under-edge",new F3(70000,600,0),new F3(-1,0.12f,0.3f),60),
            ("ground",new F3(20000,60,0),new F3(-1,0.02f,0.2f),70),
            ("edge-close",new F3(128000,1500,0),new F3(-1,-0.025f,0.05f),22),
            ("far-side",new F3(260000,3000,0),new F3(-1,-0.005f,0),30),
            ("high-oblique",new F3(160000,60000,0),new F3(-1,-0.45f,0.05f),60),
        };
        int W=int.Parse(Environment.GetEnvironmentVariable("SIZE")??"320"),H=W*3/4;
        var sheet=new byte[views.Length*W*H*3];
        for(int vi=0;vi<views.Length;vi++)
        {
            var v=views[vi]; F3 fw=v.look.Norm, rt=new F3(fw.z,0,-fw.x).Norm, up=new F3(rt.y*fw.z-rt.z*fw.y,rt.z*fw.x-rt.x*fw.z,rt.x*fw.y-rt.y*fw.x);
            float tan=MathF.Tan(v.fov*0.5f*MathF.PI/180);
            Parallel.For(0,H,y=>{ for(int x=0;x<W;x++)
            {
                float sx=(x+0.5f-W/2f)/(H/2f)*tan, sy=(y+0.5f-H/2f)/(H/2f)*tan;
                F3 d=(fw+rt*sx+up*sy).Norm;
                // the ground: the planet's sphere
                F3 oc=v.eye-new F3(0,-f.Rb,0); float b=F3.Dot(oc,d), c=F3.Dot(oc,oc)-f.Rb*f.Rb, disc=b*b-c;
                float scene=1e9f; F3 bg=F3.Lerp(new F3(0.62f,0.72f,0.85f),new F3(0.25f,0.42f,0.7f),Math.Clamp(F3.Dot(d,(v.eye-new F3(0,-f.Rb,0)).Norm)*3,0,1));
                if(disc>0){float t0=-b-MathF.Sqrt(disc); if(t0>0){scene=t0; F3 g=v.eye+d*t0; float lit=Math.Clamp(F3.Dot(f.Sun,(g-new F3(0,-f.Rb,0)).Norm),0,1); bg=new F3(0.3f,0.36f,0.22f)*(0.35f+0.65f*lit)*f.Under(g)+ (new F3(0.5f,0.6f,0.75f)*(1-MathF.Exp(-t0/120000f)))*0.5f;}}
                float jf=Frac(MathF.Sin(x*39.3467f+y*11.135f)*24634.6345f);
                F3 fc=f.Fog(v.eye,d,MathF.Min(scene,1e8f),jf,out float fa);
                bool below=f.Alt(v.eye)<f.Mid;
                if(!below) bg=bg*(1-fa)+fc;
                float jit=Frac(MathF.Sin(x*12.9898f+y*78.233f)*43758.5453f);
                f.March(v.eye,d,scene,jit,out F3 cc,out float a);
                F3 col=bg*(1-a)+cc; if(below) col=col*(1-fa)+fc; int i=((y*views.Length*W)+vi*W+x)*3; sheet[i]=B(col.x); sheet[i+1]=B(col.y); sheet[i+2]=B(col.z);
            }});
        }
        Png(Path.Combine(dir,"canopy.png"),views.Length*W,H,sheet);
    }
    static float Frac(float v)=>v-MathF.Floor(v);
    static byte B(float v)=>(byte)Math.Clamp((int)(255*MathF.Pow(Math.Clamp(v,0,1),1/1.0f)),0,255);
    static void Png(string path,int w,int h,byte[] rgb)
    {
        using var fs=File.Create(path);
        fs.Write(new byte[]{137,80,78,71,13,10,26,10});
        var ih=new byte[13]; BE(ih,0,w); BE(ih,4,h); ih[8]=8; ih[9]=2; Chunk(fs,"IHDR",ih);
        var raw=new MemoryStream();
        for(int y=0;y<h;y++){raw.WriteByte(0);raw.Write(rgb,y*w*3,w*3);}
        var z=new MemoryStream(); using(var zs=new ZLibStream(z,CompressionLevel.Optimal,true)) raw.WriteTo(zs);
        Chunk(fs,"IDAT",z.ToArray()); Chunk(fs,"IEND",new byte[0]);
    }
    static void BE(byte[] b,int o,int v){b[o]=(byte)(v>>24);b[o+1]=(byte)(v>>16);b[o+2]=(byte)(v>>8);b[o+3]=(byte)v;}
    static void Chunk(Stream s,string type,byte[] data)
    {
        var len=new byte[4]; BE(len,0,data.Length); s.Write(len);
        var td=new byte[4+data.Length]; for(int i=0;i<4;i++) td[i]=(byte)type[i]; Array.Copy(data,0,td,4,data.Length); s.Write(td);
        uint crc=0xFFFFFFFF; foreach(byte x in td){crc^=x;for(int k=0;k<8;k++) crc=(crc&1)!=0?0xEDB88320^(crc>>1):crc>>1;}
        crc^=0xFFFFFFFF; var cb=new byte[4]; BE(cb,0,(int)crc); s.Write(cb);
    }
}
