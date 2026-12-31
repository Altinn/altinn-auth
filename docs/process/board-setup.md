# Board set-up

*What the Team Autorisasjon board, the labels and the issue forms must look like for [ADR-0005](../adr/0005-planning-and-flow.md) to work, and where each line stands. Drafted with AI assistance (Claude) on 2026-10-27. Human reader of the set-up: @acn-dgopa. The status on each line was read by Claude from the repository's labels and forms and from [board #196](https://github.com/orgs/Altinn/projects/196) on 2026-12-10; human reader of the status: not confirmed. The work is tracked in [#4088](https://github.com/Altinn/altinn-auth/issues/4088). Each line is one change and carries its own status: **Done**, **Not done**, **Differs** where the board has something other than what this page asks for, or **Not checked**.*

**TL;DR**

- Status on 2026-12-10, two sprints in: the Sprint field and the close-to-Done workflow are in place. None of the label changes, form changes or eight views are.
- The board differs from this page in five places: an `In Refinement` column, a Horizon field in use, Test status and Test type fields where this page asks for Test phase, other Priority values, and thirteen other views. This page records the difference. Whether the board or the documents change is for the teams to decide.
- Labels first, since the forms and the views depend on the names. The renames are tracked in [#4360](https://github.com/Altinn/altinn-auth/issues/4360) and the missing labels in [#4356](https://github.com/Altinn/altinn-auth/issues/4356).
- Done when one feature has been walked through the board by hand and every card ended in Done.

## Labels

Managed in the repository settings; there is no labels file, which #4356 adds. The repository does not yet match ADR-0004. #4360 and #4356 still name the group `layer/*`, which ADR-0005 renames `skill/*`, so their mapping tables need the new names when ADR-0005 is accepted.

- **Not done.** Rename `Testplan` → `kind/testplan`, `Blocked` → `status/blocked`, `kind/deploy_patch` → `kind/deploy-patch`. Renaming keeps the label on existing issues. Then add `skill/test` to every open issue with `kind/testplan`, since the test board selects on the skill and would not show them otherwise.
- **Not done.** Rename `Backend` → `skill/backend`, `Frontend` → `skill/frontend`, `UX` → `skill/design`, `Test` → `skill/test`; create `skill/infra`. This is the `skill/*` group ADR-0005 puts in place of ADR-0004's `layer/*`. Move the issues on `Design` to `skill/design`, then delete `Design`; retire `Test-Execution`, which the model does not have. `Design` and `Test-Execution` still exist.
- **Not done.** Create `kind/incident` and `kind/security`. An `Incident` label exists, which #4360 renames.
- **Not done.** Remove `status/duplicate` and `status/wontfix`; GitHub's close reasons replace them, as ADR-0004 decided.
- **Not done.** Retire `kind/bug`, `kind/feature-request` and `kind/user-story`; issue types replace them. Remove from issues first, then delete.
- **Not done.** One colour for all `kind/*`, another for `status/*`, a third for `skill/*`. The `status/*` labels share one colour already; `kind/chore` and `kind/deploy_patch` have another colour than the rest of `kind/*`.

## Issue forms

In `.github/ISSUE_TEMPLATE/`. A form applies a label only if the label exists, so do the labels first.

- **Not done.** `6-testplan.yml`: labels `skill/test` and `kind/testplan` instead of `Testplan`; a test task that is not a test plan gets `skill/test` only. Add a checklist of the preparation steps: test data, tools, test cases, environment, then execution and result. The form still sets `Testplan`.
- **Not done.** `3-task.yml`: add a dropdown "Can be tested alone?" with yes, no, don't know.

## Project fields

- **Differs.** Status: remove the Test column. Keep Backlog, Ready, In progress, In review, Done. Set each column's description from the ADR, Decision 4. The board has no Test column and has the five columns, with GitHub's default descriptions. It also has an `In Refinement` column between Backlog and Ready, with 31 open cards, which ADR-0005 lists as a rejected alternative.
- **Done, with two differences.** New iteration field `Sprint`: two weeks, first sprint starting Monday 2026-11-09. Create at least six ahead. Sprint 1 started 2026-11-09. Sprint 3 is four weeks, and only sprint 4 exists ahead of the current one.
- **Differs.** New single select `Test phase`: Preparing, Executing, Retest. Only test tasks use it. The board has no Test phase field. It has `Test status` (To assess, Test planning, Test execution, Failed, Blocked, Passed, Not needed, Not ready) and `Test type`, set on the issue under test and not on a test task: 148 issues have a Test status, and five of them carry `Test` or `Testplan`.
- **Differs.** Priority: single select with `urgent`, `high`, `normal`, `low`, the values ADR-0005 uses. Replace any other option set. Priority is the organisation's issue field, with Urgent, High, Medium and Low.
- **Differs.** Hide Estimate from all views. No area field, no horizon field. Estimate shows in the Backlog, Priority board and My items views. There is no area field. A `Horizon` field with Now, Next and Later exists and is in use: 73 open issues are on Now, and four views filter or group on it.

## Roles

Not a board setting, but a precondition the ADR names: before the first planning, the area owners with their deputies, and the holders of the other roles in the handbook, are named in #4088. The documents name roles only.

- **Not done.** #4088 names no holder of any role.

## Views

Filter and column field, nothing else. Sprint is the project default. Remove views not in this list.

1. Sprint, board by Status: `sprint:@current`
2. Developers, board by Status: `type:Task,Bug,Enhancement -label:skill/test sprint:@current`
3. Test board, board by Test phase: `label:skill/test is:open`
4. Design, board by Status: `label:skill/design is:open`
5. Features, table with Sub-issues progress: `type:Epic,Feature is:open`
6. Area, one per area, board by Status grouped by Parent issue: `label:area/<name>`
7. Vakt, board by Status: `label:kind/question,kind/incident is:open`
8. Bugs, board by Status: `type:Bug is:open`

- **Differs.** None of the eight exists as written. The board has thirteen views: Backlog, Priority board, Roadmap, My items, Team Assignments, Sprint Board, Area, Now, Next, Later, Sprint Board PO, Bug Tracker and Sprint Test Tracker. The nearest matches are Sprint Board (grouped by Sprint, `-status:Backlog -type:Epic -type:Feature`), Sprint Board PO (`type:Epic or type:Feature`, a board, not a table), Area (one view, no filter) and Bug Tracker (`type:Bug -status:Done sprint:@current`, a table). There is no Developers, Test board, Design or Vakt view.

Two things to confirm on the real project rather than assume: that `type:` is offered in the filter box, and that group-by offers Parent issue. If not, the Developers view excludes by label only, and the Area view sorts by Parent issue instead. The views are drawn with example issues in [Board views](board-views.md).

- **Done.** `type:` works in the filter box; four of the board's views use it.
- **Not checked.** Group-by Parent issue. The field exists, but no view groups by it.

## Built-in workflows

In the project's Workflows settings.

- **Done.** Auto-add: on, `is:issue is:open` from Altinn/altinn-auth. Item added → Backlog. Both workflows are on; the filter and the target status were not checked. Auto-add of sub-issues is on as well.
- **Done in part.** Item closed → Done. Item reopened → In progress. No closed issue on the board has another status than Done. The project lists no workflow for reopened items.
- **Done in part.** Auto-archive: off. The agile coach archives Done after the result meeting. There is no auto-archive workflow. 911 cards are in Done on the board, all 81 from sprint 1 among them, so the archiving by hand has not been done.
- **Differs.** Pull request merged: off; pull requests are not on the board. The workflow is on, and so are "Pull request linked to issue" and "Auto-close issue". Every card on the board is an issue, so the first two move nothing today.

## Acceptance

With test issues that are deleted afterwards:

1. Create a feature; set a milestone. It shows in the Features view.
2. From it, create sub-issues with the forms: two backend tasks, a frontend task with `skill/design`, a designer and a developer assigned, a test task. Each shows in its role's view, the frontend task in both the Developers and the Design view; the feature reads 0 of 4.
3. Set the Sprint on the tasks; move the backend tasks and the frontend task to Ready. They show on the Sprint board.
4. Close the backend tasks and the frontend task. The feature reads 3 of 4; drag the test task to Executing.
5. Close the test task, then the feature. Every card is in Done.
6. Reopen the feature. Its Status is In progress.

- **Not checked.** There is no record that the walk-through was run. Steps 1, 2 and 4 cannot pass as written until the role views and the Test phase field exist.

## Later

A GitHub Action that makes the handoffs automatic when an issue closes: move what waited for it to Ready, move the test task to Executing, and comment to the area owner when a feature gets a milestone. Not part of the first set-up; it matches on the labels above, so it comes after them. It needs a token with project write access, which `ASSIGN_PROJECT_TOKEN` already is, and can reuse the field lookup in `.github/scripts/add-to-project.mts`.
