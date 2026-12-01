using NUnit.Framework;
using Sorolla.Palette.Adapters;
using Sorolla.Palette.ATT;

namespace Sorolla.Palette.Editor.Tests
{
    [TestFixture]
    public class ConsentCoordinatorTests
    {
        [TestCase(ConsentStatus.Obtained,      true,  ATTBridge.AuthorizationStatus.Authorized,     true,  true,  true,  true,  true)]
        [TestCase(ConsentStatus.Obtained,      true,  ATTBridge.AuthorizationStatus.Denied,         true,  true,  true,  false, false)]
        [TestCase(ConsentStatus.Obtained,      true,  ATTBridge.AuthorizationStatus.NotDetermined,  true,  true,  true,  false, false)]
        [TestCase(ConsentStatus.Obtained,      true,  ATTBridge.AuthorizationStatus.Restricted,     true,  true,  true,  false, false)]
        [TestCase(ConsentStatus.NotApplicable, true,  ATTBridge.AuthorizationStatus.Authorized,     true,  true,  true,  true,  true)]
        [TestCase(ConsentStatus.NotApplicable, true,  ATTBridge.AuthorizationStatus.Denied,         true,  true,  true,  false, false)]
        [TestCase(ConsentStatus.Required,      true,  ATTBridge.AuthorizationStatus.Authorized,     true,  true,  false, false, false)]
        [TestCase(ConsentStatus.Required,      true,  ATTBridge.AuthorizationStatus.Denied,         true,  true,  false, false, false)]
        [TestCase(ConsentStatus.Unknown,       true,  ATTBridge.AuthorizationStatus.Authorized,     true,  true,  false, false, false)]
        [TestCase(ConsentStatus.Denied,        true,  ATTBridge.AuthorizationStatus.Authorized,     true,  false, false, false, false)]
        [TestCase(ConsentStatus.Obtained,      false, ATTBridge.AuthorizationStatus.Authorized,     true,  true,  true,  false, false)]
        [TestCase(ConsentStatus.NotApplicable, true,  ATTBridge.AuthorizationStatus.Authorized,     false, true,  false, false, true)]
        [TestCase(ConsentStatus.NotApplicable, true,  ATTBridge.AuthorizationStatus.Denied,         false, true,  false, false, false)]
        [TestCase(ConsentStatus.Unknown,       true,  ATTBridge.AuthorizationStatus.Authorized,     false, true,  false, false, false)]
        [TestCase(ConsentStatus.Denied,        true,  ATTBridge.AuthorizationStatus.Authorized,     false, false, false, false, false)]
        public void Resolve_MatchesTruthTable(
            ConsentStatus gdpr, bool adPurposes, ATTBridge.AuthorizationStatus att, bool adsPresent,
            bool analytics, bool adStorage, bool adPersonalization, bool advertiserTracking)
        {
            ConsentCoordinator.ConsentSignals s = ConsentCoordinator.Resolve(gdpr, adPurposes, att, adsPresent);
            string ctx = $"(gdpr={gdpr}, adPurposes={adPurposes}, att={att}, adsPresent={adsPresent})";
            Assert.AreEqual(analytics,          s.Analytics,          $"analytics {ctx}");
            Assert.AreEqual(adStorage,          s.AdStorage,          $"ad_storage {ctx}");
            Assert.AreEqual(adPersonalization,  s.AdPersonalization,  $"ad_personalization {ctx}");
            Assert.AreEqual(advertiserTracking, s.AdvertiserTracking, $"advertiser_tracking {ctx}");
        }
    }
}
