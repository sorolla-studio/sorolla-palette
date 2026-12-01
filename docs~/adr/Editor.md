# Editor

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Editor/AndroidManifestSanitizer.cs (AndroidManifestSanitizer.GetExpectedMainActivity)

<summary>
    The correct main activity depends on the Application Entry point selected
    in Player Settings (Android tab). We read the serialized property directly
    to work across all Unity versions without enum API differences.
    Bitmask: 1 = Activity (legacy), 2 = GameActivity, 3 = both.
    If GameActivity bit is set (value & 2), returns GameActivity; otherwise Activity.
</summary>

## Governs: Editor/AndroidManifestSanitizer.cs (AndroidManifestSanitizer.DetectThemeMismatch)

<summary>
    Detect if the launcher activity in AndroidManifest.xml has a theme mismatch
    or is missing tools:replace="android:theme". Either condition causes Gradle
    merge conflicts when Unity's auto-generated base manifest has a different theme.
</summary>

tools:replace only needed when a custom launcher manifest exists -
can't predict its theme, so tools:replace prevents merge conflicts.
When themes match the expected value, identical attributes merge
cleanly without tools:replace.

## Governs: Editor/AndroidManifestSanitizer.cs (AndroidManifestSanitizer.FixMainActivity)

<summary>
    Fix the launcher activity class name, theme, and optionally tools:replace.
    tools:replace is only needed when a custom launcher manifest exists - it prevents
    Gradle merge conflicts when two modules declare the same activity with different themes.
</summary>
<param name="doc">The manifest document to fix.</param>
<param name="requireToolsReplace">
    When true, ensures tools:replace="android:theme" is present.
    Pass true for launcher manifests; pass UsesCustomLauncherManifest() for library manifests.
</param>

## Governs: Editor/AndroidManifestSanitizer.cs (AndroidManifestSanitizer.StripLibraryLauncherIntent)

<summary>
    Strip LAUNCHER intent-filter from unityLibrary's auto-generated manifest.
    Unity 6 splits the build into launcher + unityLibrary modules. If both define
    a LAUNCHER activity, the merged APK gets two - Android hides such apps.
</summary>
<param name="unityLibraryPath">
    The path passed by Unity to IPostGenerateGradleAndroidProject (points to unityLibrary).
</param>

## Governs: Editor/AndroidManifestSanitizer.cs (AndroidManifestSanitizer.StripLibraryLauncherIntent.launcherManifestPath)

Only strip if the launcher module actually owns the LAUNCHER intent.
Unity 6 always generates the launcher module directory even when
useCustomLauncherManifest is OFF, but the auto-generated manifest
may be empty (no activity). Stripping from unityLibrary in that case
would leave no LAUNCHER activity anywhere - the app becomes unlaunched.

## Governs: Editor/AndroidManifestSanitizer.cs (AndroidManifestSanitizer.EnsureConsentModeDefaults)

<summary>
    Inject Google Consent Mode v2 default meta-data into the unityLibrary application
    element so it merges into the final app manifest. These defaults govern the very first
    native ping (notably first_open, which fires at launch before the runtime CMP resolves):
    analytics_storage defaults GRANTED so the install is counted with an app-instance-id
    (otherwise first_open is cookieless and uncountable in GA4 standard reports); ad signals
    default DENIED until the CMP resolves. Runtime SetConsent (FirebaseAdapterImpl) overrides
    these once consent is known. Mirrors SorollaIOSPostProcessor's plist keys. Existing
    entries (studio overrides) are left untouched.
</summary>
<param name="unityLibraryPath">Path passed by Unity to IPostGenerateGradleAndroidProject.</param>

## Governs: Editor/AndroidManifestSanitizer.cs (AndroidManifestSanitizer.EnsureConsentModeDefaults.existing)

Collect existing meta-data names from BOTH the unityLibrary manifest AND the
higher-priority launcher manifest. Injecting a key another module already declares
with a different value fails the Gradle manifest merger — so we skip any key present
in either. This respects studio/plugin overrides AND guarantees we never introduce a
merge conflict (a hotfix must not break builds).

## Governs: Editor/AndroidManifestSanitizer.cs (AndroidManifestSanitizer.EnsureConsentModeDefaults)

Can't verify the launcher manifest → fail safe, don't risk an undetectable
conflict. iOS plist defaults still apply; Android resolves consent fast enough
that the runtime default mostly covers it anyway.

## Governs: Editor/BuildValidationAndroidManifest.cs (BuildValidator)

<summary>
    Check Android manifest health. Everything reported here is RESIDUE, in the strict sense: the
    sanitizer attempts a repair for each of these, saves the file, and RE-DETECTS - so anything
    still in its Remaining* set survived a repair attempt. The fixes say exactly that and name the
    manual edit, because pressing Refresh only repeats the write that already failed to stick.

    There is no second detection path here. The old fresh-detection fallback could disagree with
    what the sanitizer had just done, and it was unreachable anyway: every caller runs
    RunSafeAutoFixes immediately before RunAllChecks, which is what stashes these diagnostics.
</summary>

## Governs: Editor/BuildValidationAndroidManifest.cs (BuildValidator.CheckAndroidManifest.diagnostics)

Validation ran without its repair pass - report nothing rather than invent a detection the
fixes below could not honestly describe. The row then states that no result was produced.

## Governs: Editor/BuildValidationConfig.cs (BuildValidator.ExpectedConfigPath)

