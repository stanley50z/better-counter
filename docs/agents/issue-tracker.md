# GitHub Issues

Track requests and specs in [Better Counter issues](https://github.com/stanley50z/better-counter/issues). Run the [GitHub CLI](https://cli.github.com/) inside the mod directory so it resolves the repository from `origin`.

| Task | Command |
| --- | --- |
| Create an issue | `gh issue create --title "..." --body-file <path>` |
| Read a ticket | `gh issue view <number> --comments` |
| List issues | `gh issue list --state open --json number,title,body,labels,comments` |
| Comment | `gh issue comment <number> --body "..."` |
| Change labels | `gh issue edit <number> --add-label "..." --remove-label "..."` |
| Close with a reason | `gh issue close <number> --comment "..."` |

Filter by `--label` or `--state` using the [triage labels](triage-labels.md).

## Pull requests as a triage surface

**PRs as a request surface: no.**

Issues and pull requests share numbers. If a reference is ambiguous, check `gh pr view <number>` before looking up the issue.

## Wayfinding

Keep notes, decisions and open questions in an issue labeled `wayfinder:map`. Link child tickets as sub-issues or list them in the map's task list with a link back to the map in each ticket. Use `wayfinder:research`, `wayfinder:prototype`, `wayfinder:grilling` or `wayfinder:task` to identify the work.

Record blockers as issue dependencies or list them on a `Blocked by` line. Claim the first open, unassigned child in map order whose blockers have closed. Assign it to the developer doing the work. When finished, comment with the result, close the ticket and link the outcome from the map.
