# Runtime/Diagnostics

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Runtime/Diagnostics/InputSystem/AssemblyInfo.cs (assembly)

Forces IL2CPP to keep this assembly even though nothing references it directly — the backend
self-registers via [RuntimeInitializeOnLoadMethod]. Without this the linker strips the assembly
on device builds, so the diagnostics console never receives touch input (works in the Mono
editor, fails on device). Mirrors the adapter assemblies' stripping protection.

## Governs: Runtime/Diagnostics/InputSystem/SorollaDebugMenuInputSystemModuleFactory.cs

Registers the Input System UI module factory the same way SorollaDiagnosticsInputSystemBackend
registers its touch/keyboard backend: Sorolla.Runtime cannot reference Unity.InputSystem
directly, so this gated assembly hands over a delegate at load time.

## Governs: Runtime/Diagnostics/QaBridge/QaActionRegistry.cs (QaActionRegistry)

<summary>
    The single QA action registry. The on-screen debug menu renders its ordered catalog and the
    bridge exposes the same actions over <c>POST /qa/exec</c>, so both invoke the exact same code.
    Actions are parameterless delegations to existing SDK surfaces; the delegate signature accepts
    an args bag without exposing any additional action surface.

    Actions MUST be invoked on the Unity main thread (the bridge drains exec on its Update pump).
</summary>

## Governs: Runtime/Diagnostics/QaBridge/QaActionRegistry.cs (QaActionRegistry.DoShowRewarded)

Generic SDK actions. Ad and consent actions drive SDK/MAX mechanics and are recorded via the
ads/vitals diagnostics paths (they do not touch the game-integration health counters). The
event-generating actions run inside a test-action scope and carry the QA tag, so they are
excluded from health counters and filterable for Firebase.

## Governs: Runtime/Diagnostics/QaBridge/QaActionRegistry.cs (QaActionRegistry.DoResetConsent.RecordEventDispatch)

Google UMP's privacy options form, the same call behind open_privacy_options: the tester
changes the stored answer there, so re-testing a consent scenario needs no reinstall (only
iOS ATT still does). It re-opens where UMP requires privacy options (consent regions); it
does not clear the stored answer. reset_consent records a distinct marker so a QA run can
tell a consent re-test apart from a settings-screen privacy-options open.

## Governs: Runtime/Diagnostics/QaBridge/QaBridgeServer.cs (QaBridgeServer)

<summary>
    QA-only loopback HTTP bridge. Serves <c>GET /qa/snapshot</c> (structured SDK state) so a
    QA agent asserts on JSON instead of grepping device logs. Reached over a USB
    forward (<c>adb forward</c> / usbmux). Binds 127.0.0.1 only, never 0.0.0.0, so it never
    trips the iOS Local Network prompt and is not reachable off-device.

    Trusted-studio support surface: compiled into ALL builds and auto-started in Editor,
    development, and release builds. Both endpoints are passwordless. The loopback bind blocks direct
    LAN access, but device loopback is device-global: another app/process on the device can connect; a
    host computer needs USB forwarding. Treat snapshot output as potentially readable and do not widen
    it. A shared PIN for mutating <c>/qa/exec</c> may be added later (see <see cref="HandleRequest"/>);
    none exists today.

    Threading: HttpListener callbacks run on worker threads. They validate and read the bounded
    transport request, then enqueue a parsed request. Unity/SDK reads and action dispatch happen on
    the main thread in <see cref="Update"/>.
</summary>

## Governs: Runtime/Diagnostics/QaBridge/QaBridgeServer.cs (QaBridgeServer.LoopbackPrefix)

Both loopback prefixes are registered so the agent/studios can curl either host: HttpListener
rejects a request whose Host header does not match a prefix ("127.0.0.1" alone returns 400 to
`curl localhost:8765`, the documented command). "localhost" resolves to the loopback adapter,
so this stays loopback-only - it never binds 0.0.0.0 and never trips the iOS Local Network prompt.

## Governs: Runtime/Diagnostics/QaBridge/QaBridgeServer.cs (QaBridgeServer.OnContext)

Re-check after the StopServer drain window: if teardown already ran, this context would
otherwise be enqueued and never drained (Update early-returns once !_running). Abort it.

## Governs: Runtime/Diagnostics/QaBridge/QaBridgeServer.cs (QaBridgeServer.Update.UpdatePolling)

Drive the diagnostics identifier-refresh poll from the bridge's own runner so the
snapshot stays current even when the on-screen console is closed.

## Governs: Runtime/Diagnostics/QaBridge/QaBridgeServer.cs (QaBridgeServer.HandleRequest.path)

