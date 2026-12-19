using System;
namespace VFXReconfigured.Core
{
    // VFX Reconfigured 1.2: its own explosion for the "antimatter" and "mushroom" looks (Far Future Weaponry's antimatter
    // weapons and Mushroom Bomb), in place of Volumetric Explosion FX's recoloured one. This is the explosion's shape over
    // time; BlastCloud.shader draws it (ray-marched: a fireball that grows, rises and rolls into a mushroom cap on a stem)
    // and tools/CloudPreview renders the same field on the CPU (CloudField) for tuning.
    //
    // Grounded in the physics of an air burst of a given energy (kilotons):
    //  - the fireball grows to about 61 m x kt^0.4 (as VEFX's) in a fraction of a second and glows white-hot, cooling
    //    over a few seconds (an antimatter burst's gamma rays heat the air: a clean, almost smokeless white-violet
    //    fireball, with a short violet glow of ionised air round it);
    //  - it rises as a thermal at tens of metres a second, to about 3 km x kt^0.25 (at most 40 km), widening, and rolls
    //    into a torus (the cap); a burst near the ground draws up a stem;
    //  - in space (no air) there is no fireball: a flash and a glowing shell of plasma that expands and fades.
    public enum CloudLook { Antimatter, Mushroom }

    public sealed class BlastCloudPlan
    {
        public CloudLook Look;
        public double Kilotons;     // the burst's energy
        public double Air;          // 0..1 (1 - exp(-density/0.35))
        public double Height=1e9;   // the burst's height above the ground (m; large: no ground below)
        public float Seed;

        public bool Space { get { return Air<0.03; } }
        double Kt { get { return Numbers.Clamp(Kilotons,1e-7,1e5); } }
        public double Fireball { get { return Numbers.Clamp(61*Math.Pow(Kt,0.4),4,3000)*(1+0.5*(1-Numbers.Clamp(Air,0,1))); } }
        public double GrowSeconds { get { return Numbers.Clamp(0.12*Math.Pow(Kt,0.2),0.04,0.8); } }
        public double CoolSeconds { get { return 0.8+1.2*Math.Pow(Kt,0.2); } }
        public double Top { get { return Math.Max(3*Fireball,Math.Min(3000*Math.Pow(Kt,0.25),40000)*Numbers.Clamp(1.2*Air,0.2,1)); } }
        public double RiseSpeed { get { return Numbers.Clamp(60*Math.Pow(Kt,0.15),20,250); } }   // (faster than life: a game's minute, not ten)
        public double RiseSeconds { get { return Top/RiseSpeed; } }
        public double CapFinal { get { return Math.Max(1.4*Fireball,0.3*Top); } }
        public double Life { get { return Space?4.5:Numbers.Clamp(4*RiseSeconds,30,240); } }
        // How much of a stem it draws up: a burst within about three fireballs of the ground.
        public double StemShare { get { return Numbers.Clamp(1.3-Height/(3*Fireball),0,1); } }

        public BlastCloudState At(double age)
        {
            var s=new BlastCloudState { Age=age };
            if(age<0||age>=Life) return s;
            s.Visible=true;
            double rf=Fireball, grow=GrowSeconds;
            double formed=1-Math.Exp(-age/grow);
            s.Flash=Math.Exp(-age/0.12);
            if(Space)
            {
                // A glowing plasma shell out to four fireball radii, fading; a hot core that dies within a second.
                s.ShellRadius=4*rf*(1-Math.Exp(-age/0.6));
                s.ShellThickness=0.15*Math.Max(s.ShellRadius,1);
                s.ShellGlow=Math.Exp(-age/0.9);
                s.CapRadius=Math.Max(0.5*rf*formed,0.5);
                s.Heat=Math.Exp(-age/0.3);
                s.Glow=s.Heat;
                s.Smoke=0;
                s.BoundCentre=0; s.BoundRadius=Math.Max(s.ShellRadius+s.ShellThickness,s.CapRadius)*1.1+1;
                return s;
            }
            double after=Math.Max(0,age-2*grow), rise=RiseSeconds;
            double risen=1-Math.Exp(-after/rise);
            s.CapHeight=Top*risen;
            s.CapRadius=rf*formed+(CapFinal-rf)*risen;
            s.Roll=Smooth(0,1,after/(0.18*rise));
            double ground=Height<1e8?Height:1e9;
            s.Ground=ground;
            s.StemStrength=StemShare*Smooth(0.05,0.6,after/rise);
            s.StemRadius=0.22*s.CapRadius;
            s.StemTop=s.CapHeight-0.3*s.CapRadius;
            s.Heat=Math.Exp(-age/CoolSeconds);
            s.Glow=Look==CloudLook.Mushroom?Math.Max(s.Heat,0.55*Math.Exp(-age/(6*CoolSeconds))):Math.Max(s.Heat,0.3*Math.Exp(-age/(5*CoolSeconds)));
            s.Halo=Look==CloudLook.Antimatter?Math.Exp(-age/0.6)*Numbers.Clamp(Air,0,1):0;
            s.Smoke=1-Smooth(0.7*Life,Life,age);
            double bottom=s.StemStrength>0.01?-Math.Min(ground,s.CapHeight+s.CapRadius):s.CapHeight-1.2*s.CapRadius;
            double top=s.CapHeight+1.1*s.CapRadius;
            if(s.Halo>0.01) { bottom=Math.Min(bottom,-2.3*rf*formed); top=Math.Max(top,2.3*rf*formed); }
            s.BoundCentre=0.5*(bottom+top);
            s.BoundRadius=Math.Max(0.5*(top-bottom),1.4*s.CapRadius)*1.05+1;
            return s;
        }
        static double Smooth(double a,double b,double x) { double t=Numbers.Clamp((x-a)/(b-a),0,1); return t*t*(3-2*t); }

        // The look's colours: fire from hot to cool, the smoke's albedo, the ionised air's halo.
        // The fire's light that stays in the cooled cloud (the Mushroom Bomb's green glows on; antimatter's faintly).
        public double GlowFloor { get { return Look==CloudLook.Mushroom?1.0:0.12; } }
        public void Colours(out Vec3 hot,out Vec3 warm,out Vec3 cool,out Vec3 smoke,out Vec3 halo)
        {
            if(Look==CloudLook.Mushroom)
            {
                hot=new Vec3(0.92,1,0.82); warm=new Vec3(0.35,1,0.25); cool=new Vec3(0.08,0.42,0.06);
                smoke=new Vec3(0.16,0.3,0.12); halo=new Vec3(0.4,1,0.35);
            }
            else
            {
                hot=new Vec3(1,0.96,1); warm=new Vec3(0.8,0.6,1); cool=new Vec3(0.45,0.25,0.8);
                smoke=new Vec3(0.86,0.85,0.9); halo=new Vec3(0.55,0.5,1);
            }
        }
    }

    // The cloud at one moment, in its own frame: the burst point at the origin, +Y up (the local vertical), metres.
    public struct BlastCloudState
    {
        public bool Visible;
        public double Age, Flash;
        public double CapHeight, CapRadius, Roll;          // the fireball/cap: its centre's height, outer radius, 0 sphere..1 torus
        public double StemRadius, StemTop, StemStrength;   // the stem from the ground up to under the cap
        public double Ground;                              // the ground's depth below the burst (m)
        public double Heat, Glow, Halo, Smoke;             // 0..1: the fire's temperature, its light, the ionised air, the smoke left
        public double ShellRadius, ShellThickness, ShellGlow;   // in space
        public double BoundCentre, BoundRadius;            // a sphere round it all (centre on the axis)
    }
}
