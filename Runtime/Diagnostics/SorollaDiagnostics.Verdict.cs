using System.Collections.Generic;

namespace Sorolla.Palette
{
    internal enum SorollaVitalsVerdict
    {
        Failing,
        ActionNeeded,
        NotProven,
        Pass,
    }

    internal enum SorollaRowOwner
    {
        Studio,
        Sorolla,
    }

    internal readonly struct SorollaVitalsVerdictReport
    {
        public readonly SorollaVitalsVerdict Verdict;
        public readonly int Fail;
        public readonly int Warn;
        public readonly int Wait;
        public readonly int Pass;
        public readonly bool CoverageThin;

        public SorollaVitalsVerdictReport(
            SorollaVitalsVerdict verdict, int fail, int warn, int wait, int pass, bool coverageThin)
        {
            Verdict = verdict;
            Fail = fail;
            Warn = warn;
            Wait = wait;
            Pass = pass;
            CoverageThin = coverageThin;
        }

        public int NeedsAttention => Fail + Warn + Wait;
    }

    internal static partial class SorollaDiagnostics
    {
        internal static SorollaVitalsVerdictReport ComputeVerdict(List<SorollaDiagnosticRow> rows)
        {
            (int fail, int warn, int wait, int pass) = ComputeMenuHealthCounts(rows);
            SorollaQaState state = CaptureQaState();
            bool thin = IsCoverageThin(state, ProvedCoverageFacts(state));

            SorollaVitalsVerdict verdict =
                fail > 0 ? SorollaVitalsVerdict.Failing
                : warn + wait > 0 ? SorollaVitalsVerdict.ActionNeeded
                : thin ? SorollaVitalsVerdict.NotProven
                : SorollaVitalsVerdict.Pass;

            return new SorollaVitalsVerdictReport(verdict, fail, warn, wait, pass, thin);
        }

        internal static string VerdictWord(in SorollaVitalsVerdictReport report) => report.Verdict switch
        {
            SorollaVitalsVerdict.Failing => "FAILING",
            SorollaVitalsVerdict.ActionNeeded => $"{report.Warn + report.Wait} ISSUES",
            SorollaVitalsVerdict.NotProven => "NOT PROVEN",
            _ => "HEALTHY",
        };

        internal static string VerdictMeaning(in SorollaVitalsVerdictReport report) => report.Verdict switch
        {
            SorollaVitalsVerdict.Failing => "Something is broken in this build - fix the rows below.",
            SorollaVitalsVerdict.ActionNeeded => "This build is not clean yet - work the rows below.",
            SorollaVitalsVerdict.NotProven =>
                "No SDK issues found, but this build still has untested paths. Complete TEST YOUR GAME below.",
            _ => "SDK checks pass and the required paths were exercised on this build.",
        };

        internal static string VerdictToken(SorollaVitalsVerdict verdict) => verdict switch
        {
            SorollaVitalsVerdict.Failing => "failing",
            SorollaVitalsVerdict.ActionNeeded => "action_needed",
            SorollaVitalsVerdict.NotProven => "not_proven",
            _ => "pass",
        };

        internal static int ComputeFactsFingerprint(List<SorollaDiagnosticRow> rows)
        {
            unchecked
            {
                int hash = 17;
                foreach (SorollaDiagnosticRow row in rows)
                    if (DrivesHealth(row))
                        hash = hash * 31 + (row.Group, row.Name, row.Severity, row.Detail,
                            row.Why, row.Signal, row.Fix).GetHashCode();
                foreach (SorollaMenuMatrixRow row in BuildCoverageMatrixRows())
                    hash = hash * 31 + (row.Name, row.Exercised, row.Cell, row.Hint,
                        row.Action, row.ActionLabel).GetHashCode();
                return hash * 31 + QaBridgeServer.IsArmed.GetHashCode();
            }
        }

        internal static string CurrentVerdictToken()
        {
            var rows = new List<SorollaDiagnosticRow>(64);
            BuildRows(rows);
            return VerdictToken(ComputeVerdict(rows).Verdict);
        }

        internal static SorollaRowOwner OwnerOf(in SorollaDiagnosticRow row)
        {
            if (row.Group == "Boot")
                return row.Name == "Palette mode" || row.Name == "Network reachability"
                    ? SorollaRowOwner.Studio
                    : SorollaRowOwner.Sorolla;

            if (row.Group == "Red flags")
                return row.HasStructuredDiagnosis ? SorollaRowOwner.Studio : SorollaRowOwner.Sorolla;

            switch (row.Group)
            {
                case "Config":
                case "SDKs":
                case "Firebase":
                case "Consent":
                case "Identity":
                case "Activity":
                case "Ads":
                    return SorollaRowOwner.Studio;
                default:
                    return SorollaRowOwner.Sorolla;
            }
        }
    }
}
