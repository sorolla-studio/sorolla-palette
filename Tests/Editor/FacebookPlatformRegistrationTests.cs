using NUnit.Framework;
using Sorolla.Palette.Health;

namespace Sorolla.Palette.Editor.Tests
{
    public class FacebookPlatformRegistrationTests
    {
        const string AppId = "123456";

        static FacebookRegistrationResult Classify(string body, FacebookPlatform platform = FacebookPlatform.Android) =>
            FacebookPlatformRegistration.Classify(body, AppId, platform);

        [Test]
        public void AbsentField_WithMatchingAppId_IsNotRegistered()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.NotRegistered,
                Classify("{\"id\":\"123456\"}").Verdict);
        }

        [Test]
        public void AbsentField_WithWrongAppId_IsUnverified()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Unverified,
                Classify("{\"id\":\"999999\"}").Verdict);
        }

        [Test]
        public void AbsentField_WithNoAppId_IsUnverified()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Unverified,
                Classify("{\"name\":\"Some App\"}").Verdict);
        }

        [Test]
        public void CaptivePortalBody_IsUnverified()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Unverified,
                Classify("{\"status\":\"ok\"}").Verdict);
        }

        [Test]
        public void GraphErrorBody_IsUnverified()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Unverified,
                Classify("{\"error\":{\"message\":\"Invalid application ID\",\"code\":190}}").Verdict);
        }

        [Test]
        public void UnparseableBody_IsUnverified()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Unverified, Classify("not json at all").Verdict);
        }

        [Test]
        public void EmptyBody_IsUnverified()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Unverified, Classify("").Verdict);
            Assert.AreEqual(FacebookRegistrationVerdict.Unverified, Classify(null).Verdict);
        }

        [Test]
        public void TruncatedBody_WithMatchingAppId_IsUnverified()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Unverified,
                Classify("{\"id\":\"123456\",\"supported_platf").Verdict);
        }

        [Test]
        public void TruncatedBody_RightAfterAppId_IsUnverified()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Unverified,
                Classify("{\"id\":\"123456\",").Verdict);
        }

        [Test]
        public void TruncatedInsidePlatformList_IsUnverified()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Unverified,
                Classify("{\"id\":\"123456\",\"supported_platforms\":[\"ANDROID\"", FacebookPlatform.iOS).Verdict);
        }

        [Test]
        public void TruncatedInsidePlatformList_DoesNotGreenTheListedPlatform()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Unverified,
                Classify("{\"id\":\"123456\",\"supported_platforms\":[\"ANDROID\"").Verdict);
        }

        [Test]
        public void NonListSupportedPlatforms_IsUnverified()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Unverified,
                Classify("{\"id\":\"123456\",\"supported_platforms\":\"ANDROID\"}").Verdict);
        }

        [Test]
        public void IphoneRegistersIos()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Registered,
                Classify("{\"id\":\"123456\",\"supported_platforms\":[\"IPHONE\"]}", FacebookPlatform.iOS).Verdict);
        }

        [Test]
        public void IpadRegistersIos()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Registered,
                Classify("{\"id\":\"123456\",\"supported_platforms\":[\"IPAD\"]}", FacebookPlatform.iOS).Verdict);
        }

        [Test]
        public void AndroidOnlyApp_DoesNotRegisterIos()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.NotRegistered,
                Classify("{\"id\":\"123456\",\"supported_platforms\":[\"ANDROID\"]}", FacebookPlatform.iOS).Verdict);
        }

        [Test]
        public void AndroidIsRegistered()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Registered,
                Classify("{\"id\":\"123456\",\"supported_platforms\":[\"ANDROID\"]}").Verdict);
        }

        [Test]
        public void PlatformMatchIsCaseInsensitive()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Registered,
                Classify("{\"id\":\"123456\",\"supported_platforms\":[\"android\"]}").Verdict);
            Assert.AreEqual(FacebookRegistrationVerdict.Registered,
                Classify("{\"id\":\"123456\",\"supported_platforms\":[\"iphone\"]}", FacebookPlatform.iOS).Verdict);
        }

        [Test]
        public void OtherPlatformFlag_TracksTheOppositePlatform()
        {
            FacebookRegistrationResult both =
                Classify("{\"id\":\"123456\",\"supported_platforms\":[\"ANDROID\",\"IPHONE\"]}");
            Assert.AreEqual(FacebookRegistrationVerdict.Registered, both.Verdict);
            Assert.IsTrue(both.OtherPlatformRegistered);

            FacebookRegistrationResult androidOnly =
                Classify("{\"id\":\"123456\",\"supported_platforms\":[\"ANDROID\"]}");
            Assert.AreEqual(FacebookRegistrationVerdict.Registered, androidOnly.Verdict);
            Assert.IsFalse(androidOnly.OtherPlatformRegistered);
        }

        [Test]
        public void PresentPlatformList_DoesNotNeedIdProof()
        {
            Assert.AreEqual(FacebookRegistrationVerdict.Registered,
                Classify("{\"supported_platforms\":[\"ANDROID\"]}").Verdict);
        }

        [Test]
        public void GraphErrorMessage_IsExtracted()
        {
            Assert.IsTrue(FacebookPlatformRegistration.TryGetGraphErrorMessage(
                "{\"error\":{\"message\":\"Application has been deleted\"}}", out string message));
            Assert.AreEqual("Application has been deleted", message);
        }

        [Test]
        public void GraphErrorMessage_AbsentOnCleanBody()
        {
            Assert.IsFalse(FacebookPlatformRegistration.TryGetGraphErrorMessage(
                "{\"id\":\"123456\"}", out _));
        }
    }
}
