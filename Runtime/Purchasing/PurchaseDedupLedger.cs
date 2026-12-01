using System.Collections.Generic;
using UnityEngine;

namespace Sorolla.Palette.Purchasing
{
    internal static class PurchaseDedupLedger
    {
        const string ProcessedTxPrefsKey = "sorolla.purchase.processed_tx_ids";
        const int ProcessedTxMax = 512;
        static HashSet<string> s_processedTxIds;
        static readonly List<string> s_processedTxOrder = new List<string>();
        static readonly HashSet<string> s_inFlightTxIds = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_processedTxIds = null;
            s_processedTxOrder.Clear();
            s_inFlightTxIds.Clear();
        }

        public static bool TryBegin(string dedupKey)
        {
            if (string.IsNullOrEmpty(dedupKey)) return true;
            LoadProcessedTxIds();
            if (s_processedTxIds.Contains(dedupKey)) return false;
            return s_inFlightTxIds.Add(dedupKey);
        }

        public static void Commit(string dedupKey)
        {
            if (string.IsNullOrEmpty(dedupKey)) return;
            LoadProcessedTxIds();
            s_inFlightTxIds.Remove(dedupKey);
            if (!s_processedTxIds.Add(dedupKey)) return;
            s_processedTxOrder.Add(dedupKey);
            while (s_processedTxOrder.Count > ProcessedTxMax)
            {
                string evicted = s_processedTxOrder[0];
                s_processedTxOrder.RemoveAt(0);
                s_processedTxIds.Remove(evicted);
            }
            PlayerPrefs.SetString(ProcessedTxPrefsKey, string.Join("\n", s_processedTxOrder));
            PlayerPrefs.Save();
        }

        static void LoadProcessedTxIds()
        {
            if (s_processedTxIds != null) return;
            s_processedTxIds = new HashSet<string>();
            string raw = PlayerPrefs.GetString(ProcessedTxPrefsKey, "");
            if (string.IsNullOrEmpty(raw)) return;
            foreach (string id in raw.Split('\n'))
                if (!string.IsNullOrEmpty(id) && s_processedTxIds.Add(id))
                    s_processedTxOrder.Add(id);
        }
    }
}
