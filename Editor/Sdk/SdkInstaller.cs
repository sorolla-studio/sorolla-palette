using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public static class SdkInstaller
    {
        const string OpenUpmRegistryName = "package.openupm.com";
        const string OpenUpmRegistryUrl = "https://package.openupm.com";
        const string MaxRegistryName = "AppLovin MAX";
        const string MaxRegistryUrl = "https://unity.packages.applovin.com/";

        internal static bool EnsureRegistryEntry(List<object> scopedRegistries, SdkInfo sdk)
        {
            if (string.IsNullOrEmpty(sdk.Scope)) return false;

            if (sdk.Id != SdkId.AppLovinMAX)
            {
                return ManifestManager.AddOrUpdateRegistryInternal(
                    scopedRegistries,
                    OpenUpmRegistryName,
                    OpenUpmRegistryUrl,
                    new[] { sdk.Scope });
            }

            bool changed = ManifestManager.RemoveScopeFromRegistryInternal(
                scopedRegistries, OpenUpmRegistryUrl, sdk.Scope);
            changed |= ManifestManager.AddOrUpdateRegistryInternal(
                scopedRegistries,
                MaxRegistryName,
                MaxRegistryUrl,
                new[] { sdk.Scope });
            return changed;
        }

        internal static bool EnsureRequiredRegistryEntries(List<object> scopedRegistries, bool isPrototype)
        {
            bool changed = false;
            foreach (SdkInfo sdk in SdkRegistry.GetRequired(isPrototype))
                changed |= EnsureRegistryEntry(scopedRegistries, sdk);
            return changed;
        }

        static bool EnsureRegistry(SdkInfo sdk)
        {
            if (string.IsNullOrEmpty(sdk.Scope)) return false;

            return ManifestManager.ModifyManifest((manifest, scopedRegistries) =>
                EnsureRegistryEntry(scopedRegistries, sdk));
        }

        internal static bool EnsureRequiredRegistries(bool isPrototype)
        {
            return ManifestManager.ModifyManifest((manifest, scopedRegistries) =>
                EnsureRequiredRegistryEntries(scopedRegistries, isPrototype));
        }

        internal static List<SdkInfo> EnsureInstalledRegistries()
        {
            var restored = new List<SdkInfo>();

            ManifestManager.ModifyManifest((manifest, scopedRegistries) =>
            {
                if (!manifest.TryGetValue("dependencies", out object deps) ||
                    !(deps is Dictionary<string, object> dependencies))
                    return false;

                foreach (SdkInfo sdk in SdkRegistry.All.Values)
                {
                    if (string.IsNullOrEmpty(sdk.Scope)) continue;
                    if (!dependencies.ContainsKey(sdk.PackageId)) continue;
                    if (EnsureRegistryEntry(scopedRegistries, sdk))
                        restored.Add(sdk);
                }

                return restored.Count > 0;
            });

            return restored;
        }

        internal static bool EnsureCoreRegistries()
        {
            return ManifestManager.ModifyManifest((manifest, scopedRegistries) =>
            {
                bool changed = false;
                foreach (SdkInfo sdk in SdkRegistry.All.Values)
                    if (sdk.Requirement == SdkRequirement.Core)
                        changed |= EnsureRegistryEntry(scopedRegistries, sdk);
                return changed;
            });
        }

        public static void Install(SdkId id)
        {
            if (!SdkRegistry.All.TryGetValue(id, out SdkInfo info))
            {
                Debug.LogError($"[Palette] Unknown SDK: {id}");
                return;
            }

            Debug.Log($"[Palette] Installing {info.Name}...");

            EnsureRegistry(info);

            ManifestManager.AddDependencies(new Dictionary<string, string>
            {
                { info.PackageId, info.DependencyValue },
            });

            Debug.Log($"[Palette] {info.Name} added to manifest. Package Manager will resolve.");
        }

        public static void Uninstall(SdkId id)
        {
            if (!SdkRegistry.All.TryGetValue(id, out SdkInfo info))
            {
                Debug.LogError($"[Palette] Unknown SDK: {id}");
                return;
            }

            Debug.Log($"[Palette] Uninstalling {info.Name}...");
            ManifestManager.RemoveDependencies(new[] { info.PackageId });
            Debug.Log($"[Palette] {info.Name} removed from manifest.");
        }

        public static List<SdkInfo> InstallRequiredSdks(bool isPrototype)
        {
            Debug.Log($"[Palette] Installing required SDKs for {(isPrototype ? "Prototype" : "Full")} mode...");

            var dependencies = new Dictionary<string, string>();
            var byPackageId = new Dictionary<string, SdkInfo>();

            EnsureRequiredRegistries(isPrototype);

            foreach (SdkInfo sdk in SdkRegistry.GetRequired(isPrototype))
            {
                Debug.Log($"[Palette] Will install: {sdk.Name} ({sdk.PackageId})");

                dependencies[sdk.PackageId] = sdk.DependencyValue;
                byPackageId[sdk.PackageId] = sdk;
            }

            var added = new List<SdkInfo>();
            if (dependencies.Count > 0)
            {
                foreach (string packageId in dependencies.Keys)
                {
                    if (packageId.StartsWith("com.google.firebase"))
                    {
                        ClearFirebasePackageCache();
                        break;
                    }
                }

                foreach (string packageId in ManifestManager.AddDependencies(dependencies))
                    if (byPackageId.TryGetValue(packageId, out SdkInfo sdk))
                        added.Add(sdk);

                Debug.Log($"[Palette] Added {added.Count} package(s) to manifest.");
            }
            else
            {
                Debug.Log("[Palette] All required SDKs already installed.");
            }

            return added;
        }


        public static void UninstallUnnecessarySdks(bool isPrototype)
        {
            var toRemove = new List<string>();

            foreach (SdkInfo sdk in SdkRegistry.GetToUninstall(isPrototype))
            {
                Debug.Log($"[Palette] Will uninstall: {sdk.Name}");
                toRemove.Add(sdk.PackageId);
            }

            if (toRemove.Count > 0)
            {
                ManifestManager.RemoveDependencies(toRemove);
                Debug.Log($"[Palette] Removed {toRemove.Count} package(s) from manifest.");
            }
        }

        internal static void ClearFirebasePackageCache()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string cacheRoot = Path.Combine(projectRoot, "Library", "PackageCache");

            if (!Directory.Exists(cacheRoot))
                return;

            try
            {
                foreach (string tmpDir in Directory.GetDirectories(cacheRoot, ".tmp*"))
                {
                    Debug.Log($"[Palette] Clearing stale temp directory: {Path.GetFileName(tmpDir)}");
                    Directory.Delete(tmpDir, true);
                }

                foreach (string dir in Directory.GetDirectories(cacheRoot, "com.google.firebase*"))
                {
                    Debug.Log($"[Palette] Clearing Firebase cache: {Path.GetFileName(dir)}");
                    Directory.Delete(dir, true);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Palette] Could not clear package cache: {e.Message}");
            }
        }
    }
}
