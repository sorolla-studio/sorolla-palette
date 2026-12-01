using System.Collections.Generic;
using System.Text;
using Sorolla.Palette.Adapters;
using UnityEngine;

namespace Sorolla.Palette
{
    internal static partial class SorollaDiagnostics
    {
        const float IdentifierRefreshIntervalSeconds = 20f;
        const int MaxEventLogEntries = 40;
        const int MaxRuntimeProblemEntries = 20;
        const int MaxEventAggregates = 64;
        static readonly object s_lock = new object();
        static readonly Queue<SorollaDiagnosticEventLogEntry> s_eventLog = new Queue<SorollaDiagnosticEventLogEntry>(MaxEventLogEntries);
        static readonly List<SorollaRuntimeProblem> s_runtimeProblems = new List<SorollaRuntimeProblem>(MaxRuntimeProblemEntries);

        sealed class SorollaEventAggregate
        {
            public int Count;
            public SorollaDiagnosticPayloadLine[] LastParams;
        }

        static readonly Dictionary<string, SorollaEventAggregate> s_eventAggregates =
            new Dictionary<string, SorollaEventAggregate>(MaxEventAggregates);

        internal const string QaTestEventParam = "sorolla_qa_test";

        static readonly HashSet<string> s_selfEventNames = new HashSet<string>
        {
            "consent_resolved",
            "consent_changed",
            "att_decision",
        };

        static int s_testActionDepth;
        static int s_nextEventId;
        static int s_nextRuntimeProblemId;

        static bool s_logBridgeInstalled;
        static bool s_unityLogInstalled;

        static SorollaDiagnostics()
        {
            InstallAdapterDiagnostics();
            MaxAdapter.OnAdRevenueTracked += RecordAdRevenue;
        }

        static bool s_autoInitSeen;
        static bool s_initializeSeen;
        static bool s_readySeen;
        static bool s_modeKnown;
        static bool s_fullMode;
        static string s_initDetail = "Not observed yet";

        static bool s_consentSummarySeen;
        static string s_consentSummaryDetail = "Not observed yet";
        static bool s_adjustInitializing;
        static bool s_adjustMissingToken;
        static string s_adjustEnvironment = "Unknown";

        static bool s_purchaseTrackingAttached;
        static bool s_purchaseAttachAttempted;
        static int s_purchaseAcceptedCount;
        static int s_purchaseDuplicateCount;
        static string s_purchaseIssue = NoAdIssue;
        internal const string NotObserved = "Not observed";
        static string s_purchaseVerification = NotObserved;
        static PurchaseVerificationState s_purchaseVerificationState = PurchaseVerificationState.NotObserved;

        static int s_progressionStartCount;
        static int s_progressionEndCount;
        static int s_economyEarnCount;
        static int s_economySpendCount;
        static int s_customEventCount;
        static string s_lastCustomEvent = "None";

        static bool s_rewardedLoaded;
        static bool s_rewardedCompleted;
        static bool s_interstitialLoaded;
        static bool s_interstitialCompleted;
        static bool s_adRevenueSeen;
        internal const string NoAdIssue = "No issue observed";
        static string s_lastAdIssue = NoAdIssue;

        static int s_paletteWarningCount;
        static int s_paletteErrorCount;
        static string s_lastPaletteWarning = "None";
        static string s_lastPaletteError = "None";

        static float s_lastIdentifierRefresh = -999f;
        static float s_adIdRequestTime = -999f;
        static float s_adjustIdRequestTime = -999f;
        static float s_attributionRequestTime = -999f;
        static bool s_adIdRequested;
        static bool s_adIdReceived;
        static bool s_adIdPresent;
        static bool s_adIdZeroed;
        static bool s_adjustIdRequested;
        static bool s_adjustIdReceived;
        static bool s_adjustIdPresent;
        static string s_attributionSummary = "Not requested";

        static bool s_consentSignalsKnown;
        static bool s_adStorageConsent;
        static bool s_adPersonalizationConsent;
        static bool s_adUserDataConsent;
        static bool s_analyticsStorageConsent;

        internal static void EnsureLogBridge()
        {
            if (s_logBridgeInstalled) return;

            PaletteLog.MessageEmitted += RecordPaletteLog;
            s_logBridgeInstalled = true;
        }

        internal static void InstallUnityLogSink()
        {
            if (s_unityLogInstalled) return;

            Application.logMessageReceived += RecordUnityLog;
            s_unityLogInstalled = true;
        }

