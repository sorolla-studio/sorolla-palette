using System;
using System.Collections.Generic;
using System.Linq;
using Sorolla.Palette.Editor.Greenlight;
using Sorolla.Palette.Health;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sorolla.Palette.Editor.UI
{
    sealed class ReadinessSectionView
    {
        const string SectionTitle = "Launch Readiness";

        static readonly ReadinessGroup[] GroupOrder =
        {
            ReadinessGroup.GameAnalytics,
            ReadinessGroup.Facebook,
            ReadinessGroup.Firebase,
            ReadinessGroup.AppLovinMax,
            ReadinessGroup.Adjust,
            ReadinessGroup.BuildAndProject,
        };

        static readonly HashSet<string> VisibleWhenPassing = new HashSet<string>
        {
            ReadinessChecks.RequiredSdks.Id,
            ReadinessChecks.VersionMismatches.Id,
            ReadinessChecks.ModeConsistency.Id,
            ReadinessChecks.AndroidManifest.Id,
            ReadinessChecks.GradleConfig.Id,
            ReadinessChecks.DevelopmentBuild.Id,
            ReadinessChecks.GameAnalyticsSettings.Id,
            ReadinessChecks.GameAnalyticsCredentialProbe.Id,
            ReadinessChecks.FirebaseConfigAndroid.Id,
            ReadinessChecks.FirebaseConfigIos.Id,
            ReadinessChecks.AdjustSandboxMode.Id,
        };

        readonly Dictionary<string, bool> _groupExpanded = new Dictionary<string, bool>();

        readonly VisualElement _container;
        readonly VisualElement _headerActionsHost;
        readonly ConfigInputsView _configInputs;
        readonly VendorStatusProbe _vendorStatus;
        readonly Action _onRefresh;
        readonly Action _onModeSwitch;

        internal ReadinessSectionView(VisualElement container, VisualElement headerActionsHost,
            ConfigInputsView configInputs, VendorStatusProbe vendorStatus,
            Action onRefresh, Action onModeSwitch)
        {
            _container = container;
            _headerActionsHost = headerActionsHost;
            _configInputs = configInputs;
            _vendorStatus = vendorStatus;
            _onRefresh = onRefresh;
            _onModeSwitch = onModeSwitch;
        }

        internal void Refresh(ReadinessReport report, IReadOnlyList<string> autoFixLog)
        {
            _container.Clear();
            _container.Add(BuildHeader(report));

            RefreshHeaderActions(report);

            foreach (string fix in autoFixLog)
            {
                var fixLabel = new Label($"AUTO-FIXED: {fix}");
                fixLabel.AddToClassList("sorolla-type-small");
                _container.Add(fixLabel);
            }

            foreach (string error in report.IntegrityErrors)
                _container.Add(new HelpBox(
                    $"Readiness report incomplete: {error} Report this to Sorolla.",
                    HelpBoxMessageType.Error));

            bool anyOpen = false;
            foreach (GroupModel group in BuildGroups(report))
            {
                List<ReadinessRow> visibleRows = group.Rows.Where(RowVisible).ToList();
                if (visibleRows.Count == 0 && group.Inputs.Count == 0) continue;
                anyOpen = true;

                var rowElements = new List<VisualElement>();
                foreach (ReadinessRow row in visibleRows)
                    rowElements.Add(BuildRow(row, group.Id));
                rowElements.AddRange(group.Inputs);

                _container.Add(BuildGroupSection(group, visibleRows, rowElements));
            }

            if (!anyOpen)
            {
                var clear = new Label(report.Outcome == ReadinessOutcome.Pass
                    ? "Your setup is clean - everything the SDK can check before a build is green."
                    : "Your setup is clean - the remaining evidence comes from running the game.");
                clear.AddToClassList("sorolla-type-small");
                _container.Add(clear);
            }

            if (_configInputs.SerializedConfig != null)
                _container.Bind(_configInputs.SerializedConfig);
        }

        VisualElement BuildHeader(ReadinessReport report)
        {
            var header = new VisualElement();

            var titleRow = new VisualElement();
            titleRow.style.flexDirection = FlexDirection.Row;
            titleRow.style.alignItems = Align.Center;
            titleRow.style.marginBottom = 8;

            var titleLabel = new Label(SectionTitle);
            titleLabel.AddToClassList("sorolla-type-section");
            titleRow.Add(titleLabel);

            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            titleRow.Add(spacer);

            titleRow.Add(StatusBadge.Create(
                GreenlightEvaluator.VerdictLabel(report.Outcome, report.FailCount, report.WarnCount),
                GreenlightEvaluator.BadgeSeverity(report.Outcome)));
            header.Add(titleRow);

            var scope = new Label(ScopeLine(report.Context));
            scope.AddToClassList("sorolla-type-small");
            header.Add(scope);

            var counts = new Label($"{report.FailCount} fail · {report.WarnCount} warn · " +
                                   $"{report.WaitCount} pending · {report.PassCount} pass");
            counts.AddToClassList("sorolla-type-small");
            counts.style.marginBottom = 8;
            header.Add(counts);

            return header;
        }

        static string ScopeLine(ReadinessContext context)
        {
            switch (context?.Platform)
            {
                case ReadinessPlatform.Android:
                    return "Judging the Android build target. Switch platform in Build Settings to check iOS.";
                case ReadinessPlatform.iOS:
                    return "Judging the iOS build target. Switch platform in Build Settings to check Android.";
                default:
                    return $"Judging the {EditorUserBuildSettings.activeBuildTarget} build target. " +
                           "Switch platform in Build Settings to Android or iOS for the mobile checks.";
            }
        }

        void RefreshHeaderActions(ReadinessReport report)
        {
            if (_headerActionsHost == null) return;
            _headerActionsHost.Clear();

            VisualElement container = SorollaTheme.CreateSectionContainer();

            var actionsRow = new VisualElement();
            actionsRow.style.flexDirection = FlexDirection.Row;
            actionsRow.style.flexWrap = Wrap.Wrap;

            var refreshButton = new Button(_onRefresh) { text = "Refresh" };
            refreshButton.AddToClassList("sorolla-button-small");
            actionsRow.Add(refreshButton);

            var copyButton = new Button(() =>
                    EditorGUIUtility.systemCopyBuffer =
                        GreenlightReportExport.ToText(report))
                { text = "Copy Report" };
            copyButton.AddToClassList("sorolla-button-small");
            actionsRow.Add(copyButton);

            container.Add(actionsRow);
            _headerActionsHost.Add(container);
        }

        VisualElement BuildGroupSection(GroupModel group, List<ReadinessRow> visibleRows,
            List<VisualElement> rowElements)
        {
            string title = group.Title;
            string detail;
            string badgeText;
            StatusBadge.Severity badgeSeverity;
            string actionLabel = null;
            Action action = null;
            bool actionEnabled = true;

            ReadinessOutcome rowsWorst = WorstOfRows(visibleRows);
            if (group.Status != null)
            {
                VendorStatus own = group.Status;
                detail = own.Text;
                actionLabel = own.ActionLabel;
                action = own.Action;
                actionEnabled = own.ActionEnabled;
                if (own.Optional) title = $"{title} (optional)";

                (badgeText, badgeSeverity) = Escalate(own.State switch
                {
                    VendorStatus.Phase.Installing => ("INSTALLING", StatusBadge.Severity.Wait),
                    VendorStatus.Phase.NotInstalled => ("NOT INSTALLED", StatusBadge.Severity.Gated),
                    VendorStatus.Phase.Disabled => ("DISABLED", StatusBadge.Severity.Gated),
                    VendorStatus.Phase.Fail => BadgeFor(ReadinessOutcome.Fail),
                    VendorStatus.Phase.Warn => BadgeFor(ReadinessOutcome.Warn),
                    _ => BadgeFor(ReadinessOutcome.Pass),
                }, rowsWorst);
            }
            else
            {
                (badgeText, badgeSeverity) = BadgeFor(rowsWorst);
                int issues = visibleRows.Count(r => r.Outcome != ReadinessOutcome.Pass);
                detail = issues == 0 ? null : issues == 1 ? "Needs attention" : $"{issues} need attention";
            }

            bool attention = badgeSeverity != StatusBadge.Severity.Pass && badgeSeverity != StatusBadge.Severity.Gated;
            string persistKey = group.Id.ToString();
            bool expanded = _groupExpanded.TryGetValue(persistKey, out bool remembered) ? remembered : attention;

            var container = new VisualElement();
            container.style.marginBottom = 8;

            var headerRow = new VisualElement();
            headerRow.AddToClassList("sorolla-section-header");
            headerRow.AddToClassList("sorolla-section-header-foldable");

            var arrow = new Label(expanded ? "▾" : "▸");
            arrow.AddToClassList("sorolla-section-header-arrow");
            arrow.pickingMode = PickingMode.Position;
            headerRow.Add(arrow);

            var titleLabel = new Label(title.ToUpperInvariant());
            titleLabel.AddToClassList("sorolla-section-header-label");
            headerRow.Add(titleLabel);

            var rule = new VisualElement();
            rule.AddToClassList("sorolla-section-header-rule");
            headerRow.Add(rule);

            if (!string.IsNullOrEmpty(detail))
            {
                var detailLabel = new Label(detail);
                detailLabel.AddToClassList("sorolla-type-small");
                detailLabel.style.marginRight = 6;
                headerRow.Add(detailLabel);
            }

            if (!string.IsNullOrEmpty(actionLabel))
            {
                var button = new Button(() => action?.Invoke()) { text = actionLabel };
                button.AddToClassList("sorolla-button-small");
                button.style.marginRight = 6;
                button.SetEnabled(actionEnabled);
                button.RegisterCallback<ClickEvent>(e => e.StopPropagation());
                headerRow.Add(button);
            }

            headerRow.Add(StatusBadge.Create(badgeText, badgeSeverity));
            container.Add(headerRow);

            var rowsWrap = new VisualElement();
            rowsWrap.style.marginLeft = 20;
            rowsWrap.style.display = expanded ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (VisualElement row in rowElements)
                rowsWrap.Add(row);
            container.Add(rowsWrap);

            headerRow.RegisterCallback<ClickEvent>(_ =>
            {
                bool nowExpanded = rowsWrap.style.display == DisplayStyle.None;
                rowsWrap.style.display = nowExpanded ? DisplayStyle.Flex : DisplayStyle.None;
                arrow.text = nowExpanded ? "▾" : "▸";
                _groupExpanded[persistKey] = nowExpanded;
            });

            return container;
        }

        VisualElement BuildRow(ReadinessRow row, ReadinessGroup group)
        {
            var container = new VisualElement();

            bool isPass = row.Outcome == ReadinessOutcome.Pass;
            container.Add(CheckRow.Create(TrimGroupPrefix(row.Check.Label, group), row));

            if (row.Check.Id == ReadinessChecks.AdjustSandboxMode.Id)
                container.Add(ConfigInputsView.SandboxModeToggle());

            if (row.Check.Id == ReadinessChecks.ModeConsistency.Id && !isPass)
                container.Add(RowAction("Switch Mode", _onModeSwitch, enabled: !EditorApplication.isPlaying));

            return container;
        }

        static Button RowAction(string label, Action action, bool enabled = true)
        {
            var button = new Button(action) { text = label };
            button.AddToClassList("sorolla-button-small");
            button.AddToClassList("sorolla-check-row-action");
            button.SetEnabled(enabled);
            return button;
        }

        static bool RowVisible(ReadinessRow row) =>
            row.Outcome != ReadinessOutcome.Pass ||
            VisibleWhenPassing.Contains(row.Check.Id);

        static (string text, StatusBadge.Severity severity) Escalate(
            (string text, StatusBadge.Severity severity) vendor, ReadinessOutcome rowsWorst)
        {
            (string text, StatusBadge.Severity severity) rows = BadgeFor(rowsWorst);
            return Rank(rows.severity) > Rank(vendor.severity) ? rows : vendor;
        }

        static int Rank(StatusBadge.Severity severity) => severity switch
        {
            StatusBadge.Severity.Fail => 3,
            StatusBadge.Severity.Wait => 2,
            StatusBadge.Severity.Advisory => 1,
            _ => 0,
        };

        static (string text, StatusBadge.Severity severity) BadgeFor(ReadinessOutcome status) => status switch
        {
            ReadinessOutcome.Fail => ("ERROR", StatusBadge.Severity.Fail),
            ReadinessOutcome.Warn => ("WARN", StatusBadge.Severity.Advisory),
            ReadinessOutcome.Incomplete => ("INCOMPLETE", StatusBadge.Severity.Wait),
            _ => ("GREEN", StatusBadge.Severity.Pass),
        };

        static ReadinessOutcome WorstOfRows(IEnumerable<ReadinessRow> rows) =>
            ReadinessRow.WorstOf(rows.Select(r => r.Outcome));

        List<GroupModel> BuildGroups(ReadinessReport report)
        {
            var grouped = new Dictionary<ReadinessGroup, List<ReadinessRow>>();
            foreach (ReadinessRow row in report.Rows)
            {
                ReadinessGroup id = row.Check.Group;
                if (!grouped.TryGetValue(id, out List<ReadinessRow> list))
                    grouped[id] = list = new List<ReadinessRow>();
                list.Add(row);
            }

            var groups = new List<GroupModel>();
            foreach (ReadinessGroup id in GroupOrder)
            {
                if (!report.Rows.Any(r => r.Check.Group == id &&
                                          r.Disposition != ReadinessDisposition.NotApplicable))
                    continue;

                grouped.TryGetValue(id, out List<ReadinessRow> rows);
                groups.Add(new GroupModel
                {
                    Id = id,
                    Title = GroupTitle(id),
                    Rows = rows ?? new List<ReadinessRow>(),
                    Inputs = _configInputs.BuildFor(id),
                    Status = _vendorStatus.For(id),
                });
            }
            return groups;
        }

        static string TrimGroupPrefix(string label, ReadinessGroup group)
        {
            string prefix = group switch
            {
                ReadinessGroup.GameAnalytics => "GameAnalytics ",
                ReadinessGroup.Facebook => "Facebook ",
                ReadinessGroup.Firebase => "Firebase ",
                ReadinessGroup.AppLovinMax => "MAX ",
                ReadinessGroup.Adjust => "Adjust ",
                _ => null,
            };
            return !string.IsNullOrEmpty(prefix) && !string.IsNullOrEmpty(label) && label.StartsWith(prefix)
                ? label.Substring(prefix.Length)
                : label;
        }

        static string GroupTitle(ReadinessGroup group) => group switch
        {
            ReadinessGroup.GameAnalytics => "GameAnalytics",
            ReadinessGroup.Facebook => "Facebook",
            ReadinessGroup.Firebase => "Firebase",
            ReadinessGroup.AppLovinMax => "AppLovin MAX",
            ReadinessGroup.Adjust => "Adjust",
            ReadinessGroup.BuildAndProject => "Build & Project",
            _ => group.ToString(),
        };

        sealed class GroupModel
        {
            internal ReadinessGroup Id;
            internal string Title;
            internal List<ReadinessRow> Rows = new List<ReadinessRow>();
            internal List<VisualElement> Inputs = new List<VisualElement>();
            internal VendorStatus Status;
        }
    }
}
