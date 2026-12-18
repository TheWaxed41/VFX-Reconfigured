using System;
using System.Collections.Generic;
using UnityEngine;
using VFXReconfigured.Core;
namespace VFXReconfigured.Rendering
{
    // VFX Reconfigured 0.13: the colour another mod's explosion is given, alongside Volumetric Explosions (which draws the
    // blast in its own colours: antimatter's fire violet, as VFX Reconfigured drew it; the "mushroom" look's fire green and
    // its smoke dark green). Each is a vertical capsule round the blast, registered with LensPass every frame for as long as
    // it lasts (TintSphere.shader pass 2 recolours the fire and smoke seen inside it).
    //
    // A nuclear one follows the cloud up. Volumetric Explosions' fireball is 54.86 m x kt^0.4 (thinner air: wider), and
    // its cap climbs as a thermal; the capsule is made generous rather than exact (it changes only what is fire- or
    // smoke-coloured): its top climbs at ~60 m/s to 3 km x kt^0.25 (at most 40 km), its radius the larger of 1.4 fireballs
    // and half its height.
    internal static class Recolours
    {
        sealed class Entry
        {
            public Vector3 Base, Up; public float Born, FireEnd, SmokeEnd, Fireball, Kilotons, SmokeStrength;
            public Vector4 Fire; public Color Smoke;
        }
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
            for(int i=entries.Count-1;i>=0;i--)
            {
                Entry e=entries[i];
                float age=now-e.Born, end=Mathf.Max(e.FireEnd,e.SmokeEnd);
                if(now>=end) { entries.RemoveAt(i); continue; }
                float top, radius;
                if(e.Kilotons>0)
                {
                    float highest=Mathf.Min(3000*Mathf.Pow(e.Kilotons,0.25f),40000);
                    top=Mathf.Min(e.Fireball+60*age,highest+e.Fireball);
                    radius=Mathf.Max(1.4f*e.Fireball,0.5f*top);
                }
                else { top=e.Fireball*(1+0.4f*Mathf.Min(age,6)); radius=1.5f*e.Fireball; }
                // (each fades out over its last fifth)
                float fireFade=Fade(now,e.Born,e.FireEnd), smokeFade=Fade(now,e.Born,e.SmokeEnd);
                Vector4 fire=e.Fire; fire.w*=fireFade;
                LensPass.RegisterRecolour(new LensPass.Recolour { Base=e.Base, Top=e.Base+e.Up*top, Radius=radius, Fire=fire,
                    Smoke=e.Smoke, SmokeStrength=e.SmokeStrength*smokeFade });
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
