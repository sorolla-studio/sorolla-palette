using UnityEditor;
using UnityEngine;

namespace Sorolla.Palette.Editor
{
    public enum SorollaMode
    {
        None,
        Prototype,
        Full
    }

    public static class SorollaSettings
    {
        const string ConfigResourcePath = "SorollaConfig";
        const string ConfigAssetPath = "Assets/Resources/SorollaConfig.asset";

        public static SorollaMode Mode
        {
            get
            {
                var config = LoadRuntimeConfig();
                if (config != null)
                    return config.isPrototypeMode ? SorollaMode.Prototype : SorollaMode.Full;

                return SorollaMode.None;
            }
        }

        public static bool IsConfigured => Mode != SorollaMode.None;

        public static bool IsPrototype => Mode == SorollaMode.Prototype;

        public static bool HasRuntimeConfig => LoadRuntimeConfig() != null;

        public static void SetMode(SorollaMode mode)
        {
            if (mode == SorollaMode.None)
            {
                Debug.LogWarning("[Palette] Cannot set mode to None");
                return;
            }

            Debug.Log($"[Palette] Setting mode to: {mode}");

            UpdateRuntimeConfig(mode == SorollaMode.Prototype);
            SdkInstaller.InstallRequiredSdks(mode == SorollaMode.Prototype);

            SdkInstaller.UninstallUnnecessarySdks(mode == SorollaMode.Prototype);

            AssetDatabase.Refresh();
            Debug.Log("[Palette] Mode switch complete.");
        }

        static void UpdateRuntimeConfig(bool isPrototype)
        {
            var config = GetOrCreateRuntimeConfig();

            if (config.isPrototypeMode != isPrototype)
            {
                config.isPrototypeMode = isPrototype;
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
                Debug.Log($"[Palette] Updated SorollaConfig.isPrototypeMode = {isPrototype}");
            }
        }

        internal static SorollaConfig ConfigOverride;

        static SorollaConfig LoadRuntimeConfig() => ConfigOverride != null
            ? ConfigOverride
            : Resources.Load<SorollaConfig>(ConfigResourcePath);

        internal static SorollaConfig GetOrCreateRuntimeConfig()
        {
            var config = LoadRuntimeConfig();
            if (config != null)
                return config;

            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");

            config = AssetDatabase.LoadAssetAtPath<SorollaConfig>(ConfigAssetPath);
            if (config != null)
                return config;

            config = ScriptableObject.CreateInstance<SorollaConfig>();
            AssetDatabase.CreateAsset(config, ConfigAssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Palette] Config created at: {ConfigAssetPath}");
            return config;
        }

        public static void SetPrototypeMode() => SetMode(SorollaMode.Prototype);

        public static void SetFullMode() => SetMode(SorollaMode.Full);
    }
}
