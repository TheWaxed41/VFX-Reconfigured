using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
namespace VFXReconfigured.Rendering
{
    // VFX Reconfigured 1.0: its own shaders (Assets/vfxr-windows.unity3d, built by tools/shaders.py): the exotic glows
    // (ExoticGlow), the gravitational lens (GravLens), the tinting spheres, recolours and glowing volumes other mods ask for
    // (TintSphere) and the sparks' particles (Particle). Their names are VFXReconfigured/..., and the bundle has a name of its
    // own: Unity refuses a second bundle with the same name, and VEFX's own bundle is loaded too.
    // Without the bundle (or on an unsupported API) only the sparks are drawn, with the game's particle shaders.
    internal sealed class AddonAssets : IDisposable
    {
        internal Material ExoticGlow, Lens, TintSphere, BlastCloud;   // (1.2: BlastCloud, the antimatter and mushroom explosions)
        internal Material BlastCanopy, Bolt;   // (1.3: the Mushroom Bomb's lingering deck; lightning bolts, additive)
        internal readonly Material Glow, Cloud;     // the sparks' additive and alpha-blended sprites
        Shader ownedGlow, ownedLens, ownedTint, ownedCloud, ownedCanopy, particle;
        Texture2D boltTexture;
        readonly Texture2D glowTexture, cloudTexture;
        internal string Status="no bundle";
        internal const string BundleFile="vfxr-windows.unity3d";

        static string BundlePath()
        {
            // Beside this DLL first (Plugins/../Assets): a copy one folder too deep still finds it.
            try
            {
                string plugins=Path.GetDirectoryName(typeof(AddonAssets).Assembly.Location);
                string beside=Path.Combine(Path.Combine(Path.GetDirectoryName(plugins),"Assets"),BundleFile);
                if(File.Exists(beside)) return beside;
            }
            catch(Exception) { }
            string usual=Path.Combine(ModPaths.Assets,BundleFile);
            return File.Exists(usual)?usual:null;
        }

