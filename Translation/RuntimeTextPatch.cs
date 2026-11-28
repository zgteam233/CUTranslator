using HarmonyLib;
using TMPro;

namespace CUTranslator.Translation
{
    [HarmonyPatch(typeof(TMP_Text), nameof(TMP_Text.text), MethodType.Setter)]
    internal static class RuntimeTextPatch
    {
        private static void Postfix(TMP_Text __instance)
        {
            RuntimeTextTranslator.Observe(__instance);
        }
    }
}
