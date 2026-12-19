using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildVolumes
{
    // A shader that failed to import: Unity's own messages for it go to the log before the build stops (a bare
    // "import failed" said nothing about why: a compile error, or the shader compiler not running at all).
    static void Require(Shader s,string failure)
    {
        if(s!=null&&!ShaderUtil.ShaderHasError(s)) return;
        if(s!=null)
        {
            // A warm scratch Library can keep a stale error flag on a shader that compiles (it built after a clean
            // Library, then failed on the next run with no message): import it again, once, and look again.
            string path=AssetDatabase.GetAssetPath(s);
            Debug.LogWarning("[VFXR] "+s.name+" is flagged with an error; importing it again ("+path+").");
            LogMessages(s);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            Shader again=AssetDatabase.LoadAssetAtPath<Shader>(path);
            if(again!=null&&!ShaderUtil.ShaderHasError(again)) { Debug.Log("[VFXR] "+s.name+": fine after importing it again."); return; }
            if(again!=null) LogMessages(again);
        }
        else Debug.LogError("[VFXR] "+failure+" (the shader asset was not found or not imported)");
        throw new Exception(failure);
    }

    // Unity's messages for a shader (ShaderUtil.GetShaderMessages, by reflection; in 2019.4 their parts are properties).
    static void LogMessages(Shader s)
    {
        try
        {
            var get=typeof(ShaderUtil).GetMethod("GetShaderMessages",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static,null,new[]{typeof(Shader)},null);
            var msgs=get!=null?get.Invoke(null,new object[]{s}) as System.Array:null;
            if(msgs==null||msgs.Length==0) { Debug.LogError("[VFXR] "+s.name+": Unity reports an error but gave no message."); return; }
            foreach(object m in msgs)
            {
                var ty=m.GetType();
                Func<string,object> part=n=>{ var pr=ty.GetProperty(n); if(pr!=null) return pr.GetValue(m,null); var f=ty.GetField(n); return f!=null?f.GetValue(m):null; };
                Debug.LogError("[VFXR] shader "+part("severity")+" in "+s.name+": "+part("message")+" "+part("messageDetails")+" ("+part("file")+":"+part("line")+", "+part("platform")+")");
            }
        }
        catch(Exception e) { Debug.LogError("[VFXR] couldn't read the shader messages: "+e.Message); }
    }

    // VFX Reconfigured 1.0: its own shaders (the exotic glow, the gravitational lens, the tinting spheres, the sparks'
    // particles) in Assets/vfxr-<platform>.unity3d. VEFX's own shaders are its own bundle's.
    static readonly string[] Shaders={"ExoticGlow","GravLens","TintSphere","Particle","BlastCloud","BlastCanopy"};
    public static void Build()
    {
        try
        {
            if(Application.unityVersion!="2019.4.18f1") throw new Exception("Unity 2019.4.18f1 required.");
            string platform=Environment.GetEnvironmentVariable("VFXR_BUNDLE_TARGET")??"windows";
            BuildTarget target=platform=="mac"?BuildTarget.StandaloneOSX:BuildTarget.StandaloneWindows64;
            string output=Environment.GetEnvironmentVariable("VFXR_BUNDLE_OUTPUT");
            if(string.IsNullOrEmpty(output)) throw new Exception("Output directory required.");
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,target))
                throw new Exception("Install Unity standalone support for requested target: "+platform);
            PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);
            PlayerSettings.SetGraphicsAPIs(target,platform=="mac"?
                new[]{GraphicsDeviceType.Metal,GraphicsDeviceType.OpenGLCore}:
                new[]{GraphicsDeviceType.Direct3D11,GraphicsDeviceType.OpenGLCore});
            AssetDatabase.Refresh();
            var shaders=new List<Shader>(); var paths=new List<string>();
            foreach(string name in Shaders)
            {
                string path="Assets/Shaders/"+name+".shader";
                Shader s=AssetDatabase.LoadAssetAtPath<Shader>(path);
                Require(s,name+" shader import failed.");
                shaders.Add(AssetDatabase.LoadAssetAtPath<Shader>(path)); paths.Add(path);
            }
            Directory.CreateDirectory(output);
            var bundle=new AssetBundleBuild { assetBundleName="vfxr-"+platform+".unity3d", assetNames=paths.ToArray() };
            if(BuildPipeline.BuildAssetBundles(output,new[]{bundle},BuildAssetBundleOptions.ForceRebuildAssetBundle|
                BuildAssetBundleOptions.ChunkBasedCompression,target)==null) throw new Exception("Bundle build failed.");
            foreach(Shader compiled in shaders)
                foreach(var message in ShaderUtil.GetShaderMessages(compiled))
                    if(message.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        throw new Exception(compiled.name+": "+message.message);
            bool host=platform=="windows"&&Application.platform==RuntimePlatform.WindowsEditor ||
                platform=="mac"&&Application.platform==RuntimePlatform.OSXEditor;
            if(host)
            {
                AssetBundle loaded=AssetBundle.LoadFromFile(Path.Combine(output,bundle.assetBundleName));
                if(loaded==null) throw new Exception("Built bundle could not be reloaded.");
                try
                {
                    foreach(string path in paths)
                    {
                        Shader s=loaded.LoadAsset<Shader>(path);
                        if(s==null||!s.isSupported) throw new Exception("Built shader "+path+" unsupported on host graphics API.");
                    }
                }
                finally { loaded.Unload(true); }
            }
            File.WriteAllText(Path.Combine(output,"unity-validation.json"),
                "{\"unity\":\""+Application.unityVersion+"\",\"target\":\""+platform+
                "\",\"bundle_built\":true,\"host_load_check\":"+host.ToString().ToLowerInvariant()+
                ",\"graphics_api\":\""+SystemInfo.graphicsDeviceType+"\",\"ksp_test\":false}");
            Debug.Log("[VFXR] Shader bundle built: "+platform+"; loaded back on this machine: "+host);
            EditorApplication.Exit(0);
        }
        catch(Exception ex) { Debug.LogError("[VFXR] "+ex); EditorApplication.Exit(1); }
    }
}
