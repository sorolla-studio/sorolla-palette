using System.Collections.Generic;
using Sorolla.Palette.Health;
using UnityEngine;

namespace Sorolla.Palette
{
    internal static partial class SorollaDiagnostics
    {
        internal static string BuildMenuContextLine()
        {
            SorollaConfig config = LoadConfig();
            Snapshot snapshot = CaptureSnapshot();
            string mode = ModeShortLabel(config, snapshot);
            string build = Debug.isDebugBuild ? "Dev" : "Release";
            return $"SDK {Palette.SdkVersion} · {mode} · {Application.platform} · {build} · {Application.identifier}";
        }

        internal static string BuildMenuCoverageLine(out bool thin)
        {
            SorollaQaState state = CaptureQaState();
            CapabilityState ads = SorollaRuntimeCapabilities.Max(state.Mode == "full");

            int events = 0;
            if (state.Events != null)
            {
                foreach (SorollaQaEvent evt in state.Events)
                    events += evt.Count;
            }

            SorollaCoverageFact proved = ProvedCoverageFacts(state);
            bool adsShown = (proved & (SorollaCoverageFact.Interstitial | SorollaCoverageFact.Rewarded
                | SorollaCoverageFact.AdRevenue)) != 0;

            thin = IsCoverageThin(state, proved);

            string line = $"{events} events recorded";
            if (!ads.Included) return line;

            string consent = MenuConsentCell(state);
            return $"consent {consent} · {line} · ads {(adsShown ? "shown" : "not shown")}";
        }

        internal static SorollaCoverageFact ProvedCoverageFacts() => ProvedCoverageFacts(CaptureQaState());

        internal static SorollaCoverageFact ProvedCoverageFacts(SorollaQaState state) =>
            SorollaCoverageLedger.Merge(SessionCoverageFacts(CaptureSnapshot(), state));

        internal static bool IsCoverageThin(SorollaQaState state, SorollaCoverageFact proved) =>
            IsCoverageThin(CaptureCoverageInputs(state, proved));

        internal static bool IsCoverageThin(in SorollaCoverageInputs inputs)
        {
            foreach (SorollaMenuMatrixRow row in BuildCoverageRows(inputs))
                if (!row.Exercised)
                    return true;
            return false;
        }

        static string MenuConsentCell(SorollaQaState state)
        {
            string geo = state.ConsentGeography switch
            {
                "gdpr" => "EU",
                "non_gdpr" => "non-EU",
                _ => "region unknown",
            };
            string status = state.ConsentStatus switch
            {
                "Obtained" => "accept",
                "Denied" => "deny",
                "NotApplicable" => "n/a",
                "Required" => "required",
                _ => "unresolved",
            };
            string att = state.Att switch
            {
                "authorized" => "ATT allow",
                "denied" => "ATT deny",
                "restricted" => "ATT restricted",
                "not_determined" => "ATT pending",
                _ => "ATT n/a",
            };

            return $"{geo} {status} + {att}";
        }

        internal static (int fail, int warn, int wait, int pass) ComputeMenuHealthCounts(List<SorollaDiagnosticRow> rows)
        {
            int fail = 0, warn = 0, wait = 0, pass = 0;
            foreach (SorollaDiagnosticRow row in rows)
            {
                if (!DrivesHealth(row)) continue;
                switch (row.Severity)
                {
                    case SorollaDiagnosticSeverity.Fail:
                        fail++;
                        break;
                    case SorollaDiagnosticSeverity.Warning:
                        warn++;
                        break;
                    case SorollaDiagnosticSeverity.Waiting:
                        wait++;
                        break;
                    case SorollaDiagnosticSeverity.Pass:
                        pass++;
                        break;
                }
            }

            return (fail, warn, wait, pass);
        }

        internal static List<SorollaMenuMatrixRow> BuildCoverageMatrixRows() =>
            BuildCoverageRows(CaptureCoverageInputs());

