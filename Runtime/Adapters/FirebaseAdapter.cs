using System;
using System.Collections.Generic;

namespace Sorolla.Palette.Adapters
{
    /// <summary>
    ///     Interface for Firebase Analytics adapter implementation.
    /// </summary>
    internal interface IFirebaseAdapter
    {
        bool IsReady { get; }
        void Initialize(bool adStorageConsent, bool adPersonalizationConsent, bool analyticsConsent, bool verboseLogging = false);
        void UpdateConsent(bool adStorageConsent, bool adPersonalizationConsent, bool analyticsConsent);
        void TrackEvent(string eventName, Dictionary<string, object> parameters);
        void TrackProgressionEvent(string status, string p1, string p2, string p3, int score,
            Dictionary<string, object> extraParams);
        void TrackResourceEvent(string flowType, string currency, float amount, string itemType, string itemId,
            Dictionary<string, object> extraParams);
        void TrackAdImpression(string adPlatform, string adSource, string adFormat, string adUnitName, double revenue, string currency, string revenuePrecision, string placement);
        void TrackPurchase(string productId, double price, string currency, string transactionId, string storeEnvironment);
        void SetUserId(string userId);
        void SetUserProperty(string name, string value);
    }

    /// <summary>
    ///     Interface for Firebase Core Manager implementation.
    /// </summary>
    internal interface IFirebaseCoreManager
    {
        bool IsInitializing { get; }
        bool IsInitialized { get; }
        bool IsAvailable { get; }
        void Initialize(Action<bool> onReady);
    }

    /// <summary>
    ///     Firebase Analytics adapter. Delegates to implementation when available.
    /// </summary>
    internal static class FirebaseAdapter
    {
        const string Tag = "[Palette:Firebase]";

        private static IFirebaseAdapter s_impl;

        internal static void RegisterImpl(IFirebaseAdapter impl)
        {
            s_impl = impl;
            PaletteLog.Vital($"{Tag} Implementation registered");
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseAnalytics, AdapterDiagnosticStatus.Registered,
                "registered", "Implementation registered");
        }

        public static bool IsReady => s_impl?.IsReady ?? false;

        public static void Initialize(bool adStorageConsent, bool adPersonalizationConsent, bool analyticsConsent, bool verboseLogging = false)
        {
            if (s_impl != null)
                s_impl.Initialize(adStorageConsent, adPersonalizationConsent, analyticsConsent, verboseLogging);
            else
            {
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseAnalytics, AdapterDiagnosticStatus.Unavailable,
                    "not_installed", "Firebase Analytics implementation not installed");
                PaletteLog.Warning($"{Tag} Not installed");
            }
        }

        public static void UpdateConsent(bool adStorageConsent, bool adPersonalizationConsent, bool analyticsConsent)
        {
            s_impl?.UpdateConsent(adStorageConsent, adPersonalizationConsent, analyticsConsent);
        }

        public static void TrackEvent(string eventName, Dictionary<string, object> parameters = null)
        {
            s_impl?.TrackEvent(eventName, parameters);
        }

        public static void TrackProgressionEvent(string status, string p1, string p2 = null, string p3 = null,
            int score = 0, Dictionary<string, object> extraParams = null)
        {
            s_impl?.TrackProgressionEvent(status, p1, p2, p3, score, extraParams);
        }

        public static void TrackResourceEvent(string flowType, string currency, float amount, string itemType,
            string itemId, Dictionary<string, object> extraParams = null)
        {
            s_impl?.TrackResourceEvent(flowType, currency, amount, itemType, itemId, extraParams);
        }

        public static void SetUserId(string userId)
        {
            s_impl?.SetUserId(userId);
        }

        public static void SetUserProperty(string name, string value)
        {
            s_impl?.SetUserProperty(name, value);
        }

        public static void TrackAdImpression(string adPlatform, string adSource, string adFormat, string adUnitName, double revenue, string currency = "USD", string revenuePrecision = null, string placement = null)
        {
            s_impl?.TrackAdImpression(adPlatform, adSource, adFormat, adUnitName, revenue, currency, revenuePrecision, placement);
        }

        public static void TrackPurchase(string productId, double price, string currency, string transactionId, string storeEnvironment)
        {
            s_impl?.TrackPurchase(productId, price, currency, transactionId, storeEnvironment);
        }
    }

    /// <summary>
    ///     Centralized Firebase initialization manager.
    ///     Delegates to implementation when available.
    /// </summary>
    internal static class FirebaseCoreManager
    {
        const string Tag = "[Palette:FirebaseCore]";

        private static IFirebaseCoreManager s_impl;

        internal static void RegisterImpl(IFirebaseCoreManager impl)
        {
            s_impl = impl;
            PaletteLog.Vital($"{Tag} Implementation registered");
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseCore, AdapterDiagnosticStatus.Registered,
                "registered", "Implementation registered");
        }

        public static bool IsInitializing => s_impl?.IsInitializing ?? false;
        public static bool IsInitialized => s_impl?.IsInitialized ?? false;
        public static bool IsAvailable => s_impl?.IsAvailable ?? false;

        public static void Initialize(Action<bool> onReady)
        {
            if (s_impl != null)
                s_impl.Initialize(onReady);
            else
            {
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseCore, AdapterDiagnosticStatus.Unavailable,
                    "not_installed", "Firebase Core implementation not installed");
                onReady?.Invoke(false);
            }
        }
    }
}
