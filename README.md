# Charge Dispute Desk

Customers open disputes about card charges. Agents review and decide them, and approving more than ILS 5,000 takes two different agents.

**Live:** https://web-production-faae2d60.up.railway.app

| Demo account | Role |
|---|---|
| dana@example.com | Customer |
| agent1@disputes.example (Noa Levi) | Agent |
| agent2@disputes.example (Amir Cohen) | Agent |

Demo passwords are sent with the submission and are not in this repository. All data is invented. Anyone can also sign up as a customer.

## Run it

You need the .NET 10 SDK and Docker. In PowerShell, replace each `<...>` with a value of your own:

```powershell
docker run -d --name disputes-db -e POSTGRES_PASSWORD=<db-password> -e POSTGRES_DB=disputes -p 127.0.0.1:55433:5432 postgres:17
cd src/ChargeDisputeDesk
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=55433;Database=disputes;Username=postgres;Password=<db-password>"
dotnet user-secrets set "Seed:AgentPassword" "<agent-password>"
dotnet user-secrets set "Seed:CustomerPassword" "<customer-password>"
dotnet run --launch-profile https
```

Then open https://localhost:7063. Migrations and demo data are applied at startup.

Run the tests from the repository root with `dotnet test`. They start their own PostgreSQL in Docker. The second approval rule is tested in `DisputeWorkflowTests` (rule only) and `StatusApiTests` (through the API and database).

## Main decisions

- **One application** serves the API and a plain HTML and JavaScript front end. React would have added a build step for a few screens.
- **All status changes go through `DisputeWorkflow`.** The browser only says "approve"; the server uses the stored amount to decide whether a second agent is needed. Database constraints back up the same rules.
- **Agents send the version they were looking at.** If the dispute has changed since, the server answers 409. Otherwise, two agents approving from the same screen could complete both approvals without the second one knowing.
- **Sign-in uses an HttpOnly cookie** instead of a token in browser storage, so page scripts cannot read it.
- **The first approver cannot give the second approval but can still reject,** because one agent is enough to reject.

The full list of assumptions is in [PLAN.md](PLAN.md).

## What is missing

- Email verification, password reset and a limit on login attempts
- Paging in the work queue
- Assigning disputes to agents, and attachments
- Sessions that survive a deployment: signing keys are not stored, so each deployment signs everyone out
- Automatic deployment from GitHub: deployments are made with `railway up`
- Automated browser tests

## An AI mistake that was caught

The AI wrote the logout endpoint as a method that takes only `HttpContext`. ASP.NET Core then treats it as a raw request handler and drops the result, so logout returned an empty 200 instead of 204. An API test failed, and the compiler had warned about it (ASP0016). The fix was to state the handler type explicitly.
