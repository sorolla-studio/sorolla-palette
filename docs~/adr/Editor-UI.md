# Editor/UI

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Editor/UI/Components/CheckRow.cs (CheckRow)

<summary>
    One check, as a left-aligned hierarchy: a head line (status icon + name + short status word),
    then each finding's evidence and its paired action - every one on its own full-width wrapped line.
    The message used to sit in the head line's right-hand slot, bold and severity-colored. Validator
    messages are sentences, so that slot wrapped into a ragged multi-line column fighting the name
    for width, and a passing row with an empty message rendered a blank slot instead of "PASS".
    Structure fixes both: the status slot now only ever holds one short word, and severity color
    lives on the icon and that word alone, so the reading order is name → verdict → why → fix.
</summary>

## Governs: Editor/UI/Components/CheckRow.cs (CheckRow.Create)

<summary>The head line grades the row; every finding underneath keeps its own evidence and its
own action, so a check that observed several problems never renders as one line with one fix.
When there is more than one, each block names its own severity - a warning inside a failing row
must not read as part of the failure.</summary>

## Governs: Editor/UI/Components/CheckRow.cs (CheckRow.Create.actionLine)

A passing finding's action is a caveat about what the pass did not establish (valid
GameAnalytics keys do not prove the platform exists in the dashboard). Labelling it "Fix"
would put homework on a green row; dropping it would delete the only place a studio
learns the limit of the pass.

## Governs: Editor/UI/Components/CheckRow.cs (CheckRow.StatusFor)

<summary>
    A row with no findings NEVER voted: the gate does not apply to this project, or nothing
    optional reported. Both carry the model's default Pass outcome, which is exactly why the
    DISPOSITION decides the head line here - rendering "✓ PASS" for a row that was never checked
    is the false green this whole surface exists to prevent (on any Android project the iOS
    Firebase config row is that case).
</summary>

## Governs: Editor/UI/Components/CodeSnippetBlock.cs (CodeSnippetBlock)

<summary>Title bar (label + Copy button) over a code body. Copy writes the code text to the
system clipboard via GUIUtility.systemCopyBuffer.
The body deliberately uses the editor's default font. It used to request a monospace OS font via
Font.CreateDynamicFontFromOSFont, which returns null during window construction; assigning a
FontDefinition wrapping a null Font renders the Label completely blank, so the snippets shipped
invisible while Copy (which closes over the string, not the Label) kept working. Deferring the
assignment did not reliably fix it either. A styled-but-unreadable snippet is strictly worse than
a readable one in the default face, and nothing else in the SDK needs a font at runtime.</summary>

## Governs: Editor/UI/Components/HeroHeader.cs (HeroHeader.Create)

<summary>modeIsFull reflects the CURRENT mode (drives which segment renders filled).
onSwitchRequested fires only when the user clicks the INACTIVE segment - the caller owns
the actual switch flow (confirmation dialog + SorollaSettings.SetMode); clicking the
active segment is a no-op here, never invoking the callback. disabled dims the switch and
drops its click manipulator entirely (Play Mode blocks package resolution, so the switch is a
silent no-op there otherwise - F13.8, 2026-07-21 audit: dim/disable instead of silently
swallowing the click).</summary>

## Governs: Editor/UI/Components/HeroHeader.cs (HeroHeader.BuildModeSwitch)

Only the inactive segment can trigger a switch; clicking the already-active segment
is a no-op (no manipulator registered on it at all, not just a guarded callback).
Label defaults to PickingMode.Ignore (not interactive), so the clickable segment
needs an explicit PickingMode.Position or ClickEvent never reaches it. disabled drops the
manipulator entirely (dimmed above) instead of registering a callback that silently no-ops.

## Governs: Editor/UI/Components/ValidatedField.cs (ValidatedField)

<summary>Same row shape as <see cref="Create"/>, but binds a real TextField to a
SerializedProperty via BindProperty instead of copying the value into a plain string -
keeps the SerializedObject binding (undo, dirty-marking, multi-edit,
TrackSerializedObjectValue) identical to PropertyField's, since those all operate on the
SerializedObject/property, not on PropertyField itself.

