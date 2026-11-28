using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using TMPro;

namespace CUTranslator.Translation
{
    internal static class RuntimeTextTranslator
    {
        private static readonly ConcurrentQueue<Action> MainThreadActions =
            new ConcurrentQueue<Action>();

        private static readonly ConcurrentDictionary<int, byte> PendingText =
            new ConcurrentDictionary<int, byte>();

        private static int _failureLogged;

        public static void Observe(TMP_Text component)
        {
            if (component == null)
                return;

            TranslationManager manager = Plugin.TranslationManager;
            if (manager == null)
                return;

            string sourceText = component.text;
            if (!LanguageDetector.IsEnglishText(sourceText))
                return;

            int instanceId = component.GetInstanceID();
            if (!PendingText.TryAdd(instanceId, 0))
                return;

            _ = TranslateAsync(
                component,
                instanceId,
                sourceText,
                manager,
                Plugin.LifetimeToken);
        }

        public static void PumpMainThreadQueue()
        {
            for (int i = 0; i < 64 && MainThreadActions.TryDequeue(out Action action); i++)
                action();
        }

        public static void ClearPending()
        {
            PendingText.Clear();
            while (MainThreadActions.TryDequeue(out _))
            {
            }
        }

        private static async Task TranslateAsync(
            TMP_Text component,
            int instanceId,
            string sourceText,
            TranslationManager manager,
            CancellationToken cancellationToken)
        {
            try
            {
                string translatedText = await manager.TranslateAsync(
                    sourceText,
                    cancellationToken).ConfigureAwait(false);

                MainThreadActions.Enqueue(() =>
                {
                    PendingText.TryRemove(instanceId, out _);
                    Interlocked.Exchange(ref _failureLogged, 0);

                    if (component != null && component.text == sourceText &&
                        translatedText != sourceText)
                    {
                        component.text = translatedText;
                    }
                });
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                PendingText.TryRemove(instanceId, out _);
            }
            catch (Exception ex)
            {
                MainThreadActions.Enqueue(() =>
                {
                    PendingText.TryRemove(instanceId, out _);
                    if (Interlocked.Exchange(ref _failureLogged, 1) == 0)
                    {
                        Plugin.Logger.LogWarning(
                            $"Text translation failed; the original text was kept. Details: {ex.Message}");
                    }
                });
            }
        }
    }
}
