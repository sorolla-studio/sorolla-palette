using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sorolla.Palette
{
    internal static class QaActionRegistry
    {
        internal const string ShowRewarded = "show_rewarded";
        internal const string ShowInterstitial = "show_interstitial";
        internal const string OpenPrivacyOptions = "open_privacy_options";
        internal const string ResetConsent = "reset_consent";
        internal const string RefreshConsent = "refresh_consent";
        internal const string TrackTestEvent = "track_test_event";
        internal const string LevelStart = "level_start";
        internal const string LevelComplete = "level_complete";
        internal const string EconomyEarn = "economy_earn";
        internal const string EconomySpend = "economy_spend";

        enum QaAdPlacement { QaRewarded, QaInterstitial }

        readonly struct Registration
        {
            public readonly string Name;
            public readonly Action<IDictionary<string, object>> Invoke;

            public Registration(string name, Action<IDictionary<string, object>> invoke)
            {
                Name = name;
                Invoke = invoke;
            }
        }

        static readonly Registration[] s_actions = BuildRegistrations();

        static readonly string[] s_actionNames = BuildActionNames();

        internal static IReadOnlyList<string> ActionNames => s_actionNames;

        internal static bool TryInvoke(string name, IDictionary<string, object> args, out string detail)
        {
            if (!string.IsNullOrEmpty(name))
            {
                for (int i = 0; i < s_actions.Length; i++)
                {
                    Registration registration = s_actions[i];
                    if (registration.Name != name) continue;

                    registration.Invoke(args);
                    detail = null;
                    return true;
                }
            }

            detail = "unknown_action";
            return false;
        }

        static string[] BuildActionNames()
        {
            var names = new string[s_actions.Length];
            for (int i = 0; i < s_actions.Length; i++)
                names[i] = s_actions[i].Name;
            return names;
        }

        static Registration[] BuildRegistrations()
        {
            var actions = new List<Registration>(10);
            if (SorollaRuntimeCapabilities.MaxCompiled)
            {
                actions.Add(new Registration(ShowRewarded, _ => DoShowRewarded()));
                actions.Add(new Registration(ShowInterstitial, _ => DoShowInterstitial()));
                actions.Add(new Registration(OpenPrivacyOptions, _ => DoOpenPrivacyOptions()));
                actions.Add(new Registration(ResetConsent, _ => DoResetConsent()));
                actions.Add(new Registration(RefreshConsent, _ => DoRefreshConsent()));
            }

            actions.Add(new Registration(TrackTestEvent, _ => DoTrackTestEvent()));
            actions.Add(new Registration(LevelStart, _ => DoLevelStart()));
            actions.Add(new Registration(LevelComplete, _ => DoLevelComplete()));
            actions.Add(new Registration(EconomyEarn, _ => DoEconomyEarn()));
            actions.Add(new Registration(EconomySpend, _ => DoEconomySpend()));
            return actions.ToArray();
        }

        static void DoShowRewarded()
        {
            Palette.ShowRewardedAd(QaAdPlacement.QaRewarded,
                () => SorollaDiagnostics.RecordEventDispatch("vitals", "test_rewarded_complete"),
                () => SorollaDiagnostics.RecordEventDispatch("vitals", "test_rewarded_failed"));
        }

        static void DoShowInterstitial()
        {
            Palette.ShowInterstitialAd(QaAdPlacement.QaInterstitial,
                () => SorollaDiagnostics.RecordEventDispatch("vitals", "test_interstitial_complete"),
                () => SorollaDiagnostics.RecordEventDispatch("vitals", "test_interstitial_failed"));
        }

        static void DoOpenPrivacyOptions()
        {
            Palette.ShowPrivacyOptions(() =>
            {
                SorollaDiagnostics.RecordEventDispatch("vitals", "privacy_options_closed");
                SorollaDiagnostics.RefreshIdentifiers();
            });
        }

        static void DoResetConsent()
        {
            SorollaDiagnostics.RecordEventDispatch("vitals", "consent_reset_requested");
            Palette.ShowPrivacyOptions(() =>
            {
                SorollaDiagnostics.RecordEventDispatch("vitals", "consent_reset_closed");
                SorollaDiagnostics.RefreshIdentifiers();
            });
        }

        static void DoRefreshConsent()
        {
            Palette.RefreshConsentStatus();
            SorollaDiagnostics.RecordEventDispatch("vitals", "consent_refreshed", new Dictionary<string, object>
            {
                { "status", Palette.ConsentStatus.ToString() },
            });
            SorollaDiagnostics.RefreshIdentifiers();
        }

        static void DoTrackTestEvent()
        {
            RunTestAction(() => Palette.TrackEvent("sorolla_vitals_test", new Dictionary<string, object>
            {
                { SorollaDiagnostics.QaTestEventParam, true },
                { "build_type", Debug.isDebugBuild ? "development" : "release" },
                { "platform", Application.platform.ToString() },
                { "uptime_sec", Mathf.RoundToInt(Time.realtimeSinceStartup) },
            }));
        }

        static void DoLevelStart()
        {
            RunTestAction(() => Palette.Level.Start(1, world: 1, new Dictionary<string, object>
            {
                { SorollaDiagnostics.QaTestEventParam, true },
                { "source", "sorolla_vitals" },
            }));
        }

        static void DoLevelComplete()
        {
            RunTestAction(() => Palette.Level.Complete(1, world: 1, score: 123, new Dictionary<string, object>
            {
                { SorollaDiagnostics.QaTestEventParam, true },
                { "source", "sorolla_vitals" },
            }));
        }

        static void DoEconomyEarn()
        {
            RunTestAction(() => Palette.Economy.Earn(CurrencyId.Coins, 25, EconomySource.AdReward, "sorolla_vitals_reward",
                new Dictionary<string, object> { { SorollaDiagnostics.QaTestEventParam, true } }));
        }

        static void DoEconomySpend()
        {
            RunTestAction(() => Palette.Economy.Spend(CurrencyId.Coins, 10, EconomySink.Booster, "sorolla_vitals_booster",
                new Dictionary<string, object> { { SorollaDiagnostics.QaTestEventParam, true } }));
        }

        static void RunTestAction(Action action)
        {
            SorollaDiagnostics.BeginTestAction();
            try
            {
                action();
            }
            finally
            {
                SorollaDiagnostics.EndTestAction();
            }
        }
    }
}
