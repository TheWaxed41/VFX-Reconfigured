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
        // (1.2.3) The atmosphere it went off in (left at these, none of it counts: a uniform deep atmosphere).
        public double Altitude;            // the burst's altitude above sea level (m)
        public double ScaleHeight=1e9;     // how far up the air thins by e, near the burst (m)
        public double Tropopause=1e9;      // above sea level (m): where the air stops cooling with height and a rising cloud stalls
        public double AirTop=1e9;          // the top of the atmosphere above sea level (m)
        public double Ceiling=1e9;         // (1.3.1) above sea level (m): the cap's middle stops here (the Mushroom Bomb's, at the weather's cloud deck)
        public double LingerSeconds;       // (1.3.4) the cloud stays this long (s), its fire out and its smoke hanging on (the Mushroom Bomb's: a day)
        bool Round { get { return Look==CloudLook.Mushroom; } }   // (1.3.1: the Mushroom Bomb's cap rounder, on a thicker stem)

        public bool Space { get { return Air<0.03; } }
        double Kt { get { return Numbers.Clamp(Kilotons,1e-7,1e6); } }
        public double Fireball { get { return Numbers.Clamp(61*Math.Pow(Kt,0.4),4,6000)*(1+0.5*(1-Numbers.Clamp(Air,0,1))); } }
        public double GrowSeconds { get { return Numbers.Clamp(0.12*Math.Pow(Kt,0.2),0.04,0.8); } }
        public double CoolSeconds { get { return Math.Min(0.8+1.2*Math.Pow(Kt,0.2),15); } }
        // How high the cloud would climb in an atmosphere without a tropopause (above the burst).
        public double FreeTop { get { return Math.Max(3*Fireball,Math.Min(3000*Math.Pow(Kt,0.25),40000)*Numbers.Clamp(1.2*Air,0.2,1)); } }
        // (1.2.3) The tropopause: above it the air is stable, and a rising cloud loses its buoyancy. The part of the climb
        // that would have been above it is cut to 40% (a big cloud punches partway into the stratosphere), and the cloud
        // can't climb past most of the atmosphere.
        public double Top
        {
            get
            {
                double from=Math.Max(Tropopause,Altitude), free=Altitude+FreeTop;
                double top=free>from?from+0.4*(free-from):free;
                top=Math.Min(top,Altitude+Math.Max(0.85*AirTop-Altitude,0));
                if(Ceiling<1e8) top=Math.Min(top,Math.Max(Ceiling,Altitude));
                return Math.Max(3*Fireball,top-Altitude);
            }
        }
        // How much of the climb was stopped by the stable air above the tropopause (0..1): that much of the cap spreads
        // out sideways into a flattened anvil.
        public double Pancake
        {
            get
            {
                double from=Math.Max(Tropopause,Altitude), free=Altitude+FreeTop;
                if(Ceiling<1e8&&free>Ceiling) return 1;
                return free>from?Numbers.Clamp((free-from)/FreeTop*1.6,0,1):0;
            }
        }
        // Thin air makes a thin cloud: less of it to carry the dust and condensed water.
        public double Thickness { get { return Numbers.Clamp(1.2*Math.Sqrt(Numbers.Clamp(Air,0,1)),0.25,1); } }
        // (1.2.2) The rise's time scale: the cloud reaches 60% of its top at 2x, 90% at 4x (a game's half-minute for a big
        // one, not the real ten minutes, so the mushroom forms while it's watched).
        public double RiseSeconds { get { return Numbers.Clamp(5*Math.Pow(Kt,0.1),4,24); } }
        public double CapFinal { get { return Math.Max(1.4*Fireball,0.3*Top)*(1+(Round?0.25:0.6)*Pancake); } }
        // (1.3: the Mushroom Bomb's cloud lingers twice as long, its fire still burning in it)
        // (1.3.4: that is its active life, fire and shock and dust; with LingerSeconds its smoke hangs on to Life)
        public double ActiveLife { get { return Space?4.5:Look==CloudLook.Mushroom?Numbers.Clamp(16*RiseSeconds,60,400):Numbers.Clamp(8*RiseSeconds,30,240); } }
        public double Life { get { return Space?ActiveLife:Math.Max(ActiveLife,LingerSeconds); } }
        bool Lingers { get { return LingerSeconds>ActiveLife&&!Space; } }
        // (1.3) The Mushroom Bomb's fire lingers in its stem and the cap's core, pulsing, until the cloud starts to go.
        public double LingerFire(double age)
        {
            if(Look!=CloudLook.Mushroom||Space) return 0;
            return Smooth(0.5*CoolSeconds,2*CoolSeconds,age)*(1-Smooth(0.55*ActiveLife,0.9*ActiveLife,age));
        }
        // The shock's time scale: the condensation dome round the fireball and the dust it throws off the ground.
        public double ShockSeconds { get { return Numbers.Clamp(0.6*Math.Pow(Kt,0.15),0.4,5); } }
        // How much of a stem it draws up: a burst within about three fireballs of the ground.
        public double StemShare { get { return Numbers.Clamp(1.3-Height/(3*Fireball),0,1); } }

        public BlastCloudState At(double age)
        {
            var s=new BlastCloudState { Age=age, Squash=1 };
            if(age<0||age>=Life) return s;
            s.Visible=true;
            double rf=Fireball, grow=GrowSeconds;
            double formed=1-Math.Exp(-age/grow);
            s.Flash=Math.Exp(-age/0.12);
            // The screen's white-out and the glare round the burst (drawn over everything, on the near camera).
            s.Wash=Math.Exp(-age/0.35);
            s.Glare=Math.Exp(-age/(3*grow+0.6));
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
                s.Wash*=0.5;
                s.BoundCentre=0; s.BoundRadius=Math.Max(s.ShellRadius+s.ShellThickness,s.CapRadius)*1.1+1;
                return s;
            }
            double after=Math.Max(0,age-2*grow), x=after/RiseSeconds;
            double risen=1-(1+x)*Math.Exp(-x);                 // (starts still, rises fastest at 1x, slows near the top)
            s.CapHeight=Top*risen;
            s.CapRadius=rf*formed+(CapFinal-rf)*Math.Min(1,1.15*risen);
            s.Roll=Smooth(0.25,1.5,x)*(Round?0.5:1);
            // (1.2.3) stalled under the tropopause: the cap flattens and keeps spreading out sideways
            double pan=Pancake;
            double spread=Round?0:0.5;   // (the Mushroom Bomb's spreads into its lingering deck instead)
            s.CapRadius*=1+spread*pan*Smooth(2.5,7,x);
            s.Squash=(1+0.2*s.Roll)*(1+(Round?0.3:1.8)*pan*Smooth(1.2,4,x));
            double ground=Height<1e8?Height:1e9;
            s.Ground=ground;
            s.StemStrength=StemShare*Smooth(0.35,1.8,x);
            if(Lingers) s.StemStrength*=1-0.45*Smooth(ActiveLife,0.5*Life,age);   // (1.3.4: the stem thinning over the hours)
            s.StemRadius=(Round?0.48:0.3)*s.CapRadius/((1+(Round?0.25:0.6)*pan)*(1+spread*pan*Smooth(2.5,7,x)));   // (the stem doesn't spread with the anvil)
            s.StemTop=s.CapHeight;   // (fading out over the half radius below: into the cap's underside)
            s.Heat=Math.Exp(-age/CoolSeconds);
            s.Glow=Look==CloudLook.Mushroom?Math.Max(s.Heat,0.6*Math.Exp(-age/(4*CoolSeconds))):Math.Max(s.Heat,0.3*Math.Exp(-age/(5*CoolSeconds)));
            s.Halo=Look==CloudLook.Antimatter?Math.Exp(-age/0.6)*Numbers.Clamp(Air,0,1):0;
            s.Smoke=Lingers
                ?(1-0.25*Smooth(ActiveLife,ActiveLife+3600,age))*(1-Smooth(0.8*Life,Life,age))*Thickness   // (1.3.4: hanging on, thinning a little, gone over the last fifth)
                :(1-Smooth(0.7*Life,Life,age))*Thickness;
            s.Linger=LingerFire(age);
            // The shock: a thin white condensation dome racing out from the fireball and gone in a few seconds; near the
            // ground, a ring of dust thrown up and rolling outward (the base surge), settling over the cloud's life.
            double ts=ShockSeconds;
            s.ShockRadius=rf*(1.05+5*(1-Math.Exp(-age/(2.5*ts))));
            s.ShockStrength=Numbers.Clamp(Air,0,1)*Smooth(0,0.15*ts,age)*Math.Exp(-age/(1.2*ts));
            // (1.2.3) the shock runs faster into the thinner air above: the dome stretches upward
            s.ShockStretch=Numbers.Clamp(s.ShockRadius/(2*ScaleHeight),0,1.5);
            double nearGround=Numbers.Clamp(1.5-Height/(2*rf),0,1);
            s.SurgeRadius=rf*(0.9+3.4*(1-Math.Exp(-age/(3*ts))));
            s.SurgeHeight=0.05*rf+0.07*s.SurgeRadius;
            s.SurgeStrength=nearGround*Smooth(0,0.6*ts,age)*(1-Smooth(0.45*ActiveLife,ActiveLife,age));
            double bottom=s.StemStrength>0.01?-Math.Min(ground,s.CapHeight+s.CapRadius):s.CapHeight-1.2*s.CapRadius;
            double top=s.CapHeight+1.1*s.CapRadius;
            double side=1.4*s.CapRadius;
            if(s.Halo>0.01) { bottom=Math.Min(bottom,-2.3*rf*formed); top=Math.Max(top,2.3*rf*formed); side=Math.Max(side,2.3*rf*formed); }
            if(s.ShockStrength>0.01) { double r=1.15*s.ShockRadius*(1+s.ShockStretch); bottom=Math.Min(bottom,-Math.Min(r,ground)); top=Math.Max(top,r); side=Math.Max(side,r); }
            if(s.SurgeStrength>0.01) { bottom=Math.Min(bottom,-ground); top=Math.Max(top,-ground+1.5*s.SurgeHeight); side=Math.Max(side,1.3*s.SurgeRadius); }
            s.BoundCentre=0.5*(bottom+top);
            double half=0.5*(top-bottom);
            s.BoundRadius=Math.Sqrt(half*half+side*side)*1.02+1;
            return s;
        }
        static double Smooth(double a,double b,double x) { double t=Numbers.Clamp((x-a)/(b-a),0,1); return t*t*(3-2*t); }

        // The look's colours: fire from hot to cool, the smoke's albedo, the ionised air's halo.
        // The fire's light that stays in the cooled cloud (the Mushroom Bomb's green glows on; antimatter's faintly).
        public double GlowFloor { get { return Look==CloudLook.Mushroom?0.4:0.12; } }   // (1.3: 0.4 for the mushroom, its lingering fire glowing on in it)
        public void Colours(out Vec3 hot,out Vec3 warm,out Vec3 cool,out Vec3 smoke,out Vec3 halo)
        {
            if(Look==CloudLook.Mushroom)
            {
                hot=new Vec3(0.92,1,0.82); warm=new Vec3(0.35,1,0.25); cool=new Vec3(0.08,0.42,0.06);
                smoke=new Vec3(0.2,0.32,0.16); halo=new Vec3(0.4,1,0.35);
            }
            else
            {
                // (1.2.2: the cooled cloud pale, not violet: violet only in the fire's glow)
                hot=new Vec3(1,0.97,1); warm=new Vec3(0.85,0.72,1); cool=new Vec3(0.5,0.32,0.85);
                smoke=new Vec3(0.9,0.89,0.92); halo=new Vec3(0.55,0.5,1);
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
        public double Wash, Glare;                         // 1.2.2: the flash's white-out of the screen and glare round the burst
        public double ShockRadius, ShockStrength;          // the condensation dome
        public double ShockStretch;                        // 1.2.3: how much farther it reaches straight up (0..1.5: x(1+this))
        public double Squash;                              // 1.2.3: the cap's height squeezed by this (stalled under the tropopause)
        public double Linger;                              // 1.3: the Mushroom Bomb's lingering fire (0..1)
        public double SurgeRadius, SurgeHeight, SurgeStrength;   // the dust ring along the ground
        public double BoundCentre, BoundRadius;            // a sphere round it all (centre on the axis)
    }
}
