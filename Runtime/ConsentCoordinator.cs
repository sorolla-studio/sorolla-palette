using Sorolla.Palette.Adapters;
using Sorolla.Palette.ATT;

namespace Sorolla.Palette
{
    internal static class ConsentCoordinator
    {
        internal readonly struct ConsentSignals
        {
            public readonly bool Analytics;
            public readonly bool AdStorage;
            public readonly bool AdPersonalization;
            public readonly bool AdvertiserTracking;

            public ConsentSignals(bool analytics, bool adStorage, bool adPersonalization, bool advertiserTracking)
            {
                Analytics = analytics;
                AdStorage = adStorage;
                AdPersonalization = adPersonalization;
                AdvertiserTracking = advertiserTracking;
            }
        }

        internal static ConsentSignals Resolve(Adapters.ConsentStatus gdpr, bool adPurposes, ATTBridge.AuthorizationStatus att, bool adsPresent)
        {
            bool analytics = gdpr != Adapters.ConsentStatus.Denied;
            bool adStorage = adsPresent && (gdpr == Adapters.ConsentStatus.Obtained || gdpr == Adapters.ConsentStatus.NotApplicable);
            bool adPersonalization = adStorage && adPurposes && att == ATTBridge.AuthorizationStatus.Authorized;
            bool advertiserTracking =
                (gdpr == Adapters.ConsentStatus.Obtained || gdpr == Adapters.ConsentStatus.NotApplicable)
                && adPurposes && att == ATTBridge.AuthorizationStatus.Authorized;
            return new ConsentSignals(analytics, adStorage, adPersonalization, advertiserTracking);
        }

#if SOROLLA_MAX_ENABLED && APPLOVIN_MAX_INSTALLED
        const bool AdsPresent = true;
#else
        const bool AdsPresent = false;
#endif

        internal static Adapters.ConsentStatus Status { get; private set; } =
#if SOROLLA_MAX_ENABLED && APPLOVIN_MAX_INSTALLED
            Adapters.ConsentStatus.Unknown;
#else
            Adapters.ConsentStatus.NotApplicable;
#endif

        internal static bool AdPurposesGranted { get; private set; } = true;

        internal static bool GrantsAdPurposes(bool tcStringPresent, string purposeConsents) =>
            !tcStringPresent || (Granted(purposeConsents, 1) && Granted(purposeConsents, 3)
                && Granted(purposeConsents, 4) && Granted(purposeConsents, 7));

        static bool Granted(string purposeConsents, int purpose) =>
            purposeConsents != null && purposeConsents.Length >= purpose && purposeConsents[purpose - 1] == '1';

        internal static ConsentSignals ResolveCurrent(ATTBridge.AuthorizationStatus att) => Resolve(Status, AdPurposesGranted, att, AdsPresent);

        internal static Adapters.ConsentStatus Refresh()
        {
#if SOROLLA_MAX_ENABLED && APPLOVIN_MAX_INSTALLED
            bool readable = IabTcf.Read(out bool tcStringPresent, out int gdprApplies, out string purposeConsents);
            Status = FromTcfRecord(readable, tcStringPresent, gdprApplies, purposeConsents);
            AdPurposesGranted = GrantsAdPurposes(tcStringPresent, purposeConsents);
            string record = readable
                ? $"tcString={(tcStringPresent ? "present" : "absent")}, gdprApplies={(gdprApplies < 0 ? "unset" : gdprApplies.ToString())}"
                : "record unreadable";
            PaletteLog.Vital($"[Palette] ConsentStatus: {Status} ({record})");
#endif
            return Status;
        }

        internal static Adapters.ConsentStatus FromTcfRecord(bool readable, bool tcStringPresent, int gdprApplies, string purposeConsents)
        {
            if (!readable) return Adapters.ConsentStatus.Unknown;
            if (tcStringPresent)
                return !string.IsNullOrEmpty(purposeConsents) && purposeConsents[0] == '1'
                    ? Adapters.ConsentStatus.Obtained
                    : Adapters.ConsentStatus.Denied;
            if (gdprApplies == 1) return Adapters.ConsentStatus.Required;
            if (gdprApplies == 0) return Adapters.ConsentStatus.NotApplicable;
            return Adapters.ConsentStatus.Unknown;
        }

        internal static void ApplyConsent(ConsentSignals s, bool initial)
        {
            if (initial)
                Palette.SafeInit("GameAnalytics", () => GameAnalyticsAdapter.Initialize(s.Analytics, Palette.VerboseLogging));
            else
                GameAnalyticsAdapter.UpdateConsent(s.Analytics);

#if SOROLLA_FACEBOOK_ENABLED
            if (initial)
                Palette.SafeInit("Facebook", () => FacebookAdapter.Initialize(s.AdvertiserTracking));
            else
                FacebookAdapter.UpdateConsent(s.AdvertiserTracking);
#endif

#if FIREBASE_ANALYTICS_INSTALLED
            if (initial)
                Palette.SafeInit("Firebase Analytics", () => FirebaseAdapter.Initialize(adStorageConsent: s.AdStorage, adPersonalizationConsent: s.AdPersonalization, analyticsConsent: s.Analytics, verboseLogging: Palette.VerboseLogging));
            else
                FirebaseAdapter.UpdateConsent(adStorageConsent: s.AdStorage, adPersonalizationConsent: s.AdPersonalization, analyticsConsent: s.Analytics);
#endif

#if SOROLLA_ADJUST_ENABLED && ADJUST_SDK_INSTALLED
            if (!initial)
                AdjustAdapter.UpdateConsent(s.AdStorage);
#endif

#if SOROLLA_MAX_ENABLED && APPLOVIN_MAX_INSTALLED
            if (!initial)
                MaxAdapter.UpdateConsent(s.AdStorage);
#endif

            SorollaDiagnostics.RecordConsentSignals(adStorage: s.AdStorage, adPersonalization: s.AdPersonalization, adUserData: s.AdPersonalization, analyticsStorage: s.Analytics);
        }

        internal static bool AdPersonalizationAllowed(bool adConsent) =>
            adConsent && ATTBridge.GetStatus() == ATTBridge.AuthorizationStatus.Authorized;

        internal static string GdprString(Adapters.ConsentStatus status) => status switch
        {
            Adapters.ConsentStatus.Obtained => "obtained",
            Adapters.ConsentStatus.Denied => "denied",
            Adapters.ConsentStatus.NotApplicable => "not_applicable",
            Adapters.ConsentStatus.Required => "required",
            _ => "unknown",
        };
    }
}
