using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public static partial class BuildValidator
    {
        static void CheckVerboseLogging(List<ValidationResult> results)
        {
            ReadinessCheck category = ReadinessChecks.VerboseLogging;

            var config = Resources.Load<SorollaConfig>("SorollaConfig");
            if (config == null)
            {
                results.Add(Skipped(category, "SorollaConfig not found"));
                return;
            }

            if (config.verboseLogging)
            {
                results.Add(Warning(
                    category,
                    "Verbose Logging is on.\n" +
                    "  Runtime already forces this off in non-development builds, so this is drift hygiene, not a leak risk.",
                    "Untick Verbose Logging below, unless this is a dev/QA build on purpose"));
            }
            else
            {
                results.Add(Valid(category, "verboseLogging off"));
            }
        }

        static void CheckDevelopmentBuildFlag(List<ValidationResult> results)
        {
            ReadinessCheck category = ReadinessChecks.DevelopmentBuild;

            bool anyProfileFlagged = false;
            string profilesDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Library", "BuildProfiles");
            if (Directory.Exists(profilesDir))
            {
                foreach (string path in Directory.GetFiles(profilesDir, "*.asset"))
                {
                    if (!File.ReadAllText(path).Contains("m_Development: 1")) continue;
                    anyProfileFlagged = true;
                    break;
                }
            }

            if (!anyProfileFlagged && !EditorUserBuildSettings.development)
            {
                results.Add(Valid(category, "Development Build off"));
                return;
            }

            results.Add(Warning(
                category,
                "Development Build is enabled.\n" +
                "  A store submission built with Development Build carries debug symbols/profiler hooks and can be rejected or bloat the binary.",
                "Uncheck Development Build in File > Build Settings (or the active Build Profile) before a release build"));
        }

        static void CheckAdjustSandboxMode(List<ValidationResult> results)
        {
            ReadinessCheck category = ReadinessChecks.AdjustSandboxMode;

            if (!SdkDetector.IsInstalled(SdkId.Adjust))
            {
                results.Add(Skipped(category, "Adjust not installed"));
                return;
            }

            var config = Resources.Load<SorollaConfig>("SorollaConfig");
            if (config != null && config.adjustSandboxMode)
            {
                results.Add(Warning(
                    category,
                    "SorollaConfig.adjustSandboxMode is on.\n" +
                    "  Sandbox events are excluded from Adjust's live dashboards/attribution - must be off before store submission.",
                    "Untick the Sandbox Mode box below, unless you are verifying right now that events reach Adjust"));
            }
            else
            {
                results.Add(Valid(category, "Adjust sandbox mode off"));
            }
        }

        static void CheckAndroidKeystore(List<ValidationResult> results)
        {
            ReadinessCheck category = ReadinessChecks.AndroidKeystore;

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                results.Add(Skipped(category, "not an Android build target"));
                return;
            }

            string keystoreName = PlayerSettings.Android.keystoreName;
            if (string.IsNullOrEmpty(keystoreName) || !File.Exists(keystoreName))
            {
                results.Add(Warning(
                    category,
                    "No release keystore configured in Player Settings (or the configured file is missing).\n" +
                    "  A build signed with the debug/auto keystore is rejected by Play Console as a production release.",
                    "Set a release keystore in Player Settings > Publishing Settings > Keystore Manager"));
            }
            else
            {
                results.Add(Valid(category, "Android keystore configured"));
            }
        }

        static void CheckAddressablesContent(List<ValidationResult> results, Dictionary<string, object> dependencies)
        {
            ReadinessCheck category = ReadinessChecks.AddressablesContent;

            if (!dependencies.ContainsKey("com.unity.addressables"))
            {
                results.Add(Skipped(category, "Addressables not installed"));
                return;
            }

            bool hasAddressablesData = Directory.Exists(Path.Combine(Application.dataPath, "AddressableAssetsData"));
            bool hasLinkXml = Directory.Exists(Application.dataPath) &&
                               Directory.GetFiles(Application.dataPath, "link.xml", SearchOption.AllDirectories).Length > 0;

            if (!hasAddressablesData || !hasLinkXml)
            {
                var missing = new List<string>();
                if (!hasAddressablesData) missing.Add("Assets/AddressableAssetsData");
                if (!hasLinkXml) missing.Add("a link.xml");

                results.Add(Warning(
                    category,
                    $"Addressables is installed but {string.Join(" and ", missing)} {(missing.Count > 1 ? "are" : "is")} missing.\n" +
                    "  Addressables groups won't build, or IL2CPP will strip types reachable only via Addressables.",
                    "Build Addressables content (Window > Asset Management > Addressables > Groups > Build) and generate a link.xml for IL2CPP stripping protection"));
            }
            else
            {
                results.Add(Valid(category, "Addressables content present"));
            }
        }

        static readonly Regex SdkTagPattern = new Regex(@"#v\d+\.\d+\.\d+$");

        static void CheckSdkPin(List<ValidationResult> results, Dictionary<string, object> dependencies)
        {
            ReadinessCheck category = ReadinessChecks.SdkPin;

            if (!dependencies.TryGetValue("com.sorolla.sdk", out object sdkRefObj))
            {
                results.Add(Skipped(category, "com.sorolla.sdk is an embedded/local package - no manifest pin to check"));
                return;
            }

            string sdkRef = sdkRefObj?.ToString() ?? "";
            bool isTagPinned = SdkTagPattern.IsMatch(sdkRef);

            if (isTagPinned)
            {
                results.Add(Valid(category, $"com.sorolla.sdk pinned to {sdkRef.Split('#').Last()}"));
            }
            else
            {
                results.Add(Warning(
                    category,
                    $"com.sorolla.sdk is not pinned to a #vX.Y.Z tag in manifest.json (current: {sdkRef}).\n" +
                    "  master/hash pins are normal for dev/QA but make a release build irreproducible.",
                    "Pin com.sorolla.sdk to a published tag (e.g. #v4.0.0) before a release build"));
            }
        }
    }
}