No auth gate by design: reads are reachable from another
app/process on the device, or from a host after USB forwarding. Do not re-add a per-request
password here.

Mutating surface. Reads above are deliberately open; if the accepted mutation risk of an
open /qa/exec ever needs closing, a single shared PIN check goes HERE (one rule, not a
per-game secret). No such PIN exists today - exec is open like the reads.

## Governs: Runtime/Diagnostics/QaBridge/QaBridgeServer.cs (QaBridgeServer.HandleExec)

Fire-and-ack: parse the action, dispatch it on the main thread, reply immediately. The snapshot
is the single source of truth for the outcome (no blocking, no completion sources, no timeout).

## Governs: Runtime/Diagnostics/QaBridge/QaBridgeServer.cs (QaBridgeServer.HandleExec.TryInvoke)

Receipt for every exec, accepted or refused. Without it a bridge-triggered ad or consent reset
is only attributable from the NEXT snapshot's test_* counters, which makes an agent action and a
human action look identical in the console stream while both are in flight.

## Governs: Runtime/Diagnostics/QaBridge/QaBridgeServer.cs (QaBridgeServer.TryRejectBody)

The loopback bind already gates the bridge (passwordless by design); this only bounds what the exec parser will read.
An undeclared length (chunked transfer-encoding) is refused with 411 so it is not conflated with
an oversized body; a declared length over the cap is refused with 413. Returns true (and has
already written the response) when the request was rejected.

## Governs: Runtime/Diagnostics/QaBridge/QaBridgeServer.cs (QaBridgeServer)

POST /qa/exec body shape. args is intentionally not deserialized: the generic
actions are parameterless, and JsonUtility ignores the unparsed "args" object.

## Governs: Runtime/Diagnostics/QaBridge/QaJson.cs (QaJson)

<summary>
    Minimal hand-rolled JSON writer for the QA bridge snapshot. No external dependency
    (Newtonsoft exists in games but is not assumed in the SDK). The snapshot is a fixed,
    known shape, so callers append members directly and manage commas with
    <see cref="Comma"/>; that keeps optional/conditional fields safe without a tree model.
</summary>

## Governs: Runtime/Diagnostics/QaBridge/QaSnapshot.cs (QaSnapshot.WriteJson.StringMember)

The SAME verdict the overlay's Report pane shows, so an agent reading the bridge and a human
reading the phone never disagree. Stable machine token: failing | action_needed | not_proven | pass.

## Governs: Runtime/Diagnostics/QaBridge/QaSnapshot.cs (QaSnapshot.WriteBuild)

Build identity (review C4-03): lets an Editor consumer confirm the snapshot came from the game and
build it expects. `mode` stays at the top level; this block adds the discriminating identity.

## Governs: Runtime/Diagnostics/QaBridge/QaSnapshot.cs (QaSnapshot.WriteConsentSignals.SignalValue)

Until consent resolves the four signals are not yet known; report "unknown" rather
than a misleading granted/denied so a relaunch-persistence gate reads honest state.

## Governs: Runtime/Diagnostics/QaBridge/SorollaQaState.cs (SorollaQaState)

<summary>
    Plain data snapshot of SDK state for the QA bridge, captured on the Unity main thread by
    <see cref="SorollaDiagnostics.CaptureQaState"/> and serialized by <see cref="QaSnapshot"/>.
    Holds only values the SDK already tracks (no ad-adapter changes) so the snapshot stays out
    of Adapter Endpoint Review scope. Strings are the display-formatted values diagnostics
    already produces (sensitive keys masked), so serialization is trivial and PII-free.
</summary>

<summary>The folded Vitals verdict token (failing | action_needed | not_proven | pass) - the SAME
verdict the overlay's Report pane renders. Stamped by <see cref="QaSnapshot.Build"/>, not by the
capture itself (the verdict reads the captured state, so computing it inside the capture would
recurse). Null when nobody stamped it, and serialized as "unknown" - never as a pass.</summary>

Build identity (review C4-03/08): binds a snapshot to the exact game/build so a wrong-game or
wrong-binary snapshot cannot satisfy device readiness. Emitted under "build" in the snapshot JSON.

Per-key served values: union of keys Firebase knows and registered in-app defaults.
Lets a release-build QA pass verify a console change reached the device without Debug.Log.

Adapters (status strings; enums can grow a "failed" state later without re-keying gates)

Scenario provenance (C2): AttachPurchaseTracking ran this session (wired or skipped). A device reader
uses this to FAIL a not-wired result only AFTER the wiring scenario was actually attempted.

## Governs: Runtime/Diagnostics/SorollaCoverageLedger.cs (SorollaCoverageFact.AdjustPurchaseVerification)

