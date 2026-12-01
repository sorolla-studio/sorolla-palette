using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public static partial class BuildValidator
    {
        static void CheckGameAnalyticsSettings(List<ValidationResult> results)
        {
            ReadinessCheck category = ReadinessChecks.GameAnalyticsSettings;

            if (!SdkDetector.IsInstalled(SdkId.GameAnalytics))
            {
                results.Add(Skipped(category, "GameAnalytics not installed"));
                return;
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
            {
                results.Add(Skipped(category, "Select Android or iOS to check GameAnalytics platform keys"));
                return;
            }

            string activeName = EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS ? "iOS" : "Android";
            bool activeConfigured = SdkConfigDetector.GetGameAnalyticsStatus() == SdkConfigDetector.ConfigStatus.Configured;

            results.Add(GradeGameAnalyticsPlatformKeys(activeConfigured, activeName));

            List<(string platform, string gameKey)> pairs = SdkConfigDetector.GetGameAnalyticsPlatformKeys();
            var byKey = new Dictionary<string, List<string>>();
            foreach ((string platform, string gameKey) in pairs)
            {
                if (!byKey.TryGetValue(gameKey, out List<string> platformNames))
                    byKey[gameKey] = platformNames = new List<string>();
                platformNames.Add(platform);
            }
            foreach (KeyValuePair<string, List<string>> shared in byKey)
            {
                if (shared.Value.Count < 2) continue;
                results.Add(Warning(
                    category,
                    $"{string.Join(" and ", shared.Value)} share one GameAnalytics game key ({shared.Key}).\n" +
                    "  Each platform in the GameAnalytics dashboard is its own game entry with its own key pair; " +
                    "shared keys usually mean one platform's keys were pasted into the other's slot, and the " +
                    "credential probe cannot detect it - both platforms' events land in a single dashboard entry.",
                    "Paste each platform's own game key + secret key from its GameAnalytics dashboard entry " +
                    "(intentional single-entry setups can ignore this warning)"));
            }
        }

        internal static ValidationResult GradeGameAnalyticsPlatformKeys(bool activeConfigured, string activeName)
        {
            ReadinessCheck category = ReadinessChecks.GameAnalyticsSettings;

            return activeConfigured
                ? Valid(category, $"{activeName} has a game key + secret key pair.")
                : Error(
                    category,
                    $"{activeName} has no game key + secret key pair in Assets/Resources/GameAnalytics/Settings.asset.\n" +
                    $"  GameAnalytics will drop 100% of events on {activeName}, the platform this build targets; " +
                    "device log shows the SDK never leaving \"not initialized\".",
                    $"Add {activeName} and paste the game key + secret key from the GameAnalytics dashboard");
        }

        static void CheckGameAnalyticsResourceWhitelist(List<ValidationResult> results)
        {
            ReadinessCheck category = ReadinessChecks.GameAnalyticsResourceWhitelist;

            if (!SdkDetector.IsInstalled(SdkId.GameAnalytics))
            {
                results.Add(Skipped(category, "GameAnalytics not installed"));
                return;
            }

            var settings = Resources.Load("GameAnalytics/Settings");
            if (settings == null)
            {
                results.Add(Skipped(category, "Settings.asset not found (covered by GameAnalytics Platform Keys check)"));
                return;
            }

            var serialized = new SerializedObject(settings);
            SerializedProperty resourceCurrenciesProperty = serialized.FindProperty("ResourceCurrencies");
            bool isEmpty = resourceCurrenciesProperty == null || !resourceCurrenciesProperty.isArray ||
                           resourceCurrenciesProperty.arraySize == 0;

            if (isEmpty)
            {
                results.Add(Skipped(
                    category,
                    "GameAnalytics resource whitelists are not set up (optional).\n" +
                    "  Economy events reach Firebase either way. Fill these in only if you also want them in " +
                    "GameAnalytics, which drops resource events whose currency is not whitelisted.",
                    "Optional: add each currency name (e.g. coins) to Resource Currencies"));
                return;
            }

            SerializedProperty itemTypesProperty = serialized.FindProperty("ResourceItemTypes");
            bool itemTypesEmpty = itemTypesProperty == null || !itemTypesProperty.isArray ||
                                  itemTypesProperty.arraySize == 0;
            if (itemTypesEmpty)
            {
                results.Add(Warning(
                    category,
                    "GameAnalytics ResourceItemTypes whitelist is empty while ResourceCurrencies is filled in.\n" +
                    "  Palette sends the earn source / spend sink in that slot on every economy call, so every " +
                    "resource event is still dropped.\n" +
                    "  Palette fills this list automatically and could not: this GameAnalytics version does " +
                    "not expose ResourceItemTypes as a list Palette can write.",
                    "Add these values to Resource Item Types by hand: " +
                    $"{string.Join(", ", EconomyVocabulary.ItemTypes())} - then send this report to Sorolla, " +
                    "because Palette needs updating for this GameAnalytics version"));
                return;
            }

            List<string> mismatches = WhitelistMismatches(resourceCurrenciesProperty, EconomyVocabulary.Currencies());
            mismatches.AddRange(WhitelistMismatches(itemTypesProperty, EconomyVocabulary.ItemTypes()));

            if (mismatches.Count > 0)
                results.Add(Warning(
                    category,
                    "GameAnalytics whitelist entries do not match what Palette sends:\n  " +
                    string.Join("\n  ", mismatches) + "\n" +
                    "  GameAnalytics silently drops every resource event whose currency or item type is not whitelisted EXACTLY.",
                    "Rewrite each listed entry in the form Palette sends (lower_snake_case)"));
            else
                results.Add(Valid(category,
                    $"ResourceCurrencies: {resourceCurrenciesProperty.arraySize} configured, " +
                    $"ResourceItemTypes: {itemTypesProperty.arraySize} configured; " +
                    "every entry naming a Palette value is spelled as sent"));
        }

        internal static List<string> FillGameAnalyticsItemTypes()
        {
            var fixes = new List<string>();
            if (!SdkDetector.IsInstalled(SdkId.GameAnalytics)) return fixes;

            Object settings = Resources.Load("GameAnalytics/Settings");
            if (settings == null) return fixes;

            var serialized = new SerializedObject(settings);
            SerializedProperty currencies = serialized.FindProperty("ResourceCurrencies");
            SerializedProperty itemTypes = serialized.FindProperty("ResourceItemTypes");

            if (currencies == null || !currencies.isArray || currencies.arraySize == 0) return fixes;
            if (itemTypes == null || !itemTypes.isArray || itemTypes.arraySize != 0) return fixes;

            string[] sent = EconomyVocabulary.ItemTypes();
            itemTypes.arraySize = sent.Length;
            for (int i = 0; i < sent.Length; i++)
                itemTypes.GetArrayElementAtIndex(i).stringValue = sent[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();

            fixes.Add($"Filled the empty GameAnalytics Resource Item Types whitelist with the {sent.Length} " +
                      $"categories Palette sends: {string.Join(", ", sent)}");
            return fixes;
        }

        static List<string> WhitelistMismatches(SerializedProperty list, string[] emitted)
        {
            var mismatches = new List<string>();
            if (list == null || !list.isArray) return mismatches;

            for (int i = 0; i < list.arraySize; i++)
            {
                string entry = list.GetArrayElementAtIndex(i).stringValue;
                if (TryMatchEmitted(entry, emitted, out string sent))
                    mismatches.Add($"'{entry}' -> Palette sends '{sent}'");
            }
            return mismatches;
        }

        internal static bool TryMatchEmitted(string entry, string[] emitted, out string sent)
        {
            sent = null;
            if (string.IsNullOrEmpty(entry)) return false;

            string normalized = Normalize(entry);
            foreach (string name in emitted)
            {
                if (entry == name) return false;
                if (Normalize(name) != normalized) continue;
                sent = name;
                return true;
            }
            return false;
        }

        internal static List<string> FixGameAnalyticsWhitelistSpelling()
        {
            var fixes = new List<string>();
            if (!SdkDetector.IsInstalled(SdkId.GameAnalytics)) return fixes;

            Object settings = Resources.Load("GameAnalytics/Settings");
            if (settings == null) return fixes;

            var serialized = new SerializedObject(settings);
            bool changed = NormalizeList(serialized.FindProperty("ResourceCurrencies"), EconomyVocabulary.Currencies(), fixes);
            changed |= NormalizeList(serialized.FindProperty("ResourceItemTypes"), EconomyVocabulary.ItemTypes(), fixes);
            if (changed)
                serialized.ApplyModifiedPropertiesWithoutUndo();
            return fixes;

            static bool NormalizeList(SerializedProperty list, string[] emitted, List<string> log)
            {
                if (list == null || !list.isArray) return false;

                bool touched = false;
                for (int i = 0; i < list.arraySize; i++)
                {
                    SerializedProperty element = list.GetArrayElementAtIndex(i);
                    if (!TryMatchEmitted(element.stringValue, emitted, out string sent)) continue;
                    log.Add($"Rewrote GameAnalytics whitelist entry '{element.stringValue}' as '{sent}' (the value Palette sends)");
                    element.stringValue = sent;
                    touched = true;
                }
                return touched;
            }
        }

        static string Normalize(string value)
        {
            var sb = new StringBuilder(value.Length);
            foreach (char c in value)
                if (char.IsLetterOrDigit(c))
                    sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }
    }
}
