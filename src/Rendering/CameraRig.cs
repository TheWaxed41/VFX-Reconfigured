using System;
using System.Text;
using UnityEngine;
using VFXReconfigured.Core;
namespace VFXReconfigured.Rendering
{
    internal static class CameraRig
    {
        internal static Camera Near, Far;
        internal static void Setup()
        {
            Refresh();
            int near=Near!=null?Near.cullingMask:~0, far=Far!=null?Far.cullingMask:~0, both=near&far;
            EffectLayer.Value=(both&(1<<1))!=0?1:(both&1)!=0?0:1;
            var text=new StringBuilder("[VFXR] Flight cameras:");
            FlightCamera fc=FlightCamera.fetch;
            if(fc!=null&&fc.cameras!=null)
                foreach(Camera c in fc.cameras)
                    if(c!=null) text.Append(" | "+c.name+" near "+c.nearClipPlane.ToString("F2")+" far "+c.farClipPlane.ToString("F0")+
                        " mask 0x"+c.cullingMask.ToString("X8")+" depth "+c.depthTextureMode+(c==Near?" (near)":c==Far?" (far)":""));
            text.Append(" | effect layer "+EffectLayer.Value);
            Debug.Log(text.ToString());
        }
        // Compatibility report: what every camera draws through command buffers (other mods' passes: Scatterer's atmosphere
        // and ocean, EVE's clouds, Deferred's lighting), in the order of the camera's events, so a clash with VEFX's volume
        // pass (AfterForwardAlpha) can be read from the log.
        internal static string RenderStack()
        {
            var text=new StringBuilder("[VFXR] Render stack:");
            foreach(Camera c in Camera.allCameras)
            {
                if(c==null) continue;
                var line=new StringBuilder();
                foreach(UnityEngine.Rendering.CameraEvent e in Enum.GetValues(typeof(UnityEngine.Rendering.CameraEvent)))
                {
                    var buffers=c.GetCommandBuffers(e);
                    if(buffers==null||buffers.Length==0) continue;
                    line.Append(" "+e+"[");
                    for(int i=0;i<buffers.Length;i++) line.Append((i>0?", ":"")+(string.IsNullOrEmpty(buffers[i].name)?"unnamed":buffers[i].name));
                    line.Append("]");
                }
                text.Append(" | "+c.name+" ("+c.actualRenderingPath+", depth "+c.depth.ToString("0.#")+")"+(line.Length>0?":"+line:""));
            }
            return text.ToString();
        }
        internal static void Refresh()
        {
            FlightCamera fc=FlightCamera.fetch;
            Near=fc!=null?fc.mainCamera:Camera.main; Far=null;
            if(fc==null||fc.cameras==null) return;
            foreach(Camera c in fc.cameras)
                if(c!=null&&c!=Near&&(Far==null||c.farClipPlane>Far.farClipPlane)) Far=c;
            if(Far!=null&&Near!=null&&Far.farClipPlane<=Near.farClipPlane) Far=null;
        }
        internal static bool IsFlight(Camera c) { return c!=null&&(c==Near||c==Far); }
        // The scene's depth for the glows, tints and volumes (they are cut by it). Only ever turned on: VEFX asks for it too
        // on the same cameras, and turning it off when ours were done could take it from VEFX's volumes for a frame.
        internal static void RequestDepth(bool near,bool far)
        {
            if(near&&Near!=null&&(Near.depthTextureMode&DepthTextureMode.Depth)==0) Near.depthTextureMode|=DepthTextureMode.Depth;
            if(far&&Far!=null&&(Far.depthTextureMode&DepthTextureMode.Depth)==0) Far.depthTextureMode|=DepthTextureMode.Depth;
        }
    }
}
