using System;
namespace VFXReconfigured.Core
{
    // A small seeded random generator (xorshift), the same sequence on every machine (VEFX 1.1, BlastShape).
    public struct SplitRandom
    {
        ulong state;
        public SplitRandom(uint seed) { state=0x9E3779B97F4A7C15UL^((ulong)seed*0xD1B54A32D192ED03UL); if(state==0) state=1; }
        public double Next()
        {
            state^=state<<13; state^=state>>7; state^=state<<17;
            return (state>>11)*(1.0/9007199254740992.0);
        }
        public double Range(double a,double b) { return a+(b-a)*Next(); }
        public Vec3 Direction()
        {
            double z=Next()*2-1, a=Next()*Math.PI*2, r=Math.Sqrt(Math.Max(0,1-z*z));
            return new Vec3(r*Math.Cos(a),z,r*Math.Sin(a));
        }
    }
}
