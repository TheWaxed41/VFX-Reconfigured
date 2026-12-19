using System;
using System.Reflection;
using UnityEngine;
namespace VFXReconfigured.Ksp
{
    // VFX Reconfigured 1.3.1: the cloud deck the weather already has, so the Mushroom Bomb's cloud can spread at the same
    // height: EVE's raymarched volumetric layers (Volumetric Clouds; read by reflection, as BDNukes reads them for its
    // cloud clearing: Atmosphere.CloudsObject.LayerRaymarchedVolume, cloudMinAltitude / cloudMaxAltitude,
    // parentCelestialBody). The thickest layer in the lower third of the atmosphere wins. Without EVE (or none on that
    // body): about 4 km on Kerbin, scaled with the atmosphere's depth.
    internal static class EveClouds
    {
        static bool looked, available;
        static Type cloudsObject;
        static PropertyInfo layerProp;
        static FieldInfo minAlt, maxAlt, bodyField;

        static void Look()
        {
            if(looked) return;
            looked=true;
            try
            {
                Assembly atm=null;
                foreach(AssemblyLoader.LoadedAssembly la in AssemblyLoader.loadedAssemblies) if(la.name=="Atmosphere") atm=la.assembly;
                if(atm==null) return;
                const BindingFlags all=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
                cloudsObject=atm.GetType("Atmosphere.CloudsObject");
                Type vol=atm.GetType("Atmosphere.CloudsRaymarchedVolume");
                if(cloudsObject==null||vol==null) return;
                layerProp=cloudsObject.GetProperty("LayerRaymarchedVolume",all);
                minAlt=vol.GetField("cloudMinAltitude",all); maxAlt=vol.GetField("cloudMaxAltitude",all);
                bodyField=vol.GetField("parentCelestialBody",all);
                available=layerProp!=null&&minAlt!=null&&maxAlt!=null&&bodyField!=null;
                Debug.Log("[VFXR] EVE "+(available?"volumetric cloud layers found: the Mushroom Bomb's cloud spreads at their height":"found, but not its volumetric layers"));
            }
            catch(Exception e) { available=false; Debug.LogWarning("[VFXR] Couldn't read EVE's cloud layers: "+e.Message); }
        }

        // A deck from its underside (m) up to 8/70 of the atmosphere's depth (8 km on Kerbin), at least 2.5 km thick: its
        // middle and thickness (the shader's underside and top lie at about mid -/+ 0.8 x half the thickness).
        internal static void Span(double bottom,double depth,out double mid,out double thickness)
        {
            double top=Math.Max(bottom+2500,depth*8.0/70);
            double half=(top-bottom)/1.6;
            mid=bottom+0.8*half; thickness=2*half;
        }
        // The deck's middle and thickness (m, above sea level) over this body.
        internal static void Deck(CelestialBody body,out double mid,out double thickness,out string source)
        {
            double depth=body!=null&&body.atmosphere?body.atmosphereDepth:70000;
            // (1.3.3: its underside at the layer's; 1.3.4: from there up to about 8 km on Kerbin, scaled with the atmosphere)
            Span(0.03*depth,depth,out mid,out thickness); source="default";
            Look();
            if(!available||body==null) return;
            try
            {
                double best=0;
                foreach(UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(cloudsObject))
                {
                    object v=layerProp.GetValue(o,null);
                    if(v==null||!ReferenceEquals(bodyField.GetValue(v),body)) continue;
                    double lo=Convert.ToDouble(minAlt.GetValue(v)), hi=Convert.ToDouble(maxAlt.GetValue(v));
                    if(hi<=lo||lo>depth/3) continue;
                    if(hi-lo>best) { best=hi-lo; Span(lo,depth,out mid,out thickness); source="EVE layer "+lo.ToString("0")+"-"+hi.ToString("0")+" m"; }
                }
            }
            catch(Exception e) { Debug.LogWarning("[VFXR] Couldn't read EVE's cloud layers: "+e.Message); }
        }
    }
}
