using System;
using System.Reflection;
using UnityEngine;
using KSP.UI.Screens;
namespace VFXReconfigured.Ksp
{
    // VFX Reconfigured 1.0: the settings of the two mods it is an addon to, read and changed by reflection (neither is
    // needed to build it, and a newer version that renames a setting only hides that row of the window).
    //  - Volumetric Explosion FX (assembly VolumetricExplosionFX): the live FxSettings object its flight scene reads
    //    (VolumetricExplosionFX.Ksp.SettingsStore.Settings); after a change, SettingsStore.Touch, and Save to write it.
    //  - Volumetric Ground FX (assembly GroundBlastFx): GroundBlastFx.Config.GeSettings.Renderer and PersistentMarks;
    //    NotifyChanged both applies the change to its renderer and writes it (done with the window's delayed save).
    internal static class Upstream
    {
        const BindingFlags Static=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        const BindingFlags Instance=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        static bool looked;
        static Assembly vefx, vgfx;
        static PropertyInfo vefxSettings;
        static MethodInfo vefxTouch, vefxSave, vefxReset, vefxValidate, vefxCanTest, vefxTest;
        static FieldInfo vefxVersion;
        static Type geSettings;
        static FieldInfo geRenderer;
        static MethodInfo geNotify, geResetTuning;
        static PropertyInfo addonInstance; static MethodInfo clearMarks;
        static Type visualTuning;
        static Type vefxWindow; static FieldInfo vefxButton, vgfxWindow, vgfxButton, vgfxVisible;
        static PropertyInfo addonWindow;
        static bool bdnLooked; static PropertyInfo bdnCurrent; static FieldInfo bdnEnabled; static bool bdnFound;

