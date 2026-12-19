using System;
using System.Collections.Generic;
namespace VFXReconfigured.Core
{
    // VFX Reconfigured 1.3: the Mushroom Bomb's lingering cloud: a dark, thick deck in the upper atmosphere that spreads
    // out from the mushroom's cap to about 100 km across its radius over the first hour and stays for days (game time),
    // letting little light through and tinting what does come through green. Fixed to the ground under it (latitude,
    // longitude), saved with the game (Ksp/CanopyScenario.cs) and drawn by BlastCanopy.shader (Rendering/Canopies.cs).
    public sealed class CanopyPlan
    {
        public string Body;
        public double Lat, Lon;
        public double StartUT;          // the detonation
        public double Delay;            // (s) from the detonation until the deck starts to spread: the cap has risen
        public double Mid;              // the deck's middle above sea level (m)
        public double Thickness;        // (m)
        public double StartRadius;      // its radius when it starts: the cap's (m)
        public double MaxRadius;        // (m)
        public double SpreadSeconds=400;    // it covers 63% of the way out in this, 95% in three times this (1.3.3: 1200 before)
        public double Life;             // (s) from the detonation
        public float Seed;
        // (1.3.4) the Mushroom Bomb's own cloud, lingering with it (saved with it, so it comes back with it); null if none.
        public BlastCloudPlan Cloud;
        public bool CloudShown;         // (this session: already drawn)
        // How much light it stops straight through it when fully formed (optical depth): e^-6, a third of a percent.
        public const double Depth=6;

        // The deck the Mushroom Bomb's cloud leaves, for a cloud of this plan. day: the length of a day (s).
        // (1.3.1) deckMid, deckThickness: where it lies (the weather's cloud deck, Ksp/EveClouds); 0 for under the cap.
        public static CanopyPlan ForCloud(BlastCloudPlan cloud,double bodyRadius,double day,double deckMid=0,double deckThickness=0)
        {
            return new CanopyPlan
            {
                Delay=cloud.RiseSeconds,                       // (1.3.3: forming inside the cap as it stalls at its height)
                Mid=deckMid>0?deckMid:cloud.Altitude+0.92*cloud.Top,
                Thickness=deckThickness>0?Numbers.Clamp(deckThickness,1500,14000):Numbers.Clamp(0.7*Math.Min(cloud.ScaleHeight,1e5),1500,8000),
                StartRadius=0.55*cloud.CapFinal,
                MaxRadius=Math.Max(cloud.CapFinal*2,Math.Min(100000,0.35*bodyRadius)),
                Life=3*day,
                Seed=cloud.Seed,
            };
        }

        public CanopyState At(double ut)
        {
            var s=new CanopyState { Age=ut-StartUT };
            if(s.Age<Delay||s.Age>=Life) return s;
            double t=s.Age-Delay;
            s.Visible=true;
            s.Radius=StartRadius+(MaxRadius-StartRadius)*(1-Math.Exp(-t/SpreadSeconds));
            // (thickening as it spreads out of the cap over the first minutes; thinning out over the last day)
            s.Opacity=Smooth(0,40,t)*(1-Smooth(Life-Math.Min(Life/3,86400),Life,s.Age));
            return s;
        }
        public bool Expired(double ut) { return ut-StartUT>=Life; }

        // How much of the deck lies over a point this far (m, along the ground) from its middle (0..1), without the
        // noise on its edge.
        public static double Cover(double distance,double radius)
        {
            return 1-Smooth(0.75*radius,radius,distance);
        }
        // The sunlight that gets through it to a point under it (0..1): the deck's optical depth along a ray at this
        // sun elevation (sine), thicker the lower the sun.
        public static double Through(double cover,double opacity,double sunUp)
        {
            double slant=1/Math.Max(sunUp,0.12);
            return Math.Exp(-Depth*cover*opacity*Math.Min(slant,4));
        }
        static double Smooth(double a,double b,double x) { double t=Numbers.Clamp((x-a)/(b-a),0,1); return t*t*(3-2*t); }
    }

    public struct CanopyState
    {
        public bool Visible;
        public double Age, Radius, Opacity;
    }

    // The decks in the game (saved and loaded by Ksp/CanopyScenario.cs).
    public static class CanopyStore
    {
        public const int Max=6;
        public static readonly List<CanopyPlan> All=new List<CanopyPlan>();
        public static void Add(CanopyPlan c) { if(All.Count>=Max) All.RemoveAt(0); All.Add(c); }
        public static void Prune(double ut) { All.RemoveAll(c=>c.Expired(ut)); }
    }
}