Deliberately does NOT use PropertyField: PropertyField renders its own inline label at
an auto width, so different label text produced different input-column start x across
rows (measured 120px/129px/135px in the real window - a visible misalignment vs the
stock PropertyField rows above). And for a property carrying a [Header] attribute,
PropertyField bakes the header decorator INSIDE the same element as the field, so
wrapping that whole thing in this component's icon row centered the icon across the
header+field combined height - it visually floated beside the header instead of sitting
on the field's own row (both caught via screenshot). A plain bound TextField has neither
problem: the label here gets the same fixed width as every other row (real
PropertyFields' own label column, see .sorolla-field-label in tokens.uss), and any
[Header] text is the caller's job to render OUTSIDE this component, never bundled into
the same row as the icon.

The state is LIVE, not a one-shot snapshot taken at build time: <paramref
name="evaluate"/> re-runs on every keystroke (TextField.RegisterValueChangedCallback
fires per change on a bound field), swapping the border class/icon/subtext in place. A
stale green check on a value the user has since typed garbage into is worse than no
validation at all (caught live by Arthur: typing into an already-valid ad-unit field
left the checkmark green).

Only fits a LEAF-value property (string, bool, int) - a nested/complex property (e.g.
PlatformAdUnitId) renders its own foldout and should stay a plain PropertyField
instead.</summary>

## Governs: Editor/UI/Components/ValidatedField.cs (ValidatedField.BuildRow.Label)

Always present (even for State.None, just empty/invisible) so a live state change
doesn't add/remove elements and shift the row's layout mid-typing.

## Governs: Editor/UI/Views/ConfigInputsView.cs (ConfigInputsView)

<summary>
    Every editable SorollaConfig field in the window, built per vendor group so a vendor's status,
    its check rows, and its config all live under one foldout instead of a separate "SDK Keys"
    section that had to be kept in sync by hand.
    All controls are BOUND (bindingPath / ValidatedField.CreateBound), never hand-written value
    callbacks: a bound control routes its edit through the SerializedObject, which is what the window
    watches to re-run validation, so a field and the check that grades it can never disagree.
</summary>

## Governs: Editor/UI/Views/ConfigInputsView.cs (ConfigInputsView.BuildFor)

<summary>Inputs for one group, or an empty list for the groups with nothing to configure
(GameAnalytics / Facebook / Firebase keep their settings in their own vendor assets, and
duplicating them here would be a second source of truth).</summary>

## Governs: Editor/UI/Views/ConfigInputsView.cs (ConfigInputsView.BuildFor._config)

SorollaSettings.GetOrCreateRuntimeConfig() creates the asset when it is missing, so null here
means the create itself failed (unwritable Assets/Resources, or a non-SorollaConfig asset
squatting the exact path the runtime's Resources.Load needs). Say that instead of offering a
Create button that would take the same failing path again.

## Governs: Editor/UI/Views/ConfigInputsView.cs (ConfigInputsView.BuildFor.AppLovinMax)

MAX ad units. ValidatedField applies at the LEAF level (each Android/iOS string), not to
the PlatformAdUnitId struct: a leaf binds a real SerializedProperty, which avoids the
double-label and [Header]-decorator problems a struct-level PropertyField hits.

## Governs: Editor/UI/Views/ConfigInputsView.cs (ConfigInputsView.BuildFor.Adjust)

Adjust (Full mode only). adjustAppToken is required in Full mode (SdkConfigDetector: empty
or length <= 5 grades the row red; builds are never stopped, see BuildValidatorPreprocessor)
- Invalid state + subtext while unresolved, no subtext once valid. Sandbox Mode is
deliberately NOT here: its checkbox renders under its own check row, beside the warning
that explains it (see SandboxModeToggle).

## Governs: Editor/UI/Views/ConfigInputsView.cs (ConfigInputsView.BuildFor.BuildAndProject)

Verbose Logging sits with the check row that reports it, so the warning and the switch
that clears it are never in different groups. Toggle rather than PropertyField: a
PropertyField would render verboseLogging's own [Header("Logging")] as a stray section
line above the checkbox.

## Governs: Editor/UI/Views/ConfigInputsView.cs (ConfigInputsView.SandboxModeToggle)

<summary>The Adjust sandbox switch, rendered under its own check row rather than in the field
list above - the warning it answers used to say "untick Sandbox Mode in the Adjust group below",
making the reader hunt for the control being described.</summary>

## Governs: Editor/UI/Views/ConfigInputsView.cs (ConfigInputsView.AdUnitField)

<summary>Empty is fully neutral (Arthur, confirmed twice) - no icon, no color, as calm as an
untouched stock field, since ads are optional at prototype stage and Banner is explicitly
optional. A non-empty value is checked against the MAX ad-unit id format (16 lowercase hex):
a malformed id is amber (the warn color, not Invalid's fail red) - a soft warning, not a failure.</summary>

## Governs: Editor/UI/Views/QuickStartSection.cs (QuickStartSection)

<summary>
    The integration primer at the bottom of the window: how the SDK starts itself, and the three
    API patterns a game actually calls. Static content - no config or check state - so it is built
    once and never refreshed.
    The prose and the code are deliberately separate. CodeSnippetBlock ships a Copy button, which
    promises real pasteable syntax, so the auto-init/ATT facts stay a prose callout and only real,
    minimal, source-verified one-liners go behind a Copy (each checked against Runtime/Palette.Level.cs,
    Runtime/Palette.Economy.cs and Runtime/Palette.cs directly, not against docs or memory).
</summary>

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView)

<summary>
    The window's verdict section: one vendor group per foldout, each carrying that vendor's status
    pill, its check rows, and its config inputs.
    The rendering contract, in one place: ONE group list, ONE pure view filter with no per-group
    exceptions outside the shared capability policy, header status derived AFTER filtering from the
    same rows rendered below it (so a
    header can never contradict its children), one shared row element and one shared button style.
    Nothing here may infer capability visibility from labels or local mode checks.
</summary>

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.SectionTitle)

<summary>Names what the section answers - can this integration ship - rather than the internal
mechanism behind it ("Greenlight" meant nothing to a studio reading it cold).</summary>

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.VisibleWhenPassing)

