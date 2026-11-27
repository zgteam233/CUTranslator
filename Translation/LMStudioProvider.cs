
using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace CUTranslator.Translation
{
    public class LMStudioProvider : ITranslationProvider
    {
        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private readonly string _model;

        public LMStudioProvider(string baseUrl, string model)
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _model = model;

            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(120)
            };
        }

        public async Task<bool> IsAvailableAsync(
            CancellationToken cancellationToken)
        {
            try
            {
                using (var response = await _httpClient.GetAsync(
                    _baseUrl + "/models",
                    cancellationToken))
                {
                    return response.IsSuccessStatusCode;
                }
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return false;
            }
        }

        public async Task<string> TranslateAsync(
            string text,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(text))
                return text;

            var request = new JObject
            {
                ["model"] = _model,
                ["messages"] = new JArray
                {
                    new JObject
                    {
                        ["role"] = "system",
                        ["content"] =
                            "You are a professional video game localization translator. " +
                            "Translate the user's text into natural Simplified Chinese. " +
                            "Preserve the original meaning, placeholders, variables, " +
                            "formatting tags, line breaks and special characters. " +
                            "Do not explain, analyze, or add any information. " +
                            "Output only the translated text."
                    },
                    new JObject
                    {
                        ["role"] = "user",
                        ["content"] = text
                    }
                },
                ["temperature"] = 0.2,
                ["max_tokens"] = 256,
                ["stream"] = false
            };

            var json = request.ToString();

            using (var content = new StringContent(
                json,
                Encoding.UTF8,
                "application/json"))
            using (var response = await _httpClient.PostAsync(
                _baseUrl + "/chat/completions",
                content,
                cancellationToken))
            {
                var responseBody =
                    await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    throw new Exception(
                        $"LM Studio HTTP {(int)response.StatusCode}: " +
                        responseBody
                    );
                }

                var result = JObject.Parse(responseBody);

                var translation = result["choices"]?[0]
                    ?["message"]?["content"]?.Value<string>();

                if (string.IsNullOrWhiteSpace(translation))
                {
                    throw new Exception(
                        "LM Studio returned an empty translation."
                    );
                }

                return translation.Trim();
            }
        }
    }
}
