using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    [InitializeOnLoad]
    static class SdkVersionSync
    {
        static SdkVersionSync()
        {
            EditorApplication.delayCall += SyncVersions;
        }

        static void SyncVersions()
        {
            ManifestManager.ModifyManifest((manifest, _) =>
            {
                if (!manifest.TryGetValue("dependencies", out var depsObj) ||
                    depsObj is not Dictionary<string, object> deps)
                    return false;

                var updates = new Dictionary<string, string>();

                foreach (SdkInfo sdk in SdkRegistry.All.Values)
                {
                    if (!deps.TryGetValue(sdk.PackageId, out var currentValue))
                        continue;

                    string expected = sdk.DependencyValue;
                    if (string.IsNullOrEmpty(expected))
                        continue;

                    string current = currentValue?.ToString() ?? "";
                    if (current == expected)
                        continue;

                    bool semverPinned = string.IsNullOrEmpty(sdk.InstallUrl);
                    if (semverPinned && !IsNewerVersion(expected, current))
                        continue;

                    updates[sdk.PackageId] = expected;
                    Debug.Log($"[Palette] Updating {sdk.Name}: {current} → {expected}");
                }

                if (updates.Count == 0)
                    return false;

                if (updates.Keys.Any(k => k.StartsWith("com.google.firebase")))
                    SdkInstaller.ClearFirebasePackageCache();

                foreach (var (key, value) in updates)
                    deps[key] = value;

                Debug.Log($"[Palette] Updated {updates.Count} package(s) to latest versions.");
                return true;
            });
        }

        static bool IsNewerVersion(string latest, string installed)
        {
            try
            {
                var latestParts = latest.Split('.');
                var installedParts = installed.Split('.');

                for (int i = 0; i < Mathf.Min(latestParts.Length, installedParts.Length); i++)
                {
                    if (int.TryParse(latestParts[i], out var latestNum) &&
                        int.TryParse(installedParts[i], out var installedNum))
                    {
                        if (latestNum > installedNum) return true;
                        if (latestNum < installedNum) return false;
                    }
                }

                return latestParts.Length > installedParts.Length;
            }
            catch
            {
                return false;
            }
        }
    }
}
