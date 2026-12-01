# Troubleshooting

Common issues and solutions for Sorolla SDK integration.

---

## Quick Fixes

| Issue | Solution | Details |
|-------|----------|---------|
| SDK not initializing | Check `Assets/Resources/SorollaConfig.asset` exists | [→](#sdk-initialization) |
| Events not appearing | Verify SDK keys, wait 5-10 min | [→](#analytics) |
| Ads not loading | Check SDK Key, Ad Unit IDs, and disable VPN/ad-blocking DNS | [→](#ads-applovin-max) |
| Adjust not connecting | Disable VPN/ad blockers/private DNS and retry | [→](#android-vpn--dns-blocking) |
| Remote config returns defaults | Ensure values are **published** in console | [→](#remote-config) |
| Firebase errors | Verify config files match bundle ID | [→](#firebase-issues) |
| Build failing | Check the **Launch Readiness** verdict in `Tools > Sorolla Palette SDK` | [→](#launch-readiness) |
| Runtime crash on Android | Open `Tools > Sorolla Palette SDK`, check the Launch Readiness verdict | [→](#android-specific-issues) |
| iOS provisioning errors | Open Xcode, enable "Automatically manage signing" | [→](#ios-specific-issues) |
| TestFlight rejects `libFirebaseCpp*.a` (ITMS-90171) | Set the `.a` libs to "Do Not Embed" in Xcode | [→](known-issues.md) |

---

## Launch Readiness

Launch Readiness validates your SDK setup before building, from one catalog of 25 checks covering
vendor configuration, credentials, project settings and device evidence. It runs and auto-fixes on
every refresh and before every build. A failing or warning check surfaces as an actionable row, with
its fix, inside the group of the vendor it belongs to (or **Build & Project** for project-level
ones); a passing check is not shown, since there is nothing for you to act on.

**It judges one platform: the build target you have selected.** The header says which
("Judging the iOS build target."). Checks for the other platform are excluded from the verdict and
come back when you switch target in File > Build Settings, so a game shipping a single platform can
read HEALTHY. **Copy Report** exports every row including the excluded ones, each with the reason.

**Auto-fix**: The validator automatically fixes AndroidManifest issues when the window opens or before builds.

**Pre-build validation**: Failing checks are logged into the build log as LAUNCH BLOCKER warnings automatically via `IPreprocessBuildWithReport`. They never stop the build - early builds must be able to reach the stores before every vendor console entry can exist - but a build with launch-blocker warnings is not launch-ready. (Warnings, not errors: Unity fails a build that logs an error during it.)
Definite active-platform data loss is an error: missing/rejected GameAnalytics or Facebook
credentials/platform registration, missing Full-mode AppLovin MAX ad units, the Adjust app token,
and the active platform's Firebase config. An unreachable network probe remains incomplete.

### Rows disappeared after I switched build target

Expected. The report judges one platform, and the checks that vanished belong to the platform you are
no longer building. Switch back and they return, at full severity. The line under the Launch
Readiness title always names the platform being judged, and **Copy Report** lists the excluded rows
with the reason if you want to see them anyway.

This is also why a game shipping only one platform can read HEALTHY without configuring the other:
that is intended, not a gap.

---

## SDK Initialization

### "SorollaConfig not found"

**Cause**: Config asset missing from Resources folder.

**Fix**:
1. Open `Tools > Sorolla Palette SDK`
2. Click "Create Configuration Asset" if prompted
3. Verify `Assets/Resources/SorollaConfig.asset` exists

### SDK not auto-initializing

**Cause**: `SorollaBootstrapper` not creating.

**Fix**:
1. Check for compile errors in Console
2. Verify `Sorolla` namespace accessible
3. Ensure no other `[RuntimeInitializeOnLoadMethod]` conflicts

---

## Analytics

### Events not appearing in GameAnalytics

1. Verify Game Key and Secret Key are correct
2. Check Unity Editor console for errors
3. Events may take 5-10 minutes to appear in dashboard
4. Ensure GA account has Admin access

### Events not appearing in Firebase

1. Verify `google-services.json` (Android) or `GoogleService-Info.plist` (iOS) exists
2. Enable "Google Analytics" when creating Firebase project
3. Firebase events have ~24 hour delay in console

---

## Ads (AppLovin MAX)

### Ads not loading

1. Verify SDK Key in Configuration window
2. Check Ad Unit IDs (Rewarded, Interstitial)
3. Wait 30 seconds after init for first ad load
4. Check device has internet connection
5. Disable VPNs, ad blockers, threat protection, and custom/private DNS

### Android VPN / DNS blocking

If the device has a VPN, private DNS, or ad-blocking feature enabled, AppLovin MAX and Adjust can fail while normal web traffic still works.

Known signatures:
- MAX initializes and consent resolves, but ad load callbacks fail with `NetworkError`.
- Logcat includes `Unable to resolve host "ms.applvn.com"` for MAX ads.
- Adjust logs `Unable to resolve host "app.adjust.com"` or `app.adjust.io`.

Confirm from adb:

```bash
adb shell ping -c 1 google.com
adb shell ping -c 1 ms.applvn.com
adb shell ping -c 1 app.adjust.com
adb shell settings get global private_dns_mode
adb shell settings get global private_dns_specifier
```

If Google resolves but AppLovin or Adjust do not, fix the device network first. Disable the VPN/ad blocker/private DNS, relaunch the app, then retry ads and attribution.

### Low fill rate

1. Enable mediation networks in MAX dashboard
2. Add AdMob, Meta, Unity Ads for better fill
3. Test on real device (not editor/simulator)

### Ad revenue not tracking

1. Verify Adjust App Token (Full mode)
2. Check Adjust is initialized in Sorolla Vitals
3. Revenue reports may take 24 hours

---

## Remote Config

### Always returns default values

**Firebase:**
1. Verify parameters are **published** in Firebase Console
2. Check `Palette.RemoteConfigStatus` - `Defaults` means no fetch has ever succeeded on this device (the SDK fetches and retries automatically; look for `[Palette:RemoteConfig] Fetch failed` in the logs)
3. Check Firebase config files present
4. Dev builds warn once per key read that exists nowhere (typo / unpublished parameter) - watch for `Remote Config key '...' not found`

**GameAnalytics:**
1. Configure A/B tests in GA dashboard
2. Ensure user is in test group

### Fetch always fails

1. Check internet connection
2. Verify Firebase project setup
3. Check Console for initialization errors

---

## iOS-Specific Issues

Facebook 19 and Firebase 14, which Palette installs, need **Target minimum iOS Version** 15.0 or later (Player Settings > Other Settings).

### CocoaPods/Ruby Errors

**Error**: `gem install activesupport` fails, `ruby/config.h not found`

**Cause**: System Ruby (2.6) missing headers.

**Fix**:
```bash
# Install CocoaPods via Homebrew
brew install cocoapods

# Verify installation
pod --version

# In Unity: switch platform to Android, then back to iOS
# This forces environment reload
```

### ATT Dialog Not Showing

1. Verify iOS 14.5+ target
2. Verify `NSUserTrackingUsageDescription` is present in the built app's Info.plist
3. ATT only shows once per app install and only while the status is `NotDetermined`
4. Delete and reinstall the app to reset consent for testing

### Missing Provisioning Profile

1. Open Xcode project
2. Select Unity-iPhone target
3. Enable "Automatically manage signing"
4. Select your Apple Developer Team
5. Connect device and let Xcode register it

### Firebase "GoogleService-Info.plist not found"

1. Download from Firebase Console > Project Settings > iOS app
2. Place in `Assets/` folder
3. Bundle ID must match exactly

---

## Android-Specific Issues

### AndroidManifest Errors

**Error**: `ClassNotFoundException` at runtime (e.g., `com.facebook.FacebookContentProvider`)

**Cause**: AndroidManifest.xml has entries for SDKs that are no longer installed.

**How it happens**: Switching modes (Prototype ↔ Full) can leave orphaned entries.

**Fix**:
1. Open `Tools > Sorolla Palette SDK` window
2. Check the **Build & Project** group
3. If "Android Manifest" shows an error, it will be auto-fixed on next validation
4. Or open `Tools > Sorolla Palette SDK` and click **Refresh** in the window header

The validator automatically detects and removes orphaned manifest entries before builds.

### Wrong Main Activity Class

**Error**: `ClassNotFoundException: com.unity3d.player.UnityPlayerGameActivity` (or `UnityPlayerActivity`) at launch.

**Cause**: The AndroidManifest.xml declares an activity class that doesn't match the project's Application Entry Point setting in Player Settings.

**Background**: `androidApplicationEntry` in ProjectSettings.asset is a bitmask:
- `1` = Activity (legacy `UnityPlayerActivity`)
- `2` = GameActivity (`UnityPlayerGameActivity`) - Unity 6 default for new projects
- `3` = both

Unity only compiles the selected entry point class into the APK. If the manifest references the wrong one, the class won't exist at runtime.

**Common triggers**:
- Upgrading from Unity 2022 to Unity 6 (preserves `Activity` setting but manifest patchers may assume `GameActivity`)
- Third-party SDK manifest patchers using `#if UNITY_2023_1_OR_NEWER` instead of reading the actual PlayerSettings value

**Fix**:
1. Check Player Settings > Android > Other Settings > Application Entry Point
2. Ensure AndroidManifest.xml activity class matches:
   - Activity: `com.unity3d.player.UnityPlayerActivity`
   - GameActivity: `com.unity3d.player.UnityPlayerGameActivity`
3. If using `useCustomLauncherManifest`, check `LauncherManifest.xml` matches too
4. Run `Tools > Sorolla Palette SDK` - the validator will detect and fix mismatches

### LauncherManifest.xml Missing Activity (Unity 6)

**Error**: `DeploymentOperationFailedException: No activity in the manifest with action MAIN and category LAUNCHER`

**Cause**: When `useCustomLauncherManifest` is enabled in Player Settings, Unity uses `LauncherManifest.xml` for the launcher Gradle module. If this file lacks a launcher activity declaration, the app installs but cannot launch.

**Background**: Unity 6 uses a split Gradle module structure:
- `AndroidManifest.xml` -> `unityLibrary` module (library)
- `LauncherManifest.xml` -> `launcher` module

Unity generates `android:enabled="false"` on the non-selected activity in the library manifest. The launcher manifest must override this.

**Fix**: Ensure `LauncherManifest.xml` declares the correct activity with the launcher intent filter:
```xml
<activity android:name="com.unity3d.player.UnityPlayerGameActivity"
          android:theme="@style/BaseUnityGameActivityTheme"
          android:enabled="true"
          android:exported="true"
          tools:replace="android:enabled">
    <intent-filter>
        <action android:name="android.intent.action.MAIN" />
        <category android:name="android.intent.category.LAUNCHER" />
    </intent-filter>
    <meta-data android:name="unityplayer.UnityActivity" android:value="true" />
    <meta-data android:name="android.app.lib_name" android:value="game" />
</activity>
```

Replace `UnityPlayerGameActivity`/`BaseUnityGameActivityTheme` with `UnityPlayerActivity`/`UnityThemeSelector` if using legacy Activity mode.

**Note**: Unity's deployment checker may still report this error even when the APK is correct, because it reads source manifests rather than the Gradle-merged result. If the build succeeds, try installing the APK manually via `adb install`.

### R8/AGP Version Mismatch

**Error**: `NoSuchMethodError: setBuildMetadataConsumer` or similar R8 crash during dexing.

**Cause**: A pinned R8 version in `baseProjectTemplate.gradle` conflicts with the AGP version.

**Background**:
- Unity 2022 (AGP 7.4.2): Needs R8 8.1.56+ pin for Kotlin 2.0 metadata from libraries like AppLovin SDK 13.x and Firebase 23.x
- Unity 6 (AGP 8.10.0): Bundled R8 already handles Kotlin 2.0 - the pin must be REMOVED

**Fix**:
1. Open `Assets/Plugins/Android/baseProjectTemplate.gradle`
2. If upgrading TO Unity 6: remove the entire `buildscript { ... }` block that pins R8
3. If on Unity 2022 with Kotlin 2.0 libraries: add the R8 pin:
```gradle
buildscript {
    repositories {
        google()
        mavenCentral()
    }
    dependencies {
        classpath "com.android.tools:r8:8.1.56"
    }
}
```

### Gradle/Java Error on First Import

**Error**: `NoClassDefFoundError: org.codehaus.groovy.vmplugin.v7.Java7` or similar Gradle/Java stacktrace on first Android resolve.

**Cause**: EDM4U bundles Gradle 5.1.1 which only supports Java 8-12. Unity 6+ uses Java 17+ by default. On first import, EDM4U may auto-resolve before Palette configures it to use Unity's Gradle.

**Fix**: This is cosmetic - restart Unity and it resolves automatically. Palette configures EDM4U to use Unity's Gradle templates on every domain reload. If the error persists:
1. Run `Palette > Run Setup (Force)`
2. Or manually enable Gradle templates: `Assets > External Dependency Manager > Android Resolver > Settings` -> check all "Patch ... Template" options

### Gradle Version Mismatch

**Error**: `Incompatible Gradle version`

**Fix**:
1. Export to Android Studio
2. Update `gradle-wrapper.properties` to Gradle 8.0+
3. Build from Android Studio

### Missing google-services.json

1. Download from Firebase Console > Project Settings > Android app
2. Place in `Assets/` or `Assets/Plugins/Android/`
3. Package name must match exactly

### Gradle: "Could not find com.google.firebase:firebase-*-unity"

**Error**: Gradle fails with `Could not find com.google.firebase:firebase-app-unity:<version>` (and the analytics/config/crashlytics siblings) during `processDebugNavigationResources` or dependency resolution.

**Cause**: The Firebase Unity Android artifacts ship inside the UPM packages as `.srcaar` archives. EDM4U converts them into a local Maven repo at `Assets/GeneratedLocalRepo/` during Android resolution - and that folder is gitignored. On a fresh checkout or after deleting `Library/`, it does not exist yet. Interactive Editor sessions trigger resolution on domain reload, but **batchmode/CLI builds never do**, so any CI or command-line Android build on a fresh workspace fails here deterministically. This is not a flaky first-run issue and an Editor restart is not the mechanism - one explicit resolve is.

**Fix**: Force one Android resolve before the first Android build on a fresh workspace:

- Editor: `Assets > External Dependency Manager > Android Resolver > Force Resolve`
- CI/CLI (run once before the build step):

```bash
Unity -batchmode -nographics -projectPath <project> -buildTarget Android \
  -executeMethod GooglePlayServices.PlayServicesResolver.MenuForceResolve -quit
```

`Assets/GeneratedLocalRepo/Firebase/m2repository/` should now contain the `firebase-*-unity` artifacts, and the build will pass.

---

## Firebase Issues

### Android crash: "Default FirebaseApp failed to initialize"

**Error**: `FirebaseApp: Default FirebaseApp failed to initialize because no default options were found. This usually means that com.google.gms:google-services was not applied to your gradle project.`

**Cause**: `Assets/Plugins/Android/FirebaseApp.androidlib/` is missing. This folder is auto-generated by Firebase's Editor scripts (`Firebase.Editor.dll`) from your `google-services.json`. It contains the processed Android resources that Firebase needs at runtime.

**Common triggers**:
- First import of Firebase packages (Editor scripts haven't run yet)
- Switching SDK reference from local symlink to UPM git URL
- Deleting the Library folder and reimporting

**Fix**:
1. Ensure `google-services.json` is in `Assets/`
2. Trigger a domain reload (make a small C# edit, or `Edit > Preferences > Script Changes While Playing > Recompile After Finished Playing`)
3. Check `Assets/Plugins/Android/` for `FirebaseApp.androidlib/` - it should appear after reload
4. If still missing: `Assets > External Dependency Manager > Android Resolver > Force Resolve`
5. Verify `FirebaseApp.androidlib/res/values/google-services.xml` exists and contains your Firebase project values

**Also check**: `FirebaseCrashlytics.androidlib/` should appear alongside it if Crashlytics is installed.

### "Firebase not initialized"

1. Check config files present and matching bundle ID
2. Verify internet connection on first launch
3. Check Console for async init errors

### Crashlytics not reporting

1. Crashes report on next app launch
2. Wait 5-10 minutes for dashboard update
3. Verify Firebase config files are in Assets/

### Crashes in development not showing

Crashlytics requires:
1. Release build (not debug)
2. App restart after crash
3. Internet connection

---

## Editor Issues

### Configuration window not opening

1. Menu: `Tools > Sorolla Palette SDK`
2. If missing, check for compile errors
3. Try `Window > Package Manager > Sorolla SDK > Reimport`

### SDK detection failing

1. Close Unity completely
2. Delete `Library/` folder
3. Reopen project
4. Let packages reimport

### Mode switch not working

1. Confirm dialog appears
2. Wait for package manager to finish
3. Unity may need restart for scripting defines

---

## Sorolla Vitals

### Vitals console not appearing

1. Build and run the app on device
2. Tap five times inside the top-right safe area, no more than 2 seconds apart, then hold the fifth tap for half a second
3. On desktop, press BackQuote
4. Or call `Palette.ShowDebugger()` from game/debug code

### Health indicators red

- **GA**: Check Game Key/Secret Key
- **MAX**: Check SDK Key and Ad Unit IDs
- **Adjust**: Check App Token (Full mode only)
- **Firebase**: Check config files present

---

## Getting Help

1. Check [GitHub Issues](https://github.com/sorolla-studio/sorolla-palette/issues)
2. Review error messages in Unity Console
3. Use Sorolla Vitals for on-device diagnostics
4. File new issue with:
   - Unity version
   - SDK version
   - Platform (iOS/Android)
   - Full error message
   - Steps to reproduce
