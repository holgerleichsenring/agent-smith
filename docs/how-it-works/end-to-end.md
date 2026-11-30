---
title: How it works, end to end
description: One piece of work from the first sentence to a merged and deployed change, with what you see in the dashboard at each stage.
---

# How it works

<p class="cb-lead">One piece of work, from the first sentence you type to a merged pull request and a deploy. Each stage below is what the dashboard shows at that point, and links to the page with the details.</p>

The short version:

<ol class="cb-stages">
<li><strong>You describe the work</strong> on the home page. The design partner reads your code and talks it through with you.</li>
<li><strong>It drafts tickets</strong>, each with its own specs, and reviews every spec before you see the offer to file.</li>
<li><strong>Filing</strong> stores each ticket's approved specs with the ticket and writes them onto its branch as their record. From then on every run works from the stored set.</li>
<li><strong>A coding run per ticket</strong> builds those specs as written, verifies each one and opens the pull requests.</li>
<li><strong>The series master</strong> leads every ticket, a single one as a series of one: it reads the CI, decides what a red check needs, and merges when your review says so.</li>
<li><strong>Dependent tickets start</strong> on a green prerequisite, stacked on its branch, without waiting for the merge.</li>
<li><strong>The series run</strong> follows all tickets of one filing, reports in the conversation and checks the result on main.</li>
<li><strong>Deploy</strong> goes through a deployment template: a GitOps pull request or a pipeline trigger, followed until it settles.</li>
</ol>

## 1. Say what you want

The dashboard opens on one question: **What should we work on?** Type the change the way you would explain it to a colleague, pick the project beside the **+**, and attach whatever you have: screenshots, a document, a folder of the old site. Send it and the conversation continues in [Work it out](work-it-out.md). Below the composer, **Your move** lists the tickets waiting for you, then the recent ones.

<figure class="cb-shot" markdown>
![The home page: "What should we work on?" with the project picker beside the plus and the recent tickets below](../assets/screenshots/home.png)
<figcaption>The home page. The first message opens a Work it out conversation in the project you picked.</figcaption>
</figure>

## 2. Work it out drafts tickets with reviewed specs

The design partner answers from the code it reads, not from a guess. It asks what it can't find out on its own, and once you agree on the shape it writes the draft: one ticket, or a list of tickets in the order they must merge. Every ticket carries its own specs, each with a goal, steps and a **Done when** list.

Before you see the offer, every spec has been attacked by a fresh reviewer that opens the code and answers BUILD, BUILD WITH CUTS or REFUSE. The cuts are applied in the same turn. Only then does the bar under the conversation offer **File**.

<figure class="cb-shot" markdown>
![Work it out: the conversation, and on the right the proposal with three tickets, their specs and what each waits for; File and Discard under the exchange](../assets/screenshots/work-it-out.png)
<figcaption>A list of three tickets. The pane shows each ticket's specs and its "waits for"; the bar asks "Three tickets with five reviewed specs. File them?"</figcaption>
</figure>

Nothing is filed until you press **File**. Keep talking instead and the draft changes; any change withdraws the offer until the specs are reviewed again.

## 3. Filing stores the specs

**File** starts a `file` run with a run id, listed under Runs like any other. For each ticket it creates the tracker item, stores the approved spec set with the ticket in the database, writes the specs to the ticket's branch `agent-smith/<ticket>` as their record, and records your words from the conversation with the approval. Tickets that wait for another one get the `requires` link.

From here on the stored set is the truth. The ticket page shows it and the coding run builds it; an edit of a spec file on the branch changes neither. To change a spec you say so in the ticket's conversation, and the change goes through review like the original did.

## 4. The coding run builds what was approved

A filed ticket's run does not derive the specs again: the review in the design turn already passed them. The master reads the code each spec touches as it is now, builds the spec, runs the repository's own build and tests, records the master's report on every **Done when** line, and moves on to the next spec.

Things it handles without stopping:

- **A premise turned out false**, but no done criterion depends on it. The run records the corrected fact, tells the master and carries on. A false premise that breaks a criterion hands the ticket back with the question.
- **The spec needs a change** to be buildable. The master revises it with `revise_spec`: the new text is schema-checked and written as a numbered revision with its reason. A second opinion is a reviewer the master briefs itself.
- **You write in the ticket's conversation while it runs.** A message from someone with `runs.control` reaches the master with its next tool result. No new run starts.

The ticket page is where you follow it. The section bar on the left splits the page into **What happened**, **Specs**, **Acceptance**, **Runs**, **Cost** and **Defaults**.

