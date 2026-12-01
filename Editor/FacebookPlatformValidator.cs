using System;
using Sorolla.Palette.Health;
using UnityEditor;
using UnityEngine.Networking;

namespace Sorolla.Palette.Editor
{
    static class FacebookPlatformValidator
    {
        internal enum ProbeState
        {
            NotStarted,
            Pending,
            Verified,
            PlatformMissing,
            CredentialInvalid,
            Unreachable,
        }

        internal readonly struct ProbeResult
        {
            internal readonly ProbeState State;
            internal readonly string AppId;
            internal readonly string PlatformName;
            internal readonly string Detail;
            internal readonly double TimestampSeconds;

            internal ProbeResult(ProbeState state, string appId, string platformName, string detail, double timestampSeconds)
            {
                State = state;
                AppId = appId;
                PlatformName = platformName;
                Detail = detail ?? "";
                TimestampSeconds = timestampSeconds;
            }
        }

        const int TimeoutSeconds = 3;

        static ProbeResult s_lastResult = new ProbeResult(ProbeState.NotStarted, null, null, null, 0);
        static string s_lastRequestKey;
        static int s_lastRequestId;

        internal static event Action OnProbeSettled;

        internal static ProbeResult Current => s_lastResult;

        internal static string ActivePlatformName() => EditorUserBuildSettings.activeBuildTarget switch
        {
            BuildTarget.iOS => "iOS",
            BuildTarget.Android => "Android",
            _ => null,
        };

        static string OtherPlatformName(string platformName) => platformName == "iOS" ? "Android" : "iOS";

        static FacebookPlatform GradedPlatform(string platformName) =>
            platformName == "iOS" ? FacebookPlatform.iOS : FacebookPlatform.Android;

        internal static void EnsureChecked(string appId, string clientToken)
        {
            string platformName = ActivePlatformName();
            if (platformName == null)
                return;

            int requestId = BeginProbe(appId, clientToken, platformName);
            if (requestId == NoProbeNeeded)
                return;

            string accessToken = Uri.EscapeDataString(appId + "|" + clientToken);
            string url = $"https://graph.facebook.com/{Uri.EscapeDataString(appId)}?fields=id,supported_platforms&access_token={accessToken}";

            var request = UnityWebRequest.Get(url);
            request.timeout = TimeoutSeconds;
            UnityWebRequestAsyncOperation op = request.SendWebRequest();
            op.completed += _ =>
            {
                ProbeResult settled = Evaluate(request, appId, platformName);
                request.Dispose();
                Settle(requestId, settled);
            };
        }

        internal const int NoProbeNeeded = 0;

        internal static int BeginProbe(string appId, string clientToken, string platformName)
        {
            string key = $"{appId}|{clientToken}|{platformName}";
            if (s_lastRequestKey == key)
                return NoProbeNeeded;

            s_lastRequestKey = key;
            s_lastRequestId++;
            s_lastResult = new ProbeResult(ProbeState.Pending, appId, platformName,
                "Checking Facebook app platform registration...", EditorApplication.timeSinceStartup);
            return s_lastRequestId;
        }

        internal static void Settle(int requestId, ProbeResult result)
        {
            if (requestId != s_lastRequestId)
                return;

            s_lastResult = result;
            OnProbeSettled?.Invoke();
        }

        static ProbeResult Evaluate(UnityWebRequest request, string appId, string platformName)
        {
            bool networkOrProtocolError = request.result == UnityWebRequest.Result.ConnectionError
                || request.result == UnityWebRequest.Result.DataProcessingError;

            return EvaluateResponse(networkOrProtocolError, request.responseCode,
                request.downloadHandler?.text, appId, platformName, EditorApplication.timeSinceStartup);
        }

        internal static ProbeResult EvaluateResponse(
            bool networkOrProtocolError, long responseCode, string body, string appId, string platformName, double now)
        {
            if (networkOrProtocolError)
            {
                return new ProbeResult(ProbeState.Unreachable, appId, platformName,
                    "Could not reach the Facebook Graph API (offline, or the endpoint is blocked). Re-run the check (Refresh) when online.", now);
            }

            if (responseCode != 200)
            {
                if (LooksLikeCredentialError(body))
                {
                    return new ProbeResult(ProbeState.CredentialInvalid, appId, platformName,
                        CredentialErrorDetail(appId, body), now);
                }

                return new ProbeResult(ProbeState.Unreachable, appId, platformName,
                    $"Facebook Graph API request failed (HTTP {responseCode}). Re-run the check (Refresh) when online.", now);
            }

            FacebookRegistrationResult registration =
                FacebookPlatformRegistration.Classify(body, appId, GradedPlatform(platformName));

            if (registration.Verdict == FacebookRegistrationVerdict.Unverified)
            {
                return new ProbeResult(ProbeState.Unreachable, appId, platformName,
                    "Facebook Graph API response could not be parsed. Re-run the check (Refresh) when online.",
                    now);
            }

            if (registration.Verdict == FacebookRegistrationVerdict.NotRegistered)
            {
                return new ProbeResult(ProbeState.PlatformMissing, appId, platformName,
                    $"FB app {appId} has no {platformName} platform registered in the FB console.\n" +
                    $"  Every native Graph/Login/attribution call from {platformName} will be rejected.", now);
            }

            string detail = registration.OtherPlatformRegistered
                ? $"Facebook app {appId} has Android + iOS platforms registered."
                : $"Facebook app {appId}: {platformName} registered · {OtherPlatformName(platformName)} not registered.";
            return new ProbeResult(ProbeState.Verified, appId, platformName, detail, now);
        }

        static bool LooksLikeCredentialError(string body)
        {
            if (string.IsNullOrEmpty(body)) return false;
            return body.Contains("OAuthException") || body.Contains("Invalid OAuth access token")
                || body.Contains("invalid_token") || body.Contains("Invalid access token");
        }

        static string CredentialErrorDetail(string appId, string body)
        {
            string graphMessage = FacebookPlatformRegistration.TryGetGraphErrorMessage(body, out string msg) ? msg : null;

            string cause = graphMessage != null && graphMessage.Contains("Application has been deleted")
                ? $"Facebook app {appId} has been deleted from the developer console."
                : graphMessage != null && graphMessage.Contains("Invalid OAuth access token signature")
                    ? $"Facebook app {appId} exists, but the client token in FacebookSettings.asset does not match it."
                    : graphMessage != null && graphMessage.Contains("Invalid application ID")
                        ? $"App id {appId} in FacebookSettings.asset does not match any Facebook app."
                        : $"Facebook appId/clientToken pair for app {appId} was rejected by the Graph API.";

            return cause + "\n  Facebook init will report AuthError; analytics and attribution silently stop reaching Facebook.";
        }

    }
}
