using System;
namespace VFXReconfigured.Core
{
    // Explosions of combat mods (BDArmory and the weapon packs built on it): what the warhead is, and how it looks.
    // Visual approximations from footage of real detonations, not a damage model; the combat mod keeps all damage.
    public enum WarheadKind { None, Shell, HighExplosive, Bomb, ContinuousRod, Thermobaric, Incendiary, Nuke, Emp, Kinetic, Structure }
    public struct WarheadInfo
    {
        public WarheadKind Kind;
        public double TntKg, RangeM;   // explosive mass (TNT equivalent) and blast radius reported by the combat mod
    }
    public static class Warhead
    {
        static bool Has(string s,string part) { return s.IndexOf(part,StringComparison.Ordinal)>=0; }
        // A whole word of the name ("emp" in "EMP pod", not in "tempest").
        static bool Word(string s,string word)
        {
            for(int i=s.IndexOf(word,StringComparison.Ordinal);i>=0;i=s.IndexOf(word,i+1,StringComparison.Ordinal))
            {
                bool before=i==0||!char.IsLetter(s[i-1]), after=i+word.Length>=s.Length||!char.IsLetter(s[i+word.Length]);
                if(before&&after) return true;
            }
            return false;
        }
        // warheadType and source are the combat mod's enum names; weapon is its weapon or part name.
        public static WarheadKind Classify(string warheadType,string source,string weapon,double tntKg)
        {
            string t=warheadType??"", w=(weapon??"").ToLowerInvariant();
            if(t=="EMP") return WarheadKind.Emp;   // a nuclear EMP device: the flash without the fireball
            if(t=="Nuke"||Has(w,"nuke")||Has(w,"nuclear")||Has(w,"atomic")||tntKg>=5000) return WarheadKind.Nuke;
            if(Word(w,"emp")) return WarheadKind.Emp;
            if(t=="Kinetic") return WarheadKind.Kinetic;
            if(Has(w,"thermobaric")||Has(w,"fuel-air")||Has(w,"fuelair")||Has(w,"fuel air")) return WarheadKind.Thermobaric;
            if(Has(w,"napalm")||Has(w,"incend")||Has(w,"thermite")||Has(w,"phosphor")) return WarheadKind.Incendiary;
            if(Has(t,"Continuous")) return WarheadKind.ContinuousRod;
            if(source=="Bullet") return WarheadKind.Shell;
            if(Has(w,"bomb")||Has(w,"gbu")||Has(w,"jdam")||Has(w,"mk8")||Has(w,"fab")) return WarheadKind.Bomb;
            // A named missile stays a missile however heavy its warhead (anti-ship missiles carry hundreds of kilograms).
            if(Has(w,"missile")||Word(w,"asm")||Word(w,"agm")||Word(w,"aim")||Word(w,"sam")||Has(w,"cruise")||Has(w,"torpedo")||Has(w,"rocket")) return WarheadKind.HighExplosive;
            if(tntKg>=80) return WarheadKind.Bomb;
            return WarheadKind.HighExplosive;
        }
        // Every detonation of a combat mod is drawn by VEFX (the combat mod's own visuals never show).
        public static bool Replaces(WarheadInfo w) { return w.Kind!=WarheadKind.None; }
        // Small cannon shells, kinetic strikes and near-empty charges come by the dozen: a light burst (flash, sparks, smoke),
        // not a full explosion with its own volume and wreckage.
        public static bool Small(WarheadInfo w)
        {
            if(w.Kind==WarheadKind.None||w.Kind==WarheadKind.Kinetic) return true;
            if(w.Kind==WarheadKind.Shell) return w.TntKg<0.25;
            return w.TntKg<=0.01&&w.Kind!=WarheadKind.Emp;
        }
        // Radius (m) of the light burst of a small hit: from the charge, or from the calibre (mm) of a solid slug.
        public static double BurstSize(double tntKg,double caliberMm)
        {
            return tntKg>0?Numbers.Clamp(Math.Pow(tntKg,1.0/3)*1.6,0.2,6):Numbers.Clamp(caliberMm*0.006,0.15,1.5);
        }
        // How long a warhead's fireball keeps burning, as a share of a fuel fireball of the same size (footage of missile,
        // shell and bomb impacts: a flash and a brief orange burst, then dark smoke and dust).
        public static double FireLife(WarheadKind k)
        {
            switch(k)
            {
                // (a real fireball again, about a second, as in 1.0: at 0.3-0.4 it was a brown crust at once and
                // read as no fireball at all)
                case WarheadKind.Shell: case WarheadKind.ContinuousRod: case WarheadKind.Kinetic: return 0.8;
                case WarheadKind.HighExplosive: case WarheadKind.Emp: return 0.95;
                case WarheadKind.Bomb: return 0.98;
                default: return 1;
            }
        }
        // Ground fires are left only by incendiary and fuel-air warheads; a plain explosive blackens and craters. (Not a
        // nuclear one any more: a fire burning at ground zero under the mushroom read as a bug.)
        public static bool LeavesFire(WarheadKind k) { return k==WarheadKind.Incendiary||k==WarheadKind.Thermobaric; }
        // How close two nuclear blasts must be to be the same warhead seen twice (its part dying, then its detonation, which
        // can be hundreds of metres apart at a missile's speed).
        public static double SameNuke(double fireballRadius) { return Math.Max(800,3*fireballRadius); }
    }
}
