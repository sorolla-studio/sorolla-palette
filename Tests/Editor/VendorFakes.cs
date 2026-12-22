using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using Sorolla.Palette.Adapters;

namespace Sorolla.Palette.Editor.Tests
{
    internal sealed class StaticState : IDisposable
    {
        readonly Stack<Action> _restores = new Stack<Action>();

        public void Preserve(Type type, string staticField)
        {
            FieldInfo field = type.GetField(staticField, BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(field, $"{type.Name}.{staticField} should exist.");
            object previous = field.GetValue(null);
            _restores.Push(() => field.SetValue(null, previous));
        }

        public void Set(Type type, string staticField, object value)
        {
            Preserve(type, staticField);
            type.GetField(staticField, BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, value);
        }

        public T Install<T>(Type facade, T fake, Action<T> register)
        {
            Preserve(facade, "s_impl");
            register(fake);
            return fake;
        }

        public void Dispose()
        {
            while (_restores.Count > 0) _restores.Pop().Invoke();
        }
    }

    internal sealed class FakeMax : IMaxAdapter
    {
        public int Shows { get; private set; }
        public bool LastWasRewarded { get; private set; }
        public string Placement { get; private set; }
        public Action Completed { get; private set; }
        public Action Failed { get; private set; }
        public bool IsInitialized => true;
        public bool IsRewardedAdReady => true;
        public bool IsInterstitialAdReady => true;
        public bool HasRewardedLoadStarted => true;
        public bool HasInterstitialLoadStarted => true;
        public bool HasRewardedLoadFailed => false;
        public bool HasInterstitialLoadFailed => false;
        public string LastRewardedLoadIssue => "Loaded";
        public string LastInterstitialLoadIssue => "Loaded";

        public event Action<AdType, bool> OnAdLoadingStateChanged { add { } remove { } }
        public event Action OnSdkInitialized { add { } remove { } }

        public void Initialize(string rewardedId, string interstitialId, string bannerId, bool verboseLogging = false) { }
        public void ShowRewardedAd(string placement, Action onComplete, Action onFailed) => Record(true, placement, onComplete, onFailed);
        public void ShowInterstitialAd(string placement, Action onComplete, Action onFailed) => Record(false, placement, onComplete, onFailed);
        public void UpdateConsent(bool consent) { }
        public void ShowMediationDebugger() { }
        public void ShowCreativeDebugger() { }

        void Record(bool rewarded, string placement, Action onComplete, Action onFailed)
        {
            Shows++;
            LastWasRewarded = rewarded;
            Placement = placement;
            Completed = onComplete;
            Failed = onFailed;
        }
    }

    internal sealed class FakeFirebase : IFirebaseAdapter
    {
        public readonly List<Impression> Impressions = new List<Impression>();
        public bool IsReady => true;

        public void Initialize(bool adStorageConsent, bool adPersonalizationConsent, bool analyticsConsent, bool verboseLogging = false) { }
        public void UpdateConsent(bool adStorageConsent, bool adPersonalizationConsent, bool analyticsConsent) { }
        public void TrackEvent(string eventName, Dictionary<string, object> parameters) { }
        public void TrackProgressionEvent(string status, string p1, string p2, string p3, int score, Dictionary<string, object> extraParams) { }
        public void TrackResourceEvent(string flowType, string currency, float amount, string itemType, string itemId, Dictionary<string, object> extraParams) { }

        public void TrackAdImpression(string adPlatform, string adSource, string adFormat, string adUnitName, double revenue,
            string currency, string revenuePrecision, string placement)
        {
            lock (Impressions)
            {
                Impressions.Add(new Impression
                {
                    AdPlatform = adPlatform,
                    AdSource = adSource,
                    AdFormat = adFormat,
                    AdUnitName = adUnitName,
                    Revenue = revenue,
                    Currency = currency,
                    RevenuePrecision = revenuePrecision,
                    Placement = placement,
                    ThreadId = Thread.CurrentThread.ManagedThreadId,
                });
            }
        }

        public void TrackPurchase(string productId, double price, string currency, string transactionId, string storeEnvironment) { }
        public void SetUserId(string userId) { }
        public void SetUserProperty(string name, string value) { }

        public struct Impression
        {
            public string AdPlatform;
            public string AdSource;
            public string AdFormat;
            public string AdUnitName;
            public double Revenue;
            public string Currency;
            public string RevenuePrecision;
            public string Placement;
            public int ThreadId;
        }
    }

    internal sealed class FakeAdjust : IAdjustAdapter
    {
        public readonly List<AdRevenueInfo> Revenues = new List<AdRevenueInfo>();

        public readonly List<string> Calls = new List<string>();

        public void Initialize(string appToken, AdjustEnvironment environment, bool verboseLogging = false) => Calls.Add($"start {environment}");
        public void UpdateConsent(bool consent) { }

        public void TrackAdRevenue(AdRevenueInfo info)
        {
            lock (Revenues) Revenues.Add(info);
        }

        public void TrackPurchase(string eventToken, double amount, string currency, string productId, string transactionId, string purchaseToken) =>
            Calls.Add($"verified {productId} {amount} {currency}");
        public void TrackPurchaseUnverified(string eventToken, double amount, string currency, string productId, string deduplicationId) =>
            Calls.Add($"unverified {productId} {amount} {currency}");
        public void SetUserId(string userId) { }
        public void GetAttribution(Action<AttributionData?> callback) { }
        public void GetAdid(Action<string> callback) { }
        public void GetGoogleAdId(Action<string> callback) { }
        public void GetIdfa(Action<string> callback) { }
    }
}
