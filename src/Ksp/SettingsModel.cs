using System;
using VFXReconfigured.Core;
using VFXReconfigured.Ksp;
namespace VFXReconfigured.Rendering
{
    // VFX Reconfigured 1.0: one window for Volumetric Explosion FX, Volumetric Ground FX and this addon, in three tabs:
    //  - Performance: what costs frame rate (VEFX's limits and rendering, VGFX's sources and distance, the addon's extras);
    //  - Explosion Effects: VEFX's explosions, and the addon's exotic effects;
    //  - Ground Effects: VGFX's engine plumes and the marks they leave.
    // VEFX's and VGFX's settings are their own (Upstream: by reflection, saved in their own files); a row whose setting a
    // version of theirs does not have is left out.
    internal static class SettingsModel
    {
        internal const int AddonChanged=1, VefxChanged=2, VgfxChanged=4;
        internal sealed class Hooks
        {
            internal UiText Text;
            internal Action<int> Changed;
            internal Action Close, Reset;
            internal Func<bool> CanTest; internal Func<int,bool> Test;          // VEFX's test explosions
            internal Func<bool> CanTestExtras; internal Func<int,bool> TestExtras;   // the addon's extras alone
            internal Func<string> Status;
            internal string Missing;   // the required mods not installed (null: both are)
        }
        static int testKind, extrasKind;
        internal static UiModel Build(AddonSettings s,Hooks h)
        {
            var text=h.Text??new UiText("en-us");
            string L(string key,string fallback) { return text.Get(key,fallback); }
            string Times(float v) { return v.ToString("0.00",text.Culture)+" ×"; }
            string Sec(float v) { return v.ToString(v<10?"0.0":"0",text.Culture)+" s"; }
            string Km(float v) { return v.ToString("0.0",text.Culture)+" km"; }
            string Pct(float v) { return (v*100).ToString("0",text.Culture)+" %"; }
            string Int(float v) { return v.ToString("0",text.Culture); }
            Action<int> changed=h.Changed??(w=>{});
            var m=new UiModel { Title="VFX Reconfigured", Reset=L("VfxrDefaults","Defaults"), Close=h.Close, ResetAll=h.Reset, Changed=()=>{}, Status=h.Status };
            var b=new Rows(changed);

            // ---------------- Performance ----------------
            var perf=Page(m,L("VfxrPerformance","Performance"));
            Missing(perf,h,text);
            if(Upstream.HasVefx)
            {
                Section(perf,L("VfxrLimits","Explosion limits"));
                b.VefxLimit(perf,"MaxEvents",L("VfxrMaxEvents","Simultaneous explosions"),L("VfxrMaxEventsHint","Beyond this, weaker explosions give way to stronger ones."),1,32,1,Int);
                b.VefxLimit(perf,"MaxVolumes",L("VfxrMaxVolumes","Volumetric explosions"),L("VfxrMaxVolumesHint","How many explosions are drawn as 3D volumes at once."),0,16,1,Int);
                b.VefxLimit(perf,"ParticlesPerEvent",L("VfxrParticles","Particles per explosion"),L("VfxrParticlesHint","Flames, smoke and embers."),16,256,16,Int);
                b.VefxLimit(perf,"MaxLights",L("VfxrMaxLights","Dynamic lights"),L("VfxrMaxLightsHint","Explosion lights active at once."),0,6,1,Int);
                b.VefxLimit(perf,"MaxDebris",L("VfxrMaxDebris","Micro debris"),L("VfxrMaxDebrisHint","Small flying shards, all explosions together."),0,4096,64,Int);
                b.VefxLimit(perf,"MaxDebrisParts",L("VfxrRetained","Part fragments kept"),L("VfxrRetainedHint","Broken part pieces kept in the world; the oldest go first."),0,48,1,Int);
                b.VefxLimit(perf,"DebrisTriangles",L("VfxrFragmentDetail","Fragment detail"),L("VfxrFragmentDetailHint","Triangles per broken part."),300,16000,100,v=>(v/1000).ToString("0.0",text.Culture)+" k");
                Section(perf,L("VfxrRendering","Explosion rendering"));
                b.VefxToggle(perf,"Volumetric",L("VfxrVolumetric","Volumetric explosions"),L("VfxrVolumetricHint","3D fireballs and smoke. Off: flat sprites, much cheaper."));
                b.VefxChoice(perf,"VolumeDivisor",1,L("VfxrResolution","Volume resolution"),L("VfxrResolutionHint","Lower is much faster and slightly softer."),new[]{L("VfxrFull","Full"),"1/2","1/3"});
                b.VefxLimit(perf,"VolumeSteps",L("VfxrSteps","Volume detail"),L("VfxrStepsHint","More steps: finer volumes, more GPU time."),16,56,4,Int);
                b.VefxToggle(perf,"Shockwave",L("VfxrDistortion","Heat and shock distortion"),L("VfxrDistortionHint","The image ripples around shockwaves and hot gas."));
                b.VefxToggle(perf,"Lighting",L("VfxrLighting","Dynamic lighting"),L("VfxrLightingHint","Explosions and fires light up their surroundings."));
                b.VefxToggle(perf,"Adaptive",L("VfxrAdaptive","Adaptive performance"),L("VfxrAdaptiveHint","Lowers detail while the frame rate drops."));
                b.VefxChoice(perf,"LowMemory",0,L("VfxrMemory","Video memory saver"),L("VfxrMemoryHint","For graphics cards under 6 GB."),new[]{L("VfxrAuto","Auto"),L("VfxrOn","On"),L("VfxrOff","Off")});
                b.VefxKm(perf,"Distance",L("VfxrExplosionDistance","Explosion distance"),L("VfxrExplosionDistanceHint","Explosions farther away are not drawn."),0.5f,30,0.5f,Km);
            }
            if(Upstream.HasVgfx)
            {
                Section(perf,L("VfxrGroundPerf","Ground effects"));
                b.VgfxInt(perf,"MaxRenderedClusters",L("VfxrGroundSources","Ground effect sources"),L("VfxrGroundSourcesHint","Engine plumes drawn at once."),1,16,1,Int);
                b.VgfxToggle(perf,"EnableFlameGroundLight",L("VfxrFlameLight","Engine flame light"),L("VfxrFlameLightHint","Engine plumes light the ground."));
                b.VgfxFloat(perf,"MaxRenderDistanceM",L("VfxrGroundDistance","Ground effect distance"),L("VfxrGroundDistanceHint","Engine plumes farther away are not drawn."),0.5f,20,0.25f,1000,Km);
            }
            Section(perf,L("VfxrExtrasPerf","Exotic effects"));
            b.Addon(perf,L("VfxrMaxEffects","Simultaneous effects"),L("VfxrMaxEffectsHint","Glows, lenses and spark jets at once; the oldest give way."),1,32,1,()=>s.MaxEffects,v=>s.MaxEffects=(int)Math.Round(v),Int,s);
            b.Addon(perf,L("VfxrSparkParticles","Spark particles"),L("VfxrSparkParticlesHint","Flames and smoke per effect (the sparks get several times this)."),16,256,16,()=>s.ParticlesPerEffect,v=>s.ParticlesPerEffect=(int)Math.Round(v),Int,s);
            b.AddonToggle(perf,L("VfxrExtrasLighting","Effect lighting"),L("VfxrExtrasLightingHint","Antimatter's and Graviolium's glows light up their surroundings."),()=>s.Lighting,v=>s.Lighting=v);
            b.Addon(perf,L("VfxrExtrasLights","Effect lights"),"",0,6,1,()=>s.MaxLights,v=>s.MaxLights=(int)Math.Round(v),Int,s,()=>s.Lighting);
            b.Addon(perf,L("VfxrExtrasDistance","Effect distance"),L("VfxrExtrasDistanceHint","Smaller effects farther away are not drawn; big glows show from farther."),0.5f,30,0.5f,
                ()=>(float)(s.Distance/1000),v=>s.Distance=v*1000,Km,s);

            // ---------------- Explosion Effects ----------------
            var blast=Page(m,L("VfxrExplosions","Explosion Effects"));
            Missing(blast,h,text);
            if(Upstream.HasVefx)
            {
                Section(blast,L("VfxrGeneral","General"));
                b.VefxToggle(blast,"Enabled",L("VfxrEnabled","Explosion effects"),L("VfxrEnabledHint","Off: KSP's own explosions."));
                b.VefxToggle(blast,"ReplaceStockVisuals",L("VfxrReplace","Hide KSP's explosions"),L("VfxrReplaceHint","Their sound is kept."));
                b.VefxToggle(blast,"CameraShake",L("VfxrShake","Camera shake"),L("VfxrShakeHint","Nearby blasts shake the camera."));
                b.VefxChoice(blast,"PhotoMode",0,L("VfxrPhoto","Photo mode"),L("VfxrPhotoHint","Slows or freezes explosions only. Alt+F7."),new[]{L("VfxrOff","Off"),L("VfxrSlow","Slow"),L("VfxrFrozen","Frozen")},false);
                b.VefxDouble(blast,"Intensity",L("VfxrIntensity","Intensity"),L("VfxrIntensityHint","How big and bright explosions are drawn."),0.25f,2,0.05f,Times);
                if(h.Test!=null)
                    blast.Rows.Add(new UiRow { Kind=UiRowKind.Action, Label=L("VfxrTest","Test explosion"), Hint=L("VfxrTestHint","In front of the camera, without damage."),
                        Options=new[]{L("VfxrTank","Tank"),L("VfxrStage","Stage"),L("VfxrBooster","Booster"),L("VfxrInFlight","In flight"),L("VfxrBigCrash","Big crash")},
                        GetChoice=()=>testKind, SetChoice=i=>testKind=i, Button=L("VfxrTestButton","Test"), Click=()=>h.Test(testKind), Available=h.CanTest });
                Section(blast,L("VfxrFireSmoke","Fire & smoke"));
                b.VefxToggle(blast,"Residue",L("VfxrGroundFire","Ground fires"),L("VfxrGroundFireHint","Spilled fuel burns on after a crash."));
                b.VefxDouble(blast,"ResidueSeconds",L("VfxrGroundFireTime","Ground fire time"),"",5,180,5,Sec,"Residue");
                Section(blast,L("VfxrDebrisImpacts","Debris & impacts"));
                b.VefxToggle(blast,"PartDebris",L("VfxrFragments","Part fragments"),L("VfxrFragmentsHint","Destroyed parts break into pieces."));
                b.VefxToggle(blast,"Debris",L("VfxrMicro","Micro debris"),L("VfxrMicroHint","Small shards thrown by the blast."));
                b.VefxDouble(blast,"DebrisDensity",L("VfxrDensity","Micro debris amount"),"",0,2,0.05f,Times,"Debris");
                b.VefxToggle(blast,"Ground",L("VfxrGroundImpacts","Ground impacts"),L("VfxrGroundImpactsHint","Thrown soil and dust."));
                b.VefxToggle(blast,"Water",L("VfxrWater","Water impacts"),L("VfxrWaterHint","Spray, a water column and foam."));
                b.VefxToggle(blast,"Burst",L("VfxrBursts","Bursts"),L("VfxrBurstsHint","Gas tanks and vapour."));
            }
            Section(blast,L("VfxrWindowSection","Window"));
            b.AddonToggle(blast,L("VfxrHideButtons","Hide VEFX and VGFX buttons"),L("VfxrHideButtonsHint","Their settings are all in this window. Switched off, their buttons come back at the next scene."),
                ()=>s.HideOtherButtons,v=>s.HideOtherButtons=v);
            Section(blast,L("VfxrExotic","Exotic effects (VFX Reconfigured)"));
            b.AddonToggle(blast,L("VfxrExtras","Exotic effects"),L("VfxrExtrasHint","Drawn over the explosions. Off: none of the below."),()=>s.Enabled,v=>s.Enabled=v);
            b.AddonToggle(blast,L("VfxrExoticFuels","Exotic fuels"),L("VfxrExoticFuelsHint","Antimatter's glow, Graviolium's lens, burning lithium, nuclear salt water and fission pulse units, when installed."),
                ()=>s.ExoticFuels,v=>s.ExoticFuels=v,()=>s.Enabled);
            b.AddonToggle(blast,L("VfxrBatterySparks","Battery sparks"),L("VfxrBatterySparksHint","A destroyed battery's arc flash and venting cells."),()=>s.BatterySparks,v=>s.BatterySparks=v,()=>s.Enabled);
            b.AddonToggle(blast,L("VfxrOwnExplosions","Own antimatter and mushroom explosions"),L("VfxrOwnExplosionsHint","Far Future Weaponry's antimatter weapons and Mushroom Bomb get their own explosion (a white-hot fireball rising into a mushroom cloud; in space a flash and a glowing shell) instead of VEFX's, recoloured. Ground effects stay VGFX's."),()=>s.OwnExplosions,v=>s.OwnExplosions=v,()=>s.Enabled);
            b.AddonToggle(blast,L("VfxrLingering","Mushroom Bomb's lingering cloud"),L("VfxrLingeringHint","The Mushroom Bomb leaves a dark cloud high in the sky that spreads out to about 100 km and stays for three days, letting little light through and tinting what does get through green. Saved with the game."),()=>s.LingeringClouds,v=>s.LingeringClouds=v,()=>s.Enabled&&s.OwnExplosions);
            b.AddonToggle(blast,L("VfxrLightning","Lightning"),L("VfxrLightningHint","Lightning flickers in the Mushroom Bomb's cloud and its lingering cloud, some of it striking the ground."),()=>s.Lightning,v=>s.Lightning=v,()=>s.Enabled&&s.OwnExplosions);
            b.AddonToggle(blast,L("VfxrRecolours","Weapon colours"),L("VfxrRecoloursHint","Antimatter's fire turns violet; Far Future Weaponry's Mushroom Bomb burns green."),()=>s.Recolours,v=>s.Recolours=v,()=>s.Enabled);
            if(h.TestExtras!=null)
                blast.Rows.Add(new UiRow { Kind=UiRowKind.Action, Label=L("VfxrTestExtras","Test effect"), Hint=L("VfxrTestExtrasHint","The effect alone, in front of the camera, without an explosion under it."),
                    Options=new[]{L("VfxrAntimatter","Antimatter"),L("VfxrGraviolium","Graviolium"),L("VfxrBattery","Battery"),L("VfxrLithium","Lithium")},
                    GetChoice=()=>extrasKind, SetChoice=i=>extrasKind=i, Button=L("VfxrTestButton","Test"), Click=()=>h.TestExtras(extrasKind), Available=h.CanTestExtras });

            // ---------------- Ground Effects ----------------
            if(Upstream.HasVgfx)
            {
                var plume=Page(m,L("VfxrGround","Ground Effects"));
                Section(plume,L("VfxrEffects","Effects"));
                b.VgfxToggle(plume,"EnableDust",L("VfxrDust","Dust"),L("VfxrDustHint","Raised where exhaust hits the ground."));
                b.VgfxToggle(plume,"EnablePadSteam",L("VfxrSteam","Launch pad steam"),"");
                b.VgfxToggle(plume,"EnableWater",L("VfxrSpray","Water spray"),"");
                b.VgfxToggle(plume,"EnableVacuumEjecta",L("VfxrVacuum","Vacuum ejecta"),L("VfxrVacuumHint","Regolith thrown out on airless bodies."));
                Section(plume,L("VfxrLook","Look"));
                b.VgfxFloat(plume,"GlobalIntensity",L("VfxrPlumeIntensity","Intensity"),L("VfxrPlumeIntensityHint","How much dust and steam."),0.25f,2,0.05f,1,Times);
                b.VgfxFloat(plume,"EffectBrightness",L("VfxrPlumeBrightness","Brightness"),"",Upstream.VgfxConst("MinBrightness",0.5f),Upstream.VgfxConst("MaxBrightness",1.5f),0.05f,1,Pct);
                b.VgfxFloat(plume,"IgnitionStrength",L("VfxrIgnition","Ignition burst"),L("VfxrIgnitionHint","The cloud thrown out as engines start."),
                    Upstream.VgfxConst("MinIgnitionStrength",0),Upstream.VgfxConst("MaxIgnitionStrength",2),0.05f,1,Pct);
                Section(plume,L("VfxrMarks","Ground marks"));
                b.VgfxToggle(plume,"EnableScorch",L("VfxrScorch","Scorch marks"),L("VfxrScorchHint","Engines blacken the ground under them."));
                Setting<bool> keep=Upstream.VgfxPersistentMarks, scorch=Upstream.Vgfx<bool>("EnableScorch");
                if(keep!=null)
                    Toggle(plume,L("VfxrKeepMarks","Keep marks"),L("VfxrKeepMarksHint","Saved with the game."),keep.Get,v=>{ keep.Set(v); changed(VgfxChanged); },
                        scorch!=null?(Func<bool>)scorch.Get:null);
                plume.Rows.Add(new UiRow { Kind=UiRowKind.Action, Label=L("VfxrClearMarks","Clear marks"), Button=L("VfxrClear","Clear"),
                    Click=Upstream.ClearMarks, Available=()=>Upstream.CanClearMarks });
            }
            return m;
        }
        static void Missing(UiPage p,Hooks h,UiText text)
        {
            if(string.IsNullOrEmpty(h.Missing)) return;
            p.Rows.Add(new UiRow { Kind=UiRowKind.Info, Label=text.Get("VfxrMissing","Required mods missing"),
                Text=()=>text.Format("VfxrMissingText","VFX Reconfigured is an addon: install {0}. Their settings show here once they are installed.",h.Missing) });
        }

