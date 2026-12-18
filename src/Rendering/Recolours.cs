using System;
using System.Collections.Generic;
using UnityEngine;
using VFXReconfigured.Core;
namespace VFXReconfigured.Rendering
{
    // VFX Reconfigured: the colour another mod's explosion is given over VEFX's (which draws the blast in its own colours):
    // antimatter's fire violet; the "mushroom" look's fire green and its smoke dark green. Each is a vertical capsule round
    // the blast, registered with LensPass every frame for as long as it lasts (TintSphere.shader pass 2 recolours what is
    // fire- or smoke-coloured inside it, so it is made generous rather than tight).
    //
    // 1.1.0: fitted to VEFX's own explosion (Ksp.VefxLive): the nearest one started near it is followed (it drifts with
    // the gas), and the capsule spans that explosion's volume box (its fire spreads and rises well past its fireball
    // radius: 1.0.0 recoloured only the middle). Without one, the fireball radius from Extras sizes it.
    // 1.1.1: a smoke colour is set on that explosion itself (VEFX's FxPlan.SmokeR/G/B), so neighbouring explosions keep
    // theirs; only a nuclear cloud's smoke (whose colours VEFX's nuclear look sets) is still recoloured on screen. The
    // fire is still recoloured on screen (VEFX's fire colour comes from its temperature, with no colour of its own).
    // A nuclear one follows the cloud up: its top climbs at ~60 m/s to 3 km x kt^0.25 (at most 40 km).
    internal static class Recolours
    {
        sealed class Entry
        {
            public Vector3 Base, Up; public float Born, FireEnd, SmokeEnd, Fireball, Kilotons, SmokeStrength;
            public Vector4 Fire; public Color Smoke;
            public object Vefx; public float Box; public bool SmokeSet;   // VEFX's explosion it follows (null: none found yet), its box radius
        }
        static readonly List<Ksp.VefxLive.Blast> live=new List<Ksp.VefxLive.Blast>();
        static readonly List<Entry> entries=new List<Entry>();
        internal static readonly Vector4 AntimatterViolet=new Vector4(0.62f,0.45f,1f,0.85f);
        internal static readonly Vector4 MushroomGreen=new Vector4(0.35f,1f,0.25f,0.9f);
        internal static readonly Color MushroomSmoke=new Color(0.09f,0.24f,0.07f);

        // A blast's own colours: at "at" (the ground under it for a surface burst), "up" the local vertical. kilotons > 0: a
        // nuclear one; otherwise a fireball of this radius (m).
        internal static void Add(Vector3 at,Vector3 up,double kilotons,float fireball,float air,Vector4 fire,Color smoke,float smokeStrength,float smokeSeconds)
        {
            if(!LensPass.CanRecolour) return;
            float now=Time.time;
            var e=new Entry { Base=at, Up=up.sqrMagnitude>1e-6f?up.normalized:Vector3.up, Born=now, Fire=fire, Smoke=smoke, SmokeStrength=smokeStrength,
                Kilotons=(float)Math.Max(kilotons,0) };
            if(e.Kilotons>0)
            {
                // (VEFX's nuclear fireball, Extras.WarheadFireball)
                e.Fireball=(float)Extras.WarheadFireball(new WarheadInfo { Kind=WarheadKind.Nuke, TntKg=e.Kilotons*1e6 },0);
                // (its fire: the fireball's glow, 60 s x (kt/1000)^0.44, and as long again cooling)
                e.FireEnd=now+Mathf.Clamp(2*60*Mathf.Pow(e.Kilotons/1000f,0.44f),8,240);
            }
            else
            {
                e.Fireball=Mathf.Max(fireball,2);
                e.FireEnd=now+Mathf.Clamp(4+0.15f*e.Fireball,4,20);
            }
            e.SmokeEnd=smokeStrength>0?now+smokeSeconds:e.FireEnd;
            entries.Add(e);
            if(entries.Count>16) entries.RemoveAt(0);
        }

