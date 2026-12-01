namespace Sorolla.Palette
{
    internal struct SorollaQaState
    {
        public string SdkVersion;
        public string Mode;
        public bool DevelopmentBuild;
        public bool BridgeArmed;
        public bool Ready;
        public string Verdict;
        internal string DeviceWallClock;

        public string ApplicationId;
        public string Platform;
        public string AppVersion;
        public string BuildGuid;

        public string ConsentStatus;
        public string ConsentGeography;
        public string Att;
        public bool ConsentSignalsKnown;
        public bool AdStorageConsent;
        public bool AdPersonalizationConsent;
        public bool AdUserDataConsent;
        public bool AnalyticsStorageConsent;
        public bool TcStringPresent;
        public string PurposeConsents;

        public string RemoteConfigStatus;
        public bool RemoteConfigFetchSeen;
        public bool RemoteConfigFetchSuccess;
        public SorollaQaRcValue[] RemoteConfigValues;

        public string MaxAdapter;
        public string AdjustAdapter;
        public string FirebaseAdapter;
        public string GameAnalyticsAdapter;
        public string FacebookAdapter;
        internal bool CrashlyticsReady;
        internal string CrashlyticsOutcome;

        public bool AdvertisingIdPresent;
        public bool AdvertisingIdZeroed;
        public bool AdjustAdidPresent;
        public string AttributionNetwork;
        public string AdjustEnvironment;
        public bool FacebookAttEnabled;
        public bool FacebookAttApplied;

        public bool InterstitialLoaded;
        public bool InterstitialCompleted;
        public bool RewardedLoaded;
        public bool RewardedCompleted;
        public bool AdRevenueSeen;

        public SorollaQaEvent[] Events;

        public bool IapTrackingAttached;
        public bool IapAttachAttempted;
        public int IapPurchaseCount;
        public int IapDuplicateCount;
        public string IapVerification;
        public PurchaseVerificationState IapVerificationState;
        public string IapLastIssue;

        public int SdkWarningCount;
        public int SdkErrorCount;
        public string LastSdkError;
    }

    internal struct SorollaQaRcValue
    {
        public string Key;
        public string Value;
        public string Source;
    }

    internal struct SorollaQaEvent
    {
        public string Name;
        public int Count;
        public SorollaDiagnosticPayloadLine[] LastParams;
    }
}
