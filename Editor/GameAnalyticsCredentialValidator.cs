using System;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine.Networking;

namespace Sorolla.Palette.Editor
{
    static class GameAnalyticsCredentialValidator
    {
        internal enum ProbeState
        {
            NotStarted,
            Pending,
            CredentialsValid,
            CredentialInvalid,
            Unreachable,
        }

        internal readonly struct ProbeResult
        {
            internal readonly ProbeState State;
            internal readonly string GameKey;
            internal readonly string Detail;
            internal readonly double TimestampSeconds;

            internal ProbeResult(ProbeState state, string gameKey, string detail, double timestampSeconds)
            {
                State = state;
                GameKey = gameKey;
                Detail = detail ?? "";
                TimestampSeconds = timestampSeconds;
            }
        }

        const int TimeoutSeconds = 3;
        const string CollectorHost = "https://api.gameanalytics.com/v2";

        static ProbeResult s_lastResult = new ProbeResult(ProbeState.NotStarted, null, null, 0);
        static string s_lastRequestKey;
        static int s_lastRequestId;

        internal static event Action OnProbeSettled;

        internal static ProbeResult Current => s_lastResult;

        static string ActivePlatformName() => EditorUserBuildSettings.activeBuildTarget switch
        {
            BuildTarget.iOS => "ios",
            BuildTarget.Android => "android",
            _ => null,
        };

        internal static void EnsureChecked(string gameKey, string secretKey)
        {
            string platform = ActivePlatformName();
            if (platform == null)
                return;

            int requestId = BeginProbe(gameKey, secretKey);
            if (requestId == NoProbeNeeded)
                return;

            string body = "{\"platform\":\"" + platform + "\",\"os_version\":\"" + platform + " 1.0\",\"sdk_version\":\"rest api v2\"}";
            byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
            string authHeader = ComputeAuthHeader(bodyBytes, secretKey);

            var request = new UnityWebRequest($"{CollectorHost}/{Uri.EscapeDataString(gameKey)}/init", "POST")
            {
                uploadHandler = new UploadHandlerRaw(bodyBytes),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", authHeader);

            UnityWebRequestAsyncOperation op = request.SendWebRequest();
            op.completed += _ =>
            {
                ProbeResult settled = Evaluate(request, gameKey);
                request.Dispose();
                Settle(requestId, settled);
            };
        }

        internal const int NoProbeNeeded = 0;

        internal static int BeginProbe(string gameKey, string secretKey)
        {
            string key = $"{gameKey}|{secretKey}";
            if (s_lastRequestKey == key)
                return NoProbeNeeded;

            s_lastRequestKey = key;
            s_lastRequestId++;
            s_lastResult = new ProbeResult(ProbeState.Pending, gameKey,
                "Checking GameAnalytics credentials...", EditorApplication.timeSinceStartup);
            return s_lastRequestId;
        }

        internal static void Settle(int requestId, ProbeResult result)
        {
            if (requestId != s_lastRequestId)
                return;

            s_lastResult = result;
            OnProbeSettled?.Invoke();
        }

        static string ComputeAuthHeader(byte[] bodyBytes, string secretKey)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey));
            byte[] hash = hmac.ComputeHash(bodyBytes);
            return Convert.ToBase64String(hash);
        }

        static ProbeResult Evaluate(UnityWebRequest request, string gameKey)
        {
            double now = EditorApplication.timeSinceStartup;

            bool networkOrProtocolError = request.result == UnityWebRequest.Result.ConnectionError
                || request.result == UnityWebRequest.Result.DataProcessingError;

            if (networkOrProtocolError)
            {
                return new ProbeResult(ProbeState.Unreachable, gameKey,
                    "Could not reach the GameAnalytics collector (offline, or the endpoint is blocked). Re-run the check (Refresh) when online.", now);
            }

            long responseCode = request.responseCode;

            string displayKey = gameKey.Length > 8 ? gameKey.Substring(0, 8) + "…" : gameKey;

            if (responseCode == 401)
            {
                return new ProbeResult(ProbeState.CredentialInvalid, gameKey,
                    $"GameAnalytics game key/secret key pair for {displayKey} was rejected by the collector (HTTP 401).\n" +
                    "  Events will fail to submit; GA will silently show no data for this build.", now);
            }

            if (responseCode != 200)
            {
                return new ProbeResult(ProbeState.Unreachable, gameKey,
                    $"GameAnalytics init request failed unexpectedly (HTTP {responseCode}). Re-run the check (Refresh) when online.", now);
            }

            return new ProbeResult(ProbeState.CredentialsValid, gameKey,
                $"GameAnalytics credentials for {displayKey} are a live, matched pair.", now);
        }
    }
}
