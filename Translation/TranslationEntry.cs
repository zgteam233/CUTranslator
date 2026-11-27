namespace CUTranslator.Translation
{
    public class TranslationEntry
    {
        // 文本唯一标识
        public string Id { get; set; }

        // 原文
        public string OriginalText { get; set; }

        // 译文
        public string TranslatedText { get; set; }

        // 来源，例如游戏本体或某个模组
        public string SourceId { get; set; }

        // 目标语言
        public string TargetLanguage { get; set; }

        public TranslationEntry()
        {
            TargetLanguage = "zh-CN";
        }
    }
}
