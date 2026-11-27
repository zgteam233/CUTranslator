
using System;
using System.Threading;
using System.Threading.Tasks;

using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

using CUTranslator.Translation;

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

    private void Awake()
    {
        Logger = base.Logger;

        _harmony.PatchAll();

        Logger.LogInfo("CU Translator loaded!");

        // 初始化 LM Studio
        _provider = new LMStudioProvider(
            "http://127.0.0.1:1234/v1",
            "qwen3.5-4b"
        );

        // 异步测试翻译，不阻塞 Unity 主线程
        _ = TestTranslationAsync();
    }

    private async Task TestTranslationAsync()
    {
        try
        {
            Logger.LogInfo("Connecting to LM Studio...");

            bool available = await _provider.IsAvailableAsync(
                CancellationToken.None
            );

            if (!available)
            {
                Logger.LogWarning("LM Studio is unavailable!");
                return;
            }

            Logger.LogInfo("LM Studio connection successful.");

            string original = "You are injured!";

            Logger.LogInfo("Translation test started.");

            string translated = await _provider.TranslateAsync(
                original,
                CancellationToken.None
            );

            Logger.LogInfo($"Original: {original}");
            Logger.LogInfo($"Translated: {translated}");

            Logger.LogInfo("Translation test completed.");
        }
        catch (Exception ex)
        {
            Logger.LogError($"Translation error: {ex}");
        }
    }

    private void OnDestroy()
    {
        _harmony.UnpatchSelf();
    }
}
