using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Analytics;
using UnityEngine;
using UnityEngine.Scripting;

namespace Sorolla.Palette.Adapters
{
    [Preserve]
    internal class FirebaseAdapterImpl : IFirebaseAdapter
    {
        const string Tag = "[Palette:Firebase]";

        static readonly string[] ReservedNamePrefixes = { "ga_", "google_", "firebase_" };
        readonly PendingActionQueue _pendingEvents = new PendingActionQueue();
        bool _adStorageConsent;
        bool _adPersonalizationConsent;
        bool _analyticsConsent;
        bool _initFailed;
        bool _initRequested;

        public bool IsReady { get; private set; }

        public void Initialize(bool adStorageConsent, bool adPersonalizationConsent, bool analyticsConsent, bool verboseLogging = false)
        {
            if (_initRequested) return;
            _initRequested = true;
            _adStorageConsent = adStorageConsent;
            _adPersonalizationConsent = adPersonalizationConsent;
            _analyticsConsent = analyticsConsent;

            FirebaseCoreManager.Initialize(available =>
            {
                if (available)
                {
                    FirebaseApp.LogLevel = verboseLogging
                        ? LogLevel.Debug
                        : LogLevel.Warning;

                    ApplyConsentSignals(_adStorageConsent, _adPersonalizationConsent, _analyticsConsent);
                    FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
                    PaletteLog.Vital($"{Tag} Initialized (collection: on, analytics_consent: {_analyticsConsent}, ad_storage_consent: {_adStorageConsent}, ad_personalization_consent: {_adPersonalizationConsent}, verbose: {verboseLogging})");
                    AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseAnalytics, AdapterDiagnosticStatus.Ready,
                        "initialized", "Initialized");
                    IsReady = true;
                    FlushPendingEvents();
                }
                else
                {
                    PaletteLog.Error($"{Tag} Firebase not available");
                    AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseAnalytics, AdapterDiagnosticStatus.Failed,
                        "firebase_unavailable", "Firebase not available");
                    _initFailed = true;
                    _pendingEvents.Clear();
                }
            });
        }

        public void UpdateConsent(bool adStorageConsent, bool adPersonalizationConsent, bool analyticsConsent)
        {
            _adStorageConsent = adStorageConsent;
            _adPersonalizationConsent = adPersonalizationConsent;
            _analyticsConsent = analyticsConsent;
            if (IsReady)
                ApplyConsentSignals(adStorageConsent, adPersonalizationConsent, analyticsConsent);
        }

        public void TrackEvent(string eventName, Dictionary<string, object> parameters)
        {
            var paramsCopy = parameters != null ? new Dictionary<string, object>(parameters) : null;

            QueueOrExecute(() =>
            {
                string sanitized = SanitizeEventName(eventName);
                if (sanitized == null)
                {
                    AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseAnalytics, AdapterDiagnosticStatus.DispatchDropped,
                        "event_name_invalid", "Firebase event dropped: invalid event name");
                    return;
                }

                if (paramsCopy == null || paramsCopy.Count == 0)
                {
                    FirebaseAnalytics.LogEvent(sanitized);
                    RecordDispatchAccepted(sanitized);
                    return;
                }

                var firebaseParams = BuildFirebaseParams(paramsCopy);
                if (firebaseParams == null)
                {
                    AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseAnalytics, AdapterDiagnosticStatus.DispatchDropped,
                        "params_invalid", "Firebase event dropped: invalid params");
                    return;
                }

                FirebaseAnalytics.LogEvent(sanitized, firebaseParams);
                RecordDispatchAccepted(sanitized);
            });
        }

        public void TrackProgressionEvent(string status, string p1, string p2, string p3, int score,
            Dictionary<string, object> extraParams)
        {
            var extraCopy = extraParams != null ? new Dictionary<string, object>(extraParams) : null;

            QueueOrExecute(() =>
            {
                bool isStart = status == "start";
                string eventName = isStart ? FirebaseAnalytics.EventLevelStart : FirebaseAnalytics.EventLevelEnd;

                var parameters = new List<Parameter>
                {
                    new Parameter(FirebaseAnalytics.ParameterLevelName, BuildCanonicalLevelName(p1, p2, p3)),
                };

                if (!isStart)
                {
                    long success = status == "complete" ? 1L : 0L;
                    parameters.Add(new Parameter(FirebaseAnalytics.ParameterSuccess, success));
                }

                if (extraCopy != null)
                {
                    var reservedKeys = new HashSet<string>
                    {
                        FirebaseAnalytics.ParameterLevelName, FirebaseAnalytics.ParameterSuccess,
                    };
                    MergeExtraParams(parameters, extraCopy, reservedKeys);
                }

                FirebaseAnalytics.LogEvent(eventName, parameters.ToArray());
                RecordDispatchAccepted(eventName);

                if (!isStart && score > 0)
                {
                    FirebaseAnalytics.LogEvent(FirebaseAnalytics.EventPostScore,
                        new Parameter(FirebaseAnalytics.ParameterScore, score));
                    RecordDispatchAccepted(FirebaseAnalytics.EventPostScore);
                }
            });
        }

        public void TrackResourceEvent(string flowType, string currency, float amount, string itemType, string itemId,
            Dictionary<string, object> extraParams)
        {
            var extraCopy = extraParams != null ? new Dictionary<string, object>(extraParams) : null;

            QueueOrExecute(() =>
            {
                bool isSource = flowType == "source";
                string eventName = isSource
                    ? FirebaseAnalytics.EventEarnVirtualCurrency
                    : FirebaseAnalytics.EventSpendVirtualCurrency;

                var parameters = new List<Parameter>
                {
                    new Parameter(FirebaseAnalytics.ParameterVirtualCurrencyName, currency),
                    new Parameter(FirebaseAnalytics.ParameterValue, amount),
                };
                var reservedKeys = new HashSet<string>
                {
                    FirebaseAnalytics.ParameterVirtualCurrencyName,
                    FirebaseAnalytics.ParameterValue,
                    "source",
                    "source_item",
                    FirebaseAnalytics.ParameterItemName,
                    "sink",
                };

                if (isSource)
                {
                    if (!string.IsNullOrEmpty(itemType))
                    {
                        parameters.Add(new Parameter("source", itemType));
                        reservedKeys.Add("source");
                    }
                    if (!string.IsNullOrEmpty(itemId))
                    {
                        parameters.Add(new Parameter("source_item", itemId));
                        reservedKeys.Add("source_item");
                    }
                }
                else
                {
                    if (!string.IsNullOrEmpty(itemId))
                    {
                        parameters.Add(new Parameter(FirebaseAnalytics.ParameterItemName, itemId));
                        reservedKeys.Add(FirebaseAnalytics.ParameterItemName);
                    }
                    if (!string.IsNullOrEmpty(itemType))
                    {
                        parameters.Add(new Parameter("sink", itemType));
                        reservedKeys.Add("sink");
                    }
                }

                if (extraCopy != null)
                    MergeExtraParams(parameters, extraCopy, reservedKeys);

                FirebaseAnalytics.LogEvent(eventName, parameters.ToArray());
                RecordDispatchAccepted(eventName);
            });
        }

        public void SetUserId(string userId) => QueueOrExecute(() =>
        {
            FirebaseAnalytics.SetUserId(userId);
            RecordDispatchAccepted("set_user_id");
        });

        public void SetUserProperty(string name, string value)
        {
            if (string.IsNullOrEmpty(name))
            {
                PaletteLog.Warning($"{Tag} SetUserProperty: empty name - dropped");
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseAnalytics, AdapterDiagnosticStatus.DispatchDropped,
                    "user_property_empty_name", "SetUserProperty dropped: empty name");
                return;
            }
            if (name.Length > 24)
            {
                PaletteLog.Warning($"{Tag} SetUserProperty: name '{name}' exceeds 24 chars - dropped");
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseAnalytics, AdapterDiagnosticStatus.DispatchDropped,
                    "user_property_name_too_long", "SetUserProperty dropped: name too long");
                return;
            }
            if (HasReservedUserPropertyPrefix(name))
            {
                PaletteLog.Warning($"{Tag} SetUserProperty: name '{name}' uses reserved prefix (ga_/google_/firebase_/_) - dropped");
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseAnalytics, AdapterDiagnosticStatus.DispatchDropped,
                    "user_property_reserved_prefix", "SetUserProperty dropped: reserved prefix");
                return;
            }

            string sanitizedValue = value ?? "";
            if (sanitizedValue.Length > 36)
            {
                PaletteLog.Warning($"{Tag} SetUserProperty: value for '{name}' exceeds 36 chars - truncated");
                sanitizedValue = sanitizedValue[..36];
            }

            QueueOrExecute(() =>
            {
                FirebaseAnalytics.SetUserProperty(name, sanitizedValue);
                RecordDispatchAccepted("set_user_property");
            });
        }

        public void TrackAdImpression(string adPlatform, string adSource, string adFormat, string adUnitName, double revenue, string currency, string revenuePrecision, string placement) => QueueOrExecute(() =>
        {
            var parameters = new List<Parameter>(8)
            {
                new Parameter(FirebaseAnalytics.ParameterAdPlatform, adPlatform ?? ""),
                new Parameter(FirebaseAnalytics.ParameterAdSource, adSource ?? ""),
                new Parameter(FirebaseAnalytics.ParameterAdFormat, adFormat ?? ""),
                new Parameter(FirebaseAnalytics.ParameterAdUnitName, adUnitName ?? ""),
                new Parameter(FirebaseAnalytics.ParameterValue, revenue),
                new Parameter(FirebaseAnalytics.ParameterCurrency, currency ?? "USD"),
            };

            if (!string.IsNullOrEmpty(revenuePrecision))
                parameters.Add(new Parameter("revenue_precision", revenuePrecision));

            if (!string.IsNullOrEmpty(placement))
                parameters.Add(new Parameter("placement", placement));

            FirebaseAnalytics.LogEvent(FirebaseAnalytics.EventAdImpression, parameters.ToArray());
            RecordDispatchAccepted(FirebaseAnalytics.EventAdImpression);
        });

        public void TrackPurchase(string productId, double price, string currency, string transactionId, string storeEnvironment) => QueueOrExecute(() =>
        {
            var items = new IDictionary<string, object>[]
            {
                new Dictionary<string, object>
                {
                    { FirebaseAnalytics.ParameterItemID, productId ?? "" },
                    { FirebaseAnalytics.ParameterPrice, price },
                    { FirebaseAnalytics.ParameterQuantity, 1L },
                },
            };

            FirebaseAnalytics.LogEvent(FirebaseAnalytics.EventPurchase, new Parameter(FirebaseAnalytics.ParameterCurrency, currency ?? "USD"),
                new Parameter(FirebaseAnalytics.ParameterValue, price), new Parameter(FirebaseAnalytics.ParameterTransactionID, transactionId ?? ""),
                new Parameter("store_environment", storeEnvironment ?? "unknown"),
                new Parameter(FirebaseAnalytics.ParameterItems, items));
            RecordDispatchAccepted(FirebaseAnalytics.EventPurchase);
        });

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        [Preserve]
        static void Register()
        {
            PaletteLog.Verbose($"{Tag} Register() called - assembly is loaded!");
            FirebaseAdapter.RegisterImpl(new FirebaseAdapterImpl());
        }

        static void ApplyConsentSignals(bool adStorageConsent, bool adPersonalizationConsent, bool analyticsConsent)
        {
            Firebase.Analytics.ConsentStatus analyticsStatus = analyticsConsent
                ? Firebase.Analytics.ConsentStatus.Granted
                : Firebase.Analytics.ConsentStatus.Denied;
            Firebase.Analytics.ConsentStatus adStorageStatus = adStorageConsent
                ? Firebase.Analytics.ConsentStatus.Granted
                : Firebase.Analytics.ConsentStatus.Denied;
            Firebase.Analytics.ConsentStatus adPersonalizationStatus = adPersonalizationConsent
                ? Firebase.Analytics.ConsentStatus.Granted
                : Firebase.Analytics.ConsentStatus.Denied;

            FirebaseAnalytics.SetConsent(new Dictionary<ConsentType, Firebase.Analytics.ConsentStatus>
            {
                { ConsentType.AnalyticsStorage, analyticsStatus },
                { ConsentType.AdStorage, adStorageStatus },
                { ConsentType.AdPersonalization, adPersonalizationStatus },
                { ConsentType.AdUserData, adPersonalizationStatus },
            });

            PaletteLog.Vital(
                $"{Tag} Consent mode signals: analytics_storage={analyticsStatus}, ad_storage={adStorageStatus}, ad_personalization={adPersonalizationStatus}, ad_user_data={adPersonalizationStatus}");
        }

        void FlushPendingEvents()
        {
            _pendingEvents.Flush(e =>
            {
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseAnalytics,
                    AdapterDiagnosticStatus.Warning, "queued_event_threw",
                    "Queued Firebase event threw during flush");
                PaletteLog.Warning($"{Tag} Queued event threw during flush: {e.Message}");
            });
        }

        void QueueOrExecute(Action action)
        {
            if (IsReady) { action(); return; }
            if (!MainThread.IsCurrent) { MainThread.Post(() => QueueOrExecute(action)); return; }
            if (_initFailed)
            {
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseAnalytics, AdapterDiagnosticStatus.DispatchDropped,
                    "init_failed_drop", "Firebase init failed - dropping analytics event");
                PaletteLog.WarningOnce("firebase.event_dropped_init_failed",
                    $"{Tag} Firebase init failed — dropping analytics events. They appear in Sorolla Vitals but will NOT reach Firebase. Check GoogleService-Info.plist and Firebase dependencies.");
                return;
            }
            _pendingEvents.Enqueue(action);
        }

        static void RecordDispatchAccepted(string eventName)
        {
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseAnalytics, AdapterDiagnosticStatus.DispatchAccepted,
                "event_logged", $"Logged {eventName}");
        }

        #region Helpers

        static string BuildCanonicalLevelName(string p1, string p2, string p3)
        {
            if (string.IsNullOrEmpty(p1)) return "";
            string name = p1.ToLowerInvariant();
            if (!string.IsNullOrEmpty(p2)) name += "_" + p2.ToLowerInvariant();
            if (!string.IsNullOrEmpty(p3)) name += "_" + p3.ToLowerInvariant();
            return name;
        }

        static Parameter ToFirebaseParameter(string key, object value)
        {
            string sanitizedKey = EventNameSanitizer.SanitizeParamName(key);
            if (sanitizedKey == null) return null;

            return value switch
            {
                string s => new Parameter(sanitizedKey, s.Length > 100 ? s[..100] : s),
                int i => new Parameter(sanitizedKey, i),
                long l => new Parameter(sanitizedKey, l),
                float f => new Parameter(sanitizedKey, f),
                double d => new Parameter(sanitizedKey, d),
                bool b => new Parameter(sanitizedKey, b ? 1L : 0L),
                Enum e => new Parameter(sanitizedKey, e.ToString()),
                _ => null,
            };
        }

        static Parameter[] BuildFirebaseParams(Dictionary<string, object> parameters)
        {
            var result = new List<Parameter>(parameters.Count);
            foreach (var kvp in parameters)
            {
                Parameter param = ToFirebaseParameter(kvp.Key, kvp.Value);
                if (param != null)
                    result.Add(param);
            }
            return result.ToArray();
        }

        static void MergeExtraParams(List<Parameter> target, Dictionary<string, object> extra,
            HashSet<string> reservedKeys)
        {
            foreach (var kvp in extra)
            {
                string sanitizedKey = EventNameSanitizer.SanitizeParamName(kvp.Key);
                if (sanitizedKey == null) continue;

                if (reservedKeys.Contains(sanitizedKey))
                {
                    PaletteLog.Warning($"{Tag} Extra param '{kvp.Key}' collides with base param - skipped");
                    continue;
                }

                Parameter param = ToFirebaseParameter(kvp.Key, kvp.Value);
                if (param != null)
                    target.Add(param);
            }
        }

        static string SanitizeEventName(string name)
        {
            string finalName = EventNameSanitizer.SanitizeEventName(name);
            if (finalName == null) return null;

            for (int i = 0; i < ReservedNamePrefixes.Length; i++)
            {
                if (finalName.StartsWith(ReservedNamePrefixes[i]))
                {
                    PaletteLog.Warning($"{Tag} Event name '{finalName}' uses reserved prefix '{ReservedNamePrefixes[i]}' - dropped");
                    return null;
                }
            }

            return finalName;
        }

        static bool HasReservedUserPropertyPrefix(string name)
        {
            if (name.StartsWith("_")) return true;
            for (int i = 0; i < ReservedNamePrefixes.Length; i++)
            {
                if (name.StartsWith(ReservedNamePrefixes[i])) return true;
            }
            return false;
        }

        #endregion
    }
}