        // Once a frame (FlightController.Update): what is still going is registered for this frame's drawing.
        internal static void Tick()
        {
            if(entries.Count==0) return;
            float now=Time.time;
            bool looked=false;
            for(int i=entries.Count-1;i>=0;i--)
            {
                Entry e=entries[i];
                float age=now-e.Born, end=Mathf.Max(e.FireEnd,e.SmokeEnd);
                if(now>=end) { entries.RemoveAt(i); continue; }
                // VEFX's explosion of this blast: looked for over its first seconds (VEFX starts it a frame or two later),
                // then followed while it lasts.
                if(e.Vefx!=null||age<4)
                {
                    if(!looked) { Ksp.VefxLive.Find(live); looked=true; }
                    Follow(e,age);
                }
                float top, radius;
                float ball=e.Box>0?Mathf.Clamp(0.95f*e.Box,2.2f*e.Fireball,4f*e.Fireball):2.8f*e.Fireball;   // (VEFX's box: ~2.6 fireballs or more; its fire spreads to most of it)
                if(e.Kilotons>0)
                {
                    float highest=Mathf.Min(3000*Mathf.Pow(e.Kilotons,0.25f),40000);
                    top=Mathf.Min(e.Fireball+60*age,highest+e.Fireball);
                    radius=Mathf.Max(ball,0.5f*top);
                }
                else { radius=ball; top=Mathf.Max(e.Fireball*(1+0.4f*Mathf.Min(age,6)),0.8f*radius); }
                // (each fades out over its last fifth)
                float fireFade=Fade(now,e.Born,e.FireEnd), smokeFade=Fade(now,e.Born,e.SmokeEnd);
                Vector4 fire=e.Fire; fire.w*=fireFade;
                Vector3 bottom=e.Base-e.Up*(0.5f*radius);
                LensPass.RegisterRecolour(new LensPass.Recolour { Base=bottom, Top=e.Base+e.Up*top, Radius=radius, Fire=fire,
                    Smoke=e.Smoke, SmokeStrength=e.SmokeStrength*smokeFade });
            }
        }
        // Finds (or keeps following) VEFX's explosion of the entry: the nearest started since the entry was added, within
        // three fireballs (nuclear: 800 m at least, a missile dies well before its burst point).
        static void Follow(Entry e,float age)
        {
            if(e.Vefx!=null)
            {
                for(int i=0;i<live.Count;i++)
                    if(ReferenceEquals(live[i].Slot,e.Vefx)&&live[i].Age<=age+1.5f)
                    { e.Base=live[i].At; e.Box=Mathf.Max(e.Box,live[i].Box); if(live[i].Fireball>0) e.Fireball=live[i].Fireball; return; }
                e.Vefx=null;   // (gone, or its slot reused: stays where it was)
                return;
            }
            bool nuclear=e.Kilotons>0;
            float reach=Mathf.Max(3*e.Fireball,nuclear?800:60);
            Ksp.VefxLive.Blast b;
            if(Ksp.VefxLive.Nearest(live,e.Base,reach,age+1.5f,null,out b))
            {
                e.Vefx=b.Slot; e.Base=b.At; e.Box=b.Box; if(b.Fireball>0) e.Fireball=b.Fireball;
                // 1.1.1: the smoke is given to that explosion itself (only it, not its neighbours), and no longer
                // recoloured on screen; a nuclear cloud's colours are VEFX's own, so its smoke still is.
                if(e.SmokeStrength>0&&!b.Nuclear&&Ksp.VefxLive.SetSmoke(b.Slot,e.Smoke)) { e.SmokeSet=true; e.SmokeStrength=0; }
            }
        }
        static float Fade(float now,float born,float end)
        {
            float life=Mathf.Max(end-born,1e-3f);
            return Mathf.Clamp01((end-now)/(0.2f*life));
        }
        internal static void Shift(Vector3 shift) { for(int i=0;i<entries.Count;i++) entries[i].Base-=shift; }
        internal static void Clear() { entries.Clear(); }
    }
}
