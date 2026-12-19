using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using VFXReconfigured.Core;
namespace VFXReconfigured.Ksp
{
    // VFX Reconfigured's settings: the defaults from a VFX_RECONFIGURED node in GameData (none shipped), then the player's
    // file (PluginData/settings.cfg, written by the window).
    internal static class AddonStore
    {
        internal const string Node="VFX_RECONFIGURED";
        static AddonSettings current;
        internal static int Version { get; private set; }
        internal static AddonSettings Settings { get { if(current==null) current=Read(); return current; } }
        static string UserFile { get { return Path.Combine(ModPaths.PluginData,"settings.cfg"); } }
        static AddonSettings Defaults()
        {
            var s=new AddonSettings();
            try
            {
                ConfigNode[] nodes=GameDatabase.Instance!=null?GameDatabase.Instance.GetConfigNodes(Node):new ConfigNode[0];
                if(nodes.Length>0) Apply(nodes[nodes.Length-1],s);
            }
            catch(Exception) { }
            s.Validate(); return s;
        }
        static AddonSettings Read()
        {
            AddonSettings s=Defaults();
            try
            {
                if(File.Exists(UserFile))
                {
                    ConfigNode root=ConfigNode.Load(UserFile);
                    ConfigNode n=root!=null?(root.GetNode(Node)??root):null;
                    if(n!=null) Apply(n,s);
                }
            }
            catch(Exception ex) { Debug.LogWarning("[VFXR] Settings file ignored: "+ex.GetType().Name); }
            s.Validate(); return s;
        }
        static void Apply(ConfigNode n,AddonSettings s)
        {
            s.Enabled=Flag(n,"enabled",s.Enabled); s.ExoticFuels=Flag(n,"exoticFuels",s.ExoticFuels);
            s.BatterySparks=Flag(n,"batterySparks",s.BatterySparks); s.Recolours=Flag(n,"recolours",s.Recolours);
            s.Lighting=Flag(n,"lighting",s.Lighting); s.Debug=Flag(n,"debug",s.Debug); s.HideOtherButtons=Flag(n,"hideOtherButtons",s.HideOtherButtons); s.OwnExplosions=Flag(n,"ownExplosions",s.OwnExplosions); s.LingeringClouds=Flag(n,"lingeringClouds",s.LingeringClouds); s.Lightning=Flag(n,"lightning",s.Lightning);
            s.MaxLights=(int)Number(n,"maxLights",s.MaxLights); s.MaxEffects=(int)Number(n,"maxEffects",s.MaxEffects);
            s.ParticlesPerEffect=(int)Number(n,"particlesPerEffect",s.ParticlesPerEffect); s.Distance=Number(n,"distance",s.Distance);
        }
        static ConfigNode Write(AddonSettings s)
        {
            var n=new ConfigNode(Node);
            Add(n,"enabled",s.Enabled); Add(n,"exoticFuels",s.ExoticFuels); Add(n,"batterySparks",s.BatterySparks); Add(n,"recolours",s.Recolours);
            Add(n,"lighting",s.Lighting); Add(n,"debug",s.Debug); Add(n,"hideOtherButtons",s.HideOtherButtons); Add(n,"ownExplosions",s.OwnExplosions); Add(n,"lingeringClouds",s.LingeringClouds); Add(n,"lightning",s.Lightning); Add(n,"maxLights",s.MaxLights); Add(n,"maxEffects",s.MaxEffects);
            Add(n,"particlesPerEffect",s.ParticlesPerEffect); Add(n,"distance",s.Distance);
            return n;
        }
        internal static void Touch() { Version++; }
        internal static bool Save()
        {
            string temporary=UserFile+".tmp";
            try
            {
                Directory.CreateDirectory(ModPaths.PluginData);
                var root=new ConfigNode(); root.AddNode(Write(Settings));
                if(!root.Save(temporary)) throw new IOException("ConfigNode could not write the settings file.");
                if(File.Exists(UserFile)) File.Replace(temporary,UserFile,UserFile+".bak");
                else File.Move(temporary,UserFile);
                return true;
            }
            catch(Exception ex) { Debug.LogWarning("[VFXR] Settings not saved: "+ex.GetType().Name+": "+ex.Message); return false; }
            finally { try { if(File.Exists(temporary)) File.Delete(temporary); } catch(IOException) { } catch(UnauthorizedAccessException) { } }
        }
        internal static void Reset() { Settings.CopyFrom(Defaults()); Version++; }
        // The resource kinds VEFX's and other mods' configs declare (VOLUMETRIC_EXPLOSION_RESOURCE): which parts are batteries.
        internal static void Resources(ResourceClassifier resources)
        {
            try
            {
                foreach(ConfigNode n in GameDatabase.Instance.GetConfigNodes("VOLUMETRIC_EXPLOSION_RESOURCE"))
                { ResourceKind kind; if(Enum.TryParse<ResourceKind>(n.GetValue("kind"),true,out kind)) resources.Register(n.GetValue("name"),kind); }
            }
            catch(Exception) { }
        }
        static void Add(ConfigNode n,string key,bool v) { n.AddValue(key,v?"true":"false"); }
        static void Add(ConfigNode n,string key,double v) { n.AddValue(key,v.ToString("R",CultureInfo.InvariantCulture)); }
        static bool Flag(ConfigNode n,string key,bool fallback) { bool b; return bool.TryParse(n.GetValue(key),out b)?b:fallback; }
        static double Number(ConfigNode n,string key,double fallback)
        { double d; return double.TryParse(n.GetValue(key),NumberStyles.Float,CultureInfo.InvariantCulture,out d)&&!double.IsNaN(d)&&!double.IsInfinity(d)?d:fallback; }
    }
}
