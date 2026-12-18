using System;
using UnityEngine;
namespace VFXReconfigured.Rendering
{
    internal struct VisualRandom
    {
        uint state;
        internal VisualRandom(uint seed) { state=seed==0?1:seed; }
        internal float Next() { state^=state<<13;state^=state>>17;state^=state<<5; return (state&0xffffff)/16777216f; }
        internal Vector3 Direction()
        { float z=Next()*2-1, a=Next()*Mathf.PI*2, r=Mathf.Sqrt(Mathf.Max(0,1-z*z)); return new Vector3(r*Mathf.Cos(a),z,r*Mathf.Sin(a)); }
    }
}
