using System;
using System.Text;
using UnityEngine;
using Sorolla.Palette.Adapters;

namespace Sorolla.Palette.Purchasing
{
    internal static class StoreEnvironmentResolver
    {
        const string Tag = "[Palette:StoreEnvironmentResolver]";

        const string NonRenewingSubscription = "Non-Renewing Subscription";

        [Serializable] class JwsClaims { public string environment; public string type; }

        public static string DecodeJwsEnvironment(string jws)
        {
            string env = DecodeJwsClaims(jws)?.environment;
            return string.IsNullOrEmpty(env) ? null : NormalizeStoreEnvironment(env);
        }

        public static bool IsNonRenewingSubscription(string jws) =>
            DecodeJwsClaims(jws)?.type == NonRenewingSubscription;

        static JwsClaims DecodeJwsClaims(string jws)
        {
            if (string.IsNullOrEmpty(jws)) return null;
            string[] parts = jws.Split('.');
            if (parts.Length < 2 || string.IsNullOrEmpty(parts[1])) return null;
            try
            {
                string payloadJson = Encoding.UTF8.GetString(Base64UrlDecode(parts[1]));
                return JsonUtility.FromJson<JwsClaims>(payloadJson);
            }
            catch (Exception e)
            {
                PaletteLog.Verbose($"{Tag} Could not decode JWS claims: {e.Message}");
                return null;
            }
        }

        public static string NormalizeStoreEnvironment(string storeEnvironment)
        {
            if (string.IsNullOrEmpty(storeEnvironment)) return "unknown";

            string normalized = storeEnvironment.Trim().ToLowerInvariant();
            switch (normalized)
            {
                case "production":
                case "sandbox":
                case "xcode":
                    return normalized;
                default:
                    return "unknown";
            }
        }

        static byte[] Base64UrlDecode(string input)
        {
            string s = input.Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4)
            {
                case 2: s += "=="; break;
                case 3: s += "="; break;
            }
            return Convert.FromBase64String(s);
        }
    }
}
