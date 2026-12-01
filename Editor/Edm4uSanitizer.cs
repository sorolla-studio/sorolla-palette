using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    [InitializeOnLoad]
    static class Edm4uGradleErrorInterceptor
    {
        static Edm4uGradleErrorInterceptor()
        {
            Application.logMessageReceived += OnLogMessage;
        }

        static void OnLogMessage(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception)
                return;

            if (!message.Contains("org.codehaus.groovy.vmplugin") &&
                !message.Contains("NoClassDefFoundError") &&
                !(message.Contains("Gradle") && message.Contains("Java")))
                return;

            Debug.LogWarning(
                "[Palette] Known issue: EDM4U's bundled Gradle is incompatible with Java 17+.\n" +
                "This error is cosmetic — restart Unity and it will resolve automatically.\n" +
                "If it persists, allow the next domain reload to reapply EDM4U Gradle settings.");

            Application.logMessageReceived -= OnLogMessage;
        }
    }

    public static class Edm4uSanitizer
    {
        public static List<string> DetectDuplicateInstallations()
        {
            var duplicates = new List<string>();
            var edm4uPaths = new HashSet<string>();

            CollectEdm4uPaths("PlayServicesResolver", edm4uPaths);
            CollectEdm4uPaths("ExternalDependencyManager", edm4uPaths);

            bool hasUpmEdm4u = SdkDetector.IsInstalled(SdkId.ExternalDependencyManager);
            if (hasUpmEdm4u && edm4uPaths.Count > 0)
            {
                foreach (var path in edm4uPaths)
                    duplicates.Add($"Duplicate EDM4U found at {path} (also installed via UPM)");
            }
            else if (edm4uPaths.Count > 1)
            {
                duplicates.Add($"Multiple EDM4U installations found: {string.Join(", ", edm4uPaths)}");
            }

            return duplicates;
        }

        internal static bool EnableSwiftPackages()
        {
            PropertyInfo enabled = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("Google.IOSResolver"))
                .FirstOrDefault(type => type != null)
                ?.GetProperty("SwiftPackageManagerEnabled", BindingFlags.Public | BindingFlags.Static);

            if (enabled == null || (bool)enabled.GetValue(null))
                return false;

            enabled.SetValue(null, true);
            return true;
        }

        private static void CollectEdm4uPaths(string searchTerm, HashSet<string> paths)
        {
            var guids = AssetDatabase.FindAssets(searchTerm);
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var parts = path.Split('/');
                if (parts.Length >= 2)
                {
                    var rootPath = string.Join("/", parts.Take(Math.Min(3, parts.Length)));
                    if (rootPath.StartsWith("Assets/") && !rootPath.Contains("Packages"))
                        paths.Add(rootPath);
                }
            }
        }
    }
}
