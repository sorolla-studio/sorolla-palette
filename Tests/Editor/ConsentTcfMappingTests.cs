using NUnit.Framework;
using Sorolla.Palette.Adapters;

namespace Sorolla.Palette.Editor.Tests
{
    [TestFixture]
    public class ConsentTcfMappingTests
    {
        [TestCase(true,  true,  1,  "1111", ConsentStatus.Obtained)]
        [TestCase(true,  true,  1,  "0111", ConsentStatus.Denied)]
        [TestCase(true,  true,  1,  "",     ConsentStatus.Denied)]
        [TestCase(true,  true,  1,  null,   ConsentStatus.Denied)]
        [TestCase(true,  true,  0,  "0",    ConsentStatus.Denied)]
        [TestCase(true,  true,  0,  "1",    ConsentStatus.Obtained)]
        [TestCase(true,  false, 1,  null,   ConsentStatus.Required)]
        [TestCase(true,  false, 0,  null,   ConsentStatus.NotApplicable)]
        [TestCase(true,  false, -1, null,   ConsentStatus.Unknown)]
        [TestCase(false, false, -1, null,   ConsentStatus.Unknown)]
        [TestCase(false, true,  1,  "1",    ConsentStatus.Unknown)]
        public void FromTcfRecord(bool readable, bool tcStringPresent, int gdprApplies, string purposeConsents, ConsentStatus expected)
        {
            Assert.AreEqual(expected, ConsentCoordinator.FromTcfRecord(readable, tcStringPresent, gdprApplies, purposeConsents));
        }

        [TestCase(false, null,      true)]
        [TestCase(true,  "1111111", true)]
        [TestCase(true,  "1011001", true)]
        [TestCase(true,  "0111111", false)]
        [TestCase(true,  "1101111", false)]
        [TestCase(true,  "1110111", false)]
        [TestCase(true,  "1111110", false)]
        [TestCase(true,  "1111",    false)]
        [TestCase(true,  "",        false)]
        [TestCase(true,  null,      false)]
        public void GrantsAdPurposes(bool tcStringPresent, string purposeConsents, bool expected)
        {
            Assert.AreEqual(expected, ConsentCoordinator.GrantsAdPurposes(tcStringPresent, purposeConsents));
        }
    }
}
