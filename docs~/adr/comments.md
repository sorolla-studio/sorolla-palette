# No code comments

The package carries no code comments. Git keeps every comment that was ever written: the commit before the strip, `cabce71`, holds all of them.

## What goes where

- A reason the code cannot carry (a why, a rejected alternative, a vendor fact or incident that set a value) goes under its file in `docs~/adr/<folder>.md`, as `## Governs: <file> (<symbol>)`.
- A hack is fixed in the same change, or filed in the SDK roadmap when it waits on a decision or an outside party.
- Everything else is deleted: the code says what it does.

## Exempt

`///` XML docs on public members of public types in `Runtime/`. DocFX turns them into `Documentation~/api-reference.md` (`Tools~/build-docs.sh`) and studios read them in IntelliSense.

## The check

`node Tools~/comments/comments.ts check` runs in CI (`.github/workflows/comments.yml`). It fails when a file holds more comments than `allowed` in `Tools~/comments/comments.json`. `ratchet` lowers the counts after a removal. Raise a count by hand only when adding a public API member with its `///` docs.

`Tools~/comments/comments.ts` is a shared tool, copied in unchanged. Never edit the copy here.

## Decision files

- [Documentation~-docfx.md](Documentation~-docfx.md)
- [Editor-Greenlight.md](Editor-Greenlight.md)
- [Editor-Readiness.md](Editor-Readiness.md)
- [Editor-Sdk.md](Editor-Sdk.md)
- [Editor-UI.md](Editor-UI.md)
- [Editor.md](Editor.md)
- [Health.md](Health.md)
- [Runtime-Adapters.md](Runtime-Adapters.md)
- [Runtime-Diagnostics.md](Runtime-Diagnostics.md)
- [Runtime-Plugins.md](Runtime-Plugins.md)
- [Runtime-Purchasing.md](Runtime-Purchasing.md)
- [Runtime.md](Runtime.md)
- [Tests-Editor.md](Tests-Editor.md)
- [Tools~.md](Tools~.md)
- [github-workflows.md](github-workflows.md)