<summary>Checks a studio should see even when green - the facts a studio acts on or asks
about: is every SDK present at the right
version in the right mode, is the Android build config sane, and did the per-game credentials it
supplied itself actually check out. "No row" reads as "not checked", which is exactly the doubt
these rows exist to remove. The internal-hygiene rest (registries, config sync, EDM4U, gradle java
home, addressables, pin) stays hidden while passing; Copy Report still carries every one of them.</summary>

Sandbox mode carries its own toggle on the row, so the row must stay visible when the check
passes (sandbox off) - otherwise the only way to turn sandbox ON for a verification run would
be to go find the raw config asset.

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.BuildHeader)

The headline answers the pre-build question: is the INTEGRATION ready? Device evidence has its
own group and its own badge below, and never holds this one down - a project whose
static setup is clean must be able to read green before anyone connects a phone.

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.BuildHeader.scope)

The report judges ONE platform - the build target Unity is set to - so it says
which, and where the other platform's checks went. Without this line a studio that switched
target would see rows appear and disappear with no stated cause.

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.BuildHeader.counts)

The verdict pill alone says "not green" without saying how far off. The counts say it in one
line, and they cover every evaluated gate - including the passing ones the row filter hides -
so the pass count is the visible proof that the list below is a filtered view, not everything.

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.RefreshHeaderActions.copyButton)

Copy the AUDITABLE canonical report: the readable rendering carries every row's
disposition/requirement plus a build fingerprint, so a pasted result is unambiguous - and it
includes the rows this view filters out, which is what makes a single studio-curated window
safe to ship.

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.BuildGroupSection)

Visible rows escalate EVERY phase, never downgrade. Escalation used to apply to the Pass
phase alone, so a group whose vendor reads NOT INSTALLED or DISABLED badged neutral while
holding a blocking row - and, because the fold default follows the badge, opened
collapsed with the failure hidden inside (Prototype with a partial Firebase suite).

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.BuildGroupSection.detail)

A lone item doesn't need a number (round-3 ruling) - "1 need attention" reads oddly.

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.BuildGroupSection.e)

The whole header row folds the group, so the action must opt out: clicking Edit /
Console / Install performs its action without also folding.

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.BuildRow.isPass)

