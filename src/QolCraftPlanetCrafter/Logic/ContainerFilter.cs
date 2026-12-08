using System;

namespace QolCraftPlanetCrafter.Logic
{
    public static class ContainerFilter
    {
        public const string DefaultPrivateTag = "[private]";

        public static bool IsPrivateLabel(string label, string privateTag = DefaultPrivateTag)
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                return false;
            }

            string normalizedTag = string.IsNullOrWhiteSpace(privateTag)
                ? DefaultPrivateTag
                : privateTag.Trim();

            return label.IndexOf(normalizedTag, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
