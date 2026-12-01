using NUnit.Framework;

namespace Sorolla.Palette.Editor.Tests
{
    [TestFixture]
    public class ProbeCacheStalenessTests
    {
        [Test]
        public void Facebook_SameConfiguration_DoesNotStartASecondProbe()
        {
            Assert.AreNotEqual(FacebookPlatformValidator.NoProbeNeeded,
                FacebookPlatformValidator.BeginProbe("fb-same", "token", "Android"));
            Assert.AreEqual(FacebookPlatformValidator.NoProbeNeeded,
                FacebookPlatformValidator.BeginProbe("fb-same", "token", "Android"),
                "A probe is already in flight for this exact configuration.");
        }

        [Test]
        public void Facebook_AppIdChangedMidFlight_ProbesTheNewOneAndDropsTheOldAnswer()
        {
            int first = FacebookPlatformValidator.BeginProbe("fb-old", "token", "Android");
            int second = FacebookPlatformValidator.BeginProbe("fb-new", "token", "Android");

            Assert.AreNotEqual(FacebookPlatformValidator.NoProbeNeeded, second,
                "A configuration change mid-flight must start its own probe.");
            Assert.AreEqual("fb-new", FacebookPlatformValidator.Current.AppId);

            FacebookPlatformValidator.Settle(first, Probe(
                FacebookPlatformValidator.ProbeState.PlatformMissing, "fb-old", "Android", "stale detail"));

            Assert.AreEqual(FacebookPlatformValidator.ProbeState.Pending,
                FacebookPlatformValidator.Current.State, "The stale answer must not be published.");
            Assert.AreEqual("fb-new", FacebookPlatformValidator.Current.AppId);

            FacebookPlatformValidator.Settle(second, Probe(
                FacebookPlatformValidator.ProbeState.Verified, "fb-new", "Android", "fresh detail"));

            Assert.AreEqual(FacebookPlatformValidator.ProbeState.Verified,
                FacebookPlatformValidator.Current.State);
            Assert.AreEqual("fresh detail", FacebookPlatformValidator.Current.Detail);
        }

        [Test]
        public void Facebook_ConfigurationFlippedBackMidFlight_StillOnlyPublishesTheNewestRequest()
        {
            int firstA = FacebookPlatformValidator.BeginProbe("fb-flip", "token", "Android");
            FacebookPlatformValidator.BeginProbe("fb-flip", "other-token", "Android");
            int secondA = FacebookPlatformValidator.BeginProbe("fb-flip", "token", "Android");

            Assert.AreNotEqual(firstA, secondA, "Returning to an earlier configuration is a NEW request.");

            FacebookPlatformValidator.Settle(firstA, Probe(
                FacebookPlatformValidator.ProbeState.CredentialInvalid, "fb-flip", "Android", "first answer"));

            Assert.AreEqual(FacebookPlatformValidator.ProbeState.Pending,
                FacebookPlatformValidator.Current.State,
                "The first request's answer is stale even though its configuration is current again.");

            FacebookPlatformValidator.Settle(secondA, Probe(
                FacebookPlatformValidator.ProbeState.Verified, "fb-flip", "Android", "newest answer"));

            Assert.AreEqual("newest answer", FacebookPlatformValidator.Current.Detail);
        }

        [Test]
        public void Facebook_BuildTargetChangedMidFlight_ProbesAgain()
        {
            int android = FacebookPlatformValidator.BeginProbe("fb-target", "token", "Android");
            int ios = FacebookPlatformValidator.BeginProbe("fb-target", "token", "iOS");

            Assert.AreNotEqual(FacebookPlatformValidator.NoProbeNeeded, ios);
            Assert.AreEqual("iOS", FacebookPlatformValidator.Current.PlatformName);

            FacebookPlatformValidator.Settle(android, Probe(
                FacebookPlatformValidator.ProbeState.Verified, "fb-target", "Android", "android detail"));

            Assert.AreEqual(FacebookPlatformValidator.ProbeState.Pending,
                FacebookPlatformValidator.Current.State);
        }

        [Test]
        public void GameAnalytics_SameCredentials_DoNotStartASecondProbe()
        {
            Assert.AreNotEqual(GameAnalyticsCredentialValidator.NoProbeNeeded,
                GameAnalyticsCredentialValidator.BeginProbe("ga-same", "secret"));
            Assert.AreEqual(GameAnalyticsCredentialValidator.NoProbeNeeded,
                GameAnalyticsCredentialValidator.BeginProbe("ga-same", "secret"));
        }

        [Test]
        public void GameAnalytics_SecretKeyChangedMidFlight_ProbesTheNewPairAndDropsTheOldAnswer()
        {
            int rejected = GameAnalyticsCredentialValidator.BeginProbe("ga-fix", "wrong-secret");
            int corrected = GameAnalyticsCredentialValidator.BeginProbe("ga-fix", "right-secret");

            Assert.AreNotEqual(GameAnalyticsCredentialValidator.NoProbeNeeded, corrected);

            GameAnalyticsCredentialValidator.Settle(rejected, GaProbe(
                GameAnalyticsCredentialValidator.ProbeState.CredentialInvalid, "ga-fix", "rejected"));

            Assert.AreEqual(GameAnalyticsCredentialValidator.ProbeState.Pending,
                GameAnalyticsCredentialValidator.Current.State);

            GameAnalyticsCredentialValidator.Settle(corrected, GaProbe(
                GameAnalyticsCredentialValidator.ProbeState.CredentialsValid, "ga-fix", "live pair"));

            Assert.AreEqual(GameAnalyticsCredentialValidator.ProbeState.CredentialsValid,
                GameAnalyticsCredentialValidator.Current.State);
        }

        [Test]
        public void GameAnalytics_CredentialsFlippedBackMidFlight_StillOnlyPublishesTheNewestRequest()
        {
            int firstA = GameAnalyticsCredentialValidator.BeginProbe("ga-flip", "secret");
            GameAnalyticsCredentialValidator.BeginProbe("ga-flip", "typo");
            int secondA = GameAnalyticsCredentialValidator.BeginProbe("ga-flip", "secret");

            Assert.AreNotEqual(firstA, secondA);

            GameAnalyticsCredentialValidator.Settle(firstA, GaProbe(
                GameAnalyticsCredentialValidator.ProbeState.Unreachable, "ga-flip", "first answer"));

            Assert.AreEqual(GameAnalyticsCredentialValidator.ProbeState.Pending,
                GameAnalyticsCredentialValidator.Current.State);

            GameAnalyticsCredentialValidator.Settle(secondA, GaProbe(
                GameAnalyticsCredentialValidator.ProbeState.CredentialsValid, "ga-flip", "newest answer"));

            Assert.AreEqual("newest answer", GameAnalyticsCredentialValidator.Current.Detail);
        }

        static FacebookPlatformValidator.ProbeResult Probe(
            FacebookPlatformValidator.ProbeState state, string appId, string platform, string detail) =>
            new FacebookPlatformValidator.ProbeResult(state, appId, platform, detail, 0);

        static GameAnalyticsCredentialValidator.ProbeResult GaProbe(
            GameAnalyticsCredentialValidator.ProbeState state, string gameKey, string detail) =>
            new GameAnalyticsCredentialValidator.ProbeResult(state, gameKey, detail, 0);
    }
}
