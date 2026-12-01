# Tests/Editor

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Tests/Editor/BuildValidatorTests.cs (BuildValidatorTests)

<summary>
    One shared try/catch used to wrap the whole validation pass, so the first check that threw
    ended it: every later check silently never ran, and the exception was attributed to whichever
    row the catch happened to name. A studio saw one unrelated red row and a report missing most
    of its evidence.

    Three properties in one fixture, because the defect was all three at once: the throwing check
    names ITSELF (with its sub-check part, so two thrown findings on a shared row stay
    distinguishable), what it already PROVED before throwing survives, and the checks after it
    still run.
</summary>

## Governs: Tests/Editor/BuildValidatorTests.cs (BuildValidatorTests.RemoveBuildscriptBlock_UnbalancedBraces_ReturnsUnchanged.input)

<summary>
    The machine-local JDK path is deleted from the committed template rather than reported (B-16
    shipped it into version control once). Everything else in the file, including a commented-out
    line the studio wrote, survives untouched - a properties file is line-oriented, so this is one
    exact owned line, not arbitrary Gradle being parsed.
</summary>

## Governs: Tests/Editor/ConsentCoordinatorTests.cs (ConsentCoordinatorTests.TestCase)

--- Full mode (ad module compiled: adsPresent = true) ---
ATT gates only ad_personalization + advertiser_tracking; ad_storage follows GDPR alone.
Undecided EEA (Required / Unknown: UMP not completed) keeps analytics ON - only a confirmed
GDPR Denied turns it off (DR-34), and Denied turns off all four signals regardless of ATT.

--- Prototype mode (no ad module: adsPresent = false) ---
ad_storage / ad_personalization can NEVER be granted; advertiser_tracking still can
(Facebook attribution is not gated on ads being present - the FB-1 regression guard).

## Governs: Tests/Editor/ConsentTcfMappingTests.cs

<summary>
    Truth-table tests for <c>ConsentCoordinator.FromTcfRecord</c>: the GDPR status read from the IAB
    TCF record Google UMP keeps on the device. Only a recorded answer counts as a refusal, and it
    outranks a later "does not apply" (DR-34). A record UMP has not written, or cannot be read, is
    Unknown, never NotApplicable.
</summary>

## Governs: Tests/Editor/FacebookPlatformRegistrationTests.cs (FacebookPlatformRegistrationTests)

<summary>
    The classifier is the single owner of "does this Graph response prove the current platform is
    registered". Before 4.0.3 the Editor and the runtime adapter each carried a copy and they
    disagreed: an app-id-proven body with no supported_platforms field graded red in the Editor
    (4.0.1 trust patch) and yellow on device. Hosting the classifier in the engine-free Health
    assembly is what makes the runtime half reachable from an edit-mode test at all.
</summary>

<summary>
    Graph omits supported_platforms entirely rather than returning an empty list, so absence on a
    body proven to be THIS app means zero platforms registered. This is the case the runtime
    copy graded yellow; it is red now.
</summary>

<summary>
    A response cut short mid-transfer is missing BYTES, not missing PLATFORMS. The parser used
    to hand back the partial object it had built, so a body truncated just before
    supported_platforms looked exactly like an id-proven app with zero platforms and graded
    red on device. Truncation must read as unproven.
</summary>

## Governs: Tests/Editor/FacebookPlatformRegistrationTests.cs (FacebookPlatformRegistrationTests.TruncatedBody_WithMatchingAppId_IsUnverified.TruncatedBody_RightAfterAppId_IsUnverified.TruncatedInsidePlatformList_IsUnverified.TruncatedInsidePlatformList_DoesNotGreenTheListedPlatform)

<summary>
    Graph vocabulary trap: there is no "IOS" value. A correctly-provisioned iOS app registers as
    IPHONE and/or IPAD. Comparing against "IOS" shipped once as a false "platform missing".
</summary>

## Governs: Tests/Editor/FirebaseConfigMatchTests.cs

