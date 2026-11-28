using TMPro;
using HarmonyLib;
using UnityEngine;

namespace CUTranslator.Patches
{
    [HarmonyPatch(typeof(TMP_Text), "OnEnable")]
    public static class TMPTextPatch
    {
        private static void Postfix(TMP_Text __instance)
        {
            if (__instance == null)
                return;

            if (__instance.GetComponent<Translation.TMPTextTranslator>() != null)
                return;

            var translator =
                __instance.gameObject.AddComponent<Translation.TMPTextTranslator>();

            translator.Initialize(__instance);
        }
    }
}