# Editor/Readiness

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Editor/Readiness/ReadinessEvaluator.cs (ReadinessEvaluator.Evaluate.NotApplicable)

Inert rows keep no findings at all: the gate does not apply here, or nothing optional
reported. They carry the model's default Pass outcome because they never voted, so
BOTH renderers are required to key off the disposition, not that outcome - see
CheckRow.StatusFor and GreenlightReportExport.ToText.

## Governs: Editor/Readiness/ReadinessEvaluator.cs (ReadinessEvaluator.NoResultAction)

<summary>What a studio is told when a check the catalog requires produced nothing to grade -
including a check that threw before it could report. The residue is stated ("nothing was
verified"), and the action is bounded: one retry, then escalate, never an open refresh loop.</summary>

## Governs: Editor/Readiness/ReadinessEvaluator.cs (ReadinessEvaluator.ToFinding.IsNullOrEmpty)

A producer skip on a REQUIRED row is not a pass - but the skip message itself already names
what the studio must do ("Select Android or iOS to check GameAnalytics credentials"), so that
message IS the action. NoResultAction stays reserved for a genuinely absent observation: a
state the studio caused must never tell them to send a report to Sorolla.

## Governs: Editor/Readiness/ReadinessEvaluator.cs (ReadinessEvaluator)

<summary>
    Producer status graded against what the catalog asked of this row.
    Skipped is an ABSENCE of verdict, not a pass: where the row is Required it is exactly the
    "required check produced no observation" case, so it grades Incomplete rather than counting
    toward green. Where the requirement itself is Unknown (no config, unreadable manifest) only a
    proven Error survives as a failure; nothing else can be trusted as a pass.
</summary>

## Governs: Editor/Readiness/ReadinessModel.cs (ReadinessFinding)

<summary>
    ONE thing a check observed, with the action that resolves it. A check that observed five
    problems produces five of these, so the studio never gets four diagnoses collapsed into one
    line with a fix that only answers the fifth.
</summary>

## Governs: Editor/Readiness/ReadinessModel.cs (ReadinessRow)

<summary>
    One check's stable identity, holding every finding that check produced, in the order produced.
    Outcome is DERIVED from the findings rather than stored, so a row can never disagree with the
    evidence rendered under it.
</summary>

## Governs: Editor/Readiness/ReadinessModel.cs (ReadinessRow.Outcome)

<summary>The worst finding. A row with NO findings is an inert row (not applicable here, or an
optional check nothing reported on): it never voted, which is why the renderers label it
explicitly instead of printing this default.</summary>

## Governs: Editor/Readiness/ReadinessModel.cs (ReadinessReport.FailingRows)

<summary>
    The rows this report GRADES as failures - the launch blockers. Builds are never withheld
    over them (<see cref="BuildValidatorPreprocessor" /> logs them and lets the build continue,
    because required facts like store ids and vendor platform registration can only exist after
    a first build reaches the stores). Reads the evaluated model rather than raw producer
    results on purpose - an observation the report discards (a gate that does not apply here)
    never fails with nothing on screen to explain it, and an unproven result (Incomplete) never
    fails at all.
</summary>
