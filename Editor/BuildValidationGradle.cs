using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace Sorolla.Palette.Editor
{
    public static partial class BuildValidator
    {
        static void CheckGradleConfig(List<ValidationResult> results)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                results.Add(Skipped(ReadinessChecks.GradleConfig, "Gradle checks skipped (not Android)"));
                return;
            }

            bool hasIssues = false;

            foreach (string templatePath in GradleTemplatePaths)
            {
                if (!File.Exists(templatePath)) continue;
                string gradle = File.ReadAllText(templatePath);
                if (HasJava11CompileOptions(gradle))
                {
                    hasIssues = true;
                    string fileName = Path.GetFileName(templatePath);
                    results.Add(Error(
                        ReadinessChecks.GradleConfig,
                        $"{fileName} still has Java 11 compileOptions after the automatic upgrade.\n" +
                        $"  Firebase 23.x, AppLovin MAX 13.x, and Kotlin 2.x require Java {RequiredJavaVersion}.\n" +
                        "  The auto-fix rewrites VERSION_11 in this file; it is still there, so the write did " +
                        "not take (read-only file, or the value is assembled dynamically).",
                        $"Open Assets/Plugins/Android/{fileName} and set sourceCompatibility and " +
                        $"targetCompatibility to JavaVersion.VERSION_{RequiredJavaVersion}"));
                }
            }

            if (!File.Exists(GradlePropertiesPath))
            {
                hasIssues = true;
                results.Add(Warning(
                    ReadinessChecks.GradleConfig,
                    "gradleTemplate.properties not found.\n" +
                    "  Enable Custom Gradle Properties Template in Player Settings > Publishing Settings.",
                    "Enable Custom Gradle Properties Template"));
            }

            if (!hasIssues)
                results.Add(Valid(ReadinessChecks.GradleConfig, "Gradle config OK"));
        }

        static void CheckGradleJavaHome(List<ValidationResult> results)
        {
            ReadinessCheck category = ReadinessChecks.GradleJavaHome;

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                results.Add(Skipped(category, "not an Android build target"));
                return;
            }

            if (!File.Exists(GradlePropertiesPath))
            {
                results.Add(Skipped(category, "gradleTemplate.properties not found (covered by Gradle Configuration check)"));
                return;
            }

            string props = File.ReadAllText(GradlePropertiesPath);
            if (HasGradleJavaHomeLine(props))
            {
                results.Add(Warning(
                    category,
                    "gradleTemplate.properties has a hardcoded org.gradle.java.home line.\n" +
                    "  That path is machine-local; committing it breaks every other teammate's Gradle build (\"Java home supplied is invalid\").\n" +
                    "  Palette deletes this line automatically; it is still there, so the write to " +
                    "Assets/Plugins/Android/gradleTemplate.properties did not take.",
                    "Make gradleTemplate.properties writable, then click Refresh - or delete the " +
                    "org.gradle.java.home line by hand and commit the removal"));
            }
            else
            {
                results.Add(Valid(category, "No hardcoded org.gradle.java.home"));
            }
        }

        internal static bool IsGradleJavaHomeLine(string line) =>
            line.TrimStart().StartsWith("org.gradle.java.home", StringComparison.Ordinal);

        internal static bool HasGradleJavaHomeLine(string properties)
        {
            if (string.IsNullOrEmpty(properties)) return false;

            foreach (string line in properties.Split('\n'))
                if (IsGradleJavaHomeLine(line))
                    return true;
            return false;
        }

        internal static string RemoveGradleJavaHomeLines(string properties)
        {
            if (!HasGradleJavaHomeLine(properties)) return properties;

            var kept = new List<string>();
            foreach (string line in properties.Split('\n'))
                if (!IsGradleJavaHomeLine(line))
                    kept.Add(line);

            return string.Join("\n", kept);
        }

        internal static bool HasJava11CompileOptions(string gradle) =>
            !string.IsNullOrEmpty(gradle) &&
            gradle.Contains("VERSION_11") &&
            (gradle.Contains("sourceCompatibility") || gradle.Contains("targetCompatibility"));

        internal static string RemoveBuildscriptBlock(string gradle)
        {
            int idx = gradle.IndexOf("buildscript", StringComparison.Ordinal);
            if (idx < 0) return gradle;

            int braceStart = gradle.IndexOf('{', idx);
            if (braceStart < 0) return gradle;

            int depth = 1;
            int pos = braceStart + 1;
            while (pos < gradle.Length && depth > 0)
            {
                if (gradle[pos] == '{') depth++;
                else if (gradle[pos] == '}') depth--;
                pos++;
            }

            if (depth != 0) return gradle;

            while (pos < gradle.Length && (gradle[pos] == '\n' || gradle[pos] == '\r'))
            {
                pos++;
            }

            int blockStart = idx;
            while (blockStart > 0 && (gradle[blockStart - 1] == ' ' || gradle[blockStart - 1] == '\t' ||
                                      gradle[blockStart - 1] == '\n' || gradle[blockStart - 1] == '\r'))
            {
                blockStart--;
            }

            return gradle.Substring(0, blockStart) + gradle.Substring(pos);
        }

        static void CheckR8AgpConfig(List<ValidationResult> results)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                results.Add(Skipped(ReadinessChecks.GradleConfig, "R8/AGP checks skipped (not Android)"));
                return;
            }

            bool hasIssues = false;

            if (File.Exists(BaseProjectTemplatePath))
            {
                string gradle = File.ReadAllText(BaseProjectTemplatePath);
                if (HasR8Pin(gradle))
                {
#if UNITY_6000_0_OR_NEWER
                    hasIssues = true;
                    results.Add(Error(
                        ReadinessChecks.GradleConfig,
                        "baseProjectTemplate.gradle still has an R8 version pin after the automatic removal.\n" +
                        "  AGP 8.x bundles modern R8 that handles Kotlin 2.0 natively.\n" +
                        "  The pin causes NoSuchMethodError during dexing.\n" +
                        "  The auto-fix removes the buildscript block only when its braces balance, so it " +
                        "left this file untouched.",
                        "Open Assets/Plugins/Android/baseProjectTemplate.gradle and delete the " +
                        "buildscript { ... } block containing com.android.tools:r8"));
#endif
                }
            }

            if (File.Exists(MainTemplatePath))
            {
                string gradle = File.ReadAllText(MainTemplatePath);
                if (ForcesKotlinStdlibVersion(gradle))
                {
#if UNITY_6000_0_OR_NEWER
                    hasIssues = true;
                    results.Add(Warning(
                        ReadinessChecks.GradleConfig,
                        "mainTemplate.gradle forces Kotlin stdlib to an older version.\n" +
                        "  AGP 8.x handles Kotlin 2.0 metadata natively.\n" +
                        "  Consider removing the resolutionStrategy block.",
                        "Remove the resolutionStrategy.eachDependency block for kotlin-stdlib"));
#endif
                }
            }

            if (!hasIssues)
                results.Add(Valid(ReadinessChecks.GradleConfig, "R8/AGP config OK"));
        }

        internal static bool HasR8Pin(string gradle) =>
            !string.IsNullOrEmpty(gradle) &&
            gradle.Contains("com.android.tools:r8");

        internal static bool ForcesKotlinStdlibVersion(string gradle) =>
            !string.IsNullOrEmpty(gradle) &&
            gradle.Contains("kotlin-stdlib") &&
            gradle.Contains("useVersion");
    }
}