<summary>
    Fixture tests for the pure Firebase config parser + active-app match (Cycle 9). These exercise
    <see cref="FirebaseConfigMatch"/> on raw strings only - no AssetDatabase / PlayerSettings - which is
    the whole point of keeping the parse Unity-free.

    Coverage boundary, stated honestly: what is pinned here is which raw file reads as Match,
    Mismatch, or Unparseable - the wrong-game config incident is detected at exactly this layer. That a
    Firebase config Error then reaches the report as a failure (and that it is discarded where the row does
    not apply) is pinned in VendorFalseGreenTests. The one-line mapping inside the editor check
    (Mismatch or absent → Error, several/unreadable/unparseable → Unverifiable) needs PlayerSettings
    and the project's own config files, so it has no unit
    fixture and is exercised by the window walk instead.
</summary>

## Governs: Tests/Editor/FirebaseConfigMatchTests.cs (FirebaseConfigMatchTests.Android_Malformed_IsUnparseable.Android_NoClientArray_IsUnparseable)

Parses as JSON but is not a recognizable google-services.json - do not read as "no match", read as
"cannot verify" so a truncated/wrong file is INCOMPLETE, not a silent Mismatch/pass.

## Governs: Tests/Editor/FirebaseConfigMatchTests.cs (FirebaseConfigMatchTests.Android_Malformed_IsUnparseable.Android_SameIdDifferentProject_IsMatch_DocumentedResidual.differentProject)

The residual: package_name matches but project_info.project_id differs. We CANNOT prove
Firebase project identity, so this correctly reads Match. The limitation is documented, not fixed.

## Governs: Tests/Editor/GreenlightCliSettleTests.cs (GreenlightCliSettleTests)

<summary>
    The CLI waits for credential probes so the report carries real verdicts instead of "Checking...".
    The wait only keys on Pending, but the validators also render "Checking..." for NotStarted, so an
    unclaimed probe on the first tick used to land in the report as Incomplete. The settle pass
    re-runs the checks (which is what CLAIMS such a probe) and then re-tests this predicate.
</summary>

## Governs: Tests/Editor/GreenlightCliSettleTests.cs (SdkVersionConsistencyTests)

<summary>
    The SDK version is stated in three places that must agree: package.json (what the Package
    Manager and the SDK-pin check read), the SdkVersion constant (what every QA snapshot and
    report stamps), and the changelog. 4.0.2 shipped with the constant left at 4.0.1 and needed a
    follow-up commit; this pins the two machine-readable ones together.
</summary>

## Governs: Tests/Editor/GreenlightCliSettleTests.cs (SdkVersionConsistencyTests.SdkVersionConstant_MatchesPackageManifest.package)

Asked of the Package Manager rather than by parsing a guessed path: this is the value the
manifest actually resolves to, and it works whether the SDK is embedded or in PackageCache.

## Governs: Tests/Editor/ProbeCacheStalenessTests.cs

<summary>
    The vendor probe caches own their own staleness. Both validators used to return early whenever
    ANY request was in flight, so a configuration edited mid-probe was silently discarded and the
    older request settled over it - the window then graded the new app id (or the corrected GA key
    pair) by the previous one's answer, and a build blocked on it. The consumer rows used to carry a
    guard for that; these tests pin the fix where the state actually lives.

    Each test uses its own credential values: the cache is process-wide static state, so distinct
    values are what keeps the fixtures independent of ordering.
</summary>

## Governs: Tests/Editor/ProbeCacheStalenessTests.cs (ProbeCacheStalenessTests)

<summary>
    The reason the settle is keyed on a request id and not on the configuration: an app id or
    token typed away and back inside the 3s timeout produces the same configuration string
    twice, so a configuration-keyed settle would accept the FIRST request's slow answer as
    current. That answer was probed before the round trip and is stale evidence; the newest
    request is the one that speaks.
</summary>

<summary>
    The build target is part of the Facebook configuration: one Graph response describes both
    platforms, but only the active one is graded, so a target switch invalidates the verdict.
</summary>

<summary>
    The incident shape this prevents: a studio pastes a corrected secret key while the rejected
    pair is still in flight, and the 401 for the OLD pair settles over the new one - the row keeps
    saying the credentials are rejected after they were fixed.
</summary>

## Governs: Tests/Editor/PurchaseVerificationDetailTests.cs (PurchaseVerificationDetailTests)

<summary>
    "Not observed" on the purchase-verification row is ambiguous when consent denial is the reason
    nothing was attempted: ConsentCoordinator disables Adjust from the same ad-storage decision it
    records, so the verification call never happens and the row read as if a test purchase were
    still owed. The wording is derived at render time from the two existing owners rather than
    recorded as new state, so nothing races the adapter-outcome writer.
