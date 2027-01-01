# LIVE CODING WITH AI: Charge Dispute Desk

Build a working full-stack system, live in the cloud, in 90 minutes.

Ti-Space Career Accelerator · December 2026

- **90 minutes**: The clock starts when you open this page
- **AI is expected**: Any tool, any model
- **Recorded**: Share your screen and think out loud

## The scenario

A credit card company handles customer disputes by email, and cases get lost. You are building the first version of a system that replaces the inbox: customers open a dispute about a charge, and agents review it and decide.

The scope is deliberately larger than most people finish. **Three or four features that work live are better than six that half work.** Build in the order below and stop when the time is up.

## What must exist

- A web front end, a back end with a working API, and a database that keeps the data
- User sign-up and login
- A cloud deployment with a public link that anyone can open

The stack is your choice. .NET is recommended for the back end, because you will need to explain every part of it.

## Features, in priority order

1. **Accounts and two roles**
   Anyone can sign up as a customer. Agents cannot sign up: create two agent accounts as seed data.
2. **Open a dispute**
   A customer submits merchant, charge date, amount in ILS and reason. Customers can see only their own disputes.
3. **Agent work queue**
   Agents see all disputes, filter by status, and search by merchant or customer.
4. **Status flow with history**
   Only agents change a status, and only along the allowed path. Every change records who made it, when, and the old and new status.
5. **Second approval**
   Approving a dispute of more than ILS 5,000 takes two different agents. Exactly 5,000 needs only one.
6. **Dashboard**
   For agents: number of open disputes, their total amount, and how many are overdue. Open means not yet approved or rejected. Overdue means still open more than 7 days after it was submitted.

## The allowed path

- New → In Review → Approved or Rejected
- New → In Review → Awaiting Second Approval → Approved or Rejected (above ILS 5,000)

- One agent is enough to reject, at any amount. A rejection needs a written reason.
- Approved and Rejected are final.
- The server must enforce permissions and status rules. Hiding a button is not enough.

**Seed data:** at least 8 disputes across at least 2 customers, including one of exactly ILS 5,000, one above it, and two that are overdue.

Where this brief is silent, make a decision, write it down and move on.

## Suggested timeline

| Minutes | Focus | You should have |
|---|---|---|
| 0 to 15 | Requirements and plan, before any code | Assumptions, data model, API outline and build order in PLAN.md |
| 15 to 35 | Thin working version | Login running at the public link |
| 35 to 75 | Features, one at a time | A deployment after each feature |
| 75 to 90 | Checks, README and demo | A 3-minute walkthrough in the recording |

## Rules

- Start from an empty repository. No starter templates of your own and no code from earlier projects. Official framework generators and public packages are fine.
- Your usual AI setup is welcome, including your own instructions and skills.
- Read what the AI writes before you accept it. Say out loud what you check, what you reject and why.
- Commit as you go. At 90 minutes, stop: no commits or deployments after that, even if something is broken.
- Use invented data only. Keep passwords and API keys out of the repository and off the screen.

## What to submit

- The public link, and logins for one customer and both agents, created for this demo only
- The GitHub repository, with PLAN.md and at least one automated test of the second approval rule
- A short README: how to run it, your main decisions, what is missing, and one AI mistake you caught
- The full recording, ending with your 3-minute walkthrough of the system and one technical decision

## How it is scored

| Area | Points | What we look for |
|---|---|---|
| Live system | 25 | The link works, front end, API and database are connected, login and roles work |
| Features 2 to 6 | 25 | 5 points each, tested on the live system |
| Working with AI | 25 | Clear, small tasks, reading the code, testing, and catching mistakes |
| Planning | 15 | Assumptions, priorities, data model and API before code |
| Explanation | 10 | A clear walkthrough, and a decision explained with its alternative |

## If you get stuck

Say what you know, what you will try next and how long you will give it. After 10 minutes on the same problem, choose a simpler route. How you recover is part of the exercise.