        internal static List<SorollaMenuMatrixRow> BuildCoverageRows(in SorollaCoverageInputs inputs)
        {
            SorollaCoverageFact session = inputs.Session;
            SorollaCoverageFact proved = inputs.Proved;
            var rows = new List<SorollaMenuMatrixRow>(7);

            rows.Add(new SorollaMenuMatrixRow("Progression",
                (proved & SorollaCoverageFact.Progression) != 0,
                Cell(session, SorollaCoverageFact.Progression, inputs.ProgressionCell),
                "Play one level to completion"));

            if (inputs.Ads.Included)
                rows.Add(new SorollaMenuMatrixRow("Consent",
                    (proved & SorollaCoverageFact.Consent) != 0,
                    Cell(session, SorollaCoverageFact.Consent, inputs.ConsentCell),
                    "Open the app and resolve the CMP prompt",
                    QaActionRegistry.ResetConsent,
                    "Retest consent"));

            if (inputs.Ads.Included && inputs.InterstitialConfigured)
                rows.Add(new SorollaMenuMatrixRow("Ads · interstitial",
                    (proved & SorollaCoverageFact.Interstitial) != 0,
                    Cell(session, SorollaCoverageFact.Interstitial, inputs.InterstitialCell),
                    "Tap Show interstitial below, or reach one through your own game flow",
                    QaActionRegistry.ShowInterstitial,
                    "Show interstitial"));

            if (inputs.Ads.Included && inputs.RewardedConfigured)
                rows.Add(new SorollaMenuMatrixRow("Ads · rewarded",
                    (proved & SorollaCoverageFact.Rewarded) != 0,
                    Cell(session, SorollaCoverageFact.Rewarded, inputs.RewardedCell),
                    "Tap Show rewarded below, or reach one through your own game flow",
                    QaActionRegistry.ShowRewarded,
                    "Show rewarded"));

            if (inputs.Iap.Included)
            {
                rows.Add(new SorollaMenuMatrixRow("IAP wiring", inputs.State.IapTrackingAttached,
                    inputs.State.IapTrackingAttached ? "AttachPurchaseTracking wired" : "not attached",
                    "Call Palette.AttachPurchaseTracking(store) before store.Connect(); remove Unity IAP if this game has no purchases"));
                rows.Add(new SorollaMenuMatrixRow("IAP purchase",
                    (proved & SorollaCoverageFact.IapPurchase) != 0,
                    Cell(session, SorollaCoverageFact.IapPurchase, inputs.IapPurchaseCell),
                    "Complete one purchase (sandbox/test track)"));

                if (inputs.Adjust.Applicable)
                    rows.Add(new SorollaMenuMatrixRow("Adjust purchase verification",
                        (proved & SorollaCoverageFact.AdjustPurchaseVerification) != 0,
                        Cell(session, SorollaCoverageFact.AdjustPurchaseVerification, inputs.State.IapVerification),
                        inputs.State.IapVerificationState == PurchaseVerificationState.Failed
                            ? $"Adjust rejected the verification for this purchase ({inputs.State.IapVerification}); see Purchase verification under FIX THESE"
                            : "Complete one purchase; Adjust answers the verification call for it"));
            }

            return rows;
        }

        static SorollaCoverageInputs CaptureCoverageInputs()
        {
            SorollaQaState state = CaptureQaState();
            return CaptureCoverageInputs(state, ProvedCoverageFacts(state));
        }

