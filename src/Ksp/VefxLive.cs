using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace VFXReconfigured.Ksp
{
    // VFX Reconfigured 1.1.0: VEFX's explosions as they burn, read by reflection (VolumetricExplosionFX.Ksp.FlightController
    // .active.pool.slots: FxInstance Root, Age, Active, Nuclear, FireballRadius, HasVolume, SmokeSize (its volume's box
    // radius), Clear). Used to fit a recolour to the explosion it recolours (where it is and how big it really is), and to
    // take away VEFX's explosion where another mod draws its own (BDNukes' nukes, EffectsApi look "none").
    internal static class VefxLive
    {
        internal struct Blast { public object Slot; public Vector3 At; public float Age, Fireball, Box; public bool Nuclear; }
        const BindingFlags Any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
        static bool looked, broken;
        static FieldInfo active, pool, slots, root;
        static PropertyInfo age, isActive, nuclear, fireball, hasVolume, smokeSize;
        static MethodInfo clear;
        static FieldInfo plan, smokeR, smokeG, smokeB;
        static void Look()
        {
            if(looked) return;
            looked=true;
            try
            {
                Assembly a=null;
                foreach(Assembly x in AppDomain.CurrentDomain.GetAssemblies()) if(x.GetName().Name==Core.Requirements.Vefx) { a=x; break; }
                if(a==null) return;
                Type flight=a.GetType("VolumetricExplosionFX.Ksp.FlightController"), fxPool=a.GetType("VolumetricExplosionFX.Rendering.FxPool"),
                    fx=a.GetType("VolumetricExplosionFX.Rendering.FxInstance");
                if(flight==null||fxPool==null||fx==null) { Debug.LogWarning("[VFXR] VEFX's explosions not found (FlightController/FxPool/FxInstance): recolours use their own size."); return; }
                active=flight.GetField("active",Any); pool=flight.GetField("pool",Any); slots=fxPool.GetField("slots",Any); root=fx.GetField("Root",Any);
                age=fx.GetProperty("Age",Any); isActive=fx.GetProperty("Active",Any); nuclear=fx.GetProperty("Nuclear",Any);
                fireball=fx.GetProperty("FireballRadius",Any); hasVolume=fx.GetProperty("HasVolume",Any); smokeSize=fx.GetProperty("SmokeSize",Any);
                clear=fx.GetMethod("Clear",Any,null,Type.EmptyTypes,null);
                plan=fx.GetField("plan",Any);
                Type fxPlan=a.GetType("VolumetricExplosionFX.Core.FxPlan");
                if(fxPlan!=null) { smokeR=fxPlan.GetField("SmokeR",Any); smokeG=fxPlan.GetField("SmokeG",Any); smokeB=fxPlan.GetField("SmokeB",Any); }
                if(plan==null||smokeR==null||smokeG==null||smokeB==null||smokeR.FieldType!=typeof(double))
                { plan=null; Debug.LogWarning("[VFXR] VEFX's smoke colour not found: smoke is recoloured on screen instead."); }
                if(active==null||pool==null||slots==null||root==null||age==null||isActive==null||clear==null)
                { Debug.LogWarning("[VFXR] VEFX's explosions found, but not all of their members: recolours use their own size."); active=null; }
            }
            catch(Exception ex) { Debug.LogWarning("[VFXR] VEFX's explosions: "+ex.GetType().Name+": "+ex.Message); active=null; }
        }
        internal static bool Available { get { Look(); return active!=null&&!broken; } }
        // The explosions VEFX is drawing now (into a list kept by the caller).
        internal static void Find(List<Blast> into)
        {
            into.Clear();
            if(!Available) return;
            try
            {
                object controller=active.GetValue(null); if(controller==null) return;
                object p=pool.GetValue(controller); if(p==null) return;
                var array=slots.GetValue(p) as Array; if(array==null) return;
                foreach(object s in array)
                {
                    if(s==null||!(bool)isActive.GetValue(s,null)) continue;
                    var go=root.GetValue(s) as GameObject; if(go==null) continue;
                    var b=new Blast { Slot=s, At=go.transform.position, Age=(float)age.GetValue(s,null) };
                    b.Nuclear=nuclear!=null&&(bool)nuclear.GetValue(s,null);
                    b.Fireball=fireball!=null?(float)(double)fireball.GetValue(s,null):0;
                    b.Box=hasVolume!=null&&smokeSize!=null&&(bool)hasVolume.GetValue(s,null)?(float)smokeSize.GetValue(s,null):0;
                    into.Add(b);
                }
            }
            catch(Exception ex) { broken=true; Debug.LogWarning("[VFXR] Reading VEFX's explosions failed, stopped: "+Inner(ex)); }
        }
        internal static void Clear(object slot)
        {
            try { if(slot!=null&&clear!=null) clear.Invoke(slot,null); }
            catch(Exception ex) { broken=true; Debug.LogWarning("[VFXR] Removing a VEFX explosion failed, stopped: "+Inner(ex)); }
        }
        // 1.1.1: one explosion's own smoke colour (its FxPlan's SmokeR/G/B: VEFX's volume reads it every frame, its debris
        // and smoke particles when they start). Not a nuclear cloud's: VEFX's nuclear look sets its own colours.
        internal static bool CanSetSmoke { get { return Available&&plan!=null; } }
        internal static bool SetSmoke(object slot,Color c)
        {
            if(!CanSetSmoke||slot==null) return false;
            try
            {
                object p=plan.GetValue(slot); if(p==null) return false;
                smokeR.SetValue(p,(double)c.r); smokeG.SetValue(p,(double)c.g); smokeB.SetValue(p,(double)c.b);
                return true;
            }
            catch(Exception ex) { plan=null; Debug.LogWarning("[VFXR] Setting a VEFX explosion's smoke colour failed, stopped: "+Inner(ex)); return false; }
        }
        // The one nearest to a point, within reach, started since "since" seconds ago (nuclear: only a nuclear one).
        internal static bool Nearest(List<Blast> blasts,Vector3 at,float reach,float since,bool? nuclearOnly,out Blast found)
        {
            found=default(Blast); float best=reach*reach; bool any=false;
            for(int i=0;i<blasts.Count;i++)
            {
                Blast b=blasts[i];
                if(b.Age>since||(nuclearOnly.HasValue&&b.Nuclear!=nuclearOnly.Value)) continue;
                float d=(b.At-at).sqrMagnitude;
                if(d<=best) { best=d; found=b; any=true; }
            }
            return any;
        }
        static string Inner(Exception ex) { Exception e=ex is TargetInvocationException&&ex.InnerException!=null?ex.InnerException:ex; return e.GetType().Name+": "+e.Message; }
    }
}
