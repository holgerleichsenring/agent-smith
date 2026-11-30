# Specs & Runs

codeably tracks its own development through a structured workflow of **specs** and **runs**. This is the meta-workflow — how the project itself is planned, executed, and documented.

## The .agentsmith/ Directory

Every project that codeably works on gets an `.agentsmith/` directory:

```
.agentsmith/
├── context.yaml          # Project description + state tracking
│                         #   (or contexts/<name>/context.yaml per context)
├── principles.md         # The rules the repository states
├── decisions/            # One decision YAML per spec (older runs may have left run-named files)
├── memory/               # Experiential memory: MEMORY.md index + one fact per file, written with remember
├── specs/
│   ├── done/             # Completed spec documents
│   ├── active/           # Currently executing (max 1)
│   └── planned/          # Upcoming specs
├── wiki/                 # LLM-compiled knowledge base, written by compile-wiki
│   ├── index.md          # Table of contents for the wiki
│   ├── decisions.md      # Decisions synthesized from the run records
│   ├── known-issues.md   # Bugs, limitations and workarounds found in runs
│   ├── patterns.md       # Conventions the runs established
│   └── ...               # Further topic pages where the content warrants them
├── security/             # SARIF snapshots for trend analysis
├── reference/            # Uploaded sets, images and ticket documents for a run; excluded from commits
└── runs/                 # Run records older runs committed; new runs add only visual comparison images
```

The `wiki/` directory is maintained by the [Project Knowledge Base](knowledge-base.md) -- an LLM-compiled wiki. The `compile-wiki` command reads each run's `plan.md` and `result.md` under `runs/` (committed by older runs), plus the wiki as it stands, and asks the model to update the pages. It does not read `decisions/` or `security/`.

## Specs

A **spec** is a unit of planned work — a feature, refactor, or capability addition. Each spec has its own Markdown document describing the goal, motivation, approach, files to create/modify, and definition of done.

### Spec Lifecycle

```
planned/ → active/ → done/
```

