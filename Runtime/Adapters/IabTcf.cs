using System;
using UnityEngine;

namespace Sorolla.Palette.Adapters
{
    internal static class IabTcf
    {
        internal static bool Read(out bool tcStringPresent, out int gdprApplies, out string purposeConsents)
        {
            tcStringPresent = false;
            gdprApplies = -1;
            purposeConsents = "";
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using var context = activity.Call<AndroidJavaObject>("getApplicationContext");
                using var prefsManager = new AndroidJavaClass("android.preference.PreferenceManager");
                using var prefs = prefsManager.CallStatic<AndroidJavaObject>("getDefaultSharedPreferences", context);
                tcStringPresent = !string.IsNullOrEmpty(prefs.Call<string>("getString", "IABTCF_TCString", null));
                purposeConsents = prefs.Call<string>("getString", "IABTCF_PurposeConsents", null) ?? "";
                gdprApplies = ReadGdprApplies(() => prefs.Call<int>("getInt", "IABTCF_gdprApplies", -1));
#else
                tcStringPresent = !string.IsNullOrEmpty(PlayerPrefs.GetString("IABTCF_TCString", ""));
                purposeConsents = PlayerPrefs.GetString("IABTCF_PurposeConsents", "");
                gdprApplies = ReadGdprApplies(() => PlayerPrefs.GetInt("IABTCF_gdprApplies", -1));
#endif
                return true;
            }
            catch (Exception e)
            {
                PaletteLog.Verbose($"[Palette] IABTCF read failed: {e.Message}");
                tcStringPresent = false;
                purposeConsents = "";
                return false;
            }
        }

        static int ReadGdprApplies(Func<int> read)
        {
            try
            {
                return read();
            }
            catch (Exception e)
            {
                PaletteLog.Verbose($"[Palette] IABTCF_gdprApplies read failed: {e.Message}");
                return -1;
            }
        }
    }
}
