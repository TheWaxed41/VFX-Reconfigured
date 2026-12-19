using System;
using UnityEngine;
using VFXReconfigured.Core;
namespace VFXReconfigured.Rendering
{
    // VFX Reconfigured 1.0: one event's extras (ExtrasPlan) drawn over the explosion VEFX draws: the exotic glows and the
    // lens (ExoticFx), the sparks (SparkJets) and their sound (SparkSound), and the light of the glow. It drifts as VEFX's
    // gas does: on the ground it stays put on the surface; in the air the gas gives up the vehicle's speed to the air, in
    // vacuum it keeps it.
    internal sealed class ExtrasInstance
    {
        internal readonly GameObject Root;
        readonly ExoticFx exotic;
        readonly SparkJets sparks;
        readonly SparkSound sound;
        readonly Light light;
        ExtrasPlan plan;
        float age, air;
        bool active, surface, lightAllowed;
        Vector3d inertialVelocity, airVelocity; double gasRate;
        CelestialBody body; double latitude, longitude, altitude;
        internal bool Active { get { return active; } }
        internal float Age { get { return age; } }
        internal float LightWanted { get; private set; }
        internal ExtrasInstance(int index,AddonAssets assets,int particles)
        {
            Root=new GameObject("VFXR extras "+index); Root.layer=EffectLayer.Value;
            exotic=new ExoticFx(Root.transform,assets);
            sparks=new SparkJets(Root.transform,assets.Glow,assets.Cloud,particles);
            sound=new SparkSound(Root.transform);
            var lightObject=new GameObject("VFXR light"); lightObject.layer=EffectLayer.Value; lightObject.transform.SetParent(Root.transform,false);
            light=lightObject.AddComponent<Light>(); light.type=LightType.Point; light.shadows=LightShadows.None; light.enabled=false;
            // (not on scaled space, layers 9 and 10: seen from far out, a light's kilometres of range lit a whole planet)
            light.cullingMask=~((1<<9)|(1<<10));
            Root.SetActive(false);
        }
        // at: the blast point; up: the local vertical; surface: on the ground or water (it stays there).
        internal void Begin(ExtrasPlan p,Vector3 at,Vector3 up,Vector3d inertial,Vector3d surfaceVelocity,bool onSurface,float gravity,CelestialBody b,uint seed)
        {
            Clear();
            plan=p; active=true; age=0; surface=onSurface; air=(float)Numbers.Clamp(p.Air,0,1); body=b;
            Root.transform.position=at; Root.transform.rotation=Quaternion.FromToRotation(Vector3.up,up);
            Root.SetActive(true);
            inertialVelocity=inertial; airVelocity=inertial-surfaceVelocity;
            double gasTime=Reentry.GasTime(air,p.Fireball);
            gasRate=double.IsInfinity(gasTime)?0:1/gasTime;
            if(surface&&body!=null) { latitude=body.GetLatitude(at); longitude=body.GetLongitude(at); altitude=body.GetAltitude(at); }
            float? floor=null;
            if(!surface&&air>0.3f)
            {
                Vector3 below;
                if(Ksp.SnapshotReader.GroundBelow(at,up,1500,out below)) floor=-Vector3.Distance(at,below);
                if(body!=null&&body.ocean) { float sea=-(float)body.GetAltitude(at); if(!floor.HasValue||sea>floor.Value) floor=sea; }
            }
            exotic.Begin(p,(float)p.Fireball,air,seed);
            sparks.Begin(new SparkContext { Spec=p.Sparks, Surface=surface, Air=air, Gravity=gravity, Floor=floor, Seed=seed });
            sound.Begin(p,seed);
            light.enabled=false; light.intensity=0; LightWanted=0;
        }
        // dt: this frame's time for this effect (already slowed by a time zone); false once it is over.
        internal bool Tick(float dt,float clock)
        {
            if(!active) return false;
            age+=dt;
            if(!surface)
            {
                Vector3d frame=Krakensbane.GetFrameVelocity();
                Vector3d gas=airVelocity+(inertialVelocity-airVelocity)*Math.Exp(-gasRate*age);
                Root.transform.position+=(Vector3)(gas-frame)*Time.deltaTime;
            }
            else if(body!=null) Root.transform.position=(Vector3)body.GetWorldSurfacePosition(latitude,longitude,altitude);
            sparks.SetClock(clock);
            sparks.Tick(age,dt);
            exotic.Tick(age);
            sound.Tick(age);
            float want=exotic.LightBoost;
            if(want>0.01f) { light.color=exotic.LightColour; light.range=Mathf.Min(exotic.LightRange,12000); }
            light.intensity=want;
            LightWanted=want>0.03f?want:0;
            light.enabled=lightAllowed&&LightWanted>0;
            float limit=Mathf.Max(exotic.End+1,sparks.Horizon);
            if(age>limit||(!exotic.Alive(age)&&!sparks.Alive&&age>2)) { Clear(); return false; }
            return true;
        }
        internal void AllowLight(bool allow) { lightAllowed=allow&&active; light.enabled=lightAllowed&&LightWanted>0; }
        internal void ShowFor(Camera cam) { if(active) exotic.ShowFor(cam); }
        internal void Shift(Vector3 offset) { if(active&&!surface) Root.transform.position-=offset; }
        internal int Particles { get { return active?sparks.Count:0; } }
        internal void Clear()
        {
            if(exotic!=null) exotic.Clear();
            if(sparks!=null) sparks.Clear();
            if(sound!=null) sound.Stop();
            active=false; plan=null; LightWanted=0; lightAllowed=false;
            if(light!=null) light.enabled=false;
            if(Root!=null) Root.SetActive(false);
        }
        internal void Destroy() { Clear(); if(Root!=null) UnityEngine.Object.Destroy(Root); }
    }

