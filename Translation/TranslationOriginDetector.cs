using System;
using System.Diagnostics;

namespace CUTranslator.Translation
{
    public static class TranslationOriginDetector
    {
        public static bool IsVanillaGameText()
        {
            var trace = new StackTrace(1, false);
            for (int i = 0; i < trace.FrameCount; i++)
            {
                var method = trace.GetFrame(i)?.GetMethod();
                var type = method?.DeclaringType;
                string assemblyName = type?.Assembly.GetName().Name;
                if (string.IsNullOrEmpty(assemblyName) ||
                    IsInfrastructureAssembly(assemblyName))
                {
                    continue;
                }

                return IsVanillaGameAssembly(assemblyName);
            }

            return false;
        }

        public static bool IsVanillaGameAssembly(string assemblyName)
        {
            return assemblyName != null &&
                (assemblyName.Equals(
                     "Assembly-CSharp",
                     StringComparison.OrdinalIgnoreCase) ||
                 assemblyName.StartsWith(
                     "Assembly-CSharp-firstpass",
                     StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsInfrastructureAssembly(string assemblyName)
        {
            return assemblyName.StartsWith("System", StringComparison.OrdinalIgnoreCase) ||
                assemblyName.Equals("mscorlib", StringComparison.OrdinalIgnoreCase) ||
                assemblyName.Equals("netstandard", StringComparison.OrdinalIgnoreCase) ||
                assemblyName.StartsWith("Unity", StringComparison.OrdinalIgnoreCase) ||
                assemblyName.StartsWith("TMPro", StringComparison.OrdinalIgnoreCase) ||
                assemblyName.StartsWith("BepInEx", StringComparison.OrdinalIgnoreCase) ||
                assemblyName.StartsWith("Harmony", StringComparison.OrdinalIgnoreCase) ||
                assemblyName.StartsWith("0Harmony", StringComparison.OrdinalIgnoreCase) ||
                assemblyName.StartsWith("MonoMod", StringComparison.OrdinalIgnoreCase) ||
                assemblyName.StartsWith("CUTranslator", StringComparison.OrdinalIgnoreCase);
        }
    }
}
