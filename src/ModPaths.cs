using System;
using System.IO;

namespace VFXReconfigured
{
    /// <summary>
    /// Where VFX Reconfigured lives: GameData/VolumetricFXReconfigured, worked out from the DLL's location
    /// (Plugins/VolumetricFXReconfigured.dll) so a copy one folder too deep still finds its files.
    /// </summary>
    public static class ModPaths
    {
        public const string FolderName = "VolumetricFXReconfigured";
        public const string DisplayName = "VFX Reconfigured";

        static string modRoot;

        public static string ModRoot
        {
            get
            {
                if (modRoot != null) return modRoot;
                try
                {
                    string plugins = Path.GetDirectoryName(typeof(ModPaths).Assembly.Location);
                    modRoot = Path.GetDirectoryName(plugins);
                }
                catch (Exception) { modRoot = null; }
                if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
                    modRoot = Path.Combine(Path.Combine(KSPUtil.ApplicationRootPath, "GameData"), FolderName);
                return modRoot;
            }
        }

        public static string PluginData => Path.Combine(ModRoot, "PluginData");
        public static string Assets => Path.Combine(ModRoot, "Assets");
    }
}
