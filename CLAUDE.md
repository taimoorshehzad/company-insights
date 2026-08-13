# Project Rules

CompanyInsights: a .NET 10 minimal API exposing Dutch KVK company lookup and competitor
energy pricing, backed by two external integrations that are faked for local runs.

This is a public repository. Never name, reference, or hint at a specific employer,
client, or hiring company anywhere — not in code, namespaces, comments, docs, commit
messages, config, or sample data. Describe the context generically ("a B2B energy
retailer") if context is needed at all.

Never describe the repository as a take-home, assignment, exercise, interview task,
challenge, or submission — in the README, design doc, code comments, or commit messages.
Write everything as a reference implementation of an integration service. Scope
decisions are engineering trade-offs, not "out of scope for this exercise".

## Structure

Single API project, layered folders. Do not split into multiple projects. Do not
reorganise into vertical/feature slices.

```
src/CompanyInsights.Api/     Endpoints, Services, Models, Validation,
                             Integrations/{Kvk,CompetitorPricing},
                             Configuration, ErrorHandling
tests/CompanyInsights.Api.Tests/   mirrors the source folders
```

Solution `CompanyInsights.sln`, root namespace `CompanyInsights.Api`.

## Naming

- Standard C# conventions throughout: PascalCase for types and members, `_camelCase`
  for private fields, in both source and test projects.
- Never abbreviate `cancellationToken`. No `ct`, no `token`, no `cancel`.
- No other single- or two-letter locals either: `response`, not `r`; `company`, not `c`.
  `var` as a keyword is fine where the type is obvious from the right-hand side.
- Interfaces named after the role (`IKvkClient`), implementations after the mechanism
  (`KvkHttpClient`, `FakeKvkClient`).

## Comments

- XML doc comments on every public type and public method: `<summary>`, plus `<param>`
  and `<returns>` where they carry information the signature doesn't.
- Document the *why*, not the *what*. `<summary>Gets the company.</summary>` on
  `GetCompanyAsync` is noise — say what a null return means and which failures throw.
- Non-obvious decisions get an inline comment: the unit/currency mapping, skipping
  price items with no recognised unit, the fake/real client switch.
- No commented-out code. No `// TODO` left in the final state.

## Git

- **Never** add `Co-Authored-By: Claude`, `Generated with Claude Code`, or any similar
  attribution to commit messages, PR descriptions, or file headers. Commits are authored
  by the repository owner only.
- **Never** commit planning files, scratch notes, task lists, or session artefacts.
  `CLAUDE.md` is committed; nothing else generated for your own bookkeeping is.
- **Never** commit the original requirements brief or any file derived from it verbatim.
  It is gitignored. Restate requirements in your own words in the docs instead.
- Conventional-style subject lines, imperative mood: `feat: add competitor pricing
  endpoint`, `test: cover gas and electricity unit mapping`.
- **Work in phases.** One commit per completed, tested phase — not per file, not one
  commit for the whole project. Do not commit a phase until its tests pass and the
  solution builds clean.
- **Never commit without showing the diff first.** When a phase is done and the build
  and tests are green, run `git add` for the intended files, show the staged diff, state
  the commit message you intend to use, and stop. Wait for explicit approval before
  running `git commit`. Do not chain add-and-commit in one step.
- **Local only.** Never run `git push`, never add a remote, never open a PR. The final
  push is done by hand.
- **Never rewrite history.** No `rebase`, `reset --hard`, `commit --amend`, or
  `filter-branch` unless explicitly asked in that message. The phase commits are the
  history that gets pushed.
- Ask before committing if the working tree has changes you didn't make.

## Conventions

- .NET 10, minimal API, C# latest. Nullable enabled, warnings as errors.
- FluentValidation via an endpoint filter. Validate before any outbound call.
- `decimal` for all money and price values. Never `double` or `float`.
- `CancellationToken` threaded through every async path, no exceptions.
- `IOptions<T>` with `ValidateOnStart()` for integration configuration.
- Typed `HttpClient` + `AddStandardResilienceHandler()`.
- "Company not found" is a normal outcome — nullable return, not an exception.
  Upstream failures throw and are translated by the global exception handler.
- Status mapping: 400 invalid KVK number, 404 not found, 502 upstream error,
  504 upstream timeout. Everything via ProblemDetails.
- Never round-trip source files through PowerShell string operations; it corrupts
  non-ASCII characters (em dashes in XML docs) without failing the build. Use the
  editing tools directly.

## Testing

- xUnit v3 + NSubstitute. Assertions: Shouldly (avoid FluentAssertions v8+ licensing).
- Three distinct layers, don't mix the mechanisms:
  - Service tests mock `IKvkClient` / `ICompetitorPricingClient` with NSubstitute.
  - HTTP client tests use `StubHttpMessageHandler` to script raw wire responses.
  - Endpoint tests use `WebApplicationFactory` against the registered fakes.
- Meaningful tests over coverage numbers. The unit/currency mapping, the unrecognised
  product path, validation rules, and each error-status mapping are the ones that matter.

## Deliberately excluded

Auth, rate limiting, caching, persistence, OpenTelemetry, WireMock.NET. Don't add them.
Document them in the design document as conscious scope decisions with the reasoning,
not as things left undone.

Caching specifically: no `HybridCache`, no `IMemoryCache`, no cache packages,
registrations, options, or TTL settings anywhere in the solution. Both integrations run
against in-process fakes, so a cache would front a stub and protect nothing real. The
reasoning belongs in the design document — the asymmetry between near-static registry
data and deliberately-current competitor pricing — not in the code.
