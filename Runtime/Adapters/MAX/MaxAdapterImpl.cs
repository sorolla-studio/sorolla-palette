using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace Sorolla.Palette.Adapters
{
    [Preserve]
    internal class MaxAdapterImpl : IMaxAdapter
    {
        string _bannerId;
        bool _init;
        bool _initStarted;
        string _interstitialId;
        bool _interstitialReady;
        Action _onInterstitialComplete;
        Action _onInterstitialFailed;
        string _interstitialPlacement;
        string _rewardedPlacement;

        Action _onRewardComplete;
        Action _onRewardFailed;
        string _rewardedId;

        bool _rewardedReady;
        bool _userWaitingForRewarded;
        bool _userWaitingForInterstitial;
        bool _rewardedLoadLogged;
        bool _interstitialLoadLogged;
        bool _rewardedLoadStarted;
        bool _interstitialLoadStarted;
        bool _rewardedLoadFailed;
        bool _interstitialLoadFailed;
        string _lastRewardedLoadIssue = "Not requested";
        string _lastInterstitialLoadIssue = "Not requested";

        int _savedSleepTimeout;
        bool _screenAwakeActive;

        const int MaxBackoffShift = 6;
        int _interstitialRetryAttempt;
        int _rewardedRetryAttempt;
        int _interstitialRetryGen;
        int _rewardedRetryGen;

        public bool IsInitialized => _init;
        public bool IsRewardedAdReady => _init && _rewardedReady && MaxSdk.IsRewardedAdReady(_rewardedId);
        public bool IsInterstitialAdReady => _init && _interstitialReady && MaxSdk.IsInterstitialReady(_interstitialId);
        public bool HasRewardedLoadStarted => _rewardedLoadStarted;
        public bool HasInterstitialLoadStarted => _interstitialLoadStarted;
        public bool HasRewardedLoadFailed => _rewardedLoadFailed;
        public bool HasInterstitialLoadFailed => _interstitialLoadFailed;
        public string LastRewardedLoadIssue => _lastRewardedLoadIssue;
        public string LastInterstitialLoadIssue => _lastInterstitialLoadIssue;

        public event Action<AdType, bool> OnAdLoadingStateChanged;
        public event Action OnSdkInitialized;

        public void Initialize(string rewardedId, string interstitialId, string bannerId, bool verboseLogging = false)
        {
            if (_init || _initStarted) return;
            _initStarted = true;

            _rewardedId = rewardedId;
            _interstitialId = interstitialId;
            _bannerId = bannerId;

            PaletteLog.Vital("[Palette:MAX] Initializing...");
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.Initializing,
                "init_requested", "Initializing");

            MaxSdk.SetVerboseLogging(verboseLogging);
            MaxSdk.SetCreativeDebuggerEnabled(verboseLogging);

            MaxSdkBase.InvokeEventsOnUnityMainThread = null;

            MaxSdkCallbacks.OnSdkInitializedEvent += OnSdkInit;

            MaxSdk.InitializeSdk();
        }

        public void ShowMediationDebugger()
        {
            if (!_init)
            {
                PaletteLog.Warning("[Palette:MAX] Cannot show mediation debugger - SDK not initialized yet");
                return;
            }
            MaxSdk.ShowMediationDebugger();
        }

        public void ShowCreativeDebugger()
        {
            if (!_init)
            {
                PaletteLog.Warning("[Palette:MAX] Cannot show creative debugger - SDK not initialized yet");
                return;
            }
            MaxSdk.ShowCreativeDebugger();
        }

        public void UpdateConsent(bool consent)
        {
            MaxSdk.SetHasUserConsent(consent);
            PaletteLog.Vital($"[Palette:MAX] SetHasUserConsent({consent})");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        [Preserve]
        static void Register()
        {
            PaletteLog.Verbose("[Palette:MAX] Register() called - assembly is loaded!");
            var impl = new MaxAdapterImpl();
            Application.focusChanged += impl.OnAppFocusChanged;
            MaxAdapter.RegisterImpl(impl);
        }

        void AcquireScreenWake()
        {
            if (_screenAwakeActive) return;
            _savedSleepTimeout = Screen.sleepTimeout;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _screenAwakeActive = true;
        }

        void ReleaseScreenWake()
        {
            if (!_screenAwakeActive) return;
            Screen.sleepTimeout = _savedSleepTimeout;
            _screenAwakeActive = false;
        }

        void OnAppFocusChanged(bool hasFocus)
        {
            if (hasFocus && _screenAwakeActive) ReleaseScreenWake();
        }

        void OnSdkInit(MaxSdkBase.SdkConfiguration config)
        {
            PaletteLog.Vital("[Palette:MAX] Initialized");
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.Ready,
                "initialized", "Initialized");

            _init = true;

            InitRewarded();
            InitInterstitial();

            OnSdkInitialized?.Invoke();
        }

        #region Rewarded

        void InitRewarded()
        {
            if (string.IsNullOrEmpty(_rewardedId)) return;

            MaxSdkCallbacks.Rewarded.OnAdLoadedEvent += OnRewardedAdLoaded;
            MaxSdkCallbacks.Rewarded.OnAdLoadFailedEvent += OnRewardedAdLoadFailed;
            MaxSdkCallbacks.Rewarded.OnAdHiddenEvent += OnRewardedAdHidden;
            MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent += OnRewardedAdDisplayFailed;
            MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent += OnRewardedAdReceivedReward;
            MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent += OnRewardedAdRevenuePaid;

            LoadRewarded();
        }

        void OnRewardedAdLoaded(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            _rewardedReady = true;
            _rewardedLoadFailed = false;
            _lastRewardedLoadIssue = "Loaded";
            _rewardedRetryAttempt = 0;
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.Ready,
                "rewarded_loaded", "Rewarded ad loaded");
            if (!_rewardedLoadLogged)
            {
                _rewardedLoadLogged = true;
                PaletteLog.Vital("[Palette:MAX] Rewarded ad loaded");
            }
            else
            {
                PaletteLog.Verbose("[Palette:MAX] Rewarded ad loaded");
            }
            if (_userWaitingForRewarded)
            {
                _userWaitingForRewarded = false;
                OnAdLoadingStateChanged?.Invoke(AdType.Rewarded, false);
            }
        }

        void OnRewardedAdLoadFailed(string adUnitId, MaxSdkBase.ErrorInfo errorInfo)
        {
            _rewardedReady = false;
            _rewardedLoadFailed = true;
            _lastRewardedLoadIssue = $"Load failed: code={(int)errorInfo.Code}, mediatedCode={errorInfo.MediatedNetworkErrorCode}";
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.Warning,
                "rewarded_load_failed", _lastRewardedLoadIssue);
            PaletteLog.WarningOnce($"max.rewarded.load_failed.{(int)errorInfo.Code}.{errorInfo.MediatedNetworkErrorCode}",
                $"[Palette:MAX] Rewarded ad load failed; retrying with backoff. code={(int)errorInfo.Code}, mediatedCode={errorInfo.MediatedNetworkErrorCode}. Rebuild with verbose logging to inspect SDK details.");
            PaletteLog.Verbose($"[Palette:MAX] Rewarded ad load failed detail: {errorInfo.Message}");
            if (_userWaitingForRewarded)
            {
                _userWaitingForRewarded = false;
                OnAdLoadingStateChanged?.Invoke(AdType.Rewarded, false);
            }
            ScheduleRewardedRetry();
        }

        void OnRewardedAdHidden(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            ReleaseScreenWake();
            _rewardedReady = false;
            _rewardedPlacement = null;
            LoadRewarded();
        }

        void OnRewardedAdDisplayFailed(string adUnitId, MaxSdkBase.ErrorInfo errorInfo, MaxSdkBase.AdInfo adInfo)
        {
            ReleaseScreenWake();
            _rewardedReady = false;

            if (_userWaitingForRewarded)
            {
                _userWaitingForRewarded = false;
                OnAdLoadingStateChanged?.Invoke(AdType.Rewarded, false);
            }

            TrackAdShowFailed("rewarded", "display_error", adInfo?.NetworkName, errorInfo, ShownPlacement(adInfo, _rewardedPlacement));
            _rewardedPlacement = null;
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.Warning,
                "rewarded_display_failed", "Rewarded ad display failed");
            PaletteLog.Warning($"[Palette:MAX] Rewarded ad display failed. code={(int)errorInfo.Code}, mediatedCode={errorInfo.MediatedNetworkErrorCode}. Rebuild with verbose logging to inspect SDK details.");
            PaletteLog.Verbose($"[Palette:MAX] Rewarded ad display failed detail: {errorInfo.Message}");

            _onRewardFailed?.Invoke();
            _onRewardFailed = null;
            _onRewardComplete = null;
            LoadRewarded();
        }

        void OnRewardedAdReceivedReward(string adUnitId, MaxSdkBase.Reward reward, MaxSdkBase.AdInfo adInfo)
        {
            if (_userWaitingForRewarded)
            {
                _userWaitingForRewarded = false;
                OnAdLoadingStateChanged?.Invoke(AdType.Rewarded, false);
            }

            _onRewardComplete?.Invoke();
            _onRewardComplete = null;
            _onRewardFailed = null;
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.Ready,
                "rewarded_completed", "Rewarded ad completed");
            PaletteLog.Vital("[Palette:MAX] Rewarded ad completed");
        }

        void OnRewardedAdRevenuePaid(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            TrackAdRevenue(adInfo, "rewarded");
        }

        void LoadRewarded()
        {
            _rewardedLoadStarted = true;
            if (_lastRewardedLoadIssue == "Not requested")
                _lastRewardedLoadIssue = "Requested";

            if (_userWaitingForRewarded)
                OnAdLoadingStateChanged?.Invoke(AdType.Rewarded, true);
            MaxSdk.LoadRewardedAd(_rewardedId);
        }

        void ScheduleRewardedRetry()
        {
            int attempt = Math.Min(_rewardedRetryAttempt, MaxBackoffShift);
            float delay = 1 << attempt;
            _rewardedRetryAttempt++;
            int gen = ++_rewardedRetryGen;
            PaletteLog.Verbose($"[Palette:MAX] Rewarded load retry in {delay}s (attempt {_rewardedRetryAttempt})");

            if (MaxAdapter.ScheduleDelegate == null) { LoadRewarded(); return; }

            MaxAdapter.ScheduleDelegate(delay, () =>
            {
                if (gen != _rewardedRetryGen) return;
                if (_rewardedReady) return;
                LoadRewarded();
            });
        }

        public void ShowRewardedAd(string placement, Action onComplete, Action onFailed)
        {
            TrackAdShowRequested("rewarded", placement);

            if (!_init)
            {
                TrackAdShowFailed("rewarded", "not_initialized", network: null, errorInfo: null, placement);
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.DispatchDropped,
                    "rewarded_not_initialized", "Rewarded show requested before MAX initialized");
                onFailed?.Invoke();
                return;
            }

            if (!_rewardedReady || !MaxSdk.IsRewardedAdReady(_rewardedId))
            {
                _userWaitingForRewarded = true;
                LoadRewarded();
                PaletteLog.Warning("[Palette:MAX] Rewarded ad not ready");
                TrackAdShowFailed("rewarded", "not_ready", network: null, errorInfo: null, placement);
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.Warning,
                    "rewarded_not_ready", "Rewarded ad not ready");
                onFailed?.Invoke();
                return;
            }

            _onRewardComplete = onComplete;
            _onRewardFailed = onFailed;
            _rewardedPlacement = placement;
            AcquireScreenWake();
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.DispatchAccepted,
                "rewarded_show", "Rewarded show accepted");
            MaxSdk.ShowRewardedAd(_rewardedId, placement);
        }

        #endregion

        #region Interstitial

        void InitInterstitial()
        {
            if (string.IsNullOrEmpty(_interstitialId)) return;

            MaxSdkCallbacks.Interstitial.OnAdLoadedEvent += OnInterstitialAdLoaded;
            MaxSdkCallbacks.Interstitial.OnAdLoadFailedEvent += OnInterstitialAdLoadFailed;
            MaxSdkCallbacks.Interstitial.OnAdHiddenEvent += OnInterstitialAdHidden;
            MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent += OnInterstitialAdDisplayFailed;
            MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent += OnInterstitialAdRevenuePaid;

            LoadInterstitial();
        }

        void OnInterstitialAdLoaded(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            _interstitialReady = true;
            _interstitialLoadFailed = false;
            _lastInterstitialLoadIssue = "Loaded";
            _interstitialRetryAttempt = 0;
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.Ready,
                "interstitial_loaded", "Interstitial ad loaded");
            if (!_interstitialLoadLogged)
            {
                _interstitialLoadLogged = true;
                PaletteLog.Vital("[Palette:MAX] Interstitial ad loaded");
            }
            else
            {
                PaletteLog.Verbose("[Palette:MAX] Interstitial ad loaded");
            }
            if (_userWaitingForInterstitial)
            {
                _userWaitingForInterstitial = false;
                OnAdLoadingStateChanged?.Invoke(AdType.Interstitial, false);
            }
        }

        void OnInterstitialAdLoadFailed(string adUnitId, MaxSdkBase.ErrorInfo errorInfo)
        {
            _interstitialReady = false;
            _interstitialLoadFailed = true;
            _lastInterstitialLoadIssue = $"Load failed: code={(int)errorInfo.Code}, mediatedCode={errorInfo.MediatedNetworkErrorCode}";
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.Warning,
                "interstitial_load_failed", _lastInterstitialLoadIssue);
            PaletteLog.WarningOnce($"max.interstitial.load_failed.{(int)errorInfo.Code}.{errorInfo.MediatedNetworkErrorCode}",
                $"[Palette:MAX] Interstitial ad load failed; retrying with backoff. code={(int)errorInfo.Code}, mediatedCode={errorInfo.MediatedNetworkErrorCode}. Rebuild with verbose logging to inspect SDK details.");
            PaletteLog.Verbose($"[Palette:MAX] Interstitial ad load failed detail: {errorInfo.Message}");
            if (_userWaitingForInterstitial)
            {
                _userWaitingForInterstitial = false;
                OnAdLoadingStateChanged?.Invoke(AdType.Interstitial, false);
            }
            ScheduleInterstitialRetry();
        }

        void OnInterstitialAdHidden(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            ReleaseScreenWake();
            _interstitialReady = false;
            _interstitialPlacement = null;

            if (_userWaitingForInterstitial)
            {
                _userWaitingForInterstitial = false;
                OnAdLoadingStateChanged?.Invoke(AdType.Interstitial, false);
            }

            Action cb = _onInterstitialComplete;
            _onInterstitialComplete = null;
            _onInterstitialFailed = null;
            cb?.Invoke();
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.Ready,
                "interstitial_completed", "Interstitial ad completed");
            PaletteLog.Vital("[Palette:MAX] Interstitial ad completed");
            LoadInterstitial();
        }

        void OnInterstitialAdDisplayFailed(string adUnitId, MaxSdkBase.ErrorInfo errorInfo, MaxSdkBase.AdInfo adInfo)
        {
            ReleaseScreenWake();
            _interstitialReady = false;

            if (_userWaitingForInterstitial)
            {
                _userWaitingForInterstitial = false;
                OnAdLoadingStateChanged?.Invoke(AdType.Interstitial, false);
            }

            TrackAdShowFailed("interstitial", "display_error", adInfo?.NetworkName, errorInfo, ShownPlacement(adInfo, _interstitialPlacement));
            _interstitialPlacement = null;
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.Warning,
                "interstitial_display_failed", "Interstitial ad display failed");
            PaletteLog.Warning($"[Palette:MAX] Interstitial ad display failed. code={(int)errorInfo.Code}, mediatedCode={errorInfo.MediatedNetworkErrorCode}. Rebuild with verbose logging to inspect SDK details.");
            PaletteLog.Verbose($"[Palette:MAX] Interstitial ad display failed detail: {errorInfo.Message}");

            Action cb = _onInterstitialFailed;
            _onInterstitialComplete = null;
            _onInterstitialFailed = null;
            cb?.Invoke();
            LoadInterstitial();
        }

        void OnInterstitialAdRevenuePaid(string adUnitId, MaxSdkBase.AdInfo adInfo)
        {
            TrackAdRevenue(adInfo, "interstitial");
        }

        void LoadInterstitial()
        {
            _interstitialLoadStarted = true;
            if (_lastInterstitialLoadIssue == "Not requested")
                _lastInterstitialLoadIssue = "Requested";

            if (_userWaitingForInterstitial)
                OnAdLoadingStateChanged?.Invoke(AdType.Interstitial, true);
            MaxSdk.LoadInterstitial(_interstitialId);
        }

        void ScheduleInterstitialRetry()
        {
            int attempt = Math.Min(_interstitialRetryAttempt, MaxBackoffShift);
            float delay = 1 << attempt;
            _interstitialRetryAttempt++;
            int gen = ++_interstitialRetryGen;
            PaletteLog.Verbose($"[Palette:MAX] Interstitial load retry in {delay}s (attempt {_interstitialRetryAttempt})");

            if (MaxAdapter.ScheduleDelegate == null) { LoadInterstitial(); return; }

            MaxAdapter.ScheduleDelegate(delay, () =>
            {
                if (gen != _interstitialRetryGen) return;
                if (_interstitialReady) return;
                LoadInterstitial();
            });
        }

        public void ShowInterstitialAd(string placement, Action onComplete, Action onFailed)
        {
            TrackAdShowRequested("interstitial", placement);

            if (!_init || !_interstitialReady || !MaxSdk.IsInterstitialReady(_interstitialId))
            {
                _userWaitingForInterstitial = true;
                LoadInterstitial();
                PaletteLog.Warning(_init ? "[Palette:MAX] Interstitial ad not ready" : "[Palette:MAX] Interstitial ad requested before MAX initialized");
                TrackAdShowFailed("interstitial", !_init ? "not_initialized" : "not_ready", network: null, errorInfo: null, placement);
                AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max,
                    !_init ? AdapterDiagnosticStatus.DispatchDropped : AdapterDiagnosticStatus.Warning,
                    !_init ? "interstitial_not_initialized" : "interstitial_not_ready",
                    !_init ? "Interstitial show requested before MAX initialized" : "Interstitial ad not ready");
                onFailed?.Invoke();
                return;
            }

            _onInterstitialComplete = onComplete;
            _onInterstitialFailed = onFailed;
            _interstitialPlacement = placement;
            AcquireScreenWake();
            AdapterDiagnostics.Record(AdapterDiagnosticVendor.Max, AdapterDiagnosticStatus.DispatchAccepted,
                "interstitial_show", "Interstitial show accepted");
            MaxSdk.ShowInterstitial(_interstitialId, placement);
        }

        #endregion

        #region Ad Show Telemetry

        static void TrackAdShowRequested(string adFormat, string placement)
        {
            var parameters = new Dictionary<string, object>
            {
                { "ad_format", adFormat },
            };
            if (!string.IsNullOrEmpty(placement))
                parameters["placement"] = placement;
            FirebaseAdapter.TrackEvent("ad_show_requested", parameters);
        }

        static void TrackAdShowFailed(string adFormat, string reason, string network, MaxSdkBase.ErrorInfo errorInfo, string placement)
        {
            var parameters = new Dictionary<string, object>
            {
                { "ad_format", adFormat },
                { "reason", reason },
            };
            if (!string.IsNullOrEmpty(placement))
                parameters["placement"] = placement;
            if (!string.IsNullOrEmpty(network))
                parameters["network"] = network;
            if (errorInfo != null)
            {
                parameters["error_code"] = (int)errorInfo.Code;
                parameters["mediated_error_code"] = errorInfo.MediatedNetworkErrorCode;
            }
            FirebaseAdapter.TrackEvent("ad_show_failed", parameters);
        }

        static string ShownPlacement(MaxSdkBase.AdInfo adInfo, string requested)
            => string.IsNullOrEmpty(adInfo?.Placement) ? requested : adInfo.Placement;

        #endregion

        #region Ad Revenue

        static void TrackAdRevenue(MaxSdkBase.AdInfo adInfo, string adFormat)
        {
            MaxAdapter.RecordAdRevenue(new MaxAdRevenueInfo(adInfo.NetworkName, adInfo.Revenue, "USD", adFormat,
                adInfo.RevenuePrecision, adInfo.AdUnitIdentifier, adInfo.Placement));
        }

        #endregion
    }
}
