using System;
namespace VFXReconfigured.Core
{
    // VFX Reconfigured 1.0 (an addon to Volumetric Explosion FX): what it draws for one event, on top of the explosion VEFX
    // (or BDArmory) draws itself: the glows of exotic fuels and Graviolium's gravitational lens, a battery's arc flash,
    // and the sparks of venting battery cells and burning lithium with their sound. Never a fireball, smoke or debris.
    public sealed class ExtrasPlan
    {
        public ExoticKind Exotic; public double Units, Kg;
        public bool Battery;        // a battery's arc flash (with its venting sparks)
        public bool PinkFlash;      // the "antimatter" weapon look's pink flash
        public SparkSpec Sparks;    // venting cells, burning lithium (null: none)
        public double Fireball;     // the explosion's fireball radius (m): the glows are sized by it
        public double Air;          // 0..1: how much air (1 - exp(-density/0.35), as VEFX's AtmosphereBlend)
        public bool Active { get { return Exotic!=ExoticKind.None||Battery||Sparks!=null; } }
    }

    public static class Extras
    {
        // The fireball radius VEFX 1.1 draws for a charge (VolumeEvolution.FireballRadius, modern look): nuclear 61 m x
        // kt^0.4; conventional 4.2 m x TNT(kg)^0.38 times the kind's own fire; nothing for a charge with less than ~3 kg
        // of burning mass.
        public static double WarheadFireball(WarheadInfo w,double burnableKg)
        {
            double tnt=Numbers.Clamp(w.TntKg,0.01,1e11);
            if(w.Kind==WarheadKind.Nuke) return Numbers.Clamp(61*Math.Pow(tnt/1e6,0.4),30,3000);
            if(0.3*Numbers.Clamp(burnableKg,0,1e7)<1) return 0;
            double kind=Math.Pow(Numbers.Clamp(burnableKg/(7*tnt),0.3,6),1.0/3);
            return Numbers.Clamp(4.2*Math.Pow(tnt,0.38)*kind,1.5,400);
        }
        // How much of a charge burns (Warhead.Apply in VEFX 1.1): TNT kg times the kind's fire.
        public static double Burnable(WarheadInfo w)
        {
            double tnt=Numbers.Clamp(w.TntKg,0.01,1e11), burn;
            switch(w.Kind)
            {
                case WarheadKind.Shell: burn=6; break;
                case WarheadKind.HighExplosive: burn=7; break;
                case WarheadKind.Bomb: burn=8; break;
                case WarheadKind.ContinuousRod: burn=5; break;
                case WarheadKind.Thermobaric: burn=30; break;
                case WarheadKind.Incendiary: burn=12; break;
                case WarheadKind.Nuke: burn=1e7; break;
                case WarheadKind.Emp: burn=tnt>=0.5?5:0; break;
                default: burn=0; break;
            }
            return Math.Min(tnt*burn,1e7);
        }
        // A fuel fireball (2.9 m x burnt mass^(1/3), a third of the mass taking part), as VEFX sizes a burning part.
        public static double FuelFireball(double burnableKg)
        {
            double m=0.3*Numbers.Clamp(burnableKg,0,1e7);
            return m<1?0:Numbers.Clamp(2.9*Math.Pow(m,1.0/3),1,400);
        }

        // A destroyed part: its exotic fuel (the most violent one decides) or, without one, a battery's arc and venting
        // cells. Null: nothing to add.
        public static ExtrasPlan ForPart(PartSnapshot p,ResourceClassifier classifier,bool exoticFuels,bool batteries)
        {
            if(p==null) return null;
            double air=p.Environment!=null?Numbers.Clamp(p.Environment.AtmosphereBlend,0,1):0;
            var plan=new ExtrasPlan { Air=air };
            ExoticInfo exotic=exoticFuels?Exotic.Of(p):default(ExoticInfo);
            switch(exotic.Kind)
            {
                case ExoticKind.Antimatter:
                {
                    WarheadInfo w=Exotic.AntimatterWarhead(exotic.Units);
                    // (a tank's antimatter burns no fuel of its own beyond its charge: VFX Reconfigured 0.x capped it at 1.5 x TNT)
                    plan.Fireball=WarheadFireball(w,Math.Min(Burnable(w),Exotic.AntimatterTntKg(exotic.Units)*1.5));
                    break;
                }
                case ExoticKind.PulseUnits: plan.Fireball=WarheadFireball(Exotic.PulseWarhead(exotic.Units),0); break;
                case ExoticKind.SaltWater: { WarheadInfo w=Exotic.SaltWaterWarhead(exotic.MassKg); plan.Fireball=WarheadFireball(w,Burnable(w)*0.12); break; }
                case ExoticKind.Lithium:
                {
                    WarheadInfo w=Exotic.LithiumWarhead(exotic.MassKg); plan.Fireball=WarheadFireball(w,Burnable(w));
                    plan.Sparks=Exotic.LithiumSparks(exotic.MassKg);
                    break;
                }
                case ExoticKind.Graviolium: plan.Fireball=0; break;   // (the lens is sized by the amount, not a fireball)
                case ExoticKind.None:
                {
                    if(!batteries||classifier==null||classifier.Classify(p)!=PartKind.Battery) return null;
                    double ec=0;
                    for(int i=0;i<p.Resources.Length;i++) if((classifier.Lookup(p.Resources[i].Name)&ResourceKind.Electric)!=0) ec+=p.Resources[i].Amount;
                    plan.Sparks=Exotic.BatterySparks(ec);
                    if(plan.Sparks==null) return null;
                    plan.Battery=ec/(ec+50)>0.01;
                    plan.Fireball=FuelFireball(Math.Min(ec,50000)*0.004);
                    return plan;
                }
            }
            plan.Exotic=exotic.Kind; plan.Units=exotic.Units; plan.Kg=exotic.MassKg;
            return plan;
        }

        // A weapon another mod tagged with a look (EffectsApi.SetPartLook), set off by BDArmory: "antimatter" adds the
        // antimatter glow (pink flash) at the charge's own yield. Other looks add no extras (the mushroom look is a recolour
        // only). Null: nothing to add.
        public static ExtrasPlan ForLook(string look,WarheadInfo w,double air)
        {
            if(look!="antimatter") return null;
            double units=Numbers.Positive(w.TntKg)/Exotic.AntimatterTntKg(1);
            double fireball=w.Kind==WarheadKind.Nuke?WarheadFireball(w,0):WarheadFireball(w,Math.Min(Burnable(w),Numbers.Positive(w.TntKg)*1.5));
            return new ExtrasPlan { Exotic=ExoticKind.Antimatter, Units=units, PinkFlash=true, Fireball=fireball, Air=Numbers.Clamp(air,0,1) };
        }
    }
}
