using System.Collections.Generic;
using System.Text.RegularExpressions;
using Sorolla.Palette.Editor.Greenlight;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace Sorolla.Palette.Editor.UI
{
    sealed class ConfigInputsView
    {
        static readonly Regex MaxAdUnitFormat = new Regex("^[0-9a-f]{16}$");

        readonly SorollaConfig _config;

        internal ConfigInputsView(SorollaConfig config, SerializedObject serializedConfig)
        {
            _config = config;
            SerializedConfig = serializedConfig;
        }

        internal SerializedObject SerializedConfig { get; }

        internal VisualElement AdjustAppTokenField { get; private set; }

        internal List<VisualElement> BuildFor(ReadinessGroup group)
        {
            var inputs = new List<VisualElement>();

            if (_config == null || SerializedConfig == null)
            {
                if (group == ReadinessGroup.BuildAndProject)
                    inputs.Add(new HelpBox(
                        "Assets/Resources/SorollaConfig.asset could not be created. The SDK reads that exact " +
                        "path at runtime - check that Assets/Resources is writable and nothing else occupies it.",
                        HelpBoxMessageType.Error));
                return inputs;
            }

            switch (group)
            {
                case ReadinessGroup.AppLovinMax:
                    if (SdkDetector.IsInstalled(SdkId.AppLovinMAX))
                    {
                        inputs.Add(AdUnitFoldout("Rewarded", "rewardedAdUnit"));
                        inputs.Add(AdUnitFoldout("Interstitial", "interstitialAdUnit"));
                        inputs.Add(AdUnitFoldout("Banner (optional)", "bannerAdUnit"));
                    }
                    break;

                case ReadinessGroup.Adjust:
                    if (!SorollaSettings.IsPrototype && SdkDetector.IsInstalled(SdkId.Adjust))
                    {
                        AdjustAppTokenField = ValidatedField.CreateBound(
                            SerializedConfig.FindProperty("adjustAppToken"), "App Token",
                            value => !string.IsNullOrEmpty(value) && value.Length > 5
                                ? (ValidatedField.State.Valid, (string)null)
                                : (ValidatedField.State.Invalid, "Required in Full mode - request from Sorolla ops"));
                        inputs.Add(AdjustAppTokenField);
                        inputs.Add(OptionalField("adjustPurchaseEventToken", "Purchase Event Token"));
                    }
                    else
                    {
                        AdjustAppTokenField = null;
                    }
                    break;

                case ReadinessGroup.BuildAndProject:
                    inputs.Add(new Toggle("Verbose Logging")
                    {
                        bindingPath = "verboseLogging",
                        tooltip = "Enable verbose debug output for all vendor SDKs. Forced OFF in release builds.",
                    });
                    break;
            }

            return inputs;
        }

        internal static VisualElement SandboxModeToggle()
        {
            var toggle = new Toggle("Sandbox Mode")
            {
                bindingPath = "adjustSandboxMode",
                tooltip = "Send Adjust events to the sandbox environment. Use once to verify events arrive, " +
                          "then turn it off: sandbox events are excluded from Adjust's live dashboards and attribution.",
            };
            toggle.AddToClassList("sorolla-check-row-action");
            return toggle;
        }

        VisualElement OptionalField(string propertyName, string label) =>
            ValidatedField.CreateBound(SerializedConfig.FindProperty(propertyName), label, value =>
                string.IsNullOrEmpty(value)
                    ? (ValidatedField.State.None, (string)null)
                    : (ValidatedField.State.Valid, (string)null));

        VisualElement AdUnitFoldout(string label, string propertyPath)
        {
            var foldout = new Foldout { text = label, value = true };
            foldout.Add(AdUnitField("Android", propertyPath + ".android"));
            foldout.Add(AdUnitField("iOS", propertyPath + ".ios"));
            return foldout;
        }

        VisualElement AdUnitField(string label, string propertyPath) =>
            ValidatedField.CreateBound(SerializedConfig.FindProperty(propertyPath), label, value =>
            {
                if (string.IsNullOrEmpty(value))
                    return (ValidatedField.State.None, (string)null);
                return MaxAdUnitFormat.IsMatch(value)
                    ? (ValidatedField.State.Valid, (string)null)
                    : (ValidatedField.State.Required, "Doesn't look like a MAX ad unit ID");
            });
    }
}
