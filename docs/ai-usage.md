# AI usage

## Tools and what they were used for

Claude Code was used throughout this repository: generating implementation code, authoring tests,
and drafting the documents in this folder. `CLAUDE.md` at the repository root is the governance
file, fixing the project structure, naming, comment style, git workflow, framework conventions,
test layers, and the capabilities deliberately left out.

## How output was validated

### Phase-gated commits with human diff review

Work proceeded in phases. Each phase ended with a build, a full test run, a staged diff shown in
full, and a proposed commit message, then stopped until I approved it. The commit history is the
evidence: fourteen commits, each a completed and tested unit of work rather than a checkpoint. The
gate tightened during the work. Commit `24e5402` amends `CLAUDE.md` to require the diff first and
approval before commit, so changes to the rules are as reviewable as changes to the code.

### The deliberate-break protocol

A passing test proves nothing until it has been seen to fail for the right reason. New tests were
probed by intentionally breaking the code under test, confirming that the specific test failed for
the intended reason rather than incidentally, then restoring the code and confirming the suite was
green again. This was applied to the service layer, endpoint, validation and error handling work
in commit `a02e697`, with failure counts reported per break at the time. It caught a resilience
test that still passed when the configuration it claimed to cover was deliberately invalidated,
because the pipeline is built on first request rather than at resolution. That test was rewritten
to force a request through.
