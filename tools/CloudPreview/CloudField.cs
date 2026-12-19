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
    public F3 Hot,Warm,Cool,Albedo,HaloCol,Sun=new F3(0.5f,0.8f,0.3f).Norm,SunCol=new F3(1,0.96f,0.9f),Sky=new F3(0.45f,0.55f,0.7f);
    public bool Space;

    public static CloudField From(BlastCloudPlan plan,BlastCloudState s)
    {
        var f=new CloudField{CapH=(float)s.CapHeight,CapR=(float)s.CapRadius,Roll=(float)s.Roll,StemR=(float)s.StemRadius,StemTop=(float)s.StemTop,
            StemS=(float)s.StemStrength,Ground=(float)Math.Min(s.Ground,1e7),Heat=(float)s.Heat,Glow=(float)s.Glow,Halo=(float)s.Halo,Smoke=(float)s.Smoke,
            ShellR=(float)s.ShellRadius,ShellT=(float)s.ShellThickness,ShellG=(float)s.ShellGlow,Age=(float)s.Age,Seed=plan.Seed,Space=plan.Space,
            HaloR=(float)(2.2*plan.Fireball),GlowFloor=(float)plan.GlowFloor};
        plan.Colours(out Vec3 h,out Vec3 w,out Vec3 c,out Vec3 sm,out Vec3 ha);
        f.Hot=V(h);f.Warm=V(w);f.Cool=V(c);f.Albedo=V(sm);f.HaloCol=V(ha);
        return f;
    }
    static F3 V(Vec3 v)=>new F3((float)v.X,(float)v.Y,(float)v.Z);
    static float Frac(float x)=>x-MathF.Floor(x);
    static float Sat(float x)=>Math.Clamp(x,0,1);
    static float SmoothStep(float a,float b,float x){float t=Sat((x-a)/(b-a));return t*t*(3-2*t);}
    static float Hash(F3 p){p=new F3(Frac(p.x*0.3183099f+0.1f),Frac(p.y*0.3183099f+0.1f),Frac(p.z*0.3183099f+0.1f))*17;return Frac(p.x*p.y*p.z*(p.x+p.y+p.z));}
    static float Noise(F3 p)
    {
        F3 i=new F3(MathF.Floor(p.x),MathF.Floor(p.y),MathF.Floor(p.z)),f=p-i;
        F3 u=f*f*(new F3(3,3,3)-f*2);
        float n000=Hash(i),n100=Hash(i+new F3(1,0,0)),n010=Hash(i+new F3(0,1,0)),n110=Hash(i+new F3(1,1,0));
        float n001=Hash(i+new F3(0,0,1)),n101=Hash(i+new F3(1,0,1)),n011=Hash(i+new F3(0,1,1)),n111=Hash(i+new F3(1,1,1));
        float a=n000+(n100-n000)*u.x,b=n010+(n110-n010)*u.x,c=n001+(n101-n001)*u.x,d=n011+(n111-n011)*u.x;
        float e=a+(b-a)*u.y,g=c+(d-c)*u.y;
        return e+(g-e)*u.z;
    }
    static float Fbm(F3 p,int octaves)
    {
        float s=0,a=0.5f,n=0;
        for(int k=0;k<octaves;k++){s+=a*Noise(p);n+=a;p=p*2.03f+new F3(1.7f,9.2f,3.1f);a*=0.5f;}
        return s/n;
    }
    // Density (0..1) at p (cloud frame, metres) and the fire's temperature there (0..1).
    public float Density(F3 p,int octaves,out float heat)
    {
        heat=0;
        if(Space) return 0;
        float R=MathF.Max(CapR,0.5f);
        F3 q=p-new F3(0,CapH,0);
        float rxz=MathF.Sqrt(q.x*q.x+q.z*q.z);
        float M=0.45f*R*Roll, m=R-M;
        float sq=1+0.2f*Roll;
        float dy=q.y*sq, dr=rxz-M;
        float dt=MathF.Sqrt(dr*dr+dy*dy)/m;                 // 0 on the cap's core (ring), 1 at its surface
        // (the gas rolls: up the outside, in over the top, as the cap's noise drifts round its ring)
        F3 np=p*(2.4f/R)+new F3(Seed,Seed*0.37f,Seed*0.71f)+new F3(0,-0.25f*Age*Sat(Roll+0.2f)/MathF.Max(1,R/200),0);
        float n=Fbm(np,octaves);
        float cap=Sat((1-dt)*2.6f+(n-0.5f)*(2.4f+1.2f*Sat(q.y/R)));   // (lumpier on top)
        float d=cap;
        heat=Heat*(0.55f+0.45f*Sat(1.2f-dt))*(0.8f+0.4f*n);   // (hot right through while young; the core keeps it longest)
        heat=MathF.Max(heat,Heat*Heat);
        if(StemS>0.001f&&p.y<StemTop&&p.y>-Ground)
        {
            float above=p.y+Ground;
            float rs=StemR*(1+1.6f*MathF.Exp(-above/(0.35f*R)));
            float ns=Fbm(np*1.3f+new F3(4.1f,0,2.3f),octaves);
            float stem=Sat((1-rxz/rs)*2.2f+(ns-0.5f)*2.2f)*StemS*SmoothStep(StemTop,StemTop-0.4f*R,p.y);
            d=MathF.Max(d,stem*0.85f);
        }
        return d*Smoke;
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
        float R=MathF.Max(CapR,0.5f), sigma=6/R, ds=(s1-s0)/steps;
        float a=0.3f*R;
        float phase=0.55f+0.45f*F3.Dot(d,Sun);
        for(int k=0;k<steps&&T>0.01f;k++)
        {
            F3 p=o+d*(s0+(k+jitter)*ds);
            col=col+FreeLight(p)*(T*ds);
            float dens=Density(p,3,out float heat);
            if(dens<=0.002f) continue;
            float ab=1-MathF.Exp(-sigma*dens*ds);
            float l1=Density(p+Sun*a,2,out _),l2=Density(p+Sun*(2*a),2,out _);
            float lit=MathF.Exp(-sigma*(l1+l2)*a*1.2f);
            float up=Sat(0.5f+0.5f*(p.y-CapH)/R);
            F3 scatter=Albedo*(SunCol*(lit*phase*1.1f)+Sky*(0.5f+0.3f*up));
            float core=Sat(1-dens*0.2f)*Sat(1.3f-(p-new F3(0,CapH,0)).Len/R);
            F3 fire=FireColour(heat)*(Glow*(GlowFloor*core+2.8f*heat*heat));
            col=col+(scatter+fire)*(T*ab);
            T*=1-ab;
        }
        alpha=1-T;
    }
}