        static Assembly Find(string name)
        {
            foreach(Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                if(string.Equals(a.GetName().Name,name,StringComparison.OrdinalIgnoreCase)) return a;
            return null;
        }
        static void Look()
        {
            if(looked) return;
            looked=true;
            try
            {
                vefx=Find(Core.Requirements.Vefx);
                if(vefx!=null)
                {
                    Type store=vefx.GetType("VolumetricExplosionFX.Ksp.SettingsStore");
                    if(store!=null)
                    {
                        vefxSettings=store.GetProperty("Settings",Static);
                        vefxTouch=store.GetMethod("Touch",Static,null,Type.EmptyTypes,null);
                        vefxSave=store.GetMethod("Save",Static,null,Type.EmptyTypes,null);
                        vefxReset=store.GetMethod("Reset",Static,null,Type.EmptyTypes,null);
                    }
                    Type fx=vefx.GetType("VolumetricExplosionFX.Core.FxSettings");
                    if(fx!=null) vefxValidate=fx.GetMethod("Validate",Instance,null,Type.EmptyTypes,null);
                    Type flight=vefx.GetType("VolumetricExplosionFX.Ksp.FlightController");
                    if(flight!=null)
                    {
                        vefxVersion=flight.GetField("Version",Static);
                        PropertyInfo can=flight.GetProperty("CanTest",Static); vefxCanTest=can!=null?can.GetGetMethod(true):null;
                        vefxTest=flight.GetMethod("Test",Static,null,new[]{typeof(int)},null);
                    }
                    vefxWindow=vefx.GetType("VolumetricExplosionFX.Ksp.SettingsWindow");
                    if(vefxWindow!=null) vefxButton=vefxWindow.GetField("button",Instance);
                    if(vefxSettings==null) Debug.LogWarning("[VFXR] Volumetric Explosion FX found, but not its settings (SettingsStore.Settings): its rows are hidden.");
                }
                vgfx=Find(Core.Requirements.Vgfx);
                if(vgfx!=null)
                {
                    geSettings=vgfx.GetType("GroundBlastFx.Config.GeSettings");
                    if(geSettings!=null)
                    {
                        geRenderer=geSettings.GetField("Renderer",Static);
                        geNotify=geSettings.GetMethod("NotifyChanged",Static,null,Type.EmptyTypes,null);
                        geResetTuning=geSettings.GetMethod("ResetVisualTuning",Static,null,Type.EmptyTypes,null);
                    }
                    visualTuning=vgfx.GetType("GroundBlastFx.Contracts.VisualTuning");
                    Type addon=vgfx.GetType("GroundBlastFx.Core.GroundBlastFxAddon");
                    if(addon!=null) { addonInstance=addon.GetProperty("Instance",Static); clearMarks=addon.GetMethod("ClearScorchMarks",Instance,null,Type.EmptyTypes,null); addonWindow=addon.GetProperty("Window",Instance); }
                    Type window=vgfx.GetType("GroundBlastFx.UI.GroundBlastFxWindow");
                    if(window!=null) { vgfxButton=window.GetField("_button",Instance); vgfxVisible=window.GetField("_visible",Instance); }
                    if(geRenderer==null) Debug.LogWarning("[VFXR] Volumetric Ground FX found, but not its settings (GeSettings.Renderer): its rows are hidden.");
                }
                Debug.Log("[VFXR] Volumetric Explosion FX "+(vefx==null?"not installed":(VefxVersion??"(version unknown)")+(vefxSettings!=null?", settings found":", settings not found"))+
                    "; Volumetric Ground FX "+(vgfx==null?"not installed":vgfx.GetName().Version+(geRenderer!=null?", settings found":", settings not found")));
            }
            catch(Exception ex) { Debug.LogWarning("[VFXR] Reading the other mods' settings: "+ex.GetType().Name+": "+ex.Message); }
        }

        // ---------------- Volumetric Explosion FX ----------------
        internal static bool HasVefx { get { Look(); return vefx!=null; } }
        internal static bool HasVgfx { get { Look(); return vgfx!=null; } }
        internal static string VefxVersion { get { try { return vefxVersion!=null?vefxVersion.GetValue(null) as string:null; } catch(Exception) { return null; } } }
        static object VefxSettings { get { Look(); try { return vefxSettings!=null?vefxSettings.GetValue(null,null):null; } catch(Exception) { return null; } } }
        // A setting of VEFX's FxSettings (null: not in this version).
        internal static Setting<T> Vefx<T>(string field)
        {
            object s=VefxSettings;
            if(s==null) return null;
            FieldInfo f=s.GetType().GetField(field,Instance);
            if(f==null||f.FieldType!=typeof(T)) return null;
            return new Setting<T>(()=>VefxSettings,f);
        }
        // Its quality preset becomes "Custom" (a limit changed by hand), as its own window does.
        internal static void VefxCustom()
        {
            object s=VefxSettings; if(s==null) return;
            try
            {
                FieldInfo q=s.GetType().GetField("Quality",Instance);
                if(q!=null&&q.FieldType.IsEnum&&Enum.IsDefined(q.FieldType,"Custom")) q.SetValue(s,Enum.Parse(q.FieldType,"Custom"));
            }
            catch(Exception) { }
        }
        internal static void VefxChanged()
        {
            object s=VefxSettings; if(s==null) return;
            try { if(vefxValidate!=null) vefxValidate.Invoke(s,null); if(vefxTouch!=null) vefxTouch.Invoke(null,null); }
            catch(Exception ex) { Debug.LogWarning("[VFXR] VEFX settings: "+Inner(ex)); }
        }
        internal static bool VefxSave()
        {
            if(vefxSave==null) return true;
            try { object r=vefxSave.Invoke(null,null); return !(r is bool)||(bool)r; }
            catch(Exception ex) { Debug.LogWarning("[VFXR] VEFX settings not saved: "+Inner(ex)); return false; }
        }
        internal static void VefxReset()
        {
            try { if(vefxReset!=null) vefxReset.Invoke(null,null); }
            catch(Exception ex) { Debug.LogWarning("[VFXR] VEFX settings not reset: "+Inner(ex)); }
        }
        // VEFX's test explosions (0 tank, 1 stage, 2 booster, 3 in flight, 4 big crash).
        internal static bool CanTestVefx { get { Look(); try { return vefxCanTest!=null&&vefxTest!=null&&(bool)vefxCanTest.Invoke(null,null); } catch(Exception) { return false; } } }
        internal static bool TestVefx(int kind)
        {
            try { return vefxTest!=null&&(bool)vefxTest.Invoke(null,new object[]{kind}); }
            catch(Exception ex) { Debug.LogWarning("[VFXR] VEFX test: "+Inner(ex)); return false; }
        }

        // ---------------- Volumetric Ground FX ----------------
        static object Renderer { get { Look(); try { return geRenderer!=null?geRenderer.GetValue(null):null; } catch(Exception) { return null; } } }
        internal static Setting<T> Vgfx<T>(string field)
        {
            object r=Renderer;
            if(r==null) return null;
            FieldInfo f=r.GetType().GetField(field,Instance);
            if(f==null||f.FieldType!=typeof(T)) return null;
            return new Setting<T>(()=>Renderer,f);
        }
        internal static Setting<bool> VgfxPersistentMarks
        {
            get
            {
                Look(); if(geSettings==null) return null;
                FieldInfo f=geSettings.GetField("PersistentMarks",Static);
                return f!=null&&f.FieldType==typeof(bool)?new Setting<bool>(()=>null,f):null;
            }
        }
        // Its own range for a tuning slider (VisualTuning.Min/Max...), or the given one.
        internal static float VgfxConst(string name,float fallback)
        {
            Look();
            try { FieldInfo f=visualTuning!=null?visualTuning.GetField(name,Static):null; if(f!=null&&f.FieldType==typeof(float)) return (float)f.GetValue(null); }
            catch(Exception) { }
            return fallback;
        }
        // Applies the changes to its renderer and writes them.
        internal static void VgfxApply()
        {
            Look();
            try { if(geNotify!=null) geNotify.Invoke(null,null); }
            catch(Exception ex) { Debug.LogWarning("[VFXR] VGFX settings: "+Inner(ex)); }
        }
        // Its defaults for the settings this window shows.
        internal static void VgfxReset()
        {
            object r=Renderer; if(r==null) return;
            try
            {
                object d=Activator.CreateInstance(r.GetType());
                foreach(string name in new[]{"EnableDust","EnablePadSteam","EnableWater","EnableVacuumEjecta","EnableScorch","EnableFlameGroundLight","GlobalIntensity","MaxRenderDistanceM","MaxRenderedClusters"})
                {
                    FieldInfo f=r.GetType().GetField(name,Instance);
                    if(f!=null) f.SetValue(r,f.GetValue(d));
                }
                if(geResetTuning!=null) geResetTuning.Invoke(null,null);
                Setting<bool> marks=VgfxPersistentMarks; if(marks!=null) marks.Set(true);
            }
            catch(Exception ex) { Debug.LogWarning("[VFXR] VGFX settings not reset: "+Inner(ex)); }
        }
        internal static bool CanClearMarks { get { Look(); try { return addonInstance!=null&&clearMarks!=null&&addonInstance.GetValue(null,null)!=null; } catch(Exception) { return false; } } }
        internal static void ClearMarks()
        {
            try { object a=addonInstance!=null?addonInstance.GetValue(null,null):null; if(a!=null&&clearMarks!=null) clearMarks.Invoke(a,null); }
            catch(Exception ex) { Debug.LogWarning("[VFXR] VGFX clear marks: "+Inner(ex)); }
        }
        // ---------------- Their toolbar buttons ----------------
        // VFX Reconfigured 1.1.0: VEFX's and VGFX's own toolbar buttons taken off (this addon's window edits both). They add
        // them again whenever the toolbar is rebuilt, so this is called a couple of times a second (SettingsWindow.Update).
        internal static void HideButtons()
        {
            Look();
            if(ApplicationLauncher.Instance==null) return;
            try
            {
                if(vefxWindow!=null&&vefxButton!=null)
                    foreach(UnityEngine.Object w in UnityEngine.Object.FindObjectsOfType(vefxWindow))
                        Remove(vefxButton,w,null);
                object addon=addonInstance!=null?addonInstance.GetValue(null,null):null;
                object window=addon!=null&&addonWindow!=null?addonWindow.GetValue(addon,null):null;
                if(window!=null&&vgfxButton!=null) Remove(vgfxButton,window,vgfxVisible);
            }
            catch(Exception ex) { if(!buttonsFailed) { buttonsFailed=true; Debug.LogWarning("[VFXR] Hiding VEFX's and VGFX's toolbar buttons: "+Inner(ex)); } }
        }
        static bool buttonsFailed, buttonsLogged;
        static void Remove(FieldInfo field,object owner,FieldInfo visible)
        {
            var b=field.GetValue(owner) as ApplicationLauncherButton;
            if(b==null) return;
            ApplicationLauncher.Instance.RemoveModApplication(b);
            field.SetValue(owner,null);
            if(visible!=null&&visible.FieldType==typeof(bool)) visible.SetValue(owner,false);
            if(!buttonsLogged) { buttonsLogged=true; Debug.Log("[VFXR] VEFX's and VGFX's toolbar buttons hidden (their settings are in VFX Reconfigured's window)."); }
        }

        // ---------------- BDNukes ----------------
        // CRsquared64's BDNukes is installed and switched on (NukeSettings.Current.enabled): it draws BDArmory's nuclear
        // explosions itself (VFX Reconfigured 0.16's Compat.BDNukes).
        internal static bool BDNukesOn
        {
            get
            {
                if(!bdnLooked)
                {
                    bdnLooked=true;
                    Assembly a=Find("BDNukes");
                    if(a!=null)
                    {
                        bdnFound=true;
                        Type settings=a.GetType("BDNukes.NukeSettings");
                        if(settings!=null) { bdnCurrent=settings.GetProperty("Current",Static); bdnEnabled=settings.GetField("enabled",Instance); }
                    }
                }
                if(!bdnFound) return false;
                try
                {
                    object s=bdnCurrent!=null?bdnCurrent.GetValue(null,null):null;
                    return s==null||bdnEnabled==null||!(bdnEnabled.GetValue(s) is bool)||(bool)bdnEnabled.GetValue(s);
                }
                catch(Exception) { return true; }
            }
        }
        static string Inner(Exception ex) { Exception e=ex is TargetInvocationException&&ex.InnerException!=null?ex.InnerException:ex; return e.GetType().Name+": "+e.Message; }
    }

    // One field of another mod's settings object (owner null: a static field).
    internal sealed class Setting<T>
    {
        readonly Func<object> owner; readonly FieldInfo field;
        internal Setting(Func<object> owner,FieldInfo field) { this.owner=owner; this.field=field; }
        internal T Get() { try { object v=field.GetValue(field.IsStatic?null:owner()); return v is T?(T)v:default(T); } catch(Exception) { return default(T); } }
        internal void Set(T value) { try { object o=field.IsStatic?null:owner(); if(o!=null||field.IsStatic) field.SetValue(o,value); } catch(Exception) { } }
    }
}
