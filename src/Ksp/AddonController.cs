using System;
using System.Collections.Generic;
using UnityEngine;
using VFXReconfigured.Core;
using VFXReconfigured.Rendering;
namespace VFXReconfigured.Ksp
{
    // VFX Reconfigured 1.0, an addon to Volumetric Explosion FX (VEFX) and Volumetric Ground FX: VEFX draws every explosion;
    // this draws what it has no picture of, over it:
    //  - a destroyed part holding an exotic fuel (Exotic.Of): antimatter's violet glow and recolour, Graviolium's lens,
    //    burning lithium's sparks, nuclear salt water's and pulse units' flashes;
    //  - a destroyed battery: its arc flash and venting cells;
    //  - a weapon another mod tagged with a look (EffectsApi.SetPartLook, Far Future Weaponry), set off by BDArmory:
    //    "antimatter" adds the glow and turns the fire violet, "mushroom" turns it green.
    // Other mods' own effects (EffectsApi: lenses, glows, tinting spheres, glowing volumes) are drawn here too.
    [KSPAddon(KSPAddon.Startup.Flight,false)]
    public sealed class AddonController : MonoBehaviour
    {
        static AddonController active;
        readonly SnapshotCache cache=new SnapshotCache();
        readonly RecentEvents recent=new RecentEvents();
        readonly ResourceClassifier classifier=new ResourceClassifier();
        AddonSettings settings;
        ExtrasPool pool;
        CombatBridge combat;
        string structure;
        bool subscribed;
        int failures, partExtras, lookExtras, recolours, combatSeen;
        uint seed;
        static bool missingShown;
        internal static string Missing;   // the required mods not installed (null: both are)
        struct Pending { public ExtrasPlan Plan; public Vector3 Where, Up; public Vector3d Inertial, Surface; public bool OnSurface; public float Gravity; public CelestialBody Body; }
        readonly List<Pending> pending=new List<Pending>();
        // 1.1.0: places where VEFX's own explosion is taken away for a few seconds (another mod draws its own there).
        struct Zone { public Vector3 At; public float Radius, Until; public bool Nuclear; public string Why; }
        readonly List<Zone> zones=new List<Zone>();
        readonly List<VefxLive.Blast> live=new List<VefxLive.Blast>();
        int vefxRemoved;

