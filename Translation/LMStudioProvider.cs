
using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CUTranslator.Translation
{
    public class LMStudioProvider : ITranslationProvider
    {
        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private readonly string _model;

        public LMStudioProvider(
            string baseUrl,
            string model
        )
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _model = model;

            _httpClient = new HttpClient();
            _httpClient.Timeout = TimeSpan.FromSeconds(120);
        }

        public async Task<bool> IsAvailableAsync(
            CancellationToken cancellationToken
        )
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
            catch
            {
                return false;
            }
        }

        public async Task<string> TranslateAsync(
            string text,
            CancellationToken cancellationToken
        )
        {
            var request = new JObject
            {
                ["model"] = _model,
                ["messages"] = new JArray
                {
                    new JObject
                    {
                        ["role"] = "system",
                        ["content"] =
                            "You are a professional game localization translator. " +
                            "Translate English into Simplified Chinese. " +
                            "Preserve placeholders, formatting tags and meaning. " +
                            "Return only the translation."
                    },
                    new JObject
                    {
                        ["role"] = "user",
                        ["content"] = text
                    }
                },
                ["temperature"] = 0.2
            };

            var json = request.ToString(Formatting.None);

            using (var content = new StringContent(
                json,
                Encoding.UTF8,
                "application/json"))
            using (var response = await _httpClient.PostAsync(
                _baseUrl + "/chat/completions",
                content,
                cancellationToken))
            {
                response.EnsureSuccessStatusCode();

                var responseJson = await response.Content.ReadAsStringAsync();

                var result = JObject.Parse(responseJson);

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
