using System;
using System.Collections.Generic;
namespace VolumetricExplosionFX.Core
{
    // Other mods that also replace the game's explosions: with both installed every blast is drawn twice.
    public static class Conflicts
    {
        // Assembly or GameData folder name, and the name players know it by.
        // VFX Reconfigured: the two mods it replaces count as well (their assemblies, or their GameData folders).
        // (VFX Reconfigured 0.12: Ishiaki's Volumetric Explosions is no longer one: VFX Reconfigured hands it the explosions,
        // see VFXReconfigured.Compat.)
        static readonly string[,] Known={ {"VolumetricExplosionFX","Volumetric Explosion FX (VFX Reconfigured replaces it)"},
            {"GroundBlastFx","Volumetric Ground FX (VFX Reconfigured replaces it)"},
            {"Volumetric Ground FX","Volumetric Ground FX (VFX Reconfigured replaces it)"} };
        public static string Find(IEnumerable<string> assemblies,IEnumerable<string> folders)
        {
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(assemblies!=null) foreach(string a in assemblies) if(a!=null) seen.Add(a);
            if(folders!=null) foreach(string f in folders) if(f!=null) seen.Add(f);
            for(int i=0;i<Known.GetLength(0);i++) if(seen.Contains(Known[i,0])) return Known[i,1];
            return null;
        }
    }
}
