using System;
using System.Reflection;
using UnityEngine;

namespace VFXReconfigured
{
    /// <summary>
    /// VFX Reconfigured: Ishiaki's Volumetric Explosions ("VolumetricExplosions", CC BY 4.0) and Rocket Smoke ("RocketSmoke"),
    /// found by assembly name and read by reflection: neither is needed to build or to run.
    ///
    /// With Volumetric Explosions running, it draws the game's explosions (and, with its own BD Armory option, BD Armory's and
    /// its nukes): VFX Reconfigured then draws only what that mod has no picture of (Graviolium's lens, antimatter's glow, a
    /// battery's or lithium's sparks, salt water's and pulse units' flashes; see FlightController.Die), hands a full
    /// antimatter tank or a magazine of pulse units to its nuclear explosion (<see cref="Nuke"/>), and tells it what the
    /// exotic resources burn as (Configs/VolumetricExplosions.cfg). With Rocket Smoke running too, the ground effects leave
    /// launch pads to it (its trench clouds and the deluge's steam).
    /// </summary>
    public static class Compat
    {
        static bool looked;
        static FieldInfo veEnabled, veBDArmory, veArmory, smokeOn;
        static PropertyInfo veLevel;
        static MethodInfo veNuke, veBurning;
        static Type veExhaust;
        static bool burningFailed;
        static bool veFound, smokeFound, nukeFailed;
        static bool bdnFound;
        static PropertyInfo bdnCurrent;
        static FieldInfo bdnEnabled;

