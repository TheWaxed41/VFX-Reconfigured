using System;
using System.Globalization;
using UnityEngine;
using VFXReconfigured.Core;
namespace VFXReconfigured.Ksp
{
    // VFX Reconfigured 1.3: the Mushroom Bomb's lingering cloud decks (Core/Canopy.cs) saved with the game, so they stay
    // through time warp, scene changes and reloads (and a reload brings back the ones the save had).
    [KSPScenario(ScenarioCreationOptions.AddToAllGames,GameScenes.FLIGHT,GameScenes.SPACECENTER,GameScenes.TRACKSTATION)]
    public sealed class CanopyScenario : ScenarioModule
    {
        const string Node="VFXR_CANOPY";
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;

        public override void OnLoad(ConfigNode node)
        {
            CanopyStore.All.Clear();
            try
            {
                foreach(ConfigNode n in node.GetNodes(Node))
                {
                    var c=new CanopyPlan { Body=n.GetValue("body"), Lat=D(n,"lat"), Lon=D(n,"lon"), StartUT=D(n,"start"), Delay=D(n,"delay"),
                        Mid=D(n,"mid"), Thickness=D(n,"thickness"), StartRadius=D(n,"startRadius"), MaxRadius=D(n,"maxRadius"),
                        SpreadSeconds=D(n,"spread",1200), Life=D(n,"life"), Seed=(float)D(n,"seed") };
                    // (1.3.4) the Mushroom Bomb's cloud lingering with it
                    ConfigNode m=n.GetNode("CLOUD");
                    if(m!=null)
                        c.Cloud=new BlastCloudPlan { Look=CloudLook.Mushroom, Kilotons=D(m,"kt"), Air=D(m,"air"), Height=D(m,"height",1e9),
                            Seed=(float)D(m,"seed"), Altitude=D(m,"alt"), ScaleHeight=D(m,"scaleHeight",1e9), Tropopause=D(m,"tropopause",1e9),
                            AirTop=D(m,"airTop",1e9), Ceiling=D(m,"ceiling",1e9), LingerSeconds=D(m,"linger") };
                    if(!string.IsNullOrEmpty(c.Body)&&c.Life>0&&c.MaxRadius>0) CanopyStore.Add(c);
                }
                CanopyStore.Prune(Planetarium.GetUniversalTime());
            }
            catch(Exception e) { Debug.LogWarning("[VFXR] Couldn't load the lingering clouds: "+e.Message); }
        }

        public override void OnSave(ConfigNode node)
        {
            try
            {
                CanopyStore.Prune(Planetarium.GetUniversalTime());
                foreach(CanopyPlan c in CanopyStore.All)
                {
                    ConfigNode n=node.AddNode(Node);
                    n.AddValue("body",c.Body); Add(n,"lat",c.Lat); Add(n,"lon",c.Lon); Add(n,"start",c.StartUT); Add(n,"delay",c.Delay);
                    Add(n,"mid",c.Mid); Add(n,"thickness",c.Thickness); Add(n,"startRadius",c.StartRadius); Add(n,"maxRadius",c.MaxRadius);
                    Add(n,"spread",c.SpreadSeconds); Add(n,"life",c.Life); Add(n,"seed",c.Seed);
                    BlastCloudPlan b=c.Cloud;
                    if(b!=null&&Planetarium.GetUniversalTime()-c.StartUT<b.Life)
                    {
                        ConfigNode m=n.AddNode("CLOUD");
                        Add(m,"kt",b.Kilotons); Add(m,"air",b.Air); Add(m,"height",b.Height); Add(m,"seed",b.Seed); Add(m,"alt",b.Altitude);
                        Add(m,"scaleHeight",b.ScaleHeight); Add(m,"tropopause",b.Tropopause); Add(m,"airTop",b.AirTop); Add(m,"ceiling",b.Ceiling);
                        Add(m,"linger",b.LingerSeconds);
                    }
                }
            }
            catch(Exception e) { Debug.LogWarning("[VFXR] Couldn't save the lingering clouds: "+e.Message); }
        }

        static double D(ConfigNode n,string key,double fallback=0)
        {
            double v; return double.TryParse(n.GetValue(key),NumberStyles.Float,Inv,out v)&&!double.IsNaN(v)&&!double.IsInfinity(v)?v:fallback;
        }
        static void Add(ConfigNode n,string key,double v) { n.AddValue(key,v.ToString("R",Inv)); }
    }
}
