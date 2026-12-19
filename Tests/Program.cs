using System;
using VFXReconfigured.Core;
class Program
{
    static int count;
    static void Check(bool b,string label) { if(!b) throw new Exception(label); count++; Console.WriteLine("PASS "+label); }
    static ResourceSnapshot R(string name,double mass,double amount=1) { return new ResourceSnapshot(name,amount,10,mass); }
    static PartSnapshot Part(double density,ResourceSnapshot[] resources=null,double speed=100,double mass=1000,int instance=1,Guid? vessel=null,Vec3? pos=null)
    {
        return new PartSnapshot((uint)instance,instance,vessel??new Guid("11111111-1111-1111-1111-111111111111"),"test",
            pos??new Vec3(),new Vec3(0,-speed,0),new Vec3(0,3000,0),new Vec3(),new Vec3(2,2,4),mass,300,
            new string[0],resources??new ResourceSnapshot[0],new EnvironmentContext("test body",density,101,9.81,0,true,false,false,new Vec3(0,1,0)));
    }
    static void LocalizationChecks()
    {
        string[] languages={"en-us","fr-fr","de-de","es-es","it-it","pt-br","ru","ja","zh-cn"};
        foreach(string language in languages)
            Check(new UiText(language).Language==language,"KSP language recognized: "+language);
        Check(new UiText(" FR_fr ").Language=="fr-fr","KSP language codes tolerate case and separator variants");
        Check(new UiText("ja-JP").Language=="ja"&&new UiText("ru-RU").Language=="ru","Japanese and Russian regional aliases resolve");
        Check(new UiText(null).Language=="en-us"&&new UiText("unknown").Language=="en-us","Unknown or unset language uses English");
        var originalCulture=System.Globalization.CultureInfo.CurrentCulture;
        var french=new UiText("fr-fr",tag=>tag=="#VFXR_Settings"?"Réglages":null);
        Check(french.Get("Settings","Settings")=="Réglages","Native KSP tags select the localized UI text");
        Check(french.Get("Missing","English fallback")=="English fallback","Missing translations use readable English");
        Check(new UiText("fr-fr",tag=>tag).Get("Settings","Settings")=="Settings","Unresolved tags are never shown as labels");
        Check(new UiText("fr-fr",tag=>"").Get("Settings","Settings")=="Settings","Empty translations use English");
        Check((1.25).ToString("0.00",french.Culture)=="1,25"&&(1.25).ToString("0.00",new UiText("en-us").Culture)=="1.25",
            "Numbers follow the game language rather than the operating system");
        Check(System.Globalization.CultureInfo.CurrentCulture.Equals(originalCulture),"UI localization does not change another mod's culture");
        int lookups=0;
        var cached=new UiText("ja",tag=>{ lookups++; return "設定"; });
        Check(cached.Get("Settings","Settings")=="設定"&&cached.Get("Settings","Settings")=="設定"&&lookups==1,
            "Localized Unicode labels are cached without repeated dictionary lookups");
        var format=new UiText("fr-fr",tag=>"Profil : <<1>> / <<2>>");
        Check(format.Format("Preset","Preset: {0} / {1}","Haute",1.5)=="Profil : Haute / 1,5",
            "KSP numbered localization arguments preserve localized numbers");
        Check(new UiText("en-us",tag=>"Broken {9}").Format("Value","Value: {0}",7)=="Value: 7",
            "Malformed translated formatting does not break the settings window");
        Check(new UiText("fr-fr").Format("Value","Value: {0}",1.5)=="Value: 1,5","Fallback messages retain the selected numeric culture");
    }
    static void BlastCloudChecks()
    {
        var air=new BlastCloudPlan { Look=CloudLook.Antimatter, Kilotons=5, Air=1, Height=5 };
        var early=air.At(0.05); var mid=air.At(20); var late=air.At(air.Life*0.95);
        Check(early.Visible&&early.Heat>0.9&&early.CapHeight<air.Fireball,"A young antimatter fireball is white-hot and has not risen");
        Check(mid.CapHeight>early.CapHeight&&mid.CapRadius>early.CapRadius&&mid.Roll>0.5&&mid.Heat<0.2,"It rises, widens, rolls into a cap and cools");
        Check(mid.StemStrength>0.5&&new BlastCloudPlan{Kilotons=5,Air=1,Height=5000}.At(20).StemStrength==0,"A burst near the ground draws up a stem; a high air burst does not");
        Check(late.Smoke<0.5&&!air.At(air.Life+1).Visible,"The cloud fades out at the end of its life");
        Check(mid.CapHeight-0.0<=mid.BoundCentre+mid.BoundRadius&&-air.Height>=mid.BoundCentre-mid.BoundRadius-1,"The bounding sphere holds the cap and the stem down to the ground");
        Check(air.Top<=40000&&new BlastCloudPlan{Kilotons=50000,Air=1}.Top<=40000&&new BlastCloudPlan{Kilotons=0.001,Air=1}.Top>=3*new BlastCloudPlan{Kilotons=0.001,Air=1}.Fireball,"The cloud's top is capped at 40 km and clears its own fireball");
        var space=new BlastCloudPlan { Look=CloudLook.Antimatter, Kilotons=5, Air=0 };
        var s1=space.At(0.5); var s2=space.At(2);
        Check(space.Space&&s2.ShellRadius>s1.ShellRadius&&s2.ShellGlow<s1.ShellGlow&&s1.Smoke==0&&space.Life<10,"In space: a glowing shell that expands and fades, no smoke, short-lived");
        var huge=new BlastCloudPlan { Look=CloudLook.Antimatter, Kilotons=500000, Air=1, Height=5 };
        var h30=huge.At(30);
        Check(h30.Roll>0.95&&h30.StemStrength>0.9&&h30.CapHeight>0.4*huge.Top&&h30.CapHeight-h30.CapRadius>0,"Even a 500 Mt burst has risen into a mushroom on a stem within half a minute");
        Check(air.At(0.5).ShockStrength>0.1&&air.At(0.5).ShockRadius>air.Fireball&&air.At(8).ShockStrength<0.01,"The condensation dome races out past the fireball and is gone in seconds");
        Check(air.At(3).SurgeStrength>0.5&&air.At(6).SurgeRadius>air.At(1).SurgeRadius&&new BlastCloudPlan{Kilotons=5,Air=1,Height=5000}.At(3).SurgeStrength==0,"A ground burst throws up a spreading ring of dust; a high air burst does not");
        Check(air.At(0.02).Wash>0.9&&air.At(2).Wash<0.01&&air.At(0.5).Glare>air.At(0.5).Wash,"The flash whites out the screen for a moment; its glare lasts a little longer");
        var b3=huge.At(3); Check(b3.BoundCentre+b3.BoundRadius>=b3.ShockRadius&&b3.BoundRadius>=b3.SurgeRadius,"The bounding sphere holds the dome and the dust ring");
        Func<double,double,double,BlastCloudPlan> kerbin=(kt,alt,airK)=>new BlastCloudPlan{Look=CloudLook.Antimatter,Kilotons=kt,Air=airK,Height=alt>0?alt:5,Altitude=alt,ScaleHeight=5600,Tropopause=12000,AirTop=70000};
        var small=kerbin(5,0,1); var big=kerbin(5000,0,1); var bigFree=new BlastCloudPlan{Look=CloudLook.Antimatter,Kilotons=5000,Air=1,Height=5};
        Check(small.Pancake==0&&Math.Abs(small.Top-small.FreeTop)<1e-6,"A small cloud that stays under the tropopause is unchanged by it");
        Check(big.Top<bigFree.Top&&big.Top>12000&&big.Pancake>0.5,"A big cloud stalls at the tropopause, punching only partway past it");
        var bl=big.At(80); var bf=bigFree.At(80);
        Check(bl.Squash>2&&bl.CapRadius>bf.CapRadius&&bl.StemRadius<0.5*bl.CapRadius,"Stalled under the tropopause, its cap flattens and spreads out into an anvil over a narrow stem");
        var high=kerbin(50,18000,0.08);
        Check(high.Pancake>0.9&&high.Top<high.FreeTop&&high.Thickness<0.6,"A burst above the tropopause barely climbs, spreads flat and leaves a thin cloud");
        Check(big.At(2).ShockStretch>0.1&&bigFree.At(2).ShockStretch<0.001,"The shock dome stretches up into the thinner air above");
        var bomb=kerbin(2000,0,1); bomb.Look=CloudLook.Mushroom;
        Check(bomb.LingerFire(60)>0.9&&bomb.LingerFire(1)<0.1&&bomb.LingerFire(bomb.Life*0.95)<0.01&&kerbin(2000,0,1).LingerFire(60)==0,"The Mushroom Bomb's fire lingers in its cloud for minutes, then dies down; antimatter has none");
        var deck=CanopyPlan.ForCloud(bomb,600000,21600); deck.StartUT=1000;
        Check(deck.MaxRadius==100000&&deck.Life==3*21600&&deck.Mid>12000&&deck.Mid<25000,"The lingering deck spreads to 100 km, high up, and lasts three days");
        var d1=deck.At(1000+deck.Delay+30); var d2=deck.At(1000+deck.Delay+3600); var d3=deck.At(1000+deck.Life-60);
        Check(!deck.At(1000+1).Visible&&d1.Visible&&d1.Radius<0.2*deck.MaxRadius&&d2.Radius>0.9*deck.MaxRadius&&d2.Opacity>0.99,"It spreads out of the cap, covering 100 km within an hour");
        Check(d3.Opacity<0.05&&deck.Expired(1000+deck.Life)&&!deck.At(1000+deck.Life).Visible,"It thins out over its last day and is gone after three");
        Check(CanopyPlan.Through(1,1,1)<0.01&&CanopyPlan.Through(1,1,0.2)<CanopyPlan.Through(1,1,1)&&CanopyPlan.Through(0,1,1)==1,"Under it, little sunlight gets through, less with the sun low; none is stopped outside it");
        Check(CanopyPlan.ForCloud(bomb,60000,21600).MaxRadius<=0.35*60000+1e-6||CanopyPlan.ForCloud(bomb,60000,21600).MaxRadius==2*bomb.CapFinal,"On a small world it spreads over at most a third of its radius");
        var capped=kerbin(2000,0,1); capped.Look=CloudLook.Mushroom; capped.Ceiling=3920;
        var cs=capped.At(60); var ac=kerbin(2000,0,1).At(60);
        Check(Math.Abs(capped.Top-3920)<1&&capped.Pancake==1&&cs.CapHeight<3920,"The Mushroom Bomb's cap stops at the weather's cloud deck");
        Check(cs.Squash<ac.Squash&&cs.Roll<ac.Roll&&cs.StemRadius/cs.CapRadius>1.4*ac.StemRadius/ac.CapRadius,"Its cap is rounder than antimatter's, on a thicker stem");
        var low=CanopyPlan.ForCloud(capped,600000,21600,3920,2800);
        Check(low.Mid==3920&&low.Thickness==2800,"Its lingering deck lies in the weather's cloud deck");
        low.StartUT=0; var capAt=capped.At(low.Delay); var young=low.At(low.Delay+1); var older=low.At(low.Delay+400);
        Check(young.Visible&&young.Radius<capAt.CapRadius&&low.Delay<=capped.RiseSeconds+0.01,"It forms inside the cap as the cap stalls");
        Check((older.Radius-young.Radius)/(low.MaxRadius-young.Radius)>0.6&&low.At(low.Delay+40).Opacity>0.99,"It spreads out most of the way within about seven minutes, thickening within a minute");
        var ling=kerbin(2000,0,1); ling.Look=CloudLook.Mushroom; ling.Ceiling=5200; ling.LingerSeconds=21600;
        var l1=ling.At(ling.ActiveLife+600); var l2=ling.At(15000); var l3=ling.At(21700);
        Check(ling.Life==21600&&l1.Visible&&l2.Visible&&!l3.Visible&&l1.Linger<0.01&&l2.Smoke>0.5*ling.Thickness&&l2.SurgeStrength<0.01,"The Mushroom Bomb's cloud lingers a day, its fire and dust gone, its smoke hanging on");
        Check(kerbin(2000,0,1).Life<500,"Without its lingering deck it goes as before");
        var syn=ThunderSynth.Generate(5,true,22050); var synFar=ThunderSynth.Generate(5,false,22050);
        float crack=0,tail=0; for(int i=0;i<2205;i++) crack=Math.Max(crack,Math.Abs(syn[i])); for(int i=syn.Length-2205;i<syn.Length;i++) tail=Math.Max(tail,Math.Abs(syn[i]));
        Check(syn.Length>5*22050&&synFar.Length>6*22050&&crack>0.3f&&tail<0.05f&&Array.TrueForAll(syn,v=>!float.IsNaN(v)&&Math.Abs(v)<=0.91f),"Thunder: a loud crack up close, rumbling away to silence over several seconds");
        CanopyStore.All.Clear(); for(int i=0;i<CanopyStore.Max+2;i++) CanopyStore.Add(new CanopyPlan{Life=10,StartUT=i});
        CanopyStore.Prune(13); Check(CanopyStore.All.Count==CanopyStore.Max-2&&CanopyStore.All.TrueForAll(c=>c.StartUT>3),"Only the newest decks are kept, and expired ones are dropped");
        CanopyStore.All.Clear();
        Check(new BlastCloudPlan{Look=CloudLook.Mushroom}.GlowFloor>new BlastCloudPlan{Look=CloudLook.Antimatter}.GlowFloor,"The Mushroom Bomb's green glows on in its cloud; antimatter's only faintly");
    }
    static void Main()
    {
        try
        {
            LocalizationChecks();
            BlastCloudChecks();
            {
                var c=new ResourceClassifier();
                Check(c.Classify(Part(0,new[]{R("ElectricCharge",0)}))==PartKind.Battery,"Battery classification");
                Check(c.Lookup("UnknownModFuel")==ResourceKind.None,"Unknown resource conservative fallback");
                var dedup=new RecentEvents(4);
                Check(dedup.Accept(5,0)&&!dedup.Accept(5,0.1)&&dedup.Accept(6,0.1)&&dedup.Accept(5,3),"Duplicate destruction callbacks deduplicated with expiry");
                var cache=new SnapshotCache(8);
                cache.Capture(Part(1.225,pos:new Vec3(4,0,0)),EventKind.Destruction,new Vec3(4,0,0),0);
                DestructionEvent e=cache.Confirm(1,0.5,null);
                Check(e!=null&&e.Part.Position.X==4&&cache.Confirm(1,0.6,null)==null,"A captured part is confirmed once, where it was");
                cache.Capture(Part(1.225,instance:2,pos:new Vec3(100,0,0)),EventKind.Destruction,new Vec3(100,0,0),1);
                cache.Shift(new Vec3(40,0,0));
                Check(cache.Confirm(2,1.1,null).Part.Position.X==60,"A captured part follows the floating origin");
                Check(double.IsPositiveInfinity(Reentry.GasTime(0,10))&&Reentry.GasTime(1,10)<Reentry.GasTime(0.1,10)&&Reentry.GasTime(1,1e6)<=60,
                    "The gas keeps the vehicle's speed in vacuum and gives it up to thicker air faster");
                var a=new SplitRandom(7); var b=new SplitRandom(7); bool same=true; for(int i=0;i<20;i++) same&=a.Next()==b.Next();
                Check(same,"The seeded random sequence is the same every time");
            }
            {
                var missing=Requirements.Missing(new[]{"Assembly-CSharp","VolumetricExplosionFX"});
                Check(missing.Count==1&&missing[0]==Requirements.VgfxName,"Without Volumetric Ground FX the addon names it as missing");
                Check(Requirements.Missing(new[]{"volumetricexplosionfx","GroundBlastFx"}).Count==0,"Both installed (any case): nothing missing");
                Check(Requirements.Missing(null).Count==2,"Nothing loaded: both missing");
                var s=new AddonSettings{ MaxEffects=500, MaxLights=-3, ParticlesPerEffect=1, Distance=1e9 }; s.Validate();
                Check(s.MaxEffects==32&&s.MaxLights==0&&s.ParticlesPerEffect==16&&s.Distance==30000,"The addon's settings are kept within bounds");
                var d=new AddonSettings(); var copy=new AddonSettings{ Enabled=false, ExoticFuels=false, MaxEffects=3 }; d.CopyFrom(copy);
                Check(!d.Enabled&&!d.ExoticFuels&&d.MaxEffects==3&&d.Structure!=new AddonSettings().Structure,"Defaults copy back and a new pool size is seen");
            }
            {
                // Exotic fuels, found by resource name in any part.
                var am=Exotic.Of(Part(1.225,new[]{R("LiquidFuel",100,20),new ResourceSnapshot("Antimatter",300000,300000,3000)}));
                var gr=Exotic.Of(Part(1.225,new[]{new ResourceSnapshot("Graviolium",720,720,0)}));
                var none=Exotic.Of(Part(1.225,new[]{R("LiquidFuel",100,20),new ResourceSnapshot("Antimatter",0,10,0)}));
                Check(am.Kind==ExoticKind.Antimatter&&Math.Abs(am.Units-300000)<1e-6&&gr.Kind==ExoticKind.Graviolium&&none.Kind==ExoticKind.None,
                    "Antimatter and Graviolium are found in any part by resource name; an empty antimatter tank is ordinary");
                var amBig=Exotic.AntimatterWarhead(300000); var amRing=Exotic.AntimatterWarhead(0.05); var amFactory=Exotic.AntimatterWarhead(10);
                Check(amBig.Kind==WarheadKind.Nuke&&amBig.TntKg>2.4e8&&amBig.TntKg<2.8e8&&amRing.Kind!=WarheadKind.Nuke&&amRing.TntKg>30&&amRing.TntKg<55&&amFactory.Kind==WarheadKind.Bomb,
                    "Antimatter is drawn at a tenth of FFT's 36 GJ per unit: the biggest tank about 260 kt, the tiny ring a small blast");
                Check(Exotic.AntimatterGlowScale(1)>=3.5&&Exotic.AntimatterGlowScale(0.1)>Exotic.AntimatterGlowScale(1)&&Exotic.AntimatterGlowScale(0)<3&&
                    Exotic.AntimatterGlow(0)>1.2&&Exotic.AntimatterGlow(1)<0.15,
                    "The ionised-air glow is several fireballs wide, wider in thin air, only a flash in vacuum, and fades in about a second");
                Check(Math.Abs(Exotic.LensRadius(6.25)-15)<1e-6&&Exotic.LensRadius(10880)>580&&Exotic.LensRadius(10880)<=600&&
                    Math.Abs(Exotic.LensDuration(6.25)-3)<1e-6&&Math.Abs(Exotic.LensDuration(10880)-6)<1e-3,
                    "A Graviolium lens reaches 15 m (smallest tank) to 600 m (biggest) and lasts 3 to 6 s");
                double lensD=Exotic.LensDuration(720); var l0=Exotic.Lens(720,0); var l1=Exotic.Lens(720,1); var lc=Exotic.Lens(720,lensD+0.05); var lend=Exotic.Lens(720,lensD+2);
                Check(l0.Alive&&l0.Flash>0.9&&l0.Einstein<1e-6&&Math.Abs(l1.Einstein-0.4*l1.Radius)<1e-6&&l1.Core<l1.Einstein&&
                    lc.Einstein<0.05*l1.Einstein&&lc.Flash>1&&lc.RingAmp>0.9&&lc.RingRadius<0.5*l1.Radius&&!lend.Alive,
                    "The lens flashes, forms, holds, then collapses with a burst and a second wave ring");
                ExoticInfo xLi=Exotic.Of(Part(1.225,new[]{new ResourceSnapshot("Lithium",880,880,470)})),
                    xNsw=Exotic.Of(Part(1.225,new[]{new ResourceSnapshot("NuclearSaltWater",16000,16000,16800)})),
                    xPulse=Exotic.Of(Part(1.225,new[]{new ResourceSnapshot("FissionPulses",1400,1400,70000),new ResourceSnapshot("Lithium",10,10,5)})),
                    xBoth=Exotic.Of(Part(1.225,new[]{new ResourceSnapshot("Antimatter",1,1,0),new ResourceSnapshot("FissionPulses",1400,1400,70000)}));
                Check(xLi.Kind==ExoticKind.Lithium&&Math.Abs(xLi.MassKg-470)<1e-6&&xNsw.Kind==ExoticKind.SaltWater&&xPulse.Kind==ExoticKind.PulseUnits&&xBoth.Kind==ExoticKind.Antimatter,
                    "Lithium, nuclear salt water and fission pulse units are found by name; the most violent fuel in a part decides");
                Check(Exotic.SaltWaterFlash(0)>1.9&&Exotic.SaltWaterFlash(0.35)<0.1&&Exotic.SaltWaterFlash(0.46)>0.7&&Exotic.SaltWaterFlash(Exotic.SaltWaterEnd)<0.01,
                    "Nuclear salt water: blue criticality flashes repeating as the solution falls back");
                Check(Exotic.PulseCount(1400)==3&&Exotic.PulseCount(2800)==4&&Exotic.PulseCount(5600)==5&&Exotic.PulseCount(1)==1&&Exotic.PulseCount(1e9)==7&&
                    Exotic.PulseWarhead(1400).Kind==WarheadKind.Nuke&&Math.Abs(Exotic.PulseWarhead(1400).TntKg-3e6)<1,
                    "A magazine of fission pulse units goes off as a chain of 1 kt units: 3 for FFT's smallest, up to 7");
                var pTimes=new double[8]; var offs=new Vec3[8]; int pn;
                Exotic.PulseSchedule(5600,42,pTimes,offs,out pn);
                bool ordered=true; for(int i=1;i<pn;i++) ordered&=pTimes[i]>pTimes[i-1]+0.1&&pTimes[i]<pTimes[i-1]+0.41;
                Check(pn==5&&pTimes[0]==0&&offs[0].X==0&&offs[0].Z==0&&ordered&&Exotic.PulseFlash(0)>2.9&&Exotic.PulseFlash(1)<0.2,
                    "The chain's units go off one after another, a fifth of a second or so apart, around the first");
                var batSmall=Exotic.BatterySparks(100); var batBig=Exotic.BatterySparks(20000);
                Check(Exotic.BatterySparks(10)==null&&batSmall.Jets==1&&batBig.Jets>batSmall.Jets&&batBig.Seconds>batSmall.Seconds&&batBig.Seconds<=7,
                    "A battery vents its cells in jets of sparks, one after another: more jets and longer for a bigger charge");
                var jb=Exotic.BatterySparks(4000); var jl=Exotic.LithiumSparks(470);
                Check(jb.Speed>=70&&jb.Rate>=500&&jb.Size>=0.2&&jb.Life*0.5>=1&&jb.Life*1.5<=3&&jl.Speed>=30&&jl.Life*1.5<=3&&jl.Jets==0&&jl.Cool.X>jl.Cool.Y,
                    "Sparks fly fast and far (battery 70+ m/s, lithium 30+ m/s, its droplets crimson) and are gone within 1-3 s");
                Check(Exotic.SparkLevel(jb,0)==0&&Exotic.SparkLevel(jb,jb.Start+0.3*jb.Seconds/jb.Jets)>0.5&&Exotic.SparkLevel(jb,jb.End+1)==0&&
                    Exotic.JetAt(jb,jb.Start+0.01)==0&&Exotic.JetAt(jb,jb.End-0.01)==jb.Jets-1&&Exotic.JetAt(jb,jb.End+0.5)==-1,
                    "The spark sound follows the jets: silent before, loud while one roars, a pop as each bursts out, quiet after");
                Check(Exotic.ArcFlash(0,7)>2.4&&Exotic.ArcFlash(Exotic.ArcFlashEnd,7)<0.05&&Exotic.ArcFlash(0.5,7)>=0,
                    "A battery's arc flash is blinding at once and crackles out within about a second and a half");
            }
            {
                // VFX Reconfigured 1.0: what the addon draws over VEFX's explosion (Extras).
                var c=new ResourceClassifier();
                var amTank=Extras.ForPart(Part(1.225,new[]{new ResourceSnapshot("Antimatter",300000,300000,3000)}),c,true,true);
                Check(amTank!=null&&amTank.Exotic==ExoticKind.Antimatter&&!amTank.PinkFlash&&amTank.Fireball>=30&&amTank.Air>0.9,
                    "An antimatter tank gets its glow, sized by VEFX's nuclear fireball for its yield");
                Check(Extras.ForPart(Part(1.225,new[]{new ResourceSnapshot("Antimatter",300000,300000,3000)}),c,false,true)==null,"Exotic fuels off: nothing for the tank");
                var grTank=Extras.ForPart(Part(0,new[]{new ResourceSnapshot("Graviolium",720,720,0)}),c,true,true);
                Check(grTank!=null&&grTank.Exotic==ExoticKind.Graviolium&&grTank.Units==720&&grTank.Air==0,"A Graviolium tank gets its lens, in vacuum too");
                var li=Extras.ForPart(Part(1.225,new[]{new ResourceSnapshot("Lithium",880,880,470)}),c,true,true);
                Check(li!=null&&li.Sparks!=null&&li.Sparks.Jets==0&&li.Fireball>0,"Lithium throws its droplets");
                var bat=Extras.ForPart(Part(1.225,new[]{new ResourceSnapshot("ElectricCharge",4000,4000,0)}),c,true,true);
                Check(bat!=null&&bat.Battery&&bat.Sparks!=null&&bat.Exotic==ExoticKind.None&&bat.Active,"A battery gets its arc flash and venting cells");
                Check(Extras.ForPart(Part(1.225,new[]{new ResourceSnapshot("ElectricCharge",4000,4000,0)}),c,true,false)==null,"Battery sparks off: nothing for the battery");
                Check(Extras.ForPart(Part(1.225,new[]{R("LiquidFuel",100,20),R("Oxidizer",100,20)}),c,true,true)==null,"An ordinary tank gets nothing: VEFX draws it");
                var w=new WarheadInfo{ Kind=WarheadKind.Bomb, TntKg=250 };
                var look=Extras.ForLook("antimatter",w,1);
                Check(look!=null&&look.PinkFlash&&look.Exotic==ExoticKind.Antimatter&&Math.Abs(look.Units*Exotic.AntimatterTntKg(1)-250)<1e-6&&look.Fireball>0,
                    "The antimatter look adds the glow and pink flash at the charge's own yield");
                Check(Extras.ForLook("mushroom",w,1)==null&&Extras.ForLook(null,w,1)==null,"Other looks add no extras");
                var kt20=new WarheadInfo{ Kind=WarheadKind.Nuke, TntKg=2e7 };
                Check(Math.Abs(Extras.WarheadFireball(kt20,0)-61*Math.Pow(20,0.4))<1e-6&&Extras.WarheadFireball(new WarheadInfo{Kind=WarheadKind.Nuke,TntKg=1},0)==30,
                    "A nuclear fireball is VEFX's: 61 m x kt^0.4, at least 30 m");
                Check(Extras.WarheadFireball(new WarheadInfo{Kind=WarheadKind.Shell,TntKg=0.05},0.1)==0&&Extras.WarheadFireball(w,Extras.Burnable(w))>Extras.WarheadFireball(w,Extras.Burnable(w)*0.1),
                    "A tiny charge has no fireball; more burning mass, a bigger one");
                Check(Extras.FuelFireball(0)==0&&Extras.FuelFireball(1e6)>Extras.FuelFireball(100)&&Extras.FuelFireball(1e12)<=400,"A fuel fireball grows with the mass, within bounds");
            }
            Console.WriteLine("Verified assertions: "+count);
        }
        catch(Exception ex) { Console.Error.WriteLine("FAIL "+ex.Message); Environment.Exit(1); }
    }
}