        static void Look()
        {
            if(looked) return;
            looked=true;
            try
            {
                foreach(AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
                {
                    if(a==null||a.assembly==null) continue;
                    if(a.name=="VolumetricExplosions")
                    {
                        veFound=true;
                        Type settings=a.assembly.GetType("VolumetricExplosions.Settings");
                        Type sources=a.assembly.GetType("VolumetricExplosions.Sources");
                        const BindingFlags S=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
                        if(settings!=null)
                        {
                            veEnabled=settings.GetField("Enabled",S); veBDArmory=settings.GetField("BDArmory",S); veArmory=settings.GetField("Armory",S);
                        }
                        if(sources!=null)
                        {
                            veLevel=sources.GetProperty("Level",S);
                            veNuke=sources.GetMethod("Nuke",S,null,new[]{typeof(Vector3d),typeof(float),typeof(Vector3d)},null);
                            veExhaust=a.assembly.GetType("VolumetricExplosions.Exhaust");
                            if(veExhaust!=null) veBurning=sources.GetMethod("Burning",S,null,new[]{veExhaust.MakeByRefType()},null);
                        }
                    }
                    else if(a.name=="BDNukes")
                    {
                        // (0.16.0) CRsquared64's BDNukes draws BDArmory's nuclear explosions itself (its cinematic cloud)
                        bdnFound=true;
                        Type settings=a.assembly.GetType("BDNukes.NukeSettings");
                        const BindingFlags S=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
                        if(settings!=null) { bdnCurrent=settings.GetProperty("Current",S); bdnEnabled=settings.GetField("enabled",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance); }
                    }
                    else if(a.name=="RocketSmoke")
                    {
                        smokeFound=true;
                        Type smoke=a.assembly.GetType("RocketSmoke.Smoke");
                        if(smoke!=null) smokeOn=smoke.GetField("On",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);
                    }
                }
                if(veFound) Debug.Log("[VFXR] Volumetric Explosions found (API level "+Level+", nuclear explosions "+(veNuke!=null?"available":"not available")+
                    "): VFX Reconfigured leaves the explosions to it and draws only its own extras.");
                if(smokeFound) Debug.Log("[VFXR] Rocket Smoke found: the ground effects leave launch pads to it.");
            }
            catch(Exception ex) { Debug.LogWarning("[VFXR] Could not look for Volumetric Explosions / Rocket Smoke: "+ex.Message); }
        }

        static bool Read(FieldInfo f,bool otherwise)
        {
            if(f==null) return otherwise;
            try { object v=f.GetValue(null); return v is bool ? (bool)v : otherwise; }
            catch(Exception) { return otherwise; }
        }

        /// <summary>Volumetric Explosions is installed (whether or not it is switched on).</summary>
        public static bool VolumetricExplosionsInstalled { get { Look(); return veFound; } }

        /// <summary>Volumetric Explosions is installed and switched on ("enabled" in its settings): it draws the explosions.</summary>
        public static bool VolumetricExplosions
        {
            get
            {
                Look();
                if(!veFound) return false;
                // (read once a frame: asked for every part that dies and every jet's ground ray)
                if(Time.frameCount!=veFrame) { veFrame=Time.frameCount; veOn=Read(veEnabled,true); }
                return veOn;
            }
        }
        static int veFrame=-1, smokeFrame=-1;
        static bool veOn, smokeIsOn;

        /// <summary>Volumetric Explosions draws BD Armory's explosions ("bdarmory" in its settings).</summary>
        public static bool VolumetricExplosionsArmory { get { return VolumetricExplosions&&Read(veBDArmory,true); } }

        /// <summary>Volumetric Explosions draws BD Armory's nukes and its other effects ("armory").</summary>
        public static bool VolumetricExplosionsArmoryFx { get { return VolumetricExplosions&&Read(veArmory,true); } }

        /// <summary>
        /// (0.16.0) BDNukes is installed and switched on: it draws BDArmory's nuclear explosions, so VFX Reconfigured leaves
        /// them to it, except a weapon another mod tagged with a look (EffectsApi.SetPartLook: Far Future Weaponry's
        /// antimatter and mushroom looks, which it tags "none" in space, where BDNukes draws them too).
        /// </summary>
        public static bool BDNukes
        {
            get
            {
                Look();
                if(!bdnFound) return false;
                try
                {
                    object s=bdnCurrent!=null?bdnCurrent.GetValue(null,null):null;
                    return s==null||bdnEnabled==null||!(bdnEnabled.GetValue(s) is bool)||(bool)bdnEnabled.GetValue(s);
                }
                catch(Exception) { return true; }
            }
        }

        /// <summary>Volumetric Explosions' Sources.Level (0: not installed, or too old to say).</summary>
        public static int Level
        {
            get
            {
                Look();
                if(veLevel==null) return 0;
                try { object v=veLevel.GetValue(null,null); return v is int ? (int)v : 0; }
                catch(Exception) { return 0; }
            }
        }

        /// <summary>Volumetric Explosions can lay a nuclear explosion (Sources.Nuke, level 7 and up).</summary>
        public static bool CanNuke { get { return VolumetricExplosions&&veNuke!=null&&!nukeFailed&&Level>=7; } }

        /// <summary>
        /// A nuclear explosion drawn by Volumetric Explosions: at this scene position, of this many kilotons, the thing it was
        /// in going at this world velocity (a part's rigid body's, with Krakensbane's frame velocity added). False when it
        /// could not be laid (not installed, switched off, under water, or an error).
        /// </summary>
        public static bool Nuke(Vector3d world,float kilotons,Vector3d velocity)
        {
            if(!CanNuke) return false;
            try { object r=veNuke.Invoke(null,new object[]{world,kilotons,velocity}); return r is bool&&(bool)r; }
            catch(Exception ex)
            {
                nukeFailed=true;
                Debug.LogWarning("[VFXR] Volumetric Explosions' nuclear explosion failed, not asked again this game: "+(ex.InnerException??ex).Message);
                return false;
            }
        }

        /// <summary>Volumetric Explosions takes something burning (Sources.Burning, ExhaustKind.Burning) in a flame colour of
        /// its engines' too (level 5 and up: tint 10, a kerosene engine's green igniter).</summary>
        public static bool CanBurn { get { return VolumetricExplosions&&veBurning!=null&&!burningFailed&&Level>=5; } }

        /// <summary>
        /// Something burning on the ground, said to Volumetric Explosions for this frame (say it again every frame while it
        /// burns, from Update): its smoke rises as a plume, its flame in this colour (Exhaust.tint: 0 fuel, 1 solid, 2
        /// monopropellant, 4 hydrogen, 5 methane's violet, 10 green). id: the same every frame for the same fire. radius: how
        /// big the fire is (m); amount: how much smoke (1 a solid booster's); shade: how light it is (0.03 soot to 0.85
        /// steam); lasts: seconds its smoke hangs; fire: how bright its flame is (0 to 1). True if it was taken.
        /// </summary>
        public static bool Burning(int id,Vector3d at,Vector3d up,float radius,float amount,float shade,float lasts,int tint,float fire)
        {
            if(!CanBurn) return false;
            try
            {
                object e=Activator.CreateInstance(veExhaust);
                Set(e,"id",id); Set(e,"rim",at); Set(e,"along",up); Set(e,"going",Vector3d.zero);
                Set(e,"nozzle",radius); Set(e,"flame",radius*1.5f); Set(e,"running",0.05f); Set(e,"amount",amount);
                Set(e,"shade",shade); Set(e,"warm",0f); Set(e,"lasts",lasts); Set(e,"tint",tint); Set(e,"fire",fire); Set(e,"kind",2);
                object r=veBurning.Invoke(null,new[]{e});
                return r is bool&&(bool)r;
            }
            catch(Exception ex)
            {
                burningFailed=true;
                Debug.LogWarning("[VFXR] Volumetric Explosions did not take a fire, not asked again this game: "+(ex.InnerException??ex).Message);
                return false;
            }
        }
        static void Set(object o,string field,object value)
        {
            FieldInfo f=veExhaust.GetField(field,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
            if(f!=null) f.SetValue(o,value);
        }

        /// <summary>Rocket Smoke is installed and drawing (it needs Volumetric Explosions switched on, and its own "Rocket smoke" toggle).</summary>
        public static bool RocketSmoke
        {
            get
            {
                Look();
                if(!smokeFound||!VolumetricExplosions) return false;
                if(Time.frameCount!=smokeFrame) { smokeFrame=Time.frameCount; smokeIsOn=SmokeOn(); }
                return smokeIsOn;
            }
        }
        static bool SmokeOn()
        {
            if(smokeOn==null) return true;
            try
            {
                object t=smokeOn.GetValue(null);
                if(t==null) return true;   // (its settings page not made yet: on, as it comes)
                if(t is bool) return (bool)t;
                // (a Keystone Toggle: read as a bool through its conversion, or a Value / On property)
                Type type=t.GetType();
                foreach(MethodInfo m in type.GetMethods(BindingFlags.Public|BindingFlags.Static))
                    if((m.Name=="op_Implicit"||m.Name=="op_Explicit")&&m.ReturnType==typeof(bool)&&m.GetParameters().Length==1) return (bool)m.Invoke(null,new[]{t});
                foreach(string name in new[]{"Value","On","value"})
                {
                    PropertyInfo p=type.GetProperty(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
                    if(p!=null&&p.PropertyType==typeof(bool)) return (bool)p.GetValue(t,null);
                    FieldInfo f=type.GetField(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
                    if(f!=null&&f.FieldType==typeof(bool)) return (bool)f.GetValue(t);
                }
            }
            catch(Exception) { }
            return true;
        }
    }
}
