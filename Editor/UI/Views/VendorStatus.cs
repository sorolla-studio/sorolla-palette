using System;
using System.Collections.Generic;
using Sorolla.Palette.Editor.Greenlight;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sorolla.Palette.Editor.UI
{
    sealed class VendorStatus
    {
        internal enum Phase
        {
            Installing,
            NotInstalled,
            Disabled,
            Fail,
            Warn,
            Pass,
        }

        internal Phase State;
        internal string Text;
        internal bool Optional;
        internal string ActionLabel;
        internal Action Action;
        internal bool ActionEnabled = true;
    }

    sealed class VendorStatusProbe
    {
        readonly SorollaConfig _config;
        readonly HashSet<string> _installingPackages;
        readonly ConfigInputsView _inputs;
        readonly Action<VisualElement> _focusField;
        readonly Action _revalidate;

        internal VendorStatusProbe(SorollaConfig config, HashSet<string> installingPackages,
            ConfigInputsView inputs, Action<VisualElement> focusField, Action revalidate)
        {
            _config = config;
            _installingPackages = installingPackages;
            _inputs = inputs;
            _focusField = focusField;
            _revalidate = revalidate;
        }

        internal VendorStatus For(ReadinessGroup id) => id switch
        {
            ReadinessGroup.GameAnalytics => GameAnalytics(),
            ReadinessGroup.Facebook => Generic(
                SdkRegistry.All[SdkId.Facebook], SdkConfigDetector.GetFacebookStatus(), "Set App ID",
                SdkConfigDetector.OpenFacebookSettings, isRequired: true),
            ReadinessGroup.Firebase => Firebase(),
            ReadinessGroup.AppLovinMax => Max(),
            ReadinessGroup.Adjust => Generic(
                SdkRegistry.All[SdkId.Adjust], SdkConfigDetector.GetAdjustStatus(_config), "Enter app token below",
                () => _focusField(_inputs.AdjustAppTokenField), isRequired: !SorollaSettings.IsPrototype),
            _ => null,
        };

        VendorStatus Generic(SdkInfo sdk, SdkConfigDetector.ConfigStatus configStatus, string configHint,
            Action openSettings, bool isRequired)
        {
            if (_installingPackages.Contains(sdk.PackageId))
                return Installing();

            if (!SdkDetector.IsInstalled(sdk))
                return NotInstalled(sdk, isRequired);

            if (configStatus == SdkConfigDetector.ConfigStatus.Configured)
                return new VendorStatus
                {
                    State = VendorStatus.Phase.Pass,
                    Text = "Configured",
                    Optional = !isRequired,
                    ActionLabel = openSettings != null ? "Edit" : null,
                    Action = openSettings,
                };

            return new VendorStatus
            {
                State = VendorStatus.Phase.Warn,
                Text = configHint,
                Optional = !isRequired,
                ActionLabel = openSettings != null ? "Configure" : null,
                Action = openSettings,
            };
        }

        VendorStatus GameAnalytics()
        {
            SdkInfo sdk = SdkRegistry.All[SdkId.GameAnalytics];
            if (_installingPackages.Contains(sdk.PackageId))
                return Installing();
            if (!SdkDetector.IsInstalled(sdk))
                return new VendorStatus { State = VendorStatus.Phase.Fail };

            return new VendorStatus
            {
                State = VendorStatus.Phase.Pass,
                Text = SdkConfigDetector.GetGameAnalyticsPlatformDetail(),
                ActionLabel = "Edit",
                Action = SdkConfigDetector.OpenGameAnalyticsSettings,
            };
        }

        VendorStatus Max()
        {
            SdkInfo sdk = SdkRegistry.All[SdkId.AppLovinMAX];
            if (_installingPackages.Contains(sdk.PackageId))
                return Installing();
            if (!SdkDetector.IsInstalled(sdk))
                return NotInstalled(sdk, isRequired: !SorollaSettings.IsPrototype);

            if (MaxSettingsSanitizer.IsSdkKeyConfigured())
                return new VendorStatus { State = VendorStatus.Phase.Pass, Text = "Auto-synced" };

            return new VendorStatus
            {
                State = VendorStatus.Phase.Fail, Text = "Auto-sync failed",
                ActionLabel = "Refresh", Action = _revalidate,
            };
        }

        VendorStatus Firebase()
        {
            bool isInstalling = _installingPackages.Contains("com.google.firebase.app") ||
                                _installingPackages.Contains("com.google.firebase.analytics") ||
                                _installingPackages.Contains("com.google.firebase.crashlytics") ||
                                _installingPackages.Contains("com.google.firebase.remote-config");
            bool suiteInstalled = SdkDetector.IsInstalled(SdkId.FirebaseApp) &&
                                  SdkDetector.IsInstalled(SdkId.FirebaseAnalytics) &&
                                  SdkDetector.IsInstalled(SdkId.FirebaseCrashlytics) &&
                                  SdkDetector.IsInstalled(SdkId.FirebaseRemoteConfig);
            return ResolveFirebaseStatus(isInstalling, suiteInstalled);
        }

        internal static VendorStatus ResolveFirebaseStatus(bool isInstalling, bool suiteInstalled)
        {
            if (isInstalling)
                return Installing();
            if (!suiteInstalled)
                return new VendorStatus { State = VendorStatus.Phase.Fail, Text = "Auto-installs on Refresh" };
            return new VendorStatus
            {
                State = VendorStatus.Phase.Pass,
                ActionLabel = "Console",
                Action = () => Application.OpenURL("https://console.firebase.google.com/"),
            };
        }

        static VendorStatus Installing() =>
            new VendorStatus { State = VendorStatus.Phase.Installing, Text = "Installing..." };

        VendorStatus NotInstalled(SdkInfo sdk, bool isRequired)
        {
            bool isAutoInstalled = sdk.IsRequiredFor(SorollaSettings.IsPrototype);
            var state = new VendorStatus
            {
                State = isRequired ? VendorStatus.Phase.Fail : VendorStatus.Phase.NotInstalled,
                Text = isAutoInstalled ? "Auto-installs on mode switch" : null,
                Optional = !isRequired,
            };
            if (!isAutoInstalled)
            {
                state.ActionLabel = "Install";
                state.Action = () => SdkInstaller.Install(sdk.Id);
                state.ActionEnabled = !EditorApplication.isPlaying;
            }
            return state;
        }
    }
}
