using NUnit.Framework;
using UnityEditor.PackageManager;

namespace Sorolla.Palette.Editor.Tests
{
    public class GreenlightCliSettleTests
    {
        const double Deadline = 100;

        [Test]
        public void PendingProbe_BeforeDeadline_KeepsWaiting()
        {
            Assert.IsTrue(GreenlightCli.ShouldKeepWaiting(true, now: 10, deadline: Deadline));
        }

        [Test]
        public void SettledProbe_BeforeDeadline_Writes()
        {
            Assert.IsFalse(GreenlightCli.ShouldKeepWaiting(false, now: 10, deadline: Deadline));
        }

        [Test]
        public void PendingProbe_PastDeadline_Writes()
        {
            Assert.IsFalse(GreenlightCli.ShouldKeepWaiting(true, now: Deadline, deadline: Deadline));
            Assert.IsFalse(GreenlightCli.ShouldKeepWaiting(true, now: 101, deadline: Deadline));
        }
    }

    public class SdkVersionConsistencyTests
    {
        [Test]
        public void SdkVersionConstant_MatchesPackageManifest()
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(Palette).Assembly);

            Assert.NotNull(package, "Could not resolve the package that owns Sorolla.Runtime.");
            Assert.AreEqual(package.version, Palette.SdkVersion,
                "Palette.SdkVersion and package.json disagree - bump both in the release commit.");
        }
    }
}
