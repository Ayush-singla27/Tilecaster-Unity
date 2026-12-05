#if MAHJONG_LEVELPLAY
using System;
using System.Collections;
using Unity.Services.LevelPlay;
using UnityEngine;

namespace Mahjong
{
    /// <summary>
    /// Unity LevelPlay rewarded video (mediates Unity Ads, ironSource, AdMob, Meta and others).
    /// Compiled with the MAHJONG_LEVELPLAY define (set for Android and iOS); used on devices only.
    /// </summary>
    public class LevelPlayRewardedProvider : IRewardedAdProvider
    {
        readonly string adUnitId;
        LevelPlayRewardedAd ad;
        Action<bool> pending;
        bool initDone, loading;
        int showId, rewardedShowId = -1;   // a reward only counts for the ad it belongs to
        float retryDelay = 4f;

        public LevelPlayRewardedProvider(string appKey, string adUnitId)
        {
            this.adUnitId = adUnitId;
            ApplyPrivacy();
            if (Debug.isDebugBuild) LevelPlay.SetMetaData("is_test_suite", "enable");   // development builds only
            LevelPlay.OnInitSuccess += OnInit;
            LevelPlay.OnInitFailed += e => { Debug.LogWarning("[Ads] LevelPlay init failed: " + e); AdsRunner.Run(RetryInit(appKey)); };
            LevelPlay.Init(appKey);
        }

        /// <summary>Non-personalized ads for every player, set before LevelPlay starts.</summary>
        static void ApplyPrivacy()
        {
            LevelPlayPrivacySettings.SetGDPRConsent(false);   // no consent to personalized ads (EU/UK)
            LevelPlayPrivacySettings.SetCCPA(true);           // opted out of "sale"/sharing of personal data (US states)
            LevelPlayPrivacySettings.SetCOPPA(false);         // Tilecaster is not directed at children
        }

        IEnumerator RetryInit(string appKey)
        {
            yield return new WaitForSecondsRealtime(30f);
            if (!initDone) LevelPlay.Init(appKey);
        }

        /// <summary>Development builds: opens LevelPlay's on-device Test Suite (checks each ad network and shows test ads).</summary>
        public bool CanLaunchTestSuite => Debug.isDebugBuild && initDone;
        public void LaunchTestSuite() { if (CanLaunchTestSuite) LevelPlay.LaunchTestSuite(); }

        void OnInit(LevelPlayConfiguration config)
        {
            initDone = true;
            if (Debug.isDebugBuild) LevelPlay.ValidateIntegration();   // writes an integration report to the device log
            ad = new LevelPlayRewardedAd(adUnitId);
            ad.OnAdLoaded += _ => { loading = false; retryDelay = 4f; };
            ad.OnAdLoadFailed += e =>
            {
                loading = false;
                Debug.Log("[Ads] load failed: " + e);
                AdsRunner.Run(RetryLoad());
            };
            ad.OnAdRewarded += (info, reward) => rewardedShowId = showId;
            ad.OnAdClosed += _ => Finish();
            ad.OnAdDisplayFailed += (info, error) => { Debug.Log("[Ads] display failed: " + error); Finish(); };
            Load();
        }

        IEnumerator RetryLoad()
        {
            yield return new WaitForSecondsRealtime(retryDelay);
            retryDelay = Mathf.Min(retryDelay * 2f, 120f);
            Load();
        }

        void Finish()
        {
            var cb = pending; pending = null;
            AdsRunner.Run(Deliver(cb, showId));
        }

        // The reward callback can arrive just after the close callback on some networks: wait a moment for it.
        IEnumerator Deliver(Action<bool> cb, int id)
        {
            for (int i = 0; i < 30 && rewardedShowId != id; i++) yield return null;
            cb?.Invoke(rewardedShowId == id);
            Load();
        }

        public bool IsReady => ad != null && ad.IsAdReady();

        public void Load()
        {
            if (ad == null || loading || ad.IsAdReady()) return;
            loading = true;
            ad.LoadAd();
        }

        public void Show(string placement, Action<bool> onDone)
        {
            showId++;
            pending = onDone;
            ad.ShowAd(AdConfig.UsePlacements ? placement : null);
        }
    }
}
#endif
