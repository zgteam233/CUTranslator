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

    private CancellationTokenSource _lifetimeCts;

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

            ConfigEntry<string> model = Config.Bind(
                "LM Studio",
                "Model",
                "qwen3.5-4b",
                "LM Studio model identifier."
            );

            // 2. 创建数据库
            string databasePath = Path.Combine(
                Paths.PluginPath,
                "CUTranslator",
                "Data",
                "translations.db"
            );

            _database = new TranslationDatabase(databasePath);
            _database.Initialize();
            Logger.LogInfo("SQLite database initialized successfully.");

            Logger.LogInfo(
                $"Translation database initialized: {databasePath}"
            );

            // 3. 创建翻译 Provider
            _provider = new LMStudioProvider(
                baseUrl.Value,
                model.Value
            );

            // 4. 创建统一翻译管理器
            TranslationManager = new TranslationManager(
                _provider,
                _database,
                "LMStudio",
                model.Value,
                "en",
                "zh-CN"
            );

            // 5. 创建生命周期令牌
            _lifetimeCts = new CancellationTokenSource();

            // 6. 安装 Harmony 补丁
            _harmony.PatchAll();

            Logger.LogInfo("Harmony patches applied.");
            Logger.LogInfo("CU Translator loaded!");

            // 7. 异步测试翻译和缓存
            _ = TestTranslationAsync(_lifetimeCts.Token);

            // 8. 输出 Newtonsoft.Json 信息
            var assembly = typeof(Newtonsoft.Json.Linq.JToken).Assembly;

            Logger.LogInfo($"Newtonsoft: {assembly.FullName}");
            Logger.LogInfo($"Location: {assembly.Location}");
        }
        catch (Exception ex)
        {
            Logger.LogError(
                $"CU Translator initialization failed: {ex}"
            );
        }
    }

    /// <summary>
    /// 测试统一翻译入口。
    /// 第一次请求模型，第二次应命中 SQLite。
    /// </summary>
    private async Task TestTranslationAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogInfo("Connecting to LM Studio...");

            bool available = await TranslationManager.IsAvailableAsync(
                cancellationToken
            );

            if (!available)
            {
                Logger.LogWarning("LM Studio is unavailable!");
                return;
            }

            Logger.LogInfo("LM Studio connection successful.");

            string original =
                "You are injured!\n" +
                "Press {0} to continue.\n" +
                "<color=#FF0000>Critical damage!</color>\n" +
                "Health: {current}/{max}";

            Logger.LogInfo("Translation test started.");

            // 第一次：正常翻译并写入缓存
            string translated = await TranslationManager.TranslateAsync(
                original,
                cancellationToken
            );
            
            Logger.LogInfo("First translation completed.");

            Logger.LogInfo("Testing translation cache...");

            // 第二次：验证 SQLite 缓存
            string cached = await TranslationManager.TranslateAsync(
                original,
                cancellationToken
            );

            Logger.LogInfo($"Cached translation:\n{cached}");

            Logger.LogInfo("Translation test completed.");
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            Logger.LogInfo("Translation test cancelled.");
        }
        catch (Exception ex)
        {
            Logger.LogError($"Translation error: {ex}");
        }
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

        // 2. 卸载 Harmony 补丁
        _harmony.UnpatchSelf();

        // 3. 释放 HTTP 资源
        _provider?.Dispose();
        _provider = null;

        TranslationManager = null;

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
