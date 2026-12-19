using System;
namespace VFXReconfigured.Core
{
    // VFX Reconfigured 1.3.1: thunder, made procedurally (as the battery sparks' hiss): mono samples, -1..1.
    //  near: a sharp crack (the bolt's own channel, close by), then the rumble;
    //  far: the rumble alone, duller (the air takes the high notes away over distance).
    // The rumble is brown noise (white noise, leakily summed: deep and rolling) swelling and fading in several rolls (the
    // sound from different parts of a long, crooked channel arriving one after another), dying away over a few seconds.
    public static class ThunderSynth
    {
        public static float[] Generate(int seed,bool near,int rate)
        {
            var r=new Random(seed);
            double seconds=near?5.5+2*r.NextDouble():6+3*r.NextDouble();
            int n=(int)(seconds*rate);
            var s=new float[n];
            // the rolls: when (s), how wide (s), how loud
            int rolls=4+r.Next(5);
            var at=new double[rolls]; var width=new double[rolls]; var loud=new double[rolls];
            for(int i=0;i<rolls;i++)
            {
                at[i]=(near?0.15:0.3)+Math.Pow(r.NextDouble(),1.6)*seconds*0.65;
                width[i]=0.25+0.9*r.NextDouble();
                loud[i]=0.4+0.6*r.NextDouble();
            }
            double brown=0, low=0, low2=0;
            // (deeper the farther: a heavier low-pass)
            double cut=near?0.06:0.025, cut2=near?0.12:0.05;
            for(int k=0;k<n;k++)
            {
                double t=(double)k/rate;
                double white=r.NextDouble()*2-1;
                brown=brown*0.985+white*0.12;
                low+=(brown-low)*cut; low2+=(low-low2)*cut2;
                double env=0;
                for(int i=0;i<rolls;i++) { double x=(t-at[i])/width[i]; env+=loud[i]*Math.Exp(-x*x); }
                env*=Math.Exp(-t/(seconds*0.45))*Smooth(0,0.08,t)*(1-Smooth(seconds*0.85,seconds,t));
                double v=low2*env*3;
                if(near)
                {
                    // the crack: a burst of bright noise over the first quarter second, with a couple of after-snaps
                    double crack=Math.Exp(-t/0.05)+0.5*Math.Exp(-Math.Max(0,t-0.09)/0.04)*(t>0.09?1:0)+0.3*Math.Exp(-Math.Max(0,t-0.2)/0.06)*(t>0.2?1:0);
                    v+=white*crack*0.9+low*crack*2;
                }
                s[k]=(float)v;
            }
            // normalise to a peak of 0.9
            float peak=1e-6f;
            for(int k=0;k<n;k++) peak=Math.Max(peak,Math.Abs(s[k]));
            float g=0.9f/peak;
            for(int k=0;k<n;k++) s[k]*=g;
            return s;
        }
        static double Smooth(double a,double b,double x) { double t=Math.Max(0,Math.Min(1,(x-a)/(b-a))); return t*t*(3-2*t); }
    }
}
