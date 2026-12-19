namespace VFXReconfigured.Core
{
    // VFX Reconfigured 1.0's own settings (GameData/VolumetricFXReconfigured/PluginData/settings.cfg): only its extras.
    // VEFX's and VGFX's settings stay theirs (the window edits them in their own files: Ksp/Upstream.cs).
    public sealed class AddonSettings
    {
        public bool Enabled=true;        // the extras at all
        public bool ExoticFuels=true;    // antimatter, Graviolium, lithium, salt water, pulse units
        public bool BatterySparks=true;  // venting cells and the arc flash of a destroyed battery
        public bool Recolours=true;      // the violet of antimatter, the green of the mushroom look
        public bool LingeringClouds=true;  // 1.3: the Mushroom Bomb's dark deck that stays for days
        public bool Lightning=true;        // 1.3: lightning in its cloud and deck
        public bool OwnExplosions=true;  // 1.2: the antimatter and mushroom looks drawn by this addon (BlastCloud), not VEFX recoloured
        public bool Lighting=true;
        public bool Debug;
        public bool HideOtherButtons=true;   // VEFX's and VGFX's own toolbar buttons taken off
        public int MaxLights=3, MaxEffects=12, ParticlesPerEffect=192;
        public double Distance=10000;
        public string Structure { get { return MaxEffects+"|"+ParticlesPerEffect; } }
        public void Validate()
        {
            MaxLights=(int)Numbers.Clamp(MaxLights,0,6); MaxEffects=(int)Numbers.Clamp(MaxEffects,1,32);
            ParticlesPerEffect=(int)Numbers.Clamp(ParticlesPerEffect,16,256); Distance=Numbers.Clamp(Distance,500,30000);
        }
        public void CopyFrom(AddonSettings o)
        {
            Enabled=o.Enabled; ExoticFuels=o.ExoticFuels; BatterySparks=o.BatterySparks; Recolours=o.Recolours; OwnExplosions=o.OwnExplosions; LingeringClouds=o.LingeringClouds; Lightning=o.Lightning; Lighting=o.Lighting; Debug=o.Debug; HideOtherButtons=o.HideOtherButtons;
            MaxLights=o.MaxLights; MaxEffects=o.MaxEffects; ParticlesPerEffect=o.ParticlesPerEffect; Distance=o.Distance;
        }
    }
}
