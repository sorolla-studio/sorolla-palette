using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sorolla.Palette.Editor.Greenlight;
using Sorolla.Palette.Health;

namespace Sorolla.Palette.Editor.Tests
{
    public class ReadinessEvaluatorTests
    {
        static ReadinessContext Context(
            EvalMode mode = EvalMode.Full,
            ReadinessPlatform platform = ReadinessPlatform.Android,
            SdkModule modules = SdkModule.GameAnalytics | SdkModule.Facebook | SdkModule.Firebase |
                                SdkModule.AppLovinMax | SdkModule.Adjust) =>
            new ReadinessContext
            {
                Mode = mode,
                Platform = platform,
                InstalledModules = modules,
                ModulesResolved = true,
            };

        static BuildValidator.ValidationResult Result(
            ReadinessCheck check,
            BuildValidator.ValidationStatus status = BuildValidator.ValidationStatus.Valid,
            string message = "evidence",
            string fix = "fix") =>
            new BuildValidator.ValidationResult(status, message, fix, check);

        [Test]
        public void Catalog_HasTwentyFourUniqueStableIds()
        {
            Assert.AreEqual(24, ReadinessChecks.All.Count);
            Assert.AreEqual(24, ReadinessChecks.All.Select(check => check.Id).Distinct().Count());
        }

        [Test]
        public void RequiredMissingEvidence_IsIncomplete_AndStatesTheResidueWithAnAction()
        {
            ReadinessReport report = ReadinessEvaluator.Evaluate(Context(), new List<BuildValidator.ValidationResult>());
            ReadinessRow row = report.Rows.Single(r => r.Check == ReadinessChecks.RequiredSdks);

            Assert.AreEqual(ReadinessDisposition.Omitted, row.Disposition);
            Assert.AreEqual(ReadinessOutcome.Incomplete, report.Outcome);
            Assert.AreEqual(1, row.Findings.Count);
            StringAssert.Contains("No result was produced", row.Findings[0].Evidence);
            StringAssert.Contains("Copy Report", row.Findings[0].Fix);
        }

        [Test]
        public void SkippedOnARequiredRow_IsIncomplete_NotAPass()
        {
            ReadinessReport report = ReadinessEvaluator.Evaluate(Context(), new List<BuildValidator.ValidationResult>
            {
                Result(ReadinessChecks.RequiredSdks, BuildValidator.ValidationStatus.Skipped,
                    "Select Android or iOS to check this", fix: null),
            });
            ReadinessRow row = report.Rows.Single(r => r.Check == ReadinessChecks.RequiredSdks);

            Assert.AreEqual(ReadinessRequirement.Required, row.Requirement);
            Assert.AreEqual(ReadinessOutcome.Incomplete, row.Outcome);
            Assert.IsFalse(row.Informational);
            Assert.AreEqual(0, report.PassCount, "a skipped required check must not count toward green");
            Assert.AreEqual(ReadinessOutcome.Incomplete, report.Outcome);
            Assert.AreEqual("Select Android or iOS to check this", row.Findings[0].Fix);
            StringAssert.DoesNotContain("Sorolla", row.Findings[0].Fix);
        }

        [Test]
        public void RowsThatNeverVoted_AreLabelledByDisposition_NotAsPass()
        {
            ReadinessReport report = ReadinessEvaluator.Evaluate(
                Context(platform: ReadinessPlatform.Android),
                new List<BuildValidator.ValidationResult> { Result(ReadinessChecks.RequiredSdks) });

            ReadinessRow optionalSkipped =
                report.Rows.Single(r => r.Check == ReadinessChecks.GameAnalyticsResourceWhitelist);
            Assert.AreEqual(ReadinessDisposition.OptionalSkipped, optionalSkipped.Disposition);

            string text = GreenlightReportExport.ToText(report);
            StringAssert.Contains("[NotApplicable] build.firebase_config_ios", text);
            StringAssert.Contains("[OptionalSkipped] build.gameanalytics_resource_whitelist", text);
        }