<summary>Adjust answered the purchase-verification call for a tracked purchase. ANY answer proves
the wiring, including the deterministic sandbox environment mismatch.</summary>

## Governs: Runtime/Diagnostics/SorollaCoverageLedger.cs (SorollaCoverageLedger)

<summary>
    Per-build coverage ledger: coverage a tester already proved on THIS build survives a relaunch.
    Before this, every force-quit reset progression/economy/ads to TO DO, asking the studio to redo
    paths that cannot all be exercised in one launch anyway.

    Deliberately the smallest mechanism that works: one PlayerPrefs string, "identity|bits". The
    identity is the build's own runtime-readable fingerprint (app version, Unity's per-build GUID, SDK
    version), so ANY rebuild - including one after an SDK repin - starts from an empty ledger. There is
    no expiry and no invalidation beyond that mismatch: a stored fact either belongs to this exact
    build or it is ignored outright.
</summary>

## Governs: Runtime/Diagnostics/SorollaCoverageLedger.cs (SorollaCoverageLedger.Load.LastIndexOf)

"identity|bits" - the identity itself contains '|', so split off the LAST field only.

## Governs: Runtime/Diagnostics/SorollaDebugMenuLauncher.cs (SorollaDebugMenuLauncher.TapUnlockGesture.MaxSecondsBetweenTaps)

<summary>Allowed gap between two consecutive taps. Measured tap-to-tap rather than from the
first tap, so five taps at a relaxed pace always count - the whole-sequence window used to
expire mid-gesture on anyone not tapping fast.</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Diagnoses.cs (SorollaDiagnostics)

Adjust app token is a required Full-mode fact the pre-build report grades red - this row is
the runtime mirror of that same fact, for a dev-build session where no report was read.
Builds are never withheld over it (2026-08-05): the red row is a launch blocker, not a build
blocker.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Diagnoses.cs (SorollaDiagnostics.FacebookGenericFailureDiagnosis)

Generic FB probe failure where the platform IS registered (or platform status is unknown,
e.g. offline) - the ladder's later rungs (device clock/TLS, network path, credentials) are
real causes the SDK cannot distinguish from inside the app. Named honestly as the boundary,
per the fb-failure-triage.md ladder and the WHY/SIGNAL/FIX honesty rule (spec 3): a fact the
SDK cannot verify never gets an invented single cause.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Diagnoses.cs (SorollaDiagnostics)

The single most common Fail this menu will ever show: FirebaseCoreManagerImpl reports
"Firebase native library not available in Editor..." on literally every editor playmode
session (no native Firebase binary in the Editor), which is a completely different fact
from the same class of message on a real device build (missing config file / bad project
setup). Distinguishing them here means editor testers stop reading this as a real failure.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Diagnoses.cs (SorollaDiagnostics.FirebaseConfigPath)

Names only the config file for the platform this build IS (2026-07-23 platform-scoping pass):
pointing an iOS tester at google-services.json sends them to check a file their build never reads.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.EventLog.cs (SorollaDiagnostics.UpdateEventAggregate)

Bounded: once the distinct-name cap is hit, stop adding new names. The recency ring still
carries the newest events, so a runaway custom-event name space can't grow this unboundedly.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.MenuFacts.cs (SorollaDiagnostics)

Facts for the UI Toolkit debug menu overlay (debug-menu overhaul, phase 2). Kept in the
diagnostics layer - the source of truth per the standing brief - never computed in the
overlay itself, which stays display-only. Reuses CaptureQaState() (the same struct the QA
bridge and "Copy SDK state" serve) instead of re-deriving consent/event facts, so the menu's
coverage line and the bridge snapshot cannot drift apart.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.MenuFacts.cs (SorollaDiagnostics.IsCoverageThin)

<summary>
    Is the evidence behind an all-green report too thin to call it proved? Read straight off the
    TEST YOUR GAME rows: every applicable row that is still TO DO makes the build NOT PROVEN, and
    a row that is not applicable is not shown and owes nothing. One derivation for both, so the
    matrix a studio reads and the verdict it gets can never disagree.
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.MenuFacts.cs (SorollaDiagnostics.ComputeMenuHealthCounts)

<summary>
    Verdict/count-strip counts (spec 2.1.1/2.1.2). Matches the existing IMGUI console's
    "Required" convention (<see cref="DrivesHealth"/>): Observed rows (session activity
    counters) inform the Issues tab but do not flip the header verdict, same as today.
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.MenuFacts.cs (SorollaDiagnostics.BuildCoverageMatrixRows)

