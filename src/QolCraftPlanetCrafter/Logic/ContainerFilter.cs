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

            if (label.IndexOf(normalizedTag, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            // If the configured tag is bracketed (e.g. "[private]"), also accept the bare word
            // on word boundaries so players who simply name a locker "private" or "Kenny Private"
            // get excluded without needing square brackets.
            if (normalizedTag.Length > 2
                && normalizedTag[0] == '['
                && normalizedTag[normalizedTag.Length - 1] == ']')
            {
                string bareWord = normalizedTag.Substring(1, normalizedTag.Length - 2).Trim();
                if (!string.IsNullOrEmpty(bareWord) && ContainsWholeWordIgnoreCase(label, bareWord))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsWholeWordIgnoreCase(string text, string word)
        {
            int startIndex = 0;
            while (startIndex <= text.Length - word.Length)
            {
                int found = text.IndexOf(word, startIndex, StringComparison.OrdinalIgnoreCase);
                if (found < 0)
                {
                    return false;
                }

                bool leftOk = found == 0 || !char.IsLetterOrDigit(text[found - 1]);
                int afterIdx = found + word.Length;
                bool rightOk = afterIdx >= text.Length || !char.IsLetterOrDigit(text[afterIdx]);

                if (leftOk && rightOk)
                {
                    return true;
                }

                startIndex = found + 1;
            }

            return false;
        }
    }
}
