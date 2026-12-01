# Known Issues

Field incidents seen by studios integrating the SDK, with verified causes and fixes. One entry per issue, newest first. If you hit something not listed here, check [Troubleshooting](troubleshooting.md) first, then report it so it gets logged.

Entry format: symptom, root cause, fix, prevention. Each entry records the date first seen and the setup it was seen on.

---

## iOS: Firebase missing after `pod install` (Firebase is no longer in the Podfile)

**First seen**: 2026-10-09, a partner game (Firebase packages 13.7.0).

**Symptom**: After an SDK update, the iOS build reports missing Firebase packages. The exported `Podfile` lists the other vendors but no Firebase pod, so running `pod install` does not install Firebase.

**Root cause**: Firebase 13.7.0 requires External Dependency Manager 1.2.187 or later, which turns on its iOS Resolver's **Swift Package Manager Integration** by default. Firebase is then added to the Xcode project as Swift packages instead of CocoaPods; the other vendors stay on CocoaPods. A build that expects Firebase from CocoaPods no longer gets it. From Firebase 14.0.0, Swift packages are the only way Firebase reaches an iOS build.

**Fix**: Build from Unity as usual. Xcode downloads the Firebase Swift packages during the build (it needs access to GitHub). Palette turns **Assets > External Dependency Manager > iOS Resolver > Settings > Swift Package Manager Integration** on when scripts reload and before every build, because with it off Firebase 14 is left out of the Xcode project. Commit the changed `ProjectSettings/GvhProjectSettings.xml`, and if an Xcode project was exported with the setting off, export again with **Replace**.

**Prevention**: Expect Firebase as Swift packages in the Xcode project, not in the `Podfile`.

---

## Compile errors in GameAnalytics after upgrading to Unity 6.5 or later (CS0619 `hierarchyWindowItemOnGUI`, `InstanceIDToObject`)

**First seen**: 2026-09-21 (Unity 6000.6.0f1, GameAnalytics 8.0.1).

**Symptom**: The project opens with compile errors in `Library/PackageCache/com.gameanalytics.sdk@…/Runtime/Scripts/GameAnalytics.cs`:

> error CS0619: 'EditorApplication.hierarchyWindowItemOnGUI' is obsolete: … Use hierarchyWindowItemByEntityIdOnGUI instead.
> error CS0619: 'EditorUtility.InstanceIDToObject(int)' is obsolete: … Use EditorUtility.EntityIdToObject instead.

Every assembly that references GameAnalytics stays uncompiled, including the Sorolla SDK and its `Tools > Sorolla Palette SDK` window.

**Root cause**: Unity 6.5 turned both editor APIs into hard errors. GameAnalytics 8.0.1 calls them unconditionally; 8.2.0 (the SDK requirement since 4.0.7) guards them behind a Unity version check. The Palette window cannot repair the manifest in this state because it does not compile until GameAnalytics does.

**Fix**: Open `Packages/manifest.json` and set `"com.gameanalytics.sdk": "8.2.0"`. Unity resolves the package on the next focus and the project compiles. No SDK reinstall needed.

**Prevention**: On SDK 4.0.7 or later, Launch Readiness reports `Outdated version - com.gameanalytics.sdk` while the project still compiles. Clear it before moving the project to Unity 6.5 or later.

---

## TestFlight upload rejected: "Invalid bundle structure … libFirebaseCpp*.a binary file is not permitted" (ITMS-90171)

**First seen**: 2026-07-08, a partner game (Unity 6000.4.4, Firebase packages 13.7.0).

**Symptom**: App Store Connect rejects the upload with code `90171` for `YourGame.app/Frameworks/libFirebaseCppApp.a`, `libFirebaseCppCrashlytics.a`, and/or `libFirebaseCppRemoteConfig.a`:

> Invalid bundle structure. The "….app/Frameworks/libFirebaseCppApp.a" binary file is not permitted. Your app cannot contain standalone executables or libraries…

**Root cause**: Those `.a` files are **static libraries**: they are compiled into the executable at link time and must never be copied into the app bundle. A correct Unity iOS export only links them (Frameworks build phase) and does not embed them. The rejection means they ended up in Xcode's **Embed Frameworks** copy phase, which happens when someone sets them to "Embed & Sign" in Xcode, or when building with **Append** onto a previously modified Xcode project. Not an SDK or Firebase-package issue: the same packages upload fine when not embedded.

**Fix** (no Unity rebuild needed):
1. Open the Xcode project, select the **Unity-iPhone** target → **General** → **Frameworks, Libraries, and Embedded Content**.
2. Set each `libFirebaseCpp*.a` entry to **Do Not Embed** (equivalent: Build Phases → Embed Frameworks → delete those entries).
3. Re-archive and upload. Runtime behavior is unchanged: the code was already linked into the binary.

**Prevention**: If it reappears on the next Unity build, you are building with **Append** onto a modified project. Do a clean **Replace** build into a fresh folder, and never set static `.a` libraries to Embed & Sign.