        void Start()
        {
            active=this;
            try
            {
                settings=AddonStore.Settings;
                AddonStore.Resources(classifier);
                var names=new List<string>();
                foreach(var a in AppDomain.CurrentDomain.GetAssemblies()) names.Add(a.GetName().Name);
                List<string> missing=Requirements.Missing(names);
                Missing=missing.Count>0?string.Join(" and ",missing.ToArray()):null;
                if(Missing!=null)
                {
                    Debug.LogWarning("[VFXR] VFX Reconfigured is an addon: it needs "+Missing+" installed. Without "+(missing.Count>1?"them":"it")+" its effects have no explosion under them.");
                    if(!missingShown) { missingShown=true; ScreenMessages.PostScreenMessage("VFX Reconfigured needs "+Missing+" installed.",12f,ScreenMessageStyle.UPPER_CENTER); }
                }
                Init();
            }
            catch(Exception ex) { Fail(ex); OnDestroy(); }
        }
        void Init()
        {
            structure=settings.Structure;
            pool=new ExtrasPool(settings);
            combat=new CombatBridge(); combat.Hide=false;   // (only watching: VEFX draws BDArmory's explosions itself)
            GameEvents.onPartWillDie.Add(OnWillDie); GameEvents.onPartDie.Add(OnDie);
            GameEvents.onFloatingOriginShift.Add(OnOriginShift); subscribed=true;
            Debug.Log("[VFXR] VFX Reconfigured "+ModVersion.Text+" loaded in flight (an addon to Volumetric Explosion FX "+(Upstream.VefxVersion??"?")+"): "+pool.Status+
                "; combat mods: "+combat.Status);
        }
        void OnWillDie(Part part)
        {
            if(pool==null||part==null) return;
            try { PartSnapshot s=SnapshotReader.Read(part); if(s!=null) cache.Capture(s,EventKind.Destruction,s.Position,Time.time); }
            catch(Exception ex) { Fail(ex); }
        }
        void OnDie(Part part)
        {
            if(pool==null||part==null) return;
            try
            {
                double now=Time.time; int id=part.GetInstanceID();
                if(!recent.Accept(id,now)) return;
                DestructionEvent e=cache.Confirm(id,now,null)??cache.Confirm(id,now,SnapshotReader.Read(part));
                if(e==null) return;
                PartSnapshot s=e.Part;
                Vector3 where=SnapshotReader.Vector(s.Position);
                // A look asked for by another mod (EffectsApi.SetPartLook): "none" when the warhead really goes off means that
                // mod draws its own effect (nothing added here; VEFX still draws its explosion: it does not know of looks).
                string look=EffectsApi.LookOf(part);
                if(look=="none"&&(combat==null||combat.WillDetonate(part)!=true)) { EffectsApi.Forget(part); look=null; }
                if(look!=null) EffectsApi.PartDied(part,where);
                if(look=="none")
                {
                    // (its warhead's explosion is VEFX's otherwise; a nuclear one can be spawned far from where it went off)
                    WarheadInfo w; string weapon;
                    bool nuclear=combat!=null&&combat.WarheadOf(part,out w,out weapon)&&w.Kind==WarheadKind.Nuke;
                    Suppress(where,nuclear?2000:60,nuclear,"EffectsApi look none");
                    return;
                }
                if(!settings.Enabled) return;
                ExtrasPlan plan=Extras.ForPart(s,classifier,settings.ExoticFuels,settings.BatterySparks);
                if(plan==null||!plan.Active) return;
                Vector3 up=SnapshotReader.Vector(s.Environment.Up);
                if(plan.Exotic==ExoticKind.Antimatter&&settings.Recolours&&plan.Air>0.05)
                    { Recolours.Add(where,up,0,(float)Math.Max(plan.Fireball,2),(float)plan.Air,Recolours.AntimatterViolet,default(Color),0,0); recolours++; }
                Queue(plan,where,up,s);
                partExtras++;
                if(settings.Debug) Debug.Log("[VFXR] "+s.Name+": "+(plan.Exotic!=ExoticKind.None?plan.Exotic+" "+plan.Units.ToString("0.###"):"battery")+" extras, fireball "+plan.Fireball.ToString("0.0")+" m");
            }
            catch(Exception ex) { Fail(ex); }
        }
        void Queue(ExtrasPlan plan,Vector3 where,Vector3 up,PartSnapshot s)
        {
            CelestialBody body=FlightGlobals.currentMainBody;
            bool onSurface=s!=null&&s.Environment.Landed||s!=null&&s.Environment.Splashed;
            pending.Add(new Pending { Plan=plan, Where=where, Up=up, Body=body, OnSurface=onSurface,
                Inertial=s!=null?new Vector3d(s.InertialVelocity.X,s.InertialVelocity.Y,s.InertialVelocity.Z):Vector3d.zero,
                Surface=s!=null?new Vector3d(s.SurfaceVelocity.X,s.SurfaceVelocity.Y,s.SurfaceVelocity.Z):Vector3d.zero,
                Gravity=s!=null?(float)s.Environment.Gravity:9.81f });
        }
        void Update()
        {
            if(pool==null) return;
            try
            {
                EffectsApi.Refresh();
                Recolours.Tick();
                Lightning.Enabled=settings.Lightning&&settings.OwnExplosions;
                BlastClouds.Tick();
                Canopies.Tick();
                Lightning.Tick();
                if(settings.Structure!=structure&&pool.Quiet) Rebuild();
                bool drawing=!(MapView.MapIsEnabled||TimeWarp.CurrentRate>4);
                // (watching BDArmory even with the effects off: VEFX's explosions under BDNukes are still taken away)
                if(combat!=null) combat.SetActive(drawing,false);
                CombatBridge.Detonation d;
                int n=0;
                while(combat!=null&&n++<16&&combat.Next(out d)) Detonate(d);
                if(TimeWarp.CurrentRate>4||!settings.Enabled) { pending.Clear(); pool.Clear(); return; }
                if(MapView.MapIsEnabled) pending.Clear();
                // (started here rather than in KSP's part callback: a crash's many parts in one frame)
                int started=0;
                for(;started<pending.Count&&started<8;started++)
                {
                    Pending p=pending[started];
                    pool.Spawn(p.Plan,p.Where,p.Up,p.Inertial,p.Surface,p.OnSurface,p.Gravity,p.Body,++seed*2654435761u);
                }
                pending.RemoveRange(0,started);
                pool.Tick(Time.deltaTime);
            }
            catch(Exception ex) { Fail(ex); pending.Clear(); if(pool!=null) pool.Clear(); }
        }
        void Suppress(Vector3 at,float radius,bool nuclear,string why)
        {
            if(!VefxLive.Available) return;
            zones.Add(new Zone { At=at, Radius=radius, Until=Time.time+4, Nuclear=nuclear, Why=why });
        }
        // After VEFX's Update (it starts its explosions there), before anything is drawn: VEFX's explosions started inside a
        // zone are cleared the frame they appear.
        void LateUpdate()
        {
            if(zones.Count==0) return;
            try
            {
                float now=Time.time;
                zones.RemoveAll(z=>now>=z.Until);
                if(zones.Count==0) return;
                VefxLive.Find(live);
                for(int i=0;i<live.Count;i++)
                    for(int k=0;k<zones.Count;k++)
                    {
                        Zone z=zones[k];
                        if(live[i].Age>4.5f||(z.Nuclear&&!live[i].Nuclear)||(live[i].At-z.At).sqrMagnitude>z.Radius*z.Radius) continue;
                        VefxLive.Clear(live[i].Slot); vefxRemoved++;
                        if(vefxRemoved<=6) Debug.Log("[VFXR] VEFX's "+(live[i].Nuclear?"nuclear ":"")+"explosion "+Vector3.Distance(live[i].At,z.At).ToString("0")+" m from the blast taken away: "+z.Why);
                        break;
                    }
            }
            catch(Exception ex) { Fail(ex); zones.Clear(); }
        }
        // BDArmory set off a weapon: a tagged one gets its look's extras over VEFX's (or BDArmory's) blast.
        void Detonate(CombatBridge.Detonation d)
        {
            combatSeen++;
            if(d.Hit) return;
            bool nuclear=d.Info.Kind==WarheadKind.Nuke;
            string look=EffectsApi.LookNear(d.Position,nuclear?250f:40f);
            // 1.1.0: VEFX draws every BDArmory explosion; where another mod draws its own, VEFX's is taken away.
            float fireball=(float)Extras.WarheadFireball(d.Info,Extras.Burnable(d.Info));
            if(look=="none") { Suppress(d.Position,Mathf.Max(nuclear?2000:60,3*fireball),nuclear,"EffectsApi look none"); Note(d,"VEFX's explosion taken away (look none)"); return; }
            if(nuclear&&string.IsNullOrEmpty(look)&&Upstream.BDNukesOn)
            { Suppress(d.Position,Mathf.Max(2000,3*fireball),true,"drawn by BDNukes"); Note(d,"left to BDNukes (VEFX's explosion taken away)"); return; }
            if(!settings.Enabled) return;
            if(look!="mushroom"&&look!="antimatter") return;
            CelestialBody body=FlightGlobals.currentMainBody;
            if(body==null) return;
            Vector3d radial=(Vector3d)d.Position-body.position;
            Vector3 up=(Vector3)radial.normalized, at=d.Position, below;
            double altitude=radial.magnitude-body.Radius;
            double pressure=body.atmosphere?body.GetPressure(Math.Max(altitude,0)):0;
            double density=pressure>0?body.GetDensity(pressure,body.GetTemperature(Math.Max(altitude,0))):0;
            float air=(float)Numbers.Clamp(1-Math.Exp(-density/0.35),0,1);
            double kt=nuclear?d.Info.TntKg/1e6:0;
            float ball=(float)Extras.WarheadFireball(d.Info,Extras.Burnable(d.Info));
            bool ground=SnapshotReader.GroundBelow(d.Position+up*2,up,Mathf.Max(ball,4)+2,out below);
            if(ground) at=below;
            // 1.2: its own explosion (BlastCloud) in place of VEFX's, which is taken away (VGFX's ground effects stay).
            if(settings.OwnExplosions&&BlastClouds.Available)
            {
                var cloud=new BlastCloudPlan { Look=look=="mushroom"?CloudLook.Mushroom:CloudLook.Antimatter, Kilotons=d.Info.TntKg/1e6, Air=air,
                    Height=ground?Vector3.Distance(d.Position,below):1e9, Seed=(float)((++seed%997)*0.731),
                    Altitude=altitude, ScaleHeight=AirProfile.ScaleHeight(body,altitude), Tropopause=AirProfile.Tropopause(body),
                    AirTop=body.atmosphere?body.atmosphereDepth:1e9 };
                // (1.3.1) the Mushroom Bomb's cap stops at the weather's cloud deck and spreads into its lingering one there
                double deckMid=0, deckThick=0; string deckFrom=null;
                if(look=="mushroom"&&body.atmosphere) { EveClouds.Deck(body,out deckMid,out deckThick,out deckFrom); cloud.Ceiling=deckMid; }
                Suppress(d.Position,Mathf.Max(nuclear?800:60,3*(float)cloud.Fireball),nuclear,"drawn as its own "+look+" explosion");
                // (1.3) the Mushroom Bomb leaves a dark deck that spreads out and stays for days; (1.3.4) its own cloud hangs on for a day
                bool lingers=look=="mushroom"&&!cloud.Space&&body.atmosphere&&settings.LingeringClouds&&Canopies.Available;
                double dayLength=KSPUtil.dateTimeFormatter!=null?KSPUtil.dateTimeFormatter.Day:21600;
                if(lingers) cloud.LingerSeconds=dayLength;
                BlastClouds.Add(cloud,d.Position,body);
                if(lingers)
                {
                    var deck=CanopyPlan.ForCloud(cloud,body.Radius,dayLength,deckMid,deckThick);
                    deck.Cloud=cloud; deck.CloudShown=true;
                    Debug.Log("[VFXR] Lingering cloud's height from the "+deckFrom);
                    deck.Body=body.bodyName; deck.Lat=body.GetLatitude(d.Position); deck.Lon=body.GetLongitude(d.Position);
                    deck.StartUT=Planetarium.GetUniversalTime();
                    Canopies.Add(deck);
                }
                Note(d,"its own "+look+" explosion");
                return;
            }
            string why=!settings.OwnExplosions?"own explosions switched off":"own explosion unavailable: "+(pool!=null?pool.Status:"no effects pool");
            Debug.Log("[VFXR] "+look+" explosion recoloured instead of drawn as its own ("+why+")");
            if(look=="mushroom")
            {
                if(settings.Recolours) { Recolours.Add(at,up,kt,nuclear?0:ball,air,Recolours.MushroomGreen,Recolours.MushroomSmoke,0.55f,nuclear?180:40); recolours++; }
                Note(d,"turned green");
                return;
            }
            if(settings.Recolours&&air>0.05f) { Recolours.Add(at,up,kt,nuclear?0:ball,air,Recolours.AntimatterViolet,default(Color),0,0); recolours++; }
            ExtrasPlan plan=Extras.ForLook(look,d.Info,air);
            if(plan!=null)
            {
                double gravity=body.gravParameter/Math.Max(1,radial.sqrMagnitude);
                Vector3d frame=Krakensbane.GetFrameVelocity();
                Vector3d rotating=body.inverseRotation?Vector3d.zero:body.getRFrmVel(d.Position);
                pending.Add(new Pending { Plan=plan, Where=at, Up=up, Body=body, OnSurface=ground, Gravity=(float)gravity,
                    Inertial=frame+rotating, Surface=Vector3d.zero });
                lookExtras++;
            }
            Note(d,"antimatter glow");
        }
        int notes;
        void Note(CombatBridge.Detonation d,string outcome)
        {
            if(notes++>=12) return;
            Debug.Log("[VFXR] Tagged explosion: "+d.Info.Kind+" "+d.Info.TntKg.ToString("0.###")+" kg TNT, weapon '"+(d.Weapon??"?")+"' -> "+outcome);
        }

