using NUnit.Framework;
using Sorolla.Palette;

namespace Sorolla.Palette.Editor.Tests
{
    public class PurchaseVerificationDetailTests
    {
        const string NotObserved = "Not observed";

        static string Detail(
            PurchaseVerificationState state,
            string recordedDetail = NotObserved,
            bool adjustApplicable = true,
            bool consentSignalsKnown = true,
            bool adStorageConsent = false) =>
            SorollaDiagnostics.PurchaseVerificationDetail(
                state, recordedDetail, adjustApplicable, consentSignalsKnown, adStorageConsent);

        [Test]
        public void NotObserved_WithDeniedConsent_SaysAdjustWasDisabled()
        {
            Assert.AreEqual("Not attempted - Adjust disabled by denied consent",
                Detail(PurchaseVerificationState.NotObserved));
        }

        [Test]
        public void NotObserved_WithGrantedConsent_StaysNotObserved()
        {
            Assert.AreEqual(NotObserved,
                Detail(PurchaseVerificationState.NotObserved, adStorageConsent: true));
        }

        [Test]
        public void NotObserved_WithUnknownSignals_StaysNotObserved()
        {
            Assert.AreEqual(NotObserved,
                Detail(PurchaseVerificationState.NotObserved, consentSignalsKnown: false));
        }

        [Test]
        public void NotObserved_WithAdjustNotApplicable_StaysNotObserved()
        {
            Assert.AreEqual(NotObserved,
                Detail(PurchaseVerificationState.NotObserved, adjustApplicable: false));
        }

        [Test]
        public void VerifiedState_IsUnaffectedByDeniedConsent()
        {
            Assert.AreEqual("Verified", Detail(PurchaseVerificationState.Verified, "Verified"));
        }

        [Test]
        public void FailedState_IsUnaffectedByDeniedConsent()
        {
            Assert.AreEqual("some vendor code", Detail(PurchaseVerificationState.Failed, "some vendor code"));
        }

        [Test]
        public void EnvironmentMismatch_KeepsItsExplanation()
        {
            string detail = Detail(PurchaseVerificationState.EnvironmentMismatch, "env_mismatch");

            StringAssert.Contains("env_mismatch", detail);
            StringAssert.Contains("the purchase itself is not verified", detail);
        }
    }
}
