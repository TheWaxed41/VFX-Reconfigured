using System;
using System.Collections.Generic;
using UnityEngine;
using VFXReconfigured.Core;
namespace VFXReconfigured.Rendering
{
    // VFX Reconfigured 1.3.1: thunder after the lightning (Lightning asks for it): it reaches the camera at the speed of
    // sound (a flash 10 km off rumbles half a minute later), quieter and duller the farther off, not at all past 30 km.
    // Close by: a crack, then the rumble; farther: the rumble alone. Three of each, made procedurally (Core/ThunderSynth)
    // on a worker thread when the flight loads; the game's ambience volume.
    internal static class Thunder
    {
        const int Rate=22050, Variants=3, Sources=6;
        const double Sound=343, Earshot=30000, Close=2500;
        static float[][] nearData, farData;
        static AudioClip[] nearClips, farClips;
        static bool started;
        static readonly object gate=new object();
        sealed class Pending { public CelestialBody Body; public Vector3d Offset; public float When, Loud; }
        static readonly List<Pending> pending=new List<Pending>();
        static readonly AudioSource[] sources=new AudioSource[Sources];
        static readonly AudioLowPassFilter[] filters=new AudioLowPassFilter[Sources];
        static int next;

        internal static void Prewarm()
        {
            if(started) return;
            started=true;
            System.Threading.ThreadPool.QueueUserWorkItem(_=>
            {
                try
                {
                    var n=new float[Variants][]; var f=new float[Variants][];
                    for(int i=0;i<Variants;i++) { n[i]=ThunderSynth.Generate(101+i,true,Rate); f[i]=ThunderSynth.Generate(211+i,false,Rate); }
                    lock(gate) { nearData=n; farData=f; }
                }
                catch(Exception e) { Debug.LogWarning("[VFXR] Couldn't make the thunder: "+e.Message); }
            });
        }

        // A flash at world (now): its thunder is on its way. loud: 1 for a bolt to the ground, less for one in the cloud.
        internal static void From(Vector3 world,CelestialBody body,float loud)
        {
            if(body==null) return;
            Camera cam=FlightCamera.fetch!=null?FlightCamera.fetch.mainCamera:null;
            if(cam==null) return;
            double d=Vector3.Distance(cam.transform.position,world);
            if(d>Earshot) return;
            if(pending.Count>16) pending.RemoveAt(0);
            pending.Add(new Pending { Body=body, Offset=(Vector3d)world-body.position, When=Time.time+(float)(d/Sound), Loud=loud });
        }

        internal static void Tick()
        {
            if(pending.Count==0) return;
            if(!Clips()) return;
            Camera cam=FlightCamera.fetch!=null?FlightCamera.fetch.mainCamera:null;
            float now=Time.time;
            for(int i=pending.Count-1;i>=0;i--)
            {
                Pending p=pending[i];
                if(now<p.When) continue;
                pending.RemoveAt(i);
                if(cam==null||p.Body==null) continue;
                Vector3 at=(Vector3)(p.Body.position+p.Offset);
                Play(at,Vector3.Distance(cam.transform.position,at),p.Loud);
            }
        }
        static bool Clips()
        {
            if(nearClips!=null) return true;
            float[][] n,f;
            lock(gate) { n=nearData; f=farData; }
            if(n==null) return false;
            nearClips=new AudioClip[Variants]; farClips=new AudioClip[Variants];
            for(int i=0;i<Variants;i++)
            {
                nearClips[i]=AudioClip.Create("VFXR thunder (near) "+i,n[i].Length,1,Rate,false); nearClips[i].SetData(n[i],0);
                farClips[i]=AudioClip.Create("VFXR thunder (far) "+i,f[i].Length,1,Rate,false); farClips[i].SetData(f[i],0);
            }
            return true;
        }
        static float Volume { get { try { return Mathf.Clamp01(GameSettings.AMBIENCE_VOLUME); } catch(Exception) { return 1; } } }
        static void Play(Vector3 at,float distance,float loud)
        {
            float v=loud*Volume*Mathf.Clamp01(1.3f/(1+distance/1800f));
            if(v<0.01f) return;
            int k=next++%Sources;
            if(sources[k]==null)
            {
                var go=new GameObject("VFXR thunder");
                var a=go.AddComponent<AudioSource>();
                a.playOnAwake=false; a.loop=false; a.spatialBlend=1; a.dopplerLevel=0; a.spread=120;
                // (the distance is in the volume and the filter: no fall-off of Unity's own)
                a.rolloffMode=AudioRolloffMode.Linear; a.minDistance=1e6f; a.maxDistance=1e6f+1;
                sources[k]=a; filters[k]=go.AddComponent<AudioLowPassFilter>();
            }
            AudioSource s=sources[k];
            s.transform.position=at;
            bool near=distance<Close;
            AudioClip[] set=near?nearClips:farClips;
            s.clip=set[UnityEngine.Random.Range(0,Variants)];
            s.volume=v;
            s.pitch=0.85f+0.3f*UnityEngine.Random.value;
            filters[k].cutoffFrequency=Mathf.Lerp(near?16000:2500,500,Mathf.Clamp01((float)(distance/Earshot)));
            s.Play();
        }

        internal static void Dispose()
        {
            pending.Clear();
            for(int k=0;k<Sources;k++) { if(sources[k]!=null) UnityEngine.Object.Destroy(sources[k].gameObject); sources[k]=null; filters[k]=null; }
            if(nearClips!=null) foreach(AudioClip c in nearClips) if(c!=null) UnityEngine.Object.Destroy(c);
            if(farClips!=null) foreach(AudioClip c in farClips) if(c!=null) UnityEngine.Object.Destroy(c);
            nearClips=null; farClips=null;   // (the samples stay, for the next flight)
        }
    }
}