<summary>
    Check that SorollaConfig settings match installed SDKs, AND that the asset lives at the
    exact path (<see cref="ExpectedConfigPath"/>) Resources.Load/runtime require - not just
    "some SorollaConfig exists somewhere" (F14, 2026-07-21 audit: this window's own
    asset-finder, AssetDatabase.FindAssets, can load/edit a SorollaConfig outside Resources/
    entirely, which Resources.Load then can never resolve - the hero header, this check, and
    the Create-button availability disagreed as a result). Escalates to Error in Full mode
    (F14 ruling, 2026-07-21 ~12:30, DR-133 alignment: a missing/misplaced config wedges a Full
    build's init forever, so this is a real build blocker there, not just a warning) - stays a
    Warning in Prototype/unconfigured, where runtime continues in degraded mode.
</summary>

## Governs: Editor/BuildValidationConfig.cs (BuildValidator.CheckConfigSync.config)

Moving the existing asset comes FIRST here: opening the window creates a blank
config at the canonical path and leaves the misplaced one behind, which would lose
whatever is already filled in. The collision is named because it is the LIKELY
state by the time anyone reads this - the window creates that blank one on open,
so a studio following this remedy finds the destination already occupied. Neither
remedy names the old "Create Configuration Asset" button - no such control exists.

## Governs: Editor/BuildValidationConfig.cs (BuildValidator.CheckConfigSync)

Resources.Load scans EVERY folder literally named "Resources" anywhere under Assets, not
just the top-level one - a config in a different Resources/ folder still resolves here
but isn't at the canonical path other tooling assumes.

## Governs: Editor/BuildValidationConfig.cs (BuildValidator.ResolveRequiredPackages)

Auto-install missing required SDKs. Only real manifest additions are reported: a required
package that is present but not yet resolved is offered to the installer on every pass, and
it must not read as a fresh repair each time.

Unconditionally, not as the alternative to installing: the install path covers the registries
of the REQUIRED set only, so an installed optional capability with a missing scope would be
left unrepaired precisely on the passes where something else needed installing - and the
check's residue text would then blame a write failure on a repair that never ran. Repeating
it after an install is free: it only writes when an entry is actually absent.

## Governs: Editor/BuildValidationFacebookPlatform.cs (BuildValidator.CheckFacebookPlatformConfig.EnsureChecked)

Current is always this configuration's result: EnsureChecked claims the cache for the app
id/platform in hand before returning (Pending until its own probe lands), and a probe for a
superseded configuration is dropped rather than published. Staleness is the validator's to
prevent, not this row's to detect.

## Governs: Editor/BuildValidationFacebookPlatform.cs (BuildValidator.GradeFacebookPlatform)

Absent credentials used to skip the row, which rendered as a neutral non-failure: a game
shipping with no Facebook app id lost all Facebook attribution with nothing red anywhere
(4.0.1 trust patch). Facebook is a core capability in both modes, so this is an Error.

Names the control that exists: the Facebook GROUP HEADER's Edit button. The per-row
"Open FB Settings" button this hint used to lean on was deleted with the duplicate
per-row affordances.

Not "still checking": the probe settled on a state this grading does not know, which
is an SDK defect, not a project one. Saying so beats a spinner that never resolves.

## Governs: Editor/BuildValidationFirebase.cs (BuildValidator.CheckFirebaseCoherence)

FirebaseApp counts as Firebase being installed, matching HasAnyFirebaseModule: a project with
FirebaseApp alone ships the native SDK and needs the config file, so this row must not report
it as "Firebase not installed" while the config row grades it.

No Firebase at all: an absence notice, not a pass - nothing was verified here. There is
deliberately no mode-specific Warning branch: the Required SDKs check owns that
failure, and this row's own gate resolves NotApplicable when the suite is absent, so a
warning produced here would render nowhere at all.

## Governs: Editor/BuildValidationFirebase.cs (BuildValidator.CheckFirebaseConfigFiles)

<summary>
    Check the active platform's Firebase config file: not just present, but carrying the matching
    application id (a copied wrong-game google-services.json / GoogleService-Info.plist is a
    silent-data-corruption source Firebase cannot report at runtime). Honest limit: the bundle-id
    match cannot prove Firebase PROJECT identity (see <see cref="FirebaseConfigMatch"/>).

    Only the ACTIVE build target is judged (2026-07-23). Each platform keeps its own check category
    and gate - that split (2026-07-22) is what lets one platform's file be judged without the other
    hiding it - but the gate for the platform this build is not for resolves NotApplicable in the
    catalog, so no observation may be produced for it: a report judges the platform in front of it.
    The previous shape graded the other platform too, demoted to a Warning; that warning could never
    be cleared by a game deliberately shipping one platform, so it permanently blocked a green
    verdict. The other platform's row still prints in the copied report as NotApplicable, and its
    checks return in full the moment the build target switches.
</summary>

## Governs: Editor/BuildValidationFirebase.cs (BuildValidator.CheckFirebaseConfigFiles.HasAnyFirebaseModule)

This producer OBSERVES; it never asks whether its row is gradable here. The catalog gate owns
that alone, and a finding it does not apply to is discarded by the evaluator - which is also
the only thing the build-log error pass reads, so a discarded finding cannot surface there.

## Governs: Editor/BuildValidationFirebase.cs (BuildValidator.HasAnyFirebaseModule)

<summary>
    The config file is read by every Firebase module, not just Analytics. Keying applicability on
    Analytics alone skipped the config check for a project running Crashlytics or Remote Config
    without Analytics, so a wrong-game google-services.json passed unseen (4.0.1 trust patch).
</summary>

## Governs: Editor/BuildValidationGameAnalytics.cs (BuildValidator.CheckGameAnalyticsSettings)

<summary>
    Check that GameAnalytics has a game key + secret key pair for the platform this build targets.
    A key configured for a different platform still reads "Configured" in the old Count&gt;0 proxy,
    so a prototype game (GA as sole vendor) silently drops 100% of its events on the unconfigured
    platform (issue #8).

    Severity: missing keys for the active platform is an Error, which fails launch readiness like the
    Adjust token does - a build whose sole analytics vendor cannot report a single event is not a
    build worth making.

    Scope (2026-07-23, superseding the 2026-07-22 both-platforms ruling): the check judges the
    ACTIVE build target only. Warning about the other platform's keys assumed every game ships
    both, so a game deliberately shipping one platform carried a warning it could never clear, and
    that warning was enough to keep the whole report from reading green. The other platform's key
    state is still visible - the vendor group caption states it - and it becomes a graded check the
    moment the build target switches.
</summary>

## Governs: Editor/BuildValidationGameAnalytics.cs (BuildValidator.CheckGameAnalyticsSettings.GetGameAnalyticsPlatformKeys)

The credential probe cannot grade this: the GA collector accepts any platform string on
valid credentials (greenlight probe spike 2026-07-10). Each dashboard platform is its own
game entry with a unique key pair, so one key under two platforms is the mechanical
signature of the paste-the-wrong-slot mistake - both platforms' events land in one
dashboard entry, split only by the platform field.

## Governs: Editor/BuildValidationGameAnalytics.cs (BuildValidator.GradeGameAnalyticsPlatformKeys)

<summary>
    Grades the active build target's GameAnalytics key pair. Editor-state-free so the severity is
    testable: the old Count&gt;0 proxy read "Configured" off ANY platform's keys, so a game with
    iOS keys only shipped an Android build that dropped every event with a green row (issue #8).

    Fix hints deliberately omit the "Window > GameAnalytics > Select Settings" navigation step: the
    row's "Edit" button performs exactly that navigation (product-audit fix cycle residual,
    2026-07-21) - the hint states only what to do once there.
</summary>

## Governs: Editor/BuildValidationGameAnalytics.cs (BuildValidator.CheckGameAnalyticsResourceWhitelist)

<summary>
    GameAnalytics silently drops every resource event when the ResourceCurrencies
    whitelist is empty. This only matters for games that track economy via
    Palette.Economy - do NOT infer that usage by scanning game scripts (out of scope for
    an editor-only check), state the conditionality in the message instead.
</summary>

Not set up at all is optional, not a problem: GameAnalytics is the secondary analytics
surface and Firebase already carries economy events. Warning severity here read as
"something is broken" to a studio that had simply not opted in.

## Governs: Editor/BuildValidationGameAnalytics.cs (BuildValidator.CheckGameAnalyticsResourceWhitelist.FindProperty)

Item types are the OTHER half of the same lookup: Palette sends the source/sink category in
that slot on every economy call, so an empty item-type list drops every resource event even
with the currency list perfectly filled in.

## Governs: Editor/BuildValidationGameAnalytics.cs (BuildValidator.CheckGameAnalyticsResourceWhitelist)

Residue of a repair that already ran this pass, and there is exactly ONE way to reach it:
the auto-fix fills this list whenever currencies are configured, and its write is to the
in-memory serialized object, which cannot fail on a read-only file. So the list is still
empty only because the repair found no writable ResourceItemTypes array at all - a
GameAnalytics version that renamed or retyped the field. Naming a file-permission cause
here would send the studio after something that is not happening.

The honest scope of this check: the lists are readable and every entry that names something
Palette sends is spelled the way Palette sends it. Whether the game's OWN currencies are all
listed is not knowable from the editor - that needs the game's call sites.

## Governs: Editor/BuildValidationGameAnalytics.cs (BuildValidator.FillGameAnalyticsItemTypes)

<summary>
    Fills an empty GameAnalytics ResourceItemTypes whitelist with Palette's own economy
    vocabulary. Deterministic in a way the CURRENCY list can never be: the item-type slot carries
    Palette's curated EconomySource/EconomySink categories on every economy call, so the complete
    correct list is SDK-owned and nothing about the game is guessed. The currency list is left
    alone - those names belong to the game.

    Gated on currencies already being configured: an empty currency list means the studio never
    opted into GameAnalytics economy tracking (the check grades that as optional), and writing
    whitelists into a project that made no such choice is an edit nobody asked for.
</summary>

## Governs: Editor/BuildValidationGameAnalytics.cs (BuildValidator.WhitelistMismatches)

<summary>
    Whitelist entries that name something Palette emits but spell it differently - "Coins" for the
    "coins" the SDK actually sends. GameAnalytics matches these strings exactly, so the event is
    dropped in silence and only surfaces days later as missing dashboard data. Entries matching
    nothing Palette emits are left alone: they cost nothing and may be another integration's.
</summary>

## Governs: Editor/BuildValidationGameAnalytics.cs (BuildValidator.FixGameAnalyticsWhitelistSpelling)

<summary>
    Rewrites whitelist entries that Palette can spell for the studio ("Coins" -> "coins"). Safe
    because the rewrite is exact-meaning and deterministic: only an entry that already resolves to
    one specific value Palette sends is touched, and it is rewritten to that value. Nothing is
    added and nothing is removed - the SDK cannot know which currencies a game actually uses, so
    it never invents entries.
</summary>

## Governs: Editor/BuildValidationGameAnalyticsCredential.cs (BuildValidator.CheckGameAnalyticsCredential)

<summary>
    Check that the GameAnalytics game key/secret key pair for the active build target is a
    live, matched credential accepted by the GA collector. Async and non-blocking: kicks off
    a probe if needed and reports whatever <see cref="GameAnalyticsCredentialValidator"/>
    currently has cached, never waiting on the network here.

    SCOPE: this only proves the credentials are live. It cannot confirm the active platform
    is registered in the GA dashboard - the collector accepts any platform string with valid
    credentials (greenlight probe spike 2026-07-10). The fix text for a pass always reminds
    the studio to verify platform registration manually; do not drop that reminder.
</summary>

The reminder that valid credentials do NOT prove the active platform is registered is
back on this row (2026-07-22). It had moved to the GameAnalytics Platform Registered
attestation row to avoid two owners; that row was deleted with the attestation
mechanism, so this row owns it again - otherwise the one place a studio could learn
that its platform is missing from the dashboard would be nowhere. GameAnalytics accepts
events for an unregistered platform on valid credentials, so the probe passing here is
genuinely not the same fact.
Both forms now reach the studio: the short one on the row's own line, the long one as
the finding's paired action, which a PASSING finding renders as "Note:" rather than
"Fix:" - a caveat naming what the pass did not establish, not homework.

## Governs: Editor/BuildValidationGradle.cs (BuildValidator.CheckGradleConfig)

<summary>
    Validate Gradle configuration for Java 17 compatibility.
    Firebase 23.x, AppLovin MAX 13.x, and Kotlin 2.x all require Java 17 bytecode.
    Unity 2022 bundles JDK 11 — Gradle must be pointed at JDK 17+ or dexing fails.
</summary>

The Custom Gradle Properties Template must be enabled - the androidx/jetifier block lives
there. org.gradle.java.home is intentionally NOT expected inside the committed template
anymore: on Unity 2022 it is injected at build time into the generated gradle.properties
by GradlePropertiesFixer (B-16). So only flag the template's absence.

## Governs: Editor/BuildValidationGradle.cs (BuildValidator.CheckGradleJavaHome)

<summary>
    A hardcoded org.gradle.java.home line in the committed gradleTemplate.properties is a
    machine-local path that breaks every other teammate's Gradle build ("Java home supplied
    is invalid"). Android target only.
</summary>

## Governs: Editor/BuildValidationGradle.cs (BuildValidator.IsGradleJavaHomeLine)

<summary>
    One line-level predicate for the hardcoded JDK path, shared by the check and the repair that
    deletes it, so the two can never disagree about what counts. A COMMENTED-out line is left
    alone and does not count: Gradle ignores it, it is the studio's own note, and flagging
    something the repair deliberately will not touch is a row that can never clear.
</summary>

## Governs: Editor/BuildValidationGradle.cs (BuildValidator.RemoveGradleJavaHomeLines)

<summary>
    Deletes the hardcoded JDK path lines from a committed gradleTemplate.properties, preserving
    every other line and its line endings. Returns the original string when there is nothing to
    remove. Safe to automate where the Kotlin/R8 Gradle edits are not: a .properties file is
    line-oriented key=value, so this identifies one exact owned line without parsing arbitrary
    user Gradle.
</summary>

## Governs: Editor/BuildValidationGradle.cs (BuildValidator.RemoveBuildscriptBlock.CheckR8AgpConfig)

<summary>
    Check for R8 version pins and Kotlin stdlib forcing that conflict with the current AGP version.
    Unity 2022 (AGP 7.4.2) needs R8 8.1.56+ pin for Kotlin 2.0 metadata.
    Unity 6 (AGP 8.x) bundles modern R8 - the pin must be removed.
</summary>

## Governs: Editor/BuildValidationPackages.cs (BuildValidator.CheckRequiredSdks)

Refresh is the REAL repair here, not a loop: it runs ResolveRequiredPackages, which
installs exactly the required set. The vendor group headers deliberately show no
Install button for an auto-installed SDK, so naming one would send the studio to a
control that is not there. Resolution is asynchronous, hence the second clause.

## Governs: Editor/BuildValidationPackages.cs (BuildValidator.CheckModeConsistency)

Fix hint no longer tells you to open the window you're already inside (F6, 2026-07-21
audit) - points at the mode switch control in this same window's hero header instead.

## Governs: Editor/BuildValidationPackages.cs (BuildValidator.CheckScopedRegistries)

The registry repair covers every INSTALLED package now, not just the required ones -
but it runs on the editor path only (the pre-build hook deliberately starts no
package work mid-build), so the residue is stated as "survives a Refresh" rather than
"already ran this pass". There is no registry UI in this window at all (F6,
2026-07-21 audit) - scopedRegistries lives only in Packages/manifest.json, so the
manual action names that file.

## Governs: Editor/BuildValidationReleaseReadiness.cs (BuildValidator)

<summary>
    Phase 3 (Build Health parity with the pre-build gates): profile-scoped config-flag checks
    that were previously only caught by a manual QA pass. Awareness-first: every check here is
    a Warning (or an informational Valid row), never an Error - a studio may be mid-iteration
    when these fire, and none of them are unambiguous breakage the way a missing Adjust token is.
</summary>

## Governs: Editor/BuildValidationReleaseReadiness.cs (BuildValidator.CheckVerboseLogging)

<summary>
    Drift hygiene, not a leak gate - runtime already forces verboseLogging off in
    non-development builds. Still worth surfacing so a stray "on" doesn't get committed.
</summary>

## Governs: Editor/BuildValidationReleaseReadiness.cs (BuildValidator.CheckDevelopmentBuildFlag)

<summary>
    Scans Library/BuildProfiles/*.asset for m_Development: 1 plus the legacy
    EditorUserBuildSettings.development flag. Either source is enough: a stray Development
    Build flag is exactly as unwanted in a QA-pass build meant to mirror release as in a
    release build.
</summary>

Which profile asset carries the flag is not something a studio acts on: the files are
GUID-named and the fix is the same either way.

## Governs: Editor/BuildValidationReleaseReadiness.cs (BuildValidator.CheckAdjustSandboxMode)

<summary>
    adjustSandboxMode must be off before store submission. Shown on EVERY surface, to studios too
    (2026-07-22): sandbox is switched on once, internally, to confirm events reach Adjust, and then
    goes off for good - so a sandbox-on project is almost always someone about to ship their
    attribution data into a dashboard nobody reads, not a QA build mid-iteration. It was previously
    a release-phase-only gate, which meant the only people who could see it were the people who
    already knew.
</summary>

## Governs: Editor/BuildValidationReleaseReadiness.cs (BuildValidator.CheckAndroidKeystore)

<summary>
    Android target only: a release AAB/APK signed with the debug/auto keystore cannot be uploaded
    to Play Console as a production release. Marked ReleaseOnly in the catalog: the row shows in
    every window, but the build preprocessor stays quiet about it on development builds, where an
    unset release keystore is the normal state rather than news.
</summary>

## Governs: Editor/BuildValidationReleaseReadiness.cs (BuildValidator.CheckSdkPin)

Example tag kept current with package.json (F13.10, 2026-07-21 audit: was stale at
#v3.18.3 against the 4.0.0 line).

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckMaxSettings.findingsBefore)

Findings THIS check produced, not the size of the shared list it appends into: every earlier
check has already appended to it, so an absolute count is never zero in the real pass and the
healthy-path pass below was never emitted - a correctly configured MAX project reported "no
result was produced" and could not read green.

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckMaxSettings.exactly)

The expected value is quoted from the SDK's own constant, not from a doc: the check is
an exact string match, so a doc that drifted would fail it again silently.

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckMaxSettings)

Palette runs Google UMP and ATT itself before MAX starts. AppLovin's own flow would ask a
second time and show its "Terms and Privacy Policy" alert, so it must stay off.

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckMaxSettings.config)

MAX installed = the game intends to show ads (no separate "ads enabled" flag exists on
SorollaConfig), so its active-platform ad units are required in either mode.

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckMaxSettings.activeIsIos)

EVERY format, not "both formats empty" (2026-07-22): the old condition passed a game with a
rewarded unit and no interstitial, and every interstitial call then failed to load with the
row green. Formats are graded for the ACTIVE build target only (2026-07-23): the ad units
for a platform this build does not target cannot break this build, and demanding them kept a
one-platform game permanently below green. Both platforms' fields stay editable in the MAX
group, and the other platform's units are graded when it becomes the build target.

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckMaxSettings.switchHint)

Two studios in a row (2026-09-17) read the active-platform FAILs as work to do for a
platform their game never ships on; the header line naming the judged target was not enough.

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckMaxSettings.adMob)

Palette's consent flow is Google UMP, which reads the AdMob application id from the manifest /
Info.plist to find the studio's GDPR message. AppLovin writes that id from AppLovinSettings, so
an empty field ships a consent flow that cannot run. Same owner, capability, scope, severity,
and studio action as the rest of this row, so it grades here rather than as its own check.

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckMaxSettings)

Fix hint doesn't tell you to open the window you're already inside (F6, 2026-07-21
audit) - the MAX Ad Units fields are in this same window's AppLovin MAX group,
below this row (vendor-consolidation cycle, 2026-07-21 15:35: SDK Keys is gone).

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckMaxSettings.Count)

A missing AdMob id and missing ad units are two separate studio actions, so both findings are
produced rather than the first returning early - and both survive evaluation with their own
fix, in the window and in the copied report.

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.GradeMaxAdMobAppId)

<summary>
    Grades the active platform's AdMob application id as part of the MAX settings row.
    Returns null when the id is present, so the row continues to its remaining findings.

    Null and empty are different facts. AppLovin defaults both id fields to the empty string, so
    empty is an observed "the studio never filled this in". Null means the property could not be
    read at all - an AppLovin version that renamed or removed it, or a reflection throw - and
    grading an unread field as missing would block builds on a fact this check never observed.
</summary>

Names who provisions the id, not just where it goes: the app is created in SOROLLA's
AdMob account, so a studio cannot generate this value and there is no local source of
truth for Palette to fill in either - a fix text that only said "paste it" sent studios
looking for an id that did not exist yet. The destination is the real control on the
installed AppLovin (8.6.4): a per-platform App ID field that AppLovin renders under the
Google Ad Manager row of the Mediated Networks list (the AdMob row has no field; a
studio hunted for it there, 2026-09-17), not a menu path.

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckAdjustSettings)

<summary>
    Check Adjust SDK app token configuration (Full mode only).
    Note: SDK installation is checked by CheckRequiredSdks().
    Schema note (2026-07 vendor platform-scoping sweep): Sorolla's supported Adjust setup
    is one multi-platform Adjust app with a single token; separate per-platform Adjust apps
    are not supported by this config schema - if a studio's Adjust dashboard uses
    per-platform apps, this token is wrong for one platform and this check cannot detect it.
    Confirmed (2026-07) that every current Adjust-using game on the publishing roster
    already uses one token across platforms, so this is not a proxy bug like the old
    GameAnalytics check - it is a schema limitation on an unsupported setup, deliberately
    not fixed.
</summary>

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckAdjustSettings.adjustStatus)

Fix hint no longer tells you to open the window you're already inside (F6, 2026-07-21
audit) - the Adjust App Token field is in this same window's Adjust group, below this
row (vendor-consolidation cycle, 2026-07-21 15:35: SDK Keys is gone).

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckAdjustSettings)

The purchase event token was validated NOWHERE before 2026-07-22, so a game could wire IAP,
ship, and simply never see revenue in Adjust - Palette.TrackPurchase needs this token to send
the revenue event. Only meaningful once the game actually sells something, so it is scoped to
projects that have Unity IAP installed.

## Governs: Editor/BuildValidationVendorSettings.cs (BuildValidator.CheckEdm4uGradleMode)

<summary>
    Check that EDM4U is configured for Gradle template mode.
    Without this, EDM4U uses its bundled Gradle 5.1.1 which is incompatible with Java 17+ (Unity 6+).
</summary>

## Governs: Editor/BuildValidator.cs (BuildValidator.ValidationStatus)

<summary>The check did not run because it does not apply here (vendor not installed,
wrong platform, wrong validation profile) - never a build blocker, but NOT an affirmative
pass either: renders as a neutral notice (a neutral informational row),
never a green check, so absence/skip can't be misread as "verified healthy" (product-audit
finding F5, 2026-07-21).</summary>

## Governs: Editor/BuildValidator.cs (BuildValidator)

<summary>
    Runs one check in isolation. A check that throws names ITSELF, reports Unverifiable (the
    evaluation failed - that is not evidence the integration is broken, so it must not fail a
    build), and every check after it still runs. One shared try/catch used to abandon the whole
    pass at the first throw and blame the SDK-versions row for it.

    Checks append into the shared list as they go rather than returning one at the end, so a
    throw halfway through keeps everything that check already PROVED - a Gradle Java-11 Error
    found before the throw still fails the report instead of vanishing with the exception.

    <paramref name="part" /> distinguishes several checks that report against the same row, so
    two thrown findings on that row are not indistinguishable.
</summary>

## Governs: Editor/BuildValidator.cs (BuildValidator.RunSafeAutoFixes)

AppLovin's consent flow stays off: Palette runs Google UMP and ATT itself.

GameAnalytics item types: written in full where currencies are configured and item types are
empty. Runs after the spelling pass, which is a no-op on values written straight from the
vocabulary.

## Governs: Editor/BuildValidator.cs (BuildValidator.RunSafeAutoFixes.activeBuildTarget)

R8 pin removal (Unity 6 only - AGP 8.x bundles modern R8, pin causes NoSuchMethodError)

org.gradle.java.home (Unity 2022 only - Unity 6+ bundles JDK 17) is injected at BUILD
TIME into the generated gradle.properties by GradlePropertiesFixer, never into the
committed gradleTemplate.properties: writing an absolute machine-local JDK path into a
version-controlled file breaks every other machine (B-16). Any such line already in the
committed template is that broken state, so it is deleted rather than reported: the path
points at one developer's JDK and is worthless to everyone else, including its author
once they change machines.

## Governs: Editor/BuildValidator.cs (BuildValidator.RunSafeAutoFixes)

Repairs above write either a project FILE (on disk the moment they return) or a serialized
ASSET (dirtied in memory only). This is the flush owner for the second kind: without it a
repair reports success, the check re-reads the same cached in-memory object and agrees, and
the file on disk never changes - a green row over an unrepaired project if the editor dies
before Unity flushes, or if the asset is read-only.

## Governs: Editor/BuildValidator.cs (BuildValidator.Repair)

<summary>
    Runs one repair in isolation, mirroring <see cref="Run"/>'s check isolation. A repair that
    throws (a read-only Gradle template raises UnauthorizedAccessException) names itself in the
    log and every later repair still runs.

    The pass must always return: the window renders its rows from the checks that run AFTER
    this, and the pre-build hook runs it before validation - so one throwing repair used to
    leave a rowless window, or surface as a raw exception that fails a build with no diagnosis.
    A failed repair is deliberately NOT added to the returned list: that list is "repairs
    applied" and is rendered as such. The residue is the check's to report, which it does,
    because the thing the repair could not fix is still there for it to find.
</summary>

## Governs: Editor/BuildValidatorPreprocessor.cs (BuildValidatorPreprocessor.OnPreprocessBuild.RunSafeAutoFixes)

Only synchronous repairs are safe here. Package resolution belongs to the editor workflow;
missing packages remain visible build errors instead of starting asynchronous UPM work mid-build.

## Governs: Editor/BuildValidatorPreprocessor.cs (BuildValidatorPreprocessor.OnPreprocessBuild.readiness)

Failures are logged loudly but NEVER stop the build (2026-08-05, Arthur). A red required row
is a LAUNCH blocker, not a build blocker: several required facts (Facebook platform
registration, store ids, AdMob app registration) can only exist after a first build reaches
the stores, so withholding the binary deadlocks a first release. The binary is also identical
whether a vendor console is configured or not - blocking it fixes nothing. The report reads
the EVALUATED model so a discarded producer result can never surface here invisibly.

## Governs: Editor/BuildValidatorPreprocessor.cs (BuildValidatorPreprocessor.OnPreprocessBuild)

LogWarning, not LogError: Unity counts an error logged during a build as a build
failure, so LogError here would re-block the build through the back door.

## Governs: Editor/BuildValidatorPreprocessor.cs (BuildValidatorPreprocessor.OnPreprocessBuild.releaseBuild)

Release-readiness warnings (no release keystore, Adjust still in sandbox) are about store
submission, and a development build is by definition not that - warning on every dev/QA build
is the noise that trains people to ignore the log. The build tells us which kind it is, so
nothing has to be configured or remembered (2026-07-22, replacing the deleted profile knob).

## Governs: Editor/BuildValidatorPreprocessor.cs (BuildValidatorPreprocessor.OnPreprocessBuild.warnings)

Per FINDING, not per row outcome: a row whose worst finding is Incomplete can still carry a
real warning underneath it, and filtering on the row's outcome silently dropped it from the
build log. Every evaluated row is searched.

## Governs: Editor/Edm4uSanitizer.cs

<summary>
    Intercepts the EDM4U Gradle/Java 17+ error on first import and logs a helpful message.
    EDM4U bundles Gradle 5.1.1 which fails with Java 17+ (Unity 6+). The error is cosmetic —
    Edm4uGradleConfig fixes the settings on domain reload, so the next resolve works fine.
</summary>

## Governs: Editor/Edm4uSanitizer.cs (Edm4uSanitizer.EnableSwiftPackages)

From Firebase 14 the iOS libraries ship only as Swift packages: with the resolver's Swift
Package Manager Integration off, the Xcode project gets no Firebase. A shipping game had it off
on its release branch (found 2026-12-01). The fix runs inside `RunSafeAutoFixes` because a
load-time `delayCall` never runs in a `-quit` build.

## Governs: Editor/FacebookPlatformValidator.cs (FacebookPlatformValidator)

<summary>
    Validates a Facebook app's platform registration + credential pair via the Graph API
    (GET /{app-id}?fields=supported_platforms). Async, non-blocking, result cached until the
    app id/client token pair changes. Never called from a build-blocking synchronous path -
    <see cref="BuildValidator.RunAllChecks"/> only reads the cached <see cref="Current"/> result and
    kicks off a fresh probe if needed.

    The one response describes BOTH platforms, but only the ACTIVE build target is GRADED
    (2026-07-23, superseding the 2026-07-22 both-platforms ruling): a report judges the platform in
    front of it, so an unregistered other platform can no longer hold a one-platform game below green.
    The other platform is not hidden - the verified result states both platforms' registration - and it
    becomes the graded one as soon as the build target switches, which is what catches the
    boulder-evolution failure (an Android-only FB app whose iOS attribution silently stopped) at the
    point where it matters: building for iOS.
</summary>

## Governs: Editor/FacebookPlatformValidator.cs (FacebookPlatformValidator.ProbeResult)

The configuration the CURRENT result describes - Pending while its probe is in flight, settled
once it lands. The key answers "does this configuration still need a probe"; the monotonic id
answers "is this arriving answer still the one we are waiting for". They are different
questions: an app id edited away and back inside the timeout window produces the SAME key
twice, so keying the settle on configuration would let the first, slower request publish last
and win. Only the newest request's id can publish.

## Governs: Editor/FacebookPlatformValidator.cs (FacebookPlatformValidator.ActivePlatformName)

Normal-case display string (acceptance-pass follow-up, 2026-07-21: "ANDROID" was the one
outlier shouting case among every other studio-facing platform label). The Graph API's own
vocabulary is still all-caps ("ANDROID"), so the comparison below is case-insensitive rather
than normalizing this string back to match it.

## Governs: Editor/FacebookPlatformValidator.cs (FacebookPlatformValidator.OtherPlatformName)

Derived from the platform this result GRADES, not from the current editor target: the cached
result names its own platform, and the two disagree the moment the build target switches.

## Governs: Editor/FacebookPlatformValidator.cs (FacebookPlatformValidator.EnsureChecked)

<summary>
    Kicks off a Graph API probe for this app id/client token/active-platform combination if
    one has not already run or is not already in flight. No-ops otherwise; read
    <see cref="Current"/> for the (possibly still pending) result. The active platform is part of
    the cache key even though one response covers both platforms: switching build target changes
    which platform is graded, so the cached verdict no longer applies.
</summary>

## Governs: Editor/FacebookPlatformValidator.cs (FacebookPlatformValidator.EnsureChecked.url)

id is requested explicitly (not left to Graph's default) so this response and the runtime
adapter's feed FacebookPlatformRegistration exactly the same fields.

## Governs: Editor/FacebookPlatformValidator.cs (FacebookPlatformValidator.BeginProbe)

<summary>
    Claims the cache for this configuration and returns the id its probe must settle under, or
    <see cref="NoProbeNeeded"/> when the current configuration is already covered.

    A configuration change while a request is in flight STARTS the new probe instead of being
    dropped: the old guard returned early whenever anything was in flight, so a newer app id or
    build target was silently discarded and the older probe settled over it. Issuing a fresh id
    here is what makes every superseded answer identifiable when it arrives - see
    <see cref="Settle"/>.
</summary>

## Governs: Editor/FacebookPlatformValidator.cs (FacebookPlatformValidator.EvaluateResponse.detail)

The verified detail names both platforms - the same zero-cost awareness the GameAnalytics group
caption carries. It states the other platform's registration without grading it: this build is
for one platform, and that is what the row judges.

## Governs: Editor/FacebookPlatformValidator.cs (FacebookPlatformValidator.CredentialErrorDetail)

The Graph API collapses three distinct credential failures under the same errorCode 190
(OAuthException) umbrella. The message text is the only thing that tells them apart -
confirmed against 6 real app ids in the greenlight probe spike (2026-07-10). Split them
here so the studio-facing fix text names the actual cause instead of a generic "rejected".

## Governs: Editor/GameAnalyticsCredentialValidator.cs (GameAnalyticsCredentialValidator)

<summary>
    Validates a GameAnalytics game key/secret key pair by HMAC-signing an <c>init</c> call
    against the GA Collection API (POST /v2/{game_key}/init, Authorization =
    Base64(HMAC-SHA256(body, secret_key))). Async, non-blocking, cached until the key pair
    changes - mirrors <see cref="FacebookPlatformValidator"/>'s pattern exactly.

    SCOPE: this probe proves the game key + secret key are a live, matched GA credential pair.
    It does NOT and CANNOT prove the active platform is registered in the GA dashboard - the
    GA collector's init/events endpoints accept any platform string with valid credentials
    (confirmed live, greenlight probe spike 2026-07-10). Never widen this probe's claimed scope;
    platform registration is not provable from here, so the passing row says so and points at the
    dashboard - the SDK never claims a fact it cannot observe.
</summary>

## Governs: Editor/GameAnalyticsCredentialValidator.cs (GameAnalyticsCredentialValidator.ProbeResult)

The credential pair the CURRENT result describes - Pending while its probe is in flight, settled
once it lands. Mirrors FacebookPlatformValidator: the key answers "do these credentials still
need a probe", the monotonic id answers "is this arriving answer still the one we are waiting
for". A key pair edited away and back inside the timeout window repeats the same key, so only
the newest request's id may publish.

## Governs: Editor/GameAnalyticsCredentialValidator.cs (GameAnalyticsCredentialValidator.BeginProbe)

<summary>
    Claims the cache for this credential pair and returns the id its probe must settle under, or
    <see cref="NoProbeNeeded"/> when the current credentials are already covered.

    A credential change while a request is in flight STARTS the new probe instead of being
    dropped: the old guard returned early whenever anything was in flight, so newly pasted keys
    were silently discarded and the older probe settled over them - a corrected key pair kept
    reading as rejected. The active platform is deliberately NOT part of the key: the collector
    accepts any platform string on valid credentials, so switching build target cannot change
    this verdict (see the scope note above).
</summary>

## Governs: Editor/GameAnalyticsCredentialValidator.cs (GameAnalyticsCredentialValidator.Evaluate.Substring)

Truncated for on-screen/copied-report display only (F13.6, 2026-07-21 audit) - the raw
gameKey still flows into ProbeResult's cache-matching field below, unchanged. A game key
isn't a secret credential by itself (the secret key never renders), but it identifies the
specific GA project and doesn't need to render in full next to a "don't paste secrets" note.

## Governs: Editor/GradleJdkDetector.cs (GradleJdkDetector)

Gradle 7.x (Unity 2022) supports up to JDK 18. Gradle 8.x (Unity 6) supports JDK 21.
Cap the max version to avoid "Unsupported class file major version" errors.

## Governs: Editor/GradlePropertiesFixer.cs (GradlePropertiesFixer.callbackOrder)

Run after AppLovin (int.MaxValue - 10)

## Governs: Editor/GradlePropertiesFixer.cs (GradlePropertiesFixer.EnsureGradleJavaHome)

Unity 2022 bundles JDK 11, which cannot dex Java 17 bytecode (Firebase/MAX/Kotlin). Point
Gradle at a local JDK 17+ by writing org.gradle.java.home into the GENERATED gradle.properties
at build time - never into the committed gradleTemplate.properties, which would bake a
machine-local absolute path into version control and break every other machine (B-16).

detector already warned; Gradle fails loudly on the bundled JDK 11

## Governs: Editor/GreenlightCli.cs (GreenlightCli)

<summary>
    Headless entry point for the canonical greenlight report, so CI and command-line workflows get
    the exact text the window's Copy Report button copies - same checks, same evaluator, same export:
    <code>
    Unity -batchmode -projectPath &lt;project&gt; -buildTarget &lt;target&gt;
          -executeMethod Sorolla.Palette.Editor.GreenlightCli.Report
          [-sorollaReportPath /abs/path.txt] -logFile &lt;log&gt;
    </code>
    Runs the window's refresh sequence, waits (bounded) for the credential probes to settle so the
    report carries real probe verdicts instead of Pending, writes the report, then
    exits 0. Exits 1 when the report cannot be produced. Do not pass -quit: the entry point owns the
    editor lifetime because the probe needs update pumping after -executeMethod returns.

    The editor is only killed in batch mode. This method is reachable from an interactive editor
    (menu, test, manual -executeMethod), where exiting would take the user's session down with it;
    there it logs the outcome and leaves the editor running.
</summary>

## Governs: Editor/GreenlightCli.cs (GreenlightCli.Report)

Project mutation happens exactly once, here. The settle retries below only re-read
state: an asynchronous probe settling is not a reason to repeat repairs on the project.

## Governs: Editor/GreenlightCli.cs (GreenlightCli)

<summary>
    A package change during the run (the SDK version sync on a project's first open, or a repair
    above) reloads the domain, which drops the update subscription and every static: the batch run
    then idles forever with no report and no exit code. SessionState survives the reload, so the
    pending report re-arms here. Repairs do not run again; the first settle tick re-runs the checks,
    which claims the probes afresh.
</summary>

## Governs: Editor/GreenlightCli.cs (GreenlightCli.WaitForProbeThenWrite)

The WHOLE body is guarded, including the settle-time check re-run. An exception escaping
this update delegate would leave the handler subscribed and throw again every tick: a
batch run would hang until an external timeout with no report and no exit code, which is
worse than the failure it came from. Only the two early returns below leave the handler
subscribed, and they are the deliberate "still waiting" path.

## Governs: Editor/GreenlightCli.cs (GreenlightCli.WaitForProbeThenWrite.RunAllChecks)

Nothing is Pending, but the validators also render "Checking..." for NotStarted, so an
unclaimed probe would land in the report as Incomplete. Re-running the checks is what
CLAIMS such a probe; if that claim put one back to Pending and there is budget left, keep
waiting and discard this run. Waiting blanket-style on NotStarted instead would burn the
full timeout on every prototype run whose validator never claims (missing credentials).

## Governs: Editor/GreenlightCli.cs (GreenlightCli.WaitForProbeThenWrite)

Unsubscribe FIRST: this is terminal for the run either way, and a repeat throw is the
hang. Removing a handler that is already removed is a no-op, so the late-failure path
(which unsubscribed above) is safe too.

## Governs: Editor/GreenlightCli.cs (GreenlightCli.Finish)

<summary>
    Only batch mode owns the editor lifetime. Called from an interactive editor, exiting would
    kill the user's session, so the outcome is logged instead.
</summary>

## Governs: Editor/ManifestManager.cs (ManifestManager.AddDependencies)

<summary>
    Add dependencies to manifest, returning the package ids it ACTUALLY added. A package
    already listed is not an addition: reporting one as repaired on every pass would tell a
    studio their project was just changed, forever, on a manifest nobody touched. Callers that
    only need "did anything change" read the list's count.
</summary>

## Governs: Editor/MaxSettingsSanitizer.cs (MaxSettingsSanitizer)

<summary>
    Sanitizes AppLovin MAX settings to prevent known build issues.
    Quality Service causes 401 errors and build failures when not properly configured.
</summary>

## Governs: Editor/MaxSettingsSanitizer.cs (MaxSettingsSanitizer.GetAdMobAppId)

<summary>
    Get the AdMob application id AppLovin writes into the Android manifest / Info.plist for the
    active build target. AppLovin defaults both fields to the empty string, so an unset id reads
    as EMPTY. NULL means the value could not be read at all - AppLovinSettings absent, or an
    AppLovin version that renamed or removed the property - and the caller grades that as
    unverifiable rather than missing. Keep the two distinct.
</summary>

## Governs: Editor/MaxSettingsSanitizer.cs (MaxSettingsSanitizer.IsConsentFlowDisabled)

<summary>
    Whether AppLovin's own consent flow (its UMP integration and its "Terms and Privacy Policy"
    alert) is off. Palette runs Google UMP and ATT itself before MAX starts, so it must be. False
    when the setting cannot be read.
</summary>

## Governs: Editor/SorollaIOSPostProcessor.cs (SorollaIOSPostProcessor.readonly)

The languages AppLovin's consent flow used to write its tracking prompt text in. English needs its
own folder too: without one, iOS picks a player's second language (French under an English phone
UI, say) over the Info.plist text.

## Governs: Editor/SorollaIOSPostProcessor.cs (SorollaIOSPostProcessor.OnPostProcessBuild.AsString)

Translate only Palette's own text: a game that sets its own text owns its translations too.

## Governs: Editor/SorollaIOSPostProcessor.cs (SorollaIOSPostProcessor.OnPostProcessBuild.SetDefaultBoolIfAbsent)

3. Consent Mode v2 DEFAULTS (Google Analytics for Firebase).
These govern the very first native ping — notably first_open, which fires at launch
BEFORE the runtime UMP/ATT flow resolves. analytics_storage defaults GRANTED so the install
is counted with an app-instance-id (otherwise it fires cookieless and is uncountable in
GA4 standard reports). Ad signals default DENIED until consent resolves at runtime.
Runtime SetConsent (FirebaseAdapterImpl) overrides these once consent is known.
Keys per Google tag-platform app-consent guide. Guarded so studio overrides win.

## Governs: Editor/SorollaIOSPostProcessor.cs (SorollaIOSPostProcessor.LocalizeTrackingDescription)

5. Palette's tracking prompt text in the languages above. Each <locale>.lproj folder is copied to
the bundle root, where iOS reads its InfoPlist.strings. An Append build over a project exported
while AppLovin's flow was on still references AppLovin's folder for the same language (AppLovin
empties it once its flow is off); both would land at the same place in the app, so it goes.

## Governs: Editor/SorollaIOSPostProcessor.cs (SorollaIOSPostProcessor.RemoveAppLovinConsentFlow)

4. AppLovin's consent flow stays off: Palette runs Google UMP and ATT itself. AppLovin only ever
adds its flow entry to AppLovin-Settings.plist and never removes it, so an Append build over an
Xcode project made while the flow was on would still show AppLovin's flow at launch.

## Governs: Editor/SorollaSettings.cs (SorollaSettings)

<summary>
    Current SDK mode. The source of truth is the git-tracked
    Assets/Resources/SorollaConfig.asset file, not machine-local EditorPrefs.
</summary>

## Governs: Editor/SorollaSettings.cs (SorollaSettings.GetOrCreateRuntimeConfig)

<summary>The ONE way to reach the config asset from the Editor: the same
<c>Resources.Load("SorollaConfig")</c> the runtime and every validator read, created at the
exact path that load requires when absent. The window used to run its own
<c>FindAssets("t:SorollaConfig")</c> + <c>GenerateUniqueAssetPath</c> pair, which could edit a
stray second asset (or silently create "SorollaConfig 1.asset") while every check kept reading
the original - two sources of truth for one file.</summary>

## Governs: Editor/SorollaSetup.cs (SorollaSetup.SetupVersion)

v4.0.4: Firebase suite required in both modes

## Governs: Editor/SorollaSetup.cs (SorollaSetup.RunSetup.CopyLinkXmlToAssets)

This repair is idempotent and must not be hidden behind the one-time dependency gate.

## Governs: Editor/SorollaSetup.cs (SorollaSetup.RunSetup.RunSafeAutoFixes)

The auto-fix pass writes real project files (AndroidManifest.xml, Gradle templates, AppLovin
settings) with the AssetDatabase refresh deliberately deferred to its caller. On this
reload-time path nothing else refreshes, so without this the edits stay invisible in the
Project window until the next unrelated import.

## Governs: Editor/SorollaSetup.cs (SorollaSetup.CopyLinkXmlToAssets)

<summary>
    Copy link.xml from package to Assets/ for IL2CPP code stripping protection.
    Unity does NOT auto-include link.xml from UPM packages, so we must copy it.
</summary>

## Governs: Editor/SorollaSetup.cs

<summary>
    Ensures EDM4U Gradle template mode on every domain reload.
    Separate from SorollaSetup to avoid the one-time setup gate — EDM4U may load
    after SorollaSetup runs on first import, causing a race condition where the
    bundled Gradle 5.1.1 is used instead of Unity's Gradle (Java 17+ incompatible).
    This is idempotent (checks before setting) so running every reload is safe.
</summary>

## Governs: Editor/SorollaWindow.cs (SorollaWindow)

<summary>
    The Palette SDK window: ONE window, curated for studios.
    This class is the shell only - lifecycle, layout composition, and the validation run. What the
    window SHOWS lives in the view layer (<see cref="ReadinessSectionView"/>,
    <see cref="ConfigInputsView"/>, <see cref="VendorStatusProbe"/>).
    There is deliberately no second, deeper "internal" window. Sorolla's own SDK validation reads the
    canonical Copy Report export, which renders every gate including the ones this window filters out
    of view, so a second EditorWindow would only have been a second thing to keep in sync.
</summary>

## Governs: Editor/SorollaWindow.cs (SorollaWindow.MenuItem)

<summary>Opens full-window with no tab strip (matching the AppLovin Integration Manager's
presentation) - a utility window, not a dockable one. ShowUtility() is what drops the tab chrome;
the accepted trade-off is that the window is not dockable. Single open path for the whole SDK:
focus the existing instance instead of ever spawning a second one.</summary>

## Governs: Editor/SorollaWindow.cs (SorollaWindow.PollValidatorInputs)

<summary>
    Re-validates when a validator input changes - build target, mode, or a file in the tracked
    list. Polled rather than event-driven because Unity offers no reliable in-session
    notification for the active build target. Throttled to once a second.
</summary>

## Governs: Editor/SorollaWindow.cs (SorollaWindow.CreateGUI.ContentPadding)

Content padding is applied to the header (unscrolled) and to the ScrollView's
contentContainer specifically, NOT to rootVisualElement or the ScrollView itself:
contentContainer is the actual scrolled element, separate from the scrollbar chrome, so the
scrollbar stays flush to the window edge while the content gets inset.

## Governs: Editor/SorollaWindow.cs (SorollaWindow.WatchConfigForRevalidation)

<summary>Re-runs validation whenever the config asset changes, so every check that reads the
config (Adjust sandbox mode, verbose logging, tokens, ad units) updates as the studio edits it.
Without this, editing a value left the row that grades it showing a snapshot taken when the window
opened - stale in BOTH directions, including a green "sandbox off" row over a config with sandbox
on. It replaces the per-control refresh callbacks those rows used to lack.
Installed ONCE, on the never-cleared root: a tracker on the rebuilt readiness container would be
re-installed by the very refresh it triggers, and any initial-sync fire would then loop forever.</summary>

## Governs: Editor/SorollaWindow.cs (SorollaWindow.ScheduleRevalidation)

<summary>Coalesces a burst of config edits into one validation pass on the next editor tick.
RunBuildValidation also runs the auto-fixers, which are idempotent, so a pass triggered by a
fixer's own write settles instead of ping-ponging.</summary>

## Governs: Editor/SorollaWindow.cs (SorollaWindow.RunBuildValidation)

<summary>Runs every auto-fix, then every check, then re-renders. The auto-fix pass is the ONLY
place the SDK writes to the project; nothing in the view layer may mutate anything.
Guards a destroyed window here rather than at each call site: three paths reach this through
EditorApplication.delayCall (mode switch, package install, config edit) and the window can be
closed before any of those ticks fire.</summary>

## Governs: Editor/SorollaWindow.cs (SorollaWindow.OnPlayModeStateChanged)

<summary>A cleared/rebuilt VisualElement doesn't repaint itself, so play-mode entry/exit is an
explicit rebuild trigger: it changes the enabled state of every Install button and of the hero's
mode switch.</summary>

## Governs: Editor/UmpDependencies.xml (dependencies)

Google UMP for Sorolla SDK, resolved by EDM4U.
Palette shows the Google consent form itself, with AppLovin's consent flow disabled, and
AppLovin only adds UMP to its own dependencies while that flow is enabled. Versions match
the ones the AppLovin MAX plugin pins for its UMP integration.

## Governs: Editor/ValidatorInputs.cs (ValidatorInputs)

<summary>
    A best-effort fingerprint of the inputs the validators read. The window compares it on a timer
    and re-validates when it moves, so an edit to a listed input refreshes the report without the
    studio pressing anything. It is not a staleness guarantee: an input not in the list below moves
    nothing, so a report can still describe state that changed somewhere unlisted.
    Cost is a build-target read, a mode read, and a stat per path - polled at most once a second.
</summary>

## Governs: Editor/ValidatorInputs.cs (ValidatorInputs.Inputs)

<summary>Every file the Build Health checks read, project-relative. A check that starts reading a
new file adds it here; nothing else about freshness needs touching.</summary>

## Governs: Editor/ValidatorInputs.cs (ValidatorInputs.Fingerprint)

<summary>
    Changes whenever anything a check reads changes. Missing files contribute a stable "absent"
    value, so a file APPEARING moves the fingerprint exactly like an edit does.
</summary>

## Governs: Editor/ValidatorInputs.cs (ValidatorInputs.Fingerprint.keystore)

The keystore is configured rather than fixed, so its path is resolved instead of listed.
