using System.Text.RegularExpressions;

namespace CUTranslator.Translation
{
    public static class LanguageDetector
    {
        // Unity 富文本标签，例如：
        // <color=#FF0000>Critical</color>
        // <b>Text</b>
        private static readonly Regex RichTextRegex =
            new Regex(@"<[^>]*>", RegexOptions.Compiled);

        // 占位符，例如：
        // {0}、{playerName}、{current}/{max}
        private static readonly Regex PlaceholderRegex =
            new Regex(@"\{[^{}]*\}", RegexOptions.Compiled);

        // HTML 实体，例如 &amp;、&nbsp;
        private static readonly Regex HtmlEntityRegex =
            new Regex(@"&(?:#\d+|#x[0-9a-fA-F]+|[a-zA-Z]+);",
                RegexOptions.Compiled);

        private static readonly Regex FormatTokenRegex =
            new Regex(@"%(?:\d+\$)?[-+#0 ]*(?:\d+|\*)?(?:\.(?:\d+|\*))?[diouxXeEfFgGaAcspn%]|\\[nrt]",
                RegexOptions.Compiled);

        private static readonly Regex FramesPerSecondRegex =
            new Regex(@"^\s*(?:fps\s*[:=]?\s*\d+(?:[.,]\d+)?|\d+(?:[.,]\d+)?\s*fps)\s*$",
                RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// Returns true only when the translatable content contains English letters
        /// and no letters from other writing systems.
        /// </summary>
        public static bool IsEnglishText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;

            string content = RichTextRegex.Replace(text, " ");
            if (ClinicalLeadPatterns.IsStandaloneLeadText(content))
                return false;

            if (FramesPerSecondRegex.IsMatch(content))
                return false;

            content = CommonUnitPatterns.RemoveMeasurements(content);
            if (CommonUnitPatterns.IsStandaloneUnit(content))
                return false;

            content = PlaceholderRegex.Replace(content, " ");
            content = HtmlEntityRegex.Replace(content, " ");
            content = FormatTokenRegex.Replace(content, " ");

            bool hasLatinLetter = false;

            foreach (char c in content)
            {
                if (!char.IsLetter(c))
                    continue;

                if (!IsLatinCharacter(c))
                    return false;

                hasLatinLetter = true;
            }

            return hasLatinLetter;
        }

        private static bool IsLatinCharacter(char c)
        {
            return
                (c >= 'A' && c <= 'Z') ||
                (c >= 'a' && c <= 'z');
        }
    }
}
