using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;

namespace CUTranslator.Translation
{
    [HarmonyPatch]
    internal static class RuntimeTextPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            MethodInfo textSetter = AccessTools.PropertySetter(
                typeof(TMP_Text),
                nameof(TMP_Text.text));
            if (textSetter != null)
                yield return textSetter;

            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(TMP_Text)))
            {
                if (method.Name == nameof(TMP_Text.SetText))
                    yield return method;
            }
        }

        private static void Postfix(TMP_Text __instance)
        {
            RuntimeTextTranslator.Observe(__instance);
        }
    }
}
