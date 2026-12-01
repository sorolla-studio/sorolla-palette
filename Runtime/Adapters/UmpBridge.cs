using System;
using System.Threading;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
using AOT;
#elif UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Scripting;
#endif

namespace Sorolla.Palette.Adapters
{
    internal static class UmpBridge
    {
        const string Tag = "[Palette:UMP]";

        internal static void Gather(Action<bool> onDone)
        {
#if UNITY_IOS && !UNITY_EDITOR
            s_gathered = OnMainThread("Consent update", onDone);
            _SorollaUMP_Gather(OnGathered);
#elif UNITY_ANDROID && !UNITY_EDITOR
            Action<string> done = OnMainThread("Consent update", onDone);
            RunOnUiThread(done, activity =>
            {
                using var ump = new AndroidJavaClass(Ump + "UserMessagingPlatform");
                using var parameters = new AndroidJavaObject(Ump + "ConsentRequestParameters$Builder");
                ump.CallStatic<AndroidJavaObject>("getConsentInformation", activity).Call("requestConsentInfoUpdate",
                    activity, parameters.Call<AndroidJavaObject>("build"),
                    new Listener(Ump + "ConsentInformation$OnConsentInfoUpdateSuccessListener", _ =>
                    {
                        try
                        {
                            using var form = new AndroidJavaClass(Ump + "UserMessagingPlatform");
                            form.CallStatic("loadAndShowConsentFormIfRequired", activity,
                                new Listener(Ump + "ConsentForm$OnConsentFormDismissedListener", done));
                        }
                        catch (Exception e) { done(e.Message); }
                    }),
                    new Listener(Ump + "ConsentInformation$OnConsentInfoUpdateFailureListener", done));
            });
#else
            onDone?.Invoke(false);
#endif
        }

        internal static bool PrivacyOptionsRequired
        {
            get
            {
                try
                {
#if UNITY_IOS && !UNITY_EDITOR
                    return _SorollaUMP_PrivacyOptionsRequired() != 0;
#elif UNITY_ANDROID && !UNITY_EDITOR
                    using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                    using var ump = new AndroidJavaClass(Ump + "UserMessagingPlatform");
                    using var info = ump.CallStatic<AndroidJavaObject>("getConsentInformation", activity);
                    using var status = info.Call<AndroidJavaObject>("getPrivacyOptionsRequirementStatus");
                    return status.Call<string>("name") == "REQUIRED";
#else
                    return false;
#endif
                }
                catch (Exception e)
                {
                    PaletteLog.Verbose($"{Tag} Privacy options status unavailable: {e.Message}");
                    return false;
                }
            }
        }

        internal static void ShowPrivacyOptions(Action onClosed)
        {
#if UNITY_IOS && !UNITY_EDITOR
            bool formOpen = s_privacyOptionsClosed != null;
            s_privacyOptionsClosed += OnMainThread("Privacy options", _ => onClosed?.Invoke());
            if (!formOpen)
                _SorollaUMP_ShowPrivacyOptions(OnPrivacyOptionsClosed);
#elif UNITY_ANDROID && !UNITY_EDITOR
            Action<string> done = OnMainThread("Privacy options", _ => onClosed?.Invoke());
            RunOnUiThread(done, activity =>
            {
                using var ump = new AndroidJavaClass(Ump + "UserMessagingPlatform");
                ump.CallStatic("showPrivacyOptionsForm", activity,
                    new Listener(Ump + "ConsentForm$OnConsentFormDismissedListener", done));
            });
#else
            onClosed?.Invoke();
#endif
        }

        static Action<string> OnMainThread(string step, Action<bool> then)
        {
            SynchronizationContext mainThread = SynchronizationContext.Current;
            return error => mainThread.Post(_ =>
            {
                if (error != null)
                    PaletteLog.Warning($"{Tag} {step} failed: {error}");
                then?.Invoke(error == null);
            }, null);
        }

#if UNITY_IOS && !UNITY_EDITOR
        static Action<string> s_gathered;
        static Action<string> s_privacyOptionsClosed;

        delegate void NativeUMPCallback(string error);

        [MonoPInvokeCallback(typeof(NativeUMPCallback))]
        static void OnGathered(string error)
        {
            Action<string> cb = s_gathered;
            s_gathered = null;
            cb?.Invoke(error);
        }

        [MonoPInvokeCallback(typeof(NativeUMPCallback))]
        static void OnPrivacyOptionsClosed(string error)
        {
            Action<string> cb = s_privacyOptionsClosed;
            s_privacyOptionsClosed = null;
            cb?.Invoke(error);
        }

        [DllImport("__Internal")]
        static extern void _SorollaUMP_Gather(NativeUMPCallback callback);

        [DllImport("__Internal")]
        static extern int _SorollaUMP_PrivacyOptionsRequired();

        [DllImport("__Internal")]
        static extern void _SorollaUMP_ShowPrivacyOptions(NativeUMPCallback callback);
#elif UNITY_ANDROID && !UNITY_EDITOR
        const string Ump = "com.google.android.ump.";

        static void RunOnUiThread(Action<string> done, Action<AndroidJavaObject> body)
        {
            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try { body(activity); }
                    catch (Exception e) { done(e.Message); }
                }));
            }
            catch (Exception e)
            {
                done(e.Message);
            }
        }

        sealed class Listener : AndroidJavaProxy
        {
            readonly Action<string> _onResult;

            public Listener(string javaInterface, Action<string> onResult) : base(javaInterface)
            {
                _onResult = onResult;
            }

            [Preserve] void onConsentInfoUpdateSuccess() => _onResult(null);
            [Preserve] void onConsentInfoUpdateFailure(AndroidJavaObject error) => _onResult(Message(error));
            [Preserve] void onConsentFormDismissed(AndroidJavaObject error) => _onResult(Message(error));

            static string Message(AndroidJavaObject error) =>
                error == null ? null : error.Call<string>("getMessage") ?? "error without message";
        }
#endif
    }
}