<summary>
    Coverage matrix rows for the Overview tab. ONLY derived from snapshot facts the bridge already
    serves (CaptureSnapshot/CaptureQaState) - never the release-gate definitions, which stay Sorolla-side. Never
    claims a gate "passed"; each row is an exercised/not-exercised fact plus, when not exercised, a
    how-to-trigger hint.
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.MenuFacts.cs (SorollaDiagnostics.BuildCoverageRows)

<summary>
    The ONE list of things this game still owes evidence for. A row exists only when the capability
    behind it is part of THIS game (2026-07-23): a Prototype game with no optional packages owes
    exactly one row - progression. Every row here votes: still TO DO means NOT PROVEN, which is why
    nothing that a studio cannot machine-complete may be added to this list.
</summary>

Consent belongs to the mediation stack: without MAX there is no CMP flow to resolve.

One format proves nothing about the other: each configured unit id is its own mediation
chain, so each configured format owes its own completed ad. A format with no unit id for
the active platform is not part of this build and gets no row.

A verified purchase completes this, and so does the deterministic environment mismatch a
sandbox purchase gets - that answer proves the call round-tripped. A REJECTED verification
does not: the row stays owed and points at the issue row carrying the fix.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.MenuFacts.cs (SorollaDiagnostics.CaptureCoverageInputs)

<summary>Reads the live session facts the row list needs. Kept apart from the row list itself so
the rows stay a pure function of stated facts (and so tests state them directly).</summary>

Coverage is per BUILD, not per launch: a path proved earlier on this same build stays proved
across a force-quit (a studio cannot exercise every path in one session). A rebuild starts over.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.MenuFacts.cs (SorollaDiagnostics.CaptureCoverageInputs.IsNullOrEmpty)

Only the ACTIVE platform's unit ids: a game shipping Android with no iOS units owes no
iOS-format evidence (.Current already resolves per build target).

## Governs: Runtime/Diagnostics/SorollaDiagnostics.MenuFacts.cs (SorollaDiagnostics.VerificationCoverage)

<summary>
    What Adjust's answer proves. A verified purchase does, and so does the deterministic
    environment mismatch a sandbox purchase gets back - that answer means the call round-tripped,
    which is the whole claim of the row. A rejection or an unknown status proves nothing and
    leaves the requirement owed; the Activity row carries the failure and its fix.
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.MenuFacts.cs (SorollaDiagnostics.Cell)

<summary>The cell text for a proved row: this launch's own numbers when it saw the fact, otherwise
a plain statement that an earlier launch on this same build proved it (the session counters would
read zero and make a DONE row look wrong).</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.MenuFacts.cs (SorollaDiagnostics.SessionCoverageFacts)

One observed flow proves the economy family dispatches; earn-without-spend is normal player
behavior, not missing coverage (minimum-evidence rule: earn-only owes no spend test).

## Governs: Runtime/Diagnostics/SorollaDiagnostics.MenuFacts.cs (SorollaMenuMatrixRow)

<summary>
    One TEST YOUR GAME row: a thing this build still owes evidence for, or has proved. Every row the
    studio can see is machine-completable and votes in the verdict - permanent "go check a dashboard"
    reminders were removed 2026-07-23 (they could never turn DONE, so they either sat in the list
    forever or, worse, had to be exempted from the verdict, which is the drift this row list exists
    to prevent).
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Rows.cs (SorollaDiagnostics.BuildRows.facebookValidated)

Readiness is gated on the managed Graph validation probe, not init alone. Init completing
only flips FacebookInitialized; the probe is what confirms the app credentials actually work.
Until the probe records Ready, Facebook stays Waiting, so a pending or never-returning probe
(offline, or a VPN/ad-blocker/private-DNS blocking the Graph domain) cannot false-green the row.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Rows.cs (SorollaDiagnostics.BuildRows)

App Tracking Transparency exists only on iOS. Off-iOS the bridge answers a constant
"Authorized", so this row used to render on Android as a green fact about a prompt that can
never appear there (2026-07-23 platform-scoping pass). Vitals reports the platform it runs on.

Economy is one integration family with two optional flows: a single observed flow already
proves dispatch, and earn-without-spend is normal player behavior (hungrysnake 2026-07-14
false-warn on a live green game). Zero activity stays Info; never Warning.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Rows.cs (SorollaDiagnostics.ModeSeverity)

Prototype mode is a first-class RELEASE path (prototypes ship for FB UA tests; MAX/Adjust
are Full-mode-only by design). The only mode failure detectable on-device is mode UNKNOWN
(config missing) - a wrong-mode-for-this-game mismatch needs the game's intended mode,
which lives in the publisher roster / QA-expectations asset, not in the build.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Rows.cs (SorollaDiagnostics.AdjustRuntimeSeverity)

