# Trigger: labels

Labels are how a ticket says "yes, run codeably on this, with this pipeline". The mapping from label to pipeline lives in `pipeline_from_label` on the tracker, and every project routed to it inherits it.

On a server you edit that in **Configuration → Trackers**. The YAML below is the same thing, and what the CLI reads.

## The label-to-pipeline mapping

```yaml
trackers:
  acme-platform:
    type: azure_devops
    # ... url, organization, project, auth, statuses ...
    pipeline_from_label:
      codeably:init:               init-project
      codeably:bug:                code
      codeably:feature:            code
      codeably:security-scan:      security-scan
      codeably:api-security-scan:  api-security-scan
```

Tag a work item / issue with `codeably:bug`, and the framework runs the `code` pipeline. Tag with `codeably:security-scan`, the `security-scan` pipeline. First match wins — labels are checked in declaration order, case-insensitively.

A label that routes to `code` doesn't start the run by itself. Every ticket's code work is led by a [series master](../how-it-works/series-run.md): the pickup opens the ticket's series of one, or finds the series that holds it, and wakes its master, which starts the run. Other pipelines start straight from the label.

The label values themselves are arbitrary; the convention is `codeably:{pipeline-name}` because it groups them together in the tracker's label UI. You can rename them if your team prefers (`smith-fix`, `ai-fix`, whatever) — the YAML key is the label, the YAML value is the pipeline. The one restriction: a routing word can't be the same as a label the framework writes (see [below](#labels-the-framework-writes)).

Any pipeline a ticket can run is a valid value, `init-project` included: the label starts it on the ticket's branch. `spec-dialog` is the exception. A design conversation starts from the chat or the dashboard, with a transcript and a place to reply that a ticket doesn't carry, so a label can't start one. Config Studio refuses to save a label or a default pipeline that names it, and names the label; a configuration file or stored configuration that still has one gets an advisory finding at startup.

## What if no label matches

If a ticket comes in (via webhook or poll) and enters one of `trigger_statuses`, what happens next depends on whether a map exists:

- **A `pipeline_from_label` map exists and none of its labels are on the ticket.** The framework ignores the ticket. No run gets started, no label gets written. This is intentional — labels are how the human (or some upstream automation) explicitly opts a ticket in.
- **No map at all.** Every ticket that reaches a trigger status runs the tracker's `default_pipeline`. With none declared, it runs `code`.

Two reasonable patterns for opting in with a map:

- **Manual.** A developer tags `codeably:bug` when they want codeably to fix it. Everything untagged stays human-only.
- **Default-on.** A workflow rule in the tracker auto-applies `codeably:bug` to every ticket of type Bug when it moves to Active. Now codeably picks up every bug; the human can remove the label to opt out.

Both work. Default-on gives you the volume but you'll see more `codeably:failed` labels when the agent can't figure out a ticket. Manual is friendlier when you're still learning the agent's strengths.

## Spec tickets

A ticket that carries an approved specification runs the `code` pipeline and works that specification, whatever `pipeline_from_label` says. The check runs before the map. A ticket counts as one when any of these is true:

- It carries `spec:approved`, the stamp a [spec dialogue](../how-it-works/spec-dialogue.md) filing writes (`phase-spec:approved`, written before, is read the same way), or the name the tracker gives that stamp (see [Renaming them](#renaming-them)).
- The server holds an approval record for it. This still routes the ticket after someone removes the stamp; the stamp is a hint for people scanning the board, and the record is what binds. On Jira and Azure DevOps the poller also finds approved tickets by id, so a ticket whose stamp was removed is still picked up (up to 50 outstanding approvals per tracker; the rest wait, with a warning, until older ones are done or the stamp is put back).
- A person typed the `spec` label onto it (`phase` is still accepted).

Two more labels come from an older shape of filing, where an epic was filed as a parent ticket and one child per slice. Nothing writes them any more, but they still mean something:

- `spec-epic` (or `phase-epic`) marks a record ticket, not work. A ticket carrying it is never routed.
- `spec-parent:<id>` (or `phase-parent:<id>`) names a ticket's epic parent. The run reads the parent ticket's text as background for the spec, cuts its branch from the parent's branch, and opens its pull request against it. See [Branch persistence](../reference/concepts/branch-persistence.md#parent-branches).

## Labels the framework writes

In addition to the trigger labels you set, codeably writes a lifecycle label to show where the run is:

| Label | Meaning |
|---|---|
| `codeably:pending` | New triggered ticket, eligible to be claimed. |
| `codeably:enqueued` | The ticket is claimed, the run is queued. |
| `codeably:in-progress` | The pipeline is running. |
| `codeably:waiting` | The run is parked, waiting for a person to answer. |
| `codeably:done` | Pipeline finished successfully. |
| `codeably:shortfall` | The run delivered the specs it verified and fell short of the rest. The ticket counts as done, not failed. |
| `codeably:failed` | Pipeline failed. Error posted as a comment on the ticket. |

These are the words a tracker added after the rename to codeably gets. A tracker that existed before keeps `agent-smith:<state>`: `database migrate` writes those words into its `label_names` on upgrade, so the board doesn't change. Both prefixes are read as lifecycle labels.

Filed spec tickets also carry the approved-set stamp, `spec:approved` unless the tracker renames it (above).

The framework owns these; don't set them by hand. Lifecycle labels are removed before the `pipeline_from_label` match runs, so a `codeably:done` label doesn't accidentally re-trigger. Other `codeably:` labels, like your trigger labels, are left alone.

### Renaming them

If a board already uses one of these words, or a team wants its own, rename them per tracker with `label_names` (**Label names** in Config Studio):

```yaml
trackers:
  acme-jira:
    # ...
    label_names:
      waiting: needs-answer
      approved-set: spec-approved
```

The keys are `pending`, `enqueued`, `in-progress`, `waiting`, `done`, `shortfall`, `failed` and `approved-set`. Anything you leave out keeps its default. After a rename the framework writes the new name and still recognises the old one, so tickets labelled before the change keep working.

A renamed approved-set stamp does everything the default one does: it routes the ticket to `code`, holds it to its approved specification (a stamped ticket with nothing on its branch parks rather than deriving its own), and it is the word the ticket's notes and park messages name. The rename belongs to that tracker only. On another tracker the same word is an ordinary label, which may be one of its routing words.

Config Studio refuses to save a tracker or project where a framework label is the same word as a routing word: a `pipeline_from_label` key, or a project's tag resolution value. One word on a ticket would mean two things, and routing would quietly pick the framework's meaning. The refusal names the colliding word; rename one of the two.

### Labels are output, not state

The database is the system of record for a run; the label on the ticket is a best-effort projection of it. A label the tracker refuses to write is logged and doesn't block the run. Whether a ticket triggers again rests on its native status (`trigger_statuses`) plus the run lease — so the way to re-run a ticket is to move it back into a trigger status, not to fiddle with labels.

If you'd rather see real workflow states, a tracker can carry the lifecycle as native status transitions via a `lifecycle_status_names:` map on the tracker block (pending / enqueued / in-progress / done / failed → your status names). Labels stay as the always-available fallback.

## Tickets that wait for another ticket

A ticket filed with `requires` (from a ticket list approved in Work it out) doesn't start while what it requires doesn't allow it: by default until each required ticket's run is green, or, on a project with `requires_start: on_merge`, until it has landed (merged or marked done by hand). That holds for every way in: a trigger label, a trigger status, a webhook, the poller, a comment, a chat command, a start from the conversation, its series master and the ticket starting its own next attempt. So a labelled ticket that sits there untouched may simply be waiting; the dashboard lists it under **Waits on another**. Where the start was asked for by someone, the answer names what it waits for: "This ticket waits for #12 to be merged first; merge them, or mark them done by hand." When the last ticket it waits for allows it, its series master is told and starts it. The full rules are on [Ticket dependencies](../how-it-works/ticket-dependencies.md).

## Parked tickets

When a run needs input from you (a too-thin ticket, an open question, an expectation to ratify, a specification that turned out wrong), it posts the question as a comment, parks the run, and labels the ticket `codeably:waiting`. A ticket too thin to start moves to your configured `needs_clarification_status`. The comment mentions the ticket's assignee, or the reporter when nobody is assigned, using the tracker's own mention syntax so that person gets notified. With neither, the comment says nobody was notified. The run checkpoints until you answer. See [Spec dialogue](../how-it-works/spec-dialogue.md#the-clarification-gate). A run on a ticket its series master leads asks that master instead and posts no comment ([Series run](../how-it-works/series-run.md#questions)).

## Comment triggers

In addition to labels, you can trigger from a comment. Set a keyword on the tracker:

```yaml
trackers:
  todolist-issues:
    type: github
    # ...
    comment_keyword: "@codeably"
```

A ticket comment containing the keyword (case-insensitive) triggers the project's pipeline. No keyword configured means comment events are ignored — comments are noisy, so this is opt-in per tracker. (Comments are also how you answer a run's open questions when a ticket is parked — that path is always on and doesn't need the keyword.)

## Pull request labels

On GitHub and GitLab, putting the label `security-review` on a pull request or merge request starts a review of it. To use a word of your own as well, set `pr_trigger_label` on the GitHub or GitLab tracker:

```yaml
trackers:
  todolist-issues:
    type: github
    pr_trigger_label: please-review
```

Your word is added to `security-review`, not swapped for it. See [Webhooks](webhooks.md).

## Don't trigger on labels you wrote

Trackers fire webhooks for every label add, including the lifecycle ones the framework writes back. The framework filters those out before the match step — adding `codeably:in-progress` doesn't re-trigger. But if you build your own automation on top, make sure it filters out the framework's labels likewise, or you'll have a loop.

## Next

- [Webhooks](webhooks.md) — how a label-add event reaches codeably.
- [Polling](polling.md) — same matching logic, different transport.
- [CLI](cli.md) — bypass labels entirely, just say "fix this ticket".
