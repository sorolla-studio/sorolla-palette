using System;

namespace Sorolla.Palette.Health
{
    internal enum CapabilityRule
    {
        Core,
        FullRequired,
        FullOnly,
        Optional,
    }

    internal readonly struct CapabilityState
    {
        public readonly bool Required;
        public readonly bool Included;
        public readonly bool Applicable;

        internal CapabilityState(bool required, bool included, bool applicable)
        {
            Required = required;
            Included = included;
            Applicable = applicable;
        }
    }

    internal static class CapabilityPolicy
    {
        internal static CapabilityRule RuleFor(SdkModule module)
        {
            switch (module)
            {
                case SdkModule.GameAnalytics:
                case SdkModule.Facebook:
                case SdkModule.FirebaseApp:
                case SdkModule.FirebaseAnalytics:
                case SdkModule.FirebaseCrashlytics:
                case SdkModule.FirebaseRemoteConfig:
                case SdkModule.Firebase:
                    return CapabilityRule.Core;
                case SdkModule.AppLovinMax:
                    return CapabilityRule.FullRequired;
                case SdkModule.Adjust:
                    return CapabilityRule.FullOnly;
                case SdkModule.UnityIap:
                    return CapabilityRule.Optional;
                default:
                    throw new ArgumentOutOfRangeException(nameof(module), module,
                        "No capability rule declared for this module.");
            }
        }

        internal static CapabilityState Resolve(EvalMode mode, SdkModule installedModules, SdkModule module) =>
            Resolve(mode, installedModules, module, RuleFor(module));

        internal static CapabilityState Resolve(
            EvalMode mode, SdkModule installedModules, SdkModule module, CapabilityRule rule)
        {
            bool installed = (installedModules & module) == module;
            bool required = rule == CapabilityRule.Core ||
                            (mode == EvalMode.Full &&
                             (rule == CapabilityRule.FullRequired || rule == CapabilityRule.FullOnly));
            bool allowed = rule != CapabilityRule.FullOnly || mode == EvalMode.Full;
            return new CapabilityState(required, installed, allowed && installed);
        }

    }
}
