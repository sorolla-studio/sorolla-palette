using System;
using System.Collections.Generic;
using System.Linq;

namespace Sorolla.Palette.Editor
{
    internal static class ReadinessEvaluator
    {
        internal static ReadinessReport Evaluate(
            ReadinessContext context,
            IReadOnlyList<BuildValidator.ValidationResult> observations)
        {
            var errors = new List<string>();
            var rows = new List<ReadinessRow>(ReadinessChecks.All.Count);
            if (context == null)
            {
                errors.Add("Readiness context is unavailable.");
                context = new ReadinessContext { ModulesResolved = false };
            }
            if (!context.ModulesResolved)
                errors.Add("Installed package state could not be read from Packages/manifest.json.");

            var byCheck = (observations ?? Array.Empty<BuildValidator.ValidationResult>())
                .Where(r => r?.Check != null)
                .GroupBy(r => r.Check)
                .ToDictionary(g => g.Key, g => g.ToList());

            foreach (ReadinessCheck check in ReadinessChecks.All)
            {
                ReadinessRequirementDecision decision = check.Requirement(context);
                byCheck.TryGetValue(check, out List<BuildValidator.ValidationResult> matches);
                bool nothingObserved = matches == null || matches.Count == 0;
                var row = new ReadinessRow
                {
                    Check = check,
                    Requirement = decision.Value,
                    RequirementReason = decision.Reason,
                };

                switch (decision.Value)
                {
                    case ReadinessRequirement.NotApplicable:
                        row.Disposition = ReadinessDisposition.NotApplicable;
                        break;
                    case ReadinessRequirement.Optional when nothingObserved:
                        row.Disposition = ReadinessDisposition.OptionalSkipped;
                        break;
                    case ReadinessRequirement.Required when nothingObserved:
                        row.Disposition = ReadinessDisposition.Omitted;
                        row.Findings = new[] { NoObservation(check) };
                        break;
                    default:
                        row.Disposition = ReadinessDisposition.Evaluated;
                        row.Findings = nothingObserved
                            ? new[] { NoObservation(check) }
                            : matches.Select(m => ToFinding(m, decision.Value)).ToArray();
                        break;
                }
                rows.Add(row);
            }

            foreach (BuildValidator.ValidationResult result in observations ?? Array.Empty<BuildValidator.ValidationResult>())
                if (result?.Check != null && !ReadinessChecks.All.Contains(result.Check))
                    errors.Add($"Unknown readiness check '{result.Check.Id}'.");

            return new ReadinessReport
            {
                Rows = rows,
                IntegrityErrors = errors,
                Outcome = Aggregate(rows, errors.Count > 0),
                Context = context,
                Fingerprint = Greenlight.GreenlightReportExport.Fingerprint.Capture(),
            };
        }

        internal const string NoResultAction =
            "Click Refresh once. If the row still has no result, use Copy Report and send it to Sorolla.";

        static ReadinessFinding NoObservation(ReadinessCheck check) => new ReadinessFinding(
            ReadinessOutcome.Incomplete,
            $"No result was produced for the {check.Label} check, so nothing was verified here.",
            NoResultAction,
            informational: false);

        static ReadinessFinding ToFinding(
            BuildValidator.ValidationResult result, ReadinessRequirement requirement)
        {
            ReadinessOutcome outcome = ToOutcome(result.Status, requirement);
            string fix = string.IsNullOrEmpty(result.Fix) &&
                         result.Status == BuildValidator.ValidationStatus.Skipped &&
                         outcome == ReadinessOutcome.Incomplete
                ? result.Message
                : result.Fix;
            return new ReadinessFinding(outcome, result.Message, fix,
                informational: result.Status == BuildValidator.ValidationStatus.Skipped &&
                               outcome == ReadinessOutcome.Pass);
        }

        static ReadinessOutcome ToOutcome(
            BuildValidator.ValidationStatus status, ReadinessRequirement requirement)
        {
            if (requirement == ReadinessRequirement.Unknown)
                return status == BuildValidator.ValidationStatus.Error
                    ? ReadinessOutcome.Fail
                    : ReadinessOutcome.Incomplete;

            if (status == BuildValidator.ValidationStatus.Skipped)
                return requirement == ReadinessRequirement.Required
                    ? ReadinessOutcome.Incomplete
                    : ReadinessOutcome.Pass;

            return status switch
            {
                BuildValidator.ValidationStatus.Error => ReadinessOutcome.Fail,
                BuildValidator.ValidationStatus.Warning => ReadinessOutcome.Warn,
                BuildValidator.ValidationStatus.Unverifiable => ReadinessOutcome.Incomplete,
                BuildValidator.ValidationStatus.Valid => ReadinessOutcome.Pass,
                _ => ReadinessOutcome.Incomplete,
            };
        }

        static ReadinessOutcome Aggregate(IReadOnlyList<ReadinessRow> rows, bool integrityError)
        {
            var considered = rows.Where(r =>
                r.Disposition != ReadinessDisposition.NotApplicable &&
                r.Disposition != ReadinessDisposition.OptionalSkipped).ToList();
            ReadinessOutcome worst = ReadinessRow.WorstOf(considered.Select(r => r.Outcome));
            if (worst == ReadinessOutcome.Fail)
                return ReadinessOutcome.Fail;
            return integrityError || worst == ReadinessOutcome.Incomplete || considered.Count == 0
                ? ReadinessOutcome.Incomplete
                : worst;
        }
    }
}