Adjust v5 has no init callback; treat the post-init state as "verifying" until a
real Adjust getter callback proves the native SDK is reachable (DR-49).

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Rows.cs (SorollaDiagnostics.AttState)

<summary>
    The ATT row's severity, plus whether the status is a tracking DENIAL (denied or restricted).
    A user's privacy choice is never a studio issue, so a denial is Info, not a warning - but it is
    the one status a tester needs explained, so it still carries the WHY/SIGNAL/FIX depth.
    iOS-only, like the row it feeds and the prompt it describes.
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Rows.cs (SorollaDiagnostics.AdvertisingIdSeverity)

A zeroed advertising id is a USER opt-out artifact on both platforms, not a defect the studio
can act on - Info, never Fail (it also used to flap red/amber across the 4s fetch window).

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Rows.cs (SorollaDiagnostics.PurchaseVerificationSeverity)

<summary>
    What Adjust actually answered for a tracked purchase. Four states, because "a callback arrived"
    and "verification succeeded" are different facts and only the first one is cheap to observe:
    treating any answer as proof let a genuine failure (missing purchase details, unknown status)
    complete the purchase-verification requirement.
    The environment mismatch is deliberately NOT a failure: a sandbox StoreKit purchase verified
    against Adjust's production environment returns it deterministically, and it proves the call
    round-tripped, which is exactly what the requirement asks. The row says so rather than
    claiming a verified purchase.
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Rows.cs (SorollaDiagnostics)

<summary>The row detail, with the environment mismatch spelled out - the raw vendor code alone
reads like a failure to anyone who has not memorised it.
"Not observed" is ambiguous when consent denial is the reason nothing was attempted: the
verification call never happens because ConsentCoordinator disables Adjust from the same
ad-storage decision it records here. Derived at render time from the two existing owners
(the capability and the recorded consent signals) rather than recorded as new state, so
nothing races the adapter-outcome writer.</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Rows.cs (SorollaDiagnostics.AddSdkWarningsRow)

Firebase's own "not available" message is the single most common Fail this menu ever
shows (every editor playmode session, no native lib) and is a completely different fact
from the same wording on a real device build (missing config file) - see
FirebaseUnavailableInEditorDiagnosis / FirebaseUnavailableOnDeviceDiagnosis.