        // The rows of the three mods' settings; each change says whose settings changed (the window saves them).
        sealed class Rows
        {
            readonly Action<int> changed;
            internal Rows(Action<int> changed) { this.changed=changed; }
            void Vefx() { Upstream.VefxChanged(); changed(VefxChanged); }
            Func<bool> VefxFlag(string field) { if(field==null) return null; Setting<bool> f=Upstream.Vefx<bool>(field); return f!=null?(Func<bool>)f.Get:null; }
            internal void VefxToggle(UiPage p,string field,string label,string hint)
            {
                Setting<bool> f=Upstream.Vefx<bool>(field); if(f==null) return;
                Toggle(p,label,hint,f.Get,v=>{ f.Set(v); Vefx(); });
            }
            // A limit: changing it makes VEFX's quality preset "Custom" (as its own window does).
            internal void VefxLimit(UiPage p,string field,string label,string hint,int min,int max,int step,Func<float,string> format)
            {
                Setting<int> f=Upstream.Vefx<int>(field); if(f==null) return;
                Slider(p,label,hint,min,max,step,()=>f.Get(),v=>{ Upstream.VefxCustom(); f.Set((int)Math.Round(v)); Vefx(); },format);
            }
            internal void VefxChoice(UiPage p,string field,int offset,string label,string hint,string[] options,bool save=true)
            {
                Setting<int> f=Upstream.Vefx<int>(field); if(f==null) return;
                p.Rows.Add(new UiRow { Kind=UiRowKind.Choice, Label=label, Hint=hint, Options=options,
                    GetChoice=()=>Math.Max(0,Math.Min(options.Length-1,f.Get()-offset)), SetChoice=i=>{ f.Set(i+offset); if(save) Vefx(); else Upstream.VefxChanged(); } });
            }
            internal void VefxDouble(UiPage p,string field,string label,string hint,float min,float max,float step,Func<float,string> format,string onlyWith=null)
            {
                Setting<double> f=Upstream.Vefx<double>(field); if(f==null) return;
                Slider(p,label,hint,min,max,step,()=>(float)f.Get(),v=>{ f.Set(v); Vefx(); },format,VefxFlag(onlyWith));
            }
            internal void VefxKm(UiPage p,string field,string label,string hint,float min,float max,float step,Func<float,string> format)
            {
                Setting<double> f=Upstream.Vefx<double>(field); if(f==null) return;
                Slider(p,label,hint,min,max,step,()=>(float)(f.Get()/1000),v=>{ f.Set(v*1000.0); Vefx(); },format);
            }
            internal void VgfxToggle(UiPage p,string field,string label,string hint)
            {
                Setting<bool> f=Upstream.Vgfx<bool>(field); if(f==null) return;
                Toggle(p,label,hint,f.Get,v=>{ f.Set(v); changed(VgfxChanged); });
            }
            internal void VgfxInt(UiPage p,string field,string label,string hint,int min,int max,int step,Func<float,string> format)
            {
                Setting<int> f=Upstream.Vgfx<int>(field); if(f==null) return;
                Slider(p,label,hint,min,max,step,()=>f.Get(),v=>{ f.Set((int)Math.Round(v)); changed(VgfxChanged); },format);
            }
            // scale: the slider shows the setting divided by it (metres as kilometres).
            internal void VgfxFloat(UiPage p,string field,string label,string hint,float min,float max,float step,float scale,Func<float,string> format)
            {
                Setting<float> f=Upstream.Vgfx<float>(field); if(f==null) return;
                Slider(p,label,hint,min,max,step,()=>f.Get()/scale,v=>{ f.Set(Math.Max(min,Math.Min(max,v))*scale); changed(VgfxChanged); },format);
            }
            internal void Addon(UiPage p,string label,string hint,float min,float max,float step,Func<float> get,Action<float> set,Func<float,string> format,AddonSettings s,Func<bool> available=null)
            {
                Slider(p,label,hint,min,max,step,get,v=>{ set(v); s.Validate(); AddonStore.Touch(); changed(AddonChanged); },format,available);
            }
            internal void AddonToggle(UiPage p,string label,string hint,Func<bool> get,Action<bool> set,Func<bool> available=null)
            {
                Toggle(p,label,hint,get,v=>{ set(v); AddonStore.Touch(); changed(AddonChanged); },available);
            }
        }
        static UiPage Page(UiModel m,string title) { var p=new UiPage { Title=title }; m.Pages.Add(p); return p; }
        static void Section(UiPage p,string title) { p.Rows.Add(new UiRow { Kind=UiRowKind.Section, Label=title }); }
        static void Toggle(UiPage p,string label,string hint,Func<bool> get,Action<bool> set,Func<bool> available=null)
        { p.Rows.Add(new UiRow { Kind=UiRowKind.Toggle, Label=label, Hint=hint, GetBool=get, SetBool=set, Available=available }); }
        static void Slider(UiPage p,string label,string hint,float min,float max,float step,Func<float> get,Action<float> set,Func<float,string> format,Func<bool> available=null)
        { p.Rows.Add(new UiRow { Kind=UiRowKind.Slider, Label=label, Hint=hint, Min=min, Max=max, Step=step, GetValue=get, SetValue=set, Format=format, Available=available }); }
    }
}
