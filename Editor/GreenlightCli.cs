using System;
using System.Collections.Generic;
using System.IO;
using Sorolla.Palette.Editor.Greenlight;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public static class GreenlightCli
    {
        const double ProbeTimeoutSeconds = 30;
        const string PendingPathKey = "Sorolla.Palette.GreenlightCli.PendingPath";

        static string s_path;
        static double s_deadline;
        static List<BuildValidator.ValidationResult> s_results;

        public static void Report()
        {
            s_path = ArgAfter("-sorollaReportPath") ??
                     Path.Combine(Directory.GetParent(Application.dataPath).FullName,
                         "sorolla-greenlight-report.txt");
            try
            {
                foreach (string repair in BuildValidator.ResolveRequiredPackages())
                    Debug.Log($"[Palette] Greenlight CLI: auto-fixed {repair}");
                foreach (string repair in BuildValidator.RunSafeAutoFixes())
                    Debug.Log($"[Palette] Greenlight CLI: auto-fixed {repair}");
                s_results = BuildValidator.RunAllChecks();
            }
            catch (Exception e)
            {
                Debug.LogError($"[Palette] Greenlight CLI: check run failed: {e}");
                Finish(1);
                return;
            }

            SessionState.SetString(PendingPathKey, s_path);
            WaitForProbe();
        }

        [InitializeOnLoadMethod]
        static void ResumeAfterDomainReload()
        {
            string path = SessionState.GetString(PendingPathKey, "");
            if (path.Length == 0) return;
            s_path = path;
            WaitForProbe();
        }

        static void WaitForProbe()
        {
            s_deadline = EditorApplication.timeSinceStartup + ProbeTimeoutSeconds;
            EditorApplication.update += WaitForProbeThenWrite;
        }

        internal static bool ShouldKeepWaiting(bool probePending, double now, double deadline) =>
            probePending && now < deadline;

        static bool AnyProbePending() =>
            GameAnalyticsCredentialValidator.Current.State ==
            GameAnalyticsCredentialValidator.ProbeState.Pending ||
            FacebookPlatformValidator.Current.State == FacebookPlatformValidator.ProbeState.Pending;

        static void WaitForProbeThenWrite()
        {
            try
            {
                if (ShouldKeepWaiting(AnyProbePending(), EditorApplication.timeSinceStartup, s_deadline))
                    return;

                s_results = BuildValidator.RunAllChecks();
                if (ShouldKeepWaiting(AnyProbePending(), EditorApplication.timeSinceStartup, s_deadline))
                    return;

                EditorApplication.update -= WaitForProbeThenWrite;
                ReadinessReport report = GreenlightEvaluator.Evaluate(s_results);
                File.WriteAllText(s_path, GreenlightReportExport.ToText(report));
                Debug.Log($"[Palette] Greenlight CLI: report written to {s_path}");
                Finish(0);
            }
            catch (Exception e)
            {
                EditorApplication.update -= WaitForProbeThenWrite;
                Debug.LogError($"[Palette] Greenlight CLI: report generation failed: {e}");
                Finish(1);
            }
        }

        static void Finish(int exitCode)
        {
            SessionState.EraseString(PendingPathKey);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(exitCode);
                return;
            }

            Debug.Log($"[Palette] Greenlight CLI: finished with exit code {exitCode}; interactive editor left running.");
        }

        static string ArgAfter(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return null;
        }
    }
}