Every finding this check produced is rendered, each with its own action - the same collection
Copy Report prints. A passing finding's action renders as a caveat, not as homework, which is
how the GameAnalytics probe can pass and still say it never proved dashboard platform
registration. Remedy BUTTONS still only appear on non-passing rows: an action control pointing
at nothing to act on is the contradiction that suppression existed to avoid.

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.BuildRow.Id)

No per-row "Open GA/FB Settings" buttons: every row that had one sits under a group header
whose Edit button performs the identical action (the duplicate affordance was noise).

Sandbox mode is the one check whose remedy is a single boolean, so the control belongs ON the
row rather than in the vendor's field list further down. Rendered on a passing row too, so
turning sandbox ON for a verification run is possible from here as well.

Mode Consistency's fix is literally this window's own hero-header mode switch, so render
it as a row action instead of prose alone. The switch always targets "the other mode" (only
two exist), so it is correct whichever direction this row's issue points.

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView)

<summary>Raises a vendor's own badge to its visible rows' badge when the rows are worse, and
never the other way round: a header may overstate trouble, never understate it.</summary>

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.WorstOfRows)

<summary>Worst status among a set of rows, on the readiness model's own severity order, fed by
whatever the caller already filtered to be visible. Computing it from the pre-filtered list (not a
separate side-channel query) is what keeps a header from ever contradicting what is rendered
below it.</summary>

## Governs: Editor/UI/Views/ReadinessSectionView.cs (ReadinessSectionView.BuildGroups.BuildFor)

Inputs are built BEFORE the status: the Adjust status offers a "focus that
field" action, and the fields have to exist for it to point at anything.

## Governs: Editor/UI/Views/VendorStatus.cs (VendorStatus.Phase)

<summary>An installed vendor the game has switched OFF. Neutral grey, never green: nothing
was verified here, so an affirmative pass would be a lie about a vendor that isn't running.</summary>

## Governs: Editor/UI/Views/VendorStatus.cs (VendorStatusProbe)

<summary>
    Computes each vendor group's <see cref="VendorStatus"/>. Read-only by contract: these run during
    UI construction, so anything that WRITES (the MAX settings sync used to be called from here) must
    live in the auto-fix pass instead, or the window touches disk on every repaint.
</summary>

## Governs: Editor/UI/Views/VendorStatus.cs (VendorStatusProbe.GameAnalytics)

<summary>GameAnalytics' own signal is install state only. Key health is graded by the Platform Keys
CHECK - for the active build target - whose row escalates this header through the
shared worst-of merge; the header cannot disagree with the row below it, which it could when both
sides graded the same fact independently (the header said ERROR while its own child row said WARN).
The caption naming BOTH platforms rides here as the header's detail text: it is the one place that
still tells a studio what the platform it is not building would need, without grading it.</summary>

## Governs: Editor/UI/Views/VendorStatus.cs (VendorStatusProbe.Firebase)

<summary>Like <see cref="GameAnalytics"/>: install state only. Config-file health (BOTH platforms'
google-services.json / GoogleService-Info.plist, each matched against the app id it must carry) is
graded by the two Firebase config checks, whose rows escalate this header. The old own-state
grading read only the ACTIVE platform through a name-substring asset search, so it could show
"Configured" on a stray file while the authoritative row disagreed.</summary>

## Governs: Editor/UI/tokens.uss (.sorolla-root.sorolla-skin-dark)

Arthur's design review: ValidatedField inputs were rendering lighter than Unity's own
stock fields - anchor them to the REAL editor field color instead of the bg-elevated
chip tone. Live-sampled from a stock UI Toolkit TextField's rendered pixels in this
window (rgb(42,42,42) - resolvedStyle.backgroundColor reads transparent for stock
controls since Unity paints them via native chrome, not a plain USS background, so this
was measured from an actual screenshot pixel, not resolvedStyle).

## Governs: Editor/UI/tokens.uss (.sorolla-root.sorolla-skin-light)

Not live-verified (no light-skin editor available) - extrapolated the same page-relative
delta as the dark ramp's bg-field (-14 from bg-page) rather than guessing a fresh value.

## Governs: Editor/UI/tokens.uss (.sorolla-badge)

