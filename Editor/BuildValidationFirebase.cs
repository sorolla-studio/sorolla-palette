using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace Sorolla.Palette.Editor
{
    public static partial class BuildValidator
    {
        static void CheckFirebaseCoherence(List<ValidationResult> results, Dictionary<string, object> dependencies)
        {
            var firebaseModules = new[]
            {
                SdkId.FirebaseAnalytics,
                SdkId.FirebaseCrashlytics,
                SdkId.FirebaseRemoteConfig,
            };

            bool hasFirebaseApp = dependencies.ContainsKey(SdkRegistry.All[SdkId.FirebaseApp].PackageId);
            var installedModules = firebaseModules
                .Where(id => dependencies.ContainsKey(SdkRegistry.All[id].PackageId))
                .Select(id => SdkRegistry.All[id].Name)
                .ToList();

            if (installedModules.Count > 0 && !hasFirebaseApp)
            {
                results.Add(Error(
                    ReadinessChecks.FirebaseCoherence,
                    $"Firebase modules installed without FirebaseApp:\n  {string.Join(", ", installedModules)}",
                    "Install com.google.firebase.app or remove Firebase modules"));
            }
            else if (HasAnyFirebaseModule(dependencies))
            {
                results.Add(Valid(ReadinessChecks.FirebaseCoherence, "Firebase modules OK"));
            }
            else
            {
                results.Add(Skipped(ReadinessChecks.FirebaseCoherence, "Firebase not installed"));
            }
        }

        static void CheckFirebaseConfigFiles(List<ValidationResult> results, Dictionary<string, object> dependencies)
        {
            ReadinessCheck gate = FirebaseConfigGate();
            if (gate == null)
                return;

            results.Add(!HasAnyFirebaseModule(dependencies)
                ? Skipped(gate, "Firebase not installed, config check skipped")
                : gate == ReadinessChecks.FirebaseConfigAndroid
                    ? CheckAndroidConfig()
                    : CheckIosConfig());
        }

        internal static ReadinessCheck FirebaseConfigGate() =>
            EditorUserBuildSettings.activeBuildTarget switch
            {
                BuildTarget.Android => ReadinessChecks.FirebaseConfigAndroid,
                BuildTarget.iOS => ReadinessChecks.FirebaseConfigIos,
                _ => null,
            };

        static readonly SdkId[] s_firebaseModules =
        {
            SdkId.FirebaseApp,
            SdkId.FirebaseAnalytics,
            SdkId.FirebaseCrashlytics,
            SdkId.FirebaseRemoteConfig,
        };

        internal static bool HasAnyFirebaseModule(Dictionary<string, object> dependencies) =>
            s_firebaseModules.Any(id => dependencies.ContainsKey(SdkRegistry.All[id].PackageId));

        static ValidationResult CheckAndroidConfig()
        {
            ReadinessCheck category = ReadinessChecks.FirebaseConfigAndroid;
            List<string> candidates = SdkConfigDetector.FirebaseAndroidConfigPaths();
            if (candidates.Count == 0)
                return MissingConfig(category,
                    "Assets/google-services.json not found.\n" +
                    "  Firebase Android (Analytics/Crashlytics/Remote Config) will fail to initialize on this platform.",
                    "Download from Firebase Console > Project Settings > Android app and place in Assets/");
            if (candidates.Count > 1)
                return Unverifiable(category,
                    $"Multiple google-services.json files found - cannot determine which one ships:\n  {string.Join("\n  ", candidates)}",
                    "Keep exactly one google-services.json (in Assets/) so the active app's config is unambiguous.");

            if (!TryReadFile(candidates[0], out string json, out ValidationResult readError, category))
                return readError;

            string appId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            switch (FirebaseConfigMatch.MatchAndroid(json, appId, out IReadOnlyCollection<string> found))
            {
                case FirebaseConfigMatchResult.Match:
                    return Valid(category, $"google-services.json matches the Android application id ({appId}).");
                case FirebaseConfigMatchResult.Mismatch:
                    return Error(category,
                        "google-services.json is for a different app (wrong google-services.json copied in?).\n" +
                        $"  Android application id: {appId}\n" +
                        $"  Config package name(s): {(found.Count == 0 ? "(none found)" : string.Join(", ", found))}",
                        "Download the google-services.json for THIS app from Firebase Console > Project Settings, or correct the Android application id.");
                default:
                    return Unverifiable(category,
                        $"{candidates[0]} could not be parsed as a google-services.json.",
                        "Re-download the file from Firebase Console; it may be truncated or the wrong file.");
            }
        }

        static ValidationResult CheckIosConfig()
        {
            ReadinessCheck category = ReadinessChecks.FirebaseConfigIos;
            List<string> candidates = SdkConfigDetector.FirebaseIosConfigPaths();
            if (candidates.Count == 0)
                return MissingConfig(category,
                    "GoogleService-Info.plist not found.\n" +
                    "  Firebase iOS (Analytics/Crashlytics/Remote Config) will fail to initialize on this platform.",
                    "Download from Firebase Console > Project Settings > iOS app and place in Assets/");
            if (candidates.Count > 1)
                return Unverifiable(category,
                    $"Multiple GoogleService-Info.plist files found - cannot determine which one ships:\n  {string.Join("\n  ", candidates)}",
                    "Keep exactly one GoogleService-Info.plist so the active app's config is unambiguous.");

            if (!TryReadFile(candidates[0], out string plist, out ValidationResult readError, category))
                return readError;

            string bundleId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);
            switch (FirebaseConfigMatch.MatchIos(plist, bundleId, out string found))
            {
                case FirebaseConfigMatchResult.Match:
                    return Valid(category, $"GoogleService-Info.plist matches the iOS bundle id ({bundleId}).");
                case FirebaseConfigMatchResult.Mismatch:
                    return Error(category,
                        "GoogleService-Info.plist is for a different app (wrong GoogleService-Info.plist copied in?).\n" +
                        $"  iOS bundle id: {bundleId}\n" +
                        $"  Config BUNDLE_ID: {found ?? "(none found)"}",
                        "Download the GoogleService-Info.plist for THIS app from Firebase Console > Project Settings, or correct the iOS bundle id.");
                default:
                    return Unverifiable(category,
                        $"{candidates[0]} could not be parsed as a GoogleService-Info.plist.",
                        "Re-download the file from Firebase Console; it may be truncated or the wrong file.");
            }
        }

        static bool TryReadFile(string path, out string contents, out ValidationResult error, ReadinessCheck category)
        {
            error = null;
            try
            {
                contents = File.ReadAllText(path);
                return true;
            }
            catch (Exception e)
            {
                contents = null;
                error = Unverifiable(category, $"Could not read {path}: {e.Message}",
                    "Confirm the file is readable, then re-run validation.");
                return false;
            }
        }

        internal static ValidationResult MissingConfig(ReadinessCheck category, string message, string fix) =>
            Error(category, message, fix);
    }
}