- **planned/** — documented but not started. Includes requirements, approach, and acceptance criteria.
- **active/** — currently being worked on. Only one spec can be active at a time.
- **done/** — completed. The document stays as historical reference.

### Spec Document Structure

```markdown
# p0052: Single Executable Release

## Goal
What we're building and why.

## Motivation
The problem this solves.

## Approach
Technical details of the implementation.

## Files to Create
- list of new files

## Files to Modify
- list of existing files to change

## Definition of Done
- [ ] Checklist of acceptance criteria
- [ ] GIVEN an optional precondition WHEN the trigger THEN the observable result
```

In a spec's yaml, a `done` item is either one line or a scenario mapping:

```yaml
done:
  - "the table exists and the repository reads it"
  - given: "a stored widget"
    when: "the repository reads it back"
    then: "the same widget is returned"
```

Every reader — the run's acceptance contract, the execution prompt, the filed ticket — sees the scenario as the one line `GIVEN a stored widget WHEN the repository reads it back THEN the same widget is returned`.

### Facts and assumptions

A spec states what it rests on. A **fact** is something the author read in the code, and its `evidence` says where; an **assumption** is something the spec depends on that nobody opened a file to confirm, with how to check it:

```yaml
facts:
  - claim: "The transfer never overwrites an existing principles.md."
    evidence: "src/backend/AgentSmith.Application/Services/BootstrapPrinciplesTransfer.cs:67-75"
  - claim: "Spark disables its own method-length check."
    evidence: "observed: apache/spark scalastyle-config.xml, read 2026-10-03"
assumptions:
  - claim: "Dialog drafts cite paths the way this repository's specs do."
    check: "Read stored proposals before building."
```

Evidence is checked mechanically, not by a model: every cited path must be a file that exists, every cited line must lie inside it, and evidence that is not a file — a log, a scan, a conversation — starts with `observed:` and carries its date. A citation of a planned or active spec is refused; a plan is not evidence. This repository's test suite holds every spec in `planned/` to that, and a new date-minted spec has to state at least one fact. In the product, a design proposal gets the same check against the turn's repositories (see [Spec dialogue](../../how-it-works/spec-dialogue.md)).

### Spec Tracking in context.yaml and done.md

Finished specs are listed in `done.md` beside the context's `context.yaml`, one line each, newest first:

```markdown
- p0052: Single executable release: binaries for 5 platforms, GitHub Releases -> .agentsmith/specs/done/p0052-….yaml
- p0002: Retry and resilience: Polly policies, test retry loop -> .agentsmith/specs/done/p0002-….yaml
- p0001: Initial pipeline: fetch ticket, checkout, plan, execute, commit -> .agentsmith/specs/done/p0001-….yaml
```

The `state` section in `context.yaml` tracks the active and planned ones:

```yaml
state:
  active: {}
  planned:
    p0023: "Multi-repo support → .agentsmith/specs/planned/p0023-multi-repo.md"
    p0025: "PR review iteration → .agentsmith/specs/planned/p0025-pr-review.md"
```

The key is the spec id; the text after it is a one-line summary, and planned specs point at their full document.

### Specs in a code run

A [`code` run](../pipelines/fix-and-feature.md) works the same way on your repository. Its specs are a series under `.agentsmith/specs/planned/` — written in a design conversation, or by the coding master itself from a stand-in when the ticket came without one —, one YAML spec and one Markdown companion each. The set itself — the ticket, the order and where every part of the ticket went — is stored with the ticket in the database, and the files are its written record; no series manifest is written. The series id is minted the same way this project mints its own, today's date plus four random hex digits (`2026-10-15-3f2a`), and its specs are that id plus a letter: `2026-10-15-3f2aa`, `2026-10-15-3f2ab`, and so on. When a spec has run, the run moves it to `.agentsmith/specs/done/` with an outcome block and adds the matching line to the context's `done.md`, so the repository carries the same planned → done history this project keeps for itself.

## Runs

A **run** is a single execution of a pipeline against a ticket or task. Each run produces a plan and a result, stored with the run and shown on its run page in the dashboard. Neither is written into a repository; a CLI run keeps them in memory for that process only.

### The plan

The coding master's own working plan, recorded with the `record_plan` tool when it made one. The plan that the run is held to is the specification, not this one.

### The result

The outcome of the run, one per run, also when the run spans several repositories. Contains YAML frontmatter with machine-readable data:

```yaml
---
ticket: "#57 — GET /todos returns 500 when database is empty"
date: 2026-02-24
result: success
type: feat
duration_seconds: 50
tokens:
  input: 57650
  output: 9790
  cache_read: 0
  total: 67440
cost:
  total_usd: 0.0682
  phases:
    scout:
      model: claude-haiku-4-5-20251001
      input: 12450
      output: 890
      cache_read: 0
      usd: 0.0062
    primary:
      model: claude-sonnet-4-20250514
      input: 45200
      output: 8900
      cache_read: 0
      usd: 0.0620
---

## Changed Files
The source files the run changed.

## Summary
What was done.

## What this run accounted for
The master's report, per spec.

## Decisions
Choices made during execution.

## Execution Trail
What ran, step by step.
```

A failed run's result says `result: failed` and opens with an `## Outcome` section that states why.

### Run Numbering

Run identifiers are an **ISO-8601 UTC timestamp** plus a 4-hex collision suffix — `{yyyy-MM-ddTHH-mm-ss}-{4hex}`. Lexicographically sortable, filesystem-safe across every OS, and collision-resistant when a batch of tickets queues in the same second. The `runs/` directories that older runs committed, and the `runs/<run-id>/compare` images a run with visual comparison writes, are named after the id alone.

What the run was about lives inside its result, not in the id, and the run history itself is in the server's database; `context.yaml` carries no run index.

Display sites render the timestamp with seconds plus the suffix (`Run 2026-05-20 22:27:43 UTC (8a3f)`) so the operator can map a header back to a run at a glance.

Directories in the old `r{NN}` format are invisible to wiki compilation; document them in `CHANGELOG.md` if you have any.

## codeably Evolution

codeably itself is built using this spec workflow. The timeline below shows how the project grew from core infrastructure to a full multi-agent orchestration system:

```mermaid
timeline
    title Agent Smith Evolution
    section Foundation
        p0001 : Core Infrastructure
        p0006 : Retry & Resilience
        p0011 : Multi-Provider (Claude, OpenAI, Ollama)
    section Skill System
        p0034 : Multi-Skill Architecture
        p0037 : Strategy Pattern
        p0038 : MAD Discussion Pipeline
    section Security
        p0043b : Security Pipeline
        p0054  : 91 Pattern Scanner
        p0055  : Findings Compression
        p0064  : Typed Skill Orchestration
```

Every one of these specs has a document in `.agentsmith/specs/done/` that explains the why, the how, and the definition of done. See [Self-Documentation](self-documentation.md) for the full picture.

## Pipeline Cost Reference

Real numbers from actual pipeline runs. Costs depend on model choice, codebase size, and finding density.

| Pipeline | LLM Calls | Avg. Cost | Tokens (in/out) | Output |
|---|---|---|---|---|
| security-scan | 9 | $0.35 | 52k / 13k | 16 confirmed findings |
| api-scan | ~12 | ~$0.45 | ~60k / 15k | SARIF + findings report |
| legal-analysis | ~6 | ~$0.25 | ~35k / 10k | German legal analysis |
| mad-discussion | ~15 | ~$0.55 | ~80k / 20k | Discussion document + PR |

!!! note "Real vs. estimated"
    The security-scan row reflects a verified run (2026-04-09, agent-smith repo, claude-sonnet-4). Other rows are estimates based on typical runs. A `code` run's cost scales with the number of specs the ticket is cut into and is fenced by a per-ticket budget sized from the scope estimate. See [Cost Tracking](cost-tracking.md) for querying your own cost history.

## The Complete Workflow

When codeably processes a ticket:

1. **Specify** — the series on the ticket branch, or the coding master writes the spec first from a stand-in
2. **Execute** — works one spec at a time; the master reads the code the spec touches and finds out whether its premises hold
3. **Verify** — runs the repository's declared verify stages and takes the [delivery account](../../how-it-works/delivery-account.md) per spec
4. **Record** — writes the spec record, then the run's result with the account, cost and decision data
5. **PR** — commits everything and finalizes one PR per repository

The PR reviewer sees not just the code changes but also:

- The specification the run worked from, spec by spec
- Which criteria the branch meets, with the evidence for each
- What the run declined
- How much it cost, and what decisions it made and why

This transparency is the point. When the agent's code breaks later, you'll know what it was thinking.
