using System;
using VFXReconfigured.Core;
// A copy of BlastCanopy.shader in C# (both passes), for tuning the Mushroom Bomb's lingering deck: keep the two the same.
sealed class CanopyField
{
    public float Rb=600000, Mid, Half, R, Opacity=1, Depth=6, Seed=3.7f, Age;
    public F3 Sun=new F3(0.4f,0.8f,0.3f).Norm, SunCol=new F3(1,0.96f,0.9f), Sky=new F3(0.45f,0.55f,0.7f);
    public F3 Tint=new F3(0.42f,0.48f,0.4f), Albedo=new F3(0.25f,0.29f,0.23f);
    public F3 BoltAt=new F3(0,-1e7f,0), BoltCol; public float BoltR=1;
    static readonly byte[] Vol=CloudNoise.Volume;
    F3 Centre=>new F3(0,-Rb,0);
    static float Sat(float x)=>Math.Clamp(x,0,1);
    static float SmoothStep(float a,float b,float x){float t=Sat((x-a)/(b-a));return t*t*(3-2*t);}
    static F3 Tex(F3 p){CloudNoise.Sample(Vol,CloudNoise.Size,p.x,p.y,p.z,out float r,out float g,out float b,out float a);return new F3(r,g,b);}
    static float TexA(F3 p){CloudNoise.Sample(Vol,CloudNoise.Size,p.x,p.y,p.z,out _,out _,out float b,out _);return b;}
    public float Alt(F3 p)=>(p-Centre).Len-Rb;
    float Along(F3 p){F3 u=(p-Centre).Norm;return MathF.Acos(Math.Clamp(u.y,-1,1))*Rb;}
    float Edge(F3 p){float big=Tex(new F3(p.x/(0.9f*R)+Seed,p.z/(0.9f*R)+0.5f*Seed,0.21f+0.1f*Seed)).x;float n=Tex(new F3(p.x/30000+Seed,p.z/30000,0.37f+0.1f*Seed)).x;return R-(Along(p)+(big-0.5f)*0.8f*R+(n-0.5f)*0.3f*R);}
    public float HazeK=1/60000f, HazeH=5600; public F3 HazeCol=new F3(0.6f,0.7f,0.85f);
    float Haze(F3 o,F3 p){float h0=MathF.Max(Alt(o),0),h1=MathF.Max(Alt(p),0),dh=h1-h0;float m=MathF.Abs(dh)>1?HazeH*(MathF.Exp(-h0/HazeH)-MathF.Exp(-h1/HazeH))/dh:MathF.Exp(-h0/HazeH);return MathF.Exp(-HazeK*(p-o).Len*m);}
    public float Cover(F3 p)=>SmoothStep(0,0.25f*R,Edge(p));
    F3 BoltLight(F3 p,float spread){F3 b=p-BoltAt;float r=BoltR*spread;return BoltCol*MathF.Exp(-F3.Dot(b,b)/(r*r));}
    // pass 0
    public F3 Under(F3 p)
    {
        if(Alt(p)>Mid+Half) return new F3(1,1,1);
        F3 oc=p-Centre; float Rm=Rb+Mid;
        float b=F3.Dot(oc,Sun), c=F3.Dot(oc,oc)-Rm*Rm, disc=b*b-c, through=1;
        if(disc>0){float t=c<0?-b+MathF.Sqrt(disc):0;F3 q=p+Sun*t;float up=F3.Dot(Sun,(q-Centre).Norm);through=MathF.Exp(-Depth*Cover(q)*Opacity*MathF.Min(1/MathF.Max(up,0.12f),4));}
        float overhead=MathF.Exp(-Depth*0.5f*Cover(p)*Opacity);
        F3 a=F3.Lerp(Tint,new F3(1,1,1),through), m=F3.Lerp(F3.Lerp(new F3(1,1,1),Tint,0.3f),new F3(1,1,1),overhead);
        return a*m+BoltLight(p,3)*(0.6f*(1-overhead));
    }
    // pass 2: the fog under it, from its underside to the ground: its colour (premultiplied) and amount.
    public float FogH=300, FogK=float.Parse(Environment.GetEnvironmentVariable("FOGK")??"0.0005"), FogAloft=0.3f;
    public F3 Fog(F3 o,F3 d,float scene,float jit,out float fog)
    {
        fog=0; float bse=MathF.Max(Mid-0.8f*Half,200);
        if(!Sphere(o,d,Centre,Rb+bse,out float t0,out float t1)) return new F3(0,0,0);
        float s0=MathF.Max(t0,0), s1=MathF.Min(MathF.Min(t1,scene),300000); if(s1<=s0) return new F3(0,0,0);
        const int N=24; float ds=(s1-s0)/N, T=1; F3 col=new F3(0,0,0);
        for(int k=0;k<N;k++)
        {
            F3 p=o+d*(s0+(k+jit)*ds); float cov=Cover(p)*Opacity; if(cov<=0.001f) continue;
            float h=MathF.Max(Alt(p),0);
            float sigma=FogK*(FogAloft+(1-FogAloft)*MathF.Exp(-h/FogH))*Sat((bse+200-h)/500)*cov;
            float ab=1-MathF.Exp(-sigma*ds);
            float up=F3.Dot(Sun,(p-Centre).Norm), through=MathF.Exp(-Depth*cov*MathF.Min(1/MathF.Max(up,0.12f),4));
            F3 c=F3.Lerp(new F3(0.44f,0.49f,0.44f),new F3(0.78f,0.8f,0.78f)*SunCol,through)+BoltLight(p,3)*0.3f;
            col=col+c*(T*ab); T*=1-ab;
        }
        fog=(1-T)*0.92f; return col*0.92f;
    }
    float Density(F3 p,float alt,out float top,out float bot)
    {
        F3 np=p*(1/7000f)+new F3(Seed,0.37f*Seed,0.71f*Seed)+new F3(Age*0.00003f,0,0);
        F3 n=Tex(np);
        float bw=Math.Clamp(0.25f*R,1500,6000), bil=Tex(p*(1/2600f)+new F3(0.53f,0.29f,0.11f)*Seed).y;
        float shape=MathF.Sqrt(Sat((Edge(p)+(bil-0.5f)*0.8f*bw)/bw));
        top=Mid+Half*shape*(0.8f+0.7f*(n.x-0.5f)); bot=Mid-Half*shape*(0.8f+1.0f*(n.y-0.5f));
        F3 B=Tex(new F3(p.x/40000+0.3f*Seed,p.z/40000+0.7f*Seed,0.61f)); top+=Half*shape*((B.x-0.5f)*1.2f+0.7f*SmoothStep(0.62f,0.95f,B.y));
        if(shape<=0) return 0;
        float v=Sat(MathF.Min(top-alt,alt-bot)/(0.3f*Half*MathF.Max(shape,0.3f))); if(v<=0) return 0;
        float cov=Cover(p);
        float nb=TexA(np*4.3f+new F3(0.31f,0.17f,0.53f));
        return v*(0.45f+0.55f*cov)*Sat(0.55f+0.9f*nb)*Opacity;
    }
    static bool Sphere(F3 o,F3 d,F3 c,float r,out float t0,out float t1){F3 oc=o-c;float b=F3.Dot(oc,d),q=F3.Dot(oc,oc)-r*r,disc=b*b-q;t0=t1=0;if(disc<=0)return false;float s=MathF.Sqrt(disc);t0=-b-s;t1=-b+s;return true;}
    // pass 1
    public void March(F3 o,F3 d,float scene,float jit,out F3 col,out float alpha)
    {
        col=new F3(0,0,0); alpha=0;
        double sag=(double)R*R/(2*Rb); float by=(float)(Mid-0.5*sag), br=(float)(Math.Sqrt((double)R*R+Math.Pow(0.5*sag+1.5*Half,2))*1.25+4000);
        if(!Sphere(o,d,new F3(0,by,0),br,out float b0,out float b1)) return;
        if(!Sphere(o,d,Centre,Rb+Mid+2.3f*Half,out float a0,out float a1)) return;
        float s0=MathF.Max(MathF.Max(b0,a0),0), s1=MathF.Min(b1,a1);
        if(Sphere(o,d,Centre,Rb+Mid-1.5f*Half,out float i0,out float i1))
        { if((o-Centre).Len<Rb+Mid-1.5f*Half) s0=MathF.Max(s0,i1); else if(i0>s0) s1=MathF.Min(s1,i0); }
        s1=MathF.Min(s1,scene); if(s1<=s0) return;
        const int N=48; float ds=(s1-s0)/N, sigma=Depth/(2*Half), phase=0.75f+0.25f*F3.Dot(d,Sun), T=1, wsum=0, asum=0;
        for(int k=0;k<N&&T>0.01f;k++)
        {
            float s=s0+(k+jit)*ds; F3 p=o+d*s; float alt=Alt(p);
            float dens=Density(p,alt,out float top,out float bot); if(dens<=0.002f) continue;
            float ab=1-MathF.Exp(-sigma*dens*ds); float lUp=F3.Dot(Sun,(p-Centre).Norm);
            float tau=Depth*Opacity*Sat((top-alt)/MathF.Max(top-bot,1))/MathF.Max(lUp,0.15f);
            float sun=(0.6f*MathF.Exp(-tau)+0.4f*MathF.Exp(-0.1f*tau))*Sat(lUp*4+0.3f);
            float amb=0.9f+0.3f*Sat((alt-bot)/MathF.Max(top-bot,1));
            F3 c=Albedo*(SunCol*(sun*phase*1.3f)+Sky*(amb*0.8f))+BoltLight(p,1)*3;
            col=col+c*(T*ab); wsum+=T*ab*s; asum+=T*ab; T*=1-ab;
        }
        if(asum>0.001f){float th=Haze(o,o+d*(wsum/asum)); col=col*th+HazeCol*((1-T)*(1-th));}
        alpha=1-T;
    }
}
