# Plan: Charge Dispute Desk

## Summary

Customers open disputes about card charges; agents review and decide them, with two agents required to approve anything above ILS 5,000. One ASP.NET Core (.NET 10) application serves both the API and a small web front end, with PostgreSQL, deployed on Railway. New codebase, built in the priority order of the brief.

## Assumptions and open questions

Decisions made where the brief is silent:

| # | Decision | Why |
|---|---|---|
| A1 | The first approver may not give the second approval, but may still reject while it is awaiting one. | "One agent is enough to reject, at any amount." |
| A2 | Moving a dispute to In Review does not count as an approval. That agent can still approve. | Only approvals are counted. |
| A3 | There is one "approve" action. The server decides the resulting status from the stored amount. | The client cannot choose to skip the second approval. |
| A4 | Any agent can act on any dispute; there is no assignment. | Not requested. |
| A5 | Customers see the status and the rejection reason. Only agents see the full history with agent names. | The customer needs the outcome, not internal staff names. |
| A6 | Disputes cannot be edited or withdrawn after submission. | Not requested. |
| A7 | The charge date cannot be in the future (Israel time). Amount is above 0, with at most 2 decimals. | Basic validity. |
| A8 | Overdue means more than 7 × 24 hours since submission, in UTC. Exactly 7 days is not overdue. | "More than 7 days." |
| A9 | Submitting a dispute is not a status change. `SubmittedAt` records it, and history starts at the first change. | There is no old status to record. |
| A10 | No email verification or password reset. | Out of scope; listed in the README as missing. |
| A11 | One dispute is at most ILS 1,000,000. | Catches typing mistakes. |

Open questions (the default applies unless changed):

- **Q1** Is the GitHub repository public? Default: public, so reviewers can open it.
- **Q2** Is a plain HTML and JavaScript front end acceptable? Default: yes.

## Roles and who may do what

Every endpoint requires sign-in unless listed as anonymous. Identity always comes from the sign-in cookie.

| Action | Anonymous | Customer | Agent |
|---|---|---|---|
| Sign up (always creates a customer), log in | Yes | - | - |
| Open a dispute | No | Yes | No |
| See disputes | No | Own only | All |
| Filter and search the queue, see history | No | No | Yes |
| Change a status | No | No | Yes |
| See the dashboard | No | No | Yes |

A customer requesting someone else's dispute gets 404, so the response does not reveal that it exists.

## Statuses and allowed transitions

| From | Action | Who | To |
|---|---|---|---|
| New | Start review | Any agent | In Review |
| In Review | Approve, amount ≤ 5,000 | Any agent | Approved |
| In Review | Approve, amount > 5,000 | Any agent (recorded as first approver) | Awaiting Second Approval |
| Awaiting Second Approval | Approve | Any agent **except the first approver** | Approved |
| In Review, Awaiting Second Approval | Reject, with a reason | Any agent | Rejected |

Everything else is refused. Approved and Rejected are final. All changes go through one class, `DisputeWorkflow`, which also writes the history row.

## Business rules, quoted from the requirements

- "Approving a dispute of more than ILS 5,000 takes two different agents. Exactly 5,000 needs only one."
- "One agent is enough to reject, at any amount. A rejection needs a written reason."
- "Approved and Rejected are final."
- "Only agents change a status, and only along the allowed path. Every change records who made it, when, and the old and new status."
- "The server must enforce permissions and status rules. Hiding a button is not enough."
- "Customers can see only their own disputes."
- "Agents cannot sign up."
- "Open means not yet approved or rejected. Overdue means still open more than 7 days after it was submitted."

## Data model

**User**: `Id`, `Email` (unique, stored in lower case), `FullName`, `PasswordHash`, `Role` (Customer or Agent)

**Dispute**: `Id`, `CustomerId` → User, `Merchant`, `ChargeDate` (date), `AmountIls` (numeric(12,2)), `Reason`, `Status`, `SubmittedAt` (UTC), `FirstApproverId?` → User, `SecondApproverId?` → User, `RejectionReason?`, `Version` (concurrency token, PostgreSQL `xmin`)

**DisputeStatusChange**: `Id`, `DisputeId` → Dispute, `ChangedById` → User, `ChangedAt` (UTC), `OldStatus`, `NewStatus`

Database constraints, as a second line of defence behind the workflow class:

- `AmountIls > 0`
- the second approver differs from the first
- an Approved dispute has a first approver, and above 5,000 also a second approver
- a Rejected dispute has a rejection reason

**Concurrency:** the client sends back the `version` it was shown. If the dispute has changed since, the server returns 409. This stops two agents who both click Approve on an In Review screen from accidentally completing both approvals.

