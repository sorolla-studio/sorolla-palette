using System;
using Sorolla.Palette.Adapters;
using UnityEngine;

namespace Sorolla.Palette
{
    [Flags]
    internal enum SorollaCoverageFact
    {
        None = 0,
        Consent = 1 << 0,
        Progression = 1 << 1,
        Economy = 1 << 2,
        CustomEvent = 1 << 3,
        Interstitial = 1 << 4,
        Rewarded = 1 << 5,
        AdRevenue = 1 << 6,
        IapPurchase = 1 << 7,
        AdjustPurchaseVerification = 1 << 8,
    }

    internal static class SorollaCoverageLedger
    {
        const string PrefsKey = "sorolla.coverage_ledger";

        static SorollaCoverageFact s_cached;
        static bool s_loaded;

        static string Identity => $"{Application.version}|{Application.buildGUID}|{Palette.SdkVersion}";

        internal static SorollaCoverageFact Merge(SorollaCoverageFact sessionFacts)
        {
            SorollaCoverageFact merged = Load() | sessionFacts;
            if (merged == s_cached) return merged;

            s_cached = merged;
            try
            {
                PlayerPrefs.SetString(PrefsKey, $"{Identity}|{(int)merged}");
                PlayerPrefs.Save();
            }
            catch (Exception e)
            {
                PaletteLog.Verbose($"[Palette:Coverage] Could not persist the coverage ledger: {e.Message}");
            }
            return merged;
        }

        internal static void Clear()
        {
            s_cached = SorollaCoverageFact.None;
            s_loaded = true;
            PlayerPrefs.DeleteKey(PrefsKey);
        }

        static SorollaCoverageFact Load()
        {
            if (s_loaded) return s_cached;
            s_loaded = true;
            s_cached = SorollaCoverageFact.None;

            string stored = PlayerPrefs.GetString(PrefsKey, null);
            if (string.IsNullOrEmpty(stored)) return s_cached;

            int lastSeparator = stored.LastIndexOf('|');
            if (lastSeparator <= 0) return s_cached;

            string identity = stored.Substring(0, lastSeparator);
            if (identity != Identity) return s_cached;

            if (int.TryParse(stored.Substring(lastSeparator + 1), out int bits))
                s_cached = (SorollaCoverageFact)bits;
            return s_cached;
        }
    }
}
