using System;
using Firebase.Crashlytics;
using UnityEngine;
using UnityEngine.Scripting;

namespace Sorolla.Palette.Adapters
{
    [Preserve]
    internal class FirebaseCrashlyticsAdapterImpl : IFirebaseCrashlyticsAdapter
    {
        const string Tag = "[Palette:Crashlytics]";
        private bool _initRequested;
        private bool _ready;
        private bool _initFailed;
        private bool _captureExceptions;
        private readonly PendingActionQueue _pendingActions = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        [Preserve]
        private static void Register()
        {
            FirebaseCrashlyticsAdapter.RegisterImpl(new FirebaseCrashlyticsAdapterImpl());
        }

        public bool IsReady => _ready;
        public bool IsCrashlyticsCollectionEnabled => _ready && Crashlytics.IsCrashlyticsCollectionEnabled;

        public void Initialize(bool captureUncaughtExceptions)
        {
            if (_initRequested) return;
            _initRequested = true;
            _captureExceptions = captureUncaughtExceptions;

            FirebaseCoreManager.Initialize(available =>
            {
                if (available)
                {
                    Crashlytics.ReportUncaughtExceptionsAsFatal = true;

                    _ready = true;
                    PaletteLog.Vital($"{Tag} Initialized (ReportUncaughtExceptionsAsFatal=true)");
                    AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseCrashlytics, AdapterDiagnosticStatus.Ready,
                        "initialized", "Initialized");

                    if (_captureExceptions)
                        Application.logMessageReceived += OnLogMessageReceived;

                    FlushPendingActions();
                }
                else
                {
                    PaletteLog.Error($"{Tag} Firebase not available");
                    AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseCrashlytics, AdapterDiagnosticStatus.Failed,
                        "firebase_unavailable", "Firebase not available");
                    _initFailed = true;
                    _pendingActions.Clear();
                }
            });
        }

        private void FlushPendingActions()
        {
            _pendingActions.Flush(e =>
            {
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseCrashlytics,
                    AdapterDiagnosticStatus.Warning, "queued_action_threw",
                    "Queued Crashlytics action threw during flush");
                PaletteLog.Warning($"{Tag} Queued action threw during flush: {e.Message}");
            });
        }

        private void QueueOrExecute(Action action)
        {
            if (_ready)
            {
                action();
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseCrashlytics,
                    AdapterDiagnosticStatus.DispatchAccepted, "action_sent", "Crashlytics action sent");
            }
            else if (_initRequested && !_initFailed)
                _pendingActions.Enqueue(action);
            else if (_initFailed)
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseCrashlytics,
                    AdapterDiagnosticStatus.DispatchDropped, "init_failed_drop",
                    "Crashlytics init failed - dropping action");
            else
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.FirebaseCrashlytics,
                    AdapterDiagnosticStatus.DispatchDropped, "before_init_drop",
                    "Crashlytics action dropped before init");
        }

        private void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Assert)
                return;

            try
            {
                Crashlytics.Log($"[{type}] {condition}");
                if (!string.IsNullOrEmpty(stackTrace))
                    Crashlytics.Log(stackTrace);
            }
            catch { }
        }

        public void LogException(Exception exception)
        {
            QueueOrExecute(() => Crashlytics.LogException(exception));
        }

        public void Log(string message)
        {
            QueueOrExecute(() => Crashlytics.Log(message));
        }

        public void SetCustomKey(string key, string value)
        {
            QueueOrExecute(() => Crashlytics.SetCustomKey(key, value));
        }
    }
}