        // ---------------- Test (the settings window) ----------------
        internal static bool CanTest { get { return active!=null&&active.pool!=null&&active.settings.Enabled&&!MapView.MapIsEnabled&&TimeWarp.CurrentRate<=4; } }
        // 0 antimatter, 1 Graviolium, 2 battery, 3 lithium: the extras alone, 120 m in front of the camera (or on the ground
        // there), without an explosion under them.
        internal static bool Test(int kind) { return active!=null&&active.TestExtras(kind); }
        bool TestExtras(int kind)
        {
            if(!CanTest) return false;
            try
            {
                Camera cam=FlightCamera.fetch!=null?FlightCamera.fetch.mainCamera:null;
                CelestialBody body=FlightGlobals.currentMainBody;
                if(cam==null||body==null) return false;
                Vector3 point; RaycastHit hit; bool ground=false;
                if(Physics.Raycast(cam.transform.position,cam.transform.forward,out hit,1500,SnapshotReader.SurfaceMask(),QueryTriggerInteraction.Ignore)&&
                    hit.collider!=null&&hit.collider.GetComponentInParent<Part>()==null) { point=hit.point; ground=true; }
                else point=cam.transform.position+cam.transform.forward*120;
                Vector3d radial=(Vector3d)point-body.position;
                Vector3 up=(Vector3)radial.normalized;
                double altitude=radial.magnitude-body.Radius;
                double pressure=body.atmosphere?body.GetPressure(Math.Max(altitude,0)):0;
                double density=pressure>0?body.GetDensity(pressure,body.GetTemperature(Math.Max(altitude,0))):0;
                double air=Numbers.Clamp(1-Math.Exp(-density/0.35),0,1);
                ExtrasPlan plan;
                switch(kind)
                {
                    case 0: plan=new ExtrasPlan { Exotic=ExoticKind.Antimatter, Units=0.5, Air=air,
                        Fireball=Extras.WarheadFireball(Exotic.AntimatterWarhead(0.5),Exotic.AntimatterTntKg(0.5)*1.5) }; break;
                    case 1: plan=new ExtrasPlan { Exotic=ExoticKind.Graviolium, Units=200, Air=air }; break;
                    case 3: plan=new ExtrasPlan { Exotic=ExoticKind.Lithium, Units=100, Kg=53.4, Air=air, Sparks=Exotic.LithiumSparks(53.4),
                        Fireball=Extras.WarheadFireball(Exotic.LithiumWarhead(53.4),Extras.Burnable(Exotic.LithiumWarhead(53.4))) }; break;
                    default: plan=new ExtrasPlan { Battery=true, Air=air, Sparks=Exotic.BatterySparks(4000), Fireball=Extras.FuelFireball(16) }; break;
                }
                if(plan.Exotic==ExoticKind.Antimatter&&settings.Recolours&&air>0.05)
                    Recolours.Add(point,up,0,(float)Math.Max(plan.Fireball,2),(float)air,Recolours.AntimatterViolet,default(Color),0,0);
                Vector3d frame=Krakensbane.GetFrameVelocity();
                Vector3d rotating=body.inverseRotation?Vector3d.zero:body.getRFrmVel(point);
                pending.Add(new Pending { Plan=plan, Where=point, Up=up, Body=body, OnSurface=ground, Gravity=(float)(body.gravParameter/Math.Max(1,radial.sqrMagnitude)),
                    Inertial=frame+rotating, Surface=Vector3d.zero });
                Debug.Log("[VFXR] Test: "+(kind==0?"antimatter":kind==1?"Graviolium":kind==3?"lithium":"battery")+" extras");
                return true;
            }
            catch(Exception ex) { Fail(ex); return false; }
        }

