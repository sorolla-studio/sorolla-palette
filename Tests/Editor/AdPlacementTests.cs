using System;
using System.Collections.Generic;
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

        readonly StaticState _state = new StaticState();

        [SetUp]
        public void SetUp()
        {
            SorollaDiagnostics.ClearEventLog();
            MaxAdRevenueRelay.Register();
        }

        [TearDown]
        public void TearDown()
        {
            _state.Dispose();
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
            _state.Preserve(typeof(MainThread), "s_context");
            _state.Preserve(typeof(MainThread), "s_threadId");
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

        FakeMax InstallMax() => _state.Install(typeof(MaxAdapter), new FakeMax(), MaxAdapter.RegisterImpl);

        (FakeFirebase, FakeAdjust) InstallRevenueVendors()
        {
            return (_state.Install(typeof(FirebaseAdapter), new FakeFirebase(), FirebaseAdapter.RegisterImpl),
                _state.Install(typeof(AdjustAdapter), new FakeAdjust(), AdjustAdapter.RegisterImpl));
        }
    }
}
