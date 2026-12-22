using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using Sorolla.Palette.Adapters;

namespace Sorolla.Palette.Editor.Tests
{
    public class AdPlacementTests
    {
        enum Spot { LevelFailContinue, DoubleCoins, Level2Bonus }
        enum AliasedSpot { Continue, Revive = Continue, Shop }
        [Flags] enum FlagSpot { Start = 1, End = 2 }
        enum NonSnakeSpot { _Hidden, Café }
        enum LongSpot { Longaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa }

        readonly List<IDisposable> _restores = new List<IDisposable>();

        [SetUp]
        public void SetUp()
        {
            SorollaDiagnostics.ClearEventLog();
            MaxAdRevenueRelay.Register();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _restores.Count - 1; i >= 0; i--)
                _restores[i].Dispose();
            _restores.Clear();
        }

        [Test]
        public void Label_NamedMember_IsItsSnakeCaseName()
        {
            Assert.AreEqual("level_fail_continue", Palette.AdPlacementLabel(Spot.LevelFailContinue));
            Assert.AreEqual("level2_bonus", Palette.AdPlacementLabel(Spot.Level2Bonus));
            Assert.AreEqual("shop", Palette.AdPlacementLabel(AliasedSpot.Shop));
        }

        [Test]
        public void Label_ValueThatCannotNameOneStableSpot_IsOmitted()
        {
            Assert.IsNull(Palette.AdPlacementLabel((Spot)42), "undefined cast");
            Assert.IsNull(Palette.AdPlacementLabel(AliasedSpot.Revive), "alias");
            Assert.IsNull(Palette.AdPlacementLabel(AliasedSpot.Continue), "aliased member");
            Assert.IsNull(Palette.AdPlacementLabel(FlagSpot.Start), "[Flags] member");
            Assert.IsNull(Palette.AdPlacementLabel(FlagSpot.Start | FlagSpot.End), "[Flags] combination");
            Assert.IsNull(Palette.AdPlacementLabel(NonSnakeSpot._Hidden), "leading underscore");
            Assert.IsNull(Palette.AdPlacementLabel(NonSnakeSpot.Café), "non-ASCII letter");
            Assert.IsNull(Palette.AdPlacementLabel(LongSpot.Longaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa), "over the GA4 value limit");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Show_InvalidLabel_StillShowsUnlabeled(bool rewarded)
        {
            FakeMax max = InstallMax();
            int failed = 0;
            Show(rewarded, (Spot)42, null, () => failed++);
#if SOROLLA_MAX_ENABLED
            Assert.AreEqual(1, max.Shows);
            Assert.IsNull(max.Placement);
#else
            Assert.AreEqual(0, max.Shows);
            Assert.AreEqual(1, failed);
#endif
            Assert.IsNull(PayloadValue("ad_show_requested", "placement"));
        }

#if SOROLLA_MAX_ENABLED
        [TestCase(true, true)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(false, false)]
        public void Show_GivesMaxTheLabel_AndReportsItOnRequestAndFailure(bool rewarded, bool labeled)
        {
            FakeMax max = InstallMax();
            int completed = 0;
            int failed = 0;
            if (labeled) Show(rewarded, Spot.LevelFailContinue, () => completed++, () => failed++);
            else ShowLegacy(rewarded, () => completed++, () => failed++);

            string expected = labeled ? "level_fail_continue" : null;
            Assert.AreEqual(1, max.Shows);
            Assert.AreEqual(rewarded, max.LastWasRewarded);
            Assert.AreEqual(expected, max.Placement);
            Assert.AreEqual(expected, PayloadValue("ad_show_requested", "placement"));

            max.Failed();
            Assert.AreEqual(0, completed);
            Assert.AreEqual(1, failed);
            Assert.AreEqual("callback_failed", PayloadValue("ad_show_failed", "reason"));
            Assert.AreEqual(expected, PayloadValue("ad_show_failed", "placement"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Show_SuccessiveShows_EachCarryTheirOwnLabel(bool rewarded)
        {
            FakeMax max = InstallMax();
            int completed = 0;
            Show(rewarded, Spot.LevelFailContinue, () => completed++, null);
            max.Completed();
            Show(rewarded, Spot.DoubleCoins, () => completed++, null);
            Assert.AreEqual("double_coins", max.Placement);
            max.Completed();
            ShowLegacy(rewarded, () => completed++, null);
            Assert.IsNull(max.Placement);
            max.Completed();

            Assert.AreEqual(3, completed);
            string completedEvent = rewarded ? "rewarded_ad_completed" : "interstitial_ad_completed";
            CollectionAssert.AreEqual(new[] { "level_fail_continue", "double_coins", null },
                PayloadValues(completedEvent, "placement"));
        }
#else
        [TestCase(true)]
        [TestCase(false)]
        public void Show_WithoutMax_FailsOnceWithTheLabel(bool rewarded)
        {
            int completed = 0;
            int failed = 0;
            Show(rewarded, Spot.LevelFailContinue, () => completed++, () => failed++);

            Assert.AreEqual(0, completed);
            Assert.AreEqual(1, failed);
            Assert.AreEqual("max_unavailable", PayloadValue("ad_show_failed", "reason"));
            Assert.AreEqual("level_fail_continue", PayloadValue("ad_show_failed", "placement"));
        }
#endif

        [TestCase("double_coins")]
        [TestCase(null)]
        public void Revenue_ReachesFirebaseAndAdjustWithTheCallbackPlacement(string placement)
        {
            (FakeFirebase firebase, FakeAdjust adjust) = InstallRevenueVendors();

            MaxAdapter.RecordAdRevenue(new MaxAdRevenueInfo("unit_test_network", 0.42d, "USD", "rewarded", "exact",
                "unit_test_ad_unit", placement));

            Assert.AreEqual(1, firebase.Impressions.Count);
            FakeFirebase.Impression impression = firebase.Impressions[0];
            Assert.AreEqual("applovin_max", impression.AdPlatform);
            Assert.AreEqual("unit_test_network", impression.AdSource);
            Assert.AreEqual("rewarded", impression.AdFormat);
            Assert.AreEqual("unit_test_ad_unit", impression.AdUnitName);
            Assert.AreEqual(0.42d, impression.Revenue);
            Assert.AreEqual("USD", impression.Currency);
            Assert.AreEqual("exact", impression.RevenuePrecision);
            Assert.AreEqual(placement, impression.Placement);
            Assert.AreEqual(placement, PayloadValue("ad_revenue", "placement"));
#if SOROLLA_ADJUST_ENABLED
            Assert.AreEqual(1, adjust.Revenues.Count);
            Assert.AreEqual(placement, adjust.Revenues[0].Placement);
            Assert.AreEqual(0.42d, adjust.Revenues[0].Revenue);
            Assert.AreEqual("unit_test_ad_unit", adjust.Revenues[0].AdUnit);
#else
            Assert.AreEqual(0, adjust.Revenues.Count);
#endif
        }

        [Test]
        public void Revenue_ZeroIsForwarded_NegativeIsDropped()
        {
            (FakeFirebase firebase, _) = InstallRevenueVendors();

            MaxAdapter.RecordAdRevenue(new MaxAdRevenueInfo("n", 0d, "USD", "interstitial", null, "u", "level_end"));
            MaxAdapter.RecordAdRevenue(new MaxAdRevenueInfo("n", -1d, "USD", "interstitial", null, "u", "level_end"));

            Assert.AreEqual(1, firebase.Impressions.Count);
            Assert.AreEqual(0d, firebase.Impressions[0].Revenue);
            Assert.IsNull(firebase.Impressions[0].RevenuePrecision);
        }

        [Test]
        public void Revenue_FromABackgroundThread_IsDispatchedThereWhileTheMainThreadWaits()
        {
            (FakeFirebase firebase, FakeAdjust adjust) = InstallRevenueVendors();
            Preserve(typeof(MainThread), "s_context");
            Preserve(typeof(MainThread), "s_threadId");
            MainThread.Capture();
            int callbackThread = 0;
            var thread = new Thread(() =>
            {
                callbackThread = Thread.CurrentThread.ManagedThreadId;
                MaxAdapter.RecordAdRevenue(new MaxAdRevenueInfo("n", 0.01d, "USD", "rewarded", "estimated", "u",
                    "double_coins"));
            });
            thread.Start();
            Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(5)), "revenue dispatch should not wait for the main thread");

            Assert.AreEqual(1, firebase.Impressions.Count);
            Assert.AreEqual(callbackThread, firebase.Impressions[0].ThreadId);
            Assert.AreEqual("double_coins", firebase.Impressions[0].Placement);
#if SOROLLA_ADJUST_ENABLED
            Assert.AreEqual(1, adjust.Revenues.Count);
#endif
        }

        static void Show(bool rewarded, Spot spot, Action onComplete, Action onFailed)
        {
            if (rewarded) Palette.ShowRewardedAd(spot, onComplete, onFailed);
            else Palette.ShowInterstitialAd(spot, onComplete, onFailed);
        }

        static void ShowLegacy(bool rewarded, Action onComplete, Action onFailed)
        {
            if (rewarded) Palette.ShowRewardedAd(onComplete, onFailed);
            else Palette.ShowInterstitialAd(onComplete, onFailed);
        }

        static string PayloadValue(string eventName, string key)
        {
            List<string> values = PayloadValues(eventName, key);
            Assert.AreEqual(1, values.Count, $"one {eventName} event");
            return values[0];
        }

        static List<string> PayloadValues(string eventName, string key)
        {
            var events = new List<SorollaDiagnosticEventLogEntry>();
            SorollaDiagnostics.CopyEventLog(events);
            var values = new List<string>();
            foreach (SorollaDiagnosticEventLogEntry entry in events)
            {
                if (entry.Name != eventName) continue;
                string value = null;
                foreach (SorollaDiagnosticPayloadLine line in entry.PayloadLines)
                    if (line.Key == key)
                        value = line.Value;
                values.Add(value);
            }
            return values;
        }

        FakeMax InstallMax()
        {
            var max = new FakeMax();
            Install(typeof(MaxAdapter), () => MaxAdapter.RegisterImpl(max));
            return max;
        }

        (FakeFirebase, FakeAdjust) InstallRevenueVendors()
        {
            var firebase = new FakeFirebase();
            var adjust = new FakeAdjust();
            Install(typeof(FirebaseAdapter), () => FirebaseAdapter.RegisterImpl(firebase));
            Install(typeof(AdjustAdapter), () => AdjustAdapter.RegisterImpl(adjust));
            return (firebase, adjust);
        }

        void Install(Type facade, Action register)
        {
            Preserve(facade, "s_impl");
            register();
        }

        void Preserve(Type type, string staticField)
        {
            FieldInfo field = type.GetField(staticField, BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(field, $"{type.Name}.{staticField} should exist.");
            _restores.Add(new Restore(field, field.GetValue(null)));
        }

        sealed class Restore : IDisposable
        {
            readonly FieldInfo _field;
            readonly object _previous;

            public Restore(FieldInfo field, object previous)
            {
                _field = field;
                _previous = previous;
            }

            public void Dispose() => _field.SetValue(null, _previous);
        }

        sealed class FakeMax : IMaxAdapter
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

        sealed class FakeFirebase : IFirebaseAdapter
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

        sealed class FakeAdjust : IAdjustAdapter
        {
            public readonly List<AdRevenueInfo> Revenues = new List<AdRevenueInfo>();

            public void Initialize(string appToken, AdjustEnvironment environment, bool verboseLogging = false) { }
            public void UpdateConsent(bool consent) { }

            public void TrackAdRevenue(AdRevenueInfo info)
            {
                lock (Revenues) Revenues.Add(info);
            }

            public void TrackPurchaseIOS(string eventToken, double amount, string currency, string productId, string transactionId, string deduplicationId) { }
            public void TrackPurchaseAndroid(string eventToken, double amount, string currency, string productId, string purchaseToken, string deduplicationId) { }
            public void TrackPurchase(string eventToken, double amount, string currency, string productId, string transactionId, string purchaseToken) { }
            public void TrackPurchaseSimple(string eventToken, double amount, string currency, string deduplicationId, string productId) { }
            public void SetUserId(string userId) { }
            public void GetAttribution(Action<AttributionData?> callback) { }
            public void GetAdid(Action<string> callback) { }
            public void GetGoogleAdId(Action<string> callback) { }
            public void GetIdfa(Action<string> callback) { }
        }
    }
}