        void Rebuild()
        {
            try
            {
                structure=settings.Structure;
                pool.Dispose(); pool=null;
                pool=new ExtrasPool(settings);
                Debug.Log("[VFXR] Effect pool rebuilt for the new settings ("+structure+").");
            }
            catch(Exception ex) { Fail(ex); }
        }
        void OnOriginShift(Vector3d shift,Vector3d nonFrame)
        {
            Vector3 by=(Vector3)shift;
            for(int i=0;i<pending.Count;i++) { Pending p=pending[i]; p.Where-=by; pending[i]=p; }
            for(int i=0;i<zones.Count;i++) { Zone z=zones[i]; z.At-=by; zones[i]=z; }
            if(combat!=null) combat.Shift(by);
            Recolours.Shift(by);
            cache.Shift(SnapshotReader.Value(shift));
            if(pool!=null) pool.Shift(by);
            EffectsApi.Shift(by);
        }
        void Fail(Exception ex)
        {
            failures++;
            if(failures==1) Debug.LogError("[VFXR] "+ex);
            else if(failures<=3) Debug.LogError("[VFXR] "+ex.GetType().Name+": "+ex.Message);
        }
        void OnDestroy()
        {
            if(active==this) active=null;
            EffectsApi.Clear();
            Recolours.Clear();
            if(subscribed)
            {
                GameEvents.onPartWillDie.Remove(OnWillDie); GameEvents.onPartDie.Remove(OnDie);
                GameEvents.onFloatingOriginShift.Remove(OnOriginShift); subscribed=false;
            }
            if(combat!=null) { try { combat.Dispose(); } catch(Exception ex) { Fail(ex); } combat=null; }
            if(pool!=null)
            {
                Debug.Log("[VFXR] Flight: "+partExtras+" parts and "+lookExtras+" tagged weapons drew extras ("+pool.Spawned+" effects, "+recolours+" recolours); "+combatSeen+" combat explosions seen; "+vefxRemoved+" of VEFX's explosions taken away; "+failures+" errors.");
                try { pool.Dispose(); } catch(Exception ex) { Fail(ex); }
                pool=null;
            }
        }
    }
}
