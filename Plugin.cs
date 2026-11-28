using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using CUTranslator.Translation;
using System.Reflection;
using System.Linq;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CUTranslator;

[BepInPlugin(Guid, Name, Version)]
public class Plugin : BaseUnityPlugin
{
    public const string Guid = "com.github.zgteam233.cutranslator";
    public const string Name = "CU Translator";
    public const string Version = "1.0.0";

    internal new static ManualLogSource Logger;

    private readonly Harmony _harmony = new(Guid);

    private LMStudioProvider _provider;
    private TranslationDatabase _database;
    private ConfigEntry<string> _modelConfig;
    private ConfigEntry<string> _systemPromptConfig;
    private ConfigEntry<float> _temperatureConfig;
    private ConfigEntry<int> _requestTimeoutConfig;

    private CancellationTokenSource _lifetimeCts;

    internal static CancellationToken LifetimeToken { get; private set; }

    /// <summary>
    /// 全局翻译管理器。
    /// 其他组件通过它访问统一翻译入口。
    /// </summary>
    public static TranslationManager TranslationManager
    {
        get;
        private set;
    }

    private void Awake()
    {
        AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;
        Logger = base.Logger;

        try
        {
            Logger.LogInfo("Initializing CU Translator...");

            // 1. 读取配置
            ConfigEntry<string> baseUrl = Config.Bind(
                "LM Studio",
                "BaseUrl",
                "http://127.0.0.1:1234/v1",
                "LM Studio API address."
            );

            _modelConfig = Config.Bind(
                "LM Studio",
                "Model",
                "glm-edge-4b-chat",
                "Loaded model identifier from LM Studio. Must match an ID returned by /v1/models."
            );

            _systemPromptConfig = Config.Bind(
                "LM Studio",
                "System Prompt",
                LMStudioProvider.DefaultSystemPrompt,
                "Instructions sent to the model for every translation request."
            );

            _temperatureConfig = Config.Bind(
                "LM Studio",
                "Temperature",
                0.2f,
                new ConfigDescription(
                    "Sampling temperature for translation responses.",
                    new AcceptableValueRange<float>(0f, 2f))
            );

            _requestTimeoutConfig = Config.Bind(
                "LM Studio",
                "Request Timeout Seconds",
                120,
                new ConfigDescription(
                    "Maximum wait time for LM Studio requests, in seconds.",
                    new AcceptableValueRange<int>(10, 600))
            );

            // 2. 创建数据库
            string databasePath = Path.Combine(
                Paths.PluginPath,
                "CUTranslator",
                "Data",
                "translations.db"
            );

            _database = new TranslationDatabase(databasePath);
            Logger.LogInfo($"Translation cache path: {databasePath}");

            // 3. 创建翻译 Provider
            _provider = new LMStudioProvider(
                baseUrl.Value,
                _modelConfig.Value,
                _systemPromptConfig.Value,
                _temperatureConfig.Value,
                _requestTimeoutConfig.Value
            );

            // 4. Create lifecycle token before asynchronous initialization.
            _lifetimeCts = new CancellationTokenSource();
            LifetimeToken = _lifetimeCts.Token;

            // 5. Install the runtime text hook.
            _harmony.CreateClassProcessor(typeof(RuntimeTextPatch)).Patch();

            Logger.LogInfo("Runtime text patch applied.");
            Logger.LogInfo("CU Translator loaded. Checking LM Studio...");
            _ = InitializeTranslationAsync(_lifetimeCts.Token);

        }
        catch (Exception ex)
        {
            Logger.LogError(
                $"CU Translator initialization failed: {ex}"
            );
        }
    }

    private async Task InitializeTranslationAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            var models = await _provider.GetModelsAsync(cancellationToken);
            if (models.Count == 0)
            {
                Logger.LogWarning(
                    $"LM Studio is reachable at {_provider.BaseUrl}, but no models are loaded. " +
                    "Load a model in LM Studio and restart the game.");
                return;
            }

            string selectedModel = _modelConfig.Value;
            if (string.IsNullOrWhiteSpace(selectedModel))
            {
                selectedModel = models[0];
                _modelConfig.Value = selectedModel;
            }
            else if (!models.Contains(selectedModel))
            {
                Logger.LogWarning(
                    $"Configured LM Studio model '{selectedModel}' is not loaded. " +
                    $"Available models: {string.Join(", ", models)}. " +
                    "Load the configured model or clear the Model setting and restart.");
                return;
            }

            _provider.SetModel(selectedModel);
            string cacheModel = CreateCacheModelIdentity(
                selectedModel,
                _systemPromptConfig.Value,
                _temperatureConfig.Value);
            TranslationManager = new TranslationManager(
                _provider,
                _database,
                "LMStudio",
                cacheModel,
                "en",
                "zh-CN"
            );
            Logger.LogInfo(
                $"Connected to LM Studio at {_provider.BaseUrl}; using model '{selectedModel}'. " +
                "English Unity UI text will be translated to Simplified Chinese.");
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            Logger.LogInfo("LM Studio connection check cancelled.");
        }
        catch (Exception ex)
        {
            Logger.LogError(
                $"Could not connect to LM Studio at {_provider.BaseUrl}. " +
                "Start LM Studio, enable its local server, and check the BaseUrl setting. " +
                $"Details: {ex.Message}");
        }
    }

    private static string CreateCacheModelIdentity(
        string model,
        string systemPrompt,
        float temperature)
    {
        using (SHA256 sha256 = SHA256.Create())
        {
            byte[] promptHash = sha256.ComputeHash(
                Encoding.UTF8.GetBytes(systemPrompt));
            string hash = Convert.ToBase64String(promptHash);
            string normalizedTemperature = temperature.ToString(
                "R",
                CultureInfo.InvariantCulture);
            return model + "|" + normalizedTemperature + "|" + hash;
        }
    }

    private void Update()
    {
        RuntimeTextTranslator.PumpMainThreadQueue();
    }

    private void OnDestroy()
    {
        Logger.LogInfo("Shutting down CU Translator...");

        // 1. 取消未完成的异步任务
        if (_lifetimeCts != null)
        {
            _lifetimeCts.Cancel();
            _lifetimeCts.Dispose();
            _lifetimeCts = null;
        }
        LifetimeToken = CancellationToken.None;

        // 2. 卸载 Harmony 补丁
        _harmony.UnpatchSelf();

        // 3. 释放 HTTP 资源
        _provider?.Dispose();
        _provider = null;

        TranslationManager = null;
        RuntimeTextTranslator.ClearPending();

        Logger.LogInfo("CU Translator unloaded.");
        AppDomain.CurrentDomain.AssemblyResolve -= ResolveAssembly;
    }
    
    private static Assembly ResolveAssembly(
        object sender,
        ResolveEventArgs args)
    {
        var requested = new AssemblyName(args.Name);

        if (requested.Name !=
            "System.Runtime.InteropServices.RuntimeInformation")
        {
            return null;
        }

        string path = Path.Combine(
            Paths.PluginPath,
            "CUTranslator",
            "System.Runtime.InteropServices.RuntimeInformation.dll"
        );

        if (!File.Exists(path))
        {
            Logger.LogError($"RuntimeInformation DLL not found: {path}");
            return null;
        }

        Logger.LogInfo(
            $"Redirecting {args.Name} to RuntimeInformation 4.0.1.0"
        );

        return Assembly.LoadFrom(path);
    }
}
