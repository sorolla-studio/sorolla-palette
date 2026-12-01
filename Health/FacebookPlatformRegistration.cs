using System;
using System.Collections.Generic;

namespace Sorolla.Palette.Health
{
    internal enum FacebookPlatform
    {
        iOS,
        Android,
    }

    internal enum FacebookRegistrationVerdict
    {
        Unverified,

        NotRegistered,

        Registered,
    }

    internal readonly struct FacebookRegistrationResult
    {
        internal readonly FacebookRegistrationVerdict Verdict;

        internal readonly bool OtherPlatformRegistered;

        internal FacebookRegistrationResult(FacebookRegistrationVerdict verdict, bool otherPlatformRegistered)
        {
            Verdict = verdict;
            OtherPlatformRegistered = otherPlatformRegistered;
        }
    }

    internal static class FacebookPlatformRegistration
    {
        public static FacebookRegistrationResult Classify(string body, string appId, FacebookPlatform platform)
        {
            if (string.IsNullOrEmpty(body) || string.IsNullOrEmpty(appId))
                return Unverified();

            if (!(MiniJson.Deserialize(body) is Dictionary<string, object> json))
                return Unverified();

            if (!json.TryGetValue("supported_platforms", out object raw))
            {
                return ProvesAppId(json, appId)
                    ? new FacebookRegistrationResult(FacebookRegistrationVerdict.NotRegistered, false)
                    : Unverified();
            }

            if (!(raw is List<object> list))
                return Unverified();

            var platforms = new List<string>();
            foreach (object entry in list)
            {
                if (entry is string s)
                    platforms.Add(s);
            }

            bool registered = IsRegistered(platforms, platform);
            bool otherRegistered = IsRegistered(platforms, Other(platform));
            return new FacebookRegistrationResult(
                registered ? FacebookRegistrationVerdict.Registered : FacebookRegistrationVerdict.NotRegistered,
                otherRegistered);
        }

        static FacebookRegistrationResult Unverified() =>
            new FacebookRegistrationResult(FacebookRegistrationVerdict.Unverified, false);

        static FacebookPlatform Other(FacebookPlatform platform) =>
            platform == FacebookPlatform.iOS ? FacebookPlatform.Android : FacebookPlatform.iOS;

        static bool ProvesAppId(Dictionary<string, object> json, string appId) =>
            json.TryGetValue("id", out object rawId)
            && rawId is string id
            && string.Equals(id, appId, StringComparison.Ordinal);

        static bool IsRegistered(List<string> supportedPlatforms, FacebookPlatform platform)
        {
            foreach (string entry in supportedPlatforms)
            {
                if (platform == FacebookPlatform.iOS)
                {
                    if (string.Equals(entry, "IPHONE", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(entry, "IPAD", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                else if (string.Equals(entry, "ANDROID", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool TryGetGraphErrorMessage(string body, out string message)
        {
            message = null;
            if (string.IsNullOrEmpty(body)) return false;
            if (!(MiniJson.Deserialize(body) is Dictionary<string, object> json)) return false;
            if (!json.TryGetValue("error", out object rawError) || !(rawError is Dictionary<string, object> error)) return false;
            if (!error.TryGetValue("message", out object rawMessage) || !(rawMessage is string s)) return false;
            message = s;
            return true;
        }
    }
}
