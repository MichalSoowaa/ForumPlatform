# [WORK IN PROGRESS]

# ForumPlatform

A discussion forum combining traditional forum structure with a reputation/expertise
system and AI-assisted content quality scoring.

## What it does

- Subforums, threads, and two-level nested comments
- Every post is scored for substance: fast heuristics first (length, structure,
  sources), (potentially escalating to an LLM for ambigous cases?).
- Reputation and vote weight scale with a user's own contribution quality, not just
  raw vote counts
- Hybrid full-text + vector (pgvector) search, including duplicate-thread detection

## Stack

**Backend:** ASP.NET Core (.NET 10) · EF Core · PostgreSQL + pgvector · MediatR (CQRS-lite) · FluentValidation · Hangfire · JWT auth
**Frontend:** React · Vite · TanStack Query
**Architecture:** modular monolith — one deployable, schema-per-module (`Users`, `Forum`, `Reputation`, `Social`), designed so any module can later be extracted into its own service without a redesign

## Running locally

You need the .NET 10 SDK, Node.js 22 and Docker. Run the commands from the repository root.

1. Start Postgres:
   ```bash
   docker compose up -d
   ```
2. Set backend secrets:
   ```bash
   dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=forumplatform;Username=forumplatform;Password=forumplatform_dev_password" --project ForumPlatform.API
   dotnet user-secrets set "Jwt:SigningKey" "<32+ char random string>" --project ForumPlatform.API
   dotnet user-secrets set "Jwt:Issuer" "ForumPlatform" --project ForumPlatform.API
   dotnet user-secrets set "Jwt:Audience" "ForumPlatform.Client" --project ForumPlatform.API
   ```
3. Apply migrations (install the tool once with `dotnet tool install --global dotnet-ef`):
   ```bash
   dotnet ef database update --context UserDbContext --project ForumPlatform.Users.Infrastructure --startup-project ForumPlatform.API
   dotnet ef database update --context ForumDbContext --project ForumPlatform.Forum.Infrastructure --startup-project ForumPlatform.API
   dotnet ef database update --context ReputationDbContext --project ForumPlatform.Reputation.Infrastructure --startup-project ForumPlatform.API
   ```
4. Run the backend (the frontend expects the `https` profile):
   ```bash
   dotnet run --project ForumPlatform.API --launch-profile https
   ```
5. Run the frontend:
   ```bash
   cd Frontend
   npm install
   npm run dev
   ```

## Tests

```bash
dotnet test ForumPlatform.Tests
```

The integration tests start their own temporary PostgreSQL, so Docker must be running.