**Seed data:** 2 agents, 2 customers and at least 8 disputes, including one of exactly 5,000, one above it, two overdue, and consistent history for any dispute past New. Seeding runs only when the data is missing. Seed passwords come from environment variables, never from the repository.

## API

Errors use standard problem details. 401 means not signed in and 403 means wrong role.

| Method | Path | Who | Result | Other errors |
|---|---|---|---|---|
| GET | `/health` | Anonymous | 200 after querying the database | 503 |
| POST | `/api/auth/signup` | Anonymous | 201, signed in as a customer | 400, 409 email in use |
| POST | `/api/auth/login` | Anonymous | 200 | 401 |
| POST | `/api/auth/logout` | Signed in | 204 | |
| GET | `/api/auth/me` | Signed in | 200 name and role | |
| POST | `/api/disputes` | Customer | 201 | 400 |
| GET | `/api/disputes/mine` | Customer | 200 own disputes | |
| GET | `/api/disputes?status=&search=` | Agent | 200 all disputes, oldest first; search covers merchant, customer name and email | 400 unknown status |
| GET | `/api/disputes/{id}` | Owner or agent | 200; history included for agents only | 404 |
| POST | `/api/disputes/{id}/start-review` | Agent | 200 | 404, 409 |
| POST | `/api/disputes/{id}/approve` | Agent | 200 with the new status | 403 same agent twice, 404, 409 |
| POST | `/api/disputes/{id}/reject` | Agent | 200 | 400 no reason, 404, 409 |
| GET | `/api/dashboard` | Agent | 200 open count, open total, overdue count | |

409 covers both a move that is not allowed and a stale `version`.

## Front end

Plain HTML, CSS and JavaScript, served by the same application from `wwwroot`. There is no build step, a single deployment, and no cross-origin setup. The alternative, React, would add a build pipeline for about four screens.

Screens: sign up and log in; customer (open a dispute, my disputes); agent (dashboard figures, queue with filter and search, dispute detail with actions and history). User text is always inserted as text, never as HTML.

**Sign-in:** an HttpOnly, Secure, SameSite=Strict cookie, with passwords hashed by ASP.NET Core's `PasswordHasher`. The alternative, a JWT in the browser, would be readable by scripts and harder to revoke.

## Tests

Unit tests on `DisputeWorkflow`:

- 5,000.00 is approved by one agent; 5,000.01 goes to Awaiting Second Approval
- the same agent cannot give both approvals; a different agent can
- one agent can reject from either review status; a missing reason is refused
- every transition not in the table is refused, including any from Approved or Rejected
- each change writes one history row with agent, time, old and new status

API tests against a real PostgreSQL (Testcontainers):

- sign-up cannot create an agent, even if the request includes a role
- a customer gets 404 for another customer's dispute and 403 on agent endpoints
- a stale `version` returns 409
- dashboard figures, including the boundary at exactly 7 days

## Build order

Estimates in minutes. "Build" is Claude writing, testing and deploying; "Review" is David reading, checking live and explaining. Cloud build times are a guess until the first deployment.

| Done | Step | Build | Review |
|---|---|---|---|
| [x] | 1. Solution, database context, first migration, `/health`, Dockerfile, `.gitignore` | 3 | 2 |
| [x] | 2. Secret scan, commit, create the GitHub repository, push | 1 | 1 |
| [x] | 3. Railway project, database, connection string; connect GitHub last; public `/health` returns 200 | 5 | 1 |
| [x] | 4. Accounts, roles, seeded agents, login screen; **login works at the public link** | 4 | 4 |
| [x] | 5. Open a dispute, my disputes, seeded customers and disputes | 4 | 3 |
| [x] | 6. Agent queue with filter and search | 3 | 2 |
| [ ] | 7. Status flow with history, and workflow tests | 4 | 4 |
| [ ] | 8. Second approval, its tests and the concurrency check | 4 | 4 |
| [ ] | 9. Dashboard | 2 | 2 |
| [ ] | 10. Live check of every feature and permission, README | 3 | 5 |
| [ ] | 11. Three-minute walkthrough | - | 5 |
| | **Total** | **33** | **33** |

That is about 66 minutes, leaving the rest of the 90 for planning already spent and for problems. Deploy after every step from 3 on. No new features after minute 75, and no commits or deployments after minute 90.

Step 3 note: GitHub could not be attached to the Railway service at first, so deployments use `railway up` from the committed code until it is. The connection string and `PORT` were verified by the live deployment; HTTPS proxy behaviour will be verified with the sign-in cookie in step 4. Migrations run when the application starts, which is safe with a single instance.

## What to cut first if time runs short

1. Visual polish
2. API tests other than the permission checks (workflow tests stay)
3. Dashboard (feature 6, last in priority)
4. Search, keeping the status filter

Never cut: server-side permissions, the second approval rule and its test, the README.
