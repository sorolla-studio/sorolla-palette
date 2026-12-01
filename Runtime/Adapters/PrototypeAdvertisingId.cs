using System;
using UnityEngine;

namespace Sorolla.Palette.Adapters
{
    static class PrototypeAdvertisingId
    {
        internal static void GetIdfa(Action<string> callback)
        {
#if UNITY_IOS && !UNITY_EDITOR
            bool started = Application.RequestAdvertisingIdentifierAsync((advertisingId, trackingEnabled, error) =>
            {
                callback?.Invoke(trackingEnabled ? advertisingId : null);
            });

            if (!started)
                callback?.Invoke(null);
#else
            callback?.Invoke(null);
#endif
        }
    }
}
