using System;
using System.Collections;
using System.Threading;
using TMPro;
using UnityEngine;

namespace CUTranslator.Translation
{
    public class TMPTextTranslator : MonoBehaviour
    {
        private TMP_Text _text;
        private string _lastSubmittedText;
        private CancellationTokenSource _cancellation;

        public void Initialize(TMP_Text text)
        {
            _text = text;
        }

        private void Update()
        {
            if (_text == null)
                return;

            string currentText = _text.text;

            if (string.IsNullOrWhiteSpace(currentText))
                return;

            if (currentText == _lastSubmittedText)
                return;

            _lastSubmittedText = currentText;

            _cancellation?.Cancel();
            _cancellation?.Dispose();

            _cancellation = new CancellationTokenSource();

            StartCoroutine(TranslateCoroutine(
                currentText,
                _cancellation.Token
            ));
        }

        private IEnumerator TranslateCoroutine(
            string originalText,
            CancellationToken cancellationToken)
        {
            var task = Plugin.TranslationManager.TranslateAsync(
                originalText,
                cancellationToken
            );

            while (!task.IsCompleted)
                yield return null;

            if (cancellationToken.IsCancellationRequested)
                yield break;

            if (task.IsFaulted)
            {
                Plugin.Logger.LogError(
                    $"UI translation failed: {task.Exception}"
                );
                yield break;
            }

            if (task.IsCanceled || _text == null)
                yield break;

            // 防止异步翻译期间 UI 已经更新。
            if (_text.text != originalText)
                yield break;

            string translatedText = task.Result;

            if (!string.IsNullOrEmpty(translatedText))
                _text.text = translatedText;
        }

        private void OnDestroy()
        {
            _cancellation?.Cancel();
            _cancellation?.Dispose();
        }
    }
}
