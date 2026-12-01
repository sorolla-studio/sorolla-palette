using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor.Greenlight
{
    static class GreenlightReportExport
    {
        internal const string Schema = "sorolla.greenlight-report/1";

        internal readonly struct Fingerprint
        {
            public readonly string SdkVersion;
            public readonly string SdkCommit;
            public readonly string ApplicationId;
            public readonly string Platform;
            public readonly string Mode;
            public readonly string AppVersion;
            public readonly string GeneratedAtUtc;

            Fingerprint(string sdk, string sdkCommit, string appId, string platform, string mode, string appVersion,
                string generatedAtUtc)
            {
                SdkVersion = sdk; SdkCommit = sdkCommit; ApplicationId = appId; Platform = platform; Mode = mode;
                AppVersion = appVersion;
                GeneratedAtUtc = generatedAtUtc;
            }

            internal static Fingerprint Capture() =>
                new Fingerprint(
                    Palette.SdkVersion,
                    SdkProvenance.ResolveSdkCommit(),
                    Application.identifier,
                    PlatformName(EditorUserBuildSettings.activeBuildTarget),
                    ModeName(SorollaSettings.Mode),
                    Application.version,
                    DateTime.UtcNow.ToString("o"));

            static string PlatformName(BuildTarget target) => target switch
            {
                BuildTarget.Android => "Android",
                BuildTarget.iOS => "IPhonePlayer",
                _ => target.ToString(),
            };

            static string ModeName(SorollaMode mode) => mode switch
            {
                SorollaMode.Full => "full",
                SorollaMode.Prototype => "prototype",
                _ => "unknown",
            };
        }

        internal static string ToText(ReadinessReport report)
        {
            Fingerprint fingerprint = report?.Fingerprint ?? Fingerprint.Capture();
            var sb = new StringBuilder();
            sb.AppendLine($"Palette Greenlight Report ({Schema})");
            sb.AppendLine($"integration: {OutcomeLabel(report?.Outcome ?? ReadinessOutcome.Incomplete)}");
            sb.AppendLine($"sdk: {fingerprint.SdkVersion} (commit {fingerprint.SdkCommit}) | " +
                          $"app: {fingerprint.ApplicationId} {fingerprint.AppVersion} | " +
                          $"platform: {fingerprint.Platform} | mode: {fingerprint.Mode}");
            sb.AppendLine($"generated: {fingerprint.GeneratedAtUtc}");
            sb.AppendLine();

            foreach (ReadinessRow row in report?.Rows ?? Array.Empty<ReadinessRow>())
            {
                string outcomeLabel =
                    row.Disposition == ReadinessDisposition.NotApplicable ? "NotApplicable"
                    : row.Disposition == ReadinessDisposition.OptionalSkipped ? "OptionalSkipped"
                    : row.Informational ? "Skipped"
                    : OutcomeLabel(row.Outcome);
                sb.AppendLine($"[{outcomeLabel}] {row.Check.Id} " +
                              $"req={row.Requirement} disp={row.Disposition}");
                if (!string.IsNullOrEmpty(row.RequirementReason))
                    sb.AppendLine($"    reason: {row.RequirementReason}");

                foreach (ReadinessFinding finding in row.Findings)
                {
                    AppendBlock(sb, $"[{FindingLabel(finding)}] evidence", finding.Evidence);
                    if (finding.Fix != finding.Evidence)
                        AppendBlock(sb, finding.Outcome == ReadinessOutcome.Pass ? "note" : "fix", finding.Fix);
                }
            }

            foreach (string error in report?.IntegrityErrors ?? Array.Empty<string>())
                sb.AppendLine($"[INTEGRITY] {error}");

            return sb.ToString();
        }

        static string FindingLabel(ReadinessFinding finding) =>
            finding.Informational ? "Skipped" : OutcomeLabel(finding.Outcome);

        static void AppendBlock(StringBuilder sb, string label, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            string[] lines = text.Split('\n');
            sb.AppendLine($"    {label}: {lines[0].TrimEnd()}");
            for (var i = 1; i < lines.Length; i++)
                sb.AppendLine($"      {lines[i].Trim()}");
        }

        static string OutcomeLabel(ReadinessOutcome outcome) => outcome switch
        {
            ReadinessOutcome.Fail => "Fail",
            ReadinessOutcome.Incomplete => "Incomplete",
            ReadinessOutcome.Warn => "PassWithCaveats",
            ReadinessOutcome.Pass => "Pass",
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unhandled outcome."),
        };
    }
}
