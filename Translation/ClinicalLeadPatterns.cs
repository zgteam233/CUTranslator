using System.Text.RegularExpressions;

namespace CUTranslator.Translation
{
    internal static class ClinicalLeadPatterns
    {
        internal const string NamedLeadPattern =
            @"(?<![A-Za-z])(?:aVL|aVR|aVF|V[1-6])(?![A-Za-z0-9])";

        internal const string RomanLeadPattern =
            @"(?<![A-Za-z])(?:I|II|III)(?![A-Za-z])";

        private static readonly Regex StandaloneLeadLabels = new Regex(
            @"^\s*(?:I|II|III|aVL|aVR|aVF|V[1-6])(?:[\s,;/|+\-]+(?:I|II|III|aVL|aVR|aVF|V[1-6]))*\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex LeadContext = new Regex(
            @"(?<![A-Za-z])(?:aVL|aVR|aVF|V[1-6])(?![A-Za-z0-9])|\b(?:ECG|EKG|leads?)\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static bool IsStandaloneLeadText(string text)
        {
            return StandaloneLeadLabels.IsMatch(text);
        }

        public static bool HasLeadContext(string text)
        {
            return LeadContext.IsMatch(text);
        }
    }
}
