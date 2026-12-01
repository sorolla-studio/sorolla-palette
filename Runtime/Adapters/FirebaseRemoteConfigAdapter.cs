using System.Collections.Generic;
using System.Threading.Tasks;

namespace Sorolla.Palette.Adapters
{
    internal interface IFirebaseRemoteConfigAdapter
    {
        bool AutoActivateUpdates { get; set; }
        void Initialize(Dictionary<string, object> defaults, bool autoFetch);
        void SetDefaults(Dictionary<string, object> defaults);
        Task<bool> ActivateAsync();
        bool TryGetRaw(string key, out string value);
        bool TryGetSource(string key, out string source);
        IReadOnlyCollection<string> GetKnownKeys();
    }

    internal static class FirebaseRemoteConfigAdapter
    {
        const string Tag = "[Palette:RemoteConfig]";

        static IFirebaseRemoteConfigAdapter s_impl;

        internal static void RegisterImpl(IFirebaseRemoteConfigAdapter impl)
        {
            s_impl = impl;
            PaletteLog.Vital($"{Tag} Implementation registered");
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseRemoteConfig, AdapterDiagnosticStatus.Registered,
                "registered", "Implementation registered");
        }

        public static bool HasImpl => s_impl != null;

        public static bool AutoActivateUpdates
        {
            get => s_impl?.AutoActivateUpdates ?? true;
            set { if (s_impl != null) s_impl.AutoActivateUpdates = value; }
        }

        public static void Initialize(Dictionary<string, object> defaults = null, bool autoFetch = true)
        {
            if (s_impl != null)
                s_impl.Initialize(defaults, autoFetch);
            else
            {
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseRemoteConfig, AdapterDiagnosticStatus.Unavailable,
                    "not_installed", "Remote Config implementation not installed");
                PaletteLog.Warning($"{Tag} Not installed");
            }
        }

        public static void SetDefaults(Dictionary<string, object> defaults) => s_impl?.SetDefaults(defaults);

        public static Task<bool> ActivateAsync() => s_impl?.ActivateAsync() ?? Task.FromResult(false);

        public static bool TryGetRaw(string key, out string value)
        {
            value = null;
            return s_impl?.TryGetRaw(key, out value) ?? false;
        }

        public static bool TryGetSource(string key, out string source)
        {
            source = null;
            return s_impl?.TryGetSource(key, out source) ?? false;
        }

        public static IReadOnlyCollection<string> GetKnownKeys()
            => s_impl?.GetKnownKeys() ?? System.Array.Empty<string>();
    }
}