        internal AddonAssets()
        {
            LoadBundle();
            Shader additive=particle??Find("glow",new[]{"KSP/Particles/Additive","Legacy Shaders/Particles/Additive","Particles/Additive","Particles/Standard Unlit"});
            Shader alpha=particle??Find("cloud",new[]{"KSP/Particles/Alpha Blended","Legacy Shaders/Particles/Alpha Blended","Particles/Alpha Blended","Particles/Standard Unlit"});
            glowTexture=Texture(false); cloudTexture=Texture(true);
            Glow=new Material(additive) { mainTexture=glowTexture }; Configure(Glow,true);
            Cloud=new Material(alpha) { mainTexture=cloudTexture }; Configure(Cloud,false);
            if(particle!=null)
            {
                Glow.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha); Glow.SetFloat("_DstBlend",(float)BlendMode.One);
                Cloud.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha); Cloud.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                Glow.renderQueue=3001; Cloud.renderQueue=3000;
            }
            // (1.3) Lightning: the sparks' additive material with a soft line across it.
            boltTexture=new Texture2D(4,32,TextureFormat.RGBA32,false) { name="VFXR lightning", wrapMode=TextureWrapMode.Clamp };
            var line=new Color[4*32];
            for(int y=0;y<32;y++) { float v=(y+0.5f)/32*2-1, a=Mathf.Exp(-v*v*14)+0.25f*Mathf.Exp(-v*v*3); a=Mathf.Clamp01(a); for(int x=0;x<4;x++) line[y*4+x]=new Color(1,1,1,a); }
            boltTexture.SetPixels(line); boltTexture.Apply(false,true);
            Bolt=new Material(Glow) { mainTexture=boltTexture, name="VFXR lightning" }; Bolt.renderQueue=3002;
            Debug.Log("[VFXR] Assets: "+Status+"; sparks drawn with "+additive.name+" / "+alpha.name);
            if(BlastCloud==null) Debug.LogWarning("[VFXR] No usable BlastCloud shader in the bundle ("+Status+"): antimatter and mushroom explosions fall back on VEFX's, recoloured. Rebuild the shader bundle (tools/make.py without --no-shaders).");
        }

        void LoadBundle()
        {
            GraphicsDeviceType api=SystemInfo.graphicsDeviceType;
            if(api!=GraphicsDeviceType.Direct3D11&&api!=GraphicsDeviceType.OpenGLCore&&api!=GraphicsDeviceType.Metal) { Status="unsupported API "+api; return; }
            string path=BundlePath();
            if(path==null) { Status="missing Assets/"+BundleFile; return; }
            AssetBundle bundle=null;
            try
            {
                bundle=AssetBundle.LoadFromFile(path);
                if(bundle==null) { Status="the bundle did not load"; return; }
                ownedGlow=Supported(bundle,"ExoticGlow"); if(ownedGlow!=null) ExoticGlow=new Material(ownedGlow);
                ownedLens=Supported(bundle,"GravLens"); if(ownedLens!=null) Lens=new Material(ownedLens);
                ownedTint=Supported(bundle,"TintSphere"); if(ownedTint!=null) TintSphere=new Material(ownedTint);
                ownedCloud=Supported(bundle,"BlastCloud"); if(ownedCloud!=null) BlastCloud=new Material(ownedCloud);
                ownedCanopy=Supported(bundle,"BlastCanopy"); if(ownedCanopy!=null) BlastCanopy=new Material(ownedCanopy);
                particle=Supported(bundle,"Particle");
                Status="bundle loaded (glow "+(ExoticGlow!=null)+", lens "+(Lens!=null)+", tint "+(TintSphere!=null)+
                    (TintSphere!=null?" with "+TintSphere.passCount+" passes":"")+", particles "+(particle!=null)+", blast cloud "+(BlastCloud!=null)+", lingering cloud "+(BlastCanopy!=null)+")";
            }
            catch(Exception ex) { Status="bundle failed: "+ex.GetType().Name+": "+ex.Message; }
            finally { if(bundle!=null) bundle.Unload(false); }
        }
        static Shader Supported(AssetBundle bundle,string name)
        {
            Shader shader=bundle.LoadAsset<Shader>("Assets/Shaders/"+name+".shader");
            return shader!=null&&shader.isSupported?shader:null;
        }
        static Shader Find(string role,string[] candidates)
        {
            foreach(string name in candidates) { Shader s=Shader.Find(name); if(s!=null&&s.isSupported) return s; }
            throw new InvalidOperationException("No supported "+role+" particle shader on "+SystemInfo.graphicsDeviceType+".");
        }
        // VEFX 1.1's procedural sprites (ProceduralAssets): a soft spark, a layered noise puff.
        static void Configure(Material material,bool additive)
        {
            if(material.HasProperty("_TintColor")) material.SetColor("_TintColor",Color.white);
            if(material.HasProperty("_Color")) material.SetColor("_Color",Color.white);
            if(!material.HasProperty("_Mode")) return;
            material.SetFloat("_Mode",additive?4:2);
            material.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend",(int)(additive?BlendMode.One:BlendMode.OneMinusSrcAlpha));
            material.SetInt("_ZWrite",0);
            material.DisableKeyword("_ALPHATEST_ON"); material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.EnableKeyword("_ALPHABLEND_ON"); material.renderQueue=3000;
        }
        static Texture2D Texture(bool turbulent)
        {
            const int side=64; Texture2D t=new Texture2D(side,side,TextureFormat.RGBA32,false);
            t.name=turbulent?"VFXR noise puff":"VFXR soft spark"; t.wrapMode=TextureWrapMode.Clamp;
            Color[] data=new Color[side*side];
            for(int y=0;y<side;y++) for(int x=0;x<side;x++)
            {
                float u=(x+0.5f)/side*2-1, v=(y+0.5f)/side*2-1;
                float edge=Mathf.Clamp01(1-u*u-v*v);
                float n=turbulent?(0.45f+0.35f*Mathf.PerlinNoise(u*3.7f+12,v*3.7f+7)+0.2f*Mathf.PerlinNoise(u*11+2,v*11+19)):1;
                float a=edge*edge*n;
                if(!turbulent) a=0.5f*Mathf.Exp(-(u*u+v*v)*18)*(edge>0?1:0)+0.5f*edge*edge;
                data[y*side+x]=turbulent?new Color(n,n,n,a):new Color(a,a,a,a);
            }
            t.SetPixels(data); t.Apply(false,true); return t;
        }
        public void Dispose()
        {
            foreach(UnityEngine.Object o in new UnityEngine.Object[]{ExoticGlow,Lens,TintSphere,BlastCloud,BlastCanopy,Bolt,boltTexture,Glow,Cloud,glowTexture,cloudTexture,ownedGlow,ownedLens,ownedTint,ownedCloud,ownedCanopy,particle})
                if(o!=null) UnityEngine.Object.Destroy(o);
            ExoticGlow=null; Lens=null; TintSphere=null; BlastCloud=null; BlastCanopy=null; Bolt=null;
        }
    }
}
