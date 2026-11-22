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

        public static void Init()
        {
            if (Provider != null) return;
#if MAHJONG_LEVELPLAY && !UNITY_EDITOR
            Provider = new LevelPlayRewardedProvider(AdConfig.AppKey, AdConfig.RewardedAdUnitId);
#else
            Provider = new SimulatedAdProvider();
#endif
            Provider.Load();
        }

        public static bool IsReady => Provider != null && Provider.IsReady;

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

    /// <summary>Network keys. Fill these in from the LevelPlay dashboard, then add MAHJONG_LEVELPLAY to Scripting Define Symbols.</summary>
    public static class AdConfig
    {
#if UNITY_IOS
        public const string AppKey = "YOUR_IOS_APP_KEY";
        public const string RewardedAdUnitId = "YOUR_IOS_REWARDED_AD_UNIT_ID";
#else
        public const string AppKey = "YOUR_ANDROID_APP_KEY";
        public const string RewardedAdUnitId = "YOUR_ANDROID_REWARDED_AD_UNIT_ID";
#endif
    }

    /// <summary>Editor / development stand-in: a full-screen "test ad" with a short countdown.</summary>
    public class SimulatedAdProvider : IRewardedAdProvider
    {
        public bool IsReady => GameUI.Current != null;
        public void Load() { }
        public void Show(string placement, Action<bool> onDone) => GameUI.Current.ShowSimulatedAd(4f, onDone);
    }
}
