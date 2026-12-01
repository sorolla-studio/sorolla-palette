using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public static partial class BuildValidator
    {
        static void CheckFacebookPlatformConfig(List<ValidationResult> results)
        {
            ReadinessCheck category = ReadinessChecks.FacebookPlatformConfig;

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
            {
                results.Add(Skipped(category, "Select Android or iOS to check Facebook platform configuration"));
                return;
            }

            if (!SdkDetector.IsInstalled(SdkId.Facebook))
            {
                results.Add(Skipped(category, "Facebook not installed"));
                return;
            }

            if (!SdkConfigDetector.TryGetFacebookCredentials(out string appId, out string clientToken))
            {
                results.Add(GradeFacebookPlatform(false, default, null));
                return;
            }

            FacebookPlatformValidator.EnsureChecked(appId, clientToken);
            FacebookPlatformValidator.ProbeResult probe = FacebookPlatformValidator.Current;
            results.Add(GradeFacebookPlatform(true, probe.State, probe.Detail));
        }

        internal static ValidationResult GradeFacebookPlatform(
            bool hasCredentials,
            FacebookPlatformValidator.ProbeState state,
            string detail)
        {
            ReadinessCheck category = ReadinessChecks.FacebookPlatformConfig;

            if (!hasCredentials)
            {
                return Error(
                    category,
                    "Facebook app id / client token are not set in FacebookSettings.asset.\n" +
                    "  Facebook init fails; analytics and attribution never reach Facebook.",
                    "Enter the app id + client token from the Facebook developer console in FacebookSettings.asset");
            }

            if (state == FacebookPlatformValidator.ProbeState.NotStarted ||
                state == FacebookPlatformValidator.ProbeState.Pending)
            {
                return Unverifiable(category, "Checking Facebook app platform registration...");
            }

            switch (state)
            {
                case FacebookPlatformValidator.ProbeState.Unreachable:
                    return Unverifiable(category, detail,
                        "Retry from a network that can reach graph.facebook.com, then click Refresh");

                case FacebookPlatformValidator.ProbeState.PlatformMissing:
                    return Error(category, detail, "FB console -> Settings -> Basic -> Add Platform");

                case FacebookPlatformValidator.ProbeState.CredentialInvalid:
                    return Error(category, detail,
                        "Compare the app id + client token in FacebookSettings.asset (Edit on the Facebook " +
                        "group header) against the Facebook developer console");

                case FacebookPlatformValidator.ProbeState.Verified:
                    return Valid(category, detail);

                default:
                    return Unverifiable(category,
                        $"The Facebook platform probe returned an unrecognised state ({state}).\n" +
                        "  Nothing about the Facebook app registration was established.",
                        ReadinessEvaluator.NoResultAction);
            }
        }
    }
}
