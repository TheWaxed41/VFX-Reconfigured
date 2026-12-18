using System;
namespace VFXReconfigured.Core
{
    // A part reported dead twice within 2 s (KSP sends onPartDie more than once) is taken once.
    public sealed class RecentEvents
    {
        readonly int[] ids; readonly double[] times;
        int cursor;
        public RecentEvents(int capacity=512) { ids=new int[capacity]; times=new double[capacity]; for(int i=0;i<times.Length;i++) times[i]=double.NegativeInfinity; }
        public bool Accept(int instanceId, double now)
        {
            for(int i=0;i<ids.Length;i++) if(ids[i]==instanceId&&now-times[i]<2) return false;
            ids[cursor]=instanceId; times[cursor]=now; cursor=(cursor+1)%ids.Length; return true;
        }
    }
}
