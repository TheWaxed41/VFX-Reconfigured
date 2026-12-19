using System;
using VFXReconfigured.Core;
// A line-for-line copy of BlastCloud.shader's field (density, heat, light) in C#: keep the two the same.
struct F3
{
    public float x,y,z;
    public F3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
    public static F3 operator+(F3 a,F3 b)=>new F3(a.x+b.x,a.y+b.y,a.z+b.z);
    public static F3 operator-(F3 a,F3 b)=>new F3(a.x-b.x,a.y-b.y,a.z-b.z);
    public static F3 operator*(F3 a,float b)=>new F3(a.x*b,a.y*b,a.z*b);
    public static F3 operator*(F3 a,F3 b)=>new F3(a.x*b.x,a.y*b.y,a.z*b.z);
    public static float Dot(F3 a,F3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
    public float Len=>MathF.Sqrt(Dot(this,this));
    public F3 Norm=>this*(1/MathF.Max(Len,1e-6f));
    public static F3 Lerp(F3 a,F3 b,float t)=>a+(b-a)*t;
}
sealed class CloudField
{
    // The shader's uniforms (BlastClouds.cs sets them from BlastCloudState).
    public float GlowFloor,CapH,CapR,Roll,StemR,StemTop,StemS,Ground,Heat,Glow,Halo,Smoke,ShellR,ShellT,ShellG,Age,Seed,HaloR;
    public float ShockR,ShockS,SurgeR,SurgeH,SurgeS,Squash,Stretch,Alt,Hs,Linger;
    public F3 BoltAt,BoltCol; public float BoltR=1;
    public F3 Hot,Warm,Cool,Albedo,HaloCol,Sun=new F3(0.5f,0.8f,0.3f).Norm,SunCol=new F3(1,0.96f,0.9f),Sky=new F3(0.45f,0.55f,0.7f);
    public static readonly F3 DustCol=new F3(0.62f,0.56f,0.48f);
    public bool Space;
    static readonly byte[] Vol=CloudNoise.Volume;

