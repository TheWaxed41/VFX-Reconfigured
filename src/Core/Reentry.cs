using System;
namespace VFXReconfigured.Core
{
    public static class Reentry
    {
        // How long the explosion's gas takes to give the vehicle's speed up to the air (VEFX 1.1, FxInstance): forever in
        // vacuum.
        public static double GasTime(double air,double fireballRadius)
        {
            air=Numbers.Clamp(air,0,1);
            if(air<0.002) return double.PositiveInfinity;
            return Numbers.Clamp((0.45+0.035*Math.Max(fireballRadius,0))/Math.Sqrt(air),0.35,60);
        }
    }
}