        internal static void UninstallUnityLogSink()
        {
            if (!s_unityLogInstalled) return;

            Application.logMessageReceived -= RecordUnityLog;
            s_unityLogInstalled = false;
        }

        internal static void RecordAutoInitStarted()
        {
            lock (s_lock) { s_autoInitSeen = true; }
        }

        internal static void RecordInitializing(bool fullMode, string detail)
        {
            lock (s_lock)
            {
                s_initializeSeen = true;
                s_modeKnown = true;
                s_fullMode = fullMode;
                s_initDetail = SafeDetail(detail);
            }
        }

        internal static void RecordReady()
        {
            lock (s_lock) { s_readySeen = true; }
        }

        internal static void RecordConsentSummary(string detail)
        {
            lock (s_lock)
            {
                s_consentSummarySeen = true;
                s_consentSummaryDetail = SafeDetail(detail);
            }
        }

        internal static void RecordAdjustConfiguration(bool tokenConfigured, string environment)
        {
            lock (s_lock)
            {
                s_adjustMissingToken = !tokenConfigured;
                if (!tokenConfigured) return;
                s_adjustInitializing = true;
                s_adjustEnvironment = environment;
            }
        }

        internal static void RecordPurchaseAttach(bool wired)
        {
            lock (s_lock)
            {
                s_purchaseAttachAttempted = true;
                if (wired) s_purchaseTrackingAttached = true;
            }
        }

        internal static void RecordPurchaseAccepted()
        {
            lock (s_lock) { s_purchaseAcceptedCount++; }
        }

        internal static void RecordPurchaseDropped(string detail)
        {
            lock (s_lock) { s_purchaseIssue = SafeDetail(detail); }
        }

        internal static void RecordProgression(string status)
        {
            lock (s_lock)
            {
                if (s_testActionDepth > 0) return;
                if (status == "start") s_progressionStartCount++;
                else s_progressionEndCount++;
            }
        }

        internal static void RecordDuplicatePurchase()
        {
            lock (s_lock)
            {
                s_purchaseDuplicateCount++;
                s_purchaseIssue = "Duplicate purchase dropped";
            }
        }

        internal static void RecordEconomy(bool earn)
        {
            lock (s_lock)
            {
                if (s_testActionDepth > 0) return;
                if (earn) s_economyEarnCount++;
                else s_economySpendCount++;
            }
        }

        internal static void BeginTestAction()
        {
            lock (s_lock) { s_testActionDepth++; }
        }

        internal static void EndTestAction()
        {
            lock (s_lock)
            {
                if (s_testActionDepth > 0) s_testActionDepth--;
            }
        }

        static bool HasTestTag(IDictionary<string, object> parameters) =>
            parameters != null && parameters.ContainsKey(QaTestEventParam);

        internal static void RecordConsentSignals(bool adStorage, bool adPersonalization, bool adUserData, bool analyticsStorage)
        {
            lock (s_lock)
            {
                s_consentSignalsKnown = true;
                s_adStorageConsent = adStorage;
                s_adPersonalizationConsent = adPersonalization;
                s_adUserDataConsent = adUserData;
                s_analyticsStorageConsent = analyticsStorage;
            }
        }

        internal static void RecordCustomEvent(string eventName, IDictionary<string, object> parameters = null)
        {
            lock (s_lock)
            {
                string name = string.IsNullOrEmpty(eventName) ? "unnamed" : eventName;
                bool excluded = s_testActionDepth > 0 || s_selfEventNames.Contains(name) || HasTestTag(parameters);
                if (!excluded)
                {
                    s_customEventCount++;
                    s_lastCustomEvent = name;
                }
                EnqueueEvent("custom", name, parameters);
            }
        }

        internal static void RecordEventDispatch(string source, string eventName, IDictionary<string, object> parameters = null)
        {
            lock (s_lock)
            {
                EnqueueEvent(source, eventName, parameters);
            }
        }

        internal static void RecordAdRevenue(string network, double revenue, string currency, string adFormat, string revenuePrecision = null, string placement = null)
        {
            lock (s_lock)
            {
                s_adRevenueSeen = true;
                var parameters = new Dictionary<string, object>
                {
                    { "network", network ?? "unknown" },
                    { "ad_format", adFormat ?? "unknown" },
                    { "revenue", revenue },
                    { "currency", currency ?? "USD" },
                };
                if (!string.IsNullOrEmpty(revenuePrecision))
                    parameters["revenue_precision"] = revenuePrecision;
                if (!string.IsNullOrEmpty(placement))
                    parameters["placement"] = placement;
                EnqueueEvent("ads", "ad_revenue", parameters);
            }
        }

