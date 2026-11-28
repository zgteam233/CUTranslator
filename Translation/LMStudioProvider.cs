
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace CUTranslator.Translation
{
    public class LMStudioProvider : ITranslationProvider, IDisposable
    {
        public const string DefaultSystemPrompt =
            "Translate English game text into natural Simplified Chinese. " +
            "Return only the translation. Preserve line breaks and punctuation. " +
            "Any [[[CU_KEEP_0000]]] style marker is a literal token: copy it exactly, " +
            "once, and in the same order. Do not explain or add content.";

        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private readonly string _systemPrompt;
        private readonly float _temperature;
        private readonly SemaphoreSlim _requestLock = new SemaphoreSlim(1, 1);
        private string _model;

        public LMStudioProvider(
            string baseUrl,
            string model,
            string systemPrompt = DefaultSystemPrompt,
            float temperature = 0.2f,
            int requestTimeoutSeconds = 120)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new ArgumentException("LM Studio base URL is required.", nameof(baseUrl));

            if (string.IsNullOrWhiteSpace(systemPrompt))
                throw new ArgumentException("LM Studio system prompt cannot be empty.", nameof(systemPrompt));

            if (float.IsNaN(temperature) || float.IsInfinity(temperature) ||
                temperature < 0f || temperature > 2f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(temperature),
                    "Temperature must be between 0 and 2.");
            }

            if (requestTimeoutSeconds < 10 || requestTimeoutSeconds > 600)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(requestTimeoutSeconds),
                    "Request timeout must be between 10 and 600 seconds.");
            }

            _baseUrl = baseUrl.TrimEnd('/');
            _model = model?.Trim();
            _systemPrompt = systemPrompt.Trim();
            _temperature = temperature;

            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(requestTimeoutSeconds)
            };
        }

        public string BaseUrl => _baseUrl;
        public string Model => _model;

        public void SetModel(string model)
        {
            if (string.IsNullOrWhiteSpace(model))
                throw new ArgumentException("LM Studio model identifier is required.", nameof(model));

            _model = model.Trim();
        }

        public async Task<IReadOnlyList<string>> GetModelsAsync(
            CancellationToken cancellationToken)
        {
            using (var response = await _httpClient.GetAsync(
                _baseUrl + "/models",
                cancellationToken).ConfigureAwait(false))
            {
                string responseBody = await response.Content.ReadAsStringAsync()
                    .ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException(
                        "LM Studio model-list request failed with HTTP " +
                        (int)response.StatusCode + ": " + Summarize(responseBody));
                }

                JObject result;
                try
                {
                    result = JObject.Parse(responseBody);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        "LM Studio returned invalid JSON from /models.", ex);
                }

                var data = result["data"] as JArray;
                if (data == null)
                {
                    throw new InvalidOperationException(
                        "LM Studio /models response did not contain a data array.");
                }

                var models = new List<string>();
                foreach (var item in data)
                {
                    if (item.Type != JTokenType.Object)
                        continue;

                    string id = item["id"]?.Value<string>();
                    if (!string.IsNullOrWhiteSpace(id))
                        models.Add(id);
                }

                return models;
            }
        }

        public async Task<bool> IsAvailableAsync(
            CancellationToken cancellationToken)
        {
            try
            {
                return (await GetModelsAsync(cancellationToken).ConfigureAwait(false)).Count > 0;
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

            if (string.IsNullOrWhiteSpace(_model))
            {
                throw new InvalidOperationException(
                    "No LM Studio model is selected. Load a model in LM Studio or set the Model configuration.");
            }

            var request = new JObject
            {
                ["model"] = _model,
                ["messages"] = new JArray
                {
                    new JObject
                    {
                        ["role"] = "system",
                        ["content"] = _systemPrompt
                    },
                    new JObject
                    {
                        ["role"] = "user",
                        ["content"] = text
                    }
                },
                ["temperature"] = _temperature,
                ["stream"] = false
            };

            var json = request.ToString();

            await _requestLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                using (var content = new StringContent(
                    json,
                    Encoding.UTF8,
                    "application/json"))
                using (var response = await _httpClient.PostAsync(
                    _baseUrl + "/chat/completions",
                    content,
                    cancellationToken).ConfigureAwait(false))
                {
                    string responseBody = await response.Content.ReadAsStringAsync()
                        .ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException(
                            "LM Studio translation request failed with HTTP " +
                            (int)response.StatusCode + ": " + Summarize(responseBody));
                    }

                    JObject result;
                    try
                    {
                        result = JObject.Parse(responseBody);
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException(
                            "LM Studio returned invalid JSON from /chat/completions.", ex);
                    }

                    JToken messageContent = result["choices"]?[0]?["message"]?["content"];
                    string translation = ExtractMessageContent(messageContent)?.Trim();

                    if (string.IsNullOrWhiteSpace(translation))
                    {
                        throw new InvalidOperationException(
                            "LM Studio returned an empty translation. Check that the selected model is loaded.");
                    }

                    return translation;
                }
            }
            finally
            {
                _requestLock.Release();
            }
        }

        private static string ExtractMessageContent(JToken content)
        {
            if (content == null)
                return null;

            if (content.Type == JTokenType.String)
                return content.Value<string>();

            var parts = content as JArray;
            if (parts == null)
                return null;

            var builder = new StringBuilder();
            foreach (var part in parts)
            {
                if (part.Type != JTokenType.Object)
                    continue;

                if (part["type"]?.Value<string>() == "text")
                    builder.Append(part["text"]?.Value<string>());
            }

            return builder.ToString();
        }

        private static string Summarize(string responseBody)
        {
            if (string.IsNullOrWhiteSpace(responseBody))
                return "empty response";

            string summary = responseBody.Replace("\r", " ").Replace("\n", " ").Trim();
            return summary.Length <= 500 ? summary : summary.Substring(0, 500) + "...";
        }

        public void Dispose()
        {
            _httpClient.Dispose();
        }
    }
}
