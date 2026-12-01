using System;
using System.Collections.Generic;
using System.IO;
using Sorolla.Palette.Health;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public static partial class BuildValidator
    {
        public enum ValidationStatus
        {
            Valid,
            Warning,
            Error,
            Unverifiable,
            Skipped,
        }
        const string Tag = "[Palette BuildValidator]";

        const int RequiredJavaVersion = 17;

        static ValidationResult Valid(ReadinessCheck check, string message, string fix = null) =>
            new ValidationResult(ValidationStatus.Valid, message, fix, check);

        static ValidationResult Warning(ReadinessCheck check, string message, string fix = null) =>
            new ValidationResult(ValidationStatus.Warning, message, fix, check);

        static ValidationResult Error(ReadinessCheck check, string message, string fix = null) =>
            new ValidationResult(ValidationStatus.Error, message, fix, check);

        static ValidationResult Unverifiable(ReadinessCheck check, string message, string fix = null) =>
            new ValidationResult(ValidationStatus.Unverifiable, message, fix, check);

        static ValidationResult Skipped(ReadinessCheck check, string message, string fix = null) =>
            new ValidationResult(ValidationStatus.Skipped, message, fix, check);

        static AndroidManifestSanitizer.ManifestDiagnostics _lastManifestDiagnostics;
        static readonly string MainTemplatePath =
            Path.Combine(Application.dataPath, "Plugins", "Android", "mainTemplate.gradle");
        static readonly string LauncherTemplatePath =
            Path.Combine(Application.dataPath, "Plugins", "Android", "launcherTemplate.gradle");
        static readonly string GradlePropertiesPath =
            Path.Combine(Application.dataPath, "Plugins", "Android", "gradleTemplate.properties");
        static readonly string BaseProjectTemplatePath =
            Path.Combine(Application.dataPath, "Plugins", "Android", "baseProjectTemplate.gradle");
        static readonly string[] GradleTemplatePaths = { MainTemplatePath, LauncherTemplatePath };
        static string ManifestPath => Path.Combine(Application.dataPath, "..", "Packages", "manifest.json");

        public static List<ValidationResult> RunAllChecks()
        {
            var results = new List<ValidationResult>();

            var manifest = ReadManifest();
            if (manifest == null)
            {
                results.Add(Error(ReadinessChecks.VersionMismatches,
                    "Packages/manifest.json could not be read as JSON, so no package fact could be checked.",
                    "Open Packages/manifest.json, restore valid JSON (git checkout the file if it is unedited), then Refresh"));
                return results;
            }

            var dependencies = manifest.TryGetValue("dependencies", out object deps)
                ? deps as Dictionary<string, object>
                : new Dictionary<string, object>();

            var registries = manifest.TryGetValue("scopedRegistries", out object regs)
                ? regs as List<object>
                : new List<object>();

            AndroidManifestSanitizer.ManifestDiagnostics manifestDiag = _lastManifestDiagnostics;
            _lastManifestDiagnostics = null;

            Run(results, ReadinessChecks.RequiredSdks, CheckRequiredSdks);
            Run(results, ReadinessChecks.VersionMismatches, r => CheckVersionMismatches(r, dependencies));
            Run(results, ReadinessChecks.ModeConsistency, r => CheckModeConsistency(r, dependencies));
            Run(results, ReadinessChecks.ScopedRegistries, r => CheckScopedRegistries(r, dependencies, registries));
            Run(results, ReadinessChecks.FirebaseCoherence, r => CheckFirebaseCoherence(r, dependencies));
            ReadinessCheck firebaseConfigGate = FirebaseConfigGate();
            if (firebaseConfigGate != null)
                Run(results, firebaseConfigGate, r => CheckFirebaseConfigFiles(r, dependencies));
            Run(results, ReadinessChecks.ConfigSync, r => CheckConfigSync(r, dependencies));
            Run(results, ReadinessChecks.AndroidManifest, r => CheckAndroidManifest(r, manifestDiag));
            Run(results, ReadinessChecks.MaxSettings, CheckMaxSettings);
            Run(results, ReadinessChecks.AdjustSettings, r => CheckAdjustSettings(r, dependencies));
            Run(results, ReadinessChecks.Edm4uSettings, CheckEdm4uSettings);
            Run(results, ReadinessChecks.GradleConfig, CheckGradleConfig, "Java + templates");
            Run(results, ReadinessChecks.GradleConfig, CheckR8AgpConfig, "R8 + AGP");
            Run(results, ReadinessChecks.GameAnalyticsSettings, CheckGameAnalyticsSettings);
            Run(results, ReadinessChecks.FacebookPlatformConfig, CheckFacebookPlatformConfig);
            Run(results, ReadinessChecks.GameAnalyticsCredentialProbe, CheckGameAnalyticsCredential);

            Run(results, ReadinessChecks.VerboseLogging, CheckVerboseLogging);
            Run(results, ReadinessChecks.DevelopmentBuild, CheckDevelopmentBuildFlag);
            Run(results, ReadinessChecks.AdjustSandboxMode, CheckAdjustSandboxMode);
            Run(results, ReadinessChecks.AndroidKeystore, CheckAndroidKeystore);
            Run(results, ReadinessChecks.GradleJavaHome, CheckGradleJavaHome);
            Run(results, ReadinessChecks.GameAnalyticsResourceWhitelist, CheckGameAnalyticsResourceWhitelist);
            Run(results, ReadinessChecks.AddressablesContent, r => CheckAddressablesContent(r, dependencies));
            Run(results, ReadinessChecks.SdkPin, r => CheckSdkPin(r, dependencies));

            return results;
        }

        internal static void Run(List<ValidationResult> results, ReadinessCheck attribution,
            Action<List<ValidationResult>> check, string part = null)
        {
            string name = part == null ? attribution.Label : $"{attribution.Label} ({part})";
            try
            {
                check(results);
            }
            catch (Exception e)
            {
                Debug.LogError($"{Tag} {attribution.Id}{(part == null ? "" : $" [{part}]")} threw: {e}");
                results.Add(Unverifiable(attribution,
                    $"The {name} check failed to run: {e.Message}\n" +
                    "  Evaluation failed here; nothing about the integration itself was proven either way.",
                    ReadinessEvaluator.NoResultAction));
            }
        }

        public static List<string> RunSafeAutoFixes()
        {
            var fixes = new List<string>();

            Repair("AndroidManifest sanitizer", () =>
            {
                AndroidManifestSanitizer.ManifestDiagnostics diag = AndroidManifestSanitizer.SanitizeWithDiagnostics(refreshAssetDatabase: false);
                fixes.AddRange(diag.Fixes);
                _lastManifestDiagnostics = diag;
            });

            Repair("AppLovin MAX SDK key sync", () =>
            {
                if (MaxSettingsSanitizer.SyncEmbeddedSdkKey())
                    fixes.Add("Synced AppLovin MAX SDK key");
            });

            Repair("AppLovin Ad Review", () =>
            {
                if (MaxSettingsSanitizer.EnableQualityService())
                    fixes.Add("Enabled AppLovin Ad Review (Quality Service)");
            });

            Repair("AppLovin consent flow off", () =>
            {
                if (MaxSettingsSanitizer.DisableConsentFlow())
                    fixes.Add("Turned off AppLovin's consent flow");
            });

            Repair("iOS Swift packages", () =>
            {
                if (Edm4uSanitizer.EnableSwiftPackages())
                    fixes.Add("Turned on External Dependency Manager's Swift Package Manager Integration: Firebase reaches iOS only as Swift packages");
            });

            Repair("GameAnalytics whitelist spelling",
                () => fixes.AddRange(FixGameAnalyticsWhitelistSpelling()));

            Repair("GameAnalytics item types", () => fixes.AddRange(FillGameAnalyticsItemTypes()));

            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
            {
                foreach (string templatePath in GradleTemplatePaths)
                {
                    Repair($"{Path.GetFileName(templatePath)} compileOptions", () =>
                    {
                        if (!File.Exists(templatePath)) return;
                        string gradle = File.ReadAllText(templatePath);
                        if (gradle.Contains("VERSION_11") && (gradle.Contains("sourceCompatibility") || gradle.Contains("targetCompatibility")))
                        {
                            gradle = gradle.Replace("VERSION_11", "VERSION_17");
                            File.WriteAllText(templatePath, gradle);
                            fixes.Add($"Upgraded {Path.GetFileName(templatePath)} compileOptions: Java 11 → 17 (required by Firebase/MAX/Kotlin)");
                        }
                    });
                }

#if UNITY_6000_0_OR_NEWER
                Repair("baseProjectTemplate.gradle R8 pin", () =>
                {
                    if (!File.Exists(BaseProjectTemplatePath)) return;
                    string baseGradle = File.ReadAllText(BaseProjectTemplatePath);
                    if (!baseGradle.Contains("com.android.tools:r8")) return;

                    string cleaned = RemoveBuildscriptBlock(baseGradle);
                    if (cleaned == baseGradle) return;

                    File.WriteAllText(BaseProjectTemplatePath, cleaned);
                    fixes.Add("Removed R8 version pin from baseProjectTemplate.gradle - incompatible with AGP 8.x");
                    Debug.Log($"{Tag} Removed R8 pin from baseProjectTemplate.gradle (revert via git if needed)");
                });
#endif

                Repair("gradleTemplate.properties JDK path", () =>
                {
                    if (!File.Exists(GradlePropertiesPath)) return;
                    string props = File.ReadAllText(GradlePropertiesPath);
                    string cleaned = RemoveGradleJavaHomeLines(props);
                    if (cleaned == props) return;

                    File.WriteAllText(GradlePropertiesPath, cleaned);
                    fixes.Add("Removed the hardcoded org.gradle.java.home line from " +
                              "gradleTemplate.properties - that JDK path is machine-local and breaks " +
                              "every other machine's Gradle build");
                    Debug.Log($"{Tag} Removed org.gradle.java.home from gradleTemplate.properties " +
                              "(the JDK home is injected into the generated gradle.properties at build time)");
                });
            }

            Repair("save repaired assets", () =>
            {
                if (fixes.Count > 0)
                    AssetDatabase.SaveAssets();
            });

            return fixes;
        }

        static void Repair(string name, Action repair)
        {
            try
            {
                repair();
            }
            catch (Exception e)
            {
                Debug.LogError($"{Tag} auto-fix '{name}' failed: {e}");
            }
        }

        static Dictionary<string, object> ReadManifest()
        {
            if (!File.Exists(ManifestPath))
            {
                Debug.LogError($"{Tag} manifest.json not found at: {ManifestPath}");
                return null;
            }

            try
            {
                string json = File.ReadAllText(ManifestPath);
                return MiniJson.Deserialize(json) as Dictionary<string, object>;
            }
            catch (Exception e)
            {
                Debug.LogError($"{Tag} Failed to parse manifest.json: {e.Message}");
                return null;
            }
        }

    }

}