        static void RecordAdRevenue(MaxAdRevenueInfo info)
        {
            if (!MainThread.IsCurrent) { MainThread.Post(() => RecordAdRevenue(info)); return; }
            RecordAdRevenue(info.Network, info.Revenue, info.Currency, info.AdFormat, info.RevenuePrecision, info.Placement);
        }

        internal static void ClearEventLog()
        {
            lock (s_lock)
            {
                s_eventLog.Clear();
                s_eventAggregates.Clear();
            }
        }

        internal static void ClearRuntimeProblems()
        {
            lock (s_lock)
            {
                s_runtimeProblems.Clear();
            }
        }

        internal static void CopyEventLog(List<SorollaDiagnosticEventLogEntry> target)
        {
            target.Clear();
            lock (s_lock)
            {
                foreach (SorollaDiagnosticEventLogEntry entry in s_eventLog)
                    target.Add(entry);
            }
        }

        internal static void CopyRuntimeProblems(List<SorollaRuntimeProblem> target)
        {
            target.Clear();
            lock (s_lock)
            {
                for (int i = 0; i < s_runtimeProblems.Count; i++)
                    target.Add(s_runtimeProblems[i]);
            }
        }

        internal static void UpdatePolling()
        {
            if (!Palette.IsInitialized) return;

            float now = Time.realtimeSinceStartup;
            if (now - s_lastIdentifierRefresh < IdentifierRefreshIntervalSeconds) return;

            RefreshIdentifiers();
        }

        internal static void RefreshIdentifiers()
        {
            float now = Time.realtimeSinceStartup;
            lock (s_lock)
            {
                s_lastIdentifierRefresh = now;
                s_adIdRequested = true;
                s_adIdReceived = false;
                s_adIdRequestTime = now;
                s_adjustIdRequested = true;
                s_adjustIdReceived = false;
                s_adjustIdRequestTime = now;
                s_attributionRequestTime = now;
                s_attributionSummary = "Fetching";
            }

            Palette.GetAdvertisingId(id =>
            {
                lock (s_lock)
                {
                    s_adIdReceived = true;
                    s_adIdPresent = !string.IsNullOrEmpty(id);
                    s_adIdZeroed = IsZeroAdvertisingId(id);
                }
            });

            Palette.GetAdjustId(adid =>
            {
                lock (s_lock)
                {
                    s_adjustIdReceived = true;
                    s_adjustIdPresent = !string.IsNullOrEmpty(adid);
                }
            });

            Palette.GetAttribution(attr =>
            {
                lock (s_lock)
                {
                    if (!attr.HasValue)
                    {
                        s_attributionSummary = "Unavailable";
                        return;
                    }

                    AttributionData data = attr.Value;
                    s_attributionSummary = string.IsNullOrEmpty(data.Network) ? "Network missing" : data.Network;
                }
            });
        }

        static SorollaConfig LoadConfig()
        {
            return Palette.Config != null
                ? Palette.Config
                : Resources.Load<SorollaConfig>("SorollaConfig");
        }

        static int RuntimeProblemTotalCount()
        {
            int total = 0;
            for (int i = 0; i < s_runtimeProblems.Count; i++)
                total += s_runtimeProblems[i].Count;
            return total;
        }

        static string RuntimeProblemHeadline()
        {
            if (s_runtimeProblems.Count == 0) return "None observed";

            SorollaRuntimeProblem top = s_runtimeProblems[0];
            for (int i = 1; i < s_runtimeProblems.Count; i++)
            {
                SorollaRuntimeProblem candidate = s_runtimeProblems[i];
                if (SeverityRank(candidate.Severity) > SeverityRank(top.Severity)
                    || SeverityRank(candidate.Severity) == SeverityRank(top.Severity) && candidate.LastTimeSeconds > top.LastTimeSeconds)
                    top = candidate;
            }

            return SorollaRuntimeProblemClassifier.RuntimeProblemSummary(top);
        }

        static SorollaDiagnosticSeverity HighestRuntimeProblemSeverity()
        {
            SorollaDiagnosticSeverity severity = SorollaDiagnosticSeverity.Pass;
            for (int i = 0; i < s_runtimeProblems.Count; i++)
            {
                if (SeverityRank(s_runtimeProblems[i].Severity) > SeverityRank(severity))
                    severity = s_runtimeProblems[i].Severity;
            }

            return severity;
        }

