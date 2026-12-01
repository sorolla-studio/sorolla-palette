using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Sorolla.Palette.Editor
{
    public static class GradleJdkDetector
    {
        private const string Tag = "[Palette GradleJdkDetector]";
        private const int MinJavaVersion = 17;
#if UNITY_6000_0_OR_NEWER
        private const int MaxJavaVersion = 21;
#else
        private const int MaxJavaVersion = 18;
#endif

        public static string FindJdk17OrNewer()
        {
            var javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
            if (!string.IsNullOrEmpty(javaHome) && IsJdkCompatible(javaHome))
                return javaHome;

            if (Application.platform == RuntimePlatform.OSXEditor)
            {
                var macPath = RunJavaHome();
                if (macPath != null && IsJdkCompatible(macPath))
                    return macPath;
            }

            var candidates = GetCandidatePaths();
            foreach (var candidate in candidates)
            {
                if (Directory.Exists(candidate) && IsJdkCompatible(candidate))
                    return candidate;
            }

            Debug.LogWarning($"{Tag} No JDK {MinJavaVersion}-{MaxJavaVersion} found. Install JDK {MinJavaVersion} and restart Unity, or set JAVA_HOME.");
            return null;
        }

        private static bool IsJdkCompatible(string jdkPath)
        {
            var javaBin = Path.Combine(jdkPath, "bin", "java");
            if (Application.platform == RuntimePlatform.WindowsEditor)
                javaBin += ".exe";

            if (!File.Exists(javaBin))
                return false;

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = javaBin,
                    Arguments = "-version",
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var process = Process.Start(psi);
                var output = process.StandardError.ReadToEnd();
                process.WaitForExit(5000);

                var major = ParseMajorVersion(output);
                return major >= MinJavaVersion && major <= MaxJavaVersion;
            }
            catch
            {
                return false;
            }
        }

        internal static int ParseMajorVersion(string versionOutput)
        {
            if (string.IsNullOrEmpty(versionOutput))
                return 0;

            var start = versionOutput.IndexOf('"');
            var end = start >= 0 ? versionOutput.IndexOf('"', start + 1) : -1;

            if (start < 0 || end < 0)
                return 0;

            var version = versionOutput.Substring(start + 1, end - start - 1);
            var parts = version.Split('.');

            if (parts.Length == 0)
                return 0;

            if (int.TryParse(parts[0], out var major))
            {
                if (major == 1 && parts.Length > 1 && int.TryParse(parts[1], out var minor))
                    return minor;
                return major;
            }

            return 0;
        }

        private static string RunJavaHome()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "/usr/libexec/java_home",
                    Arguments = $"-v {MinJavaVersion}",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var process = Process.Start(psi);
                var output = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit(5000);

                return process.ExitCode == 0 && Directory.Exists(output) ? output : null;
            }
            catch
            {
                return null;
            }
        }

        private static string[] GetCandidatePaths()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.OSXEditor:
                    return new[]
                    {
                        "/opt/homebrew/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home",
                        "/usr/local/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home",
                        "/opt/homebrew/opt/openjdk/libexec/openjdk.jdk/Contents/Home",
                        "/usr/local/opt/openjdk/libexec/openjdk.jdk/Contents/Home",
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".sdkman/candidates/java/current"),
                        "/Library/Java/JavaVirtualMachines/jdk-17.jdk/Contents/Home",
                        "/Library/Java/JavaVirtualMachines/temurin-17.jdk/Contents/Home",
                        "/Library/Java/JavaVirtualMachines/zulu-17.jdk/Contents/Home",
                    };

                case RuntimePlatform.WindowsEditor:
                    var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                    return new[]
                    {
                        Path.Combine(programFiles, "Java", "jdk-17"),
                        Path.Combine(programFiles, "Eclipse Adoptium", "jdk-17"),
                        Path.Combine(programFiles, "Zulu", "zulu-17"),
                        Path.Combine(programFiles, "Microsoft", "jdk-17"),
                    };

                case RuntimePlatform.LinuxEditor:
                    return new[]
                    {
                        "/usr/lib/jvm/java-17-openjdk-amd64",
                        "/usr/lib/jvm/java-17-openjdk",
                        "/usr/lib/jvm/temurin-17-jdk-amd64",
                    };

                default:
                    return Array.Empty<string>();
            }
        }
    }
}
