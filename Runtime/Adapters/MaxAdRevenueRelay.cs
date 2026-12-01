using UnityEngine;
using UnityEngine.Scripting;

namespace Sorolla.Palette.Adapters
{
    [Preserve]
    static class MaxAdRevenueRelay
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        [Preserve]
        internal static void Register()
        {
            MaxAdapter.OnAdRevenueTracked -= OnAdRevenueTracked;
            MaxAdapter.OnAdRevenueTracked += OnAdRevenueTracked;
        }

        static void OnAdRevenueTracked(MaxAdRevenueInfo info)
        {
#if SOROLLA_ADJUST_ENABLED
            AdjustAdapter.TrackAdRevenue(new AdRevenueInfo
            {
                Source = AdRevenueInfo.DefaultSource,
                Revenue = info.Revenue,
                Currency = info.Currency,
                Network = info.Network,
                AdUnit = info.AdUnitIdentifier,
                Placement = info.Placement,
            });
#endif

            FirebaseAdapter.TrackAdImpression(
                adPlatform: "applovin_max",
                adSource: info.Network,
                adFormat: info.AdFormat,
                adUnitName: info.AdUnitIdentifier,
                revenue: info.Revenue,
                currency: info.Currency,
                revenuePrecision: info.RevenuePrecision,
                placement: info.Placement
            );
        }
    }
}
