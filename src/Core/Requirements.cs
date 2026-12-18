using System;
using System.Collections.Generic;
namespace VFXReconfigured.Core
{
    // VFX Reconfigured 1.0 is an addon: it draws its effects over Volumetric Explosion FX's explosions and edits that mod's
    // and Volumetric Ground FX's settings. Both must be installed (found by their assemblies).
    public static class Requirements
    {
        public const string Vefx="VolumetricExplosionFX", Vgfx="GroundBlastFx";
        public const string VefxName="Volumetric Explosion FX", VgfxName="Volumetric Ground FX";
        // The names of the mods missing among the loaded assemblies (empty: all there).
        public static List<string> Missing(IEnumerable<string> assemblies)
        {
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(assemblies!=null) foreach(string a in assemblies) if(a!=null) seen.Add(a);
            var missing=new List<string>();
            if(!seen.Contains(Vefx)) missing.Add(VefxName);
            if(!seen.Contains(Vgfx)) missing.Add(VgfxName);
            return missing;
        }
    }
}