    // The slots, the flight camera's hooks (each glow drawn for the flight camera only; the lens, the flashes, the
    // tinting spheres, recolours and glowing volumes in one command buffer: LensPass) and the light budget.
    internal sealed class ExtrasPool : IDisposable
    {
        readonly ExtrasInstance[] slots;
        readonly AddonAssets assets;
        readonly AddonSettings settings;
        readonly int[] order;
        bool hooked;
        int next;
        internal int Spawned, Replaced;
        internal string Status { get { return assets.Status; } }
        internal ExtrasPool(AddonSettings s)
        {
            settings=s;
            CameraRig.Setup();
            assets=new AddonAssets();
            slots=new ExtrasInstance[Mathf.Clamp(s.MaxEffects,1,32)];
            order=new int[slots.Length];
            try { for(int i=0;i<slots.Length;i++) slots[i]=new ExtrasInstance(i,assets,s.ParticlesPerEffect); }
            catch { Dispose(); throw; }
            LensPass.Material=assets.Lens; LensPass.GlowMaterial=assets.ExoticGlow; LensPass.TintMaterial=assets.TintSphere; BlastClouds.Material=assets.BlastCloud; Canopies.Material=assets.BlastCanopy; Lightning.Material=assets.Bolt; if(assets.BlastCloud!=null||assets.BlastCanopy!=null) { CloudNoise.Prewarm(); Thunder.Prewarm(); }
            Camera.onPreCull+=OnPreCull; hooked=true;
        }
        // A free slot, or the oldest one.
        internal bool Spawn(ExtrasPlan plan,Vector3 at,Vector3 up,Vector3d inertial,Vector3d surfaceVelocity,bool surface,float gravity,CelestialBody body,uint seed)
        {
            if(plan==null||!plan.Active) return false;
            Camera cam=FlightCamera.fetch!=null?FlightCamera.fetch.mainCamera:Camera.main;
            if(cam!=null&&Vector3.Distance(cam.transform.position,at)>Reach(plan)) return false;
            int pick=-1; float oldest=-1;
            for(int k=0;k<slots.Length;k++)
            {
                int i=(next+k)%slots.Length;
                if(!slots[i].Active) { pick=i; break; }
                if(slots[i].Age>oldest) { oldest=slots[i].Age; pick=i; }
            }
            if(pick<0) return false;
            if(slots[pick].Active) Replaced++;
            next=(pick+1)%slots.Length;
            CameraRig.Refresh();
            slots[pick].Begin(plan,at,up,inertial,surfaceVelocity,surface,gravity,body,seed);
            Spawned++;
            return true;
        }
        // How far an effect is still worth drawing: its glow's size makes a big one visible from afar.
        double Reach(ExtrasPlan plan)
        {
            double glow=Math.Max(plan.Fireball,1)*(plan.Exotic==ExoticKind.Antimatter?12:plan.Exotic==ExoticKind.Graviolium?Exotic.LensRadius(plan.Units)/Math.Max(plan.Fireball,1):4);
            return Math.Max(settings.Distance,Math.Min(glow*40,200000));
        }
        internal void Tick(float dt)
        {
            int lights=0;
            for(int i=0;i<slots.Length;i++)
            {
                ExtrasInstance s=slots[i];
                if(!s.Active) continue;
                float zone=EffectsApi.ScaleAt(s.Root.transform.position);
                s.Tick(dt*zone,zone);
            }
            // The brightest lights only (most of them a frame or two).
            int n=0;
            for(int i=0;i<slots.Length;i++) if(slots[i].Active&&slots[i].LightWanted>0) order[n++]=i;
            Array.Sort(order,0,n,new ByLight(slots));
            for(int k=0;k<slots.Length;k++) slots[k].AllowLight(false);
            for(int k=0;k<n;k++) if(settings.Lighting&&lights<settings.MaxLights) { slots[order[k]].AllowLight(true); lights++; }
            if(AnyDrawn) CameraRig.RequestDepth(true,false);
        }
        sealed class ByLight : System.Collections.Generic.IComparer<int>
        {
            readonly ExtrasInstance[] s; internal ByLight(ExtrasInstance[] slots) { s=slots; }
            public int Compare(int a,int b) { return s[b].LightWanted.CompareTo(s[a].LightWanted); }
        }
        // Something of ours needs the scene's depth this frame (the glows, tints and volumes are cut by it).
        bool AnyDrawn { get { if(LensPass.Busy||BlastClouds.Count>0||Canopies.Any) return true; for(int i=0;i<slots.Length;i++) if(slots[i].Active) return true; return false; } }
        internal bool Quiet { get { for(int i=0;i<slots.Length;i++) if(slots[i].Active) return false; return true; } }
        internal int Active { get { int n=0; for(int i=0;i<slots.Length;i++) if(slots[i].Active) n++; return n; } }
        static readonly int EveCloudImageId=Shader.PropertyToID("scattererReconstructedCloud"), EveCloudDistanceId=Shader.PropertyToID("historyDistance");
        static readonly int CloudOccId=Shader.PropertyToID("_VfxrCloudOcc"), CloudDistId=Shader.PropertyToID("_VfxrCloudDist"),
            CloudLoId=Shader.PropertyToID("_VfxrCloudLo"), CloudHiId=Shader.PropertyToID("_VfxrCloudHi"), DeckLoId=Shader.PropertyToID("_VfxrDeckLo"),
            DeckHiId=Shader.PropertyToID("_VfxrDeckHi"), EyeUpId=Shader.PropertyToID("_VfxrEyeUp"), PlanetRadiusId=Shader.PropertyToID("_VfxrPlanetRadius");
        void OnPreCull(Camera cam)
        {
            try
            {
                if(!CameraRig.IsFlight(cam)) return;
                for(int i=0;i<slots.Length;i++) slots[i].ShowFor(cam);
                BlastClouds.PreCull(cam);
                if(cam!=CameraRig.Near) return;
                Clouds(cam);
                LensPass.PreCull(cam);
            }
            catch(Exception ex) { Debug.LogWarning("[VFXR] Camera hook: "+ex.GetType().Name+": "+ex.Message); }
        }
        // EVE's clouds in front of a glow hide it (CloudHide.cginc): its cloud image and distance, and the layers' heights.
        static void Clouds(Camera cam)
        {
            CelestialBody body=FlightGlobals.currentMainBody;
            Ksp.CloudLayers.Refresh(body);
            bool image=Ksp.CloudLayers.Known&&body!=null&&Shader.GetGlobalTexture(EveCloudImageId)!=null;
            Shader.SetGlobalFloat(CloudOccId,image?1:0);
            if(!image) return;
            Shader.SetGlobalFloat(CloudDistId,Shader.GetGlobalTexture(EveCloudDistanceId)!=null?1:0);
            Vector3d up=(Vector3d)cam.transform.position-body.position; double r=up.magnitude; up=r>0?up/r:Vector3d.up;
            Shader.SetGlobalVector(CloudLoId,Ksp.CloudLayers.Lo); Shader.SetGlobalVector(CloudHiId,Ksp.CloudLayers.Hi);
            Shader.SetGlobalVector(DeckLoId,Ksp.CloudLayers.DeckLo); Shader.SetGlobalVector(DeckHiId,Ksp.CloudLayers.DeckHi);
            Shader.SetGlobalVector(EyeUpId,new Vector4((float)up.x,(float)up.y,(float)up.z,(float)(r-body.Radius)));
            Shader.SetGlobalVector(PlanetRadiusId,new Vector4((float)body.Radius,0,0,0));
        }
        internal void Shift(Vector3 offset) { for(int i=0;i<slots.Length;i++) slots[i].Shift(offset); }
        internal void Clear() { for(int i=0;i<slots.Length;i++) if(slots[i]!=null) slots[i].Clear(); }
        public void Dispose()
        {
            if(hooked) { Camera.onPreCull-=OnPreCull; hooked=false; }
            if(slots!=null) for(int i=0;i<slots.Length;i++) if(slots[i]!=null) slots[i].Destroy();
            LensPass.Dispose();
            BlastClouds.Dispose(); Canopies.Dispose(); Lightning.Dispose();
            if(assets!=null) assets.Dispose();
        }
    }
}