</summary>

## Governs: Tests/Editor/QaSnapshotTests.cs (QaSnapshotTests.WriteJson_KnownState_SerializesEverySection.WriteJson_UnstampedVerdict_IsUnknown_NeverPass.json)

The verdict is stamped by QaSnapshot.Build, not by the capture. A state nobody stamped must
serialize as "unknown" - an unstamped snapshot claiming a pass is exactly the false green the
bridge exists to prevent.

## Governs: Tests/Editor/QaSnapshotTests.cs (QaSnapshotTests.WriteJson_KnownState_SerializesEverySection.WriteJson_EmitsSchemaAndBuildIdentity.NewState)

the snapshot must carry a schema version + a build-identity block so a wrong-game or
wrong-build snapshot can be rejected editor-side.

## Governs: Tests/Editor/ReadinessEvaluatorTests.cs (ReadinessEvaluatorTests)

<summary>
    A required check that produced nothing must SAY so and hand the studio a bounded action -
    an empty pending row with no text was the shape that read as "still working on it" forever.
</summary>

<summary>
    A producer skip is an ABSENCE of verdict. Where the catalog says the fact is required, it
    used to arrive as an affirmative Pass and count toward green.
</summary>

## Governs: Tests/Editor/ReadinessEvaluatorTests.cs (ReadinessEvaluatorTests.SkippedOnARequiredRow_IsIncomplete_NotAPass.AreEqual)

The skip message IS the studio's instruction, so it becomes the action. A state the studio
caused must never be answered with "send a report to Sorolla".

## Governs: Tests/Editor/ReadinessEvaluatorTests.cs (ReadinessEvaluatorTests)

<summary>
    A row nothing reported on never voted, so neither renderer may print it as a pass - it
    carries the model's default Pass outcome only because there is nothing to derive from.
</summary>

<summary>
    An observation against a gate that does not apply here is DISCARDED, and discarding it must
    also mean it cannot fail the report - the reason grading reads this model and not the raw
    producer results.
</summary>

<summary>
    One check that threw names itself, grades Incomplete because evaluation failed rather than
    the integration being proven broken, and never grades as a failure.
</summary>

<summary>
    The row takes the worst finding, but every finding SURVIVES with the fix it was paired with.
    The old shape kept one result and dropped the rest, so a check that observed three problems
    handed the studio one line and one action.
</summary>

<summary>
    A multi-line diagnosis is evidence, not decoration: the lines after the first used to be
    dropped on the way into the row.
</summary>

<summary>
    The requirement reason is printed verbatim in the studio-facing report, so it must describe
    the mode the report was produced in. A Core capability is required in BOTH modes; the reason
    was hardcoded to "required in Full mode" regardless, which told every Prototype report that a
    Core row was a Full-mode obligation it could ignore.
</summary>

<summary>Full mode keeps the Full-mode wording - the fix is mode-aware, not a blanket rename.</summary>

## Governs: Tests/Editor/SorollaDiagnosticsTests.cs (SorollaDiagnosticsTests.MaxAdRevenueTracked_ReachesDiagnosticsEventLog.info)

Activator.CreateInstance does not fill optional ctor params, so pass all seven
(adUnitIdentifier/placement were added to MaxAdRevenueInfo after this test).

## Governs: Tests/Editor/VendorFalseGreenTests.cs (VendorFalseGreenTests.validating)

<summary>
    A credential pair the Graph API rejects is an Error, and the row names WHICH of the three
    causes Graph collapsed under errorCode 190 plus the asset holding the wrong value. The
    deleted-app case is a recorded field incident: a Facebook app was deleted from the developer
    console while its dead app id stayed referenced in MAX's FAN mediation and Adjust's Facebook
    integration (Documentation~/dashboards/applovin-max.md). The probe sees the app
    object's deletion, which is exactly the half of that incident Palette can observe.

    This is the EDITOR row's severity. FacebookProbeFailureTests covers the runtime adapter's own
    message builder for the same three causes; the two surfaces have separate producers.
</summary>

## Governs: Tests/Editor/VendorFalseGreenTests.cs (VendorFalseGreenTests.TestCase)

