# Editor/Greenlight

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Editor/Greenlight/GreenlightEvaluator.cs (GreenlightEvaluator.Evaluate)

<summary>
    The fingerprint is captured ONCE, inside the evaluator. Re-capturing it here shelled out to
    git a second time for an identical answer, on a path that runs before every build.
</summary>

## Governs: Editor/Greenlight/GreenlightReportExport.cs (GreenlightReportExport)

<summary>
    The AUDITABLE canonical report export. The Editor greenlight's flattened display rows
    hide inert rows; this exporter renders every readiness row, including NotApplicable and
    OptionalSkipped, with
    its stable id, requirement + reason, disposition, outcome, and EVERY finding that row retained
    with the action paired to it -
    plus a build/context fingerprint so a pasted result can be tied to the
    exact game, build, mode, platform, phase, and SDK COMMIT that produced it. One readable text
    rendering, clipboard as the transport: one report beats two that can disagree.
</summary>

## Governs: Editor/Greenlight/GreenlightReportExport.cs (GreenlightReportExport.ToText.outcomeLabel)

Never print an affirmative [Pass] for a result that was not evaluated evidence. Three
cases: a gate that does not apply to the platform/mode this report judged, an optional
gate nothing reported on, and a deliberate producer skip. The first two carry the model's
default Pass outcome precisely because they never voted, which is exactly why they must
not read as one.

## Governs: Editor/Greenlight/GreenlightReportExport.cs (GreenlightReportExport.ToText)

EVERY finding, each with its own severity and its own action. A check that observed five
problems prints five, because the window renders five: same model, two renderings.

A passing finding's action is a caveat naming what the pass did NOT establish, so it
is not labelled as a fix a studio still owes. When the evidence IS the instruction,
both slots hold the same text - print it once.

## Governs: Editor/Greenlight/SdkProvenance.cs (SdkProvenance)

<summary>
    Resolves the exact SDK source commit for the editor build receipt. Every unreleased commit shares
    SDK version <c>4.0.0</c>, so the version string cannot identify which source produced a binary.
    A git-installed package reports Unity's resolved hash; an embedded/local package resolves its
    working-tree commit; anything else is honestly unknown. No runtime commit injection is needed.
</summary>
