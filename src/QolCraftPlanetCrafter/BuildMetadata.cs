using System.Reflection;

namespace QolCraftPlanetCrafter
{
    internal static class BuildMetadata
    {
        public const string PluginGuid = "com.kinggs.qolcraft.planetcrafter";
        public const string PluginName = "QoL Craft - Planet Crafter";
        public const string PluginVersion = "0.1.0";

        public static string DisplayVersion { get; } = ResolveDisplayVersion();

        private static string ResolveDisplayVersion()
        {
            Assembly assembly = typeof(BuildMetadata).Assembly;
            foreach (AssemblyMetadataAttribute attr in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if (attr.Key == "DisplayVersion" && !string.IsNullOrWhiteSpace(attr.Value))
                {
                    return attr.Value;
                }
            }

            return PluginVersion;
        }
    }
}
