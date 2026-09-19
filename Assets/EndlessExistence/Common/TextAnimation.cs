using System.Collections;
using TMPro;
using UnityEngine;

namespace EndlessExistence.Common
{
    public static class TextAnimation
    {
        private static Coroutine _moveRoutine;
        private static TextMeshProUGUI _movingText;

        // Move up and fade out the TextMeshPro text simultaneously
        public static void MoveAndFadeText(TextMeshProUGUI textMeshPro, Vector3 initPos, Vector3 targetPosition, float moveDuration, float fadeDuration)
        {
            if (textMeshPro == null)
            {
                Debug.LogError("TextMeshPro reference is null. Please provide a valid TextMeshPro component.");
                return;
            }

            // Text must be active to run a coroutine on it
            if (!textMeshPro.gameObject.activeInHierarchy)
            {
                textMeshPro.gameObject.SetActive(true);
            }

            // Cancel a running animation of the same text before starting a new one
            if (_moveRoutine != null && _movingText == textMeshPro)
            {
                textMeshPro.StopCoroutine(_moveRoutine);
            }

            _movingText = textMeshPro;
            _moveRoutine = textMeshPro.StartCoroutine(Animate(textMeshPro, initPos, targetPosition, moveDuration, fadeDuration));
        }

        // Animates position (moveDuration) and alpha (fadeDuration) of the text, then hides it
        private static IEnumerator Animate(TextMeshProUGUI textMeshPro, Vector3 initPos, Vector3 targetPosition, float moveDuration, float fadeDuration)
        {
            float elapsed = 0f;
            Color color = textMeshPro.color;

            while (elapsed < moveDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / moveDuration);
                float eased = 1f - (1f - t) * (1f - t); // OutQuad easing

                textMeshPro.rectTransform.anchoredPosition = Vector3.Lerp(initPos, targetPosition, eased);

                if (fadeDuration > 0f)
                {
                    color.a = Mathf.Lerp(1f, 0f, Mathf.Clamp01(elapsed / fadeDuration));
                    textMeshPro.color = color;
                }

                yield return null;
            }

            // Reset the text to its initial state and hide it
            textMeshPro.rectTransform.anchoredPosition = initPos;
            textMeshPro.gameObject.SetActive(false);
            _moveRoutine = null;
            _movingText = null;
        }
    }
}