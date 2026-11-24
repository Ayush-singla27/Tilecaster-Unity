using System;
using UnityEngine;

namespace Mahjong
{
    /// <summary>Anything that can show a rewarded video. Real networks plug in here (see AdsLevelPlay.cs).</summary>
    public interface IRewardedAdProvider
    {
        bool IsReady { get; }
        void Load();
        /// <summary>Show an ad; onDone(true) only if the player earned the reward.</summary>
        void Show(string placement, Action<bool> onDone);
    }

    /// <summary>
    /// Rewarded ads only, always opt-in. No banners, no interstitials, no forced ads.
    /// In the editor (and until a network SDK is installed) a simulated ad is shown.
    /// </summary>
    public static class Ads
    {
        public const int ContinueMoves = 5;          // moves granted per "out of moves" ad
        public const int MaxContinuesPerLevel = 2;   // so a level can't be brute-forced with ads
        public const string PlacementMoves = "continue_moves";
        public const string PlacementShuffle = "stuck_shuffle";

        public static IRewardedAdProvider Provider { get; private set; }
        public static bool Showing { get; private set; }

        // ---------- privacy consent (asked once, changeable in Settings) ----------
        const string ConsentKey = "ads_consent";   // -1 = not asked yet, 0 = non-personalized only, 1 = personalized allowed
        public static bool ConsentAnswered => PlayerPrefs.GetInt(ConsentKey, -1) >= 0;
        public static bool PersonalizedConsent => PlayerPrefs.GetInt(ConsentKey, -1) == 1;

        public static void SetConsent(bool personalized)
        {
            PlayerPrefs.SetInt(ConsentKey, personalized ? 1 : 0);
            PlayerPrefs.Save();
#if MAHJONG_LEVELPLAY && !UNITY_EDITOR
            if (Provider is LevelPlayRewardedProvider) LevelPlayRewardedProvider.ApplyConsent(personalized);
#endif
            Init();
        }

        /// <summary>Starts the ad network. Waits until the player has answered the privacy question.</summary>
        public static void Init()
        {
            if (Provider != null || !ConsentAnswered) return;
#if MAHJONG_LEVELPLAY && !UNITY_EDITOR
            if (AdConfig.IsConfigured) Provider = new LevelPlayRewardedProvider(AdConfig.AppKey, AdConfig.RewardedAdUnitId);
            else
            {
                Debug.LogWarning("[Ads] AdConfig keys are placeholders: real ads are off.");
                Provider = Debug.isDebugBuild ? (IRewardedAdProvider)new SimulatedAdProvider() : new NoAdsProvider();
            }
#else
            Provider = new SimulatedAdProvider();
#endif
            Provider.Load();
        }

        public static bool IsReady => Provider != null && Provider.IsReady;
        public static bool Enabled => !(Provider is NoAdsProvider);

        public static void ShowRewarded(string placement, Action onReward, Action<string> onFail)
        {
            if (Showing) return;
            if (!IsReady) { Provider?.Load(); onFail?.Invoke("No ad available right now. Try again in a moment."); return; }
            Showing = true;
            AudioManager.Mute(true);
            Provider.Show(placement, rewarded =>
            {
                Showing = false;
                AudioManager.Mute(false);
                Provider.Load();
                if (rewarded) onReward?.Invoke();
                else onFail?.Invoke("Ad closed early, so no reward this time.");
            });
        }
    }

    /// <summary>
    /// LevelPlay keys: fill these in from the LevelPlay dashboard (Apps > your app > app key; Ad units > rewarded).
    /// The MAHJONG_LEVELPLAY define is already set for Android and iOS.
    /// </summary>
    public static class AdConfig
    {
        /// <summary>Placements "continue_moves" and "stuck_shuffle" are only used if you also create them in the dashboard.</summary>
        public const bool UsePlacements = false;
        public static bool IsConfigured => !AppKey.StartsWith("YOUR_") && !RewardedAdUnitId.StartsWith("YOUR_");

        /// <summary>Public web address of the privacy policy (required by Google Play). Leave the placeholder to hide the link.</summary>
        public const string PrivacyPolicyUrl = "https://YOUR_PRIVACY_POLICY_URL";
        public static bool HasPrivacyPolicy => !PrivacyPolicyUrl.Contains("YOUR_");
#if UNITY_IOS
        public const string AppKey = "YOUR_IOS_APP_KEY";
        public const string RewardedAdUnitId = "YOUR_IOS_REWARDED_AD_UNIT_ID";
#else
        public const string AppKey = "YOUR_ANDROID_APP_KEY";
        public const string RewardedAdUnitId = "YOUR_ANDROID_REWARDED_AD_UNIT_ID";
#endif
    }

    /// <summary>Release build without keys: no ads at all (never shows the test ad to real players).</summary>
    public class NoAdsProvider : IRewardedAdProvider
    {
        public bool IsReady => false;
        public void Load() { }
        public void Show(string placement, Action<bool> onDone) => onDone?.Invoke(false);
    }

    /// <summary>Runs coroutines for code that isn't a MonoBehaviour (ad retries).</summary>
    public class AdsRunner : MonoBehaviour
    {
        static AdsRunner instance;
        public static void Run(System.Collections.IEnumerator routine)
        {
            if (instance == null)
            {
                var go = new GameObject("AdsRunner");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<AdsRunner>();
            }
            instance.StartCoroutine(routine);
        }
    }

    /// <summary>Editor / development stand-in: a full-screen "test ad" with a short countdown.</summary>
    public class SimulatedAdProvider : IRewardedAdProvider
    {
        public bool IsReady => GameUI.Current != null;
        public void Load() { }
        public void Show(string placement, Action<bool> onDone) => GameUI.Current.ShowSimulatedAd(4f, onDone);
    }
}
