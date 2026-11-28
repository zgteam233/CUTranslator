using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace CUTranslator.Translation
{
    public static class TranslationTextProcessor
    {
        private const string ProtectedTokenPattern =
            CommonUnitPatterns.MeasurementPattern +
            @"|" + CommonUnitPatterns.ProtectedUnitTokenPattern +
            @"|" + ClinicalLeadPatterns.NamedLeadPattern +
            @"|\r\n|\r|\n|<[^<>]*>|\{[^{}]*\}|&(?:#\d+|#x[0-9a-fA-F]+|[a-zA-Z]+);|%(?:\d+\$)?[-+#0 ]*(?:\d+|\*)?(?:\.(?:\d+|\*))?[diouxXeEfFgGaAcspn%]|\\[nrt]";

        private static readonly Regex ProtectedTokenRegex = new Regex(
            ProtectedTokenPattern,
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex ProtectedClinicalTextTokenRegex = new Regex(
            ProtectedTokenPattern + "|" + ClinicalLeadPatterns.RomanLeadPattern,
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex ProtectedMarkerRegex = new Regex(
            @"\[\[\[CU_KEEP_\d{4,}\]\]\]",
            RegexOptions.Compiled);

        public static async Task<string> TranslateAsync(
            string sourceText,
            ITranslationProvider provider,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(sourceText))
                return sourceText;

            if (provider == null)
                throw new ArgumentNullException(nameof(provider));

            if (!LanguageDetector.IsEnglishText(sourceText))
                return sourceText;

            cancellationToken.ThrowIfCancellationRequested();

            int leadingLength = 0;
            while (leadingLength < sourceText.Length &&
                   char.IsWhiteSpace(sourceText[leadingLength]))
            {
                leadingLength++;
            }

            int bodyEnd = sourceText.Length;
            while (bodyEnd > leadingLength &&
                   char.IsWhiteSpace(sourceText[bodyEnd - 1]))
            {
                bodyEnd--;
            }

            string leadingWhitespace = sourceText.Substring(0, leadingLength);
            string body = sourceText.Substring(leadingLength, bodyEnd - leadingLength);
            string trailingWhitespace = sourceText.Substring(bodyEnd);
            var tokens = new List<string>();
            var protectedText = new StringBuilder();
            int position = 0;
            int tokenIndex = 0;

            Regex tokenRegex = ClinicalLeadPatterns.HasLeadContext(body)
                ? ProtectedClinicalTextTokenRegex
                : ProtectedTokenRegex;

            foreach (Match match in tokenRegex.Matches(body))
            {
                protectedText.Append(body, position, match.Index - position);
                string marker = "[[[CU_KEEP_" + tokenIndex.ToString("D4") + "]]]";
                tokens.Add(match.Value);
                protectedText.Append(marker);
                position = match.Index + match.Length;
                tokenIndex++;
            }

            protectedText.Append(body, position, body.Length - position);

            string translated = await provider.TranslateAsync(
                protectedText.ToString(),
                cancellationToken).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(translated))
                throw new InvalidOperationException("Translation provider returned an empty result.");

            ValidateMarkers(translated, tokens.Count);
            for (int i = 0; i < tokens.Count; i++)
            {
                string marker = "[[[CU_KEEP_" + i.ToString("D4") + "]]]";
                translated = translated.Replace(marker, tokens[i]);
            }

            return leadingWhitespace + translated + trailingWhitespace;
        }

        private static void ValidateMarkers(string translated, int expectedCount)
        {
            int previousIndex = -1;
            string markerStripped = translated;

            for (int i = 0; i < expectedCount; i++)
            {
                string marker = "[[[CU_KEEP_" + i.ToString("D4") + "]]]";
                int index = translated.IndexOf(marker, StringComparison.Ordinal);
                if (index <= previousIndex ||
                    index != translated.LastIndexOf(marker, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "LM Studio changed or removed a protected formatting token. " +
                        "The original text was left unchanged.");
                }

                previousIndex = index;
                markerStripped = markerStripped.Replace(marker, string.Empty);
            }

            if (ProtectedMarkerRegex.IsMatch(markerStripped))
            {
                throw new InvalidOperationException(
                    "LM Studio returned an unexpected protected token. " +
                    "The original text was left unchanged.");
            }
        }
    }
}