<summary>
    ...and a non-200 with no credential cause in it is the vendor being down, not the studio's
    credentials being wrong. Grading every failed request as a rejected pair would fail reports
    during a Graph outage.
</summary>

## Governs: Tests/Editor/VendorFalseGreenTests.cs (VendorFalseGreenTests)

<summary>
    The active build target's GameAnalytics key pair. The old check asked whether ANY platform had
    keys, so an Android build of a game configured for iOS only read green while GameAnalytics
    dropped 100% of its events (issue #8) - fatal in Prototype, where GA is the sole vendor.
</summary>

## Governs: Tests/Editor/VendorFalseGreenTests.cs (VendorFalseGreenTests.Max_MissingActivePlatformAdMobAppId_IsErrorNamingTheField)

The control that exists (AppLovin 8.6.4): a per-platform App ID field on the AdMob row of the
Integration Manager's Mediated Networks list.

## Governs: Tests/Editor/VendorFalseGreenTests.cs (VendorFalseGreenTests)

<summary>
    Null is an unread property (AppLovin version drift), not an empty field: it must not fail a
    build by claiming the studio left the id blank.
</summary>

<summary>
    Producers append into the SHARED result list every other check writes to, so a producer that
    asks whether that list is empty is asking about its neighbours, not about itself. The MAX
    check did exactly that and therefore never emitted its healthy-path pass: the row went to the
    evaluator with zero observations, which a Required row reports as "no result was produced" -
    a correctly configured project told to send a report to Sorolla.

    Running it BOTH ways and comparing is what makes this state-independent. A single run can
    only assert something that happens to be true of this machine's project; two runs assert the
    property that was actually broken - what the check reports must not depend on what its
    neighbours already reported. The old code fails this in the healthy case (fresh list emits a
    pass, pre-populated emits nothing) and passes it in the broken case, which is exactly why a
    fresh-list-only fixture let the defect through.

    Note: this exercises the live check, so the MAX settings sanitizers run - the same idempotent
    writes the editor already performs on every validation pass and domain reload.
</summary>

<summary>ValidationResult has reference equality, so findings are compared by what they say.</summary>

<summary>
    The failure-grading rule, asserted on the model the pre-build hook actually reads. Cached vendor
    Errors fail and an unreachable probe does not. That BuildValidatorPreprocessor consumes
    exactly this collection is hand-verified (its one-line call site): OnPreprocessBuild needs a
    BuildReport and live project state. Accepted limitation.
</summary>

## Governs: Tests/Editor/VendorFalseGreenTests.cs (VendorFalseGreenTests.TestCase)

<summary>
    PINNING REGRESSION for the grading source: the Firebase config producer observes without
    asking whether its row applies, so on an incomplete required suite it can emit an Error against a
    row the catalog resolves NotApplicable. The report discards it - and because the build-log error pass
    reads that same report, the discarded finding cannot surface at build time with nothing on screen to
    explain it. Reading raw producer results is exactly the shape this pins shut.
</summary>

## Governs: Tests/Editor/VendorFalseGreenTests.cs (VendorFalseGreenTests)

<summary>
    ...and where the same row IS gradable, the Error fails - so discarding is scoped to
    inapplicability rather than quietly swallowing Firebase failures.
</summary>

## Governs: Tests/Editor/VitalsVerdictTests.cs (VitalsVerdictTests.EmptyLedger_IsAlwaysThin_EvenWithEventsFlowing.Clear)

The defect this pins (hungrysnake iOS 2026-07-20): coverage-thin used to be "0 events",
and a boot sequence alone fires enough events to defeat it. Coverage now comes from the
per-build ledger, so a build that proved nothing is thin no matter what the counters say.

## Governs: Tests/Editor/VitalsVerdictTests.cs (VitalsVerdictTests.RejectedVerification_DoesNotCompleteTheRequirement.inputs)

The defect this pins: "a callback arrived" was treated as proof, so a rejected verification
completed the row and the build could read fully proved with attribution revenue broken.

## Governs: Tests/Editor/VitalsVerdictTests.cs (VitalsVerdictTests.EnvironmentMismatch_CompletesTheRequirement_AndSaysWhy.state)

The sandbox answer is deterministic and proves the call round-tripped, which is all this row
claims. It must not be confused with a verified purchase, so the wording says so.
