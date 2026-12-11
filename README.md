# ReplyDokan

Facebook seller-der jonno AI comment + inbox reply, order capture, Steadfast booking.
.NET 10 modular monolith (Blazor Server + Minimal API + EF Core + SQL Server 2025).

## Structure

```
src/
  ReplyDokan.Web/             Blazor dashboard + Minimal API + webhook (+ Hangfire, Phase 4)
  ReplyDokan.Core/            Entity, enum, interface (kono package na)
  ReplyDokan.Infrastructure/  EF Core DbContext, Meta/AI/Steadfast client
tests/
  ReplyDokan.Tests/           xUnit + Testcontainers (asol SQL Server)
docker-compose.dev.yml        Local SQL Server 2025 Express + Seq
.github/workflows/ci.yml      Build + test
```

## Ekbar-er setup (machine-e)

1. **.NET 10 SDK**: https://dotnet.microsoft.com/download/dotnet/10.0 → install → notun terminal khulun → `dotnet --version` (10.0.x dekhabe)
2. **Docker Desktop**: https://www.docker.com/products/docker-desktop → install (WSL 2 backend) → Docker Desktop chalu rakhun → `docker --version`
3. EF tool: repo root-e `dotnet tool restore`

## Phase 0 — run o "Done when" check

| Task | Command | Done when |
|---|---|---|
| 0.1 | `dotnet build ReplyDokan.slnx` | Build succeeded |
| 0.2 | `docker compose -f docker-compose.dev.yml up -d` → `docker ps` | `replydokan-sql` o `replydokan-seq` running |
| 0.4 | `dotnet ef database update -p src/ReplyDokan.Infrastructure -s src/ReplyDokan.Infrastructure` | `ReplyDokan` DB-te `WebhookEvents` table |
| 0.3 | `dotnet run --project src/ReplyDokan.Web --launch-profile http` → http://localhost:5080/health | `Healthy` (200); Seq UI http://localhost:8081 -e "ReplyDokan started" log |
| 0.5 | `dotnet test ReplyDokan.slnx` | 2 ta test pass (prothombar SQL image download-e kichu shomoy lagbe) |
| 0.6 | GitHub-e push | Actions tab-e green check |

> `InitialCreate` migration already ache (`src/ReplyDokan.Infrastructure/Persistence/Migrations`).
> Notun entity jog korle: `dotnet ef migrations add <Naam> -p src/ReplyDokan.Infrastructure -s src/ReplyDokan.Infrastructure -o Persistence/Migrations`

## Local dev values

- SQL Server: `localhost,1433`, user `sa`, password `ReplyDokan_Dev#2026` (shudhu local dev; production-e alada secret)
- Seq UI: http://localhost:8081, ingestion: http://localhost:5341

## Commit convention

Prottek task shesh hole: `git commit -m "task-0.1: solution setup"`
