using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Sorolla.Palette.Health;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public static class AndroidManifestSanitizer
    {
        private const string Tag = "[Palette ManifestSanitizer]";

        private static string AndroidManifestPath =>
            Path.Combine(Application.dataPath, "Plugins", "Android", "AndroidManifest.xml");

        private static string LauncherManifestPath =>
            Path.Combine(Application.dataPath, "Plugins", "Android", "LauncherManifest.xml");

        private static bool UsesCustomLauncherManifest()
        {
            try
            {
                var settings = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
                var so = new SerializedObject(settings);
                var prop = so.FindProperty("useCustomLauncherManifest");
                return prop != null && prop.boolValue;
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        private static readonly Dictionary<SdkId, string[]> SdkManifestPatterns = new()
        {
            [SdkId.Adjust] = new[]
            {
                "com.adjust.sdk"
            }
        };

        private const string ActivityClass = "com.unity3d.player.UnityPlayerActivity";
        private const string GameActivityClass = "com.unity3d.player.UnityPlayerGameActivity";
        private const string ActivityTheme = "@style/UnityThemeSelector";
        private const string GameActivityTheme = "@style/BaseUnityGameActivityTheme";

        public static string GetExpectedTheme()
        {
            return GetExpectedMainActivity() == GameActivityClass ? GameActivityTheme : ActivityTheme;
        }

        public static string GetExpectedMainActivity()
        {
            try
            {
                var settings = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
                var so = new SerializedObject(settings);
                var prop = so.FindProperty("androidApplicationEntry");
                if (prop != null)
                    return (prop.intValue & 2) != 0 ? GameActivityClass : ActivityClass;
            }
            catch (System.Exception)
            {
            }

            return ActivityClass;
        }

        internal static int GetApplicationEntryRaw()
        {
            try
            {
                var settings = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
                var so = new SerializedObject(settings);
                var prop = so.FindProperty("androidApplicationEntry");
                return prop?.intValue ?? -1;
            }
            catch
            {
                return -1;
            }
        }

        internal static readonly XNamespace AndroidNs = "http://schemas.android.com/apk/res/android";
        private static readonly XNamespace ToolsNs = "http://schemas.android.com/tools";

        internal static XElement FindLauncherActivity(XElement application)
        {
            return application?.Elements("activity")
                .FirstOrDefault(a => a.Elements("intent-filter")
                    .Any(f => f.Elements("category")
                        .Any(c => c.Attribute(AndroidNs + "name")?.Value ==
                                  "android.intent.category.LAUNCHER")));
        }

        public static List<(SdkId sdk, string[] entries)> DetectOrphanedEntries()
        {
            var orphaned = new List<(SdkId, string[])>();

            if (!File.Exists(AndroidManifestPath))
                return orphaned;

            var manifestContent = File.ReadAllText(AndroidManifestPath);

            var upmManifest = ReadUpmManifest();

            foreach (var (sdkId, patterns) in SdkManifestPatterns)
            {
                var packageId = SdkRegistry.All[sdkId].PackageId;
                var isInUpmManifest = upmManifest != null && upmManifest.ContainsKey(packageId);
                var isDetected = SdkDetector.IsInstalled(sdkId);

                if (isInUpmManifest || isDetected)
                    continue;

                var foundEntries = patterns
                    .Where(pattern => manifestContent.Contains(pattern))
                    .ToArray();

                if (foundEntries.Length > 0)
                    orphaned.Add((sdkId, foundEntries));
            }

            return orphaned;
        }

        public static List<string> DetectDuplicateActivities()
        {
            var duplicates = new List<string>();

            if (!File.Exists(AndroidManifestPath))
                return duplicates;

            try
            {
                var doc = XDocument.Load(AndroidManifestPath);
                var application = doc.Root?.Element("application");
                if (application == null)
                    return duplicates;

                var activities = application.Elements("activity")
                    .Select(e => e.Attribute(AndroidNs + "name")?.Value)
                    .Where(name => !string.IsNullOrEmpty(name))
                    .ToList();

                duplicates = activities
                    .GroupBy(name => name)
                    .Where(g => g.Count() > 1)
                    .Select(g => g.Key)
                    .ToList();
            }
            catch (System.Exception e)
            {
                Debug.LogError($"{Tag} Failed to detect duplicate activities: {e.Message}");
            }

            return duplicates;
        }

        private static bool RemoveDuplicateActivities(XDocument doc)
        {
            var application = doc.Root?.Element("application");
            if (application == null)
                return false;

            var modified = false;
            var activitiesByName = application.Elements("activity")
                .GroupBy(e => e.Attribute(AndroidNs + "name")?.Value ?? "")
                .Where(g => !string.IsNullOrEmpty(g.Key) && g.Count() > 1);

            foreach (var group in activitiesByName)
            {
                var activities = group.ToList();

                var toKeep = activities.FirstOrDefault(e =>
                    e.Attribute(AndroidNs + "exported")?.Value == "true") ?? activities[0];

                foreach (var activity in activities)
                {
                    if (activity == toKeep)
                        continue;

                    Debug.Log($"{Tag} Removing duplicate activity: {group.Key}");
                    activity.Remove();
                    modified = true;
                }
            }

            return modified;
        }

        private static Dictionary<string, object> ReadUpmManifest()
        {
            var upmManifestPath = Path.Combine(Application.dataPath, "..", "Packages", "manifest.json");
            if (!File.Exists(upmManifestPath))
                return null;

            try
            {
                var json = File.ReadAllText(upmManifestPath);
                var manifest = MiniJson.Deserialize(json) as Dictionary<string, object>;
                return manifest?.TryGetValue("dependencies", out var deps) == true
                    ? deps as Dictionary<string, object>
                    : null;
            }
            catch
            {
                return null;
            }
        }

        public static string DetectWrongMainActivity()
        {
            if (!File.Exists(AndroidManifestPath))
                return null;

            try
            {
                var xmlContent = File.ReadAllText(AndroidManifestPath);
                return DetectWrongMainActivityInXml(xmlContent, GetExpectedMainActivity());
            }
            catch (System.Exception e)
            {
                Debug.LogError($"{Tag} Failed to detect main activity: {e.Message}");
            }

            return null;
        }

        internal static string DetectWrongMainActivityInXml(string xmlContent, string expectedActivity)
        {
            var doc = XDocument.Parse(xmlContent);
            var launcherActivity = FindLauncherActivity(doc.Root?.Element("application"));
            if (launcherActivity == null)
                return null;

            var activityName = launcherActivity.Attribute(AndroidNs + "name")?.Value;
            if (activityName != null && activityName != expectedActivity)
                return activityName;

            return null;
        }

        public static string DetectThemeMismatch()
        {
            if (!File.Exists(AndroidManifestPath))
                return null;

            try
            {
                var doc = XDocument.Load(AndroidManifestPath);
                var launcherActivity = FindLauncherActivity(doc.Root?.Element("application"));
                if (launcherActivity == null)
                    return null;

                var expectedTheme = GetExpectedTheme();
                var themeAttr = launcherActivity.Attribute(AndroidNs + "theme");
                if (themeAttr != null && themeAttr.Value != expectedTheme)
                    return $"Wrong theme: {themeAttr.Value} (expected {expectedTheme})";

                if (UsesCustomLauncherManifest())
                {
                    var replaceAttr = launcherActivity.Attribute(ToolsNs + "replace");
                    if (replaceAttr == null || !replaceAttr.Value.Contains("android:theme"))
                        return "Missing tools:replace=\"android:theme\" - will cause Gradle merge conflict";
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"{Tag} Failed to detect theme mismatch: {e.Message}");
            }

            return null;
        }

        internal static bool FixMainActivity(XDocument doc, bool requireToolsReplace)
        {
            var launcherActivity = FindLauncherActivity(doc.Root?.Element("application"));
            if (launcherActivity == null)
                return false;

            var modified = false;
            var expected = GetExpectedMainActivity();
            var expectedTheme = GetExpectedTheme();

            var nameAttr = launcherActivity.Attribute(AndroidNs + "name");
            if (nameAttr != null && nameAttr.Value != expected)
            {
                Debug.Log($"{Tag} Fixing main activity: {nameAttr.Value} → {expected} " +
                          $"(androidApplicationEntry={GetApplicationEntryRaw()})");
                nameAttr.Value = expected;
                modified = true;
            }

            var themeAttr = launcherActivity.Attribute(AndroidNs + "theme");
            if (themeAttr != null && themeAttr.Value != expectedTheme)
            {
                Debug.Log($"{Tag} Fixing activity theme: {themeAttr.Value} → {expectedTheme}");
                themeAttr.Value = expectedTheme;
                modified = true;
            }

            if (requireToolsReplace)
            {
                EnsureToolsNamespace(doc);
                var replaceAttr = launcherActivity.Attribute(ToolsNs + "replace");
                var replaceValue = replaceAttr?.Value ?? "";
                if (!replaceValue.Contains("android:theme"))
                {
                    var newReplace = string.IsNullOrEmpty(replaceValue)
                        ? "android:theme"
                        : replaceValue + ",android:theme";
                    launcherActivity.SetAttributeValue(ToolsNs + "replace", newReplace);
                    Debug.Log($"{Tag} Added tools:replace=\"{newReplace}\" to prevent theme merge conflict");
                    modified = true;
                }
            }

            return modified;
        }

        internal static void EnsureToolsNamespace(XDocument doc)
        {
            if (doc.Root != null && doc.Root.Attribute(XNamespace.Xmlns + "tools") == null)
                doc.Root.Add(new XAttribute(XNamespace.Xmlns + "tools", ToolsNs.NamespaceName));
        }

        public static string DetectLauncherManifestIssue()
        {
            if (!UsesCustomLauncherManifest())
                return null;

            if (!File.Exists(LauncherManifestPath))
                return "useCustomLauncherManifest is enabled but LauncherManifest.xml does not exist";

            try
            {
                var xmlContent = File.ReadAllText(LauncherManifestPath);
                return DetectLauncherManifestIssueInXml(xmlContent, GetExpectedMainActivity());
            }
            catch (System.Exception e)
            {
                return $"Failed to parse LauncherManifest.xml: {e.Message}";
            }
        }

        internal static string DetectLauncherManifestIssueInXml(string xmlContent, string expectedActivity)
        {
            var doc = XDocument.Parse(xmlContent);
            var application = doc.Root?.Element("application");
            if (application == null)
                return "LauncherManifest.xml has no <application> element";

            var launcherActivity = FindLauncherActivity(application);
            if (launcherActivity == null)
                return "LauncherManifest.xml has no activity with MAIN/LAUNCHER intent filter - app will not launch";

            var activityName = launcherActivity.Attribute(AndroidNs + "name")?.Value;
            if (activityName != null && activityName != expectedActivity)
                return $"LauncherManifest.xml has wrong activity class: {activityName} (expected {expectedActivity})";

            return null;
        }

        public static bool FixLauncherManifest()
        {
            if (!UsesCustomLauncherManifest() || !File.Exists(LauncherManifestPath))
                return false;

            try
            {
                var doc = XDocument.Load(LauncherManifestPath);
                var application = doc.Root?.Element("application");
                if (application == null)
                    return false;

                var expected = GetExpectedMainActivity();
                var theme = GetExpectedTheme();

                var launcherActivity = FindLauncherActivity(application);
                const string toolsReplace = "android:enabled,android:theme";

                if (launcherActivity != null)
                {
                    var modified = false;

                    var nameAttr = launcherActivity.Attribute(AndroidNs + "name");
                    if (nameAttr != null && nameAttr.Value != expected)
                    {
                        Debug.Log($"{Tag} Fixing LauncherManifest.xml activity: {nameAttr.Value} -> {expected}");
                        nameAttr.Value = expected;
                        modified = true;
                    }

                    var themeAttr = launcherActivity.Attribute(AndroidNs + "theme");
                    if (themeAttr == null || themeAttr.Value != theme)
                    {
                        launcherActivity.SetAttributeValue(AndroidNs + "theme", theme);
                        modified = true;
                    }

                    var replaceAttr = launcherActivity.Attribute(ToolsNs + "replace");
                    if (replaceAttr == null || replaceAttr.Value != toolsReplace)
                    {
                        launcherActivity.SetAttributeValue(ToolsNs + "replace", toolsReplace);
                        modified = true;
                    }

                    if (!modified)
                        return false;
                }
                else
                {
                    Debug.Log($"{Tag} Adding launcher activity to LauncherManifest.xml: {expected}");
                    var activity = new XElement("activity",
                        new XAttribute(AndroidNs + "name", expected),
                        new XAttribute(AndroidNs + "theme", theme),
                        new XAttribute(AndroidNs + "enabled", "true"),
                        new XAttribute(AndroidNs + "exported", "true"),
                        new XAttribute(ToolsNs + "replace", toolsReplace),
                        new XElement("intent-filter",
                            new XElement("action", new XAttribute(AndroidNs + "name", "android.intent.action.MAIN")),
                            new XElement("category", new XAttribute(AndroidNs + "name", "android.intent.category.LAUNCHER"))
                        ),
                        new XElement("meta-data",
                            new XAttribute(AndroidNs + "name", "unityplayer.UnityActivity"),
                            new XAttribute(AndroidNs + "value", "true")
                        ),
                        new XElement("meta-data",
                            new XAttribute(AndroidNs + "name", "android.app.lib_name"),
                            new XAttribute(AndroidNs + "value", "game")
                        )
                    );
                    application.Add(activity);
                }

                doc.Save(LauncherManifestPath);
                Debug.Log($"{Tag} LauncherManifest.xml fixed (revert via git if needed)");
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"{Tag} Failed to fix LauncherManifest.xml: {e.Message}");
                return false;
            }
        }

        internal class ManifestDiagnostics
        {
            public List<string> Fixes = new();
            public List<(SdkId sdk, string[] entries)> RemainingOrphans = new();
            public List<string> RemainingDuplicates = new();
            public string RemainingWrongActivity;
            public string RemainingThemeMismatch;
            public string RemainingLauncherIssue;

            public bool HasRemainingIssues =>
                RemainingOrphans.Count > 0 || RemainingDuplicates.Count > 0
                || RemainingWrongActivity != null || RemainingThemeMismatch != null
                || RemainingLauncherIssue != null;
        }

        internal static ManifestDiagnostics SanitizeWithDiagnostics(bool refreshAssetDatabase)
        {
            var diag = new ManifestDiagnostics();

            if (File.Exists(AndroidManifestPath))
            {
                var orphaned = DetectOrphanedEntries();
                var duplicates = DetectDuplicateActivities();
                var wrongActivity = DetectWrongMainActivity();
                var themeMismatch = DetectThemeMismatch();

                if (orphaned.Count > 0 || duplicates.Count > 0 || wrongActivity != null || themeMismatch != null)
                {
                    try
                    {
                        var doc = XDocument.Load(AndroidManifestPath);
                        var libraryFixCount = 0;

                        foreach (var (sdkId, patterns) in orphaned)
                        {
                            if (RemoveSdkEntries(doc, patterns))
                            {
                                var sdkName = SdkRegistry.All[sdkId].Name;
                                Debug.Log($"{Tag} Removed {sdkName} entries from AndroidManifest.xml");
                                diag.Fixes.Add($"Removed {sdkName} entries from AndroidManifest.xml");
                                libraryFixCount++;
                            }
                        }

                        if (duplicates.Count > 0 && RemoveDuplicateActivities(doc))
                        {
                            Debug.Log($"{Tag} Removed {duplicates.Count} duplicate activity declaration(s)");
                            diag.Fixes.Add($"Removed {duplicates.Count} duplicate activity declaration(s)");
                            libraryFixCount++;
                        }

                        if ((wrongActivity != null || themeMismatch != null) && FixMainActivity(doc, UsesCustomLauncherManifest()))
                        {
                            if (wrongActivity != null)
                            {
                                Debug.Log($"{Tag} Fixed main activity: {wrongActivity} -> {GetExpectedMainActivity()}");
                                diag.Fixes.Add($"Fixed main activity: {wrongActivity} -> {GetExpectedMainActivity()}");
                                libraryFixCount++;
                            }
                            if (themeMismatch != null)
                            {
                                Debug.Log($"{Tag} Fixed theme mismatch: {themeMismatch}");
                                diag.Fixes.Add($"Fixed theme mismatch: {themeMismatch}");
                                libraryFixCount++;
                            }
                        }

                        if (libraryFixCount > 0)
                        {
                            doc.Save(AndroidManifestPath);

                            if (refreshAssetDatabase)
                                AssetDatabase.Refresh();

                            Debug.Log($"{Tag} AndroidManifest.xml sanitized successfully (revert via git if needed)");
                        }
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogError($"{Tag} Failed to sanitize AndroidManifest.xml: {e.Message}");
                    }

                    diag.RemainingOrphans = DetectOrphanedEntries();
                    diag.RemainingDuplicates = DetectDuplicateActivities();
                    diag.RemainingWrongActivity = DetectWrongMainActivity();
                    diag.RemainingThemeMismatch = DetectThemeMismatch();
                }
            }

            var launcherIssue = DetectLauncherManifestIssue();
            if (launcherIssue != null)
            {
                if (FixLauncherManifest())
                    diag.Fixes.Add($"Fixed LauncherManifest.xml: {launcherIssue}");
                diag.RemainingLauncherIssue = DetectLauncherManifestIssue();
            }

            if (diag.Fixes.Count == 0)
                Debug.Log($"{Tag} No manifest issues found");

            return diag;
        }

        public static List<string> Sanitize(bool refreshAssetDatabase = true)
        {
            return SanitizeWithDiagnostics(refreshAssetDatabase).Fixes;
        }

        private static bool RemoveSdkEntries(XDocument doc, string[] patterns)
        {
            var modified = false;
            var application = doc.Root?.Element("application");
            if (application == null)
                return false;

            var toRemove = new List<XElement>();

            foreach (var element in application.Elements())
            {
                var nameAttr = element.Attribute(AndroidNs + "name");
                var authAttr = element.Attribute(AndroidNs + "authorities");
                var valueAttr = element.Attribute(AndroidNs + "value");

                var name = nameAttr?.Value ?? "";
                var authorities = authAttr?.Value ?? "";
                var value = valueAttr?.Value ?? "";

                foreach (var pattern in patterns)
                {
                    if (name.Contains(pattern) || authorities.Contains(pattern) || value.Contains(pattern))
                    {
                        toRemove.Add(element);
                        Debug.Log($"{Tag} Removing: <{element.Name.LocalName} android:name=\"{name}\">");
                        break;
                    }
                }
            }

            foreach (var element in toRemove)
            {
                element.Remove();
                modified = true;
            }

            return modified;
        }

        internal static void FixAutoGeneratedLauncherManifest(string unityLibraryPath)
        {
            var launcherManifestPath = Path.GetFullPath(
                Path.Combine(unityLibraryPath, "..", "launcher", "src", "main", "AndroidManifest.xml"));

            if (!File.Exists(launcherManifestPath))
                return;

            try
            {
                var doc = XDocument.Load(launcherManifestPath);
                if (FixMainActivity(doc, requireToolsReplace: true))
                {
                    doc.Save(launcherManifestPath);
                    Debug.Log($"{Tag} Launcher manifest patched");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"{Tag} Failed to patch launcher manifest: {e.Message}");
            }
        }

        internal static void StripLibraryLauncherIntent(string unityLibraryPath)
        {
            var libraryManifestPath = Path.Combine(unityLibraryPath, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(libraryManifestPath))
                return;

            var launcherManifestPath = Path.GetFullPath(
                Path.Combine(unityLibraryPath, "..", "launcher", "src", "main", "AndroidManifest.xml"));
            if (!File.Exists(launcherManifestPath))
                return;

            try
            {
                var launcherDoc = XDocument.Load(launcherManifestPath);
                if (FindLauncherActivity(launcherDoc.Root?.Element("application")) == null)
                {
                    Debug.Log($"{Tag} Launcher module has no LAUNCHER activity - keeping it in unityLibrary");
                    return;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"{Tag} Failed to parse launcher manifest, skipping strip: {e.Message}");
                return;
            }

            try
            {
                var doc = XDocument.Load(libraryManifestPath);
                var application = doc.Root?.Element("application");
                if (application == null)
                    return;

                var modified = false;

                foreach (var activity in application.Elements("activity").ToList())
                {
                    var launcherFilters = activity.Elements("intent-filter")
                        .Where(f => f.Elements("category")
                            .Any(c => c.Attribute(AndroidNs + "name")?.Value ==
                                      "android.intent.category.LAUNCHER"))
                        .ToList();

                    foreach (var filter in launcherFilters)
                    {
                        var activityName = activity.Attribute(AndroidNs + "name")?.Value ?? "?";
                        Debug.Log($"{Tag} Stripping LAUNCHER intent from unityLibrary activity: {activityName}");
                        filter.Remove();
                        modified = true;
                    }
                }

                if (modified)
                {
                    doc.Save(libraryManifestPath);
                    Debug.Log($"{Tag} unityLibrary manifest: LAUNCHER intent stripped (launcher module owns it)");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"{Tag} Failed to strip library LAUNCHER intent: {e.Message}");
            }
        }

        internal static void EnsureConsentModeDefaults(string unityLibraryPath)
        {
            var manifestPath = Path.Combine(unityLibraryPath, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath))
                return;

            var defaults = new (string name, string value)[]
            {
                ("google_analytics_default_allow_analytics_storage", "true"),
                ("google_analytics_default_allow_ad_storage", "false"),
                ("google_analytics_default_allow_ad_user_data", "false"),
                ("google_analytics_default_allow_ad_personalization_signals", "false"),
            };

            try
            {
                var doc = XDocument.Load(manifestPath);
                var application = doc.Root?.Element("application");
                if (application == null)
                    return;

                var existing = new HashSet<string>();
                CollectMetaDataNames(application, existing);

                var launcherManifestPath = Path.GetFullPath(
                    Path.Combine(unityLibraryPath, "..", "launcher", "src", "main", "AndroidManifest.xml"));
                if (File.Exists(launcherManifestPath))
                {
                    try
                    {
                        var launcherApp = XDocument.Load(launcherManifestPath).Root?.Element("application");
                        if (launcherApp != null)
                            CollectMetaDataNames(launcherApp, existing);
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogWarning($"{Tag} Skipping Consent Mode defaults — could not read launcher manifest: {e.Message}");
                        return;
                    }
                }

                var modified = false;
                foreach (var (name, value) in defaults)
                {
                    if (existing.Contains(name))
                        continue;
                    application.Add(new XElement("meta-data",
                        new XAttribute(AndroidNs + "name", name),
                        new XAttribute(AndroidNs + "value", value)));
                    modified = true;
                }

                if (modified)
                {
                    doc.Save(manifestPath);
                    Debug.Log($"{Tag} Injected Consent Mode default meta-data (analytics_storage granted, ad signals denied)");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"{Tag} Failed to inject Consent Mode defaults: {e.Message}");
            }
        }

        static void CollectMetaDataNames(XElement application, HashSet<string> into)
        {
            foreach (string name in application.Elements("meta-data")
                         .Select(e => e.Attribute(AndroidNs + "name")?.Value)
                         .Where(n => !string.IsNullOrEmpty(n)))
                into.Add(name);
        }

    }
}