Bug found in my own verification pass (phase-5 checkpoint 2, live device-vs-editor state
check): the row's stored Detail text is the SHORT form ("Firebase native library not
available"), not the fuller log-line wording ("...not available in Editor. This does not
affect..."), so a detail.Contains("in Editor") string match never matched and every Fail
silently fell into the DEVICE-build diagnosis - shown live in the Unity EDITOR, an honesty
violation (guessing a config-file cause that doesn't apply). Fixed to key on
Application.isEditor directly instead of re-deriving it from message text.
<summary>
    The SDK-warnings row. A warning the SDK can DIAGNOSE gets the real WHY/SIGNAL/FIX at this
    producer (the "no unknown fix" rule) - starting with the one pattern seen live: a game reading a
    remote-config key that exists in neither the console nor the registered in-app defaults. An
    undiagnosed warning keeps the generic shape and routes to Sorolla.
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Rows.cs (SorollaDiagnostics.FacebookFailureDiagnosis.code)

The adapter already types this outcome; re-deriving it from the detail wording made the
message text a third source of truth for a fact the snapshot carries directly.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Snapshot.cs (SorollaDiagnostics.AttForSnapshot)

Builds the QA bridge snapshot model. MUST run on the Unity main thread: it reads Palette
surfaces (consent, ATT), PlayerPrefs/SharedPreferences (IABTCF), and the bridge arm state.
<summary>
    App Tracking Transparency status, or null off iOS (2026-07-23 platform-scoping pass). The ATT
    bridge answers a constant "authorized" on every other platform, so reporting it there stated an
    iOS-only fact about a build that can never prompt for it. Null rather than an omitted member:
    the JSON keeps its shape, and a reader sees an explicit "no value" instead of a plausible one.
    Moves in lockstep with the ATT row in the Vitals overlay - the two frontends must show the same
    state.
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Snapshot.cs (SorollaDiagnostics.FacebookAdapterStatus.AdapterStatusForSnapshot)

"ready" only when the Graph validation probe recorded Ready (AdapterStatusForSnapshot
returns it). Init completing alone (FacebookInitialized) is NOT enough: a pending or
never-returning probe reads "waiting", and a failing one reads "failed"/"warning".

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Verdict.cs (SorollaVitalsVerdict)

<summary>
    The ONE runtime Vitals verdict (2026-07-20 studio-UX simplification). Before this, three UI sites
    rebuilt the same fail/warn/wait thresholds inline and each could drift; the verdict now lives here,
    with the presentation layers reading it. It also folds in the coverage-thin flag, because the
    honest answer to "all rows green but this session exercised nothing" is NOT PROVEN, never green.
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Verdict.cs (SorollaDiagnostics.ComputeVerdict)

<summary>
    Folds the health counts and the session-coverage flag into one verdict. Fail-closed by
    construction: a FAIL outranks everything, and an all-green report over a session that exercised
    nothing resolves to <see cref="SorollaVitalsVerdict.NotProven"/> - green requires both.
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Verdict.cs (SorollaDiagnostics.OwnerOf)

<summary>
    Who owns a row. Deliberately a group-level mapping plus a tiny name-override list rather than a
    field on <see cref="SorollaDiagnosticRow"/>: the row struct is constructed from ~60 sites, and a
    new required field there is 60 chances to get ownership wrong. UNKNOWN groups default to
    Sorolla - fail-closed, so a row added later lands in "send to Sorolla" instead of vanishing from
    a studio's report.
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.Verdict.cs (SorollaDiagnostics.OwnerOf.Group)

Boot is SDK bring-up (Sorolla's), EXCEPT the mode row - which is the studio's SorollaConfig.

Red flags are SDK complaints, so they default to Sorolla - but once a producer has DIAGNOSED
one as the game's own configuration (e.g. a remote-config key that exists nowhere), the fix is
the studio's and the row belongs in their list, not in "send to Sorolla".

## Governs: Runtime/Diagnostics/SorollaDiagnostics.cs (SorollaDiagnostics.SorollaEventAggregate)

Per-name event aggregation (count + last params). The 40-entry ring evicts boot events
(first_open, consent_resolved) during a normal play session; this map is what makes ONE
end-of-run snapshot sufficient. Bounded by distinct name count (the event taxonomy is curated).

## Governs: Runtime/Diagnostics/SorollaDiagnostics.cs (SorollaDiagnostics.QaTestEventParam)

Reserved param key marking an event as QA/test-fired, injected by the console/bridge test
actions. Flows to Firebase via the existing param plumbing (production-data hygiene on RC
builds: tagging is the only thing separating test traffic from real players), and excludes
the event from the game-integration health counters. GameAnalytics progression/economy/design
APIs are schema-fixed and cannot carry it, so GameAnalytics test events stay untagged (DR-33).

## Governs: Runtime/Diagnostics/SorollaDiagnostics.cs (SorollaDiagnostics.s_selfEventNames)

SDK-self custom events (DR-60): the SDK emits these itself, so they must never green the
game-integration Activity rows. Excluded from the custom-event health counter; still logged
and aggregated for visibility.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.cs (SorollaDiagnostics)

Depth of the current QA/test-action scope (console/bridge). While > 0, dispatched progression/
economy/custom events are excluded from the game-integration health counters. Relies on the
test action dispatching synchronously (post-init, the normal QA case); a pre-init test event
would flush outside the scope. Main-thread; guarded by s_lock.

Whether Palette.AttachPurchaseTracking ran this session AT ALL (wired, or skipped on null/duplicate) -
scenario provenance (C2): distinguishes "store-init scenario not run" from "ran but not wired", so a
parsed not-wired result AFTER the scenario ran can FAIL instead of collapsing to INCOMPLETE.

Resolved GA4/Firebase consent-mode signals, recorded by the Palette consent-propagation
layer (NOT inside an adapter, to stay out of Adapter Endpoint Review scope). Surface only;
they do not drive adapter behavior.

## Governs: Runtime/Diagnostics/SorollaDiagnostics.cs (SorollaDiagnostics.RecordDuplicatePurchase)

<summary>
    A purchase the dedup ledger dropped as a duplicate. Recorded DIRECTLY at the drop site: the old
    log sniff looked for "duplicate transactionId", which the drop site never logs, so the counter
    could never fire.
</summary>

## Governs: Runtime/Diagnostics/SorollaDiagnostics.cs (SorollaDiagnostics.RecordAdRevenue)

Records a forwarded ad-revenue impression. Drives the Vitals "Ad revenue" row directly so
it reflects real dispatch regardless of log verbosity (the old "TrackAdRevenue:" log-sniff
only fired on Verbose/debug builds, so release builds always read "No revenue callback
observed") and regardless of which revenue vendors are installed (DR-09).

MAX reports fullscreen revenue off the main thread; the event log reads the Unity clock.

## Governs: Runtime/Diagnostics/UITK/Resources/SorollaDebugMenuRuntime.uss (.sorolla-debugmenu-root)

Runtime-safe design tokens for the UI Toolkit debug menu overlay (spike, phase 1). Values are
the EXACT tokens from the approved design source (the "Sorolla Vitals Mobile" mockup),
distilled into a design-token spec during the 2026-07 debug-menu mockup pass -
these supersede the earlier "seed from editor tokens.uss" placeholder colors; the editor sheet
is expected to converge toward these later, not the other way around. This sheet is deliberately
standalone: it must load and render with zero project setup, so it does not @import the editor
stylesheet (which lives outside any Resources folder and is not guaranteed to ship at runtime).
Phase 1 only wires the shell/header/tabs; row/badge/console/action tokens below are captured
now (verbatim from the token doc) so phase 2+ can consume them without re-deriving values.

NOT position:absolute here: this class is applied to UIDocument.rootVisualElement itself,
which UI Toolkit already stretches to fill the panel by default (100% width/height, no
positioned ancestor to resolve offsets against). Overriding it to absolute produced a NaN-sized
layout (confirmed via execute_script inspection: root resolvedStyle was NaNxNaN, hence the
blank screenshot during the first verification pass) - explicit 100%/flex column is the fix.

## Governs: Runtime/Diagnostics/UITK/Resources/SorollaDebugMenuRuntime.uss (.sorolla-debugmenu-header)

section header bg #141922, close enough for header band

## Governs: Runtime/Diagnostics/UITK/Resources/SorollaDebugMenuRuntime.uss (.sorolla-debugmenu-header-row)

Vertical rhythm between header blocks tightened to ~8-9px at reference scale (team-lead tier-2
ruling): the header was reading ~31% of screen height vs the mockup's ~22%, and stacked
margin-bottoms across 5 blocks (badge row / count strip / context / coverage) compounded past
the mockup's tighter spacing.
flex-wrap (tier-2 fix, portrait header-overlap bug): at the true 392pt-wide phone reference,
verdict badge + title + "Legacy console" + "Close" (4 elements - 2 more than the approved
mockup, which only has one close affordance; Legacy console is our own phase 2-4 scope
addition) don't fit one row. Without wrap the row doesn't grow taller to fit, so the title
label's painted text overlapped the badge instead of any element visibly overflowing -
found via a real portrait 1080x1920 capture. flex-wrap lets the buttons drop to their own
line instead of colliding with the badge/title.

## Governs: Runtime/Diagnostics/UITK/Resources/SorollaDebugMenuRuntime.uss (.sorolla-debugmenu-badge)

Verdict badge: 9px dot + 15px/800 word, padding 7x14, radius 8, 1px border (token doc). Dot is a
fixed-size rounded VisualElement added alongside the label, not a unicode glyph, so it renders
identically across platforms.

## Governs: Runtime/Diagnostics/UITK/Resources/SorollaDebugMenuRuntime.uss (.sorolla-debugmenu-context-line)

width:100% + white-space:normal (not just one or the other) - a Label with no explicit width
sizes to its own intrinsic (unwrapped) text width in some UITK layouts regardless of white-space,
so wrapping never kicks in without an explicit width to wrap against. Found live at 1920x1080
(context/coverage text overflowing the panel edge instead of wrapping) even after white-space
alone was set.

## Governs: Runtime/Diagnostics/UITK/Resources/SorollaDebugMenuRuntime.uss (.sorolla-debugmenu-content)

Tier-3 fix (Arthur, phase 6 fix round): right padding lives ONLY on .sorolla-debugmenu-issues-
scroll below, not here - every tab pane wraps its content in a ScrollView using that class, so
stacking padding-right on both this container AND the scroll (16px + 22px = 38px) is what
produced the overshot right margin he flagged. Left/top/bottom stay here since nothing else
adds to those edges.

## Governs: Runtime/Diagnostics/UITK/Resources/SorollaDebugMenuRuntime.uss (.sorolla-debugmenu-issues-scroll)

padding-right reserves a gutter so the vertical scrollbar (drawn inside the ScrollView's own
box) doesn't sit on top of row text - found via visual QA against mockup 01, where row detail
ran under the scrollbar thumb. Punch list item 1 (Arthur, phase 6): 14px read as the scrollbar
riding right against row content. Tier-3 correction (Arthur, phase 6 fix round): the first fix
(22px HERE stacked on top of .sorolla-debugmenu-content's own 16px right padding) overshot to a
38px total right margin, visibly unbalanced vs the 16px left gutter. .sorolla-debugmenu-content
no longer contributes right padding (see above) - this 16px is now the ONLY right padding, and
it matches the left gutter exactly; the thumb (below) sits inside it via its own left margin.

## Governs: Runtime/Diagnostics/UITK/Resources/SorollaDebugMenuRuntime.uss (.sorolla-debugmenu-issues-scroll .unity-scroller--vertical)

No default widget chrome may survive (standing rule): the default UITK vertical scroller reads
as an unfinished desktop-app scrollbar (thick track, arrow buttons, grey chrome). Restyled to a
thin token-colored thumb with no track/arrows, matching the design source's own scrollbar spec.

## Governs: Runtime/Diagnostics/UITK/Resources/SorollaDebugMenuRuntime.uss (.sorolla-debugmenu-issue-detail)

Ellipsis truncation needs all three of these (UITK, not one shorthand); flex-shrink + min-width:0
is required or a flex child never shrinks below its text's natural width and overflow/ellipsis
never kicks in - found via visual QA against mockup 01, where the old `flex-grow:1` alone let
long detail strings run under the chevron/scrollbar instead of eliding.

## Governs: Runtime/Diagnostics/UITK/Resources/SorollaDebugMenuRuntime.uss (.sorolla-debugmenu-matrix-card)

Coverage matrix card (spec item 3): a plain rows-in-a-card layout, not the collapsible-section
chrome the old grouped list used - this card never collapses.

## Governs: Runtime/Diagnostics/UITK/SorollaDebugMenuEventSystemFactory.cs (SorollaDebugMenuEventSystemFactory)

Mirrors the SorollaDiagnosticsInput registration pattern: Sorolla.Runtime cannot reference
Unity.InputSystem directly (the package may not be installed), so the InputSystem-gated
assembly (Sorolla.Runtime.InputSystem) registers a factory delegate here at load time.
Legacy input needs no such indirection - UnityEngine.EventSystems.StandaloneInputModule
ships with com.unity.ugui, already an unconditional package dependency.

## Governs: Runtime/Diagnostics/UITK/SorollaDebugMenuOverlay.Report.cs (SorollaDebugMenuOverlay.VerdictBadgeClass)

NOT PROVEN shares the amber "issues" treatment on purpose: it is a not-yet, and the one thing
it must never look like is the green pill.

## Governs: Runtime/Diagnostics/UITK/SorollaDebugMenuOverlay.Report.cs (SorollaDebugMenuOverlay.BuildSendToSorollaSection)

Returns null when there is nothing for Sorolla: a studio should never see an SDK section that
only ever says "all good" - it is noise about someone else's work.

## Governs: Runtime/Diagnostics/UITK/SorollaDebugMenuOverlay.Report.cs (SorollaDebugMenuOverlay)

One rule decides BOTH the hero count and what is listed: a row that does not drive the verdict is
never rendered as an issue (a red row nobody counts reads as FAILING while the hero says otherwise -
DR-C4-FIXTHESE), and coverage/TO DO facts live in TEST YOUR GAME, never in FIX THESE.

## Governs: Runtime/Diagnostics/UITK/SorollaDebugMenuOverlay.Report.cs (SorollaDebugMenuOverlay.BuildCopyReportText)

<summary>The one support payload this screen produces: the verdict, what needs attention, and
the full SDK state behind it. A studio sends this, not a choice between two overlapping copies.</summary>

## Governs: Runtime/Diagnostics/UITK/SorollaDebugMenuOverlay.cs (SorollaDebugMenuOverlay.ReportFactsCheckIntervalSeconds)

The report pane is a full tree rebuild, so it is checked once a second and rebuilt only when
the underlying facts moved (mobile perf baseline: never a per-tick rebuild).

## Governs: Runtime/Diagnostics/UITK/SorollaDebugMenuOverlay.cs (SorollaDebugMenuOverlay.ReferenceShortDimension)

The design source (Sorolla Vitals Mobile.dc.html) authors its 11-13px type scale as phone
POINTS on a 392-wide phone frame. ScaleWithScreenSize's width/height blend (`match`) breaks
down on a landscape desktop Game View (1920x1080): matching width scales 1920/392=4.9x but
matching height only scales 1080/852=1.27x, and any blend between them still starves the
type on the height-dominated axis - confirmed too-small live at 1920x1080 even after the
first ScaleWithScreenSize fix. ConstantPixelSize + a manually computed `scale`, driven by
the SHORTER screen dimension, sidesteps the axis-blend problem entirely: a phone reads off
its width, a landscape desktop window reads off its height, and either way the type scale
matches "point size relative to the narrow axis" the way a real phone would render it.

## Governs: Runtime/Diagnostics/UITK/SorollaDebugMenuOverlay.cs (SorollaDebugMenuOverlay.Open)

Very-early calls can occur before the scene is ready for DontDestroyOnLoad.
