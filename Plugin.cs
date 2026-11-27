using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace CUTranslator;

[BepInPlugin(Guid, Name, Version)]
public class Plugin : BaseUnityPlugin
{
    public const string Guid = "com.github.zgteam233.cutranslator";
    public const string Name = "CU Translator";
    public const string Version = "1.0.0";
    internal new static ManualLogSource Logger;
    private readonly Harmony _harmony = new(Guid);

    public void Awake()
    {
        Logger = base.Logger;
        _harmony.PatchAll();

        Logger.LogInfo("CU Translator loaded!");
    }
}