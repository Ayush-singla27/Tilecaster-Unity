#if MAHJONG_LEVELPLAY
using System;
using Unity.Services.LevelPlay;

namespace Mahjong
{
    /// <summary>
    /// Unity LevelPlay rewarded video (mediates Unity Ads, ironSource, AdMob, Meta, ...).
    /// Compiled only when MAHJONG_LEVELPLAY is defined, after installing the "Ads Mediation" package.
    /// </summary>
    public class LevelPlayRewardedProvider : IRewardedAdProvider
    {
        readonly string adUnitId;
        LevelPlayRewardedAd ad;
        Action<bool> pending;
        bool rewarded;

        public LevelPlayRewardedProvider(string appKey, string adUnitId)
        {
            this.adUnitId = adUnitId;
            LevelPlay.OnInitSuccess += OnInit;
            LevelPlay.Init(appKey);
        }

        void OnInit(LevelPlayConfiguration config)
        {
            ad = new LevelPlayRewardedAd(adUnitId);
            ad.OnAdRewarded += (info, reward) => rewarded = true;
            ad.OnAdClosed += info => Finish();
            ad.OnAdDisplayFailed += (info, error) => { rewarded = false; Finish(); };
            ad.LoadAd();
        }

        void Finish()
        {
            var cb = pending; pending = null;
            // OnAdRewarded can arrive just after OnAdClosed; give it a moment.
            UnityEngine.Object.FindAnyObjectByType<GameController>()?.StartCoroutine(Deliver(cb));
        }

        System.Collections.IEnumerator Deliver(Action<bool> cb)
        {
            for (int i = 0; i < 30 && !rewarded; i++) yield return null;
            cb?.Invoke(rewarded);
            rewarded = false;
        }

        public bool IsReady => ad != null && ad.IsAdReady();
        public void Load() { if (ad != null && !ad.IsAdReady()) ad.LoadAd(); }

        public void Show(string placement, Action<bool> onDone)
        {
            pending = onDone; rewarded = false;
            ad.ShowAd(placement);
        }
    }
}
#endif
