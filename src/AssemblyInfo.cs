using System.Reflection;

// VFX Reconfigured 1.0: an addon to Volumetric Explosion FX and Volumetric Ground FX (both by Warnix). It needs both
// installed, but does not reference them: it finds them at run time (Ksp/Upstream.cs) and warns when one is missing.
[assembly: AssemblyTitle("VFX Reconfigured")]
[assembly: AssemblyProduct("VFX Reconfigured")]
[assembly: AssemblyCompany("VFX Reconfigured contributors; an addon to VEFX and VGFX by Warnix")]
[assembly: AssemblyCopyright("MIT")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]
[assembly: AssemblyInformationalVersion("1.1.0")]
[assembly: KSPAssembly("VolumetricFXReconfigured", 1, 1)]

namespace VFXReconfigured
{
    internal static class ModVersion { internal const string Text = "1.1.0"; }
}
