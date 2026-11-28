using System;
using System.Threading;
using System.Threading.Tasks;

namespace CUTranslator.Translation
{
    public class TranslationManager
    {
        private readonly ITranslationProvider _provider;
        private readonly TranslationDatabase _database;

        private readonly string _providerName;
        private readonly string _model;
        private readonly string _sourceLanguage;
        private readonly string _targetLanguage;

        public TranslationManager(
            ITranslationProvider provider,
            TranslationDatabase database,
            string providerName,
            string model,
            string sourceLanguage = "en",
            string targetLanguage = "zh-CN")
        {
            _provider = provider
                ?? throw new ArgumentNullException(nameof(provider));

            _database = database
                ?? throw new ArgumentNullException(nameof(database));

            _providerName = providerName ?? "Unknown";
            _model = model ?? "Unknown";
            _sourceLanguage = sourceLanguage;
            _targetLanguage = targetLanguage;

            _database.Initialize();
        }

        /// <summary>
        /// 统一翻译入口。
        /// 优先读取 SQLite 缓存，缓存未命中时请求翻译服务。
        /// </summary>
        public async Task<string> TranslateAsync(
            string sourceText,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(sourceText))
                return sourceText;

            cancellationToken.ThrowIfCancellationRequested();
            
            // 检测文本是否已经是目标语言。
            LanguageDetectionResult detectionResult =
                LanguageDetector.Detect(sourceText);

            switch (detectionResult)
            {
                case LanguageDetectionResult.TargetLanguage:
                    return sourceText;

                case LanguageDetectionResult.Unknown:
                    return sourceText;

                case LanguageDetectionResult.ForeignLanguage:
                    // 继续执行缓存查询和翻译。
                    break;
            }
            
            // 1. 查询缓存
            var cachedTranslation = _database.TryGetTranslation(
                sourceText,
                _sourceLanguage,
                _targetLanguage,
                _providerName,
                _model);

            if (!string.IsNullOrWhiteSpace(cachedTranslation))
                return cachedTranslation;

            // 2. 请求模型翻译
            var translatedText = await _provider.TranslateAsync(
                sourceText,
                cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(translatedText))
                throw new InvalidOperationException(
                    "Translation provider returned an empty result.");

            // 3. 保存缓存
            _database.SaveTranslation(
                sourceText,
                translatedText,
                _sourceLanguage,
                _targetLanguage,
                _providerName,
                _model);

            // 4. 返回译文
            return translatedText;
        }

        /// <summary>
        /// 检查翻译服务是否可用。
        /// </summary>
        public Task<bool> IsAvailableAsync(
            CancellationToken cancellationToken)
        {
            return _provider.IsAvailableAsync(cancellationToken);
        }
    }
}
