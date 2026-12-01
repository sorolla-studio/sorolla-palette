using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public static partial class BuildValidator
    {
        const string ExpectedConfigPath = "Assets/Resources/SorollaConfig.asset";

        static ValidationResult ConfigSyncIssue(string message, string fix) =>
            !SorollaSettings.IsPrototype
                ? Error(ReadinessChecks.ConfigSync, message, fix)
                : Warning(ReadinessChecks.ConfigSync, message, fix);

        static void CheckConfigSync(List<ValidationResult> results, Dictionary<string, object> dependencies)
        {
            var config = Resources.Load<SorollaConfig>("SorollaConfig");
            if (config == null)
            {
                string[] guids = AssetDatabase.FindAssets("t:SorollaConfig");
                if (guids.Length > 0)
                {
                    string actualPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                    results.Add(ConfigSyncIssue(
                        $"SorollaConfig exists at '{actualPath}', not '{ExpectedConfigPath}'.\n" +
                        "  Resources.Load (and the runtime) cannot find it there, so the SDK silently runs unconfigured.",
                        $"Move the existing asset to {ExpectedConfigPath}, replacing the blank one if opening " +
                        "Tools > Sorolla Palette SDK already created it - the window creates a blank config " +
                        "there, and the misplaced asset's settings do not carry over to it"));
                }
                else
                {
                    results.Add(ConfigSyncIssue(
                        "SorollaConfig not found, so the SDK runs unconfigured.",
                        $"Open Tools > Sorolla Palette SDK - the window creates {ExpectedConfigPath} when it opens"));
                }

                return;
            }

            string configPath = AssetDatabase.GetAssetPath(config);
            if (configPath != ExpectedConfigPath)
            {
                results.Add(ConfigSyncIssue(
                    $"SorollaConfig resolves via Resources.Load but lives at '{configPath}', not the canonical '{ExpectedConfigPath}'.",
                    $"Move the asset to {ExpectedConfigPath}"));
                return;
            }

            results.Add(Valid(ReadinessChecks.ConfigSync, "Config synced"));
        }

        public static List<string> ResolveRequiredPackages()
        {
            var repairs = new List<string>();

            var config = Resources.Load<SorollaConfig>("SorollaConfig");
            if (config == null)
                return repairs;

            if (!SdkDetector.AreAllRequiredInstalled(config.isPrototypeMode))
            {
                string modeName = config.isPrototypeMode ? "Prototype" : "Full";
                Debug.Log($"{Tag} Auto-fixing: Installing missing required SDKs for {modeName} mode...");
                foreach (SdkInfo sdk in SdkInstaller.InstallRequiredSdks(config.isPrototypeMode))
                    repairs.Add($"Added {sdk.Name} to Packages/manifest.json - {modeName} mode requires it " +
                                "(Package Manager is resolving it)");
            }

            foreach (SdkInfo sdk in SdkInstaller.EnsureInstalledRegistries())
                repairs.Add($"Restored the scoped registry for {sdk.Name} ({sdk.Scope}) in " +
                            "Packages/manifest.json");

            if (repairs.Count > 0)
            {
                AssetDatabase.SaveAssets();
                Debug.Log($"{Tag} Config sync issues auto-fixed");
            }

            return repairs;
        }
    }
}
