using System;
using System.Collections.Generic;
using UnityEngine;
using VFXReconfigured.Core;
namespace VFXReconfigured.Ksp
{
    // VFX Reconfigured 1.2.3: the atmosphere a blast cloud rises through, read from the body itself (so it holds on any
    // planet, stock or modded): how fast the air thins near the burst, and the tropopause.
    internal static class AirProfile
    {
        static readonly Dictionary<CelestialBody,double> tropopause=new Dictionary<CelestialBody,double>();

        // How far up the air thins by e at this altitude (m), from the pressure a kilometre either side.
        internal static double ScaleHeight(CelestialBody body,double altitude)
        {
            if(body==null||!body.atmosphere) return 1e9;
            try
            {
                double a=Math.Max(altitude,0), lo=Math.Max(a-1000,0), hi=Math.Min(a+1000,body.atmosphereDepth);
                double p0=body.GetPressure(lo), p1=body.GetPressure(hi);
                if(p0>0&&p1>0&&p1<p0&&hi>lo) return Numbers.Clamp((hi-lo)/Math.Log(p0/p1),500,1e6);
            }
            catch { }
            return Math.Max(body.atmosphereDepth/12,500);
        }

        // The tropopause (above sea level): where the air first stops getting colder with height (the first low of the
        // temperature curve over the bottom half of the atmosphere). Without one (an atmosphere that cools all the way
        // up, or warms from the ground), a sixth of the way up, as on Kerbin.
        internal static double Tropopause(CelestialBody body)
        {
            if(body==null||!body.atmosphere) return 1e9;
            double t;
            if(tropopause.TryGetValue(body,out t)) return t;
            double depth=body.atmosphereDepth, step=Math.Max(depth/400,50);
            t=depth/6;
            try
            {
                double prev=body.GetTemperature(0);
                bool cooling=false;
                for(double a=step;a<0.5*depth;a+=step)
                {
                    double now=body.GetTemperature(a);
                    if(now<prev-1e-3) cooling=true;
                    else if(cooling&&now>=prev-1e-3&&a-step>depth/15) { t=a-step; break; }   // (not a ripple near the ground)
                    prev=now;
                }
            }
            catch { }
            tropopause[body]=t;
            Debug.Log("[VFXR] "+body.bodyName+": tropopause at "+t.ToString("0")+" m (atmosphere "+depth.ToString("0")+" m, scale height near the ground "+ScaleHeight(body,0).ToString("0")+" m)");
            return t;
        }
    }
}
