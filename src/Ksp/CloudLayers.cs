using System;
using System.Reflection;
using UnityEngine;
namespace VFXReconfigured.Ksp
{
    // 1.1: the altitudes of the raymarched cloud layers of Environmental Visual Enhancements over the current body,
    // read through its public members by reflection (nothing of it is copied, and nothing is called but getters).
    // VFX Reconfigured 0.11.1: EVE lays its clouds over the scene at render queue 2998 (start of the transparent pass), and
    // VEFX lays its volumes over the image after the whole pass, so a nuclear cloud behind a cloud deck was drawn over it.
    // LowResVolumes now hides the volumes with EVE's own cloud image (how much light gets through the clouds on each
    // pixel) and these layers (how much of the cloud on that ray lies in front of the explosion). Nothing without EVE.
    internal static class CloudLayers
    {
        internal const int Max=4;
        internal static bool Known { get; private set; }
        // Up to four layers (altitudes, m; overlapping layers merged): bottoms in Lo, tops in Hi, unused ones 0-0.
        internal static Vector4 Lo { get; private set; }
        internal static Vector4 Hi { get; private set; }
        // VFX Reconfigured 0.11.4: the same without the ground-level layers (fog, rain: bottom under 500 m): the cloud decks.
        // CloudHide.cginc takes where a ray enters them as where its cloud begins (0 with the eye inside one).
        internal static Vector4 DeckLo { get; private set; }
        internal static Vector4 DeckHi { get; private set; }
        static Type cloudsObject; static FieldInfo bodyField, layerField; static PropertyInfo inner, outer, planet;
        static bool searched, failed; static float nextScan; static string scannedBody, logged;
        // 1.3.7: EVE's own list of its clouds, read every 5 s. FindObjectsOfType looked through every object in the scene each
        // time (every part's modules): a stutter every 5 s with a big ship about. (Far Future Weaponry sets nextScan and
        // scannedBody by name: keep them.)
        static FieldInfo eveList; static int scans; static string listed;
        internal static void Refresh(CelestialBody body)
        {
            if(failed||body==null) { Known=false; return; }
            if(Time.realtimeSinceStartup<nextScan&&scannedBody==body.bodyName) return;
            if(scannedBody!=body.bodyName) scans=0;
            nextScan=Time.realtimeSinceStartup+5; scannedBody=body.bodyName;
            try
            {
                if(!searched) { searched=true; Find(); }
                if(cloudsObject==null||bodyField==null||layerField==null) { Known=false; return; }
                if(!reportedDraw) { reportedDraw=true; ReportCloudDraw(); }
                System.Collections.IList objects=eveList!=null?eveList.GetValue(null) as System.Collections.IList:null;
                bool own=objects!=null;
                // (an EVE that keeps no such list: the slow way, twice on reaching a body, and no more)
                if(!own) { objects=UnityEngine.Object.FindObjectsOfType(cloudsObject); if(++scans>=2) nextScan=float.MaxValue; }
                var layers=new System.Collections.Generic.List<Vector2>(); int skipped=0; string all="";
                for(int i=0;i<objects.Count;i++)
                {
                    UnityEngine.Object cloud=objects[i] as UnityEngine.Object;
                    if(cloud==null) continue;
                    if(bodyField.GetValue(cloud) as string!=body.bodyName) continue;
                    object layer=layerField.GetValue(cloud);
                    if(layer==null) continue;
                    float r=(float)planet.GetValue(layer,null), a=(float)inner.GetValue(layer,null)-r, b=(float)outer.GetValue(layer,null)-r;
                    // Ground-level weather (fog, rain: -20 to 2150 m over Kerbin) is kept now: EVE's image says where it
                    // really is. Very tall layers (one reached 80 km) are not: the share of a ray's cloud in front of an
                    // explosion is taken from the ray's length inside the layers, and a mostly empty 80 km shell would swamp it.
                    if(r>0&&b>a&&b-a<=20000&&b<=30000) layers.Add(new Vector2(a,b)); else skipped++;
                    all+=(all.Length>0?", ":"")+a.ToString("0")+"-"+b.ToString("0")+" m";
                }
                var merged=Merge(layers);
                Known=merged.Count>0;
                Vector4 lo=Vector4.zero, hi=Vector4.zero; string text="";
                for(int i=0;i<merged.Count;i++) { lo[i]=merged[i].x; hi[i]=merged[i].y; text+=(i>0?", ":"")+merged[i].x.ToString("0")+"-"+merged[i].y.ToString("0")+" m"; }
                Lo=lo; Hi=hi;
                var decks=Merge(layers.FindAll(l=>l.x>=500));
                Vector4 dlo=Vector4.zero, dhi=Vector4.zero;
                for(int i=0;i<decks.Count;i++) { dlo[i]=decks[i].x; dhi[i]=decks[i].y; }
                DeckLo=dlo; DeckHi=dhi;
                text=Known?body.bodyName+" "+text:objects.Count>0&&skipped>0?body.bodyName+" none used":body.bodyName+" none found ("+objects.Count+" EVE cloud object(s) loaded)";
                if(skipped>0) text+=" ("+skipped+" very tall layer(s) not used)";
                text+="; every layer: "+(all.Length>0?all:"none");
                if(text!=logged) { logged=text; Debug.Log("[VFXR] Cloud layers (EVE): "+text+(Known?": explosions behind EVE's clouds in these layers are hidden by them":"")); }
                if(own) Upstream(body.bodyName,body.bodyName+" "+all);
            }
            catch(Exception ex)
            {
                failed=true; Known=false;
                Debug.LogWarning("[VFXR] Cloud layers unreadable ("+ex.GetType().Name+"): explosions are drawn over the clouds");
            }
        }
        // VEFX looks for the same clouds the same slow way every 5 s. It only needs to when they've changed, which EVE's list
        // tells: once it has looked, it's put off until they do (or until it's at another body, which it checks itself).
        static bool upstreamLooked; static FieldInfo upNext, upBody;
        static void Upstream(string body,string now)
        {
            if(!upstreamLooked)
            {
                upstreamLooked=true;
                foreach(AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
                {
                    Type t=a.assembly.GetType("VolumetricExplosionFX.Ksp.CloudLayers");
                    if(t==null) continue;
                    const BindingFlags any=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
                    FieldInfo n=t.GetField("nextScan",any), b=t.GetField("scannedBody",any);
                    if(n!=null&&n.FieldType==typeof(float)&&b!=null&&b.FieldType==typeof(string)) { upNext=n; upBody=b; }
                    break;
                }
                Debug.Log(upNext!=null?"[VFXR] VEFX's search for EVE's clouds every 5 s is put off while they don't change":"[VFXR] VEFX's search for EVE's clouds not found: left as it is");
            }
            if(upNext==null) return;
            if(listed!=now) { listed=now; upNext.SetValue(null,0f); return; }
            // (0: it hasn't looked since they changed)
            float next=(float)upNext.GetValue(null);
            if(next>0&&next<1e9f&&(string)upBody.GetValue(null)==body) upNext.SetValue(null,1e9f);
        }
        // Overlapping layers are one (their length would count twice); then the closest are merged down to four.
        static System.Collections.Generic.List<Vector2> Merge(System.Collections.Generic.List<Vector2> layers)
        {
            layers=new System.Collections.Generic.List<Vector2>(layers);
            layers.Sort((x,y)=>x.x.CompareTo(y.x));
            var merged=new System.Collections.Generic.List<Vector2>();
            foreach(Vector2 l in layers)
            {
                if(merged.Count>0&&l.x<=merged[merged.Count-1].y) merged[merged.Count-1]=new Vector2(merged[merged.Count-1].x,Mathf.Max(merged[merged.Count-1].y,l.y));
                else merged.Add(l);
            }
            while(merged.Count>Max)
            {
                int k=0; float gap=float.MaxValue;
                for(int i=0;i+1<merged.Count;i++) if(merged[i+1].x-merged[i].y<gap) { gap=merged[i+1].x-merged[i].y; k=i; }
                merged[k]=new Vector2(merged[k].x,Mathf.Max(merged[k].y,merged[k+1].y)); merged.RemoveAt(k+1);
            }
            return merged;
        }
        // VFX Reconfigured: when the clouds are drawn (EVE's composite material and its queue), logged once, with the render stack.
        static bool reportedDraw;
        static void ReportCloudDraw()
        {
            var text=new System.Text.StringBuilder("[VFXR] EVE cloud materials (shader, queue):");
            var seen=new System.Collections.Generic.HashSet<string>();
            foreach(Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if(r==null) continue;
                foreach(Material m in r.sharedMaterials)
                {
                    if(m==null||m.shader==null) continue;
                    string n=m.shader.name;
                    if(n.IndexOf("cloud",StringComparison.OrdinalIgnoreCase)<0&&n.IndexOf("raymarch",StringComparison.OrdinalIgnoreCase)<0&&n.IndexOf("EVE",StringComparison.Ordinal)<0) continue;
                    string entry=n+" "+m.renderQueue+(r.enabled?"":" (off)");
                    if(seen.Add(entry)) text.Append(" | "+entry);
                }
            }
            if(seen.Count==0) text.Append(" none on renderers (drawn by command buffers: see the render stack)");
            Debug.Log(text.ToString());
        }
        static void Find()
        {
            foreach(AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
            {
                if(a.name!="Atmosphere") continue;
                cloudsObject=a.assembly.GetType("Atmosphere.CloudsObject");
                Type volume=a.assembly.GetType("Atmosphere.CloudsRaymarchedVolume");
                if(cloudsObject==null||volume==null)
                {
                    Debug.Log("[VFXR] EVE found, but not its raymarched cloud types (CloudsObject "+(cloudsObject!=null)+", CloudsRaymarchedVolume "+(volume!=null)+"): explosions are drawn over the clouds");
                    cloudsObject=null; return;
                }
                const BindingFlags any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
                bodyField=cloudsObject.GetField("body",any); layerField=cloudsObject.GetField("layerRaymarchedVolumeV5",any);
                inner=volume.GetProperty("InnerSphereRadius",BindingFlags.Public|BindingFlags.Instance);
                outer=volume.GetProperty("OuterSphereRadius",BindingFlags.Public|BindingFlags.Instance);
                planet=volume.GetProperty("PlanetRadius",BindingFlags.Public|BindingFlags.Instance);
                if(inner==null||outer==null||planet==null||bodyField==null||layerField==null)
                {
                    var fields=new System.Text.StringBuilder();
                    foreach(FieldInfo f in cloudsObject.GetFields(any)) fields.Append(f.Name+":"+f.FieldType.Name+" ");
                    Debug.Log("[VFXR] EVE's cloud layers not readable (body "+(bodyField!=null)+", layer "+(layerField!=null)+", radii "+(inner!=null&&outer!=null&&planet!=null)+
                        "): explosions are drawn over the clouds. CloudsObject fields: "+fields);
                    cloudsObject=null; return;
                }
                for(Type t=a.assembly.GetType("Atmosphere.CloudsManager");t!=null&&eveList==null;t=t.BaseType)
                    eveList=t.GetField("ObjectList",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.DeclaredOnly);
                if(eveList==null) Debug.Log("[VFXR] EVE's list of its clouds not found: they're looked for on reaching each body");
                return;
            }
            Debug.Log("[VFXR] EVE (Atmosphere.dll) not loaded: no cloud layers to hide explosions behind");
        }
    }
}
