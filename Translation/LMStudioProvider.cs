
using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace CUTranslator.Translation
{
    public class LMStudioProvider : ITranslationProvider, IDisposable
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

                ["instructions"] =
                    "You are a professional video game localization translator. " +
                    "Translate the input into natural Simplified Chinese. " +
                    "Preserve ALL original line breaks and line order. " +
                    "Preserve placeholders, variables, formatting tags, " +
                    "markup, special characters and punctuation. " +
                    "Do not merge separate lines. " +
                    "Do not explain, analyze, summarize or add information. " +
                    "Return only the translated text.",

                ["input"] = text,

                ["reasoning"] = new JObject
                {
                    ["effort"] = "none"
                },

                ["temperature"] = 0.2,
                ["store"] = false
            };

            var json = request.ToString();

            using (var content = new StringContent(
                json,
                Encoding.UTF8,
                "application/json"))
            using (var response = await _httpClient.PostAsync(
                _baseUrl + "/responses",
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

                var status = result["status"]?.Value<string>();

                if (status != "completed")
                {
                    throw new Exception(
                        $"LM Studio response was not completed. " +
                        $"Status: {status ?? "unknown"}"
                    );
                }

                var output = result["output"] as JArray;

                if (output == null)
                {
                    throw new Exception(
                        "LM Studio response has no output array."
                    );
                }

                var builder = new StringBuilder();

                foreach (var item in output)
                {
                    if (item["type"]?.Value<string>() != "message")
                        continue;

                    var contents = item["content"] as JArray;

                    if (contents == null)
                        continue;

                    foreach (var part in contents)
                    {
                        if (part["type"]?.Value<string>() != "output_text")
                            continue;

                        var value = part["text"]?.Value<string>();

                        if (!string.IsNullOrEmpty(value))
                            builder.Append(value);
                    }
                }

                var translation = builder.ToString().Trim();

                if (string.IsNullOrWhiteSpace(translation))
                {
                    throw new Exception(
                        "LM Studio returned an empty translation."
                    );
                }

                return translation;
            }
        }
        public void Dispose()
        {
            _httpClient.Dispose();
        }
    }
}