        static SorollaCoverageInputs CaptureCoverageInputs(SorollaQaState state, SorollaCoverageFact proved)
        {
            Snapshot snap = CaptureSnapshot();
            bool fullMode = state.Mode == "full";
            SorollaConfig config = LoadConfig();
            return new SorollaCoverageInputs
            {
                State = state,
                Session = SessionCoverageFacts(snap, state),
                Proved = proved,
                Ads = SorollaRuntimeCapabilities.Max(fullMode),
                Adjust = SorollaRuntimeCapabilities.Adjust(fullMode),
                Iap = SorollaRuntimeCapabilities.UnityIap(fullMode),
                InterstitialConfigured = !string.IsNullOrEmpty(config?.interstitialAdUnit?.Current),
                RewardedConfigured = !string.IsNullOrEmpty(config?.rewardedAdUnit?.Current),
                ProgressionCell = $"{snap.ProgressionStartCount} start · {snap.ProgressionEndCount} end",
                ConsentCell = MenuConsentCell(state),
                InterstitialCell =
                    $"loaded {YesNo(state.InterstitialLoaded)} · shown-to-completion {YesNo(state.InterstitialCompleted)}",
                RewardedCell =
                    $"loaded {YesNo(state.RewardedLoaded)} · shown-to-completion {YesNo(state.RewardedCompleted)}",
                IapPurchaseCell = $"{state.IapPurchaseCount} purchase(s) tracked",
            };
        }

        internal static SorollaCoverageFact VerificationCoverage(PurchaseVerificationState state) =>
            state switch
            {
                PurchaseVerificationState.Verified => SorollaCoverageFact.AdjustPurchaseVerification,
                PurchaseVerificationState.EnvironmentMismatch => SorollaCoverageFact.AdjustPurchaseVerification,
                _ => SorollaCoverageFact.None,
            };

        static string Cell(SorollaCoverageFact session, SorollaCoverageFact fact, string sessionText) =>
            (session & fact) != 0 ? sessionText : "verified earlier on this build";

        static SorollaCoverageFact SessionCoverageFacts(Snapshot snap, SorollaQaState state)
        {
            SorollaCoverageFact facts = SorollaCoverageFact.None;
            if (state.ConsentStatus == "Obtained" || state.ConsentStatus == "Denied"
                || state.ConsentStatus == "NotApplicable")
                facts |= SorollaCoverageFact.Consent;
            if (snap.ProgressionStartCount > 0 && snap.ProgressionEndCount > 0)
                facts |= SorollaCoverageFact.Progression;
            if (snap.EconomyEarnCount > 0 || snap.EconomySpendCount > 0)
                facts |= SorollaCoverageFact.Economy;
            if (snap.CustomEventCount > 0) facts |= SorollaCoverageFact.CustomEvent;
            if (state.InterstitialLoaded && state.InterstitialCompleted) facts |= SorollaCoverageFact.Interstitial;
            if (state.RewardedLoaded && state.RewardedCompleted) facts |= SorollaCoverageFact.Rewarded;
            if (state.AdRevenueSeen) facts |= SorollaCoverageFact.AdRevenue;
            if (state.IapPurchaseCount > 0) facts |= SorollaCoverageFact.IapPurchase;
            facts |= VerificationCoverage(state.IapVerificationState);
            return facts;
        }

        static string YesNo(bool value) => value ? "yes" : "no";
    }

    internal readonly struct SorollaMenuMatrixRow
    {
        public readonly string Name;
        public readonly bool Exercised;
        public readonly string Cell;
        public readonly string Hint;
        public readonly string Action;
        public readonly string ActionLabel;

        public SorollaMenuMatrixRow(
            string name, bool exercised, string cell, string hint,
            string action = null, string actionLabel = null)
        {
            Name = name;
            Exercised = exercised;
            Cell = cell;
            Hint = hint;
            Action = action;
            ActionLabel = actionLabel;
        }
    }

    internal struct SorollaCoverageInputs
    {
        public SorollaQaState State;
        public SorollaCoverageFact Session;
        public SorollaCoverageFact Proved;
        public CapabilityState Ads;
        public CapabilityState Adjust;
        public CapabilityState Iap;
        public bool InterstitialConfigured;
        public bool RewardedConfigured;
        public string ProgressionCell;
        public string ConsentCell;
        public string InterstitialCell;
        public string RewardedCell;
        public string IapPurchaseCell;
    }
}
