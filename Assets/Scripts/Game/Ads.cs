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
        public const string PlacementAbility = "ability";
        public const string PlacementUnlock = "unlock";
        public const int ChapterUnlockAds = 2;        // ads to open a whole chapter (a single level takes 1)

        public static IRewardedAdProvider Provider { get; private set; }
        public static bool Showing { get; private set; }

        // Privacy: Tilecaster always asks for non-personalized ads only (no interest-based targeting),
        // so there is no consent prompt or Settings toggle. See LevelPlayRewardedProvider.ApplyPrivacy.

        /// <summary>Development builds on a phone: LevelPlay's Test Suite is available (button in Credits).</summary>
        public static bool CanLaunchTestSuite
        {
            get
            {
#if MAHJONG_LEVELPLAY
                var lp = Provider as LevelPlayRewardedProvider;
                return lp != null && lp.CanLaunchTestSuite;
#else
                return false;
#endif
            }
        }

        public static void LaunchTestSuite()
        {
#if MAHJONG_LEVELPLAY
            var lp = Provider as LevelPlayRewardedProvider;
            if (lp != null) lp.LaunchTestSuite();
#endif
        }

        /// <summary>Starts the ad network.</summary>
        public static void Init()
        {
            if (Provider != null) return;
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
        public const string PrivacyPolicyUrl = "https://ayush-singla27.github.io/tilecaster/privacy/";
        public static bool HasPrivacyPolicy => !PrivacyPolicyUrl.Contains("YOUR_");
#if UNITY_IOS
        public const string AppKey = "YOUR_IOS_APP_KEY";
        public const string RewardedAdUnitId = "YOUR_IOS_REWARDED_AD_UNIT_ID";
#else
        public const string AppKey = "2a3aeab7d";                        // LevelPlay app "Tilecaster" (Android)
        public const string RewardedAdUnitId = "pewzb5bh4l0ousui";      // ad unit "rewarded_main" (Rewarded)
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
