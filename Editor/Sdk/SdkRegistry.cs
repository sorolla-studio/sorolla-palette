using System.Collections.Generic;

namespace Sorolla.Palette.Editor
{
    public enum SdkId
    {
        GameAnalytics,
        Facebook,
        AppLovinMAX,
        Adjust,
        ExternalDependencyManager,
        FirebaseApp,
        FirebaseAnalytics,
        FirebaseCrashlytics,
        FirebaseRemoteConfig
    }

    public enum SdkRequirement
    {
        Core,
        PrototypeOnly,
        FullOnly,
        FullRequired,
        Optional
    }

    public readonly struct SdkInfo
    {
        public readonly SdkId Id;
        public readonly string Name;
        public readonly string PackageId;
        public readonly string Version;
        public readonly string InstallUrl;
        public readonly string Scope;
        public readonly string[] DetectionAssemblies;
        public readonly string[] DetectionTypes;
        public readonly SdkRequirement Requirement;

        public SdkInfo(
            SdkId id,
            string name,
            string packageId,
            SdkRequirement requirement,
            string[] detectionAssemblies,
            string[] detectionTypes,
            string version = null,
            string installUrl = null,
            string scope = null)
        {
            Id = id;
            Name = name;
            PackageId = packageId;
            Requirement = requirement;
            DetectionAssemblies = detectionAssemblies;
            DetectionTypes = detectionTypes;
            Version = version;
            InstallUrl = installUrl;
            Scope = scope;
        }

        public string DependencyValue => !string.IsNullOrEmpty(InstallUrl) ? InstallUrl : Version;

        public bool IsRequiredFor(bool isPrototype) => Requirement switch
        {
            SdkRequirement.Core => true,
            SdkRequirement.PrototypeOnly => isPrototype,
            SdkRequirement.FullOnly => !isPrototype,
            SdkRequirement.FullRequired => !isPrototype,
            _ => false
        };

        public bool ShouldUninstallFor(bool isPrototype) => Requirement switch
        {
            SdkRequirement.PrototypeOnly => !isPrototype,
            SdkRequirement.FullOnly => isPrototype,
            _ => false
        };
    }

    public static class SdkRegistry
    {
        public const string EDM_VERSION = "1.2.190";
        public const string GA_VERSION = "8.3.1";
        public const string MAX_VERSION = "8.7.1";
        public const string FB_VERSION = "19.0.1";
        public const string FIREBASE_VERSION = "14.2.0";

