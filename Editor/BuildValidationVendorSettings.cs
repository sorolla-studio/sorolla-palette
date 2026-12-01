using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public static partial class BuildValidator
    {
        internal static void CheckMaxSettings(List<ValidationResult> results)
        {
#if SOROLLA_MAX_INSTALLED
            int findingsBefore = results.Count;

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
            {
                results.Add(Skipped(ReadinessChecks.MaxSettings,
                    "Select Android or iOS to check AppLovin MAX settings"));
                return;
            }

            MaxSettingsSanitizer.SyncEmbeddedSdkKey();
            MaxSettingsSanitizer.DisableConsentFlow();

            if (!MaxSettingsSanitizer.IsSdkKeyConfigured())
            {
                results.Add(Error(
                    ReadinessChecks.MaxSettings,
                    "AppLovin MAX SDK key auto-sync failed.\n" +
                    "  The shared publisher key could not be written to AppLovinSettings, which lives in " +
                    "Assets/MaxSdk/Resources/AppLovinSettings.asset.\n" +
                    "  Ads cannot initialize without it, and the sync has already retried this pass.",
                    "Open AppLovin > Integration Manager and set SDK Key to exactly:\n" +
                    $"  {PaletteConstants.MaxSdkKey}"));
                return;
            }

            if (!MaxSettingsSanitizer.IsConsentFlowDisabled())
            {
                results.Add(Error(
                    ReadinessChecks.MaxSettings,
                    "AppLovin's consent flow could not be turned off.\n" +
                    "  Palette shows the Google consent form and the iOS tracking prompt itself. With AppLovin's " +
                    "flow on, players would get a second consent flow and AppLovin's \"Terms and Privacy " +
                    "Policy\" alert.\n" +
                    "  The setting lives in ProjectSettings/AppLovinInternalSettings.json, and turning it off " +
                    "has already been retried this pass.",
                    "Open AppLovin > Integration Manager and untick \"Enable MAX Terms and Privacy Policy Flow\"."));
                return;
            }

            var config = Resources.Load<SorollaConfig>("SorollaConfig");

            bool activeIsIos = EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS;
            string platformName = activeIsIos ? "iOS" : "Android";
            string switchHint = $", or switch Build Settings to {(activeIsIos ? "Android" : "iOS")} " +
                                $"if this game does not ship on {platformName}";

            ValidationResult adMob = GradeMaxAdMobAppId(
                MaxSettingsSanitizer.GetAdMobAppId(activeIsIos), platformName, switchHint);
            if (adMob != null)
                results.Add(adMob);

            var missing = new List<string>();
            foreach ((string format, PlatformAdUnitId unit) in new[]
                     {
                         ("Rewarded", config?.rewardedAdUnit),
                         ("Interstitial", config?.interstitialAdUnit),
                     })
            {
                if (string.IsNullOrEmpty(activeIsIos ? unit?.ios : unit?.android)) missing.Add(format);
            }

            if (missing.Count > 0)
            {
                results.Add(Error(
                    ReadinessChecks.MaxSettings,
                    $"MAX ad unit IDs missing for {platformName} in SorollaConfig: {string.Join(", ", missing)}.\n" +
                    "  Every ad call for a missing format fails to load; banner units are not checked (optional format).",
                    $"Enter the AppLovin MAX ad unit IDs for {platformName} below{switchHint}"));
            }

            if (results.Count == findingsBefore)
                results.Add(Valid(ReadinessChecks.MaxSettings, "MAX settings synced"));
#else
            results.Add(Skipped(ReadinessChecks.MaxSettings, "MAX not installed"));
#endif
        }

        internal static ValidationResult GradeMaxAdMobAppId(string adMobAppId, string platformName, string switchHint)
        {
            if (adMobAppId == null)
            {
                return Unverifiable(
                    ReadinessChecks.MaxSettings,
                    $"Could not read the AdMob {platformName} application id from AppLovinSettings.\n" +
                    "  The property is missing on this AppLovin version, so the AdMob id the Google consent form needs " +
                    "could not be checked either way.",
                    "Confirm the AdMob App ID field in AppLovin Integration Manager, then copy this report " +
                    "to Sorolla if the row does not clear");
            }

            return adMobAppId.Length == 0
                ? Error(
                    ReadinessChecks.MaxSettings,
                    $"AdMob application id for {platformName} is empty in AppLovinSettings.\n" +
                    "  The Google consent form (UMP) cannot load without it, so no consent " +
                    "is collected and ads do not serve.",
                    $"Request the AdMob {platformName} app id (ca-app-pub-…~…) for this game from Sorolla ops - " +
                    "it is created in Sorolla's AdMob account - then open the AppLovin Integration Manager " +
                    $"window and paste it into the \"App ID ({platformName})\" field under the Google Ad Manager " +
                    $"row of the Mediated Networks list (AppLovin puts the AdMob app id there){switchHint}")
                : null;
        }

        static void CheckAdjustSettings(List<ValidationResult> results, Dictionary<string, object> dependencies)
        {
            if (!SorollaSettings.IsConfigured || SorollaSettings.IsPrototype)
            {
                results.Add(Skipped(ReadinessChecks.AdjustSettings, "Adjust not required"));
                return;
            }

            if (!SdkDetector.IsInstalled(SdkId.Adjust))
            {
                results.Add(Skipped(ReadinessChecks.AdjustSettings, "Adjust not installed"));
                return;
            }

            var config = Resources.Load<SorollaConfig>("SorollaConfig");
            if (config == null)
            {
                results.Add(Warning(
                    ReadinessChecks.AdjustSettings,
                    "SorollaConfig not found - cannot validate Adjust app token",
                    "Create config via Assets > Create > Palette > Config"));
                return;
            }

            SdkConfigDetector.ConfigStatus adjustStatus = SdkConfigDetector.GetAdjustStatus(config);
            if (adjustStatus == SdkConfigDetector.ConfigStatus.NotConfigured)
            {
                results.Add(Error(
                    ReadinessChecks.AdjustSettings,
                    "Adjust app token is not configured!\n" +
                    "  Attribution tracking will not work without a valid app token.\n" +
                    "  The token is per game and created in Sorolla's Adjust account - never copy another game's token.",
                    "Request this game's Adjust app token from Sorolla ops, then enter it below"));
            }
            else
            {
                results.Add(Valid(ReadinessChecks.AdjustSettings, "Adjust app token OK"));
            }

            if (dependencies.ContainsKey("com.unity.purchasing") && string.IsNullOrEmpty(config.adjustPurchaseEventToken))
            {
                results.Add(Warning(
                    ReadinessChecks.AdjustSettings,
                    "Unity IAP is installed but SorollaConfig has no Adjust purchase event token.\n" +
                    "  Purchases will track everywhere else and send no revenue event to Adjust.",
                    "Adjust dashboard > this app > All Settings > Events: add a revenue/\"Purchase\" event and paste its 6-character event token below"));
            }
        }

        static void CheckEdm4uSettings(List<ValidationResult> results)
        {
            bool hasIssues = false;

            var duplicates = Edm4uSanitizer.DetectDuplicateInstallations();
            if (duplicates.Count > 0)
            {
                hasIssues = true;
                results.AddRange(duplicates.Select(dup => Warning(
                    ReadinessChecks.Edm4uSettings,
                    dup,
                    "Remove duplicate EDM4U from Assets/ folder")));
            }

            ValidationResult gradleCheck = CheckEdm4uGradleMode();
            if (gradleCheck != null)
            {
                hasIssues = true;
                results.Add(gradleCheck);
            }

            if (!hasIssues)
                results.Add(Valid(ReadinessChecks.Edm4uSettings, "EDM4U settings OK"));
        }

        static ValidationResult CheckEdm4uGradleMode()
        {
            Type settingsType = null;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                settingsType = assembly.GetType("GooglePlayServices.SettingsDialog");
                if (settingsType != null)
                    break;
            }

            if (settingsType == null)
                return null;

            try
            {
                const BindingFlags staticFlags = BindingFlags.Public | BindingFlags.Static;
                PropertyInfo mainTemplateProp = settingsType.GetProperty("PatchMainTemplateGradle", staticFlags);

                if (mainTemplateProp != null && !(bool)mainTemplateProp.GetValue(null))
                {
                    return Warning(
                        ReadinessChecks.Edm4uSettings,
                        "EDM4U not configured for Gradle templates.\n" +
                        "  This causes Java 17+ compatibility errors on Android resolve.\n" +
                        "  Unity 6+ requires Gradle template mode.",
                        "Allow the next domain reload to reapply EDM4U Gradle settings");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{Tag} Could not check EDM4U Gradle mode: {e.Message}");
            }

            return null;
        }
    }
}
