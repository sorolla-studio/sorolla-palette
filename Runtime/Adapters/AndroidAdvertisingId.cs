using System;
using System.Threading;
using UnityEngine;

namespace Sorolla.Palette.Adapters
{
    static class AndroidAdvertisingId
    {
        internal static void GetGoogleAdId(Action<string> callback)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            new Thread(() =>
            {
                string gaid = null;

                if (AndroidJNI.AttachCurrentThread() != 0)
                {
                    callback?.Invoke(null);
                    return;
                }

                try
                {
                    try
                    {
                        using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                        using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                        using var clientClass = new AndroidJavaClass("com.google.android.gms.ads.identifier.AdvertisingIdClient");
                        using var info = clientClass.CallStatic<AndroidJavaObject>("getAdvertisingIdInfo", activity);
                        bool limitAdTracking = info.Call<bool>("isLimitAdTrackingEnabled");
                        gaid = limitAdTracking ? null : info.Call<string>("getId");
                    }
                    catch (Exception)
                    {
                        gaid = null;
                    }
                }
                finally
                {
                    AndroidJNI.DetachCurrentThread();
                }

                callback?.Invoke(gaid);
            }) { IsBackground = true }.Start();
#else
            callback?.Invoke(null);
#endif
        }
    }
}