        public static readonly IReadOnlyDictionary<SdkId, SdkInfo> All = new Dictionary<SdkId, SdkInfo>
        {
            [SdkId.ExternalDependencyManager] = new SdkInfo(
                id: SdkId.ExternalDependencyManager,
                name: "External Dependency Manager",
                packageId: "com.google.external-dependency-manager",
                requirement: SdkRequirement.Core,
                detectionAssemblies: new[] { "Google.JarResolver" },
                detectionTypes: System.Array.Empty<string>(),
                version: EDM_VERSION,
                scope: "com.google.external-dependency-manager"
            ),
            [SdkId.GameAnalytics] = new SdkInfo(
                id: SdkId.GameAnalytics,
                name: "GameAnalytics",
                packageId: "com.gameanalytics.sdk",
                requirement: SdkRequirement.Core,
                detectionAssemblies: new[] { "GameAnalyticsSDK" },
                detectionTypes: new[] { "GameAnalyticsSDK.GameAnalytics, GameAnalyticsSDK" },
                version: GA_VERSION,
                scope: "com.gameanalytics"
            ),
            [SdkId.Facebook] = new SdkInfo(
                id: SdkId.Facebook,
                name: "Facebook",
                packageId: "com.lacrearthur.facebook-sdk-for-unity",
                requirement: SdkRequirement.Core,
                detectionAssemblies: new[] { "Facebook.Unity" },
                detectionTypes: new[] { "Facebook.Unity.FB, Facebook.Unity" },
                installUrl: "https://github.com/LaCreArthur/facebook-unity-sdk-upm.git#" + FB_VERSION
            ),
            [SdkId.AppLovinMAX] = new SdkInfo(
                id: SdkId.AppLovinMAX,
                name: "AppLovin MAX",
                packageId: "com.applovin.mediation.ads",
                requirement: SdkRequirement.FullRequired,
                detectionAssemblies: new[] { "MaxSdk.Scripts", "applovin" },
                detectionTypes: new[] { "MaxSdk, MaxSdk.Scripts", "MaxSdkBase, MaxSdk.Scripts" },
                version: MAX_VERSION,
                scope: "com.applovin"
            ),
            [SdkId.Adjust] = new SdkInfo(
                id: SdkId.Adjust,
                name: "Adjust",
                packageId: "com.adjust.sdk",
                requirement: SdkRequirement.FullOnly,
                detectionAssemblies: new[] { "com.adjust.sdk", "adjustsdk.scripts", "adjust" },
                detectionTypes: new[] { "AdjustSdk.Adjust, AdjustSdk.Scripts" },
                installUrl: "https://github.com/adjust/unity_sdk.git?path=Assets/Adjust"
            ),
            [SdkId.FirebaseApp] = new SdkInfo(
                id: SdkId.FirebaseApp,
                name: "Firebase App",
                packageId: "com.google.firebase.app",
                requirement: SdkRequirement.Core,
                detectionAssemblies: new[] { "Firebase.App" },
                detectionTypes: new[] { "Firebase.FirebaseApp, Firebase.App" },
                installUrl: "https://github.com/LaCreArthur/unity-firebase-app.git?path=FirebaseApp#" + FIREBASE_VERSION
            ),
            [SdkId.FirebaseAnalytics] = new SdkInfo(
                id: SdkId.FirebaseAnalytics,
                name: "Firebase Analytics",
                packageId: "com.google.firebase.analytics",
                requirement: SdkRequirement.Core,
                detectionAssemblies: new[] { "Firebase.Analytics" },
                detectionTypes: new[] { "Firebase.Analytics.FirebaseAnalytics, Firebase.Analytics" },
                installUrl: "https://github.com/LaCreArthur/unity-firebase-app.git?path=FirebaseAnalytics#" + FIREBASE_VERSION
            ),
            [SdkId.FirebaseCrashlytics] = new SdkInfo(
                id: SdkId.FirebaseCrashlytics,
                name: "Firebase Crashlytics",
                packageId: "com.google.firebase.crashlytics",
                requirement: SdkRequirement.Core,
                detectionAssemblies: new[] { "Firebase.Crashlytics" },
                detectionTypes: new[] { "Firebase.Crashlytics.Crashlytics, Firebase.Crashlytics" },
                installUrl: "https://github.com/LaCreArthur/unity-firebase-app.git?path=FirebaseCrashlytics#" + FIREBASE_VERSION
            ),
            [SdkId.FirebaseRemoteConfig] = new SdkInfo(
                id: SdkId.FirebaseRemoteConfig,
                name: "Firebase Remote Config",
                packageId: "com.google.firebase.remote-config",
                requirement: SdkRequirement.Core,
                detectionAssemblies: new[] { "Firebase.RemoteConfig" },
                detectionTypes: new[] { "Firebase.RemoteConfig.FirebaseRemoteConfig, Firebase.RemoteConfig" },
                installUrl: "https://github.com/LaCreArthur/unity-firebase-app.git?path=FirebaseRemoteConfig#" + FIREBASE_VERSION
            )
        };

        public static IEnumerable<SdkInfo> GetRequired(bool isPrototype)
        {
            foreach (var sdk in All.Values)
                if (sdk.IsRequiredFor(isPrototype))
                    yield return sdk;
        }

        public static IEnumerable<SdkInfo> GetToUninstall(bool isPrototype)
        {
            foreach (var sdk in All.Values)
                if (sdk.ShouldUninstallFor(isPrototype))
                    yield return sdk;
        }
    }
}
