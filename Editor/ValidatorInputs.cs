using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    static class ValidatorInputs
    {
        static readonly string[] Inputs =
        {
            "ProjectSettings/ProjectSettings.asset",
            "ProjectSettings/EditorBuildSettings.asset",
            "Packages/manifest.json",
            "Packages/packages-lock.json",
            "Assets/Resources/SorollaConfig.asset",
            "Assets/Resources/GameAnalytics/Settings.asset",
            "Assets/Resources/FacebookSettings.asset",
            "Assets/Resources/AppLovinSettings.asset",
            "Assets/AppLovin/Resources/AppLovinSettings.asset",
            "Assets/MaxSdk/Resources/AppLovinSettings.asset",
            "Assets/google-services.json",
            "Assets/GoogleService-Info.plist",
            "Assets/StreamingAssets/google-services.json",
            "Assets/StreamingAssets/GoogleService-Info.plist",
            "Assets/Plugins/Android/AndroidManifest.xml",
            "Assets/Plugins/Android/LauncherManifest.xml",
            "Assets/Plugins/Android/gradleTemplate.properties",
            "Assets/Plugins/Android/mainTemplate.gradle",
            "Assets/Plugins/Android/launcherTemplate.gradle",
            "Assets/Plugins/Android/baseProjectTemplate.gradle",
            "Assets/Plugins/Android/proguard-user.txt",
            "Assets/AddressableAssetsData",
            "Assets/Sorolla.link.xml",
            "Library/BuildProfiles",
        };

        internal static int Fingerprint()
        {
            unchecked
            {
                int hash = (int)EditorUserBuildSettings.activeBuildTarget;
                hash = hash * 397 + (int)SorollaSettings.Mode;

                string projectRoot = Path.GetDirectoryName(Application.dataPath);

                string keystore = PlayerSettings.Android.keystoreName;
                hash = hash * 397 + (keystore ?? string.Empty).GetHashCode();
                if (!string.IsNullOrEmpty(keystore))
                    hash = hash * 397 + Stamp(Path.Combine(projectRoot ?? "", keystore)).GetHashCode();

                foreach (string relative in Inputs)
                    hash = hash * 397 + Stamp(Path.Combine(projectRoot ?? "", relative)).GetHashCode();

                return hash;
            }
        }

        static long Stamp(string path)
        {
            try
            {
                if (File.Exists(path)) return File.GetLastWriteTimeUtc(path).Ticks;
                if (Directory.Exists(path)) return Directory.GetLastWriteTimeUtc(path).Ticks;
                return 0;
            }
            catch (IOException)
            {
                return -1;
            }
        }
    }
}
