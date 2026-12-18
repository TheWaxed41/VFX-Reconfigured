using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace VFXReconfigured.Rendering
{
    // VFX Reconfigured: draws the gravitational lenses of Graviolium explosions (GravLens.shader) on the flight camera,
    // after everything else of the transparent pass is composited (the volumes, EVE's clouds): one command buffer kept
    // last at AfterForwardAlpha. Per lens: the image is copied, then the lens quad writes it back bent. Lenses register
    // every frame (ExoticFx.Tick); a frame without any leaves the buffer empty.
    // It also draws the short flashes of exotic explosions and batteries (ExoticGlow.shader) over everything: in the
    // transparent pass they were covered by the explosion's own volume, composited after it (a battery's blue arc flash
    // never showed).
    internal static class LensPass
    {
        internal struct Lens { public Vector3 Position; public Vector4 Shape, Ring; }
        internal struct Glow { public Vector3 Position; public Vector4 Shape; public Color Edge, Core; }
        // VFX Reconfigured: a sphere tinting what is inside it (TintSphere.shader), for other mods (EffectsApi.TintSphere).
        internal struct Tint { public Vector3 Centre; public float Radius; public Vector4 Colour, Edge; }
        static readonly List<Tint> tints=new List<Tint>();
        static int tintFrame=-1;
        internal static Material TintMaterial;
        static readonly int TsSphereId=Shader.PropertyToID("_TsSphere"), TsTintId=Shader.PropertyToID("_TsTint"), TsEdgeId=Shader.PropertyToID("_TsEdge");
        // VFX Reconfigured 0.15: glowing volumes (TintSphere.shader pass 3), for other mods (EffectsApi.GlowVolume).
        internal struct Volume { public Vector4 A, B, Colour, Core; }
        static readonly List<Volume> volumes=new List<Volume>();
        static int volumeFrame=-1;
        static readonly int GvAId=Shader.PropertyToID("_GvA"), GvBId=Shader.PropertyToID("_GvB"), GvColId=Shader.PropertyToID("_GvCol"), GvCoreId=Shader.PropertyToID("_GvCore");
        /// <summary>The loaded bundle's TintSphere has the volume pass (a bundle built before 0.15.0 has not).</summary>
        internal static bool CanVolume { get { return TintMaterial!=null&&TintMaterial.passCount>3; } }
        internal static void RegisterVolume(Volume v)
        {
            if(Time.frameCount!=volumeFrame) { volumes.Clear(); volumeFrame=Time.frameCount; }
            volumes.Add(v);
        }
        internal static void RegisterTint(Tint tint)
        {
            if(Time.frameCount!=tintFrame) { tints.Clear(); tintFrame=Time.frameCount; }
            tints.Add(tint);
        }
        // VFX Reconfigured 0.13: another mod's explosion recoloured (TintSphere.shader pass 2; Recolours): a vertical capsule,
        // its fire's new colour and its smoke's tint. Drawn after the image effects, in a buffer of its own: Volumetric
        // Explosions draws its simulated smoke as an image effect, after AfterForwardAlpha.
        internal struct Recolour { public Vector3 Base, Top; public float Radius, SmokeStrength; public Vector4 Fire; public Color Smoke; }
        static readonly List<Recolour> recolours=new List<Recolour>();
        static int recolourFrame=-1;
        internal static void RegisterRecolour(Recolour r)
        {
            if(Time.frameCount!=recolourFrame) { recolours.Clear(); recolourFrame=Time.frameCount; }
            recolours.Add(r);
        }
        /// <summary>The loaded bundle's TintSphere has the recolour pass (a bundle built before 0.13.0 has not).</summary>
        internal static bool CanRecolour { get { return TintMaterial!=null&&TintMaterial.passCount>2; } }
        static CommandBuffer after;
        static Camera afterAttached;
        static readonly int RcSrcId=Shader.PropertyToID("_VfxrRecolourSrc"), RcAId=Shader.PropertyToID("_RcA"), RcBId=Shader.PropertyToID("_RcB"),
            RcFireId=Shader.PropertyToID("_RcFire"), RcSmokeId=Shader.PropertyToID("_RcSmoke");
        static void DrawRecolours(Camera cam)
        {
            bool any=CanRecolour&&recolourFrame==Time.frameCount&&recolours.Count>0;
            if(!any) { if(after!=null) after.Clear(); return; }
            if(after==null) after=new CommandBuffer { name="VFXR recolour" };
            if(afterAttached!=cam)
            {
                if(afterAttached!=null) afterAttached.RemoveCommandBuffer(CameraEvent.AfterImageEffects,after);
                afterAttached=cam; cam.AddCommandBuffer(CameraEvent.AfterImageEffects,after);
            }
            after.Clear();
            Matrix4x4 view=cam.worldToCameraMatrix, projection=cam.projectionMatrix;
            after.GetTemporaryRT(RcSrcId,-1,-1,0,FilterMode.Bilinear,RenderTextureFormat.DefaultHDR);
            for(int i=0;i<recolours.Count;i++)
            {
                Recolour r=recolours[i];
                after.Blit(BuiltinRenderTextureType.CameraTarget,RcSrcId);
                after.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
                after.SetViewProjectionMatrices(view,projection);
                after.SetGlobalTexture(RcSrcId,RcSrcId);
                block.Clear();
                block.SetVector(RcAId,new Vector4(r.Base.x,r.Base.y,r.Base.z,r.Radius));
                block.SetVector(RcBId,new Vector4(r.Top.x,r.Top.y,r.Top.z,r.SmokeStrength));
                block.SetVector(RcFireId,r.Fire); block.SetColor(RcSmokeId,r.Smoke);
                after.DrawMesh(Quad(),Matrix4x4.identity,TintMaterial,0,2,block);
            }
            after.ReleaseTemporaryRT(RcSrcId);
        }
        static Mesh Quad()
        {
            if(quad==null)
            {
                quad=new Mesh { name="VFXR lens quad" };
                quad.vertices=new[]{new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
                quad.triangles=new[]{0,1,2,0,2,3}; quad.bounds=new Bounds(Vector3.zero,Vector3.one*2e5f);
            }
            return quad;
        }
        static readonly List<Lens> lenses=new List<Lens>();
        static readonly List<Glow> glows=new List<Glow>();
        static int listFrame=-1, glowFrame=-1;
        internal static Material GlowMaterial;
        static readonly int GlowShapeId=Shader.PropertyToID("_ExGlow"), EdgeId=Shader.PropertyToID("_ExEdge"), CoreId=Shader.PropertyToID("_ExCore");
        internal static void RegisterGlow(Glow glow)
        {
            if(Time.frameCount!=glowFrame) { glows.Clear(); glowFrame=Time.frameCount; }
            glows.Add(glow);
        }
        static CommandBuffer buffer;
        static Camera attached;
        static readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        static readonly int SrcId=Shader.PropertyToID("_VfxrLensSrc"), LensId=Shader.PropertyToID("_Lens"), RingId=Shader.PropertyToID("_LensRing");
        static Mesh quad;
        internal static Material Material;
        internal static void Register(Lens lens)
        {
            if(Time.frameCount!=listFrame) { lenses.Clear(); listFrame=Time.frameCount; }
            lenses.Add(lens);
        }
        // From FxPool's pre-cull of the flight camera, after the volumes' buffers are filled.
        // Something was drawn this frame or the one before (it needs the scene's depth).
        internal static bool Busy
        {
            get
            {
                int f=Time.frameCount-1;
                return listFrame>=f&&lenses.Count>0||glowFrame>=f&&glows.Count>0||tintFrame>=f&&tints.Count>0||
                    volumeFrame>=f&&volumes.Count>0||recolourFrame>=f&&recolours.Count>0;
            }
        }
        internal static void PreCull(Camera cam)
        {
            if(cam==null||cam!=CameraRig.Near) return;
            DrawRecolours(cam);
            bool anyLens=Material!=null&&listFrame==Time.frameCount&&lenses.Count>0;
            bool anyGlow=GlowMaterial!=null&&glowFrame==Time.frameCount&&glows.Count>0;
            bool anyTint=TintMaterial!=null&&tintFrame==Time.frameCount&&tints.Count>0;
            bool anyVolume=CanVolume&&volumeFrame==Time.frameCount&&volumes.Count>0;
            bool any=anyLens||anyGlow||anyTint||anyVolume;
            if(!any) { if(buffer!=null) buffer.Clear(); return; }
            if(buffer==null) buffer=new CommandBuffer { name="VFXR gravitational lens" };
            if(attached!=cam)
            {
                if(attached!=null) attached.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,buffer);
                attached=cam; cam.AddCommandBuffer(CameraEvent.AfterForwardAlpha,buffer);
            }
            else
            {
                // Kept last: other mods (and the volumes' composite) add theirs later.
                CommandBuffer[] all=cam.GetCommandBuffers(CameraEvent.AfterForwardAlpha);
                if(all.Length==0||all[all.Length-1]!=buffer) { cam.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,buffer); cam.AddCommandBuffer(CameraEvent.AfterForwardAlpha,buffer); }
            }
            Quad();
            buffer.Clear();
            if(anyGlow||anyTint||anyVolume)
            {
                // (the buffers before this one may have left a full-screen projection and another target)
                buffer.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
                buffer.SetViewProjectionMatrices(cam.worldToCameraMatrix,cam.projectionMatrix);
            }
            // Tinting spheres first (the flashes and lenses are not tinted): multiply, then the edge added.
            if(anyTint)
                for(int i=0;i<tints.Count;i++)
                {
                    Tint t=tints[i];
                    block.Clear(); block.SetVector(TsSphereId,new Vector4(t.Centre.x,t.Centre.y,t.Centre.z,t.Radius));
                    block.SetVector(TsTintId,t.Colour); block.SetVector(TsEdgeId,t.Edge);
                    buffer.DrawMesh(quad,Matrix4x4.identity,TintMaterial,0,0,block);
                    buffer.DrawMesh(quad,Matrix4x4.identity,TintMaterial,0,1,block);
                }
            // Glowing volumes, added (before the flashes).
            if(anyVolume)
                for(int i=0;i<volumes.Count;i++)
                {
                    Volume v=volumes[i];
                    block.Clear(); block.SetVector(GvAId,v.A); block.SetVector(GvBId,v.B); block.SetVector(GvColId,v.Colour); block.SetVector(GvCoreId,v.Core);
                    buffer.DrawMesh(quad,Matrix4x4.identity,TintMaterial,0,3,block);
                }
            if(anyGlow)
                for(int i=0;i<glows.Count;i++)
                {
                    Glow g=glows[i];
                    block.Clear(); block.SetVector(GlowShapeId,g.Shape); block.SetColor(EdgeId,g.Edge); block.SetColor(CoreId,g.Core);
                    buffer.DrawMesh(quad,Matrix4x4.Translate(g.Position),GlowMaterial,0,0,block);
                }
            if(!anyLens) return;
            buffer.GetTemporaryRT(SrcId,-1,-1,0,FilterMode.Bilinear,RenderTextureFormat.DefaultHDR);
            Matrix4x4 view=cam.worldToCameraMatrix, projection=cam.projectionMatrix;
            for(int i=0;i<lenses.Count;i++)
            {
                Lens l=lenses[i];
                buffer.Blit(BuiltinRenderTextureType.CameraTarget,SrcId);
                buffer.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
                buffer.SetViewProjectionMatrices(view,projection);   // (the copy left a full-screen projection)
                buffer.SetGlobalTexture(SrcId,SrcId);
                block.Clear(); block.SetVector(LensId,l.Shape); block.SetVector(RingId,l.Ring);
                buffer.DrawMesh(quad,Matrix4x4.Translate(l.Position),Material,0,0,block);
            }
            buffer.ReleaseTemporaryRT(SrcId);
        }
        internal static void Dispose()
        {
            if(attached!=null&&buffer!=null) attached.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,buffer);
            attached=null;
            if(buffer!=null) { buffer.Release(); buffer=null; }
            if(afterAttached!=null&&after!=null) afterAttached.RemoveCommandBuffer(CameraEvent.AfterImageEffects,after);
            afterAttached=null;
            if(after!=null) { after.Release(); after=null; }
            recolours.Clear();
            if(quad!=null) { Object.Destroy(quad); quad=null; }
            lenses.Clear(); glows.Clear(); tints.Clear(); volumes.Clear(); Material=null; GlowMaterial=null; TintMaterial=null;
        }
    }
}
