#if SOROLLA_ADJUST_ENABLED && SOROLLA_MAX_ENABLED
using System.Text.RegularExpressions;
using NUnit.Framework;
using Sorolla.Palette.Adapters;
using UnityEngine;
using UnityEngine.TestTools;

namespace Sorolla.Palette.Editor.Tests
{
    public class PurchaseRoutingTests
    {
        readonly StaticState _state = new StaticState();
        SorollaConfig _config;
        FakeAdjust _adjust;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<SorollaConfig>();
            _config.isPrototypeMode = false;
            _config.adjustAppToken = "app";
            _config.adjustPurchaseEventToken = "purchase";
            _config.rewardedAdUnit = new PlatformAdUnitId();
            _config.interstitialAdUnit = new PlatformAdUnitId();
            _config.bannerAdUnit = new PlatformAdUnitId();
            _state.Set(typeof(Palette), "<Config>k__BackingField", _config);
            _state.Set(typeof(Palette), "<IsInitialized>k__BackingField", true);
            _state.Preserve(typeof(Palette), "s_adConsent");
            _state.Preserve(typeof(AdjustAdapter), "s_initialized");
            _state.Preserve(typeof(SorollaDiagnostics), "s_purchaseVerification");
            _state.Preserve(typeof(SorollaDiagnostics), "s_purchaseVerificationState");
            _state.Install(typeof(FirebaseAdapter), new FakeFirebase(), FirebaseAdapter.RegisterImpl);
            _state.Install(typeof(MaxAdapter), new FakeMax(), MaxAdapter.RegisterImpl);
            _adjust = _state.Install(typeof(AdjustAdapter), new FakeAdjust(), AdjustAdapter.RegisterImpl);
        }

        [TearDown]
        public void TearDown()
        {
            _state.Dispose();
            Object.DestroyImmediate(_config);
        }

        [TestCase("production", false)]
        [TestCase("sandbox", false)]
        [TestCase("sandbox", true)]
        public void OrdinaryProduct_IsVerified(string store, bool adjustSandbox)
        {
            _config.adjustSandboxMode = adjustSandbox;
            Palette.TrackPurchase(4.99, "EUR", "gems", storeEnvironment: store);
            CollectionAssert.AreEqual(new[] { "verified gems 4.99 EUR" }, _adjust.Calls);
        }

        [TestCase("production", false, true)]
        [TestCase("sandbox", true, true)]
        [TestCase("sandbox", false, false)]
        [TestCase("xcode", false, false)]
        public void NonRenewingSubscription_CountsOnlyWhereItIsNotATestSaleInProduction(
            string store, bool adjustSandbox, bool sent)
        {
            _config.adjustSandboxMode = adjustSandbox;
            Palette.TrackPurchase(17.99, "EUR", "pass", storeEnvironment: store, isNonRenewingSubscription: true);
            CollectionAssert.AreEqual(sent ? new[] { "unverified pass 17.99 EUR" } : new string[0], _adjust.Calls);
        }

        [Test]
        public void PurchaseMadeWhileMaxNeverStarts_StillReachesAdjust()
        {
            _state.Set(typeof(Palette), "<IsInitialized>k__BackingField", false);
            Palette.TrackPurchase(4.99, "EUR", "gems", storeEnvironment: "production");
            CollectionAssert.IsEmpty(_adjust.Calls);

            LogAssert.Expect(LogType.Error, new Regex("MAX did not initialize"));
            Palette.OnConsentGathered(umpAnswered: false);

            CollectionAssert.AreEqual(new[] { "start Production", "verified gems 4.99 EUR" }, _adjust.Calls);
        }

        [Test]
        public void RefusedPurchase_StaysVisibleAfterALaterOneIsVerified()
        {
            Report("purchase_verification_failed", "code=20043");
            Report("purchase_verified", "code=20001");

            SorollaQaState qa = SorollaDiagnostics.CaptureQaState();
            Assert.AreEqual(PurchaseVerificationState.Failed, qa.IapVerificationState);
            StringAssert.Contains("20043", qa.IapVerification);
        }

        static void Report(string code, string detail) =>
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Adjust, AdapterDiagnosticStatus.DispatchAccepted, code, detail);
    }
}
#endif
