using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    [InitializeOnLoad]
    internal static class SorollaSetup
    {
        const string SetupVersion = "v8";

        static SorollaSetup()
        {
            EditorApplication.delayCall += RunSetup;
        }
        static string SetupKey => $"Sorolla_Setup_{SetupVersion}_{Application.dataPath.GetHashCode()}";

        static void RunSetup()
        {
            CopyLinkXmlToAssets();

            var fixes = BuildValidator.RunSafeAutoFixes();
            foreach (string fix in fixes)
                Debug.Log($"[Palette] Auto-fix: {fix}");
            if (fixes.Count > 0)
                AssetDatabase.Refresh();

            if (EditorPrefs.GetBool(SetupKey, false))
                return;

            Debug.Log("[Palette] Running initial setup...");

            var dependencies = new Dictionary<string, string>();

            foreach (SdkInfo sdk in SdkRegistry.All.Values)
            {
                if (sdk.Requirement != SdkRequirement.Core)
                    continue;

                dependencies[sdk.PackageId] = sdk.DependencyValue;
            }

            SdkInstaller.EnsureCoreRegistries();

            ManifestManager.AddDependencies(dependencies);

            EditorPrefs.SetBool(SetupKey, true);
            Debug.Log("[Palette] Setup complete. Package Manager will resolve dependencies.");

        }

        static void CopyLinkXmlToAssets()
        {
            const string sourcePath = "Packages/com.sorolla.sdk/Runtime/link.xml";
            const string destPath = "Assets/Sorolla.link.xml";

            if (File.Exists(destPath)) return;

            if (!File.Exists(sourcePath))
            {
                Debug.LogWarning($"[Palette] Source link.xml not found at {sourcePath}");
                return;
            }

            try
            {
                File.Copy(sourcePath, destPath);
                AssetDatabase.Refresh();
                Debug.Log($"[Palette] Copied link.xml to {destPath} for IL2CPP stripping protection.");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[Palette] Failed to copy link.xml: {e.Message}");
            }
        }

    }

    [InitializeOnLoad]
    internal static class Edm4uGradleConfig
    {
        static Edm4uGradleConfig()
        {
            EditorApplication.delayCall += ConfigureGradleTemplateMode;
        }

        internal static void ConfigureGradleTemplateMode()
        {
            Type settingsType = null;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                settingsType = assembly.GetType("GooglePlayServices.SettingsDialog");
                if (settingsType != null)
                    break;
            }

            if (settingsType == null)
                return;

            try
            {
                const BindingFlags staticFlags = BindingFlags.Public | BindingFlags.Static;
                bool changed = false;

                var mainTemplateProp = settingsType.GetProperty("PatchMainTemplateGradle", staticFlags);
                if (mainTemplateProp != null && !(bool)mainTemplateProp.GetValue(null))
                {
                    mainTemplateProp.SetValue(null, true);
                    changed = true;
                }

                var propertiesProp = settingsType.GetProperty("PatchPropertiesTemplateGradle", staticFlags);
                if (propertiesProp != null && !(bool)propertiesProp.GetValue(null))
                {
                    propertiesProp.SetValue(null, true);
                    changed = true;
                }

                var settingsProp = settingsType.GetProperty("PatchSettingsTemplateGradle", staticFlags);
                if (settingsProp != null && !(bool)settingsProp.GetValue(null))
                {
                    settingsProp.SetValue(null, true);
                    changed = true;
                }

                if (changed)
                    Debug.Log("[Palette] Configured EDM4U to use Unity's Gradle templates (Java 17+ compatibility).");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Palette] Could not configure EDM4U settings: {e.Message}");
            }
        }
    }
}
