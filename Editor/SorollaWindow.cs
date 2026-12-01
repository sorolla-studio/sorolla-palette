using System.Collections.Generic;
using System.Linq;
using Sorolla.Palette.Editor.Greenlight;
using Sorolla.Palette.Editor.UI;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sorolla.Palette.Editor
{
    public class SorollaWindow : EditorWindow
    {
        static string s_version;
        static string Version => s_version ??= UnityEditor.PackageManager.PackageInfo
            .FindForAssembly(typeof(SorollaWindow).Assembly)?.version ?? "?.?.?";

        readonly List<string> _autoFixLog = new List<string>();
        readonly HashSet<string> _installingPackages = new HashSet<string>();
        SorollaConfig _config;
        SerializedObject _serializedConfig;
        ConfigInputsView _configInputs;
        ReadinessSectionView _readinessSection;
        VisualElement _heroContainer;
        ScrollView _scrollView;
        List<BuildValidator.ValidationResult> _validationResults = new List<BuildValidator.ValidationResult>();
        bool _revalidationQueued;
        int _validatorInputFingerprint;
        double _lastInputPoll;
        const double InputPollSeconds = 1.0;

        [MenuItem("Tools/Sorolla Palette SDK")]
        public static void ShowWindow()
        {
            SorollaWindow existing = Resources.FindObjectsOfTypeAll<SorollaWindow>().FirstOrDefault();
            if (existing != null)
            {
                existing.Focus();
                return;
            }

            var window = CreateInstance<SorollaWindow>();
            window.titleContent = new GUIContent("Sorolla Palette SDK");
            window.minSize = new Vector2(420, 380);
            window.position = new Rect(100, 100, 560, 800);
            window.ShowUtility();
        }

        [InitializeOnLoadMethod]
        static void AutoOpenOnLoad() => EditorApplication.delayCall += () =>
        {
            if (SorollaSettings.HasRuntimeConfig)
                return;

            if (!SorollaSettings.IsConfigured && !Application.isPlaying)
            {
                SorollaSettings.SetPrototypeMode();
                ShowWindow();
            }
        };

        void OnEnable()
        {
            LoadOrCreateConfig();
            _validatorInputFingerprint = ValidatorInputs.Fingerprint();
            RunBuildValidation();
            Events.registeringPackages += OnPackagesRegistering;
            Events.registeredPackages += OnPackagesRegistered;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.update += PollValidatorInputs;
            FacebookPlatformValidator.OnProbeSettled += RunBuildValidation;
            GameAnalyticsCredentialValidator.OnProbeSettled += RunBuildValidation;
        }

        void OnDisable()
        {
            Events.registeringPackages -= OnPackagesRegistering;
            Events.registeredPackages -= OnPackagesRegistered;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.update -= PollValidatorInputs;
            FacebookPlatformValidator.OnProbeSettled -= RunBuildValidation;
            GameAnalyticsCredentialValidator.OnProbeSettled -= RunBuildValidation;
        }

        void PollValidatorInputs()
        {
            if (EditorApplication.timeSinceStartup - _lastInputPoll < InputPollSeconds) return;
            _lastInputPoll = EditorApplication.timeSinceStartup;

            int fingerprint = ValidatorInputs.Fingerprint();
            if (fingerprint == _validatorInputFingerprint) return;

            _validatorInputFingerprint = fingerprint;
            RefreshHeroHeaderUI();
            ScheduleRevalidation();
        }

        void CreateGUI()
        {
            const float ContentPadding = 12f;

            _heroContainer = Padded(new VisualElement(), ContentPadding);
            rootVisualElement.Add(_heroContainer);
            RefreshHeroHeaderUI();

            VisualElement headerActionsHost = Padded(new VisualElement(), ContentPadding);
            rootVisualElement.Add(headerActionsHost);

            _scrollView = new ScrollView(ScrollViewMode.Vertical);
            _scrollView.style.flexGrow = 1;
            _scrollView.contentContainer.style.paddingLeft = ContentPadding;
            _scrollView.contentContainer.style.paddingRight = ContentPadding;
            rootVisualElement.Add(_scrollView);

            _scrollView.Add(new IMGUIContainer(DrawPlayModeWarning));

            VisualElement readinessContainer = SorollaTheme.CreateSectionContainer();
            readinessContainer.style.marginTop = 10;
            _scrollView.Add(readinessContainer);

            _configInputs = new ConfigInputsView(_config, _serializedConfig);
            var vendorStatus = new VendorStatusProbe(_config, _installingPackages, _configInputs,
                FocusConfigField, RunBuildValidation);
            _readinessSection = new ReadinessSectionView(readinessContainer, headerActionsHost,
                _configInputs, vendorStatus,
                onRefresh: RunBuildValidation, onModeSwitch: RequestModeSwitch);
            RefreshReadinessUI();

            VisualElement quickstartContainer = SorollaTheme.CreateSectionContainer();
            quickstartContainer.style.marginBottom = 10;
            quickstartContainer.Add(QuickStartSection.Create());
            _scrollView.Add(quickstartContainer);

            VisualElement footerContainer = SorollaTheme.CreateSectionContainer();
            footerContainer.Add(FooterLinks.Create());
            _scrollView.Add(footerContainer);

            WatchConfigForRevalidation();
        }

        static VisualElement Padded(VisualElement element, float padding)
        {
            element.style.paddingLeft = padding;
            element.style.paddingRight = padding;
            element.style.paddingBottom = padding;
            return element;
        }

        void DrawPlayModeWarning()
        {
            if (!EditorApplication.isPlaying)
                return;

            EditorGUILayout.HelpBox(
                "⚠️ Exit Play Mode to install or switch SDK modes. Package Manager does not resolve packages during Play Mode.",
                MessageType.Warning);
            EditorGUILayout.Space(5);
        }

        void RefreshHeroHeaderUI()
        {
            if (_heroContainer == null) return;
            _heroContainer.Clear();

            VisualElement container = SorollaTheme.CreateSectionContainer();
            container.Add(HeroHeader.Create("Palette SDK", $"v{Version} - Plug & Play Publisher Stack",
                modeIsFull: !SorollaSettings.IsPrototype, onSwitchRequested: RequestModeSwitch,
                disabled: EditorApplication.isPlaying));
            _heroContainer.Add(container);
        }

        void RefreshReadinessUI() =>
            _readinessSection?.Refresh(GreenlightEvaluator.Evaluate(_validationResults), _autoFixLog);

        void RequestModeSwitch()
        {
            if (EditorApplication.isPlaying) return;

            SorollaMode otherMode = SorollaSettings.IsPrototype ? SorollaMode.Full : SorollaMode.Prototype;
            if (EditorUtility.DisplayDialog($"Switch to {otherMode} Mode?",
                    "This will install/uninstall SDKs as needed.", "Switch", "Cancel"))
            {
                SorollaSettings.SetMode(otherMode);
                RefreshHeroHeaderUI();
                EditorApplication.delayCall += RunBuildValidation;
            }
        }

        void FocusConfigField(VisualElement field)
        {
            if (field == null || _scrollView == null) return;
            _scrollView.ScrollTo(field);
            field.Focus();
        }

        void LoadOrCreateConfig()
        {
            _config = SorollaSettings.GetOrCreateRuntimeConfig();
            if (_config != null)
                _serializedConfig = new SerializedObject(_config);
        }

        void WatchConfigForRevalidation()
        {
            if (_serializedConfig == null) return;
            rootVisualElement.TrackSerializedObjectValue(_serializedConfig, _ => ScheduleRevalidation());
        }

        void ScheduleRevalidation()
        {
            if (_revalidationQueued) return;
            _revalidationQueued = true;
            EditorApplication.delayCall += () =>
            {
                _revalidationQueued = false;
                RunBuildValidation();
            };
        }

        void RunBuildValidation()
        {
            if (this == null) return;

            _autoFixLog.Clear();

            _autoFixLog.AddRange(BuildValidator.ResolveRequiredPackages());
            _autoFixLog.AddRange(BuildValidator.RunSafeAutoFixes());

            _validationResults = BuildValidator.RunAllChecks();
            Repaint();
            RefreshReadinessUI();
        }

        void OnPackagesRegistering(PackageRegistrationEventArgs args)
        {
            foreach (UnityEditor.PackageManager.PackageInfo package in args.added)
                _installingPackages.Add(package.name);
            Repaint();
            RefreshReadinessUI();
        }

        void OnPackagesRegistered(PackageRegistrationEventArgs args)
        {
            foreach (UnityEditor.PackageManager.PackageInfo package in args.added)
                _installingPackages.Remove(package.name);

            EditorApplication.delayCall += RunBuildValidation;
            Repaint();
            RefreshReadinessUI();
        }

        void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            RefreshReadinessUI();
            RefreshHeroHeaderUI();
        }
    }
}
