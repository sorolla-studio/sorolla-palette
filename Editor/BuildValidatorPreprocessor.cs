using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public class BuildValidatorPreprocessor : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;

        public void OnPreprocessBuild(BuildReport buildReport)
        {
            Debug.Log("[Palette BuildValidator] Running pre-build validation...");

            var fixes = BuildValidator.RunSafeAutoFixes();
            foreach (string fix in fixes)
                Debug.Log($"[Palette BuildValidator] Auto-fix: {fix}");

            ReadinessReport readiness = Greenlight.GreenlightEvaluator.Evaluate(BuildValidator.RunAllChecks());
            IReadOnlyList<ReadinessRow> failing = readiness.FailingRows;

            if (failing.Count > 0)
            {
                foreach (ReadinessRow row in failing)
                foreach (ReadinessFinding finding in row.Findings)
                    if (finding.Outcome == ReadinessOutcome.Fail)
                        Debug.LogWarning($"[Palette BuildValidator] LAUNCH BLOCKER: {row.Check.Id}: {finding.Evidence}\n" +
                                         $"  Fix: {finding.Fix}");

                Debug.LogWarning(
                    $"[Palette BuildValidator] Launch readiness FAILED with {failing.Count} failing check(s). " +
                    "The build continues so it can reach stores and internal QA, but do NOT launch " +
                    "campaigns on it. Open Tools > Sorolla Palette SDK for details.");
            }

            bool releaseBuild = (buildReport.summary.options & BuildOptions.Development) == 0;

            var warnings = readiness.Rows
                .Where(r => r.Disposition == ReadinessDisposition.Evaluated)
                .Where(r => releaseBuild || !r.Check.ReleaseOnly)
                .SelectMany(r => r.Findings
                    .Where(f => f.Outcome == ReadinessOutcome.Warn)
                    .Select(f => $"{r.Check.Id}: {f.Evidence}"))
                .ToList();
            foreach (string warning in warnings)
                Debug.LogWarning($"[Palette BuildValidator] WARNING: {warning}");

            if (warnings.Count > 0)
                Debug.Log($"[Palette BuildValidator] Pre-build validation passed with {warnings.Count} warning(s)");
            else
                Debug.Log("[Palette BuildValidator] Pre-build validation passed");
        }
    }
}
