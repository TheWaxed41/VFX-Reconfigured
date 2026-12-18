using System.Collections.Generic;
using UnityEngine;
using VFXReconfigured.Core;
namespace VFXReconfigured.Rendering
{
    // VFX Reconfigured: a stream of sparks, flames and smoke after a blast (SparkSpec: venting battery cells one jet after
    // another, burning lithium throwing molten droplets all round), drawn over the explosion VEFX draws itself. Taken from
    // VFX Reconfigured 0.x's spark jets (BlastParticles), unchanged in look: long motion-blurred streaks, white-hot cooling
    // to orange and red, falling and bouncing off the ground; flames as each jet bursts out; grey-white smoke.
    internal struct SparkContext
    {
        internal SparkSpec Spec;
        internal bool Surface;      // on the ground or water: sprites lifted clear of it, sparks bounce on it
        internal float Air, Gravity;
        internal float? Floor;      // ground under a blast in the air (local height), null when out of reach
        internal uint Seed;
    }
    internal sealed class SparkJets
    {
        readonly ParticleSystem fire, smoke, jetSparks;
        readonly Transform sparkGround;
        readonly Vector3[] jetDirs=new Vector3[8];
        SparkContext c; SparkSpec spark;
        VisualRandom random;
        Vector3 wind;
        float sparkAcc, flameAcc, smokeAcc; int jetsOut;
        bool active;
        internal float Horizon { get; private set; }
        internal SparkJets(Transform root,Material glow,Material cloud,int particles)
        {
            fire=System(root,"spark flames",glow,particles);
            smoke=System(root,"spark smoke",cloud,particles);
            jetSparks=System(root,"spark jets",glow,Mathf.Clamp(particles*12,1000,4000));
            Render(jetSparks,ParticleSystemRenderMode.Stretch,0.035f);
            jetSparks.GetComponent<ParticleSystemRenderer>().minParticleSize=0.002f;
            ParticleSystem.NoiseModule jetNoise=jetSparks.noise; jetNoise.enabled=false;
            ParticleSystem.SizeOverLifetimeModule jetSize=jetSparks.sizeOverLifetime;
            jetSize.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,1),new Keyframe(1,0.45f)));
            ParticleSystem.ColorOverLifetimeModule jetFade=jetSparks.colorOverLifetime;
            Gradient jetGradient=new Gradient(); jetGradient.SetKeys(
                new[]{new GradientColorKey(new Color(1,1,0.95f),0),new GradientColorKey(new Color(1,0.85f,0.6f),0.35f),new GradientColorKey(new Color(1,0.55f,0.4f),1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(1,0.6f),new GradientAlphaKey(0,1)});
            jetFade.color=jetGradient;
            var ground=new GameObject("spark ground"); ground.layer=EffectLayer.Value; ground.transform.SetParent(root,false);
            sparkGround=ground.transform;
        }
        static void Render(ParticleSystem p,ParticleSystemRenderMode mode,float velocityScale)
        {
            ParticleSystemRenderer r=p.GetComponent<ParticleSystemRenderer>();
            r.renderMode=mode; r.lengthScale=1; r.velocityScale=velocityScale;
        }
        static ParticleSystem System(Transform parent,string name,Material material,int capacity)
        {
            GameObject go=new GameObject(name); go.layer=EffectLayer.Value; go.transform.SetParent(parent,false);
            ParticleSystem p=go.AddComponent<ParticleSystem>(); p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main=p.main; main.playOnAwake=false; main.loop=false; main.duration=15;
            main.simulationSpace=ParticleSystemSimulationSpace.Local; main.maxParticles=capacity;
            main.startSpeed=0; main.startLifetime=1; main.gravityModifier=0;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            p.useAutoRandomSeed=false; p.randomSeed=1;
            ParticleSystem.EmissionModule emission=p.emission; emission.enabled=false;
            ParticleSystem.ShapeModule shape=p.shape; shape.enabled=false;
            ParticleSystem.CollisionModule collision=p.collision; collision.enabled=false;
            ParticleSystem.NoiseModule noise=p.noise; noise.enabled=true; noise.strength=0.2f; noise.frequency=0.6f;
            ParticleSystem.ColorOverLifetimeModule fade=p.colorOverLifetime; fade.enabled=true;
            Gradient gradient=new Gradient(); gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,0.04f),new GradientAlphaKey(0.65f,0.5f),new GradientAlphaKey(0,1)});
            fade.color=gradient;
            ParticleSystem.SizeOverLifetimeModule size=p.sizeOverLifetime; size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,0.6f),new Keyframe(0.7f,1.4f),new Keyframe(1,1.8f)));
            ParticleSystemRenderer r=p.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial=material;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows=false;
            return p;
        }
        IEnumerable<ParticleSystem> Roots() { yield return fire; yield return smoke; yield return jetSparks; }

        internal void Begin(SparkContext context)
        {
            Clear(); c=context; active=true; spark=c.Spec;
            random=new VisualRandom(c.Seed);
            fire.randomSeed=c.Seed+1; smoke.randomSeed=c.Seed+2; jetSparks.randomSeed=c.Seed+3;
            foreach(ParticleSystem p in Roots()) p.Play();
            // A light breeze for the smoke (the explosion's own wind is VEFX's).
            float a=random.Next()*Mathf.PI*2, w=(0.5f+1.5f*random.Next())*c.Air;
            wind=new Vector3(Mathf.Cos(a)*w,0,Mathf.Sin(a)*w);
            sparkAcc=0; flameAcc=0; smokeAcc=0; jetsOut=0; Horizon=2;
            if(spark==null) return;
            // Falling (gravity along the blast's up), slowed by the air, bouncing off the ground.
            float air=c.Air;
            ParticleSystem.ForceOverLifetimeModule fall=jetSparks.forceOverLifetime;
            fall.enabled=true; fall.space=ParticleSystemSimulationSpace.Local; fall.x=0; fall.z=0;
            fall.y=c.Surface||air>0.02f?-c.Gravity*0.9f:0;
            ParticleSystem.LimitVelocityOverLifetimeModule slow=jetSparks.limitVelocityOverLifetime;
            slow.enabled=air>0.05f; slow.limit=1e5f; slow.dampen=0; slow.drag=0.5f*air;
            slow.multiplyDragByParticleSize=false; slow.multiplyDragByParticleVelocity=false;
            float? ground=c.Surface?0f:(c.Floor.HasValue&&air>0.3f?c.Floor:null);
            ParticleSystem.CollisionModule hit=jetSparks.collision; hit.enabled=ground.HasValue;
            if(ground.HasValue)
            {
                sparkGround.localPosition=new Vector3(0,ground.Value,0); sparkGround.localRotation=Quaternion.identity;
                hit.type=ParticleSystemCollisionType.Planes; hit.SetPlane(0,sparkGround);
                hit.bounce=0.4f; hit.dampen=0.4f; hit.lifetimeLoss=0.2f; hit.radiusScale=0.3f;
            }
            for(int j=0;j<jetDirs.Length;j++)
            {
                // (up and out: the jets shoot high)
                Vector3 d=random.Direction(); d.y=Mathf.Abs(d.y)*0.6f+0.5f;
                jetDirs[j]=d.normalized;
            }
            Horizon=(float)(spark.End+spark.Life*1.5)+(spark.SmokeRate>0?6:1);
        }
        static Color C(Vec3 v,float a) { return new Color((float)v.X,(float)v.Y,(float)v.Z,a); }
        internal void Tick(float age,float dt)
        {
            if(!active||spark==null) return;
            SparkSpec s=spark;
            float t=age-(float)s.Start, length=(float)s.Seconds;
            if(t<0||t>length) return;
            float level=1-0.6f*t/length, jet=1;
            Vector3 dir=Vector3.up;
            if(s.Jets>0)
            {
                // One cell after another: each jet bursts out with a pop, roars, sputters and dies.
                float seg=length/s.Jets; int j=Mathf.Min((int)(t/seg),s.Jets-1); float u=(t-j*seg)/seg;
                dir=jetDirs[j%jetDirs.Length];
                if(j>=jetsOut)
                {
                    jetsOut=j+1;
                    if(s.PopFlash>0)
                    {
                        float pop=(float)s.PopFlash*(1.5f+random.Next());
                        Emit(fire,Lift(dir*pop*0.2f,pop),Vector3.zero,pop,0.12f,new Color(1,0.85f,0.6f,0.9f));
                    }
                }
                jet=Mathf.Clamp01(u*8)*Mathf.Clamp01((1-u)*4)*(0.55f+0.45f*random.Next());
            }
            sparkAcc+=dt*(float)s.Rate*level*jet;
            int budget=250;
            while(sparkAcc>=1&&budget-->0)
            {
                sparkAcc-=1;
                Vector3 d;
                if(s.Jets>0) d=(dir+random.Direction()*(float)s.Spread).normalized;
                else { d=random.Direction(); d.y=Mathf.Abs(d.y)*0.8f+0.4f; d.Normalize(); }   // (molten droplets thrown up and out)
                float v=(float)s.Speed*(0.6f+0.6f*random.Next());
                Emit(jetSparks,Lift(d*0.1f,0.05f),d*v,(float)s.Size*(0.6f+0.8f*random.Next()),(float)s.Life*(0.5f+random.Next()),
                    Color.Lerp(C(s.Hot,1),C(s.Cool,1),random.Next()*random.Next()));
            }
            if(sparkAcc>=1) sparkAcc=0;
            flameAcc+=dt*(float)s.FlameRate*level*(s.Jets>0?jet:1);
            while(flameAcc>=1)
            {
                flameAcc-=1;
                Vector3 d=s.Jets>0?(dir+random.Direction()*(float)s.Spread*1.5f).normalized:Upward(random.Direction())*0.4f+Vector3.up*0.6f;
                float size=(float)s.FlameSize*(0.6f+0.6f*random.Next());
                if(s.Jets>0) size*=0.7f+0.8f*random.Next();
                Emit(fire,Lift(d*size*(s.Jets>0?0.6f+1.6f*random.Next():0.6f),size),d*(float)s.Speed*(s.Jets>0?0.25f:0.3f)+Vector3.up*0.5f,size,0.25f+0.2f*random.Next(),C(s.Flame,0.75f*level));
            }
            smokeAcc+=dt*(float)s.SmokeRate*level;
            while(smokeAcc>=1)
            {
                smokeAcc-=1;
                Vector3 d=s.Jets>0?dir:Upward(random.Direction())*0.3f+Vector3.up*0.7f;
                float size=(float)s.SmokeSize*(0.7f+0.6f*random.Next());
                Emit(smoke,Lift(d*(float)s.FlameSize,size),d*1.2f+Vector3.up*(1+random.Next())+wind*0.4f,size,3+2*random.Next(),C(s.Smoke,(float)s.SmokeAlpha));
            }
        }
        // Lift sprites by half their height to avoid clipping against the ground.
        Vector3 Lift(Vector3 local,float size) { if(c.Surface) local.y=Mathf.Max(local.y,0)+size*0.5f; return local; }
        Vector3 Upward(Vector3 d) { if(c.Surface&&d.y<0) d.y=-d.y; return d; }
        static void Emit(ParticleSystem p,Vector3 position,Vector3 velocity,float size,float lifetime,Color color)
        {
            ParticleSystem.EmitParams ep=new ParticleSystem.EmitParams(); ep.position=position; ep.velocity=velocity;
            ep.startSize=size; ep.startLifetime=lifetime; ep.startColor=color; p.Emit(ep,1);
        }
        internal bool Alive
        {
            get
            {
                if(!active) return false;
                foreach(ParticleSystem p in Roots()) if(p!=null&&p.IsAlive()) return true;
                return false;
            }
        }
        internal int Count { get { if(!active) return 0; int n=0; foreach(ParticleSystem p in Roots()) if(p!=null) n+=p.particleCount; return n; } }
        // The clock of every system (1 normal, 0 stopped: another mod's time zone, EffectsApi.TimeScale).
        internal void SetClock(float speed)
        {
            foreach(ParticleSystem p in Roots()) { if(p==null) continue; ParticleSystem.MainModule main=p.main; main.simulationSpeed=speed; }
        }
        internal void Clear()
        {
            foreach(ParticleSystem p in Roots()) if(p!=null) p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            active=false; spark=null; Horizon=0;
        }
    }
}