    public static CloudField From(BlastCloudPlan plan,BlastCloudState s)
    {
        var f=new CloudField{CapH=(float)s.CapHeight,CapR=(float)s.CapRadius,Roll=(float)s.Roll,StemR=(float)s.StemRadius,StemTop=(float)s.StemTop,
            StemS=(float)s.StemStrength,Ground=(float)Math.Min(s.Ground,1e7),Heat=(float)s.Heat,Glow=(float)s.Glow,Halo=(float)s.Halo,Smoke=(float)s.Smoke,
            ShellR=(float)s.ShellRadius,ShellT=(float)s.ShellThickness,ShellG=(float)s.ShellGlow,Age=(float)s.Age,Seed=plan.Seed,Space=plan.Space,
            HaloR=(float)(2.2*plan.Fireball),GlowFloor=(float)plan.GlowFloor,
            ShockR=(float)s.ShockRadius,ShockS=(float)s.ShockStrength,SurgeR=(float)s.SurgeRadius,SurgeH=(float)s.SurgeHeight,SurgeS=(float)s.SurgeStrength,
            Squash=(float)s.Squash,Stretch=(float)s.ShockStretch,Alt=(float)plan.Altitude,Hs=(float)Math.Min(plan.ScaleHeight,1e7),Linger=(float)s.Linger};
        plan.Colours(out Vec3 h,out Vec3 w,out Vec3 c,out Vec3 sm,out Vec3 ha);
        f.Hot=V(h);f.Warm=V(w);f.Cool=V(c);f.Albedo=V(sm);f.HaloCol=V(ha);
        return f;
    }
    static F3 V(Vec3 v)=>new F3((float)v.X,(float)v.Y,(float)v.Z);
    static float Sat(float x)=>Math.Clamp(x,0,1);
    static float SmoothStep(float a,float b,float x){float t=Sat((x-a)/(b-a));return t*t*(3-2*t);}
    static void Tex(F3 p,out float r,out float g,out float b,out float a)=>CloudNoise.Sample(Vol,CloudNoise.Size,p.x,p.y,p.z,out r,out g,out b,out a);
    // Density (0..1) at p (cloud frame, metres), the fire's temperature there (0..1) and how much of it is dust (0..1).
    public float Density(F3 p,bool detail,out float heat,out float dust,out float flame)
    {
        heat=0; dust=0; flame=0;
        if(Space) return 0;
        float R=MathF.Max(CapR,0.5f);
        F3 q=p-new F3(0,CapH,0);
        float rxz=MathF.Sqrt(q.x*q.x+q.z*q.z);
        // The cap: a ball that flattens and rolls into a thick ring (its gas up the outside, in over the top).
        float M=0.42f*R*Roll, m=R-M;
        float dy=q.y*Squash*(q.y<0?1+0.35f*Roll:1), dr=rxz-M;
        float dt=MathF.Sqrt(dr*dr+dy*dy)/m;                 // 0 on the cap's core (ring), 1 at its surface
        F3 np=p*(1/(1.6f*R))+new F3(Seed,Seed*0.37f,Seed*0.71f)+new F3(0,-0.04f*Age*Sat(Roll+0.2f)/MathF.Max(1,R/300),0);
        Tex(np,out float nr,out float ng,out _,out _);
        float pw=0.55f*nr+0.45f*ng;                          // (large lumps and billows)
        float d=Sat((1-dt)*2.4f+(pw-0.5f)*(2.4f+1.4f*Sat(q.y/R)));   // (lumpier on top)
        heat=Heat*(0.55f+0.45f*Sat(1.2f-dt))*(0.8f+0.4f*pw);   // (hot right through while young; the core keeps it longest)
        heat=MathF.Max(heat,Heat*Heat)*(d>0?1:0);
        float above=p.y+Ground;
        if(StemS>0.001f&&p.y<StemTop&&above>0)
        {
            float rs=StemR*(1+1.4f*MathF.Exp(-above/(0.3f*R)));
            float stem=Sat((1-rxz/rs)*2.2f+(pw-0.5f)*2.4f)*StemS*SmoothStep(StemTop,StemTop-0.5f*R,p.y);
            d=MathF.Max(d,stem*0.9f);
        }
        // (1.3) The Mushroom Bomb's lingering fire: in the stem's core and the cap's, in billowing tongues, pulsing in
        // waves that run up the stem.
        if(Linger>0.001f)
        {
            float pulse=0.65f+0.35f*MathF.Sin(Age*2.2f-p.y/R*4+Seed*3);
            float capF=Sat((0.65f-dt)*2.2f+(pw-0.5f)*3f);
            float stemF=0;
            if(StemS>0.001f&&p.y<StemTop&&above>0)
            {
                float rs=StemR*(1+1.4f*MathF.Exp(-above/(0.3f*R)));
                stemF=Sat((1-rxz/(0.7f*rs))*1.8f+(ng-0.5f)*2.5f)*StemS;
            }
            flame=Linger*pulse*MathF.Max(capF,stemF);
        }
        d*=Smoke;
        // The dust thrown up and rolling out along the ground.
        if(SurgeS>0.001f&&above>-1&&above<1.8f*SurgeH)
        {
            float rp=MathF.Sqrt(p.x*p.x+p.z*p.z);
            float a=(rp-0.6f*SurgeR)/(0.45f*SurgeR), b=above/SurgeH;
            float surge=Sat((1-(a*a+b*b))*1.6f+(pw-0.5f)*3f)*SurgeS*0.55f;
            if(surge>d) { dust=1; d=surge; flame=0; }
        }
        if(detail&&d>0.001f&&d<1)
        {
            // (fine billows eat into the edges: cauliflower)
            Tex(np*3.1f+new F3(0.31f,0.17f,0.53f),out _,out _,out float nb,out _);
            Tex(np*7.3f+new F3(0.71f,0.43f,0.29f),out _,out _,out _,out float na);
            float det=0.65f*nb+0.35f*na;
            d=Sat(d*(1.35f-0.9f*(1-det))-0.12f*(1-det));
        }
        // The condensation dome: a thin, frayed white shell racing out, reaching farther up into the thinner air, and
        // only where there's moisture to condense (thinning out with height).
        if(ShockS>0.001f&&above>0)
        {
            float r=p.Len, up=p.y/MathF.Max(r,1e-3f);
            float rs=ShockR*(1+Stretch*MathF.Max(up,0)-0.15f*Stretch*MathF.Max(-up,0));
            float x=(r-rs)/(0.06f*rs);
            float wet=MathF.Exp(-MathF.Max(Alt+p.y,0)/(2*Hs));
            float dome=Sat((1-x*x)*1.2f+(pw-0.5f)*2.5f)*ShockS*0.45f*wet;
            if(dome>d) { dust=0; heat=0; flame=0; d=dome; }
        }
        return d;
    }
    // Light added along the ray without density (the ionised air's halo; in space the plasma shell and its core).
    public F3 FreeLight(F3 p)
    {
        float r=p.Len;
        if(Space)
        {
            float x=(r-ShellR)/MathF.Max(ShellT,0.5f);
            float shell=ShellG*MathF.Exp(-x*x);
            float core=Heat*MathF.Exp(-r*r/(CapR*CapR));
            return (F3.Lerp(Warm,Hot,ShellG)*shell+Hot*core*2)*(1/MathF.Max(CapR,1));
        }
        if(Halo<=0.001f) return new F3(0,0,0);
        float h=r/MathF.Max(HaloR,1);
        return HaloCol*(Halo*0.6f*MathF.Exp(-h*h*2.5f)/MathF.Max(HaloR,1));
    }
    public F3 FireColour(float t)
    {
        return t>0.5f?F3.Lerp(Warm,Hot,(t-0.5f)*2):F3.Lerp(Cool,Warm,t*2);
    }
    // March a ray (cloud frame) from s0 to s1: premultiplied colour and coverage.
    public void March(F3 o,F3 d,float s0,float s1,int steps,float jitter,out F3 col,out float alpha)
    {
        col=new F3(0,0,0); float T=1;
        float R=MathF.Max(CapR,0.5f), sigma=7/R, ds=(s1-s0)/steps;
        float a=0.25f*R;
        float phase=0.55f+0.45f*F3.Dot(d,Sun);
        for(int k=0;k<steps&&T>0.01f;k++)
        {
            F3 p=o+d*(s0+(k+jitter)*ds);
            col=col+FreeLight(p)*(T*ds);
            float dens=Density(p,true,out float heat,out float dust,out float flame);
            if(dens<=0.002f) continue;
            float ab=1-MathF.Exp(-sigma*dens*ds);
            float l1=Density(p+Sun*a,false,out _,out _,out _),l2=Density(p+Sun*(2.5f*a),false,out _,out _,out _);
            float lit=MathF.Exp(-sigma*(l1*a+l2*1.5f*a)*1.1f);
            float up=Sat(0.5f+0.5f*(p.y-CapH)/R);
            F3 alb=F3.Lerp(Albedo,DustCol,dust);
            F3 scatter=alb*(SunCol*(lit*phase*1.15f)+Sky*(0.45f+0.35f*up));
            float core=Sat(1-dens*0.2f)*Sat(1.3f-(p-new F3(0,CapH,0)).Len/R);
            F3 fire=FireColour(heat)*(Glow*(GlowFloor*core+3.5f*heat*heat));
            F3 lick=FireColour(0.4f+0.5f*flame)*(2.4f*flame*flame+0.3f*flame);
            F3 bolt=BoltCol*(4*MathF.Exp(-F3.Dot(p-BoltAt,p-BoltAt)/(BoltR*BoltR)));   // (lightning lighting it from inside)
            col=col+(scatter+fire+lick+bolt)*(T*ab);
            T*=1-ab;
        }
        alpha=1-T;
    }
}
