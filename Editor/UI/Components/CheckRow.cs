using UnityEngine.UIElements;

namespace Sorolla.Palette.Editor.UI
{
    static class CheckRow
    {
        internal static VisualElement Create(string label, ReadinessRow model)
        {
            string status = StatusFor(model);
            var row = new VisualElement();
            row.AddToClassList("sorolla-check-row");

            var head = new VisualElement();
            head.AddToClassList("sorolla-check-row-head");

            var icon = new Label(IconFor(status));
            icon.AddToClassList("sorolla-check-row-icon");
            icon.AddToClassList(ClassFor(status));
            head.Add(icon);

            var labelElement = new Label(label);
            labelElement.AddToClassList("sorolla-check-row-label");
            head.Add(labelElement);

            var statusElement = new Label(WordFor(status));
            statusElement.AddToClassList("sorolla-check-row-status");
            statusElement.AddToClassList(ClassFor(status));
            head.Add(statusElement);

            row.Add(head);

            bool several = model.Findings.Count > 1;
            foreach (ReadinessFinding finding in model.Findings)
            {
                string findingStatus = StatusFor(finding.Outcome, finding.Informational);
                if (!string.IsNullOrEmpty(finding.Evidence))
                    row.Add(SubLine(several
                        ? $"{WordFor(findingStatus)}: {finding.Evidence}"
                        : finding.Evidence));

                if (string.IsNullOrEmpty(finding.Fix) || finding.Fix == finding.Evidence) continue;
                Label actionLine = SubLine(finding.Outcome == ReadinessOutcome.Pass
                    ? $"Note: {finding.Fix}"
                    : $"Fix: {finding.Fix}");
                actionLine.AddToClassList("sorolla-check-row-fix");
                row.Add(actionLine);
            }

            return row;
        }

        static Label SubLine(string text)
        {
            var label = new Label(text);
            label.AddToClassList("sorolla-check-row-detail");
            return label;
        }

        static string StatusFor(ReadinessRow row) => row.Disposition switch
        {
            ReadinessDisposition.NotApplicable => "na",
            ReadinessDisposition.OptionalSkipped => "unchecked",
            _ => StatusFor(row.Outcome, row.Informational),
        };

        static string StatusFor(ReadinessOutcome outcome, bool informational) =>
            informational ? "info" : outcome switch
            {
                ReadinessOutcome.Pass => "pass",
                ReadinessOutcome.Fail => "fail",
                ReadinessOutcome.Warn => "warn",
                _ => "wait",
            };

        static string IconFor(string status) => status switch
        {
            "pass" => "✓",
            "fail" => "✕",
            "warn" => "⚠",
            "info" => "ℹ",
            "na" => "–",
            "unchecked" => "–",
            _ => "•",
        };

        static string WordFor(string status) => status switch
        {
            "pass" => "PASS",
            "fail" => "FAIL",
            "warn" => "WARN",
            "info" => "INFO",
            "na" => "N/A",
            "unchecked" => "NOT CHECKED",
            _ => "PENDING",
        };

        static string ClassFor(string status) => status switch
        {
            "pass" => "sorolla-check-pass",
            "warn" => "sorolla-check-warn",
            "fail" => "sorolla-check-fail",
            "info" => "sorolla-check-info",
            "na" => "sorolla-check-info",
            "unchecked" => "sorolla-check-info",
            _ => "sorolla-check-wait",
        };
    }
}
