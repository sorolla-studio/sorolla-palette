# Editor/Sdk

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Editor/Sdk/FirebaseConfigMatch.cs (FirebaseConfigMatch)

<summary>
    Pure, Unity-free parsers + identity match for the Firebase config files. Deliberately free of
    AssetDatabase / PlayerSettings coupling so it is unit-testable on raw strings: the caller
    (<see cref="BuildValidator"/>'s Firebase config check) supplies the file contents and the active
    application identifier, and maps the result to a validation severity.

    Honest limit (review F9): matching the Android <c>package_name</c> / iOS <c>BUNDLE_ID</c> against
    the active application id catches a wrong-GAME config file. It does NOT prove Firebase PROJECT
    identity - a config with the correct bundle id but pointing at the wrong Firebase project still
    reads as <see cref="FirebaseConfigMatchResult.Match"/>. The candidate canonical gate
    <c>firebase.project_identity</c> stays open until an authoritative expected project id is defined.
</summary>

<summary>Android: does the google-services.json carry a client whose package_name is the active
application id? Clients are read as a SET (a multi-app config is valid; one matching client passes).</summary>

## Governs: Editor/Sdk/FirebaseConfigMatch.cs (FirebaseConfigMatch.TryParseAndroidPackageNames)

<summary>Extracts every client's <c>package_name</c> as a set. Returns false (→ Unparseable) only on
a genuine structural failure (not JSON, non-object root, or no <c>client</c> array); an entry missing
a package_name is skipped, so a valid-but-empty set is a real "no client matches" (→ Mismatch).</summary>

## Governs: Editor/Sdk/FirebaseConfigMatch.cs (FirebaseConfigMatch.TryParseIosBundleId)

<summary>Reads the <c>BUNDLE_ID</c> string from a GoogleService-Info.plist. DTD processing is
disabled so Apple's plist DOCTYPE never triggers a network fetch. Returns false (→ Unparseable) on
malformed XML or an absent BUNDLE_ID (a valid GoogleService-Info.plist always carries one).</summary>

## Governs: Editor/Sdk/SdkConfigDetector.cs (SdkConfigDetector.GetGameAnalyticsStatus)

<summary>
    Checks if GameAnalytics has a game key + secret key pair for the ACTIVE build target.
    A key configured for a different platform (e.g. Android-only) no longer false-greens
    an iOS build (issue #8).
</summary>

## Governs: Editor/Sdk/SdkConfigDetector.cs (SdkConfigDetector.GetGameAnalyticsPlatformDetail)

<summary>
    Human-readable detail for the GameAnalytics group header, naming both platforms - e.g.
    "iOS ✓ · Android not set up". The ACTIVE build target is named first, and the other platform is
    described as "not set up" rather than "missing": since 2026-07-23 only the active platform is
    graded, so this caption sits beside a green header whenever the active platform is configured,
    and failure vocabulary next to a green glyph reads as a contradiction. It stays the channel that
    tells a studio what the other platform would still need before shipping there.
</summary>

## Governs: Editor/Sdk/SdkConfigDetector.cs (SdkConfigDetector.ReadGameAnalyticsKeyRows)

<summary>
    The one reader of GameAnalytics Settings.asset key data: every (platform, game key,
    secret key) row with both keys non-empty, platform named as the studio knows it
    ("iOS"/"Android"). Reflection because the GA package is not a compile-time dependency;
    any shape drift reads as an empty list, same stance as the other detectors here.
</summary>

## Governs: Editor/Sdk/SdkConfigDetector.cs (SdkConfigDetector.GetGameAnalyticsPlatformKeys)

<summary>
    All (platform, game key) pairs configured in Settings.asset. Each GA dashboard platform
    is its own game entry with a unique key pair, so a key appearing under two platforms is
    the observable signature of pasting one platform's keys into the other's slot - the
    credential probe cannot see that (the collector accepts any platform string on valid
    credentials).
</summary>

## Governs: Editor/Sdk/SdkConfigDetector.cs (SdkConfigDetector.GetFacebookStatus)

<summary>
    Checks if Facebook SDK has BOTH a valid App ID and Client Token configured. Used to false-green
    as Configured on App ID alone while the Graph platform probe (which needs both) warns about the
    same vendor beside a flat green Overview row (product-audit finding F7, 2026-07-21) - now the
    same <see cref="TryGetFacebookCredentials"/> pair the probe itself requires.
</summary>

## Governs: Editor/Sdk/SdkConfigDetector.cs (SdkConfigDetector.FirebaseAndroidConfigPaths)

The presence-only Firebase helpers (IsFirebaseAndroidConfigured / IsFirebaseIOSConfigured /
GetFirebaseStatus) were deleted 2026-07-22 along with their only callers - the Firebase group
header and its internal per-file sub-rows. Presence of a file is not evidence the file belongs to
this game, and the iOS one matched ANY asset named like GoogleService-Info anywhere in the project,
so a stray copy could paint the header green. The Firebase Config Files check is the one answer
now: both platforms, each matched against the app id it must carry, using the exact-path helpers
below.

<summary>
    Existing google-services.json paths for the active Android config (exact locations only, so the
    auto-generated google-services-desktop.json can never false-positive). Zero/one/many is
    meaningful to the caller: many means the shipping config is ambiguous, not a silent pick.
</summary>

## Governs: Editor/Sdk/SdkConfigDetector.cs (SdkConfigDetector.FirebaseIosConfigPaths)

<summary>
    Existing GoogleService-Info.plist paths for the active iOS config - the SAME exact locations
    the Android helper checks, and only those. A project-wide AssetDatabase search used to be
    folded in here, which made the two platforms behave differently: any stray second plist
    anywhere in the project (a vendor sample, a backup folder, another game's copy) made the
    shipping config "ambiguous" and pinned the report permanently non-green, while the correct
    file sat at Assets/GoogleService-Info.plist. Only the paths Unity actually ships from count.
</summary>

## Governs: Editor/Sdk/SdkInstaller.cs (SdkInstaller.EnsureRegistryEntry.changed)

MAX owns com.applovin exclusively; leaving it in OpenUPM creates a duplicate scope.

## Governs: Editor/Sdk/SdkInstaller.cs (SdkInstaller.EnsureInstalledRegistries)

<summary>
    Restores the scoped registry of every INSTALLED package that has one, and returns the SDKs
    whose entry it had to put back.

    Installed, not required: an optional capability that is present (MAX kept across a mode
    switch) resolves from the wrong registry - or not at all -
    without its scope, and the readiness check reports a missing registry for ANY installed
    package. Covering only the required set left those rows with a hand-edit of manifest.json as
    their only way out, on a repair Palette can make deterministically.
</summary>

## Governs: Editor/Sdk/SdkInstaller.cs (SdkInstaller.InstallRequiredSdks)

<summary>
    Install all SDKs required for a mode (that aren't already installed), returning the ones it
    ACTUALLY added to the manifest.

    The candidate set is deliberately every required SDK, because assembly detection is
    unreliable during mode switches - the manifest decides what is really missing. So the
    candidates are not the additions: a package present but not yet RESOLVED is offered here on
    every pass, and reporting those as repairs would claim a manifest edit that never happened,
    on every refresh, forever.
</summary>

## Governs: Editor/Sdk/SdkInstaller.cs (SdkInstaller.UninstallUnnecessarySdks)

Don't check assembly detection - always remove from manifest.
ManifestManager.RemoveDependencies handles non-existent packages gracefully.

## Governs: Editor/Sdk/SdkInstaller.cs (SdkInstaller.ClearFirebasePackageCache)

<summary>
    Clear stale Firebase package cache to prevent "Directory not empty" errors.
    Unity Package Manager has issues when multiple packages reference the same git repo
    with different path parameters - stale .tmp directories can block new installations.
</summary>

## Governs: Editor/Sdk/SdkRegistry.cs (SdkRegistry.All)

Names dropped the "SDK" suffix (F13.3, 2026-07-21 audit) to match GameAnalytics/Firebase/
AppLovin MAX's plain vendor-name style - "Facebook SDK"/"Adjust SDK" were the only two
outliers rendering an inconsistent vocabulary in the same row list.

## Governs: Editor/Sdk/SdkVersionSync.cs (SdkVersionSync.SyncVersions.IsNullOrEmpty)

This sync raises installed packages UP to the registry floor when an SDK
upgrade bumps versions; it must NEVER downgrade a user's manual upgrade (e.g.
a MAX version the developer bumped by hand - B-4). Semver-pinned packages are
overwritten only when the registry version is newer than what is installed.
URL-pinned packages (git refs) are not semver-comparable, so the registry ref
stays authoritative and exact-match is enforced.
