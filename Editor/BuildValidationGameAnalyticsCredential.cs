using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public static partial class BuildValidator
    {
        static void CheckGameAnalyticsCredential(List<ValidationResult> results)
        {
            ReadinessCheck category = ReadinessChecks.GameAnalyticsCredentialProbe;

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
            {
                results.Add(Skipped(category, "Select Android or iOS to check GameAnalytics credentials"));
                return;
            }

            if (!SdkDetector.IsInstalled(SdkId.GameAnalytics))
            {
                results.Add(Skipped(category, "GameAnalytics not installed"));
                return;
            }

            if (!SdkConfigDetector.TryGetGameAnalyticsCredentials(out string gameKey, out string secretKey))
            {
                results.Add(Skipped(category, "GameAnalytics game key/secret key not set, credential probe skipped"));
                return;
            }

            GameAnalyticsCredentialValidator.EnsureChecked(gameKey, secretKey);
            GameAnalyticsCredentialValidator.ProbeResult probe = GameAnalyticsCredentialValidator.Current;

            switch (probe.State)
            {
                case GameAnalyticsCredentialValidator.ProbeState.NotStarted:
                case GameAnalyticsCredentialValidator.ProbeState.Pending:
                    results.Add(Unverifiable(category, "Checking GameAnalytics credentials..."));
                    break;

                case GameAnalyticsCredentialValidator.ProbeState.Unreachable:
                    results.Add(Unverifiable(category, probe.Detail,
                        "Retry from a network that can reach api.gameanalytics.com, then click Refresh"));
                    break;

                case GameAnalyticsCredentialValidator.ProbeState.CredentialInvalid:
                    results.Add(Error(
                        category,
                        probe.Detail,
                        "Verify GameAnalytics Settings.asset game key + secret key against the GameAnalytics dashboard"));
                    break;

                case GameAnalyticsCredentialValidator.ProbeState.CredentialsValid:
                    results.Add(Valid(category, $"{probe.Detail} (platform registration not verified)",
                        "Confirm the ACTIVE platform is added to this game in the GameAnalytics dashboard - "
                        + "valid keys do not prove the platform exists there, and GameAnalytics accepts events "
                        + "for an unregistered platform."));
                    break;
            }
        }
    }
}