        [Test]
        public void SkippedOnAnOptionalRow_StaysInformational_AndCountsAsPass()
        {
            ReadinessReport report = ReadinessEvaluator.Evaluate(Context(), new List<BuildValidator.ValidationResult>
            {
                Result(ReadinessChecks.VersionMismatches, BuildValidator.ValidationStatus.Skipped),
            });
            ReadinessRow row = report.Rows.Single(r => r.Check == ReadinessChecks.VersionMismatches);

            Assert.AreEqual(ReadinessOutcome.Pass, row.Outcome);
            Assert.IsTrue(row.Informational);
            Assert.AreEqual(1, report.PassCount);
        }

        [Test]
        public void ObservationOnANotApplicableRow_IsDiscarded_AndCannotFail()
        {
            ReadinessReport report = ReadinessEvaluator.Evaluate(
                Context(platform: ReadinessPlatform.Android),
                new List<BuildValidator.ValidationResult>
                {
                    Result(ReadinessChecks.RequiredSdks),
                    Result(ReadinessChecks.FirebaseConfigIos, BuildValidator.ValidationStatus.Error),
                });
            ReadinessRow row = report.Rows.Single(r => r.Check == ReadinessChecks.FirebaseConfigIos);

            Assert.AreEqual(ReadinessDisposition.NotApplicable, row.Disposition);
            Assert.IsEmpty(row.Findings);
            Assert.IsEmpty(report.FailingRows);
            Assert.AreEqual(0, report.FailCount);
        }

        [Test]
        public void ThrownCheckReportedUnverifiable_IsIncompleteAndNonFailing()
        {
            ReadinessReport report = ReadinessEvaluator.Evaluate(Context(), new List<BuildValidator.ValidationResult>
            {
                Result(ReadinessChecks.RequiredSdks, BuildValidator.ValidationStatus.Unverifiable,
                    "The Required SDKs check failed to run: boom"),
            });
            ReadinessRow row = report.Rows.Single(r => r.Check == ReadinessChecks.RequiredSdks);

            Assert.AreEqual(ReadinessOutcome.Incomplete, row.Outcome);
            Assert.IsEmpty(report.FailingRows);
            StringAssert.Contains("Required SDKs", row.Findings[0].Evidence);
        }

        [Test]
        public void FailureOutranksIncompleteAndWarning()
        {
            var results = new List<BuildValidator.ValidationResult>
            {
                Result(ReadinessChecks.RequiredSdks, BuildValidator.ValidationStatus.Error),
                Result(ReadinessChecks.VersionMismatches, BuildValidator.ValidationStatus.Warning),
            };

            Assert.AreEqual(ReadinessOutcome.Fail, ReadinessEvaluator.Evaluate(Context(), results).Outcome);
        }

        [Test]
        public void SeveralFindingsForOneCheck_AllSurviveWithTheirOwnFix()
        {
            var results = new List<BuildValidator.ValidationResult>
            {
                Result(ReadinessChecks.RequiredSdks),
                Result(ReadinessChecks.MaxSettings, BuildValidator.ValidationStatus.Error,
                    "AdMob app id is empty", "paste the AdMob id"),
                Result(ReadinessChecks.MaxSettings, BuildValidator.ValidationStatus.Warning,
                    "no purchase event token", "add the purchase token"),
            };

            ReadinessReport report = ReadinessEvaluator.Evaluate(Context(), results);
            ReadinessRow row = report.Rows.Single(r => r.Check == ReadinessChecks.MaxSettings);

            Assert.AreEqual(ReadinessOutcome.Fail, row.Outcome);
            Assert.AreEqual(2, row.Findings.Count);
            Assert.AreEqual("AdMob app id is empty", row.Findings[0].Evidence);
            Assert.AreEqual("paste the AdMob id", row.Findings[0].Fix);
            Assert.AreEqual("no purchase event token", row.Findings[1].Evidence);
            Assert.AreEqual("add the purchase token", row.Findings[1].Fix);

            string text = GreenlightReportExport.ToText(report);
            StringAssert.Contains("paste the AdMob id", text);
            StringAssert.Contains("add the purchase token", text);
        }

