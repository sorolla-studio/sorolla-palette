using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Sorolla.Palette.Adapters;
using Sorolla.Palette.ATT;

namespace Sorolla.Palette
{
    /// <summary>
    ///     Entry point for Palette SDK.
    ///     Auto-initializes at startup - NO MANUAL SETUP REQUIRED.
    ///     Runs the consent flow (Google UMP, then ATT on iOS) before ads start.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class SorollaBootstrapper : MonoBehaviour
    {
        static SorollaBootstrapper s_instance;

        void OnDestroy()
        {
            if (s_instance == this)
                s_instance = null;
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && s_instance == this && Palette.IsInitialized)
                Palette.OnAppFocusRegained();
        }

        void Start()
        {
            if (s_instance != this)
            {
                PaletteLog.Warning("[Palette] Extra SorollaBootstrapper found - the SDK auto-creates its own. Destroying this duplicate.");
                Destroy(this);
                return;
            }
            EnsurePersistent();
            StartCoroutine(Initialize());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoInit()
        {
            if (s_instance != null) return;

            SorollaDiagnostics.EnsureLogBridge();
            PaletteLog.Vital("[Palette] Auto-initializing...");
            SorollaDiagnostics.RecordAutoInitStarted();

            var go = new GameObject("[Palette SDK]");
            MakePersistent(go);
            SorollaDebugMenuLauncher.Ensure(go);
            QaBridgeServer.Ensure(go);
            s_instance = go.AddComponent<SorollaBootstrapper>();

            MaxAdapter.ScheduleDelegate = Schedule;
        }

        internal static void Schedule(float delaySeconds, Action callback)
        {
            if (s_instance == null) { callback?.Invoke(); return; }
            s_instance.StartCoroutine(DelayedInvoke(delaySeconds, callback));
        }

        static IEnumerator DelayedInvoke(float delaySeconds, Action callback)
        {
            yield return new WaitForSecondsRealtime(delaySeconds);
            callback?.Invoke();
        }

        static void MakePersistent(GameObject go)
        {
            try
            {
                DontDestroyOnLoad(go);
                PaletteLog.Verbose("[Palette] Successfully marked GameObject as persistent");
            }
            catch (Exception e)
            {
                PaletteLog.Verbose($"[Palette] DontDestroyOnLoad deferred to Start(): {e.Message}");
            }
        }

        void EnsurePersistent()
        {
            if (gameObject.scene.name == "DontDestroyOnLoad") return;

            try
            {
                DontDestroyOnLoad(gameObject);
                PaletteLog.Verbose("[Palette] Successfully marked GameObject as persistent (deferred)");
            }
            catch (Exception e)
            {
                PaletteLog.Error($"[Palette] Failed to persist SDK GameObject: {e.Message}");
            }
        }

        IEnumerator Initialize()
        {
#if SOROLLA_MAX_ENABLED && APPLOVIN_MAX_INSTALLED
            Palette.Initialize();
    #if UNITY_IOS && !UNITY_EDITOR
            yield return WaitForVisibleApp();
    #endif
            bool? umpAnswered = null;
            UmpBridge.Gather(answered => umpAnswered = answered);
            while (umpAnswered == null)
                yield return null;
    #if UNITY_IOS && !UNITY_EDITOR
            yield return RequestAttIfNotDetermined();
    #endif
            Palette.OnConsentGathered(umpAnswered.Value);
#elif UNITY_IOS && !UNITY_EDITOR
            yield return WaitForVisibleApp();
            yield return RequestAttIfNotDetermined();

            var finalStatus = ATTBridge.GetStatus();
            PaletteLog.Vital($"[Palette] Standalone ATT resolved: {finalStatus}");
            Palette.Initialize();
            Palette.TrackEvent("att_decision", new Dictionary<string, object>
            {
                { "att_status", Palette.AttString(finalStatus) },
                { "source", "standalone" },
            });
#else
            Palette.Initialize();
            yield break;
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        static IEnumerator WaitForVisibleApp()
        {
            yield return null;
            yield return new WaitForSecondsRealtime(1f);
        }

        static IEnumerator RequestAttIfNotDetermined()
        {
            if (ATTBridge.GetStatus() != ATTBridge.AuthorizationStatus.NotDetermined) yield break;

            bool attResponseReceived = false;
            ATTBridge.RequestAuthorization(_ => attResponseReceived = true);

            while (!attResponseReceived)
                yield return null;
        }
#endif
    }
}
