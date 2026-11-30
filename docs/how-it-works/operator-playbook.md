---
title: Operator playbook
description: What each thing waiting on you in Your move, Needs you or the series chat means, what to do about it, and what happens if nobody does.
---

# Operator playbook

<p class="cb-lead">Most of a series runs without you. This page lists what can still land on you, in the dashboard or in a series chat: what it means, what to do, and what happens if nobody acts. Each entry names the MCP tool that does the same as the button.</p>

## Where things land

- **Your move** in the sidebar, with a count, and on the home page (the first three).
- **Tickets > Needs you**: every ticket a person moves next, one row each, with its one act at the right.
- **Needs you** above the input of a series chat: one line per ticket of that series that waits on a person.
- The series chat itself: the master's questions, with quick-reply buttons.
- For admins, System > **Needs attention**: what only an admin can move, such as a setting, a credential, an image, or a wait that ran too long.

Each ticket has at most one hold, worked out on the server, so the list, the ticket page and the series say the same thing. A hold names who moves next. *Your decision*, *plan gap* and *merge* are a person's. *Needs an admin* goes to the admin. Everything else reads "Nothing for you to do". The [ticket list](../reference/operations/dashboard.md#tickets) describes the sections.

Over MCP, `needs_me` reads the Needs-you list (`include_admin_holds` adds the admin holds) and `read_ticket` opens one ticket. The tools are on [Connect an agent over MCP](../connect-your-stuff/mcp.md#the-tools).

## What never happens by itself

A few rules hold for every entry below:

- Nothing merges into the default branch because nobody answered. Merge questions have no default.
- A run's question about its environment (a missing credential, an unreachable repository or service) is never answered by default, and neither is a question the master marks as one only a person can carry out, such as a secret, quota, access or a host approval.
- A run parked on a question holds no compute and has no deadline. It waits until it gets an answer.
- The server starts, merges and refreshes nothing on a series ticket by itself. The series master or a person does.

## A question from the series master

**What it means.** The master needs a decision it can't make on its own. Often it is passing on a ticket's run question that it could not answer itself; the question then names the ticket. A filed series asks in its series chat. A single ticket's series asks in the ticket's own conversation, the **What happened** section of its page, when the ticket has one. The conversation's head reads **· 1 question for you**, and the series' row in the series list opens at the question.

**What to do.** Click one of the quick-reply buttons, or write your answer in the chat. The recommended choice is highlighted. The master passes your answer to the run with `tell_ticket`, and the run resumes. Only someone holding `runs.control` sees the buttons. Over MCP, use `answer` with `kind: series_question`, or `send_message` into the series conversation.

**If nobody answers.** A question with a recommendation is taken by default after `dialogue.question_default_minutes` (120). The chat then says *Taken by default at HH:mm UTC: …*. With `dialogue.question_default_enabled` off, no question is taken by default, and a question that already has a deadline loses it at the next beat. Questions without a recommendation wait. So do merge and budget questions, a run's environment questions, and questions the master marked as ones only a person can carry out. A ticket question the master holds for longer than `holds.escalate_after_minutes` (60) is reported to the admin.

Only one question waits at a time. The rules are on [Series run: Questions](series-run.md#questions).

## A question on a ticket

**What it means.** A run asked you directly, because no series master leads the ticket's questions right now: the ticket is a single one with no conversation, its series ended, or its master can't act (its loop failed or its budget is spent). The row reads *Your move: answer the question*.

**What to do.** **Answer the question** opens the ticket. Answer there and the run resumes under the same run id. Over MCP, use `answer` with `kind: run_question` and the run id.

**If nobody answers.** The run stays parked. It holds no sandbox and costs nothing, and it has no deadline. See [Durable dialogue](expectations.md#durable-dialogue-checkpoint-at-the-ask-resume-on-the-answer).

## A question that needs a value the run doesn't have

**What it means.** The run needs something from its environment that it can't get, such as a test database's connection string, a token or a reachable service. Its question names the environment as the one who can answer it.

- In a series, the master passes it on to you in the chat. It is never taken by default, and the parked run is told nothing until you reply.
- Outside a series, it reads *Reported to the admin* and is listed under **Needs attention**.

**What to do.** Make the value available where the run reads it, then answer. Don't paste a secret into the chat: an answer is stored as text in the conversation and the model reads it. On Kubernetes, a project's `sandbox.secrets` passes a Kubernetes Secret into the sandbox as an environment variable or a file ([Credentials inside the sandbox](../host-it/kubernetes.md#credentials-inside-the-sandbox)). A private package feed goes under the project's `registries` ([private package feeds](../connect-your-stuff/repos-multi.md#private-package-feeds)). Then answer with where the value now is, or tell the run to go on without it.

**If nobody answers.** The run waits. If only the final series check lacks the value, the criterion is reported as *not checkable here*, which is not a failure.

## A proposal waiting for approval

**What it means.** In Work it out, the design partner offered a draft for filing: tickets, a bug, a spec for a ticket, a comment or a set of changes.

**What to do.** The first button says what it files, for example **Create 3 tickets** or **Write spec to ticket**. **Keep chatting** gives you the composer back. To change the draft, say what's off; any change withdraws the offer until it is offered again. Over MCP, use `answer` with `kind: proposal` and the text approve or reject.

**If nobody answers.** Nothing is filed. A proposal doesn't expire: it waits, across restarts, until someone approves it or a newer one replaces it. See [Approving](work-it-out.md#approving).

## The plan changed under a ticket

**What it means.** Someone edited the ticket's text in the tracker after its specs were approved (*Your move: the ticket text changed*). A run's question about the plan across tickets goes to the series master like any other run question (see above).

**What to do.** Settle it in the ticket's conversation: say whether the edit changes what should be built. A change to the specs goes through the conversation, never through editing files on the branch. Over MCP, use `send_message`.

**If nobody answers.** The ticket waits. Nothing re-cuts the specs from the edited text.

## Red CI or a failed run

**What it means.** CI failed on the ticket's pull request (*Your move: CI failed*, naming the failed checks), or the ticket's newest attempt ended without delivering. A failed attempt can mean several things: the verifier didn't accept a criterion, only part of the specs was delivered, the run handed the ticket back, or the run ended on infrastructure (the sandbox or the host was lost, or the server stopped).

**What to do.** In a series, a red CI and a run's end both wake the master first. It retries when the failure wasn't the work's fault, or tells the ticket what failed and the run fixes it on the same pull request. Read its act in the chat before you do anything. Otherwise:

- For an end on infrastructure, use **Retry unchanged**. It runs the attempt again as it was. Over MCP: `control_run` with `action: retry`.
- For a failed criterion, a partial delivery or a hand-back, say in the ticket's conversation what should change. The next attempt builds that. Over MCP: `send_message`.
- For red CI on a ticket no master leads, open the pull request from the row and decide: fix it, or ask for a rework in the conversation.

**If nobody acts.** Nothing starts a fix run by itself. The ticket waits with its hold. See [A red CI](ci-loop.md#a-red-ci) and [When it goes wrong](lifecycle.md#when-it-goes-wrong).

## A merge conflict

**What it means.** The host says the pull request conflicts with its base.

**What to do.** On a ticket a series master leads, usually nothing. It reads "the series master brings it up to date": the master starts a `refresh-base` run, which merges the base in, resolves what it can, builds and tests, and pushes without force. It comes to you only when that refresh left the branch unchanged (*Your move: the base could not be merged in*, quoting why). Then resolve it on the branch, or use **Try again**, which starts the same `refresh-base` run once more. Over MCP: `control_ticket` with `action: refresh_base`. A conflict on a ticket no master leads is yours from the start.

**If nobody acts.** Nothing merges the pull request. See [Keeping other pull requests current](ci-loop.md#keeping-other-pull-requests-current).

## A pull request waiting for approval or still a draft

**What it means.** *Your move: the pull request needs your approval*: the host requires a person's review before the merge. This is not CI. *Your move: the pull request is still a draft*: the host asks nobody to approve a draft.

**What to do.** **Open the pull request** and review it on the host. codeably never approves a pull request. If a merge was armed (auto-complete or auto-merge), it completes once the host's rules allow. Publish a draft only once its work is complete. A run that stopped keeps its pull request a draft on purpose, and the description says what's missing. On a ticket a series master leads, publishing the draft is the master's step.

**If nobody acts.** The pull request stays open and unmerged. See [Branch protection](ci-loop.md#branch-protection).

## A merge question

**What it means.** Under `review: each`, the master asks before each ticket's pull request goes into the default branch. For a single ticket, the ticket page shows *Your move: merge the pull request*.

**What to do.** Answer **Merge it** or **Look at the pull request first**. The question links every pull request it is about. On the ticket page, **Merge** merges through the series. You can also merge on the host, and the master follows. Over MCP: `answer` in the series chat, or `merge` with the series and ticket id.

**If nobody answers.** Nothing merges. Merge questions have no default.

## The final merge

**What it means.** Under `review: end`, every ticket has landed on the series branch, the final pull requests into the default branch are open, and the series check passed. The chat asks once: *The series is ready. Shall I merge it, or do you want to look at the pull request first?* The series page says *final pull request waits for your review*, with a link.

**What to do.** Review the final pull requests: one per repository, with a section per ticket and a list of what the master could not verify. Then answer **Merge it**, or merge them on the host yourself. If you answer **Look at the pull request first**, the master merges nothing until you write that it may.

**If nobody answers.** The pull requests stay open. A conflict with the default branch is the master's to refresh. See [The series branch](series-run.md#the-series-branch).

## A stopped, paused or stuck series

**What it means.**

- **Paused.** No new ticket of the series starts. Runs already under way finish, unless you tell the master to stop them now.
- **Stopped.** The series is over: the master ended it with a reason, someone answered **stop** to the budget question, or an admin stopped it. Its tickets keep their runs and pull requests, and what the master used to lead (questions, red CI, merges) now comes to you on each ticket's page.
- **The master's budget runs low.** Once no more than `dialogue.series_master_budget_ask_usd` (2 USD) is left of `dialogue.series_master_budget_usd` (20 USD), the series asks: raise the budget, or stop.
- **The master's loop failed.** Its events wait `dialogue.series_status_minutes` (15) before it is tried again. Meanwhile its tickets' questions go to their ticket pages.

**What to do.** **Pause** and **Resume** sit in the head of the series' Work it out conversation, and saying the same in the chat works too. Both need `runs.control`. A resume starts what is ready. Answer the budget question with **raise** or **stop**. To find out why a series is stuck, read the master's last acts in the chat or with `read_series`. Over MCP: `control_series` with `action: pause` or `resume`. An admin can stop or delete a series as a repair (`repair` with `series_stop` or `series_delete` on the [admin server](../connect-your-stuff/mcp.md#repairs)).

**If nobody acts.** A paused series stays paused. The budget question has no deadline, so nothing is raised or stopped until someone answers.

## A ticket that is held

**What it means.** The ticket can't start. There are a few reasons:

- *Your move: start this ticket*. The series may not start runs, because the person who approved it couldn't start runs at the time.
- It waits on another ticket: a prerequisite hasn't landed yet, or it starts only once others have merged. The row says what it waits for.
- A wait on the model, sandbox capacity or a restart lasted longer than `holds.escalate_after_minutes` (60). It is then *Reported to the admin*.
- A precondition stopped the attempt before any work: an untrusted image, a repository with no bootstrap, or another check. The row reads *needs an admin* and offers the act that lifts it, such as **Open the setting**, **Trust the registry in Settings** or **Initialize the project**.

**What to do.** For a refused start, open the series, click the ticket's node in the graph and press **Start** in its details; over MCP, `control_series` with `action: start_ticket`. A prerequisite wait needs nothing from you. For an escalated wait or a precondition, the admin follows the act on the row.

**If nobody acts.** A ticket waiting on another starts once its prerequisites allow it. A refused start, an escalation or a precondition stays as it is.

## A ticket whose prerequisites will never land in codeably

**What it means.** The ticket requires another one whose work was done somewhere codeably can't see: shipped by hand, solved in another ticket, or dropped on purpose. The ticket page lists it under **Waits for** as "(not merged)".

**What to do.** On the required ticket's page, **Mark done by hand** records a landing with your name and a note you have to give. The tickets that waited for it stop waiting on it; in a series the master then starts them, through the usual start gate. It needs `runs.control` and can't be undone. Over MCP: `control_ticket` with `action: landed_by_hand` and a `note`. See [Marking a ticket done by hand](../reference/operations/dashboard.md#marking-a-ticket-done-by-hand).

**If nobody acts.** The dependent ticket keeps waiting.

## Settings named on this page

| Key | Default | What it changes |
|---|---|---|
| `dialogue.question_default_enabled` | true | Whether a recommended series answer is taken by default at all |
| `dialogue.question_default_minutes` | 120 | When a recommended series answer is taken |
| `dialogue.series_master_budget_usd` | 20 | The series master's own spend |
| `dialogue.series_master_budget_ask_usd` | 2 | At or below this much left, the series asks to raise or stop |
| `dialogue.series_status_minutes` | 15 | How long a failed master's events wait before it is tried again |
| `holds.escalate_after_minutes` | 60 | When a wait on the model, capacity, a restart, CI or a master-held question goes to the admin |

They are under Workflow > **Dialogue** and **Holds** in [Settings](../configure-it/settings.md#workflow). The CI keys (`merge.ci_poll_seconds`, `ci_settle_seconds`, `ci_pending_seconds`) are on [CI loop and merge policy](ci-loop.md#the-keys).