<figure class="cb-shot" markdown>
![A ticket page on What happened: tracker comments, two runs and the second run's sections opened in place](../assets/screenshots/ticket-page.png)
<figcaption>What happened, one line per event. Run 2 is the CI fix; its sections open in place. Above, a notice that the tracker text no longer states the spec goals, with the two ways to resolve it.</figcaption>
</figure>

<figure class="cb-shot" markdown>
![The Specs section: the ticket's specs, steps as worked, Done when with met criteria, review and revisions](../assets/screenshots/ticket-specs.png)
<figcaption>The ticket's specs. Read-only: they change only through the conversation.</figcaption>
</figure>

<figure class="cb-shot" markdown>
![The Runs section listing both attempts with outcome, duration and cost](../assets/screenshots/ticket-runs-cost.png)
<figcaption>Runs: every attempt in one line, with how it ended, when, how long, what it cost and why it started.</figcaption>
</figure>

A run has its own page, and it reads as one log. At the top, **Now** follows what the agent is doing, and turns into **How it ended** when the run finishes. Below it come the sections Ticket, Got ready, The plan, one per spec, Checked against the spec and Delivered. Each section line says its steps, LLM calls, cost and time.

<figure class="cb-shot" markdown>
![A run page: meta line, How it ended, and the sections of the log](../assets/screenshots/run-log.png)
<figcaption>The run page. "How it ended" names the outcome, the pull request, the criteria proven and the cost.</figcaption>
</figure>

Click a step and it opens in place. The **LLM** filter lists its calls in order: role, model, tokens with the cached share, cost and time, then what the call was fed (`⟵`) and what it decided (`⟶`). Click a call to read its full prompt.

<figure class="cb-shot" markdown>
![An opened step with the LLM filter on: four numbered calls, each with fed and decided lines](../assets/screenshots/run-step-llm-calls.png)
<figcaption>A step opened in place. Each call shows what went in and what came out, so you can see where the tokens went.</figcaption>
</figure>

More on the run page and the ticket page: [Dashboard](../reference/operations/dashboard.md). How a spec is checked: [the master's report](delivery-account.md).

## 5. CI decides when it merges

A green run opens its pull requests. What happens next depends on the project's `review`:

Every ticket is led by a series master; a single ticket is a series of one.

| `review` | What happens to a single ticket's pull requests |
|---|---|
| `end` (default) | Same as `each` for one ticket. A series collects its tickets on a series branch and asks you before one pull request per repository goes to the default branch. |
| `each` | The ticket page asks you: **Merge** (codeably merges it), or look at the pull request first. Merging on the host works too. |
| `none` | The series master merges once CI is green on all of them, under the host's branch protection. A red CI wakes it: it retries the run or tells the ticket what failed. |

Every open pull request shows its CI state on the ticket page. Details and branch protection: [CI loop and merge policy](ci-loop.md).

## 6. The next ticket starts on a green push

When ticket B requires ticket A, B doesn't have to wait for A's merge. With the default `requires_start: on_green_push`, B starts once A's run ended green with its own pull request. B's branch is cut from A's branch and its pull request targets it. When A lands, a `retarget` run moves B's pull request onto the real base. See [Stacked start](stacked-start.md).

## 7. The series run follows the whole filing

A filing of two or more tickets opens a series run. It reads the tickets' state one beat at a time, starts and retries tickets and relays questions into the conversation you filed from. It posts no status there: the series page shows every ticket's state and what waits on you. A question with a recommendation takes the recommendation if nobody answers in time, and says so. You can write to it in the same conversation.

<figure class="cb-shot" markdown>
![A Work it out conversation with the series' opening message and a status table; the Series tab on the right shows progress, Now, the critical path and the policy](../assets/screenshots/series-status.png)
<figcaption>A series in its conversation. The Series tab shows each ticket, what runs now and what is left; current versions post no status table into the conversation.</figcaption>
</figure>

When every ticket has landed, a check runs the specs' done criteria on the default branch. A failure becomes one follow-up ticket in the same series; a clean check closes it with a summary. See [Series run](series-run.md).

## 8. Deploy

A project whose context is bound to a [deployment template](../configure-it/deployment-templates.md) can deploy from the ticket page (**More** > **Deploy**) or from the series. A deploy is a run too. It opens a manifest pull request in your GitOps repository or triggers a pipeline in GitHub Actions, Azure Pipelines or GitLab CI, then follows it until it settles. An environment can promote to the next one, and environments that need approval wait for a person.

## Where to go next

- [A walkthrough](walkthrough.md): one change told as a story, and the [operator playbook](operator-playbook.md) for everything that waits on you.
- [Install](../get-it-running/install.md) and [first run](../get-it-running/first-run.md), if you haven't got it running yet.
- [Work it out](work-it-out.md) for the conversation in detail.
- [Lifecycle](lifecycle.md) for what happens inside a coding run, step by step.
- [Admin assistant](admin-assistant.md) for the conversation that reads runs and changes configuration.
