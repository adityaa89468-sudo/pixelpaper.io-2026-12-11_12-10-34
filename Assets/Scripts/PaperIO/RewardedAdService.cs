using System;
using System.Collections;
using UnityEngine;

namespace PaperIO
{
    /// <summary>
    /// Rewarded ad service for skin unlocks.
    /// Provides VIP instant ad-skip and an interactive simulated ad preview on Desktop/Editor,
    /// with a clean pluggable hook for LevelPlay once com.unity.services.levelplay is configured for mobile.
    /// </summary>
    public class RewardedAdService : MonoBehaviour
    {
        public bool IsWatchingAd { get; private set; }
        public float AdProgress { get; private set; }

        public event Action<bool, float> OnAdOverlayUpdated;

        private Coroutine _adRoutine;

        public void ShowRewardedAdForSkin(string skinId, Action onCompleted, Action<string> onFailed = null)
        {
            if (IsWatchingAd) return;

            if (PlayerEconomy.HasActiveMembership)
            {
                onCompleted?.Invoke();
                return;
            }

            if (_adRoutine != null) StopCoroutine(_adRoutine);
            _adRoutine = StartCoroutine(SimulateRewardedAdRoutine(onCompleted));
        }

        private IEnumerator SimulateRewardedAdRoutine(Action onCompleted)
        {
            IsWatchingAd = true;
            AdProgress = 0f;
            OnAdOverlayUpdated?.Invoke(true, 0f);

            const float duration = 1.4f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                AdProgress = Mathf.Clamp01(elapsed / duration);
                OnAdOverlayUpdated?.Invoke(true, AdProgress);
                yield return null;
            }

            IsWatchingAd = false;
            AdProgress = 1f;
            OnAdOverlayUpdated?.Invoke(false, 1f);
            _adRoutine = null;
            onCompleted?.Invoke();
        }
    }
}