        [Test]
        public void MultiLineEvidence_IsNotTruncatedToItsFirstLine()
        {
            ReadinessReport report = ReadinessEvaluator.Evaluate(Context(), new List<BuildValidator.ValidationResult>
            {
                Result(ReadinessChecks.RequiredSdks, BuildValidator.ValidationStatus.Error,
                    "headline\n  second line with the actual detail"),
            });
            ReadinessRow row = report.Rows.Single(r => r.Check == ReadinessChecks.RequiredSdks);

            StringAssert.Contains("second line with the actual detail", row.Findings[0].Evidence);
            StringAssert.Contains("second line with the actual detail", GreenlightReportExport.ToText(report));
        }

        [Test]
        public void OptionalAbsentCapability_IsNotApplicable()
        {
            ReadinessReport report = ReadinessEvaluator.Evaluate(
                Context(EvalMode.Prototype, modules: SdkModule.GameAnalytics | SdkModule.Facebook),
                new List<BuildValidator.ValidationResult> { Result(ReadinessChecks.RequiredSdks) });

            Assert.AreEqual(
                ReadinessDisposition.NotApplicable,
                report.Rows.Single(r => r.Check == ReadinessChecks.AdjustSettings).Disposition);
        }

        [Test]
        public void GameAnalyticsResourceWhitelist_RemainsAdvisoryInPrototype()
        {
            ReadinessReport report = ReadinessEvaluator.Evaluate(
                Context(EvalMode.Prototype, modules: SdkModule.GameAnalytics | SdkModule.Facebook),
                new List<BuildValidator.ValidationResult>
                {
                    Result(ReadinessChecks.RequiredSdks),
                    Result(ReadinessChecks.GameAnalyticsResourceWhitelist, BuildValidator.ValidationStatus.Skipped),
                });

            ReadinessRow row = report.Rows.Single(r => r.Check == ReadinessChecks.GameAnalyticsResourceWhitelist);
            Assert.AreEqual(ReadinessRequirement.Optional, row.Requirement);
            Assert.AreEqual(ReadinessDisposition.Evaluated, row.Disposition);
            Assert.IsTrue(row.Informational);
        }

        [Test]
        public void CoreCapability_InPrototype_StatesItIsRequiredInBothModes()
        {
            ReadinessReport report = ReadinessEvaluator.Evaluate(
                Context(EvalMode.Prototype, modules: SdkModule.GameAnalytics | SdkModule.Facebook),
                new List<BuildValidator.ValidationResult> { Result(ReadinessChecks.GameAnalyticsSettings) });

            ReadinessRow row = report.Rows.Single(r => r.Check == ReadinessChecks.GameAnalyticsSettings);

            Assert.AreEqual(ReadinessRequirement.Required, row.Requirement);
            Assert.AreEqual("required in both modes", row.RequirementReason);
        }

        [Test]
        public void CoreCapability_InFullMode_KeepsFullModeWording()
        {
            ReadinessReport report = ReadinessEvaluator.Evaluate(
                Context(),
                new List<BuildValidator.ValidationResult> { Result(ReadinessChecks.GameAnalyticsSettings) });

            ReadinessRow row = report.Rows.Single(r => r.Check == ReadinessChecks.GameAnalyticsSettings);

            Assert.AreEqual(ReadinessRequirement.Required, row.Requirement);
            Assert.AreEqual("included and required in Full mode", row.RequirementReason);
        }

        [Test]
        public void Export_PreservesSchemaAndStableIds()
        {
            ReadinessReport report = ReadinessEvaluator.Evaluate(
                Context(),
                new List<BuildValidator.ValidationResult> { Result(ReadinessChecks.RequiredSdks) });

            string text = GreenlightReportExport.ToText(report);

            StringAssert.Contains("sorolla.greenlight-report/1", text);
            StringAssert.Contains("build.required_sdks", text);
            StringAssert.Contains("[NotApplicable] build.firebase_config_ios", text);
        }
    }
}
