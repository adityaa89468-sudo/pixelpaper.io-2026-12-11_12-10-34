using System;
using System.Collections;
using UnityEngine;

namespace PaperIO
{
    public static class Ease
    {
        public static float Linear(float t) => t;

        public static float OutQuad(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv;
        }

        public static float OutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        public static float OutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        public static float OutElastic(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c4 = (2f * Mathf.PI) / 3f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        public static float InOutQuad(float t)
        {
            return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
        }

        public static IEnumerator Tween(
            float duration,
            Action<float> apply,
            Func<float, float> ease,
            bool unscaled = true,
            Action onComplete = null)
        {
            if (duration <= 0.0001f)
            {
                apply?.Invoke(1f);
                onComplete?.Invoke();
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                apply?.Invoke(ease(t));
                yield return null;
                elapsed += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            }

            apply?.Invoke(1f);
            onComplete?.Invoke();
        }
    }
}
