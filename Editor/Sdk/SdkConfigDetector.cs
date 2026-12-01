using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public static class SdkConfigDetector
    {
        public enum ConfigStatus
        {
            NotInstalled,
            NotConfigured,
            Configured
        }

        public static ConfigStatus GetGameAnalyticsStatus()
        {
            if (!SdkDetector.IsInstalled(SdkId.GameAnalytics))
                return ConfigStatus.NotInstalled;

            RuntimePlatform active = ActiveGameAnalyticsPlatform();
            return HasGameAnalyticsKeys(active) ? ConfigStatus.Configured : ConfigStatus.NotConfigured;
        }

        public static string GetGameAnalyticsPlatformDetail()
        {
            if (!SdkDetector.IsInstalled(SdkId.GameAnalytics))
                return "Not installed";

            if (Resources.Load("GameAnalytics/Settings") == null)
                return "Settings.asset not found";

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
                return "Select Android or iOS to check platform keys";

            bool android = HasGameAnalyticsKeys(RuntimePlatform.Android);
            bool ios = HasGameAnalyticsKeys(RuntimePlatform.IPhonePlayer);
            if (android && ios) return "Android + iOS configured";

            bool activeIsIos = ActiveGameAnalyticsPlatform() == RuntimePlatform.IPhonePlayer;
            return activeIsIos
                ? $"iOS {Caption(ios)} · Android {Caption(android)}"
                : $"Android {Caption(android)} · iOS {Caption(ios)}";

            string Caption(bool configured) => configured ? "✓" : "not set up";
        }

        public static RuntimePlatform ActiveGameAnalyticsPlatform() => EditorUserBuildSettings.activeBuildTarget switch
        {
            BuildTarget.iOS => RuntimePlatform.IPhonePlayer,
            BuildTarget.Android => RuntimePlatform.Android,
            _ => Application.platform,
        };

        static bool HasGameAnalyticsKeys(RuntimePlatform platform)
        {
            foreach ((RuntimePlatform p, _, _) in ReadGameAnalyticsKeyRows())
                if (p == platform)
                    return true;
            return false;
        }

        static List<(RuntimePlatform platform, string gameKey, string secretKey)> ReadGameAnalyticsKeyRows()
        {
            var rows = new List<(RuntimePlatform, string, string)>();
            if (!SdkDetector.IsInstalled(SdkId.GameAnalytics))
                return rows;

            try
            {
                UnityEngine.Object settings = Resources.Load("GameAnalytics/Settings");
                if (settings == null)
                    return rows;

                Type settingsType = settings.GetType();
                const BindingFlags publicInstance = BindingFlags.Public | BindingFlags.Instance;
                const BindingFlags privateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

                if (!(settingsType.GetField("Platforms", publicInstance)?.GetValue(settings) is IList platforms))
                    return rows;
                if (!(settingsType.GetField("gameKey", privateInstance)?.GetValue(settings) is IList gameKeys))
                    return rows;
                if (!(settingsType.GetField("secretKey", privateInstance)?.GetValue(settings) is IList secretKeys))
                    return rows;

                for (int i = 0; i < platforms.Count; i++)
                {
                    if (!(platforms[i] is RuntimePlatform p)) continue;
                    string gameKey = i < gameKeys.Count ? gameKeys[i] as string : null;
                    string secretKey = i < secretKeys.Count ? secretKeys[i] as string : null;
                    if (!string.IsNullOrEmpty(gameKey) && !string.IsNullOrEmpty(secretKey))
                        rows.Add((p, gameKey, secretKey));
                }
            }
            catch
            {
                rows.Clear();
            }
            return rows;
        }

        public static List<(string platform, string gameKey)> GetGameAnalyticsPlatformKeys()
        {
            var pairs = new List<(string, string)>();
            foreach ((RuntimePlatform platform, string gameKey, _) in ReadGameAnalyticsKeyRows())
                pairs.Add((platform == RuntimePlatform.IPhonePlayer ? "iOS" : platform.ToString(), gameKey));
            return pairs;
        }

        public static bool TryGetGameAnalyticsCredentials(out string gameKey, out string secretKey)
        {
            RuntimePlatform active = ActiveGameAnalyticsPlatform();
            foreach ((RuntimePlatform platform, string key, string secret) in ReadGameAnalyticsKeyRows())
            {
                if (platform != active) continue;
                gameKey = key;
                secretKey = secret;
                return true;
            }

            gameKey = null;
            secretKey = null;
            return false;
        }

        public static bool TryGetFacebookCredentials(out string appId, out string clientToken)
        {
            appId = null;
            clientToken = null;

            if (!SdkDetector.IsInstalled(SdkId.Facebook))
                return false;

            try
            {
                var settings = Resources.Load("FacebookSettings");
                if (settings == null)
                    return false;

                var serialized = new SerializedObject(settings);
                var appIdsProperty = serialized.FindProperty("appIds");
                var clientTokensProperty = serialized.FindProperty("clientTokens");

                if (appIdsProperty == null || !appIdsProperty.isArray || appIdsProperty.arraySize == 0)
                    return false;
                if (clientTokensProperty == null || !clientTokensProperty.isArray || clientTokensProperty.arraySize == 0)
                    return false;

                string candidateAppId = appIdsProperty.GetArrayElementAtIndex(0).stringValue;
                string candidateClientToken = clientTokensProperty.GetArrayElementAtIndex(0).stringValue;

                if (string.IsNullOrEmpty(candidateAppId) || candidateAppId == "0" || candidateAppId.Length <= 5)
                    return false;
                if (string.IsNullOrEmpty(candidateClientToken))
                    return false;

                appId = candidateAppId;
                clientToken = candidateClientToken;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static ConfigStatus GetFacebookStatus()
        {
            if (!SdkDetector.IsInstalled(SdkId.Facebook))
                return ConfigStatus.NotInstalled;

            return TryGetFacebookCredentials(out _, out _) ? ConfigStatus.Configured : ConfigStatus.NotConfigured;
        }

        public static ConfigStatus GetAdjustStatus(SorollaConfig config)
        {
            if (!SdkDetector.IsInstalled(SdkId.Adjust))
                return ConfigStatus.NotInstalled;

            if (config == null)
                return ConfigStatus.NotConfigured;

            return !string.IsNullOrEmpty(config.adjustAppToken) && config.adjustAppToken.Length > 5
                ? ConfigStatus.Configured
                : ConfigStatus.NotConfigured;
        }

        public static void OpenGameAnalyticsSettings()
        {
            EditorApplication.ExecuteMenuItem("Window/GameAnalytics/Select Settings");
        }

        public static void OpenFacebookSettings()
        {
            EditorApplication.ExecuteMenuItem("Facebook/Edit Settings");
        }

        public static System.Collections.Generic.List<string> FirebaseAndroidConfigPaths()
        {
            var paths = new System.Collections.Generic.List<string>();
            foreach (string p in new[] { "Assets/google-services.json", "Assets/StreamingAssets/google-services.json" })
                if (System.IO.File.Exists(p))
                    paths.Add(p);
            return paths;
        }

        public static System.Collections.Generic.List<string> FirebaseIosConfigPaths()
        {
            var paths = new System.Collections.Generic.List<string>();
            foreach (string p in new[] { "Assets/GoogleService-Info.plist", "Assets/StreamingAssets/GoogleService-Info.plist" })
                if (System.IO.File.Exists(p))
                    paths.Add(p);
            return paths;
        }

    }
}
