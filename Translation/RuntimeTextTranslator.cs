using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using TMPro;

namespace CUTranslator.Translation
{
    internal static class RuntimeTextTranslator
    {
        private static readonly ConcurrentQueue<Action> MainThreadActions =
            new ConcurrentQueue<Action>();

        private static readonly Dictionary<int, PendingTranslation> PendingText =
            new Dictionary<int, PendingTranslation>();

        private static ConditionalWeakTable<TMP_Text, AppliedTranslation> AppliedTranslations =
            new ConditionalWeakTable<TMP_Text, AppliedTranslation>();

        private static int _failureLogged;
        private static int _translationAppliedLogged;

        public static void Observe(TMP_Text component)
        {
            if (component == null)
                return;

            string sourceText = component.text;
            if (!LanguageDetector.IsEnglishText(sourceText))
                return;

            if (AppliedTranslations.TryGetValue(
                component,
                out AppliedTranslation appliedTranslation))
            {
                if (appliedTranslation.SourceText == sourceText)
                {
                    component.text = appliedTranslation.TranslatedText;
                    return;
                }

                AppliedTranslations.Remove(component);
            }

            if (TranslationOriginDetector.IsVanillaGameText())
                return;

            TranslationManager manager = Plugin.TranslationManager;
            if (manager == null)
                return;

            int instanceId = component.GetInstanceID();
            if (PendingText.TryGetValue(instanceId, out PendingTranslation pending))
            {
                if (pending.SourceText == sourceText)
                    return;

                pending.Cancel();
            }

            var request = new PendingTranslation(sourceText);
            PendingText[instanceId] = request;

            _ = TranslateAfterTextSettlesAsync(
                component,
                instanceId,
                request,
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
            foreach (PendingTranslation pending in PendingText.Values)
            {
                pending.Cancel();
                pending.Dispose();
            }

            PendingText.Clear();
            AppliedTranslations = new ConditionalWeakTable<TMP_Text, AppliedTranslation>();
            while (MainThreadActions.TryDequeue(out _))
            {
            }
        }

        private static async Task TranslateAfterTextSettlesAsync(
            TMP_Text component,
            int instanceId,
            PendingTranslation request,
            TranslationManager manager,
            CancellationToken lifetimeToken)
        {
            using (var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                lifetimeToken,
                request.Token))
            {
                try
                {
                    await Task.Delay(
                        TimeSpan.FromMilliseconds(500),
                        linkedCancellation.Token).ConfigureAwait(false);

                    string translatedText = await manager.TranslateAsync(
                        request.SourceText,
                        linkedCancellation.Token).ConfigureAwait(false);

                    MainThreadActions.Enqueue(() =>
                    {
                        if (!IsCurrentRequest(instanceId, request))
                            return;

                        PendingText.Remove(instanceId);
                        Interlocked.Exchange(ref _failureLogged, 0);

                        if (component != null &&
                            component.text == request.SourceText &&
                            translatedText != request.SourceText)
                        {
                            AppliedTranslations.Remove(component);
                            AppliedTranslations.Add(
                                component,
                                new AppliedTranslation(
                                    request.SourceText,
                                    translatedText));
                            component.text = translatedText;
                            if (Interlocked.Exchange(ref _translationAppliedLogged, 1) == 0)
                            {
                                Plugin.Logger.LogInfo(
                                    "Applied an LM Studio translation to in-game TextMeshPro text.");
                            }
                        }
                    });
                }
                catch (OperationCanceledException)
                    when (linkedCancellation.IsCancellationRequested)
                {
                }
                catch (Exception ex)
                {
                    MainThreadActions.Enqueue(() =>
                    {
                        if (!IsCurrentRequest(instanceId, request))
                            return;

                        PendingText.Remove(instanceId);
                        if (Interlocked.Exchange(ref _failureLogged, 1) == 0)
                        {
                            Plugin.Logger.LogWarning(
                                $"Text translation failed; the original text was kept. Details: {ex.Message}");
                        }
                    });
                }
                finally
                {
                    request.Dispose();
                }
            }
        }

        private static bool IsCurrentRequest(int instanceId, PendingTranslation request)
        {
            return PendingText.TryGetValue(instanceId, out PendingTranslation current) &&
                ReferenceEquals(current, request);
        }

        private sealed class PendingTranslation
        {
            private readonly object _sync = new object();
            private readonly CancellationTokenSource _cancellation =
                new CancellationTokenSource();
            private bool _disposed;

            public PendingTranslation(string sourceText)
            {
                SourceText = sourceText;
            }

            public string SourceText { get; }
            public CancellationToken Token => _cancellation.Token;

            public void Cancel()
            {
                lock (_sync)
                {
                    if (!_disposed)
                        _cancellation.Cancel();
                }
            }

            public void Dispose()
            {
                lock (_sync)
                {
                    if (_disposed)
                        return;

                    _cancellation.Dispose();
                    _disposed = true;
                }
            }
        }

        private sealed class AppliedTranslation
        {
            public AppliedTranslation(string sourceText, string translatedText)
            {
                SourceText = sourceText;
                TranslatedText = translatedText;
            }

            public string SourceText { get; }
            public string TranslatedText { get; }
        }
    }
}
