using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    [InitializeOnLoad]
    internal static class DefineSymbols
    {
        private static readonly Dictionary<string, string[]> PackageDefines = new()
        {
            { "com.applovin.mediation.ads", new[] { "APPLOVIN_MAX_INSTALLED", "SOROLLA_MAX_ENABLED" } },
            { "com.adjust.sdk", new[] { "ADJUST_SDK_INSTALLED", "SOROLLA_ADJUST_ENABLED" } },
            { "com.google.firebase.analytics", new[] { "FIREBASE_ANALYTICS_INSTALLED" } },
            { "com.google.firebase.crashlytics", new[] { "FIREBASE_CRASHLYTICS_INSTALLED" } },
            { "com.google.firebase.remote-config", new[] { "FIREBASE_REMOTE_CONFIG_INSTALLED" } },
        };

        static DefineSymbols()
        {
            EditorApplication.delayCall += RefreshSdkDefines;

            Events.registeredPackages += OnPackagesChanged;
        }

        static void OnPackagesChanged(PackageRegistrationEventArgs args)
        {
            RefreshSdkDefines();
        }

        static void RefreshSdkDefines()
        {
            var listRequest = Client.List(true, false);

            while (!listRequest.IsCompleted)
            {
                System.Threading.Thread.Sleep(10);
            }

            if (listRequest.Status != StatusCode.Success)
            {
                Debug.LogWarning("[Palette] Failed to list packages for SDK detection");
                return;
            }

            var installedPackages = listRequest.Result.Select(p => p.name).ToHashSet();
            bool anyChange = false;

            foreach (var kvp in PackageDefines)
            {
                bool isInstalled = installedPackages.Contains(kvp.Key);

                foreach (string define in kvp.Value)
                {
                    bool wasChanged = SetIfChanged(define, isInstalled);
                    anyChange |= wasChanged;

                    if (wasChanged)
                    {
                        Debug.Log($"[Palette] {define} = {isInstalled} (package: {kvp.Key})");
                    }
                }
            }

            if (anyChange)
            {
                AssetDatabase.Refresh();
            }
        }

        static bool SetIfChanged(string define, bool enabled)
        {
            bool changed = false;

            foreach (var target in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS })
            {
                var defines = PlayerSettings.GetScriptingDefineSymbols(target)
                    .Split(';')
                    .Where(d => !string.IsNullOrWhiteSpace(d))
                    .Distinct()
                    .ToList();

                bool hasDefine = defines.Contains(define);

                if (enabled && !hasDefine)
                {
                    defines.Add(define);
                    PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
                    changed = true;
                }
                else if (!enabled && hasDefine)
                {
                    defines.Remove(define);
                    PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
                    changed = true;
                }
            }

            return changed;
        }

    }
}
