using System;
using System.Threading;
using UnityEngine;
using UnityEngine.Scripting;

namespace Sorolla.Palette.Adapters
{
    [Preserve]
    internal static class MainThread
    {
        static SynchronizationContext s_context;
        static int s_threadId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        [Preserve]
        internal static void Capture()
        {
            s_context = SynchronizationContext.Current;
            s_threadId = Thread.CurrentThread.ManagedThreadId;
        }

        internal static bool IsCurrent => s_context == null || Thread.CurrentThread.ManagedThreadId == s_threadId;

        internal static void Post(Action action) => s_context.Post(_ => action(), null);
    }
}
