# AGENTS.md - Stripe webhook demo

Instructions for any AI coding agent working in this repository. Read them before writing code.

## What this repository is

A public, buyer-facing demo: about 300 lines of C# that show the four webhook behaviours the paid
toolkit implements (signature verification before parsing, deduplication by event id, out-of-order
delivery, retry safety). It is a showcase, not a product. It is public, so everything here is read by
prospects before they read the kit.

## The law, in this order

1. The demo stays runnable. `dotnet build stripe-webhook-demo.slnx` and
   `dotnet run --project WebhookDemo.Tests.csproj` pass from a clean clone, with no database, no
   network and no secret other than the test-mode webhook secret.
2. Test mode only. The program refuses a `whsec_live_` secret and never reads a Stripe API key.
   Nothing here may accept, log or commit a live key, a real customer id or PII.
3. Documentation matches measured behaviour. When a README sentence or a code comment contradicts the
   tests, fix the sentence. The README is the sales copy: it may not promise what the code does not do.
4. Small diffs, one concern per pull request. Conventional Commits. Squash merge.
5. English for code, identifiers, test names, comments, commits, PR titles and bodies. The owner's
   brand is written `ajudith`, always lowercase.

## Layout rule

The code lives flat at the repository root on purpose: ten source files, one solution file, no folder
structure to explain to a reader who is evaluating the kit. The only extra paths allowed are
`.github/` (CI and PR template) and this file. Do not add `src/`, `tests/` or similar: the flat layout
is part of the pitch.

## Standard skills

Owner rule (2026-11-27): the central SDD skills apply to every .NET project, not only the toolkit. They
live in `rafengenharia/dotnet-sdd-skills` (`.ai/Skills/`). For this demo the ones that matter are
`skills:dotnet-quality-and-testing` (tests that fail without the change),
`skills:dotnet-security-guardian` (signature before parsing, no secrets in logs),
`skills:dotnet-code-reviewer` (verify every API claim, no invented identifiers) and
`skills:sonarqube-governance` (a quality gate is never lowered).

## Deviation, written down on purpose

The toolkit enforces a 90% coverage gate on new code. This demo does not: it is 300 lines of sample
code whose value is readability, and a coverage gate would push padding into a file people read to
learn. The coverage gate stays in the toolkit, where the product is. Everything else in the standard
applies here.

## Working agreement

- Build clean and tests green before proposing a merge. CI proves it: `.github/workflows/ci.yml` runs
  restore, build and test on every pull request.
- SonarCloud analysis runs inside the same job and is blocking on pull requests when
  `SONAR_TOKEN`, `SONAR_ORGANIZATION` and `SONAR_PROJECT_KEY` are configured. Without them the step
  is skipped, so a fork or a fresh clone still gets a green build.
- When uncertain, say so: VERIFIED / ASSUMED / BLOCKED, with the source you checked.
- No new dependency without a reason in the PR body: Microsoft first-party, then widely used and
  permissively licensed (MIT/Apache/BSD).
- Nothing destructive: no force-push, no deleting branches or the repository.

## Merge rule

A pull request merges only with the checklist in its body and a green `ci` check. The owner reviews
and applies the `gate:approved` label; an agent merges after that, never before.