StatusBadge (p2-badge): BLOCKER/ADVISORY/FULL/PASS/FAIL/WAIT/GATED/UNVERIFIABLE. GATED is a
muted solid fill (blocked on something else); UNVERIFIABLE is outline-only with no fill - it
must read as less confident than a real pass/fail, since the loop cannot confirm it (PLAN.md
"verified-column honesty").

## Governs: Editor/UI/tokens.uss (.sorolla-button-small)

Unified small-button chrome (Arthur's design review): Edit, Console, and Refresh must share
ONE style, not each carrying its own slightly different chip look - applied alongside each
component's own class (which now only carries layout, e.g. section-header-action's
margin-left), never redefined per-component again.

Sizes to its label instead of stretching to the parent's width (F13.7, 2026-07-21 audit): every
per-row container here is a plain (column-flex, align-items: stretch by default) VisualElement, so
without this a row-level chip (Switch Mode) rendered as a full-width gray
bar reading as a section separator, not a button. No effect on the header's row-direction actions
row, which never stretched its children on the cross (vertical) axis anyway.

## Governs: Editor/UI/tokens.uss (.sorolla-section-header-action)

Was borderless/backgroundless text (read as a plain label, not a button); Arthur's design
review first asked for a real button affordance (matching Edit/Console), then asked for it to
be the SAME chip as Edit/Console rather than its own accent-colored variant - this class now
only carries the layout delta (spacing from the header rule), all chrome comes from the shared
.sorolla-button-small class added alongside it.

## Governs: Editor/UI/tokens.uss (.sorolla-check-row)

CheckRow: a column of lines (head / detail / fix), not a single row. The head is the only
horizontal line, and its status slot holds ONE short word - never a message - so it can be
nowrap + flex-shrink:0 and can never wrap against the name beside it. Detail and fix wrap
full-width under the name, indented past the icon column.

## Governs: Editor/UI/tokens.uss (.sorolla-field)

ValidatedField (p2-validatedfield): label + text input + inline valid/required/invalid state.
Arthur's design review (follow-up): rows must use the STANDARD editor form geometry - inline
label + field in one row (not a label stacked above the field), fixed label-column width so
every ValidatedField row's input starts at the same x AND lines up with the stock
PropertyField rows around it (135px - measured from the real window's own Android/iOS ad-unit
row labels, the widest stock label column in this section), and row spacing matching the stock
rows' gap (space-3, not space-4 - measured tighter than this component's original guess).

## Governs: Editor/UI/tokens.uss (.sorolla-config-group-header)

Explicit group header for a ValidatedField group (e.g. "Adjust (Full Mode Only)") - needed once
ValidatedField.CreateBound stopped using PropertyField, since the property's own [Header]
attribute no longer auto-renders for it. Matches the look of Unity's own header decorator
(still used above by the plain PropertyField rows for MAX Ad Units) closely enough that
the two don't visually clash within the same section.

## Governs: Editor/UI/tokens.uss (.sorolla-sdk-row-config)

Flexible width + wrap (F11, 2026-07-21 audit): a fixed 150px with no shrink/wrap let long
config text render straight through the Edit button at the window's own 420px min size.
flex-basis keeps the natural 150px width when there's room; flex-shrink + white-space:normal
let it shrink and wrap onto a second line instead of overlapping the button when there isn't.

## Governs: Editor/UI/tokens.uss (.sorolla-hero-icon)

Was an empty accent-colored square (no icon glyph); Arthur's design review swapped it for the
palette emoji as a plain text label - no image asset needed. Follow-up: the glyph read small
and slightly off-center in the tile - bumped font-size (18px -> 24px) to fill the 32px tile
comfortably and added explicit padding:0 + unity-text-align on both axes so nothing pushes it
off-center.

## Governs: Editor/UI/tokens.uss (.sorolla-mode-switch)

Prototype|Full segmented mode switch (Arthur's design review, item 10 - straight from the
mockup): replaces both the old gray Mode box and the separate FULL/PROTOTYPE status pill. The
switch itself shows current mode, so a redundant badge next to it was dropped. Two adjoining
segments sharing one pill-shaped track; the active segment renders filled/accent, the inactive
segment is a plain click target rendered muted.
