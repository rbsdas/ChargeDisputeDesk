# Charge Dispute Desk

- Follow PLAN.md. Tick off each build step there when it is done and verified.
- Do not start the business rules until the public /health returns 200. If blocked for 5 minutes, stop and ask David.
- Push after each commit once the repository exists.
- Before every commit, as a separate step, list the staged files and scan them for secrets.
- All status changes go through `DisputeWorkflow`. Permissions are enforced on the server.
- Never print or commit passwords or connection strings.
