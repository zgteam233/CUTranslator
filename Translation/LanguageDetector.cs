using System;
using System.Text.RegularExpressions;

namespace CUTranslator.Translation
{
    /// <summary>
    /// 目标语言检测结果。
    /// </summary>
    public enum LanguageDetectionResult
    {
        /// <summary>
        /// 已经是目标语言，不需要翻译。
        /// </summary>
        TargetLanguage,

        /// <summary>
        /// 不是目标语言，需要翻译。
        /// </summary>
        ForeignLanguage,

        /// <summary>
        /// 无法可靠判断。
        /// </summary>
        Unknown
    }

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

        /// <summary>
        /// 判断文本是否已经是目标语言。
        /// 当前目标语言为简体中文。
        /// </summary>
        public static LanguageDetectionResult Detect(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return LanguageDetectionResult.Unknown;

            // 删除不参与语言判断的内容。
            string content = RichTextRegex.Replace(text, " ");
            content = PlaceholderRegex.Replace(content, " ");
            content = HtmlEntityRegex.Replace(content, " ");

            int chineseCount = 0;
            int latinCount = 0;
            int otherLetterCount = 0;

            foreach (char c in content)
            {
                // CJK Unified Ideographs 基本区及扩展区常见范围。
                if (IsChineseCharacter(c))
                {
                    chineseCount++;
                }
                else if (IsLatinCharacter(c))
                {
                    latinCount++;
                }
                else if (char.IsLetter(c))
                {
                    otherLetterCount++;
                }
            }

            int letterCount = chineseCount + latinCount + otherLetterCount;

            // 只有数字、标点、符号或变量。
            if (letterCount == 0)
                return LanguageDetectionResult.Unknown;

            // 中文占全部字母的比例。
            double chineseRatio = (double)chineseCount / letterCount;

            // 中文占比达到 70%，认为已经汉化。
            if (chineseRatio >= 0.7)
                return LanguageDetectionResult.TargetLanguage;

            // 拉丁字母或其他语言字符占比较高。
            if (chineseRatio < 0.3)
                return LanguageDetectionResult.ForeignLanguage;

            // 中英文混合，暂时不自动处理。
            return LanguageDetectionResult.Unknown;
        }

        private static bool IsChineseCharacter(char c)
        {
            return
                (c >= '\u4E00' && c <= '\u9FFF') ||
                (c >= '\u3400' && c <= '\u4DBF') ||
                (c >= '\uF900' && c <= '\uFAFF');
        }

        private static bool IsLatinCharacter(char c)
        {
            return
                (c >= 'A' && c <= 'Z') ||
                (c >= 'a' && c <= 'z');
        }
    }
}