        static int SeverityRank(SorollaDiagnosticSeverity severity)
        {
            switch (severity)
            {
                case SorollaDiagnosticSeverity.Fail:
                    return 4;
                case SorollaDiagnosticSeverity.Warning:
                    return 3;
                case SorollaDiagnosticSeverity.Waiting:
                    return 2;
                case SorollaDiagnosticSeverity.Pass:
                    return 1;
                default:
                    return 0;
            }
        }

        static string SafeDetail(string message)
        {
            if (string.IsNullOrEmpty(message)) return "";
            const int maxLength = 140;
            return SafeSingleLine(message, maxLength);
        }

        static string SafeSingleLine(string message, int maxLength)
        {
            if (string.IsNullOrEmpty(message)) return "";
            string singleLine = message.Replace('\n', ' ').Replace('\r', ' ');
            return singleLine.Length <= maxLength ? singleLine : singleLine.Substring(0, maxLength - 1) + "...";
        }

        struct Snapshot
        {
            public bool AutoInitSeen;
            public bool InitializeSeen;
            public bool ReadySeen;
            public bool ModeKnown;
            public bool FullMode;
            public string InitDetail;
            public bool GaInitialized;
            public AdapterDiagnosticState GameAnalyticsOutcome;
            public bool FacebookInitialized;
            public bool FacebookFailed;
            public AdapterDiagnosticState FacebookOutcome;
            public bool FacebookAttEnabled;
            public bool FacebookAttApplied;
            public bool MaxRegistered;
            public bool MaxInitialized;
            public AdapterDiagnosticState MaxOutcome;
            public bool ConsentSummarySeen;
            public string ConsentSummaryDetail;
            public bool AdjustRegistered;
            public bool AdjustInitializing;
            public bool AdjustInitialized;
            public bool AdjustMissingToken;
            public string AdjustEnvironment;
            public AdapterDiagnosticState AdjustOutcome;
            public bool FirebaseCoreReady;
            public bool FirebaseAnalyticsReady;
            public bool CrashlyticsReady;
            public AdapterDiagnosticState FirebaseCoreOutcome;
            public AdapterDiagnosticState FirebaseAnalyticsOutcome;
            public AdapterDiagnosticState CrashlyticsOutcome;
            public AdapterDiagnosticState RemoteConfigOutcome;
            public bool RemoteConfigFetchSeen;
            public bool RemoteConfigFetchSuccess;
            public string RemoteConfigDetail;
            public bool PurchaseTrackingAttached;
            public bool PurchaseAttachAttempted;
            public int PurchaseAcceptedCount;
            public int PurchaseDuplicateCount;
            public string PurchaseIssue;
            public string PurchaseVerification;
            public PurchaseVerificationState PurchaseVerificationState;
            public int ProgressionStartCount;
            public int ProgressionEndCount;
            public int EconomyEarnCount;
            public int EconomySpendCount;
            public int CustomEventCount;
            public string LastCustomEvent;
            public bool RewardedReady;
            public bool RewardedLoadStarted;
            public bool RewardedLoadFailed;
            public string RewardedLoadIssue;
            public bool RewardedLoaded;
            public bool RewardedCompleted;
            public bool InterstitialReady;
            public bool InterstitialLoadStarted;
            public bool InterstitialLoadFailed;
            public string InterstitialLoadIssue;
            public bool InterstitialLoaded;
            public bool InterstitialCompleted;
            public bool AdRevenueSeen;
            public string LastAdIssue;
            public int PaletteWarningCount;
            public int PaletteErrorCount;
            public string LastPaletteWarning;
            public string LastPaletteError;
            public int RuntimeProblemUniqueCount;
            public int RuntimeProblemTotalCount;
            public string RuntimeProblemSummary;
            public SorollaDiagnosticSeverity RuntimeProblemSeverity;
            public bool AdIdRequested;
            public bool AdIdReceived;
            public bool AdIdPresent;
            public bool AdIdZeroed;
            public float AdIdRequestTime;
            public bool AdjustIdRequested;
            public bool AdjustIdReceived;
            public bool AdjustIdPresent;
            public float AdjustIdRequestTime;
            public float AttributionRequestTime;
            public string AttributionSummary;
            public bool ConsentSignalsKnown;
            public bool AdStorageConsent;
            public bool AdPersonalizationConsent;
            public bool AdUserDataConsent;
            public bool AnalyticsStorageConsent;
        }
    }
}
